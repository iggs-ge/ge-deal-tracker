using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>What to watch.</summary>
internal static class FocusEndpoints
{
    public static void MapFocusTargets(this RouteGroupBuilder api)
    {
        var targets = api.MapGroup("/focus-targets");
        targets.MapGet("/", (AppDbContext db, TimeProvider clock, CancellationToken ct) => ToDtosAsync(db, db.FocusTargets, clock, ct));
        targets.MapGet("/{id:int}", async (int id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
            (await ToDtosAsync(db, db.FocusTargets.Where(t => t.Id == id), clock, ct)).SingleOrDefault() is { } target ? Results.Ok(target) : Results.NotFound());

        targets.MapPost("/", async (FocusTargetInputDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var target = new FocusTarget { Name = "", Category = "", CreatedAt = clock.GetUtcNow() };
            db.Add(target);
            return await SaveAsync(target, input, db, queue, clock, ct) is { } problem
                ? problem
                : Results.Created($"/api/focus-targets/{target.Id}", await ToDtoAsync(db, target.Id, clock, ct));
        });

        targets.MapPut("/{id:int}", async (int id, FocusTargetInputDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.FocusTargets.Include(t => t.Rules).SingleOrDefaultAsync(t => t.Id == id, ct) is not { } target)
                return Results.NotFound();
            return await SaveAsync(target, input, db, queue, clock, ct) ?? Results.Ok(await ToDtoAsync(db, id, clock, ct));
        });

        // Hidden, not removed: what it found stays for analytics.
        targets.MapDelete("/{id:int}", async (int id, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            // The running job writes rows that point to the target.
            if (queue.Running is { Kind: JobKind.Focus or JobKind.Sweep } running && running.TargetId == id)
                return Results.Problem("This target is being collected right now. Try again in a minute.", statusCode: StatusCodes.Status409Conflict);
            DateTimeOffset? now = clock.GetUtcNow();
            return await db.FocusTargets.Where(t => t.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.DeletedAt, now).SetProperty(t => t.Active, false), ct) > 0
                ? Results.NoContent() : Results.NotFound();
        });

