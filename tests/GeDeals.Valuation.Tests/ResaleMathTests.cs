using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Tests;

/// <summary>The examples of docs/PLAN_0.8.md, sections 4.3 and 4.4.</summary>
public class ResaleMathTests
{
    [Theory]
    [InlineData(2, 1049, 40, 5, 2138, 1125.27, 1150, 47)]
    [InlineData(2, 1269, 40, 5, 2578, 1356.85, 1700, 652)]
    [InlineData(3, 10, 0, 0, 30, 10, 12, 6)]
    [InlineData(3, 10, 1, 0, 31, 10.34, 10.34, 0.02)] // rounded up, or it would be a loss
    [InlineData(1, 100, 0, 50, 100, 200, 190, -5)]
    public void Money_tied_up_the_lowest_price_and_what_is_left(int pieces, double each, double costs, double fee, double tiedUp, double breakEven, double hoped, double left)
    {
        var tied = ResaleMath.TiedUp(pieces, (decimal)each, (decimal)costs);
        Assert.Equal(((decimal)tiedUp, (decimal)breakEven), (tied, ResaleMath.BreakEven(pieces, tied, (decimal)fee)));
        Assert.Equal((decimal)left, ResaleMath.Result(pieces * (decimal)hoped, pieces, pieces, tied, (decimal)fee));
    }

    [Fact]
    public void Saved_costs_are_worked_out_for_the_pieces()
    {
        static CostItem Cost(string name, CostType type, decimal value, string? site = null) => new() { Name = name, Type = type, Value = value, SellSourceCode = site };
        var profile = new CostProfile
        {
            Category = Categories.Electronics, CostsSet = true,
            Costs = [Cost("Transport", CostType.Fixed, 10), Cost("Bank", CostType.PercentOfBuy, 2), Cost("Fee", CostType.PercentOfSell, 5), Cost("Ad", CostType.Fixed, 25, SourceCodes.MyMarket), Cost("Repair", CostType.PerM2, 300)],
        };
        var (costs, fee, notCounted) = ResaleMath.Saved(profile, 2, 1049);
        Assert.Equal([("Transport", 20m), ("Bank", 41.96m)], costs.Select(c => (c.Name, c.AmountGel)));
        Assert.Equal((5m, "Ad Repair"), (fee, string.Join(' ', notCounted.Select(c => c.Name))));
        var tiedUp = ResaleMath.TiedUp(2, 1049, costs.Sum(c => c.AmountGel));
        Assert.Equal((2159.96m, 1136.83m), (tiedUp, ResaleMath.BreakEven(2, tiedUp, fee)));

        profile.CostsSet = false; // nothing was said yet
        Assert.Equal((0, 0m), ResaleMath.Saved(profile, 2, 1049) is var none ? (none.Costs.Count, none.FeePct) : default);
        Assert.Empty(ResaleMath.Saved(null, 1, 1).Costs);
    }

    private static readonly DateOnly Today = new(2027, 3, 10);

    private static Flip Two(params FlipSale[] sales) => new()
    {
        Id = 1, Title = "Styler", Category = Categories.Electronics, Pieces = 2, BuyPriceGel = 2538, BoughtAt = Today.AddDays(-20), SellingFeePct = 5,
        ActualCosts = [new() { Name = "Transport", AmountGel = 40 }], Sales = [.. sales],
    };

    private static FlipSale Sale(int pieces, decimal amount, int daysAgo = 1) => new(Today.AddDays(-daysAgo), pieces, amount, null);

    [Fact]
    public void A_part_that_was_sold_has_its_own_result()
    {
        Assert.Equal((null, 2, 1356.85m), FlipResults.ToDto(Two(), Today) is var none ? (none.RealProfitGel, none.PiecesLeft, none.BreakEvenGel) : default);
        var one = FlipResults.ToDto([Two(Sale(1, 1700))], Today);
        Assert.Equal((326m, 1), (one.Items[0].RealProfitGel!.Value, one.Items[0].PiecesLeft));
        Assert.Equal((1289m, 326m, 1, 0), (one.Summary.InvestedOpenGel, one.Summary.RealProfitGel, one.Summary.OpenCount, one.Summary.SoldCount));
        var all = FlipResults.ToDto([Two(Sale(1, 1700), Sale(1, 1700))], Today);
        Assert.Equal((652m, 0m, 0, 1), (all.Summary.RealProfitGel, all.Summary.InvestedOpenGel, all.Summary.OpenCount, all.Summary.SoldCount));
    }

    [Fact]
    public void Shops_that_ask_less_than_the_break_even_are_named()
    {
        Assert.True(FlipResults.ToDto(Two(), Today, new("iPlus", 1200, Today)).BelowBreakEven);
        Assert.False(FlipResults.ToDto(Two(), Today, new("iPlus", 1400, Today)).BelowBreakEven);
        Assert.False(FlipResults.ToDto(Two(), Today).BelowBreakEven);
    }

    [Fact]
    public void A_plan_is_in_no_sum()
    {
        Flip[] bought = [Two(Sale(1, 1700)), Two(Sale(2, 3400))];
        var plan = Two();
        (plan.Planned, plan.ExpectedProfitGel, plan.Evidence) = (true, 500, new(ResellReason.SeenBefore, 1, null, null));
        var (without, with) = (FlipResults.ToDto(bought, Today).Summary, FlipResults.ToDto([.. bought, plan], Today).Summary);
        Assert.Equal((without.OpenCount, without.SoldCount, without.InvestedOpenGel, without.RealProfitGel, without.AverageDaysHeld), (with.OpenCount, with.SoldCount, with.InvestedOpenGel, with.RealProfitGel, with.AverageDaysHeld));
        Assert.Equal((0, 0), (with.Accuracy.Count, with.Reasons.Count));
    }

    [Fact]
    public void How_purchases_for_one_reason_ended_is_said_from_five_on()
    {
        Flip For(ResellReason reason, decimal received)
        {
            var flip = Two(Sale(2, received));
            (flip.SellPriceGel, flip.SoldAt, flip.Evidence) = (received, Today, new(reason, 1, null, null));
            return flip;
        }
        var five = Enumerable.Range(0, 5).Select(i => For(ResellReason.OtherShop, i < 4 ? 3400 : 1000)).ToList();
        Assert.Equal(new(ResellReason.OtherShop, 5, 4), Assert.Single(FlipResults.ToDto([.. five, For(ResellReason.SeenBefore, 3400)], Today).Summary.Reasons));
        Assert.Empty(FlipResults.ToDto(five[1..], Today).Summary.Reasons);
    }
}
