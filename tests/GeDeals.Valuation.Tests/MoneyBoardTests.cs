using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Tests;

/// <summary>My money (docs/PLAN_0.12.md, sections 10 and 15.2, DashboardMoneyTests): the numbers, from the flips as My purchases shows them.</summary>
public class MoneyBoardTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);
    private static readonly DateTimeOffset At = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly HashSet<string> NoCosts = [];

    /// <summary>A: 2 pieces for 338 ₾ with 20 ₾ of costs (179 ₾ each), one sold for 273 ₾ yesterday, hoped 283 ₾ each. B: a plan of 500 ₾.</summary>
    private static List<Flip> Sample() =>
    [
        new()
        {
            Id = 1, Title = "Kettle", Category = Categories.General, BuyPriceGel = 338, Pieces = 2, BoughtAt = Today.AddDays(-20), HopedPriceGel = 283,
            ActualCosts = [new() { Name = "Transport", AmountGel = 20 }], Sales = [new(Today.AddDays(-1), 1, 273, null)],
        },
        new() { Id = 2, Title = "Drone", Category = Categories.General, BuyPriceGel = 500, Planned = true, BoughtAt = Today.AddDays(5) },
    ];

    private static DashboardMoneyDto Of(IReadOnlyCollection<Flip> flips, int? days = null, decimal given = 2_000, ISet<string>? costsSet = null) =>
        MoneyBoard.Of(FlipResults.ToDto(flips, Today), given, costsSet ?? NoCosts, Today, days, At);

    [Fact]
    public void Tied_up_result_and_plans_against_the_budget_choice()
    {
        var money = Of(Sample());
        Assert.Equal((179m, 94m, 500m, 1, 1_821m), (money.TiedUp, money.Result, money.InPlans, money.Plans, money.RestOfChoice));
        Assert.Equal(money.Given, money.TiedUp + money.RestOfChoice);
        Assert.Equal((1, 1, 1), (money.Open, money.PiecesHeld, money.PiecesSold));
        // As the summary of My purchases.
        var summary = FlipResults.ToDto(Sample(), Today).Summary;
        Assert.Equal((summary.InvestedOpenGel, summary.RealProfitGel), (money.TiedUp, money.Result));
    }

    [Fact]
    public void Costs_are_set_by_the_purchase_or_by_its_category()
    {
        Assert.True(Of(Sample()).CostsSet); // its own costs
        var bare = Sample();
        bare[0].ActualCosts = [];
        Assert.False(Of(bare).CostsSet);
        Assert.True(Of(bare, costsSet: new HashSet<string> { Categories.General }).CostsSet);
        bare[0].SellingFeePct = 5;
        Assert.True(Of(bare).CostsSet);
    }

    [Fact]
    public void Waiting_counts_only_held_pieces_with_a_hoped_price()
    {
        // 283 for the piece left, minus its 179.
        Assert.Equal((104m, 0), (Of(Sample()).Waiting, Of(Sample()).NoHopedPrice));
        var flips = Sample();
        flips.Add(new() { Id = 3, Title = "Lamp", Category = Categories.General, BuyPriceGel = 100, BoughtAt = Today.AddDays(-2) });
        var money = Of(flips);
        Assert.Equal((104m, 1, 279m), (money.Waiting, money.NoHopedPrice, money.TiedUp));
    }

    [Fact]
    public void Waiting_takes_off_the_selling_fee()
    {
        var flips = Sample();
        flips[0].SellingFeePct = 10;
        // 283 less 10% is 254.70, minus 179.
        Assert.Equal(75.70m, Of(flips).Waiting);
    }

    [Fact]
    public void Without_a_hoped_price_nothing_is_waiting()
    {
        var flips = Sample();
        flips[0].HopedPriceGel = null;
        Assert.Equal(((decimal?)null, 1), (Of(flips).Waiting, Of(flips).NoHopedPrice));
    }

    [Fact]
    public void More_tied_up_than_the_budget_choice_leaves_a_rest_below_zero()
    {
        var flips = new List<Flip> { new() { Id = 1, Title = "Laptop", Category = Categories.Electronics, BuyPriceGel = 2_300, BoughtAt = Today.AddDays(-1) } };
        Assert.Equal(-300m, Of(flips).RestOfChoice);
    }

    [Fact]
    public void No_flips_give_zeros_and_empty_lists()
    {
        var money = Of([]);
        Assert.Equal((0m, 0m, 0m, 2_000m, (decimal?)null, 0), (money.TiedUp, money.Result, money.InPlans, money.RestOfChoice, money.Waiting, money.NoHopedPrice));
        Assert.Empty(money.Points);
        Assert.Empty(money.Holdings);
        Assert.True(money.CostsSet);
    }

    [Fact]
    public void The_period_limits_the_result_and_its_points_not_what_is_tied_up()
    {
        var flips = Sample();
        // Sold at once 40 days ago: 80 for 50.
        flips.Add(new() { Id = 3, Title = "Lamp", Category = Categories.General, BuyPriceGel = 50, SellPriceGel = 80, BoughtAt = Today.AddDays(-50), SoldAt = Today.AddDays(-40) });
        var all = Of(flips);
        Assert.Equal((124m, (int?)null, (DateOnly?)null), (all.Result, all.Days, all.From));
        Assert.Equal([new(Today.AddDays(-40), 30, 30), new(Today.AddDays(-1), 94, 124)], all.Points);

        var month = Of(flips, 30);
        Assert.Equal((94m, 1, 30, Today.AddDays(-30)), (month.Result, month.PiecesSold, month.Days!.Value, month.From!.Value));
        Assert.Equal([new MoneyPointDto(Today.AddDays(-1), 94, 94)], month.Points);
        Assert.Equal(all.TiedUp, month.TiedUp);
    }

    [Fact]
    public void Bought_and_sold_in_the_period_are_counted_in_pieces_and_lari_plans_are_not_bought()
    {
        var flips = Sample();
        // Bought 50 days ago and sold at once 40 days ago: 80 for 50.
        flips.Add(new() { Id = 3, Title = "Lamp", Category = Categories.General, BuyPriceGel = 50, SellPriceGel = 80, BoughtAt = Today.AddDays(-50), SoldAt = Today.AddDays(-40) });
        var all = Of(flips);
        Assert.Equal((2, 353m, 3, 388m), (all.PiecesSold, all.SoldFor, all.PiecesBought, all.BoughtFor));
        var month = Of(flips, 30);
        Assert.Equal((1, 273m, 2, 338m), (month.PiecesSold, month.SoldFor, month.PiecesBought, month.BoughtFor));
    }

    [Fact]
    public void Points_add_up_to_the_result_of_each_purchase_without_rounding_apart()
    {
        // 3 pieces for 100: one third each is 33.333…; three sales on three days.
        var flips = new List<Flip>
        {
            new()
            {
                Id = 1, Title = "Cups", Category = Categories.General, BuyPriceGel = 100, Pieces = 3, BoughtAt = Today.AddDays(-9),
                Sales = [new(Today.AddDays(-3), 1, 40, null), new(Today.AddDays(-2), 1, 40, null), new(Today.AddDays(-1), 1, 40, null)],
            },
        };
        var money = Of(flips);
        Assert.Equal(20m, money.Result);
        Assert.Equal(money.Result, money.Points[^1].Total);
        Assert.Equal(money.Points.Sum(p => p.Result), money.Points[^1].Total);
    }

    [Fact]
    public void Holdings_carry_days_left_and_direction_in_the_order_of_hold_or_sell()
    {
        var flips = FlipResults.ToDto(Sample(), Today);
        var hold = new FlipHoldDto(170, 170, false, false, HoldDirection.TooEarly, null, null, Today.AddDays(10), 4, 20, 179, 1);
        var items = flips.Items.Select(x => x.Id == 1 ? x with { Hold = hold, SellBy = Today.AddDays(4), BelowBreakEven = true } : x).ToList();
        var money = MoneyBoard.Of(flips with { Items = items }, 2_000, NoCosts, Today, null, At);
        var one = Assert.Single(money.Holdings);
        Assert.Equal(new MoneyHoldingDto(1, "Kettle", 179, 1, Today.AddDays(-20), Today.AddDays(4), 4, 20, true, HoldDirection.TooEarly, Today.AddDays(10), null, null), one);
    }

    [Fact]
    public void Holdings_carry_the_shop_prices_of_the_direction_and_none_without_a_shop_price()
    {
        var flips = FlipResults.ToDto(Sample(), Today);
        var hold = new FlipHoldDto(170, 170, false, false, HoldDirection.Falling, 500, 450, null, null, 20, 179, 1);
        var items = flips.Items.Select(x => x.Id == 1 ? x with { Hold = hold } : x).ToList();
        var one = Assert.Single(MoneyBoard.Of(flips with { Items = items }, 2_000, NoCosts, Today, null, At).Holdings);
        Assert.Equal((HoldDirection.Falling, (decimal?)500, (decimal?)450), (one.Direction, one.From, one.To));
        // No shop product (a second-hand car) or no shop price: nothing to follow, so no direction will ever come.
        var bare = Assert.Single(Of(Sample()).Holdings);
        Assert.Equal(((decimal?)null, (decimal?)null), (bare.From, bare.To));
    }
}
