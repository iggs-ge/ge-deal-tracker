using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;

namespace GeDeals.Valuation.Shops;

/// <summary>What one purchase may ask and what is left after the fee (docs/PLAN_0.9.md, section 5.3). For the pieces that are left.</summary>
/// <param name="Ask">The middle of the ads.</param>
/// <param name="Careful">The lower quartile less the negotiation, as in "Spend my budget".</param>
internal sealed record SecondHandAsk(decimal Ask, decimal AskLeftOver, decimal Careful, decimal CarefulLeftOver);

/// <summary>
/// The second-hand price (docs/PLAN_0.9.md, section 5.2): the rule of second-hand valuation (docs/PRODUCT.md, section 5) on the asked prices of private
/// ads of the same model. Shop-used ones are a line of their own. No number rather than a weak one.
/// </summary>
internal static class SecondHandPrices
{
    public const int Needed = 12;
    /// <summary>The middle half may spread over so much of the median.</summary>
    public const decimal MostSpread = 0.40m;
    /// <summary>Without a cost profile of the category.</summary>
    public static readonly decimal DefaultNegotiation = new CostProfile { Category = "" }.NegotiationPct;
    /// <summary>When the lower quarter of the ads asks more than this many times the new price, the ads are of another thing.</summary>
    public const decimal AnotherThing = 2;

    /// <param name="negotiationPct">Of the cost profile of the category.</param>
    /// <param name="newPrice">What a shop asks for a new one now. When even the lower quarter of the ads asks more than twice that, the ads are of another
    /// thing: a phone case of the kind phones has every word of the phones that it fits. A new one cheaper than the ads is the gap he looks for. Null: not known.</param>
    public static SecondHandDto For(UsedGoods used, ShopProduct product, string title, decimal negotiationPct, decimal? newPrice = null)
    {
        var none = new SecondHandDto(SecondHandState.NotComparable, 0, Needed, [], null, null, null, null, negotiationPct, null);
        if (!UsedGoods.Comparable(product))
            return none;
        var ads = used.Ads(product, title);
        var shops = used.Of(product, title);
        var found = Rule([.. ads.Select(a => a.Price)], negotiationPct, [.. ads.Select(a => a.Shop).Distinct()],
            shops.Count == 0 ? null : new(shops[0].Price, shops.Count, [.. shops.Select(s => s.Shop).Distinct()]));
        return found.Low > AnotherThing * newPrice ? none : found;
    }

    /// <param name="asked">Prices of private ads, each its own ad.</param>
    public static SecondHandDto Rule(IReadOnlyList<decimal> asked, decimal negotiationPct, IReadOnlyList<string> sources, ShopUsedLineDto? shopUsed)
    {
        SecondHandDto None(SecondHandState state) => new(state, asked.Count, Needed, sources, null, null, null, null, negotiationPct, shopUsed);
        if (asked.Count < Needed)
            return None(SecondHandState.TooFew);
        var sorted = asked.Order().ToList();
        var (low, middle, high) = (MarketMath.Percentile(sorted, 0.25m), MarketMath.Percentile(sorted, 0.5m), MarketMath.Percentile(sorted, 0.75m));
        if (middle <= 0 || (high - low) / middle > MostSpread)
            return None(SecondHandState.Spread);
        return new(SecondHandState.Known, asked.Count, Needed, sources, MarketMath.Round(low), MarketMath.Round(middle), MarketMath.Round(high),
            MarketMath.Round(low * (1 - negotiationPct / 100)), negotiationPct, shopUsed);
    }

    /// <summary>Null: no known price, or nothing left to sell.</summary>
    /// <param name="tiedUp">Of all pieces, with their costs.</param>
    public static SecondHandAsk? Ask(SecondHandDto? secondHand, int pieces, int piecesLeft, decimal tiedUp, decimal feePct) =>
        secondHand is { State: SecondHandState.Known, Middle: { } ask, Price: { } careful } && piecesLeft > 0
            ? new(ask, ResaleMath.Result(piecesLeft * ask, piecesLeft, pieces, tiedUp, feePct), careful, ResaleMath.Result(piecesLeft * careful, piecesLeft, pieces, tiedUp, feePct))
            : null;
}
