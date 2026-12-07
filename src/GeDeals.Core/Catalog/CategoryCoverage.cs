using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Catalog;

/// <summary>
/// What the app sees of every part of the market, and how fresh it is. The category tree, the search, the product page and the live
/// check all take it from here, so that one category never has two answers (docs/TECHNICAL.md, section 4.12).
/// </summary>
public static class CategoryCoverage
{
    private const int SeenDays = 7, PassDays = 30, NearlyWholePct = 80;

    /// <returns>All nodes, parents before children, in the order to show.</returns>
    public static async Task<IReadOnlyList<CategoryNodeDto>> LoadAsync(AppDbContext db, CategoryTree tree, DateTimeOffset now, CancellationToken ct)
    {
        var sources = await db.Sources.AsNoTracking().ToDictionaryAsync(s => s.Code, ct);
        var health = await db.SourceHealthAsync(now, ct);
        var siteCategories = await db.SourceCategories.AsNoTracking().ToListAsync(ct);
        var rotation = ((await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new()).RotationEnabled;
        var inRotation = siteCategories.Where(c => rotation && c.Readable && tree.RotationEnabled(c.CategoryCode)).ToLookup(c => c.SourceCode);

        // A stale ad is shown, but it is not on sale as far as anyone can see (docs/PLAN_0.10.md, section 5.3).
        var (stopped, staleBefore) = ((await ListingStale.StoppedAsync(db, ct)).ToList(), now.AddDays(-ListingStale.Days));
        var listings = (await db.Listings.Where(l => l.CategoryCode != null).GroupBy(l => new { l.CategoryCode, l.SourceCode })
            .Select(g => new
            {
                g.Key.CategoryCode, g.Key.SourceCode,
                Active = g.Count(l => l.Status == ListingStatus.Active && l.DealType == DealType.Sale && (l.LastSeen >= staleBefore || !stopped.Contains(l.SourceCode))),
                NewAt = g.Max(l => l.FirstSeen), SeenAt = g.Max(l => l.LastSeen), SavedAt = g.Max(l => l.SavedAt),
            }).ToListAsync(ct)).ToLookup(l => l.CategoryCode!);
        // An item that is posted more than once counts once. Its copies can be at different places and on different sites.
        var onSale = db.Listings.Where(l => l.CategoryCode != null && l.DuplicateKey != null && l.Status == ListingStatus.Active && l.DealType == DealType.Sale).Where(ListingStale.NotStale(db, now));
        var repeated = onSale.GroupBy(l => l.DuplicateKey).Where(g => g.Count() > 1).Select(g => g.Key);
        var copies = (await onSale.Where(l => repeated.Contains(l.DuplicateKey)).Select(l => new { l.CategoryCode, l.DuplicateKey }).ToListAsync(ct)).ToLookup(l => l.CategoryCode!, l => l.DuplicateKey);
        var advice = (await db.Products.GroupBy(p => p.CategoryCode)
            .Select(g => new { g.Key, Good = g.Sum(p => p.GoodDealCount), Check = g.Sum(p => p.CheckFirstCount) }).ToListAsync(ct)).ToLookup(p => p.Key);
        // Also the runs of targets that were deleted since. A page that only said "slow down" is no reading.
        var reads = (await db.CollectionRuns.IgnoreQueryFilters()
            .Where(r => r.FinishedAt != null && r.PagesFetched > 0 && (r.Status == RunStatus.Ok || r.ItemsSeen > 0))
            .Select(r => new { r.SourceCode, Code = r.CategoryCode ?? r.FocusTarget!.CategoryCode, r.FinishedAt }).Where(r => r.Code != null)
            .GroupBy(r => new { r.SourceCode, r.Code }).Select(g => new { g.Key.SourceCode, g.Key.Code, At = g.Max(r => r.FinishedAt) })
            .ToListAsync(ct)).ToLookup(r => r.Code!);

        var result = new List<CategoryNodeDto>();
        Add(null);
        return result;

        void Add(string? parent)
        {
            foreach (var node in tree.Children(parent))
            {
                result.Add(Node(node));
                Add(node.Code);
            }
        }

        CategoryNodeDto Node(CategoryNode node)
        {
            var codes = tree.WithDescendants(node.Code);
            var stored = codes.SelectMany(c => listings[c]).ToList();
            var sites = tree.SourceCodes(node.Code).Where(sources.ContainsKey).Select(s => Site(node.Code, codes, sources[s])).ToList();
            var seen = stored.Where(l => l.SeenAt >= now.AddDays(-SeenDays)).Select(l => l.SourceCode).ToHashSet();
            var visible = sites.Any(s => CanRead(s.Health)
                && ((seen.Contains(s.SourceCode) && s.Percent >= NearlyWholePct) || s.LastFullPassAt >= now.AddDays(-PassDays)));
            return new CategoryNodeDto(
                node.Code, node.ParentCode, node.Category, node.LabelEn, node.LabelKa, node.Size, tree.IsMixed(node.Code),
                stored.Count == 0 ? MarketSight.NotYet : visible ? MarketSight.Visible : MarketSight.Partly,
                stored.Sum(l => l.Active) - codes.SelectMany(c => copies[c]).GroupBy(key => key).Sum(g => g.Count() - 1), codes.SelectMany(c => advice[c]).Sum(a => a.Good), codes.SelectMany(c => advice[c]).Sum(a => a.Check),
                stored.Max(l => (DateTimeOffset?)l.NewAt), node.RotationEnabled, sites);
        }

        CategorySiteDto Site(string code, string[] codes, Source source)
        {
            var read = tree.ToRead(code, source.Code, siteCategories);
            var known = read.Count > 0;
            var covered = read.Sum(PagesCovered);
            var totalPages = known && read.All(c => c.TotalPages is not null) ? read.Sum(c => c.TotalPages) : null;
            var goesOn = known && CanRead(health[source.Code].Health) && read.All(inRotation[source.Code].Contains);
            return new CategorySiteDto(
                source.Code, health[source.Code].Health, known, covered, totalPages,
                known && read.All(c => c.TotalCount is not null) ? read.Sum(c => c.TotalCount) : null,
                totalPages > 0 ? Math.Min(100, Math.Round(100m * covered / totalPages.Value, 1)) : null,
                // The categories of a site take turns, so the longest one decides.
                goesOn && totalPages is not null
                    ? DailyPages.DaysForFullPass(source.Code, source.DailyPageLimit, read.Max(c => c.TotalPages)!.Value, inRotation[source.Code].Count()) : null,
                codes.SelectMany(c => reads[c]).Where(r => r.SourceCode == source.Code).Max(r => r.At),
                codes.SelectMany(c => listings[c]).Where(l => l.SourceCode == source.Code).Max(l => l.SavedAt),
                known && read.All(c => c.LastFullPassAt is not null) ? read.Min(c => c.LastFullPassAt) : null,
                known ? null : tree.Wider(code, source.Code, siteCategories));
        }
    }

    private static bool CanRead(SourceHealth health) => health is not (SourceHealth.Blocked or SourceHealth.Off);

    /// <summary>All pages from the end of a pass until the next one begins.</summary>
    private static int PagesCovered(SourceCategory c) =>
        c.LastFullPassAt is not null && (c.PassStartedAt is null || c.LastFullPassAt >= c.PassStartedAt) ? c.TotalPages ?? 0 : c.NextPage - 1;

    /// <summary>How the sites are doing, with the number of runs that went wrong in the last 24 hours.</summary>
    public static async Task<IReadOnlyDictionary<string, (SourceHealth Health, int Errors)>> SourceHealthAsync(
        this AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        // A run that is still going, or was cut off when the app closed, says nothing about the site. Nor does a page that the user saved.
        var last = (await db.Sources.Select(s => db.CollectionRuns
                .Where(r => r.SourceCode == s.Code && r.Kind != RunKind.Import && r.Status != RunStatus.Running && r.Status != RunStatus.Interrupted)
                .OrderByDescending(r => r.Id).Select(r => new { r.SourceCode, r.Status, r.ItemsSeen }).FirstOrDefault()).ToListAsync(ct))
            .Where(r => r is not null).ToDictionary(r => r!.SourceCode, r => r!);
        var yesterday = now.AddHours(-24);
        var errors = await db.CollectionRuns
            .Where(r => r.StartedAt >= yesterday && (r.Status == RunStatus.Failed || r.Status == RunStatus.Partial || r.Status == RunStatus.Blocked))
            .GroupBy(r => r.SourceCode).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return (await db.Sources.AsNoTracking().ToListAsync(ct)).ToDictionary(s => s.Code, s =>
        {
            var (run, failed) = (last.GetValueOrDefault(s.Code), errors.GetValueOrDefault(s.Code));
            return (!s.Enabled ? SourceHealth.Off
                : s.BlockedAt is not null ? SourceHealth.Blocked
                : run is null ? SourceHealth.NeverRun
                : run.Status == RunStatus.Failed ? SourceHealth.Error
                : run.Status != RunStatus.Ok || run.ItemsSeen == 0 || failed > 0 ? SourceHealth.Warning
                : SourceHealth.Ok, failed);
        });
    }
}
