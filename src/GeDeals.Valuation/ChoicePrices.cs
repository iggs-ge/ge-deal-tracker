using GeDeals.Core.Catalog;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>
/// The normal price of what the customer chose, for the product page and the live check (docs/TECHNICAL.md, section 7.6). A choice such
/// as "Prius 2015-2018" holds several kinds. Their prices are never mixed into one.
/// </summary>
/// <param name="MostToPayGel">For the kind of the normal price.</param>
/// <param name="Channels">Null: no single kind to say it for.</param>
internal sealed record ChoicePrices(
    PriceRangeDto? NormalPrice, NotEnoughReason? Reason, decimal? MostToPayGel, IReadOnlyList<MarketGroupDto> Groups,
    IReadOnlyList<ChannelDto> WhereToBuy, IReadOnlyList<ChannelDto> WhereToSell, ResaleTimeDto ResaleTime, TrendDto Trend)
{
    public const int GroupsShown = 20;

    /// <param name="groups">The kinds in the choice with their number of items, the most first, not more than <see cref="GroupsShown"/>.</param>
    /// <param name="several">The choice holds more than one product, so there is no one price for it.</param>
    /// <param name="families">By family key.</param>
    /// <param name="trends">By group id.</param>
    public static ChoicePrices Of(
        CategoryNode node, IReadOnlyList<(ProductGroup Group, int Count)> groups, bool several, IReadOnlyDictionary<string, FamilyMarket> families,
        IReadOnlyDictionary<int, decimal?> trends, OwnPrices own, CategoryTree tree, CostProfile profile, AppSettings settings, DateOnly today)
    {
        var realEstate = node.Category == Categories.RealEstate;
        decimal? TrendOf(ProductGroup g) => trends.GetValueOrDefault(g.Id);
        IReadOnlyList<MarketGroupDto> lines = [.. groups.Select(g => Markets.GroupDto(g.Group, families[g.Group.FamilyKey], g.Count, TrendOf(g.Group), settings, today))];
        var nothing = new ChoicePrices(null, null, null, lines, [], [], FamilyMarket.ResaleTime(null, 0, 0, settings), FamilyMarket.Trend(null, 0, settings));
        if (several)
            return nothing;

        var priced = groups.FirstOrDefault(g => families[g.Group.FamilyKey].Stats(g.Group.Ordinal).Median is not null).Group;
        var ownAnswer = priced is not null ? null
            : groups.Where(g => families[g.Group.FamilyKey].Stats(g.Group.Ordinal).Reason == NotEnoughReason.TooFew)
                .Select(g => own.Alike(g.Group, families[g.Group.FamilyKey].All)).Concat(own.Answers(tree).Where(a => groups.All(g => g.Group.Name != a.GroupName))).FirstOrDefault(a => a?.Stats.Median is not null);
        var shown = priced ?? (groups.Count > 0 ? groups[0].Group : null);
        if (shown is null && ownAnswer is null)
            return nothing with { Reason = own.Count > 0 ? NotEnoughReason.TooFew : NotEnoughReason.NotAlike };

        var result = nothing;
        var costs = Costs.Saved(profile, CategoryTree.PropertyTypes.FirstOrDefault(t => t.Value == node.Code).Key);
        var stats = ownAnswer?.Stats;
        if (shown is not null)
        {
            var market = families[shown.FamilyKey];
            stats ??= market.Stats(shown.Ordinal);
            result = nothing with
            {
                WhereToBuy = Channels.Buy(market, shown.Ordinal), WhereToSell = Channels.Sell(market, shown.Ordinal, costs),
                ResaleTime = market.ResaleTime(shown.Ordinal), Trend = FamilyMarket.Trend(TrendOf(shown), market.HistoryDays, settings),
            };
        }
        if (stats!.Median is null)
            return result with { Reason = stats.Reason };
        var resale = ownAnswer?.UnitResale ?? stats.Low * (1 - costs.NegotiationPct / 100);
        return result with
        {
            NormalPrice = Markets.Range(ownAnswer?.GroupName ?? shown!.Name, stats, realEstate, ownAnswer),
            // For a home it depends on the area. A weak price is none to act on, unless the customer chose what it is based on.
            MostToPayGel = realEstate || (ownAnswer is null && stats.Confidence < Confidence.Medium) ? null
                : MarketMath.RoundDown(ListingValuer.Limit(resale, 0, costs.On(result.WhereToSell.FirstOrDefault()?.SourceCode ?? ""), settings)),
        };
    }
}
