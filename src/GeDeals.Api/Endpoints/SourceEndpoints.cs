using System.Linq.Expressions;
using System.Text.Json;
using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Sites and their collection runs.</summary>
internal static class SourceEndpoints
{
    /// <summary>Seconds. A site that asked for less gets at least a tenth of it as its pause.</summary>
    private const decimal SlowestPause = 600, FastestPauseOfShops = 5;

    private static readonly Expression<Func<CollectionRun, CollectionRunDto>> ToDto = r => new CollectionRunDto(
        r.Id, r.Kind, r.SourceCode, r.FocusTargetId, r.FocusTarget == null ? null : r.FocusTarget.Name, r.CategoryCode,
        r.StartedAt, r.FinishedAt, r.Status, r.StopReason,
        r.FirstPage, r.LastPage, r.PagesFetched, r.TotalPages,
        r.ItemsSeen, r.NewCount, r.ChangedCount, r.RemovedCount, r.Complete, r.Error);

    public static void MapSources(this RouteGroupBuilder api)
    {
        // market: only the sources of one market (docs/PLAN_0.11.md, section 4.5). The bank and the facts are of Georgia's list. Null: all.
        api.MapGet("/sources", async (AppDbContext db, IShopReader shops, KeyStore keys, TimeProvider clock, string? market, CancellationToken ct) =>
        {
            if (market is not null && AbroadCatalog.Market(market) is null)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["market"] = ["This market does not exist."] });
            // US shops have their own paged table (/api/us-shops): thousands of rows would swamp this list.
            var result = await ToDtosAsync(db, await db.Sources.AsNoTracking().Where(s => (market == null || s.Market == market) && s.Reader != UsShops.Reader).OrderBy(s => s.Code).ToListAsync(ct), shops, keys, clock, ct);
            // In the order of the categories, then the bank and the facts, then the shops, then the sources abroad.
            var order = CategoryCatalog.All.SelectMany(c => c.SourceCodes).Distinct().Concat([SourceCodes.Nbg, SourceCodes.Geostat, SourceCodes.Nhtsa]).Concat(SourceCodes.Shops)
                .Concat(ShopSites.All.Select(r => r.SourceCode)).Concat(AbroadCatalog.Sources.Select(s => s.Code)).ToList();
            return Results.Ok(result.OrderBy(s => order.IndexOf(s.Code) is var index && index < 0 ? int.MaxValue : index).ToList());
        });

        api.MapPut("/sources/{code}", async (string code, SourceUpdateDto input, AppDbContext db, IShopReader shops, KeyStore keys, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            if (await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is not { } known)
                return Results.NotFound();
            var isShop = known.IsShop;
            check.Check(!input.Enabled || known.Enabled || !known.WaitsForRules, "enabled", "Read its rules first, and say what they allow.");
            // A source abroad: the approval and the key come before the switch (section 4.1).
            if (AbroadCatalog.Find(code) is { } abroad && input.Enabled && !known.Enabled && !known.WaitsForRules)
            {
                check.Check(AbroadCatalog.Approved(code, (await db.Settings.AsNoTracking().SingleAsync(ct)).Data), "enabled", $"Say first that {abroad.Name} approved your access.");
                check.Check(keys.IsSet(code), "enabled", "Add your key first.");
            }
            check.Range(input.MinSecondsBetweenRequests, isShop ? FastestPauseOfShops : 3, SlowestPause, "minSecondsBetweenRequests");
            check.Check(input.ReadEveryDays is null or 1 or 2 or 7, "readEveryDays", "Choose every day, every second day or once a week.");
            check.Range(input.DailyPageLimit, 0, 5000, "dailyPageLimit");
            if (check.Failed)
                return check.Problem();
            return await UpdateAsync(code, s =>
            {
                // Switched on again after "No" about a robots.txt that is a web page: it is asked again, and so is the customer when it still is one.
                if (input.Enabled && !s.Enabled && s.NoRobotsAnswer == NoRobotsAnswer.No)
                    (s.NoRobotsAnswer, s.Trouble, s.TroubleSince, s.RobotsText, s.RobotsReadAt) = (null, null, null, null, null);
                (s.Enabled, s.MinSecondsBetweenRequests, s.DailyPageLimit) = (input.Enabled, input.MinSecondsBetweenRequests, input.DailyPageLimit);
                if (isShop && input.ReadEveryDays is { } days)
                    s.ReadEveryDays = days;
            }, db, shops, keys, queue, clock, ct);
        });

        // A robots.txt that is a web page (docs/PLAN_0.10.md, section 4.2). Yes: read as if it had none, with its pause and its pages of the day. No: switched off.
        api.MapPost("/sources/{code}/no-robots", async (string code, NoRobotsDto input, AppDbContext db, IShopReader shops, KeyStore keys, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is not { } known)
                return Results.NotFound();
            if (known.Trouble != SiteTrouble.NoRobots)
                return Validation.Conflict("noRobots", "This site has a robots.txt, or you answered already.");
            return await UpdateAsync(code, s =>
            {
                s.NoRobotsAnswer = input.Yes ? NoRobotsAnswer.Yes : NoRobotsAnswer.No;
                if (input.Yes)
                    (s.Trouble, s.TroubleSince, s.RobotsText, s.RobotsReadAt, s.RobotsFailedAt) = (null, null, null, null, null);
                else
                    s.Enabled = false;
            }, db, shops, keys, queue, clock, ct);
        });

        // A list that the site sends to another site: it stays out of the round, and the question goes (section 4.5).
        api.MapPost("/sources/{code}/lists/{list}/leave-out", (string code, string list, AppDbContext db, IShopReader shops, KeyStore keys, TimeProvider clock, CancellationToken ct) =>
            MovedAwayAsync(code, list, row => row.ClosedOn = TbilisiTime.Today(clock), db, shops, keys, clock, ct));

        // Or it is asked again in the next round, and kept out again if the site still sends it away for good.
        api.MapPost("/sources/{code}/lists/{list}/read-again", (string code, string list, AppDbContext db, IShopReader shops, KeyStore keys, TimeProvider clock, CancellationToken ct) =>
            MovedAwayAsync(code, list, row => (row.MovedTo, row.MovedAt) = (null, null), db, shops, keys, clock, ct));

        api.MapPut("/sources", async (SourcesUpdateDto input, AppDbContext db, JobQueue queue, CancellationToken ct) =>
        {
            var before = new List<SourceStateDto>();
            foreach (var source in (await db.Sources.Where(s => input.Codes.Contains(s.Code)).OrderBy(s => s.Code).ToListAsync(ct)).Where(s => s.IsShop && !(input.Enabled == true && s.WaitsForRules)))
            {
                before.Add(new(source.Code, source.Enabled, source.FirstForMe));
                (source.Enabled, source.FirstForMe) = (input.Enabled ?? source.Enabled, input.FirstForMe ?? source.FirstForMe);
            }
            await db.SaveChangesAsync(ct);
            queue.Wake();
            return before;
        });

        api.MapPost("/sources/looks", async (LookStartDto input, AppDbContext db, IShopLookService looks, JobQueue queue, CancellationToken ct) =>
        {
            var (code, problem) = await looks.BeginAsync(input.Address, ct);
            if (code is null)
                return Validation.Refused(JsonNamingPolicy.CamelCase.ConvertName(problem!.Value.ToString()), problem switch
                {
                    LookProblem.Address => "Enter the address of a shop on the internet, beginning with https://.",
                    LookProblem.Known => "This shop is in the app already.",
                    LookProblem.Forbidden => "The rules of this site do not allow programs, or only personal use.",
                    LookProblem.Refused => "This site refused programs.",
                    LookProblem.OnlyByHand => "No program can read this site. Save its pages with the browser button, or type prices.",
                    _ => "This is a site with used things, and no shop.",
                }, problem == LookProblem.Address ? StatusCodes.Status400BadRequest : StatusCodes.Status409Conflict);
            queue.Wake();
            return await LookAsync(db, code, ct);
        });

        api.MapGet("/sources/looks/{code}", (string code, AppDbContext db, CancellationToken ct) => LookAsync(db, code, ct));

        api.MapPost("/sources/looks/{code}/rules", async (string code, RulesAnswerDto input, AppDbContext db, IShopLookService looks, JobQueue queue, CancellationToken ct) =>
        {
            if (!await db.Sources.AnyAsync(s => s.Code == code && s.Look != null, ct))
                return Results.NotFound();
            if (!await looks.AnswerAsync(code, input.Answer, ct))
                return NothingToAnswer();
            queue.Wake();
            return await LookAsync(db, code, ct);
        });

        api.MapPost("/sources/looks/{code}/save", async (string code, LookSaveDto input, AppDbContext db, IShopReader shops, KeyStore keys, IShopLookService looks, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(Array.TrueForAll(input.Sells, k => ShopKinds.Find(k) is not null), "sells", "This kind does not exist.");
            check.Check(input.Condition is ShopRowCondition.New or ShopRowCondition.Used or ShopRowCondition.NotSaid, "condition", "Choose new, used or both.");
            if (check.Failed)
                return check.Problem();
            if (!await db.Sources.AnyAsync(s => s.Code == code && s.Look != null, ct))
                return Results.NotFound();
            if (!await looks.SaveAsync(code, input, ct))
                return Validation.Conflict("notReady", "Its goods were not looked at yet.");
            queue.Wake();
            return await OneAsync(db, code, shops, keys, clock, ct);
        });

        api.MapPost("/sources/{code}/rules", async (string code, RulesAnswerDto input, AppDbContext db, IShopReader shops, KeyStore keys, IShopLookService looks, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.Sources.AnyAsync(s => s.Code == code && s.Look == null, ct))
                return Results.NotFound();
            if (!await looks.AnswerAsync(code, input.Answer, ct))
                return NothingToAnswer();
            queue.Wake();
            return await OneAsync(db, code, shops, keys, clock, ct);
        });

        api.MapDelete("/sources/{code}", async (string code, IShopLookService looks, CancellationToken ct) => await looks.DeleteAsync(code, ct) switch
        {
            null => Results.NoContent(),
            DeleteProblem.NotFound => Results.NotFound(),
            DeleteProblem.InUse => Validation.Conflict("inUse", "Its goods are in My list or in your purchases. Switch it off instead."),
            _ => Validation.Conflict("kept", "This site stays in the list, so that nobody asks it again by mistake. Switch it off instead."),
        });

        api.MapPost("/sources/{code}/resume", async (string code, AppDbContext db, IShopReader shops, KeyStore keys, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
            await db.Sources.AnyAsync(s => s.Code == code && s.Look != null, ct) ? Validation.Conflict("kept", "This site refused the look at it, and is not asked again.")
            : await UpdateAsync(code, s =>
            {
                if (s.BlockedKind == StopKind.RateLimited) // it asked us to slow down
                    s.MinSecondsBetweenRequests = Math.Clamp(2 * s.MinSecondsBetweenRequests, SlowestPause / 10, SlowestPause);
                (s.BlockedAt, s.BlockedReason, s.BlockedKind, s.RetryAfter) = (null, null, null, null);
                // A refused key is tried again with the key that is saved (docs/PLAN_0.11.md, section 6.4).
                if (s.Trouble == SiteTrouble.KeyRefused)
                    (s.Trouble, s.TroubleSince) = (null, null);
                // Shops: what their rules say now is read first. All others have nothing here.
                (s.RobotsText, s.RobotsReadAt, s.RobotsFailedAt) = (null, null, null);
            }, db, shops, keys, queue, clock, ct));

        api.MapGet("/runs", async (AppDbContext db, string? source, int? focusTargetId, int limit = 50, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Range(limit, 1, 500, "limit");
            return check.Failed
                ? check.Problem()
                : Results.Ok(await db.CollectionRuns
                    .Where(r => (source == null || r.SourceCode == source) && (focusTargetId == null || r.FocusTargetId == focusTargetId))
                    .OrderByDescending(r => r.Id).Take(limit).Select(ToDto).ToListAsync(ct));
        });
    }

    private static async Task<IResult> UpdateAsync(
        string code, Action<Source> change, AppDbContext db, IShopReader shops, KeyStore keys, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct) is not { } source)
            return Results.NotFound();
        var wasUsable = source is { Enabled: true, BlockedAt: null };
        change(source);
        await db.SaveChangesAsync(ct);
        // Its targets may have been swept today without this site. The sites that had their pages today are not read again.
        if (!wasUsable && source is { Enabled: true, BlockedAt: null })
        {
            await db.FocusTargets.Where(t => t.SourceCodes.Contains(code)).ExecuteUpdateAsync(s => s.SetProperty(t => t.LastSweepAt, (DateTimeOffset?)null), ct);
            if (code == SourceCodes.MyMarket) // the only one with a list of its categories, and without it little can be read there
                queue.Add(new Job(JobKind.Catalog));
        }
        queue.Wake();
        return await OneAsync(db, code, shops, keys, clock, ct);
    }

    /// <summary>The answer to a list that the site sends to another site.</summary>
    private static async Task<IResult> MovedAwayAsync(
        string code, string list, Action<ShopListState> change, AppDbContext db, IShopReader shops, KeyStore keys, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is not { } source)
            return Results.NotFound();
        var key = Uri.UnescapeDataString(list); // a key can have "/" in it
        var row = await db.ShopLists.SingleOrDefaultAsync(l => l.SourceCode == code && (l.Key == list || l.Key == key), ct);
        if (row is not { MovedTo: { } to, ClosedOn: null } || !ShopMoves.OnOtherSite(source.BaseUrl, to))
            return Validation.Conflict("notMoved", "This list does not send us to another site.");
        change(row);
        await db.SaveChangesAsync(ct);
        return await OneAsync(db, code, shops, keys, clock, ct);
    }

    private static IResult NothingToAnswer() => Validation.Conflict("answered", "There is nothing to answer here, or the answer was no.");

    private static async Task<IResult> LookAsync(AppDbContext db, string code, CancellationToken ct) =>
        await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is { Look: { } look } source
            ? Results.Ok(new LookDto(source.Code, source.BaseUrl, look.Step, look.Asked, SiteLook.MostRequests, look.Since, look.Problem, source.RulesAnswer, look.RulesUrl, look.Links, look.Sentences,
                look.System, look.Goods, look.Pages, look.Preview))
            : Results.NotFound();

    private static async Task<IResult> OneAsync(AppDbContext db, string code, IShopReader shops, KeyStore keys, TimeProvider clock, CancellationToken ct) =>
        Results.Ok((await ToDtosAsync(db, await db.Sources.AsNoTracking().Where(s => s.Code == code).ToListAsync(ct), shops, keys, clock, ct)).Single());

    /// <summary>
    /// What counts as fresh in the data health: seen in the last 7 days. A price is current for 7 days and every round ends within 6 (ShopPlan.LongestRound), so a
    /// site that is read as planned has all its goods fresh. 2 days, as in 0.10, measured the rounds and not the reading (docs/research/reading-check-2026-12-08.md).
    /// </summary>
    public static readonly TimeSpan SeenRecently = TimeSpan.FromDays(7);

    /// <summary>A share in percent with one decimal. Null without a whole.</summary>
    public static decimal? Pct(int part, int whole) => whole > 0 ? Math.Round(100m * part / whole, 1) : null;

    /// <param name="moved">A list of it goes to another site. It is no trouble of the site, so a trouble of its pages comes first, and the list stays in <see cref="SourceDto.Moved"/>.</param>
    internal static SiteTrouble? NeedsYou(Source source, DateOnly today, bool moved) =>
        source.WaitsForRules ? source.RulesAnswer is null && source.Look is null or { Step: LookStep.Rules } ? SiteTrouble.ReadRules : null
        : !source.Enabled ? null
        : source.BlockedAt is not null ? source.Trouble == SiteTrouble.KeyRefused ? SiteTrouble.KeyRefused : SiteTrouble.Stopped
        // A day without an answer is nothing. After two weeks it is probably closed.
        : (source.Trouble == SiteTrouble.NoAnswer && source.TroubleSince > today.AddDays(-Source.ClosedAfterDays) ? null : source.Trouble) ?? (moved ? SiteTrouble.Moved : null);

    /// <summary>New sites that wait for the owner to read their rules or their robots page: nothing is broken (docs/PLAN_0.12.md, section 5.1).</summary>
    internal static bool IsToDecide(SiteTrouble trouble) => trouble is SiteTrouble.ReadRules or SiteTrouble.NoRobots;

    /// <summary>
    /// What each site of a market needs, with the rule of the page Sites, and the day its trouble began: the day it was stopped, the day a list moved to
    /// another site, else the day of its trouble. Two small questions, not <see cref="ToDtosAsync"/>, which counts all goods.
    /// </summary>
    internal static async Task<List<(string Code, SiteTrouble Trouble, DateOnly? Since, bool Moved)>> TroublesAsync(AppDbContext db, string market, DateOnly today, CancellationToken ct)
    {
        var sources = await db.Sources.AsNoTracking().Where(s => s.Market == market && s.Reader != UsShops.Reader).ToListAsync(ct);
        var codes = sources.ConvertAll(s => s.Code);
        var lists = (await db.ShopLists.AsNoTracking().Where(l => codes.Contains(l.SourceCode) && l.MovedTo != null && l.ClosedOn == null).ToListAsync(ct)).ToLookup(l => l.SourceCode);
        var result = new List<(string, SiteTrouble, DateOnly?, bool)>();
        foreach (var source in sources)
        {
            var moved = lists[source.Code].Where(l => ShopMoves.OnOtherSite(source.BaseUrl, l.MovedTo!)).ToList();
            if (NeedsYou(source, today, moved.Count > 0) is not { } trouble)
                continue;
            result.Add((source.Code, trouble, trouble switch
            {
                SiteTrouble.Stopped or SiteTrouble.KeyRefused when source.BlockedAt is { } at => TbilisiTime.DayOf(at),
                SiteTrouble.Moved when source.Trouble != SiteTrouble.Moved => moved.Max(l => l.MovedAt) is { } at ? TbilisiTime.DayOf(at) : null,
                _ => source.TroubleSince,
            }, moved.Count > 0));
        }
        return result;
    }

    /// <summary>A few questions for all of them together: there are nearly 200 sites.</summary>
    internal static async Task<List<SourceDto>> ToDtosAsync(AppDbContext db, List<Source> sources, IShopReader shops, KeyStore keys, TimeProvider clock, CancellationToken ct)
    {
        var codes = sources.ConvertAll(s => s.Code);
        var today = TbilisiTime.Today(clock);
        var fresh = clock.GetUtcNow() - SeenRecently;
        var (health, rounds) = (await db.SourceHealthAsync(clock.GetUtcNow(), ct), await shops.RoundsAsync(ct));
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;
        var runs = db.CollectionRuns.Where(r => codes.Contains(r.SourceCode) && r.Kind != RunKind.Import);
        var last = await runs.GroupBy(r => r.SourceCode).Select(g => g.Max(r => r.Id)).ToListAsync(ct);
        var lastRuns = await db.CollectionRuns.Where(r => last.Contains(r.Id)).Select(ToDto).ToDictionaryAsync(r => r.SourceCode, ct);
        var successes = await runs.Where(r => r.Status == RunStatus.Ok).GroupBy(r => r.SourceCode).Select(g => new { g.Key, At = g.Max(r => r.FinishedAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var pages = await db.SourceUsage.Where(u => u.Day == today && u.Kind != RunKind.Robots && u.Kind != RunKind.ApiToken).GroupBy(u => u.SourceCode).Select(g => new { g.Key, Pages = g.Sum(u => u.Pages) }).ToDictionaryAsync(x => x.Key, x => x.Pages, ct);
        var listings = await db.Listings.GroupBy(l => l.SourceCode).Select(g => new { g.Key, Count = g.Count(), SavedAt = g.Max(l => l.SavedAt) }).ToDictionaryAsync(x => x.Key, ct);
        var goods = (await db.ShopItems.Where(i => codes.Contains(i.ReadOn)).GroupBy(i => new { i.ReadOn, i.KindCode })
            .Select(g => new
            {
                g.Key.ReadOn, g.Key.KindCode, Count = g.Count(), Here = g.Count(i => i.GoneOn == null), Seen = g.Max(i => i.SeenOn),
                Fresh = g.Count(i => i.GoneOn == null && i.SeenAt >= fresh), Unknown = g.Count(i => i.GoneOn == null && i.Stock == ShopStock.Unknown),
            }).ToListAsync(ct)).ToLookup(g => g.ReadOn);
        var sinceYesterday = await SourceDays.SinceYesterdayAsync(db, today, ct);
        var lists = (await db.ShopLists.AsNoTracking().Where(l => codes.Contains(l.SourceCode) && l.MovedTo != null && l.ClosedOn == null).OrderBy(l => l.Key).ToListAsync(ct))
            .ToLookup(l => l.SourceCode);
        return sources.ConvertAll(source =>
        {
            var (isShop, round, kinds, row) = (source.IsShop, rounds.GetValueOrDefault(source.Code), goods[source.Code].ToList(), source.ReaderRow ?? ShopSites.Find(source.Code));
            List<MovedListDto> moved = [.. lists[source.Code].Select(l => new MovedListDto(l.Key, l.MovedTo!, l.MovedAt!.Value, ShopMoves.OnOtherSite(source.BaseUrl, l.MovedTo!)))];
            var needsYou = NeedsYou(source, today, moved.Exists(m => m.OtherSite));
            var (all, here, notRecognised) = (kinds.Sum(k => k.Count), kinds.Sum(k => k.Here), kinds.Where(k => ShopKinds.IsRest(k.KindCode)).Sum(k => k.Count));
            var trusted = source.SiteGoods is { } siteGoods && siteGoods >= here && siteGoods > 0;
            var change = sinceYesterday.TryGetValue(source.Code, out var day) ? day : ((int New, int Gone)?)null;
            return new SourceDto(
                source.Code, source.Name, source.BaseUrl, source.ConnectorLevel,
                [.. CategoryCatalog.All.Where(c => c.SourceCodes.Contains(source.Code)).Select(c => c.Code)],
                source.Enabled, source.MinSecondsBetweenRequests, source.BlockedAt, source.BlockedReason, source.BlockedKind, source.RetryAfter,
                source.DailyPageLimit, pages.GetValueOrDefault(source.Code),
                DailyPages.Quota(source.Code, source.DailyPageLimit, RunKind.Focus),
                health[source.Code].Health, listings.GetValueOrDefault(source.Code)?.Count ?? 0, lastRuns.GetValueOrDefault(source.Code),
                successes.GetValueOrDefault(source.Code), listings.GetValueOrDefault(source.Code)?.SavedAt, health[source.Code].Errors,
                isShop ? SourceGroup.Shop : CategoryCatalog.All.Any(c => c.SourceCodes.Contains(source.Code)) ? SourceGroup.SecondHand : AbroadCatalog.Find(source.Code) is not null ? SourceGroup.Abroad : SourceGroup.Other,
                source.ReadEveryDays, all, notRecognised,
                round?.Days, round?.DoneOn, round?.CutLists ?? 0,
                source.Reader, source.ReaderRow is not null, row?.Sells ?? [], source.SiteGoods, here, round?.NextOn, needsYou, source.TermsUrl, source.FirstForMe, row?.Group, source.OffBecause,
                needsYou == source.Trouble ? source.TroubleSince : null, moved, kinds.Select(k => (DateOnly?)k.Seen).Max(),
                Pct(kinds.Sum(k => k.Fresh), here), Pct(kinds.Sum(k => k.Unknown), here), Pct(notRecognised, all), change?.New, change?.Gone,
                trusted, trusted ? Pct(here, source.SiteGoods!.Value) : null,
                source.Market, AbroadCatalog.Find(source.Code) is { } abroad ? AbroadOf(abroad, source, settings, keys, pages.GetValueOrDefault(source.Code)) : null);
        });
    }

    /// <summary>What a card of a source abroad shows: its access, approval, key and steps (docs/PLAN_0.11.md, section 4.1). Never the key.</summary>
    private static AbroadSourceDto AbroadOf(AbroadSourceInfo info, Source source, AppSettings settings, KeyStore keys, int callsToday) => new(
        info.Access, info.Says, info.NeedsApproval, info.NeedsApproval ? settings.Approvals.GetValueOrDefault(info.Code) ?? new SourceApproval(ApprovalState.NotApplied) : null,
        AbroadCatalog.KeyState(source, settings, keys.IsSet(info.Code)), [.. info.KeyFields.Select(f => new KeyFieldDto(f.Name, f.Label))], info.Quota, info.Limits, info.HowTo,
        [.. info.Links.Select(l => new SourceLinkDto(l.Label, l.Url))], info.ReadEveryHours, info.ShownHours, info.KeptHours, callsToday);
}
