using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>One row a day for every site (docs/PLAN_0.10.md, section 8.5): how complete and fresh it was, kept as history.</summary>
internal static class SourceDays
{
    /// <summary>After the night round, which reads right after midnight.</summary>
    public const int Hour = 6;
    private static readonly TimeSpan Fresh = TimeSpan.FromDays(2), FailedWithin = TimeSpan.FromHours(24);

    public static bool IsTime(DateTimeOffset now) => now.ToOffset(TbilisiTime.Offset).Hour >= Hour;

    /// <returns>Rows written. None when the rows of today exist already: a second run on the same day changes nothing.</returns>
    public static async Task<int> WriteAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var today = TbilisiTime.DayOf(now);
        if (await db.SourceDays.AnyAsync(d => d.Day == today, ct))
            return 0;
        var (fresh, current, failedSince, yesterday) = (now - Fresh, now - Endpoints.SourceEndpoints.SeenRecently, now - FailedWithin, today.AddDays(-1));
        var goods = (await db.ShopItems.GroupBy(i => new { i.ReadOn, i.KindCode })
                .Select(g => new
                {
                    g.Key.ReadOn, g.Key.KindCode, All = g.Count(), Here = g.Count(i => i.GoneOn == null),
                    Seen = g.Count(i => i.GoneOn == null && i.SeenAt >= fresh), Current = g.Count(i => i.GoneOn == null && i.SeenAt >= current), Unknown = g.Count(i => i.GoneOn == null && i.Stock == ShopStock.Unknown),
                })
                .ToListAsync(ct))
            .ToLookup(g => g.ReadOn);
        var failed = await db.CollectionRuns.Where(r => r.StartedAt >= failedSince && (r.Status == RunStatus.Failed || r.Status == RunStatus.Blocked))
            .GroupBy(r => r.SourceCode).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        // A token of a source abroad is no call (docs/PLAN_0.11.md, section 4.2).
        var pages = await db.SourceUsage.Where(u => u.Day == yesterday && u.Kind != RunKind.Robots && u.Kind != RunKind.ApiToken)
            .GroupBy(u => u.SourceCode).Select(g => new { g.Key, Pages = g.Sum(u => u.Pages) }).ToDictionaryAsync(x => x.Key, x => x.Pages, ct);
        // Sources abroad (docs/PLAN_0.11.md, section 9): goods are the offers held, seen in 2 days the offers that may be shown, by their licence's hours.
        var offers = await db.AbroadOffers.GroupBy(o => o.SourceCode)
            .Select(g => new { g.Key, Held = g.Count(), Shown = g.Count(o => o.ShowUntil > now && (o.EndsAt == null || o.EndsAt > now)) }).ToDictionaryAsync(x => x.Key, ct);
        // US shops have their counts in us_items and the US shop summary, not a row a day each (docs/PLAN_0.14.md, section 5.1).
        var codes = await db.Sources.Where(s => s.Reader != UsShops.Reader).Select(s => s.Code).ToListAsync(ct);
        db.SourceDays.AddRange(codes.Select(code =>
        {
            if (AbroadCatalog.Find(code) is not null)
            {
                var (held, shown) = offers.TryGetValue(code, out var o) ? (o.Held, o.Shown) : (0, 0);
                return new SourceDay
                {
                    SourceCode = code, Day = today, At = now, Goods = held, AllGoods = held, Seen2d = shown, Seen7d = shown,
                    FailedRuns = failed.GetValueOrDefault(code), Pages = pages.GetValueOrDefault(code),
                };
            }
            var kinds = goods[code].ToList();
            return new SourceDay
            {
                SourceCode = code, Day = today, At = now, Goods = kinds.Sum(k => k.Here), AllGoods = kinds.Sum(k => k.All), Seen2d = kinds.Sum(k => k.Seen), Seen7d = kinds.Sum(k => k.Current),
                UnknownStock = kinds.Sum(k => k.Unknown), NotRecognised = kinds.Where(k => ShopKinds.IsRest(k.KindCode)).Sum(k => k.All),
                FailedRuns = failed.GetValueOrDefault(code), Pages = pages.GetValueOrDefault(code),
            };
        }));
        await db.SaveChangesAsync(ct);
        return codes.Count;
    }

    /// <summary>
    /// New and gone goods of each site since the row before, from the row of today and the one of the day before it. Before 06:00 there is no row of today
    /// yet, and the change of the day before is not shown as "since yesterday". Gone is net: goods that came back count against it.
    /// </summary>
    public static async Task<Dictionary<string, (int New, int Gone)>> SinceYesterdayAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var rows = await db.SourceDays.AsNoTracking().Where(d => d.Day >= today.AddDays(-1)).ToListAsync(ct);
        var result = new Dictionary<string, (int, int)>();
        // Offers abroad are short copies, deleted within hours: no "new since yesterday" (docs/PLAN_0.11.md, section 9).
        foreach (var site in rows.GroupBy(d => d.SourceCode).Where(g => AbroadCatalog.Find(g.Key) is null))
        {
            var newest = site.MaxBy(d => d.Day)!;
            if (newest.Day != today || site.SingleOrDefault(d => d.Day == newest.Day.AddDays(-1)) is not { } before)
                continue;
            var added = Math.Max(0, newest.AllGoods - before.AllGoods);
            result[site.Key] = (added, Math.Max(0, added - (newest.Goods - before.Goods)));
        }
        return result;
    }
}
