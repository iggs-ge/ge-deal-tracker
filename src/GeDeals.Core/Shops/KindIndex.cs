using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>The price of one item in one week: of the period that covers its last look in that week.</summary>
public sealed record IndexPrice(long ItemId, long ProductId, string ShopCode, decimal Price);

/// <summary>One week of one kind, as written into kind_index_weeks.</summary>
public sealed record IndexStep(decimal? Link, decimal? Index, int Items, int Products, int Shops, int LeftOut, decimal? MedianChangePct, IndexGap? Gap);

/// <summary>
/// The weekly chained price index per kind (docs/PLAN_0.12.md, section 9.2): the same goods compared with themselves, week to week, never a changing mix.
/// Per product the geometric mean of its items' price ratios, per kind the geometric mean over its products (Jevons), chained. A week with too few
/// products or shops has no link: a gap, and the next good week starts a new chain at 100, never bridged.
/// </summary>
public static class KindIndex
{
    /// <summary>A week needs so many products in so many shops for a link.</summary>
    public const int FewestProducts = 20, FewestShops = 3;
    /// <summary>Ratios outside these are left out (and counted): mostly a wrong match or another size.</summary>
    public const decimal LowestRatio = 0.5m, HighestRatio = 2.0m;
    /// <summary>The week is written on Monday from this hour (Tbilisi), after the night round.</summary>
    public const int WriteHour = 6;

    /// <summary>The Monday of the week of this day.</summary>
    public static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>The first full week of a history that begins on this day.</summary>
    public static DateOnly FirstWeek(DateOnly historyStart) => Monday(historyStart.AddDays(6));

    /// <summary>The Monday of the last week that has ended.</summary>
    public static DateOnly LastEnded(DateOnly today) => Monday(today).AddDays(-7);

    /// <summary>The last week that may be written now: the last that has ended, from Monday 06:00.</summary>
    public static DateOnly Writable(DateTimeOffset now)
    {
        var local = now.ToOffset(TbilisiTime.Offset);
        var today = DateOnly.FromDateTime(local.DateTime);
        return LastEnded(today).AddDays(local.DayOfWeek == DayOfWeek.Monday && local.Hour < WriteHour ? -7 : 0);
    }

    /// <summary>The week a chain of a kind starts in, with no week before it: 100 when enough products in enough shops are priced in it.</summary>
    public static IndexStep Base(IReadOnlyCollection<IndexPrice> week)
    {
        var products = week.Select(p => p.ProductId).Distinct().Count();
        var shops = week.Select(p => p.ShopCode).Distinct().Count();
        var enough = products >= FewestProducts && shops >= FewestShops;
        return new(null, enough ? 100 : null, week.Count, products, shops, 0, null, enough ? null : IndexGap.TooFew);
    }

    /// <summary>The link of a week against the week before, and the index chained on the one before (100 when that was a gap or there was none).</summary>
    public static IndexStep Next(decimal? before, IReadOnlyCollection<IndexPrice> lastWeek, IReadOnlyCollection<IndexPrice> week)
    {
        var then = lastWeek.Where(p => p.Price > 0).ToDictionary(p => p.ItemId, p => p.Price);
        var leftOut = 0;
        var kept = new List<(IndexPrice Price, double Log)>();
        foreach (var price in week)
        {
            if (!then.TryGetValue(price.ItemId, out var old))
                continue;
            var ratio = price.Price / old;
            if (ratio is < LowestRatio or > HighestRatio)
                leftOut++;
            else
                kept.Add((price, Math.Log((double)ratio)));
        }
        // A product counts once, whatever number of its items two shops sell.
        var products = kept.GroupBy(k => k.Price.ProductId).Select(g => g.Average(k => k.Log)).ToList();
        var shops = kept.Select(k => k.Price.ShopCode).Distinct().Count();
        if (products.Count < FewestProducts || shops < FewestShops)
            return new(null, null, kept.Count, products.Count, shops, leftOut, null, IndexGap.TooFew);
        var link = Math.Round((decimal)Math.Exp(products.Average()), 6);
        var index = Math.Round((before ?? 100) * (before is null ? 1 : link), 4);
        var sorted = products.Order().ToList();
        var middle = (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
        return new(link, index, kept.Count, products.Count, shops, leftOut, Math.Round(((decimal)Math.Exp(middle) - 1) * 100, 2), null);
    }

    /// <summary>The price of each item in a week: of its latest period that overlaps the week. A period never counts past its last look.</summary>
    public static Dictionary<string, List<IndexPrice>> WeekOf(IEnumerable<IndexPeriod> periods, DateOnly monday)
    {
        var sunday = monday.AddDays(6);
        return periods.Where(p => p.FirstDay <= sunday && p.LastDay >= monday)
            .GroupBy(p => p.ItemId)
            .Select(g => g.OrderByDescending(p => p.FirstDay).ThenByDescending(p => p.Id).First())
            .GroupBy(p => p.KindCode)
            .ToDictionary(g => g.Key, g => g.Select(p => new IndexPrice(p.ItemId, p.ProductId, p.ShopCode, p.Price)).ToList(), StringComparer.Ordinal);
    }

    /// <summary>The first week that is not written yet and may be written now; null when there is none.</summary>
    public static async Task<DateOnly?> MissingFromAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var last = Writable(now);
        var written = await db.KindIndexWeeks.MaxAsync(w => (DateOnly?)w.Week, ct);
        if (written >= last)
            return null;
        if (written is { } done)
            return done.AddDays(7);
        return await HistoryStartAsync(db, ct) is { } start && FirstWeek(start) <= last ? FirstWeek(start) : null;
    }

