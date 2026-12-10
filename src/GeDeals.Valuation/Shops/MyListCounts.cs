using GeDeals.Core.Dtos;

namespace GeDeals.Valuation.Shops;

/// <summary>What Home says of My list (docs/PLAN_0.12.md, section 5.2). "Cheaper" is the rule of the Home block "Cheaper now".</summary>
public static class MyListCounts
{
    /// <summary>On, and cheaper now than when it was tracked.</summary>
    public static bool IsCheaper(ShopTargetDto t) => t is { Active: true, StartPrice: { } start, Now.Price: var now } && (t.PerUnit ? now.UnitPrice : now.Price) < start;

    public static TodayListDto Of(IEnumerable<ShopTargetDto> targets)
    {
        var on = targets.Where(t => t.Active).ToList();
        return new(on.Count, on.Count(IsCheaper), on.Count(t => t.Reached));
    }
}
