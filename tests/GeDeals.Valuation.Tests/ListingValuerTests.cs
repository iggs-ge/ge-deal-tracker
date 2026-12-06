using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

/// <summary>Rule version 4 (docs/TECHNICAL.md, section 7.3). All amounts are calculated by hand.</summary>
public class ListingValuerTests
{
    private static readonly MarketView Market20k = new(20000, 18500, 22500, 38, Confidence.Medium, 24, -1);
    /// <summary>With the fixed 800 of the worked example the most to pay is 15,250.</summary>
    private static readonly CostProfile Costs800 = Profile(Fixed(800));
    private static readonly CostProfile NotSet = new() { Category = Categories.Cars };

    private static ListingValuation Value(
        decimal? asking, MarketView? market = null, CostProfile? profile = null, Action<Listing>? change = null, AdHistory? ad = null, AppSettings? settings = null)
    {
        var x = Car(asking, change: change ?? (_ => { }));
        return ListingValuer.Value(x, market ?? Market20k, Costs.Saved(profile ?? Costs800, x.Attributes.PropertyType), settings ?? Settings, Now, ad ?? AdHistory.None);
    }

    /// <summary>Everything except the named amounts must be null.</summary>
    private static void OnlyMarket(ListingValuation v, bool withMax)
    {
        Assert.NotNull(v.MarketPriceGel);
        Assert.NotNull(v.MarketLowGel);
        Assert.NotNull(v.MarketHighGel);
        Assert.NotNull(v.BelowMarketPct);
        Assert.Equal(withMax, v.MaxBuyGel is not null);
        Assert.Equal(withMax, v.FirstOfferGel is not null);
        NoProfit(v);
    }

    private static void NoProfit(ListingValuation v) =>
        Assert.All(new[] { v.ExpectedResaleGel, v.RoomGel, v.CostsGel, v.NetProfitGel, v.TotalCostGel, v.RoiPct, v.Score, v.RoiFactor, v.SpeedFactor, v.ConfidenceFactor }, Assert.Null);

    // ---- the worked examples of the design document ----

    [Fact]
    public void Worked_example_a_car_at_14800()
    {
        var v = Value(14800, change: x => x.FirstSeen = Now.AddDays(-10));
        Assert.Equal((20000m, 18500m, 22500m, 26m), (v.MarketPriceGel!.Value, v.MarketLowGel!.Value, v.MarketHighGel!.Value, v.BelowMarketPct!.Value));
        Assert.Equal(17575, v.ExpectedResaleGel);
        Assert.Equal((14800m, 14050m), (v.MaxBuyGel!.Value, v.FirstOfferGel!.Value));
        Assert.Equal((2775m, 800m, 1975m, 15600m, 12.66m), (v.RoomGel!.Value, v.CostsGel!.Value, v.NetProfitGel!.Value, v.TotalCostGel!.Value, v.RoiPct!.Value));
        Assert.Equal((0.6330m, 0.9342m, 0.8m, 47.31m), (v.RoiFactor!.Value, v.SpeedFactor!.Value, v.ConfidenceFactor!.Value, v.Score!.Value));
        Assert.Equal((Verdict.Buy, Confidence.Medium, 38, true), (v.Verdict, v.Confidence, v.Comparables, v.CostsSet));
        Assert.Empty(v.Warnings);
    }

    [Fact]
    public void A_car_whose_side_of_the_wheel_is_not_said_is_never_a_good_deal()
    {
        for (var price = 8000; price <= 25000; price += 250)
            Assert.NotEqual(Verdict.Buy, Value(price, change: x => x.Attributes = x.Attributes with { RightHandDrive = null }).Verdict);
        var v = Value(14800, change: x => x.Attributes = x.Attributes with { RightHandDrive = null });
        Assert.Equal((Verdict.CheckFirst, null), (v.Verdict, v.NetProfitGel));
        Assert.Equal([WarningCode.WheelNotSaid], v.Warnings);
        Assert.Equal([WarningCode.DetailNotSaid, WarningCode.WheelNotSaid], Value(14800, Market20k with { AlikeByTitle = true }, change: x => x.Attributes = x.Attributes with { RightHandDrive = null }).Warnings);
        Assert.DoesNotContain(WarningCode.WheelNotSaid, Value(14800, change: x => { x.SourceCode = SourceCodes.AutoPapa; x.Attributes = x.Attributes with { RightHandDrive = null }; }).Warnings); // as before
    }

