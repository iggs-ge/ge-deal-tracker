using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeDeals.Collectors;

/// <param name="Drafts">Different listings.</param>
/// <param name="Unreadable">Items without a required field.</param>
internal sealed record ReadPage(SitePage Site, IReadOnlyList<ListingDraft> Drafts, int Unreadable, DateTimeOffset ReadAt);

/// <summary>What every way of reading a site shares: the run in the log, one page, and what is learned from it.</summary>
internal sealed class PageReader(
    AppDbContext db, SiteClient client, SiteCategories categories, RawStore raw, TimeProvider clock, ILogger<PageReader> logger)
{
    private readonly ListingIngestor _ingestor = new(db, categories);

    /// <summary>One collection_runs row around the work for one source. Problems end up in the row and do not stop the other sources.</summary>
    public async Task<CollectionRun> RunAsync(CollectionRun run, Func<Task> work, CancellationToken ct)
    {
        run.StartedAt = clock.GetUtcNow();
        db.Add(run);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        try
        {
            if (run.Kind != RunKind.Shop) // shops write GEL
                await RateTable.LoadAsync(db, TbilisiTime.Today(clock), ct); // no request without a rate: prices could not be stored
            await work();
        }
        catch (Exception e)
        {
            run.Finish(e, ct);
            categories.Forget(); // it can hold rows that were not saved
            // An error of our own needs its whole exception to be fixed (handcraft.ge, docs/research/reading-check-2026-12-08.md).
            if (RunResult.IsInternal(e, ct))
                logger.LogError(e, "{Kind} run {Run} on {Source} ended as {Status}: {Error}", run.Kind, run.Id, run.SourceCode, run.Status, run.Error);
            else if (run.Status is RunStatus.Failed or RunStatus.Partial or RunStatus.Blocked)
                logger.LogWarning("{Kind} run {Run} on {Source} ended as {Status}: {Error}", run.Kind, run.Id, run.SourceCode, run.Status, run.Error);
            if (ct.IsCancellationRequested)
                throw;
        }
        finally
        {
            run.FinishedAt = clock.GetUtcNow();
            db.ChangeTracker.Clear();
            db.Update(run);
            await db.SaveChangesAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
        }
        return run;
    }

    /// <summary>fetch, scrub, keep the raw items, normalize. New site categories are in the context; the caller saves.</summary>
    public async Task<ReadPage> FetchAsync(CollectionRun run, ISiteConnector connector, ListQuery query, bool atOnce, CancellationToken ct)
    {
        run.FirstPage ??= query.Page;
        var answer = await client.SendAsync(connector.SourceCode, run.Kind, () => connector.ListRequest(query), ct, atOnce);
        run.PagesFetched++;
        var page = connector.ReadList(answer.Page);
        var now = clock.GetUtcNow();
        await raw.SaveAsync(connector.SourceCode, run.Id, $"p{query.Page}", now, page, ct);

        var drafts = new List<ListingDraft>();
        var unreadable = 0;
        foreach (var item in page.Items)
        {
            try
            {
                if (connector.Normalize(item, query.Catalog) is { } draft)
                    drafts.Add(draft);
            }
            catch (FormatException)
            {
                unreadable++;
            }
        }
        if (unreadable > 0 && unreadable == page.Items.Count)
            throw new FormatException("No item could be read.");

        return new ReadPage(page, await PlacedAsync(connector.SourceCode, drafts, query.SiteCategory, ct), unreadable, now);
    }

    /// <summary>Different listings, each with its place in the common tree. New site categories are in the context; the caller saves.</summary>
    /// <param name="siteCategory">The one they were read from. Null: not known.</param>
    public async Task<List<ListingDraft>> PlacedAsync(string sourceCode, IReadOnlyList<ListingDraft> drafts, string? siteCategory, CancellationToken ct)
    {
        await categories.LearnAsync(sourceCode, drafts.SelectMany(d => d.SitePath), ct);
        // What the listing says itself comes first, then the category it was read from.
        var from = categories.PlaceOf(sourceCode, siteCategory)?.Code;
        return [.. drafts.DistinctBy(d => d.ExternalId)
            .Select(d => d with { CategoryCode = categories.PlaceOf(sourceCode, d.SitePath.LastOrDefault()?.Id)?.Code ?? from })];
    }

    /// <summary>Adds the listings to the context and counts the page in the run. The caller saves, so everything of a page is one transaction.</summary>
    /// <param name="drafts">All of the page, or the ones that are stored.</param>
    public async Task<List<Sighting>> AddAsync(
        CollectionRun run, ISiteConnector connector, ListQuery query, ReadPage page, IReadOnlyList<ListingDraft> drafts, int heartbeatHours, CancellationToken ct)
    {
        var rates = await RateTable.LoadAsync(db, TbilisiTime.DayOf(page.ReadAt), ct);
        var sightings = await StoreAsync(run, query.Catalog, drafts, rates, heartbeatHours, page.ReadAt, SeenBy.App, ct);

        run.LastPage = query.Page;
        run.TotalPages = page.Site.TotalPages ?? run.TotalPages;
        run.ItemsSeen += page.Site.Items.Count;
        if (page.Unreadable > 0)
            run.Error = $"{page.Unreadable + (run.Error is { } error && int.TryParse(error.Split(' ')[0], out var before) ? before : 0)} items could not be read.";
        db.Update(run);
        return sightings;
    }

    /// <summary>Listings and their snapshots, what they teach about the site's values, and the counts in the run. The caller saves.</summary>
    public async Task<List<Sighting>> StoreAsync(
        CollectionRun run, SiteCatalog catalog, IReadOnlyList<ListingDraft> drafts, RateTable rates, int heartbeatHours, DateTimeOffset now, SeenBy seenBy, CancellationToken ct)
    {
        var sightings = await _ingestor.ApplyAsync(run.SourceCode, drafts, rates, heartbeatHours, now, seenBy, ct);
        await StoreOptionsAsync(run.SourceCode, catalog, sightings.SelectMany(s => s.Options), ct);
        run.NewCount += sightings.Count(s => s.IsNew);
        run.ChangedCount += sightings.Count(s => s.Changed);
        return sightings;
    }

    public Task BlockForLimitAsync(ISiteConnector connector, CancellationToken ct) =>
        client.BlockAsync(connector.SourceCode, StopKind.RateLimited, "The page says that the site is limiting requests.", ct);

    /// <summary>The sources that may be asked now.</summary>
    public async Task<Dictionary<string, Source>> UsableSourcesAsync(CancellationToken ct) =>
        await db.Sources.AsNoTracking().Where(s => s.Enabled && s.BlockedAt == null).InMarketsOn(await SettingsAsync(ct)).ToDictionaryAsync(s => s.Code, ct);

    public async Task<AppSettings> SettingsAsync(CancellationToken ct) =>
        (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();

    public async Task<SiteCatalog> CatalogAsync(ISiteConnector connector, CancellationToken ct)
    {
        var catalog = new SiteCatalog();
        foreach (var o in await db.CatalogOptions.AsNoTracking().Where(o => o.SourceCode == connector.SourceCode).ToListAsync(ct))
            catalog.AddStored(new SiteOption(o.Category, o.Field, o.Value, o.SourceValue, o.ParentValue));
        foreach (var option in connector.BuiltInOptions)
            catalog.AddBuiltIn(option);
        return catalog;
    }

    public async Task StoreOptionsAsync(string sourceCode, SiteCatalog catalog, IEnumerable<SiteOption> options, CancellationToken ct)
    {
        foreach (var option in options.Distinct())
        {
            switch (catalog.Learn(option))
            {
                case OptionChange.New:
                    db.Add(new CatalogOption
                    {
                        SourceCode = sourceCode, Category = option.Category, Field = option.Field, Value = option.Value,
                        SourceValue = catalog.SiteValue(option.Category, option.Field, option.Value, option.Parent) ?? "", ParentValue = option.Parent,
                    });
                    break;
                case OptionChange.Ambiguous:
                    // Loaded first, then read from Local, which also has the rows added on this page.
                    await db.CatalogOptions.Where(o => o.SourceCode == sourceCode && o.Field == option.Field && o.Value == option.Value).LoadAsync(ct);
                    foreach (var stored in db.CatalogOptions.Local.Where(o => o.SourceCode == sourceCode && o.Category == option.Category
                        && o.Field == option.Field && o.ParentValue == option.Parent && o.Value == option.Value))
                        stored.SourceValue = "";
                    break;
            }
        }
    }
}
