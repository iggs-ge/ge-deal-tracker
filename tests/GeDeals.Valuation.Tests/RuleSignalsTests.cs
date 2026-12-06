using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class RuleSignalsTests
{
    private static readonly ListingValuation Valued = new() { BelowMarketPct = 17.5m, Comparables = 38, NetProfitGel = 1700, CostsSet = true, Confidence = Confidence.Medium, Verdict = Verdict.Skip };

    private static ListingSnapshot Snap(double daysAgo, decimal? price, string currency = "GEL", decimal rate = Rate) => new()
    {
        SeenAt = Now.AddDays(-daysAgo), Price = price, Currency = price is null ? null : currency,
        PriceUsd = currency == "USD" ? price : price / rate, PriceGel = currency == "USD" ? price * rate : price,
    };

    private static Reason? Test(RuleSignal signal, decimal? value, Listing? listing = null, ListingValuation? valuation = null,
        decimal? daysOnMarket = null, int? days = null, SellerType? seller = null, params ListingSnapshot[] snapshots) =>
        RuleSignals.Test(new RuleCondition { Signal = signal, Value = value, Days = days, Seller = seller },
            new RuleFacts(listing ?? Car(16500), valuation, new MarketPrice { DaysOnMarket = daysOnMarket }, snapshots, Now));

    [Fact]
    public void Below_market()
    {
        var reason = Test(RuleSignal.BelowMarketPct, 17.5m, valuation: Valued)!;
        Assert.Equal("17.5% below the normal price of 38 similar listings", reason.Text);
        Assert.Equal((17.5m, 17.5m, 38), (reason.Value!.Value, reason.Threshold!.Value, reason.Comparables!.Value));
        Assert.Null(Test(RuleSignal.BelowMarketPct, 17.6m, valuation: Valued));
        Assert.Null(Test(RuleSignal.BelowMarketPct, 0, valuation: new ListingValuation()));
        Assert.Null(Test(RuleSignal.BelowMarketPct, 0));
        Assert.Null(Test(RuleSignal.BelowM2MedianPct, 10, valuation: Valued)); // not real estate
        Assert.Contains("per m²", Test(RuleSignal.BelowM2MedianPct, 10, Flat(1), Valued)!.Text);
    }

    [Theory]
    [InlineData(Confidence.Low)]
    [InlineData(Confidence.Medium, WarningCode.SuspiciousPrice)]
    public void Below_market_needs_enough_similar_ones_and_a_believable_price(Confidence confidence, params WarningCode[] warnings)
    {
        var v = new ListingValuation { BelowMarketPct = 40, Confidence = confidence, Warnings = [.. warnings] };
        Assert.Null(Test(RuleSignal.BelowMarketPct, 12, valuation: v));
        Assert.Null(Test(RuleSignal.BelowM2MedianPct, 12, Flat(1), v));
    }

    [Theory]
    [InlineData(true, Verdict.Buy, Confidence.Medium)]
    [InlineData(true, Verdict.CheckFirst, Confidence.Medium, WarningCode.MixedBuildings, WarningCode.CostsNotSet)]
    [InlineData(true, Verdict.CheckFirst, Confidence.High, WarningCode.AlikeByTitle, WarningCode.FirstFloor)]
    [InlineData(false, Verdict.CheckFirst, Confidence.High, WarningCode.DetailNotSaid)]
    [InlineData(false, Verdict.CheckFirst, Confidence.Low, WarningCode.MixedBuildings)]
    [InlineData(false, Verdict.CheckFirst, Confidence.Medium, WarningCode.MixedBuildings, WarningCode.SuspiciousPrice)]
    [InlineData(false, Verdict.CheckFirst, Confidence.Medium, WarningCode.UnknownMileage)]
    [InlineData(false, Verdict.CheckFirst, Confidence.Medium, WarningCode.MixedBuildings, WarningCode.OldAd)]
    [InlineData(false, Verdict.CheckFirst, Confidence.Medium, WarningCode.MixedBuildings, WarningCode.MaybeGone)]
    [InlineData(false, Verdict.Negotiate, Confidence.High)]
    [InlineData(false, Verdict.NotEnoughData, Confidence.None)]
    public void A_good_deal_is_proven_or_has_only_doubts_of_its_kind(bool expected, Verdict verdict, Confidence confidence, params WarningCode[] warnings)
    {
        var reason = Test(RuleSignal.GoodDeal, null, valuation: new() { Verdict = verdict, Confidence = confidence, BelowMarketPct = 25, Comparables = 20, Warnings = [.. warnings] });
        Assert.Equal(expected, reason is not null);
        if (expected)
            Assert.Equal((verdict == Verdict.Buy ? "Good deal" : "Cheap, check it first", 25m, 20), (reason!.Text, reason.Value!.Value, reason.Comparables!.Value));
        Assert.Null(Test(RuleSignal.GoodDeal, null));
    }

    [Fact]
    public void Below_the_sites_own_estimate()
    {
        Assert.NotNull(Test(RuleSignal.BelowSiteEstimate, null, Car(16500, change: x => x.SiteEstimateMinGel = 16501)));
        Assert.Null(Test(RuleSignal.BelowSiteEstimate, null, Car(16500, change: x => x.SiteEstimateMinGel = 16500)));
        Assert.Null(Test(RuleSignal.BelowSiteEstimate, null));
    }

    [Fact]
    public void Price_drops_are_counted_inside_the_window()
    {
        ListingSnapshot[] history = [Snap(30, 20000), Snap(20, 19000), Snap(10, 18000), Snap(5, 17900), Snap(1, 17000)];
        // 18,000 -> 17,900 is 0.56%: not a drop. The drop 20 days ago is outside 14 days.
        Assert.Equal(2, Test(RuleSignal.PriceDropCount, 2, days: 14, snapshots: history)!.Value);
        Assert.Null(Test(RuleSignal.PriceDropCount, 3, days: 14, snapshots: history));
        Assert.Equal(3, Test(RuleSignal.PriceDropCount, 3, days: 21, snapshots: history)!.Value);
    }

    [Fact]
    public void Exchange_rate_moves_and_missing_prices_are_not_drops()
    {
        Assert.Null(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, 10000, "USD", 2.8m), Snap(1, 10000, "USD", 2.5m)]));
        Assert.Null(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, 25000, "GEL", 2.5m), Snap(1, 25000, "GEL", 2.8m)]));
        Assert.Null(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, null), Snap(1, 9000)]));
        // The price before "no price" still counts.
        Assert.NotNull(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, 10000), Snap(2, null), Snap(1, 9000)]));
        // Seller changed the currency: compared in USD. 25,000 GEL = 10,000 USD.
        Assert.Null(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, 25000), Snap(1, 10000, "USD")]));
        Assert.NotNull(Test(RuleSignal.PriceDropCount, 1, days: 14, snapshots: [Snap(3, 25000), Snap(1, 9800, "USD")]));
    }

    [Fact]
    public void Total_fall_is_measured_from_the_start_of_the_window()
    {
        var reason = Test(RuleSignal.PriceDropPct, 10, days: 14, snapshots: [Snap(40, 30000), Snap(20, 20000), Snap(3, 19000), Snap(1, 18000)])!;
        Assert.Equal(10, reason.Value);
        Assert.Equal("Price fell 10% in 14 days", reason.Text);
        // Raised by 25% and put back: no discount.
        Assert.Null(Test(RuleSignal.PriceDropPct, 1, days: 14, snapshots: [Snap(20, 20000), Snap(5, 25000), Snap(1, 20000)]));
    }

    [Fact]
    public void Resale_time_profit_and_seller()
    {
        Assert.NotNull(Test(RuleSignal.MaxDaysOnMarket, 30, daysOnMarket: 30));
        Assert.Null(Test(RuleSignal.MaxDaysOnMarket, 30, daysOnMarket: 30.1m));
        Assert.Null(Test(RuleSignal.MaxDaysOnMarket, 30));
        Assert.Equal("About 1,700 GEL stays after your costs", Test(RuleSignal.MinNetProfitGel, 1700, valuation: Valued)!.Text);
        Assert.Null(Test(RuleSignal.MinNetProfitGel, 1701, valuation: Valued));
        Assert.Null(Test(RuleSignal.MinNetProfitGel, 0));
        Assert.Equal("Private seller", Test(RuleSignal.SellerType, null, seller: SellerType.Private)!.Text);
        Assert.Null(Test(RuleSignal.SellerType, null, seller: SellerType.Dealer));
    }

    [Fact]
    public void Fresh_means_new_on_the_site_not_only_new_to_us()
    {
        Listing Seen(double hours, double? siteHours = null, bool posted = false) => Car(1, change: x =>
        {
            x.FirstSeen = Now.AddHours(-hours);
            if (posted) { x.SitePostedDate = Now.AddHours(-siteHours!.Value); x.SiteOrderDate = Now; }
            else if (siteHours is not null) x.SiteOrderDate = Now.AddHours(-siteHours.Value);
        });
        Assert.NotNull(Test(RuleSignal.FirstSeenWithinHours, 2, Seen(1.5)));
        Assert.NotNull(Test(RuleSignal.FirstSeenWithinHours, 2, Seen(1.5, 1.9)));
        Assert.Null(Test(RuleSignal.FirstSeenWithinHours, 2, Seen(2.1)));
        Assert.Null(Test(RuleSignal.FirstSeenWithinHours, 2, Seen(1, 50)));
        Assert.Null(Test(RuleSignal.FirstSeenWithinHours, 2, Seen(1, 500, posted: true))); // bumped now, posted long ago
    }

    [Fact]
    public void All_needs_every_condition_and_any_needs_one()
    {
        RuleCondition yes = new() { Signal = RuleSignal.BelowMarketPct, Value = 12 }, no = new() { Signal = RuleSignal.MinNetProfitGel, Value = 9000 },
            seller = new() { Signal = RuleSignal.SellerType, Seller = SellerType.Private };
        int? Reasons(MatchMode match, params RuleCondition[] conditions) => RuleSignals.Evaluate(
            new Rule { Name = "r", Match = match, Conditions = [.. conditions] }, new RuleFacts(Car(16500), Valued, null, [], Now))?.Count;
        Assert.Equal(2, Reasons(MatchMode.All, yes, seller));
        Assert.Null(Reasons(MatchMode.All, yes, no));
        Assert.Equal(1, Reasons(MatchMode.Any, yes, no));
        Assert.Equal(2, Reasons(MatchMode.Any, yes, no, seller));
        Assert.Null(Reasons(MatchMode.Any, no));
        Assert.Null(Reasons(MatchMode.All));
        Assert.Null(Reasons(MatchMode.All, new RuleCondition { Signal = RuleSignal.BelowMarketPct })); // no threshold
    }
}