    [Fact]
    public void Worked_example_the_same_car_at_16500_only_at_a_lower_price()
    {
        var v = Value(16500);
        Assert.Equal((Verdict.Negotiate, 15250m, 14450m), (v.Verdict, v.MaxBuyGel!.Value, v.FirstOfferGel!.Value));
        OnlyMarket(v, withMax: true);
    }

    [Fact]
    public void Worked_example_at_13900_it_is_too_cheap_to_be_true()
    {
        var v = Value(13900);
        Assert.Equal((Verdict.CheckFirst, 30.5m), (v.Verdict, v.BelowMarketPct!.Value));
        Assert.Equal([WarningCode.SuspiciousPrice], v.Warnings);
        OnlyMarket(v, withMax: false);
        Assert.Equal(Verdict.Buy, Value(14001).Verdict); // 29.995%
        Assert.Equal(Verdict.CheckFirst, Value(14000).Verdict); // 30%
    }

    [Fact]
    public void Worked_example_unknown_mileage_is_a_doubt()
    {
        var v = Value(14800, change: x => x.Attributes = x.Attributes with { Mileage = null });
        Assert.Equal((Verdict.CheckFirst, 14800m), (v.Verdict, v.MaxBuyGel!.Value));
        Assert.Equal([WarningCode.UnknownMileage], v.Warnings);
        OnlyMarket(v, withMax: true);
    }

    [Fact]
    public void Worked_example_costs_that_are_not_set_are_unknown_not_zero()
    {
        var v = Value(14800, profile: NotSet);
        Assert.Equal((Verdict.Buy, false, 2775m), (v.Verdict, v.CostsSet, v.RoomGel!.Value));
        Assert.All(new[] { v.CostsGel, v.NetProfitGel, v.TotalCostGel, v.RoiPct }, Assert.Null);
        Assert.Equal([WarningCode.CostsNotSet], v.Warnings);
        // r = 2,775 / 14,800 - 0.10 = 0.0875, a part of 0.20: 0.4375. Times 0.934211 and 0.8 = 32.70
        Assert.Equal((0.4375m, 32.70m), (v.RoiFactor!.Value, v.Score!.Value));
        Assert.Equal(15950, Value(17000, profile: NotSet).MaxBuyGel); // 17,575 / 1.1 = 15,977.27

        var none = Value(14800, profile: Profile()); // "I have no costs"
        Assert.Equal((0m, 2775m, 14800m), (none.CostsGel!.Value, none.NetProfitGel!.Value, none.TotalCostGel!.Value));
    }

    [Fact]
    public void Worked_example_a_washing_machine_with_delivery()
    {
        static ListingValuation Machine(decimal asking)
        {
            var x = Goods("washing-machines", "Bosch", asking);
            return ListingValuer.Value(x, new(500, 452.50m, 552.50m, 20, Confidence.Medium, null, null), Costs.Saved(Profile(Fixed(50)), x.Attributes.PropertyType), Settings, Now, AdHistory.None);
        }
        var v = Machine(340);
        Assert.Equal((Verdict.Buy, 32m, 429.88m), (v.Verdict, v.BelowMarketPct!.Value, v.ExpectedResaleGel!.Value));
        Assert.Equal((39.88m, 390m, 10.22m), (v.NetProfitGel!.Value, v.TotalCostGel!.Value, v.RoiPct!.Value));
        Assert.Equal((340m, 320m), (v.MaxBuyGel!.Value, v.FirstOfferGel!.Value)); // 323 rounded down
        // The limit is 345.34, so 30.93% below, and 35.93% is too cheap.
        Assert.Equal(Verdict.Buy, Machine(320.36m).Verdict); // 35.928%
        Assert.Equal((Verdict.CheckFirst, WarningCode.SuspiciousPrice), (Machine(320).Verdict, Assert.Single(Machine(320).Warnings)));
        Assert.Equal(Verdict.Negotiate, Machine(346).Verdict);
    }

    // ---- the most to pay ----

    [Fact]
    public void Ten_percent_must_stay_and_a_higher_wish_lowers_the_maximum()
    {
        var wish = Profile(Fixed(800));
        wish.MinProfitGel = 2000; // 17,575 - 800 - 2,000 = 14,775 is less than 15,250
        Assert.Equal((Verdict.Negotiate, 14750m), (Value(14800, profile: wish).Verdict, Value(14800, profile: wish).MaxBuyGel!.Value));
        wish.MinProfitGel = 500; // 16,275: the 10% decide
        Assert.Equal(15250, Value(16000, profile: wish).MaxBuyGel);
        Assert.Equal(14550, Value(16000, settings: new() { MarginPct = 15 }).MaxBuyGel); // 16,775 / 1.15 = 14,586.96
    }

