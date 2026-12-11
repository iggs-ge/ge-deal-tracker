using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

public interface ITimingService
{
    /// <summary>Of a kind, or of a product (with its kind's index). Null: no such kind or product.</summary>
    Task<TimingDto?> GetAsync(string? kind, long? product, CancellationToken ct);
}

/// <summary>
/// When prices move (docs/PLAN_0.13.md, section 10.3), built at request time from price_changes, the first price periods of goods that came in on offer,
/// kind_index_weeks and source_days. No new table; Geostat is not read. Reads no site and writes nothing.
/// </summary>
internal sealed class TimingService(AppDbContext db, TimeProvider clock) : ITimingService
{
    /// <summary>A product's own offers are counted over so many days.</summary>
    public const int ProductDays = 30;

    private static readonly IReadOnlyList<TimingPeriodDto> Holidays = Timing.PeriodsOf(ImportCatalog.Rules);

    private sealed record Start(DateOnly Day, string Shop);

    public async Task<TimingDto?> GetAsync(string? kind, long? product, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        ShopProduct? thing = null;
        if (product is { } id)
        {
            thing = await db.ShopProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
            if (thing is null)
                return null;
            kind = thing.KindCode;
        }
        if (ShopKinds.Find(kind) is not { } shopKind)
            return null;

        var starts = await StartsAsync(shopKind.Code, thing?.Id, TbilisiTime.StartOfDayUtc(today), ct);
        var index = await db.KindIndexWeeks.AsNoTracking().Where(w => w.KindCode == shopKind.Code).OrderBy(w => w.Week)
            .Select(w => new IndexLink(w.Week, w.Link)).ToListAsync(ct);
        var history = await KindIndex.HistoryStartAsync(db, ct);
        var shares = history is { } start ? await SharesAsync(KindIndex.FirstWeek(start), today, ct) : new Dictionary<DateOnly, decimal?>();

        TimingProductDto? facts = null;
        if (thing is not null)
        {
            var title = await db.ShopItems.AsNoTracking().Where(i => i.ProductId == thing.Id).OrderBy(i => i.Id).Select(i => i.Title).FirstOrDefaultAsync(ct) ?? "";
            var recent = starts.Where(s => s.Day >= today.AddDays(-ProductDays) && s.Day < today).ToList();
            var ended = await (from c in db.PriceChanges
                               join i in db.ShopItems on c.ItemId equals i.Id
                               where c.OfferEnded && i.ProductId == thing.Id
                               select (DateOnly?)c.NewFirstDay).MaxAsync(ct);
            facts = new(thing.Id, ShopNames.Display(thing, title), recent.Count, recent.Select(s => s.Shop).Distinct().Count(), ended);
        }

        var perDay = starts.GroupBy(s => s.Day).ToDictionary(g => g.Key, g => g.Count());
        return Timing.Build(new TimingRows(today, history, perDay, shares, index, Holidays), now, shopKind.Code, shopKind.Name, facts);
    }

    /// <summary>
    /// Offer starts: a like change to a reduced price, and the first price period of a good that came in already reduced. Such a first period counts only
    /// when the good was first seen after the first round of its list ended, so the goods on offer when reading began are not a burst of starts; only when
    /// the period began when the good was first seen, so a good seen before without a price did not come in on offer; and only whole days: none of
    /// today, which the history does not hold yet.
    /// </summary>
    private async Task<List<Start>> StartsAsync(string kind, long? product, DateTimeOffset todayStarts, CancellationToken ct)
    {
        var items = db.ShopItems.Where(i => i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved);
        items = product is { } id ? items.Where(i => i.ProductId == id) : items.Where(i => i.Product!.KindCode == kind);
        var changed = await (from c in db.PriceChanges
                             join i in items on c.ItemId equals i.Id
                             where c.OfferStarted
                             select new Start(c.NewFirstDay, i.ShopCode)).AsNoTracking().ToListAsync(ct);

        var listStart = (await db.ListRounds.AsNoTracking().GroupBy(r => new { r.SourceCode, r.ListKey }).Select(g => new { g.Key.SourceCode, g.Key.ListKey, Start = g.Min(r => r.RoundDoneOn) }).ToListAsync(ct))
            .ToDictionary(r => (r.SourceCode, r.ListKey), r => r.Start);
        if (listStart.Count == 0)
            return changed;
        // Only goods first seen after the earliest first round can count: the query reads new goods, not every price of the history.
        var after = TbilisiTime.StartOfDayUtc(listStart.Values.Min().AddDays(1));
        var first = await (from p in db.ShopPrices
                           join i in items on p.ItemId equals i.Id
                           where p.Reduced && i.FirstSeenAt >= after && i.FirstSeenAt < todayStarts && p.FirstSeenAt == i.FirstSeenAt && i.ListKey != null
                                 && !db.ShopPrices.Any(q => q.ItemId == p.ItemId && (q.FirstSeenAt < p.FirstSeenAt || (q.FirstSeenAt == p.FirstSeenAt && q.Id < p.Id)))
                           select new { i.ReadOn, i.ListKey, i.ShopCode, p.FirstSeenAt }).AsNoTracking().ToListAsync(ct);
        changed.AddRange(first
            .Select(p => (p, Day: TbilisiTime.DayOf(p.FirstSeenAt)))
            .Where(x => listStart.TryGetValue((x.p.ReadOn, x.p.ListKey!), out var start) && x.Day > start)
            .Select(x => new Start(x.Day, x.p.ShopCode)));
        return changed;
    }

    /// <summary>
    /// Per week, the part of the goods of the shop sites seen in the 7 days up to its end: the rows written on the Monday after it, else the newest of
    /// its days. A row with goods that cannot tell its 7 days leaves the week unknown, as on Data health.
    /// </summary>
    private async Task<Dictionary<DateOnly, decimal?>> SharesAsync(DateOnly firstWeek, DateOnly today, CancellationToken ct)
    {
        var rows = await db.SourceDays.AsNoTracking().Where(d => d.Day > firstWeek && d.Day <= today)
            .Select(d => new { d.SourceCode, d.Day, d.Goods, d.Seen7d }).ToListAsync(ct);
        var byDay = rows.Where(r => AbroadCatalog.Find(r.SourceCode) is null).ToLookup(r => r.Day);
        var shares = new Dictionary<DateOnly, decimal?>();
        for (var week = firstWeek; week.AddDays(7) <= today; week = week.AddDays(7))
        {
            var day = Enumerable.Range(1, 7).Select(i => week.AddDays(8 - i)).FirstOrDefault(d => byDay[d].Any());
            if (day == default)
                continue;
            var of = byDay[day].ToList();
            var told = of.Any(r => r.Seen7d is not null) && of.All(r => r.Seen7d is not null || r.Goods == 0);
            var goods = of.Sum(r => r.Goods);
            shares[week] = told && goods > 0 ? Math.Round((decimal)of.Sum(r => r.Seen7d ?? 0) / goods, 3) : null;
        }
        return shares;
    }
}
