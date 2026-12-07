using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

internal sealed class AdvisorService(AppDbContext db, TimeProvider clock) : IAdvisorService
{
    public Task<BuyPlanDto?> GetBuyPlanAsync(long listingId, CancellationToken ct) => BuyPlans.ForListingAsync(db, listingId, null, clock.GetUtcNow(), ct);

    public async Task<IReadOnlyList<ListingSummaryDto>> GetComparablesAsync(long listingId, int take, CancellationToken ct)
    {
        var group = await db.Listings.AsNoTracking().Where(x => x.Id == listingId).Select(x => x.Group).SingleOrDefaultAsync(ct);
        if (group is null)
            return [];
        var family = (await db.FamiliesAsync([group], clock.GetUtcNow(), await db.GetSettingsAsync(ct), ct))[group.FamilyKey];
        var listing = family.Members(group.Ordinal).Single(x => x.Id == listingId);
        return Markets.Closest(family.Stats(group.Ordinal, listing), listing.PriceGel, take);
    }

    public async Task<PagedDto<MarketGroupDto>> GetMarketGroupsAsync(string? category, string? search, int page, int pageSize, CancellationToken ct)
    {
        // Groups that lost all their listings stay for history, but there is nothing to see in them now.
        var query = db.ProductGroups.AsNoTracking().Where(g => (category == null || g.Category == category) && db.Listings.Any(x => x.GroupId == g.Id));
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Word by word and in plain letters: the stored names have the places as the Georgian sites write them, the customer sees them in Latin letters.
            var words = Grouping.Words(search).Split(' ').Select(WordAndItsMeaning).ToList();
            var names = await query.Select(g => new { g.Id, g.Name }).ToListAsync(ct);
            var found = names.Where(g => Grouping.Words(g.Name) is var name && words.All(forms => forms.Any(f => f != "" && name.Contains(f)))).Select(g => g.Id).ToList();
            query = query.Where(g => found.Contains(g.Id));
        }
        var settings = await db.GetSettingsAsync(ct);
        var total = await query.CountAsync(ct);
        var items = await (
                from g in query
                join m in db.LatestMarketPrices(query) on g.Id equals m.GroupId into rows
                from latest in rows.DefaultIfEmpty()
                orderby latest.MedianGel != null descending, (int?)latest.Comparables ?? 0 descending,
                    db.Listings.Count(x => x.GroupId == g.Id && x.Status == ListingStatus.Active) descending, g.Name, g.Id
                select new { Group = g, Latest = latest })
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var counts = await ItemCountsAsync(items.Select(x => x.Group), ct);
        var families = await db.FamiliesAsync(items.Select(x => x.Group), clock.GetUtcNow(), settings, ct);
        return new PagedDto<MarketGroupDto>([.. items.Select(x => GroupDto(x.Group, x.Latest, counts, families[x.Group.FamilyKey], settings))], total, page, pageSize);
    }

    /// <summary>"ჰიბრიდი" is "hybrid" in a name. One or two letters mean nothing.</summary>
    private static string[] WordAndItsMeaning(string word) =>
        [word, .. CategoryCatalog.All.SelectMany(c => c.Fields).SelectMany(f => f.Options ?? []).Where(o => word.Length > 2 && Grouping.Words(o.Georgian).Contains(word))
            .SelectMany(o => new[] { Grouping.Words(o.Label), Grouping.Words(o.Value) }).Distinct()];

    public async Task<MarketGroupDetailDto?> GetMarketGroupAsync(int groupId, int days, CancellationToken ct)
    {
        var group = await db.ProductGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Id == groupId, ct);
        if (group is null)
            return null;
        var settings = await db.GetSettingsAsync(ct);
        var family = (await db.FamiliesAsync([group], clock.GetUtcNow(), settings, ct)).GetValueOrDefault(group.FamilyKey);
        if (family is null || !family.Members(group.Ordinal).Any())
            return null;
        var from = TbilisiTime.Today(clock).AddDays(-days);
        var points = await db.MarketPrices.AsNoTracking().Where(m => m.GroupId == groupId && m.Day >= from)
            .OrderBy(m => m.Day).ToListAsync(ct);
        return new MarketGroupDetailDto(
            GroupDto(group, await LatestAsync(groupId, ct), await ItemCountsAsync([group], ct), family, settings),
            [.. points.Select(m => m.ToDto())]);
    }

    private MarketGroupDto GroupDto(ProductGroup group, MarketPrice? latest, Dictionary<int, int> counts, FamilyMarket family, AppSettings settings) =>
        Markets.GroupDto(group, family, counts.GetValueOrDefault(group.Id), latest?.TrendPct, settings, TbilisiTime.Today(clock));

    /// <summary>Active listings by group id, the same item once.</summary>
    private Task<Dictionary<int, int>> ItemCountsAsync(IEnumerable<ProductGroup> groups, CancellationToken ct)
    {
        var ids = groups.Select(g => (int?)g.Id).ToList();
        return db.Listings.Where(x => ids.Contains(x.GroupId) && x.Status == ListingStatus.Active).Where(ListingStale.NotStale(db, clock.GetUtcNow())).GroupBy(x => x.GroupId!.Value)
            .Select(g => new { g.Key, Count = g.Select(x => x.DuplicateKey ?? x.Id.ToString()).Distinct().Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
    }

    private Task<MarketPrice?> LatestAsync(int groupId, CancellationToken ct) =>
        db.MarketPrices.AsNoTracking().Where(m => m.GroupId == groupId).OrderByDescending(m => m.Day).FirstOrDefaultAsync(ct);
}