    [Fact]
    public void The_maximum_is_the_same_everywhere_and_never_above_the_asking_price()
    {
        Assert.Equal((Verdict.Buy, 15249m), (Value(15249).Verdict, Value(15249).MaxBuyGel!.Value)); // a good price is not rounded
        Assert.Equal((Verdict.Buy, 15250m), (Value(15250).Verdict, Value(15250).MaxBuyGel!.Value));
        Assert.Equal((Verdict.Negotiate, 15250m), (Value(15251).Verdict, Value(15251).MaxBuyGel!.Value));
    }

    [Theory]
    [InlineData(15250, Verdict.Buy)]
    [InlineData(16944, Verdict.Negotiate)] // 90% are 15,249.60
    [InlineData(16945, Verdict.Skip)] // 15,250.50
    [InlineData(20000, Verdict.Skip)]
    [InlineData(40000, Verdict.Skip)]
    [InlineData(2, Verdict.CheckFirst)]
    public void Verdict_by_price(int asking, Verdict expected) => Assert.Equal(expected, Value(asking).Verdict);

    [Fact]
    public void An_ordinary_price_gets_its_place_and_the_most_to_pay_for_selling_it_again()
    {
        var v = Value(21000);
        Assert.Equal((Verdict.Skip, -5m, 15250m, null), (v.Verdict, v.BelowMarketPct!.Value, v.MaxBuyGel!.Value, v.FirstOfferGel)); // an offer that far below is not advised
        NoProfit(v);

        OnlyMarket(Value(21000, Market20k with { Confidence = Confidence.Low }), withMax: false);
    }

    [Fact]
    public void Costs_above_the_resale_price_leave_nothing_to_pay()
    {
        var v = Value(19000, profile: Profile(Fixed(30000)));
        Assert.Equal((Verdict.Skip, null, null), (v.Verdict, v.MaxBuyGel, v.FirstOfferGel));
    }

    [Theory]
    [InlineData(99.9, 99)]
    [InlineData(100, 100)]
    [InlineData(4999, 4990)]
    [InlineData(5049, 5000)]
    [InlineData(49999, 49950)]
    [InlineData(50099, 50000)]
    public void Offers_are_rounded_down(double value, int expected) => Assert.Equal(expected, MarketMath.RoundDown((decimal)value));

    // ---- costs ----

    [Fact]
    public void Percentages_and_costs_of_one_site()
    {
        // resale 17,575. Costs: 300 + 50 for myauto + 2% of 14,000 + 3% of 17,575 = 1,157.25. The item of ssge does not count.
        var profile = Profile(Fixed(300), Fixed(50, "myauto"), Fixed(9999, "ssge"),
            new() { Name = "Tax", Type = CostType.PercentOfBuy, Value = 2 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 3 });
        var v = Value(14000, profile: profile);
        // limit: (17,575 x 0.97 - 350) / 1.12 = 14,908.71, which is 25.46% below. So 30.46% is too cheap and 30% is not.
        Assert.Equal((Verdict.Buy, 1157.25m, 2417.75m, 15157.25m, 15.95m), (v.Verdict, v.CostsGel!.Value, v.NetProfitGel!.Value, v.TotalCostGel!.Value, v.RoiPct!.Value));
        Assert.Equal(14900, Value(16000, profile: profile).MaxBuyGel);

        // The suggested site to sell on decides, not the site it is listed on.
        Assert.Equal(1107.25m, Value(14000, Market20k with { SellSource = "mymarket" }, profile).CostsGel);
        var x = Car(1);
        Assert.Equal(577.25m, Costs.Saved(profile, x.Attributes.PropertyType).Selling("myauto", 17575));
        Assert.Equal(527.25m, Costs.Saved(profile, x.Attributes.PropertyType).Selling("mymarket", 17575));
    }

    private static readonly CostItem Repair = new() { Name = "Repair", Type = CostType.PerM2, Value = 100 };

