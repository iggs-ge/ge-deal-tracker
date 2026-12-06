using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>The one calculation for buying new goods and selling them on (docs/PLAN_0.8.md, section 4.3). Fees are percents of what a buyer pays.</summary>
public static class ResaleMath
{
    public const decimal HighestFeePct = 50;

    public static decimal TiedUp(int pieces, decimal priceEach, decimal costs) => pieces * priceEach + costs;

    /// <summary>For one piece. Rounded up: one tetri less would be a loss.</summary>
    public static decimal BreakEven(int pieces, decimal tiedUp, decimal feePct) => Math.Ceiling(100 * tiedUp / pieces / (1 - feePct / 100)) / 100;

    /// <summary>What is left of so much money for so many of the pieces.</summary>
    public static decimal Result(decimal received, int sold, int pieces, decimal tiedUp, decimal feePct) => MarketMath.Round(received * (1 - feePct / 100) - tiedUp * sold / pieces);

    /// <summary>The saved costs of a category for these pieces.</summary>
    /// <param name="sellAt">The site where it is sold: its own costs count too. Null: not said, so they do not.</param>
    /// <returns>Also what cannot be worked out here: costs per m², and those that count only when selling on one site.</returns>
    public static (IReadOnlyList<ActualCost> Costs, decimal FeePct, IReadOnlyList<CostItem> NotCounted) Saved(CostProfile? profile, int pieces, decimal priceEach, string? sellAt = null)
    {
        var all = profile is { CostsSet: true } ? profile.Costs : [];
        var counted = all.FindAll(c => (c.SellSourceCode is null || c.SellSourceCode == sellAt) && c.Type != CostType.PerM2);
        return ([.. counted.Where(c => c.Type != CostType.PercentOfSell).Select(c => new ActualCost
            {
                Name = c.Name, AmountGel = MarketMath.Round(c.Type == CostType.Fixed ? c.Value * pieces : c.Value / 100 * pieces * priceEach),
            })], Math.Min(counted.Where(c => c.Type == CostType.PercentOfSell).Sum(c => c.Value), HighestFeePct), [.. all.Except(counted)]);
    }
}
