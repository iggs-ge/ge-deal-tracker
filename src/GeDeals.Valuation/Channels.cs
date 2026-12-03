using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>
/// Where to buy and where to sell. Uses the group's own comparables only: neighbouring years would make a city look
/// cheap just because older cars are sold there.
/// </summary>
internal static class Channels
{
    private const int MinComparables = 3;

    /// <summary>Site + city + seller type, cheapest first (real estate: per m²).</summary>
    public static IReadOnlyList<ChannelDto> Buy(FamilyMarket family, int? ordinal) =>
    [
        .. Own(family.Stats(ordinal), ordinal)
            .GroupBy(x => (x.Listing.SourceCode, x.Listing.City, x.Listing.SellerType))
            .Where(g => g.Count() >= MinComparables)
            .Select(g => Channel(g.Key.SourceCode, g.Key.City, g.Key.SellerType, [.. g], null, null,
                family.ResaleTime(ordinal, x => (x.SourceCode, x.City, x.SellerType) == g.Key)))
            .OrderBy(c => c.MedianPerM2Gel ?? c.MedianGel).ThenByDescending(c => c.ListingCount),
    ];

    /// <summary>Site + city, highest expected net result first. The city of a home is part of its group, so that is one for each site.</summary>
    /// <param name="listing">For one listing: it is left out, and real estate prices are per m² times its area.</param>
    public static IReadOnlyList<ChannelDto> Sell(FamilyMarket family, int? ordinal, Costs costs, Listing? listing = null) =>
    [
        .. Own(family.StatsOfAllSites(ordinal, listing), ordinal)
            .GroupBy(x => (x.Listing.SourceCode, x.Listing.City))
            .Where(g => g.Count() >= MinComparables)
            .Select(g => Channel(g.Key.SourceCode, g.Key.City, null, [.. g], listing?.AreaM2, costs,
                family.ResaleTime(ordinal, x => (x.SourceCode, x.City) == g.Key)))
            .OrderByDescending(c => c.ExpectedNetGel).ThenByDescending(c => c.ListingCount),
    ];

    private static IEnumerable<Comparable> Own(MarketStats stats, int? ordinal) =>
        stats.Median is null ? [] : stats.Used.Where(x => x.Listing.Group!.Ordinal == ordinal);

    private static ChannelDto Channel(
        string source, string? city, SellerType? seller, List<Comparable> items, decimal? area, Costs? costs, ResaleTimeDto resaleTime)
    {
        var perM2 = items[0].Listing.Category == Categories.RealEstate;
        List<decimal> units = [.. items.Select(x => x.UnitPrice).Order()];
        // Without one listing a home has no area of its own: the total prices.
        List<decimal> prices = perM2 && area is null ? [.. items.Select(x => x.Listing.PriceGel!.Value).Order()] : units;
        var factor = perM2 ? area ?? 1 : 1;
        decimal? net = null;
        if (costs is not null)
        {
            var resale = factor * MarketMath.Percentile(prices, 0.25m) * (1 - costs.NegotiationPct / 100);
            net = MarketMath.Round(resale - costs.Selling(source, resale));
        }
        return new ChannelDto(source, city, seller, items.Count, MarketMath.Round(factor * MarketMath.Median(prices)),
            perM2 ? MarketMath.Round(MarketMath.Median(units)) : null, net, resaleTime);
    }
}