    [Fact]
    public void Costs_per_square_metre_of_a_flat()
    {
        // 50 m2: market 200,000, resale 3,700 x 50 x 0.95 = 175,750, repair 5,000, limit 170,750 / 1.1 = 155,227.
        var flat = Flat(150_000);
        var v = ListingValuer.Value(flat, new(4000, 3700, 4500, 20, Confidence.Medium, null, null), Costs.Saved(Profile(Repair), flat.Attributes.PropertyType), Settings, Now, AdHistory.None);
        Assert.Equal((Verdict.Buy, 200_000m, 185_000m, 225_000m), (v.Verdict, v.MarketPriceGel!.Value, v.MarketLowGel!.Value, v.MarketHighGel!.Value));
        Assert.Equal((5000m, 20750m, 155_000m), (v.CostsGel!.Value, v.NetProfitGel!.Value, v.TotalCostGel!.Value));
    }

    [Fact]
    public void A_saved_cost_per_square_metre_never_counts_for_land()
    {
        var plot = Property("land", 170_000, 600);
        var profile = Profile(Repair with { Value = 500 }, Fixed(1000)); // the repair of flats would be 300,000 on this plot
        var market = new MarketView(400, 380, 420, 20, Confidence.Medium, null, null);
        ListingValuation With(Costs costs) => ListingValuer.Value(plot, market, costs, Settings, Now, AdHistory.None);
        // resale 380 x 600 x 0.95 = 216,600, limit 215,600 / 1.1 = 196,000
        Assert.Equal((Verdict.CheckFirst, 170_000m), (With(Costs.Saved(profile, plot.Attributes.PropertyType)).Verdict, With(Costs.Saved(profile, plot.Attributes.PropertyType)).MaxBuyGel!.Value));
        // A fence that was entered for this plot does count: 195,600 - 10,000 = ... 216,600 - 1,000 - 36,000 = 179,600, / 1.1 = 163,272
        var fence = With(Costs.ForThisItem(profile, [Fixed(1000), Repair with { Name = "Fence", Value = 60 }]));
        Assert.Equal((Verdict.Negotiate, 163_200m), (fence.Verdict, fence.MaxBuyGel!.Value));
    }

    // ---- doubts: cheap, but not proven ----

    public static TheoryData<string> Doubts => ["MixedBuildings", "DetailNotSaid", "UnknownMileage", "OldAd", "MaybeGone"];

    [Theory]
    [MemberData(nameof(Doubts))]
    public void One_doubt_is_enough_for_check_first(string doubt)
    {
        var code = Enum.Parse<WarningCode>(doubt);
        var v = code switch
        {
            WarningCode.DetailNotSaid => Value(14800, Market20k with { AlikeByTitle = true }),
            WarningCode.UnknownMileage => Value(14800, change: x => x.Attributes = x.Attributes with { Mileage = 0 }),
            WarningCode.OldAd => Value(14800, change: x => x.FirstSeen = Now.AddDays(-91)),
            WarningCode.MaybeGone => Value(14800, change: x => x.LastSeen = Now.AddDays(-3.1)),
            _ => ValueFlat(150_000, x => x.Attributes = x.Attributes with { BuildingStatus = null }),
        };
        Assert.Equal((Verdict.CheckFirst, code), (v.Verdict, Assert.Single(v.Warnings, w => w != WarningCode.CostsNotSet)));
        OnlyMarket(v, withMax: true);
    }

    private static ListingValuation ValueFlat(decimal asking, Action<Listing>? change = null, MarketView? market = null)
    {
        var flat = Flat(asking, change: change);
        return ListingValuer.Value(flat, market ?? new(4000, 3700, 4500, 20, Confidence.Medium, null, null), Costs.Saved(Profile(), flat.Attributes.PropertyType), Settings, Now, AdHistory.None);
    }

    [Fact]
    public void Homes_need_the_same_known_kind_of_building()
    {
        Assert.Equal(Verdict.Buy, ValueFlat(150_000).Verdict);
        Assert.Equal(Verdict.CheckFirst, ValueFlat(150_000, market: new(4000, 3700, 4500, 20, Confidence.Medium, null, null, MixedBuildings: true)).Verdict);
    }

    [Theory]
    [InlineData("land")]
    [InlineData("commercial")]
    [InlineData("hotel")]
    public void What_may_be_built_or_the_state_of_a_shop_is_never_known(string type)
    {
        var v = ValueFlat(150_000, x => x.Attributes = new() { PropertyType = type, District = "ვაკე", BuildingStatus = "new" });
        Assert.Equal((Verdict.CheckFirst, WarningCode.MixedBuildings), (v.Verdict, Assert.Single(v.Warnings)));
    }

