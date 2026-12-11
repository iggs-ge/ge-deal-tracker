using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// US Shopify shops (docs/PLAN_0.14.md, sections 5, 7.6 and 9): the summary, the paged table, "Stop reading" and "Read again", and the switch "Read US shops".
/// Every query is paged or counted in SQL: the list may hold 200,000 hosts.
/// </summary>
internal static class UsShopEndpoints
{
    public const int PageSize = 20; // as every list of the app (DESIGN.md, Layout)

    /// <summary>A file of hosts, at most (docs/PLAN_0.14.md, section 9).</summary>
    private const long MostBytes = 10 * 1024 * 1024;

    /// <summary>States a filter of the table may ask for, plus "off" for the shops the owner stopped.</summary>
    private static readonly string[] Filters = [.. Enum.GetNames<UsShopState>().Select(n => char.ToLowerInvariant(n[0]) + n[1..]), "off"];

    public static void MapUsShops(this RouteGroupBuilder api)
    {
        api.MapGet("/us-shops/summary", async (AppDbContext db, TimeProvider clock, CancellationToken ct) => Results.Ok(await SummaryAsync(db, clock, ct)));

        api.MapGet("/us-shops", async (string? state, string? group, string? q, int? page, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(string.IsNullOrEmpty(state) || Filters.Contains(state), "state", "Choose a state from the list.");
            check.Check(string.IsNullOrEmpty(group) || UsShops.Group(group) is not null, "group", "Choose a group from the list.");
            check.Check(q is null || q.Length <= 100, "q", "At most 100 characters.");
            check.Check(page is null or >= 1, "page", "Pages start at 1.");
            if (check.Failed)
                return check.Problem();
            var shops = db.UsShops.AsNoTracking();
            if (state == "off")
                shops = shops.Where(s => s.OffByOwner);
            else if (!string.IsNullOrEmpty(state))
            {
                var chosen = Enum.Parse<UsShopState>(state, ignoreCase: true);
                shops = shops.Where(s => s.State == chosen && !s.OffByOwner);
            }
            if (!string.IsNullOrEmpty(group))
                shops = shops.Where(s => s.GroupCode == group);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var words = q.Trim().ToLowerInvariant();
                shops = shops.Where(s => s.Host.Contains(words) || (s.Name != null && s.Name.ToLower().Contains(words)));
            }
            var (number, total) = (page ?? 1, await shops.CountAsync(ct));
            var rows = await shops.OrderBy(s => s.State).ThenBy(s => s.Rank == null).ThenBy(s => s.Rank).ThenBy(s => s.Host)
                .Skip((number - 1) * PageSize).Take(PageSize).ToListAsync(ct);
            var codes = rows.Select(r => r.SourceCode).OfType<string>().ToList();
            var items = await db.UsItems.Where(i => codes.Contains(i.SourceCode)).GroupBy(i => i.SourceCode).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
            var today = TbilisiTime.Today(clock);
            var pages = await db.SourceUsage.Where(u => codes.Contains(u.SourceCode) && u.Day == today && u.Kind == RunKind.Shop).ToDictionaryAsync(u => u.SourceCode, u => u.Pages, ct);
            return Results.Ok(new UsShopsPageDto([.. rows.Select(s => new UsShopRowDto(
                s.Id, s.Host, s.Name, s.State, s.Reason, s.GroupCode, UsShops.Group(s.GroupCode)?.Name, s.LastReadAt, s.RoundDoneOn, s.NextPage,
                s.SourceCode is { } c ? items.GetValueOrDefault(c) : 0, s.SourceCode is { } d ? pages.GetValueOrDefault(d) : 0, s.OffByOwner,
                s.OffByOwner && !IsRefused(s.State), s.OnlyFirstPage))], total, number, PageSize));
        });

