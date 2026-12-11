using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// The US requests of a Tbilisi day and the share the check of candidates may have (docs/PLAN_0.14.md, section 5.4.2): reading the shops due today first,
/// the monthly refresh next, the check only with what is left, at most 3,000; from 20:00 what is still unused.
/// </summary>
public static class UsBudget
{
    /// <summary>Requests of a check, on average: most hosts need 2, those that pass 3. For the estimate of the days left.</summary>
    public const decimal RequestsAHost = 2.2m;

    /// <param name="Sent">US requests of the day.</param>
    /// <param name="Checks">Of those, the check's.</param>
    /// <param name="Share">Requests of the day the check may have.</param>
    /// <param name="Daily">The share of a whole day, without the leftovers from 20:00: for the days left.</param>
    public sealed record Day(int Sent, int Checks, int Share, int Daily);

    public static async Task<Day> TodayAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var day = TbilisiTime.DayOf(now);
        var start = TbilisiTime.StartOfDayUtc(day);
        var hours = await db.UsHours.AsNoTracking().Where(h => h.Hour >= start && h.Hour < start.AddDays(1)).Select(h => new { h.Requests, h.Checks }).ToListAsync(ct);
        var (sent, checks) = (hours.Sum(h => h.Requests), hours.Sum(h => h.Checks));
        // Reading and refresh of the day: what they sent already, and what the shops due today still need.
        var reading = sent - checks + await ReadingDueAsync(db, day, ct);
        var refresh = await Refreshing(db, day).CountAsync(ct) * 2;
        return new Day(sent, checks, DailyPages.UsCheckShare(reading, refresh, sent, checks, now), DailyPages.UsCheckDaily(reading, refresh));
    }

    /// <summary>Pages and robots.txt that the shops due today still need, at most the pages of a shop's day. Pages are guessed from the product count.</summary>
    public static async Task<int> ReadingDueAsync(AppDbContext db, DateOnly day, CancellationToken ct)
    {
        var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
        var groupsOff = settings.UsShops.Groups.Where(g => !g.Value.On).Select(g => g.Key).ToList();
        var dueBefore = day.AddDays(-UsShops.RoundDays);
        var start = TbilisiTime.StartOfDayUtc(day);
        var due = await db.UsShops.AsNoTracking()
            .Where(s => s.State == UsShopState.Ok && !s.OffByOwner && s.SourceCode != null && (s.GroupCode == null || !groupsOff.Contains(s.GroupCode))
                && (s.NextPage > 1 || s.RoundDoneOn == null || s.RoundDoneOn <= dueBefore) && (s.LastReadAt == null || s.LastReadAt < start || s.NextPage > 1))
            .Join(db.Sources.Where(x => x.Enabled && x.BlockedAt == null && x.Reader == UsShops.Reader), s => s.SourceCode, x => x.Code, (s, x) => new { s.ProductsCount, s.NextPage })
            .ToListAsync(ct);
        return due.Sum(s => Math.Min(UsShops.PagesADay, Math.Max(1, (s.ProductsCount ?? 0) / UsShops.PageSize + 1 - (s.NextPage - 1))) + 1);
    }

    /// <summary>Shops that are read: kept, not stopped by the owner, not in a group switched off, and read at least once. For "{count} shops are read".</summary>
    public static Task<int> ReadShopsAsync(AppDbContext db, AppSettings settings, CancellationToken ct)
    {
        var groupsOff = settings.UsShops.Groups.Where(g => !g.Value.On).Select(g => g.Key).ToList();
        return db.UsShops.CountAsync(s => s.State == UsShopState.Ok && !s.OffByOwner && s.LastReadAt != null && (s.GroupCode == null || !groupsOff.Contains(s.GroupCode)), ct);
    }

    /// <summary>Kept shops whose monthly refresh is due.</summary>
    public static IQueryable<UsShop> Refreshing(AppDbContext db, DateOnly day) =>
        db.UsShops.Where(s => s.State == UsShopState.Ok && !s.OffByOwner && s.SourceCode != null && s.NextCheckOn != null && s.NextCheckOn <= day);

    /// <summary>Days the waiting hosts need at this share a day, an estimate. Null: none waits, or the share is 0.</summary>
    public static int? DaysLeft(int waiting, int share) =>
        waiting == 0 || share <= 0 ? null : (int)Math.Ceiling(waiting * RequestsAHost / share);
}