    [Fact]
    public void Low_confidence_is_no_proof_and_gives_no_maximum()
    {
        var market = Market20k with { Comparables = 14, Confidence = Confidence.Low };
        var cheap = Value(14800, market);
        Assert.Equal((Verdict.CheckFirst, Confidence.Low), (cheap.Verdict, cheap.Confidence));
        Assert.Equal([WarningCode.FewComparables], cheap.Warnings);
        OnlyMarket(cheap, withMax: false);
        Assert.Equal(Verdict.Negotiate, Value(16500, market).Verdict);
        OnlyMarket(Value(16500, market), withMax: false);
    }

    [Fact]
    public void An_old_ad_is_judged_by_its_posting_date_and_a_price_drop_makes_it_fresh()
    {
        Action<Listing> posted = x => (x.FirstSeen, x.SitePostedDate) = (Now.AddDays(-5), Now.AddDays(-91));
        Assert.Contains(WarningCode.OldAd, Value(14800, change: posted).Warnings);
        Assert.Contains(WarningCode.OldAd, Value(14800, change: posted, ad: new(1, Now.AddDays(-31))).Warnings);
        Assert.Equal(Verdict.Buy, Value(14800, change: posted, ad: new(1, Now.AddDays(-30))).Verdict);
        Assert.Equal(Verdict.Buy, Value(14800, change: x => x.FirstSeen = Now.AddDays(-90)).Verdict);
        Assert.Equal(Verdict.Buy, Value(14800, change: x => x.LastSeen = Now.AddDays(-3)).Verdict);
    }

    [Fact]
    public void Customs_not_cleared_is_a_fact_not_a_doubt()
    {
        var v = Value(14800, change: x => x.Attributes = x.Attributes with { CustomsCleared = false });
        Assert.Equal((Verdict.Buy, WarningCode.CustomsNotCleared), (v.Verdict, Assert.Single(v.Warnings)));
    }

    // ---- too cheap to be true ----

    [Fact]
    public void Property_is_too_cheap_from_30_percent_whatever_the_costs()
    {
        // Median 200,000, quarter 185,000, costs 12%: resale 175,750, limit 151,750 / 1.1 = 137,954, so 31.02% below.
        var flat = Flat(137_000);
        var v = ListingValuer.Value(flat, new(4000, 3700, 4500, 20, Confidence.Medium, null, null), Costs.Saved(Profile(Fixed(24_000)), flat.Attributes.PropertyType), Settings, Now, AdHistory.None);
        Assert.Equal((Verdict.CheckFirst, WarningCode.SuspiciousPrice), (v.Verdict, Assert.Single(v.Warnings)));
    }