        targets.MapPost("/{id:int}/run", RunAsync);
    }

    private static async Task<IResult?> SaveAsync(
        FocusTarget target, FocusTargetInputDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Name(input.Name, "name");
        check.RefreshMinutes(input.RefreshMinutes);
        var rules = await db.Rules.Where(r => input.RuleIds.Contains(r.Id)).ToListAsync(ct);
        check.Check(rules.Count == input.RuleIds.Distinct().Count(), "ruleIds", "A chosen rule does not exist.");
        var category = CategoryCatalog.Find(input.Category);
        check.Check(category is not null, "category", "This category does not exist.");
        if (category is not null)
        {
            check.Check(input.SourceCodes.Count > 0, "sourceCodes", "Choose at least one site.");
            check.Check(input.SourceCodes.All(category.SourceCodes.Contains), "sourceCodes", "A chosen site does not have this category.");
            CheckFilters(check, category, input.Filters);
        }
        if (input.CategoryCode is { } code)
            check.Check(await db.CategoryNodes.AnyAsync(n => n.Code == code && n.Category == input.Category, ct), "categoryCode", "This category does not exist.");
        if (check.Failed)
            return check.Problem();

        var filters = input.Filters.Where(f => !FocusFilters.IsEmpty(f.Value)).ToDictionary(f => f.Key, f => f.Value);
        var sources = input.SourceCodes.Distinct().ToArray();
        if (target.Category != input.Category || target.CategoryCode != input.CategoryCode || !target.SourceCodes.ToHashSet().SetEquals(sources)
            || FocusFilters.Key(target.Filters) != FocusFilters.Key(filters))
            (target.LastFocusRunAt, target.LastSweepAt, target.LastEvaluatedAt) = (null, null, null); // collect the new choice now; the daily page cap still counts

        target.Name = input.Name.Trim();
        target.Category = input.Category;
        target.CategoryCode = input.CategoryCode;
        target.SourceCodes = sources;
        target.Filters = filters;
        target.RefreshMinutes = input.RefreshMinutes;
        target.AlertsEnabled = input.AlertsEnabled;
        target.Active = input.Active;
        target.UpdatedAt = clock.GetUtcNow();
        target.Rules = rules;
        await db.SaveChangesAsync(ct);
        queue.Add(new Job(JobKind.Evaluate, target.Id));
        return null;
    }

    /// <summary>Checks the choice of a customer: the category is in the tree and its kind has these filters.</summary>
    internal static void CheckQuery(Validation check, CategoryTree tree, ProductQuery query)
    {
        if (check.Check(tree.Find(query.CategoryCode) is not null, "categoryCode", "This category does not exist.")
            && check.Check(!tree.IsMixed(query.CategoryCode), "categoryCode", "There are different kinds of things in this category. Choose one of them."))
            CheckFilters(check, CategoryCatalog.Get(tree.Find(query.CategoryCode)!.Category), query.Filters);
    }

    private static void CheckFilters(Validation check, CategoryDef category, IReadOnlyDictionary<string, FilterValue> filters)
    {
        foreach (var (key, filter) in filters)
        {
            var name = $"filters.{key}";
            var field = category.Fields.FirstOrDefault(f => f.Key == key);
            if (!check.Check(field is not null && filter is not null, name, "This filter does not exist in this category."))
                continue;
            if (FocusFilters.IsEmpty(filter!))
                continue;
            var fits = field!.Type switch
            {
                FieldType.Multi => filter! is { In.Length: > 0, Min: null, Max: null, Is: null, Contains: null },
                FieldType.Bool => filter! is { Is: not null, In: null, Min: null, Max: null, Contains: null },
                FieldType.Text => filter! is { Contains: not null, In: null, Min: null, Max: null, Is: null },
                _ => filter! is { In: null, Is: null, Contains: null },
            };
            if (!check.Check(fits, name, "The value does not fit this filter."))
                continue;
            foreach (var value in filter!.In ?? [])
                check.Name(value, name);
            if (field.Options is { } options)
                check.Check(filter.In!.All(v => options.Any(o => o.Value == v)), name, "A chosen value does not exist.");
            check.OptionalText(filter.Contains, name);
            check.Amount(filter.Min, name);
            check.Amount(filter.Max, name);
            check.Check(filter.Min is null || filter.Max is null || filter.Min <= filter.Max, name, "The lower limit is above the upper limit.");
            check.Check(field.Type == FieldType.Price ? filter.Currency is "GEL" or "USD" : filter.Currency is null, name, "Choose GEL or USD for a price only.");
        }
    }

    private static async Task<IResult> RunAsync(int id, RunRequestDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(input.Kind is RunKind.Focus or RunKind.Sweep, "kind", "Use focus or sweep.");
        if (check.Failed)
            return check.Problem();
        if (await db.FocusTargets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct) is not { } target)
            return Results.NotFound();

        var plan = await ReadingPlan.LoadAsync(db, clock.GetUtcNow(), ct);
        var focus = input.Kind == RunKind.Focus;
        var sites = focus ? plan.Sites(target) : plan.SweepSites(target);
        var reason = !queue.ReadsSites ? "workerOff"
            : sites.Count == 0 ? "noSite"
            : !focus && await SweepDoneAsync(db, target, sites, plan, clock, ct) ? "sweepDone"
            : sites.All(s => plan.Free(s, input.Kind, atOnce: true) == 0) ? "dailyLimit"
            : !queue.Add(new Job(focus ? JobKind.Focus : JobKind.Sweep, id, AtOnce: focus)) ? "alreadyQueued"
            : null;
        return Results.Json(new RunQueuedDto(reason is null, reason), statusCode: StatusCodes.Status202Accepted);
    }

    /// <summary>Every site of the target has used its own pages for today.</summary>
    private static async Task<bool> SweepDoneAsync(
        AppDbContext db, FocusTarget target, IReadOnlyList<string> sites, ReadingPlan plan, TimeProvider clock, CancellationToken ct)
    {
        var dayStart = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        var used = await db.CollectionRuns.Where(r => r.Kind == RunKind.Sweep && r.FocusTargetId == target.Id && r.StartedAt >= dayStart)
            .GroupBy(r => r.SourceCode).Select(g => new { g.Key, Pages = g.Sum(r => r.PagesFetched) }).ToDictionaryAsync(g => g.Key, g => g.Pages, ct);
        return sites.All(code => used.GetValueOrDefault(code) >= plan.OwnSweepPages(target));
    }

    internal static async Task<FocusTargetDto> ToDtoAsync(AppDbContext db, int id, TimeProvider clock, CancellationToken ct) =>
        (await ToDtosAsync(db, db.FocusTargets.Where(t => t.Id == id), clock, ct)).Single();

    private static async Task<List<FocusTargetDto>> ToDtosAsync(AppDbContext db, IQueryable<FocusTarget> query, TimeProvider clock, CancellationToken ct)
    {
        var plan = await ReadingPlan.LoadAsync(db, clock.GetUtcNow(), ct);
        var sources = await db.Sources.AsNoTracking().ToDictionaryAsync(s => s.Code, ct);
        // All watched products share the sweep pages of a site.
        var sharing = (await db.FocusTargets.AsNoTracking().Where(t => t.Active).ToListAsync(ct)).SelectMany(plan.SweepSites).CountBy(s => s).ToDictionary();
        var targets = await query.AsNoTracking().OrderBy(t => t.Id).Select(t => new
        {
            Target = t,
            RuleIds = t.Rules.OrderBy(r => r.Id).Select(r => r.Id).ToList(),
            Matches = db.FocusMatches.Count(m => m.FocusTargetId == t.Id),
            NewDeals = db.CurrentDeals().Where(d => d.FocusTargetId == t.Id && d.Status == DealStatus.New)
                .Select(d => d.Listing!.DuplicateKey ?? d.ListingId.ToString()).Distinct().Count(),
            Sweeps = db.SweepStates.Where(s => s.FocusTargetId == t.Id).ToList(),
            // For sites without a total: where the run began that reached the end last time.
            LastEnds = t.SourceCodes.Select(code => new
            {
                Code = code,
                FirstPage = db.CollectionRuns
                    .Where(r => r.FocusTargetId == t.Id && r.SourceCode == code && r.Kind == RunKind.Sweep && r.StopReason == StopReason.EndOfResults)
                    .OrderByDescending(r => r.StartedAt).Select(r => r.FirstPage).FirstOrDefault(),
            }).ToList(),
        }).ToListAsync(ct);

        return [.. targets.Select(x => new FocusTargetDto(
            x.Target.Id, x.Target.Name, x.Target.Category, x.Target.CategoryCode, x.Target.SourceCodes, x.Target.Filters, x.Target.RefreshMinutes, x.RuleIds,
            x.Target.AlertsEnabled, x.Target.Active, x.Target.LastFocusRunAt,
            plan.NextFocusRun(x.Target),
            x.Matches, x.NewDeals,
            [.. x.Target.SourceCodes.Select(code => x.Sweeps.SingleOrDefault(s => s.SourceCode == code)).OfType<SweepState>()
                .Where(s => s.NextPage > 1 || s.LastFullPassAt is not null).Select(s => Coverage(s, plan, x.Target, sources[s.SourceCode], sharing.GetValueOrDefault(s.SourceCode), x.LastEnds.Single(e => e.Code == s.SourceCode).FirstPage))]))];
    }

    /// <param name="sharing">How many watched products take turns with the sweep pages of this site.</param>
    private static CoverageDto Coverage(SweepState s, ReadingPlan plan, FocusTarget target, Source source, int sharing, int? lastEndBeganAt)
    {
        var (own, ofSite) = (plan.OwnSweepPages(target), DailyPages.Quota(source.Code, source.DailyPageLimit, RunKind.Sweep));
        var cap = Math.Min(own, ofSite);
        // A pass that started again because a page was missing is at page 1 too, but it is not full.
        var full = s.NextPage == 1 && s.LastFullPassAt >= s.PassStartedAt;
        var pages = full ? s.TotalPages ?? 0 : s.NextPage - 1;
        var fitsInOneDay = s.TotalPages is { } all ? all <= cap : pages < cap && lastEndBeganAt is null or 1;
        decimal? percent = full ? 100 : s.TotalPages is > 0 ? Math.Min(100, Math.Round(100m * pages / s.TotalPages.Value, 1)) : null;
        return new CoverageDto(s.SourceCode, pages, s.TotalPages, s.TotalCount, percent, cap,
            s.TotalPages is { } total && cap > 0 && sharing > 0
                ? (int)Math.Max(Math.Ceiling((decimal)total / own), Math.Ceiling((decimal)total * sharing / ofSite)) : null,
            s.UpdatedAt, s.LastFullPassAt,
            SourceCodes.WithDirectChecks.Contains(s.SourceCode) || fitsInOneDay);
    }
}
