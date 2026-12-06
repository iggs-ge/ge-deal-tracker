using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>Families and groups as the screens need them, calculated from the stored listings.</summary>
internal static class Markets
{
    /// <summary>By family key. Families without a listing are not there.</summary>
    public static async Task<Dictionary<string, FamilyMarket>> FamiliesAsync(
        this AppDbContext db, IEnumerable<ProductGroup> groups, DateTimeOffset now, AppSettings settings, CancellationToken ct)
    {
        var result = new Dictionary<string, FamilyMarket>();
        foreach (var kind in groups.GroupBy(g => g.Category))
        {
            var keys = kind.Select(g => g.FamilyKey).Distinct().ToList();
            foreach (var family in (await db.FamilyListings(kind.Key, keys).ToListAsync(ct)).GroupBy(x => x.Group!.FamilyKey))
                result.Add(family.Key, new FamilyMarket([.. family], now, settings));
        }
        return result;
    }

    public static IQueryable<Listing> FamilyListings(this AppDbContext db, string category, List<string> familyKeys) =>
        db.Listings.AsNoTracking().Include(x => x.Group).Include(x => x.Valuation).Where(x => x.Group!.Category == category && familyKeys.Contains(x.Group.FamilyKey));

    /// <summary>The numbers of one group now, without the trend, which needs the stored days.</summary>
    public static MarketPrice Row(FamilyMarket market, ProductGroup group, MarketStats stats, DateOnly today)
    {
        var resaleTime = market.ResaleTime(group.Ordinal);
        var row = new MarketPrice
        {
            GroupId = group.Id, Day = today, Basis = stats.Basis, Comparables = stats.Used.Count, Confidence = stats.Confidence,
            ActiveCount = market.Members(group.Ordinal).Count(x => x.Status == ListingStatus.Active), RemovedCount = resaleTime.RemovedCount,
            DaysOnMarket = resaleTime.Days,
        };
        if (stats.Median is null)
            return row;
        var totals = stats.Used.Select(x => x.Listing.PriceGel!.Value).Order().ToList();
        row.MedianGel = MarketMath.Round(MarketMath.Median(totals));
        row.P25Gel = MarketMath.Round(MarketMath.Percentile(totals, 0.25m));
        row.P75Gel = MarketMath.Round(MarketMath.Percentile(totals, 0.75m));
        row.MedianUsd = Dollars(x => x.PriceUsd);
        if (group.Category == Categories.RealEstate)
        {
            row.MedianPerM2Gel = MarketMath.Round(stats.Median.Value);
            row.P25PerM2Gel = MarketMath.Round(stats.Low);
            row.P75PerM2Gel = MarketMath.Round(stats.High);
            row.MedianPerM2Usd = Dollars(x => x.PriceUsd / x.AreaM2);
        }
        return row;

        decimal? Dollars(Func<Listing, decimal?> price)
        {
            var values = stats.Used.Select(x => price(x.Listing)).OfType<decimal>().Order().ToList();
            return values.Count == 0 ? null : MarketMath.Round(MarketMath.Median(values));
        }
    }

    /// <summary>One kind with its price now, or the reason why it has none.</summary>
    /// <param name="count">Active listings, the same item once.</param>
    public static MarketGroupDto GroupDto(
        ProductGroup group, FamilyMarket family, int count, decimal? trendPct, AppSettings settings, DateOnly today)
    {
        var stats = family.Stats(group.Ordinal);
        var row = Row(family, group, stats, today);
        row.TrendPct = trendPct;
        return new MarketGroupDto(
            group.Id, group.Name, group.Category, group.City, group.KeyAttributes, count, stats.Used.Count,
            stats.Median is null ? DataState.NotEnoughData : DataState.Ok, stats.Reason, stats.Median is null ? null : row.ToDto(),
            family.ResaleTime(group.Ordinal), FamilyMarket.Trend(trendPct, family.HistoryDays, settings));
    }

    /// <param name="own">When prices of the customer count too.</param>
    public static PriceRangeDto? Range(string groupName, MarketStats stats, bool perM2, OwnAnswer? own = null) =>
        stats.Median is null ? null : new PriceRangeDto(
            groupName, MarketMath.Round(stats.Low), MarketMath.Round(stats.Median.Value), MarketMath.Round(stats.High), perM2, own?.Basis ?? PriceBasis.Collected,
            stats.Used.Count, own?.Prices.Count ?? 0, stats.FromNeighbours, stats.Confidence);

    /// <summary>The collected ones that a price was compared with, the most similar prices first.</summary>
    public static IReadOnlyList<ListingSummaryDto> Closest(MarketStats stats, decimal? priceGel, int take) =>
        [.. stats.Used.Select(u => u.Listing).Where(x => x.SourceCode != OwnPrices.Source)
            .OrderBy(x => Math.Abs(x.PriceGel!.Value - (priceGel ?? stats.Median ?? 0))).Take(take).Select(x => x.ToSummaryDto())];
}