        // Stop reading: "Off by you". Its items stay and grow old with their ages (docs/PLAN_0.14.md, section 6.5).
        api.MapPost("/us-shops/{id:int}/off", async (int id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.UsShops.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } shop)
                return Results.NotFound();
            shop.OffByOwner = true;
            await db.SaveChangesAsync(ct);
            return Results.Ok(await RowAsync(db, clock, shop, ct));
        });

        // Read again: only what the owner stopped. A refused shop is never asked again.
        api.MapPost("/us-shops/{id:int}/on", async (int id, AppDbContext db, TimeProvider clock, JobQueue queue, CancellationToken ct) =>
        {
            if (await db.UsShops.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } shop)
                return Results.NotFound();
            if (IsRefused(shop.State))
                return Validation.Conflict("refused", "This shop refused us. It is never asked again.");
            shop.OffByOwner = false;
            await db.SaveChangesAsync(ct);
            queue.Wake();
            return Results.Ok(await RowAsync(db, clock, shop, ct));
        });

        // Add hosts: a file of host names from the owner (docs/PLAN_0.14.md, sections 6.1 and 6.2). Only hosts are kept; nothing is asked of any shop here.
        api.MapPost("/us-shops/import", async (HttpRequest request, AppDbContext db, TimeProvider clock, JobQueue queue, CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
                return Validation.Refused("form", "Send the file as a form.", StatusCodes.Status400BadRequest);
            var form = await request.ReadFormAsync(ct);
            var check = new Validation();
            var file = form.Files.GetFile("file");
            if (!check.Check(file is not null, "file", "Choose a file.") || check.Failed)
                return check.Problem();
            check.Check(file!.Length is > 0 and <= MostBytes, "file", "Choose a file of at most 10 MB.");
            check.Check(form["shopifyOnly"].Count == 0 || bool.TryParse(form["shopifyOnly"], out _),
                "shopifyOnly", "Say true or false.");
            if (check.Failed)
                return check.Problem();
            using var reader = new StreamReader(file.OpenReadStream());
            var result = await UsImport.AddAsync(db, reader, file.FileName, bool.TryParse(form["shopifyOnly"], out var only) && only, clock.GetUtcNow(), ct);
            queue.Wake();
            return Results.Ok(result);
        });

        api.MapGet("/settings/us-shops", async (AppDbContext db, CancellationToken ct) => Results.Ok((await db.AppSettingsAsync(ct)).UsShops));

        // "Read US shops", the groups and the kinds left out. Switching it on again starts the count of paused days anew; a pause of today stays.
        api.MapPut("/settings/us-shops", async (UsShopsInputDto input, AppDbContext db, TimeProvider clock, JobQueue queue, CancellationToken ct) =>
        {
            var check = new Validation();
            var groups = input.Groups ?? new Dictionary<string, UsGroupSetting>();
            var kinds = input.LeftOutKinds ?? [];
            // A group's own default (400, 600, 700, 800, 1,900) may stay as it is.
            check.Check(groups.All(g => UsShops.Group(g.Key) is { } known && (UsShops.MostChoices.Contains(g.Value.Most) || g.Value.Most == known.Most)), "groups",
                $"Choose a group from the list, and most shops from {string.Join(", ", UsShops.MostChoices)} or its usual number.");
            check.Check(kinds.Count <= 100 && kinds.Distinct().Count() == kinds.Count && kinds.All(k => ShopKinds.Find(k) is not null), "leftOutKinds", "Choose kinds from the list.");
            if (check.Failed)
                return check.Problem();
            var row = await db.Settings.SingleAsync(ct);
            var before = row.Data.UsShops;
            row.Data = row.Data with
            {
                UsShops = new UsShopSettings
                {
                    On = input.On, Groups = groups.ToDictionary(), LeftOutKinds = [.. kinds],
                    OnSince = input.On && !before.On ? clock.GetUtcNow() : input.On ? before.OnSince : null,
                },
            };
            if (input.On && !before.On)
                row.UsLane = row.UsLane with { PausedOn = [], StoppedOn = null };
            await db.SaveChangesAsync(ct);
            queue.Wake();
            return Results.Ok(row.Data.UsShops);
        });
    }

    private static bool IsRefused(UsShopState state) => state is UsShopState.Refused or UsShopState.PasswordPage or UsShopState.NeverRead;

    private static async Task<UsShopRowDto> RowAsync(AppDbContext db, TimeProvider clock, UsShop s, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var items = s.SourceCode is { } code ? await db.UsItems.CountAsync(i => i.SourceCode == code, ct) : 0;
        var pages = s.SourceCode is { } c ? await db.SourceUsage.Where(u => u.SourceCode == c && u.Day == today && u.Kind == RunKind.Shop).SumAsync(u => u.Pages, ct) : 0;
        return new(s.Id, s.Host, s.Name, s.State, s.Reason, s.GroupCode, UsShops.Group(s.GroupCode)?.Name, s.LastReadAt, s.RoundDoneOn, s.NextPage, items, pages,
            s.OffByOwner, s.OffByOwner && !IsRefused(s.State), s.OnlyFirstPage);
    }

    internal static async Task<UsShopsSummaryDto> SummaryAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var row = await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct);
        var (settings, lane) = (row?.Data ?? new AppSettings(), row?.UsLane ?? new UsLaneState());
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        var start = TbilisiTime.StartOfDayUtc(today);
        var weekAgo = now.AddDays(-7);
        var states = await db.UsShops.GroupBy(s => new { s.State, s.OffByOwner }).Select(g => new { g.Key.State, g.Key.OffByOwner, Count = g.Count() }).ToListAsync(ct);
        int Count(UsShopState state) => states.Where(s => s.State == state && !s.OffByOwner).Sum(s => s.Count);
        var read7 = await db.UsShops.CountAsync(s => s.State == UsShopState.Ok && s.LastReadAt >= weekAgo, ct);
        var hours = await db.UsHours.AsNoTracking().Where(h => h.Hour >= start && h.Hour < start.AddDays(1)).ToListAsync(ct);
        var hour = new DateTimeOffset(now.UtcDateTime.Year, now.UtcDateTime.Month, now.UtcDateTime.Day, now.UtcDateTime.Hour, 0, 0, TimeSpan.Zero);
        var kept = await db.UsShops.Where(s => s.State == UsShopState.Ok).GroupBy(s => s.GroupCode).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var round = await RoundAsync(db, settings, today, ct);
        var items = await ItemsAsync(db, ct);
        // Shops read at least once, and the newest page read of a kept shop: from us_shops, a few thousand rows. The oldest price: the index on seen_on.
        var itemShops = await db.UsShops.CountAsync(s => s.SourceCode != null && s.LastReadAt != null, ct);
        var newest = await db.UsShops.Where(s => s.State == UsShopState.Ok && s.SourceCode != null).MaxAsync(s => s.LastReadAt, ct);
        var oldestDay = await db.UsItems.MinAsync(i => (DateOnly?)i.SeenOn, ct);
        var waits = UsLane.Waits(lane, now);
        // The check: hosts of the owner's files, the ones it is done with, and an estimate of the days left at today's share.
        var lists = await db.UsShops.Where(s => s.FromList != null && s.FromList != "research").GroupBy(s => s.State == UsShopState.Waiting).Select(g => new { Waiting = g.Key, Count = g.Count() }).ToListAsync(ct);
        var (listWaiting, listHosts) = (lists.Where(l => l.Waiting).Sum(l => l.Count), lists.Sum(l => l.Count));
        var budget = await UsBudget.TodayAsync(db, now, ct);
        var mode = !UsShops.On(settings) ? lane.StoppedOn is not null && settings.Markets.Contains(MarketCodes.Usa) && !settings.UsShops.On ? UsLaneMode.Stopped : UsLaneMode.Off
            : waits is { } w ? (lane.PausedUntil > now ? UsLaneMode.Paused : UsLaneMode.Waiting) : UsLaneMode.Reading;
        return new UsShopsSummaryDto(
            settings.Markets.Contains(MarketCodes.Usa), settings.UsShops.On, states.Sum(s => s.Count), Count(UsShopState.Ok), read7, Count(UsShopState.Refused),
            Count(UsShopState.RobotsForbids), Count(UsShopState.PasswordPage), Count(UsShopState.Waiting), states.Where(s => s.OffByOwner).Sum(s => s.Count),
            Count(UsShopState.NotShopify) + Count(UsShopState.NotDollars) + Count(UsShopState.NotUsa) + Count(UsShopState.TooSmall) + Count(UsShopState.GroupFull) + Count(UsShopState.NeverRead) + Count(UsShopState.Moved) + Count(UsShopState.OtherGoods),
            hours.Sum(h => h.Requests), DailyPages.UsADay, hours.Where(h => h.Hour == hour).Sum(h => h.Requests), DailyPages.UsAnHour, hours.Sum(h => h.Bytes),
            mode, mode is UsLaneMode.Waiting or UsLaneMode.Paused ? waits?.Until : null, mode is UsLaneMode.Waiting or UsLaneMode.Paused ? waits?.Why : null,
            round, UsShops.PagesADay, UsShops.Pause, items.Count, itemShops, items.Count == 0 ? null : newest,
            items.Count == 0 || oldestDay is not { } oldest ? null : TbilisiTime.StartOfDayUtc(oldest), mode == UsLaneMode.Stopped ? lane.StoppedOn : null,
            [.. UsShops.Groups.Select(g => settings.UsShops.Groups.GetValueOrDefault(g.Code) is var chosen
                ? new UsGroupDto(g.Code, g.Name, chosen?.On ?? true, chosen?.Most ?? g.Most, g.Most, kept.Where(k => k.Key == g.Code).Sum(k => k.Count)) : null!)],
            UsShops.NeverReadText, UsShops.UserAgent, listHosts, listHosts - listWaiting, budget.Checks, budget.Share,
            UsBudget.DaysLeft(states.Where(x => x.State == UsShopState.Waiting && !x.OffByOwner).Sum(x => x.Count), budget.Daily),
            items.About, await UsBudget.ReadShopsAsync(db, settings, ct), DailyPages.UsReachableADay);
    }

    /// <summary>Below this many rows the items are counted; above it the estimate of PostgreSQL is taken, said "about".</summary>
    private const long CountedUpTo = 100_000;

    /// <summary>US items kept: an exact count while few, else <c>pg_class.reltuples</c> (kept up to date by autovacuum), so no page load scans millions of rows.</summary>
    private static async Task<(int Count, bool About)> ItemsAsync(AppDbContext db, CancellationToken ct)
    {
        var estimate = await db.Database.SqlQueryRaw<long>("""select greatest(reltuples, 0)::bigint as "Value" from pg_class where oid = 'us_items'::regclass""").SingleAsync(ct);
        return estimate < CountedUpTo ? (await db.UsItems.CountAsync(ct), false) : ((int)Math.Min(estimate, int.MaxValue), true);
    }

    /// <summary>
    /// The round as it is: 7 days, or how long the shop that waits longest has waited, when the day cannot hold all that is due. A kept shop never read waits
    /// from the day it was kept, as if its last round had ended 7 days before. Shops stopped by the owner or of a type switched off are not read: not counted.
    /// </summary>
    private static async Task<int> RoundAsync(AppDbContext db, AppSettings settings, DateOnly today, CancellationToken ct)
    {
        var groupsOff = settings.UsShops.Groups.Where(g => !g.Value.On).Select(g => g.Key).ToList();
        var read = db.UsShops.Where(s => s.State == UsShopState.Ok && !s.OffByOwner && s.SourceCode != null && (s.GroupCode == null || !groupsOff.Contains(s.GroupCode)));
        var oldestDone = await read.Where(s => s.RoundDoneOn != null).MinAsync(s => s.RoundDoneOn, ct);
        var oldestKept = await read.Where(s => s.RoundDoneOn == null && s.CheckedOn != null).MinAsync(s => s.CheckedOn, ct);
        var waited = Math.Max(oldestDone is { } done ? today.DayNumber - done.DayNumber : 0, oldestKept is { } kept ? today.DayNumber - kept.DayNumber + UsShops.RoundDays : 0);
        return Math.Max(UsShops.RoundDays, waited);
    }
}
