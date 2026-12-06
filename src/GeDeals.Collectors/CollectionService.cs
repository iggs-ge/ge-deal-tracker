using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeDeals.Collectors;

/// <summary>Focus runs, sweeps, the slow reading of the whole market, and direct checks (docs/TECHNICAL.md, section 4).</summary>
internal sealed class CollectionService(
    AppDbContext db, IEnumerable<ISiteConnector> connectors, SiteClient client, PageReader reader, SiteCategories categories, RawStore raw,
    TimeProvider clock, ILogger<CollectionService> logger) : ICollectionService
{
    private const int MissedSweepsBeforeRemoval = 2;

    /// <summary>A sweep is complete only when it saw this share of the total the site reports.</summary>
    private const decimal CompleteShare = 0.98m;

    private readonly ListingIngestor _ingestor = new(db, categories);

    public async Task<CollectionResult> RunFocusTargetAsync(int focusTargetId, bool atOnce, CancellationToken ct)
    {
        var target = await db.FocusTargets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == focusTargetId, ct);
        if (target is null)
            return Result([]);
        DateTimeOffset? now = clock.GetUtcNow();
        await db.FocusTargets.Where(t => t.Id == focusTargetId).ExecuteUpdateAsync(s => s.SetProperty(t => t.LastFocusRunAt, now), ct);

        var settings = await reader.SettingsAsync(ct);
        var runs = new List<CollectionRun>();
        foreach (var (connector, source, siteCategories) in await SitesAsync(target, ct))
        {
            if (await client.FreeAsync(source, RunKind.Focus, atOnce, ct) == 0)
                continue;
            SourceCategory? category = null;
            if (siteCategories.Count > 0)
            {
                // One category a run, in turn.
                var before = await db.CollectionRuns.CountAsync(
                    r => r.Kind == RunKind.Focus && r.FocusTargetId == target.Id && r.SourceCode == connector.SourceCode, ct);
                category = siteCategories[before % siteCategories.Count];
            }
            var run = NewRun(RunKind.Focus, connector, target, category);
            runs.Add(await reader.RunAsync(run, () => ReadFocusAsync(run, connector, target, category, settings, atOnce, ct), ct));
        }
        return Result(runs);
    }

    public async Task<CollectionResult> SweepFocusTargetAsync(int focusTargetId, CancellationToken ct)
    {
        var target = await db.FocusTargets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == focusTargetId, ct);
        if (target is null)
            return Result([]);
        DateTimeOffset? now = clock.GetUtcNow();
        await db.FocusTargets.Where(t => t.Id == focusTargetId).ExecuteUpdateAsync(s => s.SetProperty(t => t.LastSweepAt, now), ct);

        var settings = await reader.SettingsAsync(ct);
        var segment = FocusFilters.Segment(target.Category, Filters(target));
        var dayStart = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        // Several categories of one site are read by the rotation, not here.
        var sites = (await SitesAsync(target, ct)).Where(s => s.Categories.Count <= 1).ToList();
        var runs = new List<CollectionRun>();
        foreach (var (connector, source, siteCategories) in sites)
        {
            var category = siteCategories.FirstOrDefault();
            var scopeKey = FocusFilters.Key(segment) + (category is null ? "" : "|" + category.ExternalId);
            var state = await db.SweepStates.AsNoTracking()
                .SingleOrDefaultAsync(s => s.FocusTargetId == target.Id && s.SourceCode == connector.SourceCode, ct);
            if (state?.ScopeKey != scopeKey)
                state = await RestartSweepAsync(target.Id, connector.SourceCode, scopeKey, ct);
            else if (state.LastFullPassAt >= dayStart)
                continue;

            var usedToday = await db.CollectionRuns
                .Where(r => r.Kind == RunKind.Sweep && r.FocusTargetId == target.Id && r.SourceCode == connector.SourceCode && r.StartedAt >= dayStart)
                .SumAsync(r => r.PagesFetched, ct);
            var pagesLeft = Math.Min(
                Math.Max(1, settings.SweepPagesPerDay / sites.Count) - usedToday, await client.FreeAsync(source, RunKind.Sweep, false, ct));
            if (pagesLeft <= 0)
                continue;
            var run = NewRun(RunKind.Sweep, connector, target, category);
            runs.Add(await reader.RunAsync(run, () => ReadSweepAsync(run, connector, target, segment, category, state, pagesLeft, settings, ct), ct));
        }
        return Result(runs);
    }

    public async Task<CollectionResult> RotateAsync(CancellationToken ct)
    {
        var settings = await reader.SettingsAsync(ct);
        if (!settings.RotationEnabled)
            return Result([]);
        var usable = await reader.UsableSourcesAsync(ct);
        var runs = new List<CollectionRun>();
        foreach (var connector in connectors.Where(c => usable.ContainsKey(c.SourceCode)))
        {
            var source = usable[connector.SourceCode];
            if (connector is MyMarketConnector && await ReadAnythingAsync(connector, source, settings, ct) is { } learning)
                runs.Add(learning);
            var pages = Math.Min(DailyPages.RotationSlice, await client.FreeAsync(source, RunKind.Rotation, false, ct));
            if (pages == 0)
                continue;
            await categories.LoadAsync(ct);
            var category = (await db.SourceCategories.AsNoTracking().Where(c => c.SourceCode == source.Code && c.Readable).ToListAsync(ct))
                .Where(c => categories.Tree.RotationEnabled(c.CategoryCode))
                .OrderBy(c => c.LastReadAt is not null).ThenBy(c => c.LastReadAt).ThenBy(c => c.ExternalId, StringComparer.Ordinal).FirstOrDefault();
            if (category is null)
                continue;
            var run = NewRun(RunKind.Rotation, connector, null, category);
            runs.Add(await reader.RunAsync(run, () => ReadSliceAsync(run, connector, category, pages, settings, ct), ct));
        }
        return Result(runs);
    }

    public async Task<CollectionResult> CheckMissingListingsAsync(CancellationToken ct)
    {
        var settings = await reader.SettingsAsync(ct);
        var dayStart = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        var notSeenSince = clock.GetUtcNow().AddDays(-settings.DirectCheckAfterDays);
        var usable = await reader.UsableSourcesAsync(ct);
        var runs = new List<CollectionRun>();
        foreach (var connector in connectors.Where(c => usable.ContainsKey(c.SourceCode) && c.DetailRequest("1") is not null))
        {
            var free = await client.FreeAsync(usable[connector.SourceCode], RunKind.Check, false, ct);
            var usedToday = await db.CollectionRuns
                .Where(r => r.Kind == RunKind.Check && r.SourceCode == connector.SourceCode && r.StartedAt >= dayStart).SumAsync(r => r.PagesFetched, ct);
            var listings = await db.Listings.AsNoTracking()
                .Where(l => l.SourceCode == connector.SourceCode && l.Status == ListingStatus.Active && l.LastSeen < notSeenSince
                    && (l.LastCheckedAt == null || l.LastCheckedAt < dayStart))
                .OrderByDescending(l => db.Flips.Any(f => f.ListingId == l.Id) || db.Deals.Any(d => d.ListingId == l.Id))
                .ThenBy(l => l.LastCheckedAt != null).ThenBy(l => l.LastCheckedAt).ThenBy(l => l.LastSeen)
                .Take(Math.Clamp(settings.DirectChecksPerSourcePerDay - usedToday, 0, free))
                .Select(l => new { l.Id, l.ExternalId })
                .ToListAsync(ct);
            if (listings.Count == 0)
                continue;
            var run = NewRun(RunKind.Check, connector, null, null);
            runs.Add(await reader.RunAsync(run, async () =>
            {
                foreach (var listing in listings)
                    await CheckAsync(run, connector, listing.Id, listing.ExternalId, settings, ct);
                run.Finish(RunStatus.Ok, StopReason.EndOfResults);
            }, ct));
        }
        return Result(runs);
    }

    public async Task<IReadOnlyList<int>> RefreshCatalogAsync(CancellationToken ct)
    {
        var refused = new List<int>();
        var settings = await reader.SettingsAsync(ct);
        var usable = await reader.UsableSourcesAsync(ct);
        var known = await db.Sources.Select(s => s.Code).ToListAsync(ct);
        foreach (var connector in connectors.Where(c => known.Contains(c.SourceCode)))
        {
            var catalog = await reader.CatalogAsync(connector, ct);
            await reader.StoreOptionsAsync(connector.SourceCode, catalog, connector.BuiltInOptions, ct);
            await categories.LearnAsync(connector.SourceCode, connector.BuiltInCategories, ct);
            await db.SaveChangesAsync(ct);
            if (connector is not MyMarketConnector || !usable.TryGetValue(connector.SourceCode, out var source))
                continue;
            var startedAt = clock.GetUtcNow();
            try
            {
                await TryAsync(connector, async () =>
                {
                    var answer = await client.SendAsync(connector.SourceCode, RunKind.Catalog, MyMarketConnector.LocationsRequest, ct);
                    await reader.StoreOptionsAsync(connector.SourceCode, catalog, MyMarketConnector.ReadLocations(answer.Page), ct);
                    await db.SaveChangesAsync(ct);
                });
                await TryAsync(connector, async () =>
                {
                    var answer = await client.SendAsync(connector.SourceCode, RunKind.Catalog, MyMarketConnector.CategoriesRequest, ct);
                    var list = MyMarketConnector.ReadCategories(answer.Page);
                    if (list.Count == 0)
                        throw new FormatException("There are no categories in the answer.");
                    await categories.LearnAsync(connector.SourceCode, list, ct);
                    var run = new CollectionRun
                    {
                        Kind = RunKind.Catalog, SourceCode = connector.SourceCode, StartedAt = startedAt, FinishedAt = clock.GetUtcNow(),
                        PagesFetched = 1, ItemsSeen = list.Count,
                    };
                    run.Finish(RunStatus.Ok, StopReason.EndOfResults);
                    db.Add(run);
                    await db.SaveChangesAsync(ct);
                });
            }
            catch (SiteBlockedException e)
            {
                // The site is stopped now, so this must be as visible as a refusal in any other run.
                var run = new CollectionRun { Kind = RunKind.Catalog, SourceCode = connector.SourceCode, StartedAt = startedAt, FinishedAt = clock.GetUtcNow() };
                run.Finish(e, ct);
                db.Add(run);
                await db.SaveChangesAsync(ct);
                refused.Add(run.Id);
                continue;
            }
            if (await ReadAnythingAsync(connector, source, settings, ct) is { Status: RunStatus.Blocked } stopped)
                refused.Add(stopped.Id);
        }
        return refused;
    }

    private async Task TryAsync(ISiteConnector connector, Func<Task> load)
    {
        try
        {
            await load();
        }
        catch (Exception e) when (e is SiteErrorException or SourceOffException or DailyLimitException or JsonException or FormatException)
        {
            logger.LogWarning("The catalog of {Source} could not be loaded ({Reason})", connector.SourceCode, e.GetType().Name);
            categories.Forget();
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// While the category list of the site was never read: once a day the newest goods of all its categories. Every item names its own.
    /// </summary>
    /// <returns>Null when that is not due.</returns>
    private async Task<CollectionRun?> ReadAnythingAsync(ISiteConnector connector, Source source, AppSettings settings, CancellationToken ct)
    {
        var dayStart = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        // The list itself has no page numbers.
        if (await db.CollectionRuns.AnyAsync(r => r.SourceCode == source.Code && r.Kind == RunKind.Catalog
                && (r.FirstPage == null ? r.Status == RunStatus.Ok : r.StartedAt >= dayStart), ct)
            || await client.FreeAsync(source, RunKind.Catalog, false, ct) == 0)
            return null;
        var run = NewRun(RunKind.Catalog, connector, null, null);
        return await reader.RunAsync(run, async () =>
        {
            var query = new ListQuery(Categories.General, new Dictionary<string, FilterValue>(), 1, await reader.CatalogAsync(connector, ct));
            await ReadPageAsync(run, connector, query, new Progress(), settings, false, null, ct);
            run.Finish(RunStatus.Ok, StopReason.PageCap);
        }, ct);
    }

    /// <summary>What one run has read until now.</summary>
    private sealed class Progress
    {
        /// <summary>Ids of all items.</summary>
        public HashSet<string> Seen { get; } = [];
        /// <summary>The first page of the pages in a row.</summary>
        public int? StartPage { get; set; }
        public int ItemsOnLastPage { get; set; }
    }

    /// <summary>Where a reading of many days is. The same for a sweep and for the slow reading of a site category.</summary>
    private sealed class Position
    {
        public required int NextPage { get; set; }
        public required int? TotalPages { get; set; }
        public required int? TotalCount { get; set; }
        public required DateTimeOffset? PassStartedAt { get; set; }
        public required DateTimeOffset? LastFullPassAt { get; set; }
        /// <summary>Puts the values into their row and the row into the context.</summary>
        public required Action<Position, DateTimeOffset> Store { get; init; }
    }

    private async Task ReadFocusAsync(
        CollectionRun run, ISiteConnector connector, FocusTarget target, SourceCategory? category, AppSettings settings, bool atOnce, CancellationToken ct)
    {
        var catalog = await reader.CatalogAsync(connector, ct);
        var filters = Filters(target);
        var read = new Progress();
        var unchangedInARow = 0;
        for (var page = 1; ; page++)
        {
            var query = new ListQuery(target.Category, filters, page, catalog, category?.ExternalId);
            var result = await ReadPageAsync(run, connector, query, read, settings, atOnce, null, ct);
            // Promoted listings come first whatever the sort is, so they say nothing about how far we are.
            foreach (var sighting in result.Sightings.Where(s => !s.Promoted))
                if (unchangedInARow < settings.FocusStopAfterUnchanged)
                    unchangedInARow = sighting.Unchanged ? unchangedInARow + 1 : 0;

            if (result.IsLast || unchangedInARow >= settings.FocusStopAfterUnchanged || page >= settings.FocusMaxPages)
            {
                run.Finish(RunStatus.Ok, result.IsLast ? StopReason.EndOfResults
                    : unchangedInARow >= settings.FocusStopAfterUnchanged ? StopReason.UnchangedRun : StopReason.PageCap);
                return;
            }
        }
    }

    private async Task ReadSweepAsync(
        CollectionRun run, ISiteConnector connector, FocusTarget target, Dictionary<string, FilterValue> segment, SourceCategory? category,
        SweepState state, int pagesLeft, AppSettings settings, CancellationToken ct)
    {
        var catalog = await reader.CatalogAsync(connector, ct);
        var read = new Progress();
        var position = new Position
        {
            NextPage = state.NextPage, TotalPages = state.TotalPages, TotalCount = state.TotalCount,
            PassStartedAt = state.PassStartedAt, LastFullPassAt = state.LastFullPassAt,
            Store = (p, now) =>
            {
                (state.NextPage, state.TotalPages, state.TotalCount) = (p.NextPage, p.TotalPages, p.TotalCount);
                (state.PassStartedAt, state.LastFullPassAt, state.UpdatedAt) = (p.PassStartedAt ?? now, p.LastFullPassAt, now);
                db.Update(state);
            },
        };
        while (true)
        {
            var query = new ListQuery(target.Category, segment, position.NextPage, catalog, category?.ExternalId);
            var result = await ReadPageAsync(run, connector, query, read, settings, false, position, ct);
            if (result.IsLast)
            {
                run.Complete = run.FirstPage == 1 && run.Error is null && read.Seen.Count > 0
                    && read.Seen.Count >= position.TotalCount.GetValueOrDefault() * CompleteShare;
                if (run.Complete)
                    await CountMissingAsync(run, target.Category, category, segment, read.Seen, ct);
                run.Finish(RunStatus.Ok, StopReason.EndOfResults);
                return;
            }
            if (--pagesLeft <= 0)
            {
                run.Finish(RunStatus.Ok, StopReason.PageCap);
                return;
            }
        }
    }

    private async Task ReadSliceAsync(
        CollectionRun run, ISiteConnector connector, SourceCategory category, int pages, AppSettings settings, CancellationToken ct)
    {
        // Before the first request, so that a category that always fails does not hold up the others.
        DateTimeOffset? startedAt = run.StartedAt;
        await db.SourceCategories.Where(c => c.SourceCode == category.SourceCode && c.ExternalId == category.ExternalId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastReadAt, startedAt), ct);

        var today = TbilisiTime.Today(clock);
        var catalog = await reader.CatalogAsync(connector, ct);
        var kind = categories.Tree.Nodes[category.CategoryCode].Category;
        var read = new Progress();
        var position = new Position
        {
            NextPage = category.NextPage, TotalPages = category.TotalPages, TotalCount = category.TotalCount,
            PassStartedAt = category.PassStartedAt, LastFullPassAt = category.LastFullPassAt,
            Store = (p, _) =>
            {
                (category.NextPage, category.TotalPages, category.TotalCount) = (p.NextPage, p.TotalPages, p.TotalCount);
                (category.PassStartedAt, category.LastFullPassAt) = (p.PassStartedAt, p.LastFullPassAt);
                // Only the position: name, place and switch can change while the slice is read.
                var row = db.Attach(category);
                foreach (var column in new[]
                {
                    nameof(SourceCategory.NextPage), nameof(SourceCategory.TotalPages), nameof(SourceCategory.TotalCount),
                    nameof(SourceCategory.PassStartedAt), nameof(SourceCategory.LastFullPassAt), nameof(SourceCategory.NewestReadOn),
                })
                    row.Property(column).IsModified = true;
            },
        };
        if (category.NewestReadOn != today && (pages >= 2 || position.NextPage == 1))
        {
            category.NewestReadOn = today;
            if (position.NextPage > 1) // else the pass begins with it anyway
            {
                await ReadPageAsync(run, connector, Query(1), read, settings, false, position, ct, isExtra: true);
                pages--;
            }
        }
        while (true)
        {
            if ((await ReadPageAsync(run, connector, Query(position.NextPage), read, settings, false, position, ct)).IsLast)
            {
                run.Finish(RunStatus.Ok, StopReason.EndOfResults);
                return;
            }
            if (--pages <= 0)
            {
                run.Finish(RunStatus.Ok, StopReason.PageCap);
                return;
            }
        }

        ListQuery Query(int page) => new(kind, new Dictionary<string, FilterValue>(), page, catalog, category.ExternalId);
    }

    private sealed record PageResult(IReadOnlyList<Sighting> Sightings, bool IsLast);

    /// <summary>Reads and stores one page. The run and the position are saved in the same transaction.</summary>
    /// <param name="isExtra">The newest page: the pass goes on where it was.</param>
    private async Task<PageResult> ReadPageAsync(
        CollectionRun run, ISiteConnector connector, ListQuery query, Progress read, AppSettings settings, bool atOnce, Position? position,
        CancellationToken ct, bool isExtra = false)
    {
        if (!isExtra)
            read.StartPage ??= query.Page;
        var page = await reader.FetchAsync(run, connector, query, atOnce, ct);

        // Items of other categories count as seen too: the site's total includes them.
        var newIds = page.Site.Items.Select(i => i[connector.IdField].Id()).OfType<string>().Count(read.Seen.Add);
        // Without a total, the end is a page that brings nothing new.
        var isLast = page.Site.Items.Count == 0 || (page.Site.TotalPages is { } total ? query.Page >= total : newIds == 0);
        if (page.Site.Items.Count == 0 && page.Site.RateLimited)
            await reader.BlockForLimitAsync(connector, ct); // it says nothing about the results, so the position stays
        if (isLast && position is not null && !IsEndCertain(connector, query.Page, page.Site.TotalPages ?? run.TotalPages ?? position.TotalPages, read))
        {
            await StayBeforeGapAsync(query.Page, position, read, page.ReadAt, ct);
            throw new SiteErrorException("The site returned nothing new although more results should follow.");
        }

        var sightings = await reader.AddAsync(run, connector, query, page, page.Drafts, settings.HeartbeatHours, ct);
        if (position is not null)
        {
            position.TotalPages = page.Site.TotalPages ?? position.TotalPages;
            position.TotalCount = page.Site.TotalCount ?? position.TotalCount;
            if (!isExtra)
            {
                read.ItemsOnLastPage = page.Site.Items.Count;
                position.NextPage = isLast ? 1 : query.Page + 1;
                if (query.Page == 1)
                    position.PassStartedAt = page.ReadAt;
                if (isLast)
                    (position.LastFullPassAt, position.PassStartedAt) = (page.ReadAt, page.ReadAt);
            }
            position.Store(position, page.ReadAt);
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        // The page was complete enough to use, but the site asks us to stop.
        if (page.Site.RateLimited)
            await reader.BlockForLimitAsync(connector, ct);
        return new PageResult(sightings, isLast);
    }

    /// <summary>
    /// A page without anything new can also be an error of the site. With a total, the page number says whether it is the end.
    /// Without one, the page before it must have been shorter than a full page. A run that starts at this page does not
    /// know the page before it, so it takes it as the end (such a run is never complete, so nothing is removed).
    /// </summary>
    private static bool IsEndCertain(ISiteConnector connector, int page, int? totalPages, Progress read) =>
        totalPages is { } total ? page >= total : page == read.StartPage || read.ItemsOnLastPage < connector.PageSize;

    /// <summary>
    /// The next run tries the same page again. When that brings nothing either, it starts again at page 1, which is not a full pass.
    /// </summary>
    private async Task StayBeforeGapAsync(int page, Position position, Progress read, DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        if (page == read.StartPage)
            (position.NextPage, position.PassStartedAt) = (1, now);
        position.Store(position, now);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// After a complete sweep: listings of the segment that were not in it are missing. On the second day in a row they are
    /// removed. Several targets can sweep the same listings, so the days count and not the sweeps.
    /// </summary>
    private async Task CountMissingAsync(
        CollectionRun run, string kind, SourceCategory? category, Dictionary<string, FilterValue> segment, HashSet<string> seen, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        var rates = await RateTable.LoadAsync(db, today, ct);
        // Only what the swept category of the site can contain: chairs say nothing about sofas.
        var places = category is null ? null : categories.Tree.WithDescendants(category.CategoryCode);
        var active = await db.Listings
            .Where(l => l.SourceCode == run.SourceCode && l.Category == kind && (places == null || places.Contains(l.CategoryCode)) && l.Status == ListingStatus.Active
                && l.DealType == DealType.Sale && l.LastSeen < run.StartedAt && (l.LastMissedOn == null || l.LastMissedOn < today))
            .ToListAsync(ct);
        foreach (var listing in active.Where(l => !seen.Contains(l.ExternalId) && FocusFilters.Matches(l, segment)))
        {
            listing.LastMissedOn = today;
            if (++listing.MissedSweeps < MissedSweepsBeforeRemoval)
                continue;
            _ingestor.MarkRemoved(listing, rates, now);
            run.RemovedCount++;
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task CheckAsync(CollectionRun run, ISiteConnector connector, long listingId, string externalId, AppSettings settings, CancellationToken ct)
    {
        // Before the request, so that a listing that always fails goes to the end of the queue.
        DateTimeOffset? checkedAt = clock.GetUtcNow();
        await db.Listings.Where(l => l.Id == listingId).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastCheckedAt, checkedAt), ct);

        var answer = await client.SendAsync(connector.SourceCode, RunKind.Check, () => connector.DetailRequest(externalId)!, ct);
        run.PagesFetched++;
        run.ItemsSeen++;
        var now = clock.GetUtcNow();
        var rates = await RateTable.LoadAsync(db, TbilisiTime.DayOf(now), ct);
        var listing = await db.Listings.SingleAsync(l => l.Id == listingId, ct);
        if (answer.Status == HttpStatusCode.NotFound)
        {
            _ingestor.MarkRemoved(listing, rates, now);
            run.RemovedCount++;
        }
        else if (connector.ReadDetail(answer.Page) is { } item && item[connector.IdField].Id() == externalId)
        {
            await raw.SaveAsync(connector.SourceCode, run.Id, $"id{externalId}", now, new SitePage([item], null, null), ct);
            if (TryNormalize(connector, item) is { } draft)
            {
                var sighting = (await _ingestor.ApplyAsync(connector.SourceCode, [draft], rates, settings.HeartbeatHours, now, SeenBy.App, ct)).Single();
                run.ChangedCount += sighting.Changed ? 1 : 0;
            }
            else
            {
                // It is there, but the detail answer lacks fields of the list: keep what we know.
                ListingIngestor.MarkSeen(listing, now);
            }
        }
        db.Update(run);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static ListingDraft? TryNormalize(ISiteConnector connector, JsonObject item)
    {
        try
        {
            return connector.Normalize(item, new SiteCatalog());
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private async Task<SweepState> RestartSweepAsync(int targetId, string sourceCode, string scopeKey, CancellationToken ct)
    {
        await db.SweepStates.Where(s => s.FocusTargetId == targetId && s.SourceCode == sourceCode).ExecuteDeleteAsync(ct);
        var now = clock.GetUtcNow();
        var state = new SweepState { FocusTargetId = targetId, SourceCode = sourceCode, ScopeKey = scopeKey, PassStartedAt = now, UpdatedAt = now };
        db.Add(state);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        return state;
    }

    /// <summary>
    /// The sites of the target that can be asked, with the categories to read there. No categories: the target has no place in the common
    /// tree and reads by its filters, where the site has a list of everything. A site whose category for the place is not known is left out
    /// (docs/TECHNICAL.md, section 4.10).
    /// </summary>
    private async Task<List<(ISiteConnector Connector, Source Source, IReadOnlyList<SourceCategory> Categories)>> SitesAsync(FocusTarget target, CancellationToken ct)
    {
        await categories.LoadAsync(ct);
        var usable = await reader.UsableSourcesAsync(ct);
        var allowed = target.SourceCodes.Intersect(CategoryCatalog.Get(target.Category).SourceCodes).ToList();
        return connectors.Where(c => usable.ContainsKey(c.SourceCode) && allowed.Contains(c.SourceCode))
            .Select(c => (Connector: c, Source: usable[c.SourceCode], Place: target.CategoryCode ?? (c.NeedsCategory ? PlaceOf(target) : null)))
            .Select(s => (s.Connector, s.Source, s.Place, Categories: s.Place is null ? [] : categories.Tree.ToRead(s.Place, s.Connector.SourceCode, categories.All)))
            .Where(s => s.Place is null || s.Categories.Count > 0).Select(s => (s.Connector, s.Source, s.Categories)).ToList();
    }

    private CollectionRun NewRun(RunKind kind, ISiteConnector connector, FocusTarget? target, SourceCategory? category) => new()
    {
        Kind = kind, SourceCode = connector.SourceCode, FocusTargetId = target?.Id, CategoryCode = category?.CategoryCode ?? (target is null ? null : PlaceOf(target)),
    };

    /// <summary>"Apple phones" from before the common tree has no place, and means phones when it names no subcategory.</summary>
    private static Dictionary<string, FilterValue> Filters(FocusTarget target) =>
        target.CategoryCode is not null || target.Category != Categories.Electronics
            || (target.Filters.TryGetValue("subcategory", out var chosen) && !FocusFilters.IsEmpty(chosen))
            ? target.Filters
            : new Dictionary<string, FilterValue>(target.Filters) { ["subcategory"] = new() { In = [MyMarketConnector.Phones] } };

    /// <summary>What a target without a place reads.</summary>
    private static string PlaceOf(FocusTarget target) =>
        Filters(target).GetValueOrDefault("subcategory")?.In is [MyMarketConnector.Phones] ? "phones"
            : CategoryTree.DefaultCode(target.Category, new ListingAttributes { PropertyType = target.Filters.GetValueOrDefault("propertyType")?.In is [var type] ? type : null });

    private static CollectionResult Result(List<CollectionRun> runs) =>
        new(runs.Select(r => r.Id).ToList(), runs.Sum(r => r.NewCount), runs.Sum(r => r.ChangedCount), runs.Sum(r => r.RemovedCount));
}
