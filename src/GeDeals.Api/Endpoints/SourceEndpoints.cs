using System.Linq.Expressions;
using System.Text.Json;
using GeDeals.Api.Worker;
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
        api.MapGet("/sources", async (AppDbContext db, IShopReader shops, TimeProvider clock, CancellationToken ct) =>
        {
            var result = await ToDtosAsync(db, await db.Sources.AsNoTracking().OrderBy(s => s.Code).ToListAsync(ct), shops, clock, ct);
            // In the order of the categories, then the bank and the facts, then the shops.
            var order = CategoryCatalog.All.SelectMany(c => c.SourceCodes).Distinct().Concat([SourceCodes.Nbg, SourceCodes.Geostat, SourceCodes.Nhtsa]).Concat(SourceCodes.Shops)
                .Concat(ShopSites.All.Select(r => r.SourceCode)).ToList();
            return result.OrderBy(s => order.IndexOf(s.Code) is var index && index < 0 ? int.MaxValue : index).ToList();
        });

        api.MapPut("/sources/{code}", async (string code, SourceUpdateDto input, AppDbContext db, IShopReader shops, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            if (await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is not { } known)
                return Results.NotFound();
            var isShop = known.IsShop;
            check.Check(!input.Enabled || known.Enabled || !known.WaitsForRules, "enabled", "Read its rules first, and say what they allow.");
            check.Range(input.MinSecondsBetweenRequests, isShop ? FastestPauseOfShops : 3, SlowestPause, "minSecondsBetweenRequests");
            check.Check(input.ReadEveryDays is null or 1 or 2 or 7, "readEveryDays", "Choose every day, every second day or once a week.");
            check.Range(input.DailyPageLimit, 0, 5000, "dailyPageLimit");
            if (check.Failed)
                return check.Problem();
            return await UpdateAsync(code, s =>
            {
                (s.Enabled, s.MinSecondsBetweenRequests, s.DailyPageLimit) = (input.Enabled, input.MinSecondsBetweenRequests, input.DailyPageLimit);
                if (isShop && input.ReadEveryDays is { } days)
                    s.ReadEveryDays = days;
            }, db, shops, queue, clock, ct);
        });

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

        api.MapPost("/sources/looks/{code}/save", async (string code, LookSaveDto input, AppDbContext db, IShopReader shops, IShopLookService looks, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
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
            return await OneAsync(db, code, shops, clock, ct);
        });

        api.MapPost("/sources/{code}/rules", async (string code, RulesAnswerDto input, AppDbContext db, IShopReader shops, IShopLookService looks, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.Sources.AnyAsync(s => s.Code == code && s.Look == null, ct))
                return Results.NotFound();
            if (!await looks.AnswerAsync(code, input.Answer, ct))
                return NothingToAnswer();
            queue.Wake();
            return await OneAsync(db, code, shops, clock, ct);
        });

        api.MapDelete("/sources/{code}", async (string code, IShopLookService looks, CancellationToken ct) => await looks.DeleteAsync(code, ct) switch
        {
            null => Results.NoContent(),
            DeleteProblem.NotFound => Results.NotFound(),
            DeleteProblem.InUse => Validation.Conflict("inUse", "Its goods are in My list or in your purchases. Switch it off instead."),
            _ => Validation.Conflict("kept", "This site stays in the list, so that nobody asks it again by mistake. Switch it off instead."),
        });

        api.MapPost("/sources/{code}/resume", async (string code, AppDbContext db, IShopReader shops, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
            await db.Sources.AnyAsync(s => s.Code == code && s.Look != null, ct) ? Validation.Conflict("kept", "This site refused the look at it, and is not asked again.")
            : await UpdateAsync(code, s =>
            {
                if (s.BlockedKind == StopKind.RateLimited) // it asked us to slow down
                    s.MinSecondsBetweenRequests = Math.Clamp(2 * s.MinSecondsBetweenRequests, SlowestPause / 10, SlowestPause);
                (s.BlockedAt, s.BlockedReason, s.BlockedKind, s.RetryAfter) = (null, null, null, null);
                // Shops: what their rules say now is read first. All others have nothing here.
                (s.RobotsText, s.RobotsReadAt, s.RobotsFailedAt) = (null, null, null);
            }, db, shops, queue, clock, ct));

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
        string code, Action<Source> change, AppDbContext db, IShopReader shops, JobQueue queue, TimeProvider clock, CancellationToken ct)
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
        return await OneAsync(db, code, shops, clock, ct);
    }

    private static IResult NothingToAnswer() => Validation.Conflict("answered", "There is nothing to answer here, or the answer was no.");

    private static async Task<IResult> LookAsync(AppDbContext db, string code, CancellationToken ct) =>
        await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is { Look: { } look } source
            ? Results.Ok(new LookDto(source.Code, source.BaseUrl, look.Step, look.Asked, SiteLook.MostRequests, look.Since, look.Problem, source.RulesAnswer, look.RulesUrl, look.Links, look.Sentences,
                look.System, look.Goods, look.Pages, look.Preview))
            : Results.NotFound();

    private static async Task<IResult> OneAsync(AppDbContext db, string code, IShopReader shops, TimeProvider clock, CancellationToken ct) =>
        Results.Ok((await ToDtosAsync(db, await db.Sources.AsNoTracking().Where(s => s.Code == code).ToListAsync(ct), shops, clock, ct)).Single());

    private static SiteTrouble? NeedsYou(Source source, DateOnly today) =>
        source.WaitsForRules ? source.RulesAnswer is null && source.Look is null or { Step: LookStep.Rules } ? SiteTrouble.ReadRules : null
        : !source.Enabled ? null
        : source.BlockedAt is not null ? SiteTrouble.Stopped
        // A day without an answer is nothing. After two weeks it is probably closed.
        : source.Trouble == SiteTrouble.NoAnswer && source.TroubleSince > today.AddDays(-Source.ClosedAfterDays) ? null : source.Trouble;

    /// <summary>A few questions for all of them together: there are nearly 200 sites.</summary>
    private static async Task<List<SourceDto>> ToDtosAsync(AppDbContext db, List<Source> sources, IShopReader shops, TimeProvider clock, CancellationToken ct)
    {
        var codes = sources.ConvertAll(s => s.Code);
        var today = TbilisiTime.Today(clock);
        var (health, rounds) = (await db.SourceHealthAsync(clock.GetUtcNow(), ct), await shops.RoundsAsync(ct));
        var runs = db.CollectionRuns.Where(r => codes.Contains(r.SourceCode) && r.Kind != RunKind.Import);
        var last = await runs.GroupBy(r => r.SourceCode).Select(g => g.Max(r => r.Id)).ToListAsync(ct);
        var lastRuns = await db.CollectionRuns.Where(r => last.Contains(r.Id)).Select(ToDto).ToDictionaryAsync(r => r.SourceCode, ct);
        var successes = await runs.Where(r => r.Status == RunStatus.Ok).GroupBy(r => r.SourceCode).Select(g => new { g.Key, At = g.Max(r => r.FinishedAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var pages = await db.SourceUsage.Where(u => u.Day == today && u.Kind != RunKind.Robots).GroupBy(u => u.SourceCode).Select(g => new { g.Key, Pages = g.Sum(u => u.Pages) }).ToDictionaryAsync(x => x.Key, x => x.Pages, ct);
        var listings = await db.Listings.GroupBy(l => l.SourceCode).Select(g => new { g.Key, Count = g.Count(), SavedAt = g.Max(l => l.SavedAt) }).ToDictionaryAsync(x => x.Key, ct);
        var goods = (await db.ShopItems.Where(i => codes.Contains(i.ReadOn)).GroupBy(i => new { i.ReadOn, i.KindCode })
            .Select(g => new { g.Key.ReadOn, g.Key.KindCode, Count = g.Count(), Here = g.Count(i => i.GoneOn == null) }).ToListAsync(ct)).ToLookup(g => g.ReadOn);
        return sources.ConvertAll(source =>
        {
            var (isShop, round, kinds, row) = (source.IsShop, rounds.GetValueOrDefault(source.Code), goods[source.Code].ToList(), source.ReaderRow ?? ShopSites.Find(source.Code));
            return new SourceDto(
                source.Code, source.Name, source.BaseUrl, source.ConnectorLevel,
                [.. CategoryCatalog.All.Where(c => c.SourceCodes.Contains(source.Code)).Select(c => c.Code)],
                source.Enabled, source.MinSecondsBetweenRequests, source.BlockedAt, source.BlockedReason, source.BlockedKind, source.RetryAfter,
                source.DailyPageLimit, pages.GetValueOrDefault(source.Code),
                DailyPages.Quota(source.Code, source.DailyPageLimit, RunKind.Focus),
                health[source.Code].Health, listings.GetValueOrDefault(source.Code)?.Count ?? 0, lastRuns.GetValueOrDefault(source.Code),
                successes.GetValueOrDefault(source.Code), listings.GetValueOrDefault(source.Code)?.SavedAt, health[source.Code].Errors,
                isShop ? SourceGroup.Shop : CategoryCatalog.All.Any(c => c.SourceCodes.Contains(source.Code)) ? SourceGroup.SecondHand : SourceGroup.Other,
                source.ReadEveryDays, kinds.Sum(k => k.Count), kinds.Where(k => ShopKinds.IsRest(k.KindCode)).Sum(k => k.Count),
                round?.Days, round?.DoneOn, round?.CutLists ?? 0,
                source.Reader, source.ReaderRow is not null, row?.Sells ?? [], source.SiteGoods, kinds.Sum(k => k.Here), round?.NextOn, NeedsYou(source, today), source.TermsUrl, source.FirstForMe, row?.Group, source.OffBecause);
        });
    }
}