    /// <summary>Seen with 13 big flats of Vake: a third asks far less than the middle one, so being far below the middle is nothing special.</summary>
    [Fact]
    public void A_home_that_costs_what_a_quarter_of_the_others_ask_is_not_too_cheap_to_be_true()
    {
        // The middle is 200,000, a quarter asks up to 135,000. Resale 128,250, limit 116,590: less than 90% of 136,000.
        var market = new MarketView(4000, 2700, 4200, 20, Confidence.Medium, null, null);
        var v = ValueFlat(136_000, market: market);
        Assert.Equal((Verdict.Skip, 32m), (v.Verdict, v.BelowMarketPct!.Value));
        Assert.Empty(v.Warnings);
        Assert.Equal((Verdict.CheckFirst, WarningCode.SuspiciousPrice), (ValueFlat(134_999, market: market).Verdict, Assert.Single(ValueFlat(134_999, market: market).Warnings)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    [InlineData(3000)]
    [InlineData(6000)]
    [InlineData(9000)]
    public void From_45_percent_below_nothing_is_ever_a_good_deal(int costs)
    {
        var profile = Profile(Fixed(costs));
        Assert.All(Enumerable.Range(0, 12).Select(i => Value(11000 - 500 * i, profile: profile)), v => Assert.Equal(Verdict.CheckFirst, v.Verdict));
    }

    [Fact]
    public void High_costs_move_the_limit_so_that_something_can_still_be_good()
    {
        // 17,575 - 3,000 = 14,575, / 1.1 = 13,250: 33.75% below. Too cheap is from 38.75%.
        Assert.Equal(Verdict.Buy, Value(12400, profile: Profile(Fixed(3000))).Verdict); // 38%
        Assert.Equal(Verdict.CheckFirst, Value(12250, profile: Profile(Fixed(3000))).Verdict); // 38.75%
    }

    // ---- first offer ----

    [Theory]
    [InlineData(29, 0, 14050)] // 5%
    [InlineData(30, 0, 13300)] // 10% = 13,320
    [InlineData(5, 1, 13300)]
    [InlineData(90, 0, 12550)] // 15% = 12,580
    [InlineData(5, 2, 12550)]
    public void The_longer_it_is_for_sale_the_lower_the_first_offer(int days, int drops, int expected) =>
        Assert.Equal(expected, Value(14800, change: x => x.FirstSeen = Now.AddDays(-days), ad: new(drops, drops > 0 ? Now.AddDays(-1) : null)).FirstOfferGel);

    [Fact]
    public void The_setting_is_the_smallest_discount() =>
        Assert.Equal((13000m, 12550m), // 12% = 13,024, and 15% stay 15%
            (Value(14800, settings: new() { FirstOfferPct = 12 }).FirstOfferGel!.Value, Value(14800, ad: new(2, Now), settings: new() { FirstOfferPct = 12 }).FirstOfferGel!.Value));

    // ---- no data ----

    [Fact]
    public void Without_enough_data_there_are_no_amounts_but_a_reason()
    {
        var v = Value(5000, new MarketView(null, 0, 0, 5, Confidence.None, null, null, NotEnoughReason.TooFew));
        Assert.Equal((Verdict.NotEnoughData, NotEnoughReason.TooFew, 5, Confidence.None), (v.Verdict, v.NotEnoughReason!.Value, v.Comparables, v.Confidence));
        Assert.All(new[] { v.MarketPriceGel, v.MarketLowGel, v.MarketHighGel, v.BelowMarketPct, v.MaxBuyGel, v.FirstOfferGel }, Assert.Null);
        NoProfit(v);
        Assert.Equal(Verdict.NoPrice, Value(null).Verdict);
    }

    [Fact]
    public void Goods_that_nothing_is_like_say_so()
    {
        ListingValuation Of(Listing x) => ListingValuer.Value(x, null, Costs.Saved(Profile(), x.Attributes.PropertyType), Settings, Now, AdHistory.None);
        Assert.Equal((Verdict.NotValued, NotEnoughReason.NotAlike), (Of(Goods("chairs", "კარგი სკამი", 50)).Verdict, Of(Goods("chairs", "კარგი სკამი", 50)).NotEnoughReason!.Value));
        Assert.Equal((Verdict.NotValued, null), (Of(Car(50)).Verdict, Of(Car(50)).NotEnoughReason));
        Assert.Equal((Verdict.NoPrice, null), (Of(Goods("chairs", "კარგი სკამი", null)).Verdict, Of(Goods("chairs", "კარგი სკამი", null)).NotEnoughReason)); // that is what the customer can ask for
        Assert.Equal(Verdict.NotValued, Of(Goods("chairs", "სკამების შეკეთება", null, change: x => x.DealType = DealType.Unknown)).Verdict);
        Assert.Null(Of(Goods("chairs", "კარგი სკამი", 50, change: x => x.DealType = DealType.Rent)).NotEnoughReason);
    }

    // ---- the customer's own prices ----

    [Fact]
    public void Own_prices_never_say_good_deal_but_give_the_most_to_pay()
    {
        var own = Market20k with { Confidence = Confidence.Low, Comparables = 5, Own = true };
        var v = Value(14800, own);
        Assert.Equal((Verdict.CheckFirst, 14800m, 14050m), (v.Verdict, v.MaxBuyGel!.Value, v.FirstOfferGel!.Value));
        Assert.Equal((17575m, 1975m, 35.48m), (v.ExpectedResaleGel!.Value, v.NetProfitGel!.Value, v.Score!.Value)); // 100 x 0.6330 x 0.9342 x 0.6
        Assert.Equal((Verdict.Negotiate, 15250m), (Value(16500, own).Verdict, Value(16500, own).MaxBuyGel!.Value));
        NoProfit(Value(14800, own, NotSet));
        Assert.Equal(14800, Value(14800, own, NotSet).MaxBuyGel);
        OnlyMarket(Value(13000, own), withMax: false); // 35% below: too cheap also here
        Assert.Equal((Verdict.Skip, 15250m, null), (Value(21000, own).Verdict, Value(21000, own).MaxBuyGel!.Value, Value(21000, own).FirstOfferGel));
        NoProfit(Value(21000, own));
    }

    [Fact]
    public void Prices_really_paid_need_no_negotiation_discount() =>
        // 18,500 paid: limit (18,500 - 800) / 1.1 = 16,090.9
        Assert.Equal((18500m, 16050m), (Value(14800, Market20k with { UnitResale = 18500, Own = true }).ExpectedResaleGel!.Value, Value(17000, Market20k with { UnitResale = 18500, Own = true }).MaxBuyGel!.Value));

    // ---- score and warnings ----

    [Theory]
    [InlineData(0.20, 14, 1, 1)]
    [InlineData(0.90, 5, 1, 1)]
    [InlineData(-0.10, 90, 0, 0.5)]
    [InlineData(0.10, 52, 0.5, 0.75)] // 52 is the middle of 14 and 90
    [InlineData(0.10, 400, 0.5, 0.5)]
    [InlineData(0.10, null, 0.5, 0.75)]
    public void Score_factors(double r, int? days, double roiFactor, double speedFactor) =>
        Assert.Equal(((decimal)roiFactor, (decimal)speedFactor, 0.6m), ListingValuer.Factors((decimal)r, days, Confidence.Low));

    [Fact]
    public void Warnings_at_their_limits()
    {
        Assert.Empty(Value(14800, Market20k with { Comparables = 15, DaysOnMarket = 60, TrendPct = -4.99m }).Warnings);
        Assert.Equal([WarningCode.SlowSeller, WarningCode.FallingPrices, WarningCode.FewComparables],
            Value(14800, Market20k with { Comparables = 14, DaysOnMarket = 60.1m, TrendPct = -5 }).Warnings);
        Assert.Empty(Value(14800, Market20k with { DaysOnMarket = null, TrendPct = null }).Warnings); // unknown is not slow
    }

    [Fact]
    public void Floors_are_named()
    {
        static WarningCode[] On(int floor, int? total) => [.. ValueFlat(200_000, x => x.Attributes = x.Attributes with { Floor = floor, TotalFloors = total }).Warnings];
        Assert.Equal([WarningCode.FirstFloor], On(1, 9));
        Assert.Equal([WarningCode.LastFloor], On(9, 9));
        Assert.Empty(On(5, 9));
        Assert.Empty(On(9, null));
    }

    // ---- believable as a whole ----

    /// <summary>Random prices around one value: by definition nothing is a bargain.</summary>
    private static List<Listing> RandomGroup(Random random, double spread) =>
        [.. Enumerable.Range(0, 40).Select(_ =>
        {
            var normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
            return Car(Math.Round(20000 * (decimal)Math.Exp(spread / 1.349 * normal)));
        })];

    private static Verdict Judge(FamilyMarket market, Listing x, CostProfile profile)
    {
        var s = market.Stats(2016, x);
        var view = new MarketView(s.Median, s.Low, s.High, s.Used.Count, s.Confidence, null, null, s.Reason);
        return ListingValuer.Value(x, view, Costs.Saved(profile, x.Attributes.PropertyType), Settings, Now, AdHistory.None).Verdict;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Random_prices_are_almost_never_good_deals(int costsPct)
    {
        var random = new Random(20270310);
        var profile = costsPct == 0 ? NotSet : Profile(new CostItem { Name = "All", Type = CostType.PercentOfBuy, Value = costsPct });
        var (good, all) = (0, 0);
        for (var i = 0; i < 1000; i++)
        {
            var group = RandomGroup(random, 0.10 + 0.30 * i / 999);
            var market = Market(group);
            foreach (var x in group.Take(10))
            {
                good += Judge(market, x, profile) == Verdict.Buy ? 1 : 0;
                all++;
            }
        }
        Assert.True(good < 0.05 * all, $"{good} of {all}");
    }

    [Fact]
    public void Planted_bargains_are_found()
    {
        var random = new Random(1);
        var found = 0;
        for (var i = 0; i < 100; i++)
        {
            var bargain = Car(14800); // 26% under 20,000, in groups with a spread of 0.15
            found += Judge(Market([bargain, .. RandomGroup(random, 0.15)]), bargain, NotSet) == Verdict.Buy ? 1 : 0;
        }
        Assert.True(found >= 90, $"{found} of 100");
    }
}
