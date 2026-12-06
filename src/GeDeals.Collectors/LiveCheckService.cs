using GeDeals.Collectors.Http;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>"Check now": reads one product at once (docs/TECHNICAL.md, section 4.13).</summary>
internal sealed class LiveCheckService(
    AppDbContext db, IEnumerable<ISiteConnector> connectors, SiteClient client, PageReader reader, SiteCategories categories, TimeProvider clock)
    : ILiveCheckService
{
    private static readonly TimeSpan ResultsLive = TimeSpan.FromHours(24), RecentFor = TimeSpan.FromMinutes(30);

    /// <summary>So many pages without a similar listing end a category.</summary>
    private const int EmptyPages = 2;

    public async Task<LiveCheckEstimateDto> EstimateAsync(ProductQuery query, CancellationToken ct)
    {
        query = Follows.Normalize(query);
        await categories.LoadAsync(ct);
        var now = clock.GetUtcNow();
        var sites = new List<LiveCheckSiteDto>();
        var seconds = 0.0;
        if (categories.Tree.Find(query.CategoryCode) is not null)
        {
            var maxPages = (await reader.SettingsAsync(ct)).LiveCheckMaxPages;
            var sources = await db.Sources.AsNoTracking().ToDictionaryAsync(s => s.Code, ct);
            foreach (var source in categories.Tree.SourceCodes(query.CategoryCode).Where(sources.ContainsKey).Select(code => sources[code]))
            {
                var free = await client.FreeAsync(source, RunKind.LiveCheck, false, ct);
                var reason = !source.Enabled ? "off"
                    : source.BlockedAt is not null ? "stopped"
                    : categories.Tree.ToRead(query.CategoryCode, source.Code, categories.All).Count == 0 ? "categoryUnknown"
                    : free == 0 ? "dailyLimit" : null;
                var pages = reason is null ? Math.Min(maxPages, free) : 0;
                seconds += pages * ((double)source.MinSecondsBetweenRequests * 1.25 + 2); // the pause has a random part, the answer takes time
                sites.Add(new LiveCheckSiteDto(source.Code, pages, free, source.DailyPageLimit, reason));
            }
        }
        var key = FocusFilters.Key(query.Filters);
        var since = now - RecentFor;
        var recent = (await db.LiveChecks.AsNoTracking()
                .Where(c => c.CategoryCode == query.CategoryCode && c.Status == LiveCheckStatus.Done && c.FinishedAt >= since)
                .OrderByDescending(c => c.Id).ToListAsync(ct))
            .FirstOrDefault(c => FocusFilters.Key(c.Filters) == key);
        return new LiveCheckEstimateDto(sites, sites.Sum(s => s.Pages), (int)Math.Ceiling(seconds), recent?.ToDto());
    }

    public async Task<CollectionResult> RunAsync(int liveCheckId, CancellationToken ct)
    {
        var check = await db.LiveChecks.AsNoTracking().SingleOrDefaultAsync(c => c.Id == liveCheckId && c.Status == LiveCheckStatus.Queued, ct);
        if (check is null)
            return new CollectionResult([], 0, 0, 0);
        DateTimeOffset? startedAt = clock.GetUtcNow();
        DateTimeOffset? expiresAt = check.Keep == KeepMode.Once ? startedAt + ResultsLive : null;
        await Checks(liveCheckId).ExecuteUpdateAsync(
            s => s.SetProperty(c => c.Status, LiveCheckStatus.Running).SetProperty(c => c.StartedAt, startedAt).SetProperty(c => c.ExpiresAt, expiresAt), ct);

        var runs = new List<CollectionRun>();
        string? problem = null;
        try
        {
            await categories.LoadAsync(ct);
            var settings = await reader.SettingsAsync(ct);
            var sites = categories.Tree.SourceCodes(check.CategoryCode).Intersect(check.SourceCodes).ToList();
            foreach (var connector in connectors.Where(c => sites.Contains(c.SourceCode)))
            {
                await Checks(liveCheckId).ExecuteUpdateAsync(s => s.SetProperty(c => c.CurrentSource, connector.SourceCode), ct);
                var (siteRuns, siteProblem) = await ReadSiteAsync(check, connector, settings, ct);
                runs.AddRange(siteRuns);
                problem ??= siteProblem;
            }
        }
        finally
        {
            // Also when the app closes: a check never stays "running".
            DateTimeOffset? finishedAt = clock.GetUtcNow();
            var closing = ct.IsCancellationRequested;
            await Checks(liveCheckId).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Status, c => c.StopRequested ? LiveCheckStatus.Stopped
                    : c.PagesRead > 0 && !closing ? LiveCheckStatus.Done : LiveCheckStatus.Failed)
                .SetProperty(c => c.CurrentSource, (string?)null).SetProperty(c => c.Problem, c => closing && !c.StopRequested ? "appClosed" : problem).SetProperty(c => c.FinishedAt, finishedAt),
                CancellationToken.None);
        }
        // The customer pressed "Save and follow" while the last page was read.
        if (await Checks(liveCheckId).AnyAsync(c => c.Keep == KeepMode.Follow, ct))
            await StoreAsync(liveCheckId, ct);
        return new CollectionResult([.. runs.Select(r => r.Id)], runs.Sum(r => r.NewCount), runs.Sum(r => r.ChangedCount), 0);
    }

    public async Task<int?> KeepAsync(int liveCheckId, int refreshMinutes, bool alerts, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var check = await db.LiveChecks.SingleOrDefaultAsync(c => c.Id == liveCheckId && (c.ExpiresAt == null || c.ExpiresAt > now), ct);
        if (check is null)
            return null;
        var target = await Follows.AddAsync(db, new ProductQuery(check.CategoryCode, check.Filters), check.Name, refreshMinutes, alerts, now, ct);
        (check.Keep, check.RefreshMinutes, check.ExpiresAt, check.FocusTarget) = (KeepMode.Follow, refreshMinutes, null, target);
        await db.SaveChangesAsync(ct);
        await StoreAsync(liveCheckId, ct);
        await transaction.CommitAsync(ct);
        return target.Id;
    }

    public async Task DeleteExpiredAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.LiveChecks.Where(c => c.ExpiresAt <= now && c.Status != LiveCheckStatus.Running).ExecuteDeleteAsync(ct); // with its listings
    }

    private IQueryable<LiveCheck> Checks(int id) => db.LiveChecks.Where(c => c.Id == id);

    /// <returns>What to tell the customer when the site did not give everything.</returns>
    private async Task<(List<CollectionRun> Runs, string? Problem)> ReadSiteAsync(LiveCheck check, ISiteConnector connector, AppSettings settings, CancellationToken ct)
    {
        var runs = new List<CollectionRun>();
        var source = (await reader.UsableSourcesAsync(ct)).GetValueOrDefault(connector.SourceCode);
        if (source is null)
            return (runs, await StopAsync(connector.SourceCode, ct));
        var free = await client.FreeAsync(source, RunKind.LiveCheck, false, ct);
        var pagesLeft = Math.Min(settings.LiveCheckMaxPages, free);
        if (pagesLeft == 0)
            return (runs, "dailyLimit");

        var kind = categories.Tree.Nodes[check.CategoryCode].Category;
        var similar = FocusFilters.Similar(kind, check.Filters);
        var siteCategories = categories.Tree.ToRead(check.CategoryCode, source.Code, categories.All);
        for (var i = 0; i < siteCategories.Count && pagesLeft > 0; i++)
        {
            var (category, share) = (siteCategories[i], (pagesLeft + siteCategories.Count - i - 1) / (siteCategories.Count - i));
            var run = new CollectionRun
            {
                Kind = RunKind.LiveCheck, SourceCode = source.Code, FocusTargetId = check.FocusTargetId, CategoryCode = category.CategoryCode,
            };
            runs.Add(await reader.RunAsync(run, () => ReadCategoryAsync(run, check.Id, connector, category, kind, similar, share, settings, ct), ct));
            pagesLeft -= run.PagesFetched;
            if (run.StopReason is StopReason.Interrupted)
                return (runs, null); // the customer stopped it, or switched the site off
            if (run.StopReason is StopReason.Blocked)
                return (runs, await StopAsync(source.Code, ct));
            if (run.StopReason is StopReason.DailyLimit)
                return (runs, "dailyLimit");
            if (run.StopReason is StopReason.Error)
                return (runs, "failed");
        }
        return (runs, pagesLeft == 0 && free < settings.LiveCheckMaxPages && runs[^1].StopReason == StopReason.PageCap ? "dailyLimit" : null);
    }

    private async Task<string?> StopAsync(string sourceCode, CancellationToken ct) =>
        await db.Sources.Where(s => s.Code == sourceCode && s.BlockedAt != null).Select(s => new { s.BlockedKind }).SingleOrDefaultAsync(ct) is { } stop
            ? stop.BlockedKind == StopKind.RateLimited ? "rateLimited" : "refused" : null;

    private async Task ReadCategoryAsync(
        CollectionRun run, int checkId, ISiteConnector connector, SourceCategory category, string kind, Dictionary<string, FilterValue> similar,
        int pages, AppSettings settings, CancellationToken ct)
    {
        var catalog = await reader.CatalogAsync(connector, ct);
        var seen = new HashSet<string>();
        var emptyPages = 0;
        for (var number = 1; ; number++)
        {
            var now = await Checks(checkId).Select(c => new { c.StopRequested, c.Keep }).SingleAsync(ct);
            if (now.StopRequested)
            {
                run.Finish(RunStatus.Ok, StopReason.Interrupted);
                return;
            }
            var query = new ListQuery(kind, similar, number, catalog, category.ExternalId);
            var page = await reader.FetchAsync(run, connector, query, false, ct);
            var newIds = page.Site.Items.Select(i => i[connector.IdField].Id()).OfType<string>().Count(seen.Add);
            var found = await SaveAsync(run, checkId, connector, query, page, now.Keep, similar, settings, ct);
            if (page.Site.RateLimited)
                await reader.BlockForLimitAsync(connector, ct);

            emptyPages = found ? 0 : emptyPages + 1;
            var isLast = page.Site.Items.Count == 0 || (page.Site.TotalPages is { } total ? number >= total : newIds == 0);
            if (isLast || emptyPages >= EmptyPages || number >= pages)
            {
                run.Finish(RunStatus.Ok, isLast || emptyPages >= EmptyPages ? StopReason.EndOfResults : StopReason.PageCap);
                return;
            }
        }
    }

    /// <summary>One transaction: the known listings, the rows of the check, and its progress.</summary>
    /// <returns>True when a listing of the page is similar to what the customer looks for.</returns>
    private async Task<bool> SaveAsync(
        CollectionRun run, int checkId, ISiteConnector connector, ListQuery query, ReadPage page, KeepMode keep, Dictionary<string, FilterValue> similar,
        AppSettings settings, CancellationToken ct)
    {
        var source = connector.SourceCode;
        var ids = page.Drafts.Select(d => d.ExternalId).ToList();
        var known = await db.Listings.Where(l => l.SourceCode == source && ids.Contains(l.ExternalId)).Select(l => l.ExternalId).ToListAsync(ct);
        var inCheck = await db.LiveCheckListings.Where(l => l.LiveCheckId == checkId && l.SourceCode == source && ids.Contains(l.ExternalId))
            .Select(l => l.ExternalId).ToListAsync(ct);
        var stored = page.Drafts.Where(d => keep == KeepMode.Follow || known.Contains(d.ExternalId)).ToList();
        var sightings = await reader.AddAsync(run, connector, query, page, stored, settings.HeartbeatHours, ct);
        var listings = sightings.Select(s => s.Listing).ToList();
        var rows = sightings.Select(s => new LiveCheckListing
        {
            LiveCheckId = checkId, SourceCode = source, ExternalId = s.Listing.ExternalId, Listing = s.Listing, SeenAt = page.ReadAt,
        }).ToList();

        var rates = await RateTable.LoadAsync(db, TbilisiTime.DayOf(page.ReadAt), ct);
        foreach (var draft in page.Drafts.Except(stored))
        {
            var data = ListingIngestor.Temporary(ListingIngestor.Placed(draft, null, categories.Tree), rates);
            listings.Add(data.ToListing(source, draft.ExternalId, page.ReadAt));
            rows.Add(new LiveCheckListing { LiveCheckId = checkId, SourceCode = source, ExternalId = draft.ExternalId, Data = data, SeenAt = page.ReadAt });
        }
        var added = rows.Where(r => !inCheck.Contains(r.ExternalId)).ToList(); // pages move while they are read
        db.AddRange(added);

        var check = await db.LiveChecks.SingleAsync(c => c.Id == checkId, ct);
        check.PagesRead++;
        check.ListingsRead += added.Count;
        check.NewCount += added.Count(r => !known.Contains(r.ExternalId));
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        return listings.Any(l => l.Category == query.Category && FocusFilters.Matches(l, similar));
    }

    /// <summary>Moves the temporary listings into the history. One that the app has met since keeps its newer state.</summary>
    private async Task StoreAsync(int liveCheckId, CancellationToken ct)
    {
        var rows = await db.LiveCheckListings.Where(l => l.LiveCheckId == liveCheckId && l.ListingId == null).ToListAsync(ct);
        var ids = rows.Select(r => r.ExternalId).ToList();
        var known = (await db.Listings.Where(l => ids.Contains(l.ExternalId)).ToListAsync(ct)).ToDictionary(l => (l.SourceCode, l.ExternalId));
        var ingestor = new ListingIngestor(db, categories);
        foreach (var row in rows)
        {
            var listing = known.GetValueOrDefault((row.SourceCode, row.ExternalId));
            if (listing is null)
                ingestor.AddSeen(listing = row.Data!.ToListing(row.SourceCode, row.ExternalId, row.SeenAt), row.Data.RateDay);
            (row.Listing, row.Data) = (listing, null);
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }
}