    /// <summary>The day of the first shop price: the oldest row, by its number.</summary>
    public static async Task<DateOnly?> HistoryStartAsync(AppDbContext db, CancellationToken ct) =>
        await db.ShopPrices.OrderBy(p => p.Id).Select(p => (DateTimeOffset?)p.FirstSeenAt).FirstOrDefaultAsync(ct) is { } first ? TbilisiTime.DayOf(first) : null;

    /// <summary>
    /// Writes every full week that is missing, oldest first, each chained on the one before, so a PC that was off on Monday loses nothing. A week is
    /// written once: later reads of it change nothing.
    /// </summary>
    /// <returns>The weeks written.</returns>
    public static async Task<int> WriteAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        if (await MissingFromAsync(db, now, ct) is not { } first)
            return 0;
        var last = Writable(now);
        var start = FirstWeek((await HistoryStartAsync(db, ct))!.Value);
        var after = TbilisiTime.StartOfDayUtc(first.AddDays(-7));
        var until = TbilisiTime.StartOfDayUtc(last.AddDays(7));
        // One plain scan: no index on last_seen_at, which every look writes (docs/PLAN_0.12.md, section 9.2).
        var periods = await (
            from p in db.ShopPrices
            join i in db.ShopItems on p.ItemId equals i.Id
            where p.LastSeenAt >= after && p.FirstSeenAt < until && p.Currency == ShopMoney.Gel && !p.PriceFrom && p.PriceFor == PriceFor.Piece
                  && p.Condition == ShopCondition.New && p.GapDays <= ShopQueries.CurrentDays
                  && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && i.Verdict != ShopVerdict.CheckFirst && (!i.LeftOut || i.CheckedPrice != null)
            select new { p.Id, p.ItemId, i.ProductId, i.Product!.KindCode, i.ShopCode, p.Price, p.FirstSeenAt, p.LastSeenAt }).AsNoTracking().ToListAsync(ct);
        var all = periods.Select(p => new IndexPeriod(p.Id, p.ItemId, p.ProductId, p.KindCode, p.ShopCode, p.Price, TbilisiTime.DayOf(p.FirstSeenAt), TbilisiTime.DayOf(p.LastSeenAt))).ToList();

        var before = await db.KindIndexWeeks.AsNoTracking().Where(w => w.Week == first.AddDays(-7)).ToDictionaryAsync(w => w.KindCode, w => w.IndexValue, ct);
        var lastWeek = WeekOf(all, first.AddDays(-7));
        var weeks = 0;
        for (var monday = first; monday <= last; monday = monday.AddDays(7), weeks++)
        {
            var week = WeekOf(all, monday);
            foreach (var kind in week.Keys.Union(lastWeek.Keys).Order(StringComparer.Ordinal))
            {
                var prices = week.GetValueOrDefault(kind) ?? [];
                var step = monday == start ? Base(prices) : Next(before.GetValueOrDefault(kind), lastWeek.GetValueOrDefault(kind) ?? [], prices);
                db.KindIndexWeeks.Add(new KindIndexWeek
                {
                    KindCode = kind, Week = monday, Link = step.Link, IndexValue = step.Index, MatchedItems = step.Items, MatchedProducts = step.Products,
                    Shops = step.Shops, LeftOut = step.LeftOut, MedianChangePct = step.MedianChangePct, Gap = step.Gap, WrittenAt = now,
                });
                before[kind] = step.Index;
            }
            lastWeek = week;
        }
        await db.SaveChangesAsync(ct);
        return weeks;
    }
}

/// <summary>A price period as the index reads it, with its Tbilisi days.</summary>
public sealed record IndexPeriod(long Id, long ItemId, long ProductId, string KindCode, string ShopCode, decimal Price, DateOnly FirstDay, DateOnly LastDay);
