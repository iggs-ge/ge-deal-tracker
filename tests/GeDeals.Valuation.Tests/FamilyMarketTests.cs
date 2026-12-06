using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class FamilyMarketTests
{
    private static IEnumerable<Listing> Cars(params decimal[] prices) => prices.Select(p => Car(p));
    private static IEnumerable<Listing> Same(int count, decimal price, int year = 2016) => Enumerable.Range(0, count).Select(_ => Car(price, year));

    [Fact]
    public void Median_and_percentiles_use_linear_interpolation()
    {
        decimal[] even = [10, 20, 30, 40];
        Assert.Equal(25m, MarketMath.Median(even));
        Assert.Equal(17.5m, MarketMath.Percentile(even, 0.25m)); // position 0.75: 10 + 0.75 * 10
        Assert.Equal(32.5m, MarketMath.Percentile(even, 0.75m));
        Assert.Equal(20m, MarketMath.Median([10, 20, 90]));
        Assert.Equal(7m, MarketMath.Percentile([7], 0.75m));
    }

    [Fact]
    public void Quarters_and_spread_are_hand_calculated()
    {
        // 14 prices from 14,000 to 27,000 in steps of 1,000. P25 at position 3.25, median between 20,000 and 21,000, P75 at 9.75.
        var stats = Market(Enumerable.Range(0, 14).Select(i => Car(14000 + 1000 * i))).Stats(2016);
        Assert.Equal((17250m, 20500m, 23750m), (stats.Low, stats.Median!.Value, stats.High));
        Assert.Equal(6500m / 20500m, stats.Spread);
        Assert.Equal((GroupBasis.Exact, 14, 0, null), (stats.Basis, stats.Used.Count, stats.FromNeighbours, stats.Reason));
    }

    [Fact]
    public void Prices_that_are_too_different_give_no_price()
    {
        // Half at 8,000, half at 12,000: the middle half is 4,000 wide, the median 10,000: exactly 0.40.
        var edge = Market([.. Same(8, 8000), .. Same(8, 12000)]).Stats(2016);
        Assert.Equal((10000m, 0.40m, null), (edge.Median!.Value, edge.Spread, edge.Reason));
        var wide = Market([.. Same(8, 7999), .. Same(8, 12001)]).Stats(2016);
        Assert.Equal((null, NotEnoughReason.TooDifferent, Confidence.None, 16), (wide.Median, wide.Reason!.Value, wide.Confidence, wide.Used.Count));
    }

    /// <summary>Prices per m² of the 4-room flats of 130-169 m² in Vake on 2026-12-03: two kinds of flats. Without one of the cheap half the rest looks just alike enough.</summary>
    private static List<Listing> TwoKindsOfFlats(int area = 150) =>
        [.. new decimal[] { 5320, 5411, 5706, 6217, 6344, 6884, 6961, 9469, 9692, 9710, 9886, 10426, 10883, 11657 }.Select(perM2 => Flat(perM2 * area, area))];

    [Fact]
    public void Where_a_kind_has_no_normal_price_none_of_its_listings_is_judged()
    {
        var flats = TwoKindsOfFlats();
        var market = Market(flats);
        Assert.Equal(NotEnoughReason.TooDifferent, market.Stats(5).Reason);
        Assert.All(flats, x => Assert.Equal((null, NotEnoughReason.TooDifferent, 13), (market.Stats(5, x).Median, market.Stats(5, x).Reason!.Value, market.Stats(5, x).Used.Count)));
    }

    [Fact]
    public void Neighbours_do_not_give_a_price_where_the_kind_has_none()
    {
        // Twelve are enough for the kind and eleven are not enough for one of them, so it would borrow from the smaller ones.
        var flats = TwoKindsOfFlats(135).Skip(1).SkipLast(1).ToList();
        var market = Market([.. flats, .. Enumerable.Range(0, 30).Select(i => Flat(6000 * 129, 129))]);
        Assert.Equal(NotEnoughReason.TooDifferent, market.Stats(5).Reason);
        Assert.All(flats, x => Assert.Equal(NotEnoughReason.TooDifferent, market.Stats(5, x).Reason));
    }

    [Fact]
    public void The_prices_of_similar_cars_must_fit_together_with_the_judged_one()
    {
        // Only those that drove as far: 13 with a spread of 0.398, and 0.445 with the car itself.
        var car = Car(5000, change: Km(100_000));
        var market = Market([car, .. Enumerable.Range(0, 13).Select(i => Car(6000 + 660 * i, change: Km(100_000))), .. Driven(20, 30000, 10_000)]);
        Assert.Equal((null, NotEnoughReason.TooDifferent), (market.Stats(2016, car).Median, market.Stats(2016, car).Reason!.Value));
    }

    [Fact]
    public void Below_twelve_there_is_no_price()
    {
        var stats = Market(Same(11, 10000)).Stats(2016);
        Assert.Equal((null, NotEnoughReason.TooFew, Confidence.None, 11), (stats.Median, stats.Reason!.Value, stats.Confidence, stats.Used.Count));
        Assert.Equal(10000, Market(Same(12, 10000)).Stats(2016).Median);
    }

    [Fact]
    public void A_listing_is_not_compared_with_itself()
    {
        var cheap = Car(6000);
        var market = Market([cheap, .. Same(12, 10000)]);
        Assert.Equal(13, market.Stats(2016).Used.Count);
        Assert.Equal(12, market.Stats(2016, cheap).Used.Count);

        // Twelve listings are enough for a group median, but only eleven are left to judge one of them.
        var twelve = Same(12, 10000).ToList();
        Assert.Null(Market(twelve).Stats(2016, twelve[0]).Median);
    }

    [Fact]
    public void Reposts_of_the_judged_item_are_left_out_too()
    {
        const string vin = "JTDKN3DU5A0123456";
        var posts = Enumerable.Range(0, 6).Select(_ => Car(5000, change: x => x.Vin = vin)).ToList();
        var market = Market([.. posts, .. Same(12, 10000)]);
        var group = market.Stats(2016);
        Assert.Equal(13, group.Used.Count); // one car, not six
        Assert.Equal(10000, group.Median);
        var others = market.Stats(2016, posts[0]);
        Assert.Equal((12, 10000m), (others.Used.Count, others.Median!.Value));
    }

    [Fact]
    public void Of_several_posts_of_one_item_the_latest_counts()
    {
        Action<Listing> Seen(int days) => x => { x.Vin = "JTDKN3DU5A0123456"; x.LastSeen = Now.AddDays(-days); };
        var used = Market([Car(9000, change: Seen(5)), Car(8000, change: Seen(1)), .. Same(12, 10000)]).Stats(2016).Used;
        Assert.Equal(8000, used[0].UnitPrice);
        Assert.Equal(13, used.Count);
    }

    [Fact]
    public void No_price_old_sightings_and_extreme_prices_do_not_count()
    {
        var stats = Market([
            .. Same(12, 10000), Car(null),
            Car(10000, change: x => x.MarketSeenAt = x.LastSeen = Now.AddDays(-31)),
            Car(130), Car(3499), Car(30001), Car(1_000_000)]).Stats(2016); // allowed: 3,500 to 30,000
        Assert.Equal((12, 10000m), (stats.Used.Count, stats.Median!.Value));
        Assert.Equal(14, Market([.. Same(12, 10000), Car(3500), Car(30000)]).Stats(2016).Used.Count);
    }

    [Fact]
    public void Outliers_do_not_help_to_reach_the_minimum() =>
        Assert.Equal(NotEnoughReason.TooFew, Market([.. Same(11, 10000), Car(130)]).Stats(2016).Reason);

    [Fact]
    public void Recently_removed_listings_count()
    {
        var stats = Market([.. Same(11, 10000), Car(10000, change: Removed(5))]).Stats(2016);
        Assert.Equal((12, 10000m), (stats.Used.Count, stats.Median!.Value));
    }

    [Fact]
    public void Too_few_listings_are_joined_by_the_years_next_to_them_only()
    {
        var stats = Market([.. Same(6, 10000), .. Same(4, 9000, 2015), .. Same(4, 11000, 2017), .. Same(9, 14000, 2018)]).Stats(2016);
        Assert.Equal((GroupBasis.Adjacent, 14, 8, 10000m), (stats.Basis, stats.Used.Count, stats.FromNeighbours, stats.Median!.Value));
        Assert.Equal(GroupBasis.Exact, Market([.. Same(12, 10000), .. Same(30, 11000, 2017)]).Stats(2016).Basis);
    }

    [Fact]
    public void Neighbours_limit_the_confidence()
    {
        Action<Listing> old = x => x.FirstSeen = Now.AddDays(-40);
        List<Listing> bothSides = [.. Same(2, 10000), .. Same(20, 10000, 2015), .. Same(20, 10000, 2017)];
        List<Listing> oneSide = [.. Same(2, 10000), .. Same(40, 10000, 2017)];
        List<Listing> exact = [.. Same(30, 10000)];
        foreach (var x in bothSides.Concat(oneSide).Concat(exact))
            old(x);
        Assert.Equal(Confidence.High, Market(exact).Stats(2016).Confidence);
        Assert.Equal(Confidence.Medium, Market(bothSides).Stats(2016).Confidence);
        Assert.Equal(Confidence.Low, Market(oneSide).Stats(2016).Confidence);
    }

    [Fact]
    public void A_group_without_own_listings_borrows_nothing()
    {
        var market = Market([.. Same(20, 9000, 2015), .. Same(20, 11000, 2017)]);
        Assert.Null(market.Stats(2016).Median);
        Assert.Empty(market.Stats(2016).Used);
    }

    [Theory]
    [InlineData(30, 0.25, 30, Confidence.High)]
    [InlineData(29, 0.25, 30, Confidence.Medium)]
    [InlineData(30, 0.26, 30, Confidence.Medium)]
    [InlineData(30, 0.25, 29, Confidence.Medium)]
    [InlineData(15, 0.40, 0, Confidence.Medium)] // also for a live check, which has no history
    [InlineData(14, 0.10, 60, Confidence.Low)]
    public void Confidence_needs_all_three_conditions(int comparables, double spread, int history, Confidence expected) =>
        Assert.Equal(expected, FamilyMarket.ConfidenceOf(comparables, (decimal)spread, history));

    [Fact]
    public void Real_estate_is_compared_per_square_metre()
    {
        // Every flat costs 4,000 per m2, whatever its size (40 to 51 m2).
        var market = Market(Enumerable.Range(0, 12).Select(i => Flat(4000 * (40 + i), 40 + i)));
        var stats = market.Stats(1);
        Assert.Equal((4000m, 0m), (stats.Median!.Value, stats.Spread));
    }

    private static IEnumerable<Listing> Sized(int count, int area, decimal perM2 = 7500) => Enumerable.Range(0, count).Select(_ => Flat(perM2 * area, area));

    [Fact]
    public void A_flat_is_compared_with_flats_of_about_its_own_size_only()
    {
        // Seen in Vake: 3 rooms with 180 and 230 m², called 27% below 13 others, of which 12 had 130 to 156 m².
        var (big, bigger) = (Flat(5541 * 180, 180), Flat(5463 * 230, 230));
        var market = Market([big, bigger, .. Sized(12, 135)]);
        Assert.All([market.Stats(6, big), market.Stats(6, bigger), market.Stats(6)], s => Assert.Equal((null, NotEnoughReason.TooFew), (s.Median, s.Reason!.Value)));

        // 20% more or less is about the same size.
        var flat = Flat(6000 * 100, 100);
        var fits = Market([flat, .. Sized(6, 80), .. Sized(6, 120), .. Sized(20, 79, 3000)]).Stats(4, flat);
        Assert.Equal((GroupBasis.Adjacent, 12, 6, 7500m), (fits.Basis, fits.Used.Count, fits.FromNeighbours, fits.Median!.Value));
    }

    [Fact]
    public void The_last_size_has_no_upper_end_so_there_the_area_counts_too()
    {
        var flat = Flat(4000 * 400, 400);
        Assert.Equal(NotEnoughReason.TooFew, Market([flat, .. Sized(12, 180)]).Stats(6, flat).Reason);
        Assert.Equal(7500, Market([flat, .. Sized(12, 180), .. Sized(12, 330)]).Stats(6, flat).Median);
        var plot = Property("land", 90 * 10_000, 10_000);
        Assert.Equal(NotEnoughReason.TooFew, Market([plot, .. Enumerable.Range(0, 12).Select(i => Property("land", 300 * 2100, 2100 + i))]).Stats(4, plot).Reason);
    }

    private static Action<Listing> Status(string? status) => x => x.Attributes = x.Attributes with { BuildingStatus = status };
    private static IEnumerable<Listing> Flats(int count, decimal perM2, string? status) => Enumerable.Range(0, count).Select(_ => Flat(perM2 * 50, 50, Status(status)));

    [Fact]
    public void A_flat_is_compared_with_the_same_kind_of_building_when_there_are_enough()
    {
        var old = Flat(150_000, 50, Status("old"));
        var enough = Market([old, .. Flats(12, 3000, "old"), .. Flats(20, 5000, "new"), .. Flats(20, 4500, null)]).Stats(1, old);
        Assert.Equal((12, 3000m), (enough.Used.Count, enough.Median!.Value));

        // Too few: also those that may be old, but never the new ones.
        var few = Market([old, .. Flats(11, 3000, "old"), .. Flats(20, 5000, "new"), .. Flats(2, 4500, null)]).Stats(1, old);
        Assert.Equal((13, 3000m), (few.Used.Count, few.Median!.Value));

        // Buildings that are not said to be old make the kind too different. Those that are old still have their price.
        var mixed = Market([old, .. Flats(12, 3000, "old"), .. Flats(20, 6000, null)]);
        Assert.Equal((NotEnoughReason.TooDifferent, 3000m), (mixed.Stats(1).Reason!.Value, mixed.Stats(1, old).Median!.Value));
    }

    private static Action<Listing> Km(int? mileage) => x => x.Attributes = x.Attributes with { Mileage = mileage };
    private static IEnumerable<Listing> Driven(int count, decimal price, int? mileage) => Enumerable.Range(0, count).Select(_ => Car(price, change: Km(mileage)));

    [Fact]
    public void A_car_is_compared_with_cars_that_drove_about_as_far()
    {
        var car = Car(9000, change: Km(100_000));
        // 70,000 to 130,000 km count. Far less, far more and "not said" do not.
        var market = Market([car, .. Driven(6, 12000, 70_000), .. Driven(6, 12000, 130_000), .. Driven(20, 20000, 69_999), .. Driven(20, 7000, 130_001), .. Driven(20, 9000, null)]);
        Assert.Equal((12, 12000m), (market.Stats(2016, car).Used.Count, market.Stats(2016, car).Median!.Value));

        // Nothing is known about this one, so all count. ListingValuer adds the doubt.
        var unknown = Car(9000, change: Km(null));
        Assert.Equal(40, Market([unknown, .. Driven(20, 12000, 70_000), .. Driven(20, 12000, null)]).Stats(2016, unknown).Used.Count);
        // On myauto 0 means that nobody entered it.
        var zero = Car(9000, change: Km(0));
        Assert.Equal(20, Market([zero, .. Driven(20, 12000, 70_000)]).Stats(2016, zero).Used.Count);
    }

    [Fact]
    public void Neighbouring_years_must_fit_the_mileage_too()
    {
        var car = Car(9000, change: Km(100_000));
        var stats = Market([car, .. Driven(6, 10000, 100_000), .. Enumerable.Range(0, 6).Select(_ => Car(10500, 2017, Km(100_000))), .. Enumerable.Range(0, 30).Select(_ => Car(15000, 2017, Km(10_000)))])
            .Stats(2016, car);
        Assert.Equal((GroupBasis.Adjacent, 12, 6), (stats.Basis, stats.Used.Count, stats.FromNeighbours));
    }

    [Fact]
    public void Copies_of_one_flat_by_several_agents_count_once()
    {
        static Action<Listing> Floor(int floor) => x => x.Attributes = x.Attributes with { Floor = floor, TotalFloors = 20 };
        // Four agents ask 200,000 to 220,000 for the flat on floor 7. At 221,000 it is another one.
        var market = Market([Flat(200_000, 50, Floor(7)), Flat(205_000, 50, Floor(7)), Flat(210_000, 50, Floor(7)), Flat(220_000, 50, Floor(7)), Flat(221_000, 50, Floor(7)), Flat(200_000, 50, Floor(8))]);
        Assert.Equal(3, market.Stats(1).Used.Count);
    }

    [Fact]
    public void Where_to_sell_shows_the_other_site_too()
    {
        var flat = Flat(200_000);
        var market = Market([flat, .. Enumerable.Range(0, 12).Select(_ => Flat(200_000)), .. Enumerable.Range(0, 12).Select(_ => SsGeFlat(150_000))]);
        Assert.Equal(12, market.Stats(1, flat).Used.Count); // the price comes from the 12 new ones
        Assert.Equal(["myhome", "ssge"], Channels.Sell(market, 1, Costs.Saved(Profile(), flat.Attributes.PropertyType), flat).Select(c => c.SourceCode));
    }

    [Fact]
    public void A_listing_that_lost_its_price_or_area_does_not_count_before_the_next_calculation()
    {
        var market = Market([.. Enumerable.Range(0, 8).Select(_ => Flat(200_000)), Flat(200_000)]);
        Assert.Equal(9, market.Stats(1).Used.Count);
        var flats = Enumerable.Range(0, 9).Select(_ => Flat(200_000)).ToList();
        Market(flats); // sets the groups
        (flats[0].AreaM2, flats[1].PriceGel) = (null, null);
        Assert.Equal(7, new FamilyMarket(flats, Now, Settings).Stats(1).Used.Count);
    }

    [Fact]
    public void The_time_until_we_noticed_a_removal_counts_half()
    {
        // Seen on the first two days only, and found missing 10 days after that: gone somewhere in between.
        Listing Gone(double noticedAfter) => Car(1, change: x =>
        {
            x.Status = ListingStatus.Removed;
            x.RemovedAt = Now.AddDays(-1);
            x.LastSeen = x.RemovedAt.Value.AddDays(-noticedAfter);
            x.FirstSeen = x.LastSeen.AddDays(-2);
        });
        Listing start = Car(1, change: x => x.FirstSeen = Now.AddDays(-80));
        Assert.Equal((DataState.Ok, 7m, 5), State(Market([start, .. Enumerable.Range(0, 5).Select(_ => Gone(10))])));
        // Nobody looked for more than a month: the day is unknown.
        Assert.Equal(0, Market([start, .. Enumerable.Range(0, 5).Select(_ => Gone(31))]).ResaleTime(2016).RemovedCount);
    }

    [Fact]
    public void Days_on_market_is_the_median_of_removed_listings()
    {
        var market = Market([
            Car(1, change: x => x.FirstSeen = Now.AddDays(-60)), // collecting started 60 days ago
            Car(1, change: Removed(4)), Car(1, change: Removed(10)), Car(1, change: Removed(12)), Car(1, change: Removed(20)), Car(1, change: Removed(50))]);
        Assert.Equal((DataState.Ok, 12m, 5), State(market));
    }

    [Fact]
    public void Listings_of_unknown_age_do_not_count()
    {
        var start = Now.AddDays(-60);
        Listing Gone(double firstSeenAfter, DateTimeOffset? posted = null) => Car(1, change: x =>
        {
            Removed(1)(x);
            x.FirstSeen = start.AddDays(firstSeenAfter);
            x.SitePostedDate = posted;
        });
        var market = Market([Gone(0), Gone(2.9), Gone(3), Gone(0, start.AddDays(-30))]);
        // Counted: the one found on day 3 (56 days), and the one with a real posting date (89 days).
        Assert.Equal(2, market.ResaleTime(2016).RemovedCount);
    }

    [Fact]
    public void An_item_that_was_posted_again_was_not_sold()
    {
        Action<Listing> vin = x => x.Vin = "JTDKN3DU5A0123456";
        var market = Market([
            Car(1, change: x => x.FirstSeen = Now.AddDays(-60)), Car(1, change: vin), Car(1, change: vin + Removed(5)), Car(1, change: Removed(7))]);
        Assert.Equal(1, market.ResaleTime(2016).RemovedCount);
    }

    [Fact]
    public void An_earlier_bump_date_makes_a_listing_older()
    {
        var gone = Enumerable.Range(0, 5).Select(_ => Car(1, change: Removed(5) + (x => x.SiteOrderDate = x.FirstSeen.AddDays(-6))));
        Assert.Equal((DataState.Ok, 11m, 5), State(Market([Car(1, change: x => x.FirstSeen = Now.AddDays(-60)), .. gone])));
    }

    [Fact]
    public void Resale_time_waits_for_history_and_enough_removals()
    {
        Listing First(int daysAgo) => Car(1, change: x => x.FirstSeen = Now.AddDays(-daysAgo));
        Listing[] gone = [.. Enumerable.Range(0, 5).Select(_ => Car(1, change: Removed(5)))];
        Assert.Equal((DataState.Collecting, null, 0), State(Market([First(0)])));
        Assert.Equal((DataState.Collecting, null, 5), State(Market([First(13), .. gone])));
        Assert.Equal((DataState.Ok, 5m, 5), State(Market([First(14), .. gone])));
        Assert.Equal((DataState.NotEnoughData, null, 4), State(Market([First(14), .. gone.Take(4)])));
    }

    private static (DataState, decimal?, int) State(FamilyMarket market)
    {
        var time = market.ResaleTime(2016);
        return (time.State, time.Days, time.RemovedCount);
    }
}
