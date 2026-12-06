using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class ValuationServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private static readonly DateOnly Today = new(2027, 3, 10);

    private Task<ListingValuation> ValuationOf(Listing x) => ReadAsync(db => db.ListingValuations.SingleAsync(v => v.ListingId == x.Id));
    private Task<Listing> Stored(Listing x) => ReadAsync(db => db.Listings.Include(l => l.Group).SingleAsync(l => l.Id == x.Id));
    private Task<MarketPrice?> MarketOf(Listing x, DateOnly? day = null) => ReadAsync(async db =>
    {
        var group = (await db.Listings.SingleAsync(l => l.Id == x.Id)).GroupId;
        return await db.MarketPrices.SingleOrDefaultAsync(m => m.GroupId == group && m.Day == (day ?? Today));
    });
    private Task SetAsync(Listing x, decimal price) => ReadAsync(db => db.Listings.Where(l => l.Id == x.Id).ExecuteUpdateAsync(s => s
        .SetProperty(l => l.Price, price).SetProperty(l => l.PriceGel, price).SetProperty(l => l.PriceUsd, price / Rate).SetProperty(l => l.LastSeen, Clock.GetUtcNow())));
    private static List<Listing> Cars(int count, decimal price, int year = 2016) => [.. Enumerable.Range(0, count).Select(_ => Car(price, year))];

    [Fact]
    public async Task Writes_group_market_price_and_valuations()
    {
        // Fifteen others at 18,000 to 25,000 in steps of 500.
        var cheap = Car(15500, change: x => x.Vin = "JTDKN3DU5A0123456");
        var rent = Car(150, change: x => x.DealType = DealType.Rent);
        var noPrice = Car(null);
        var typo = Car(200);
        await SaveAsync([cheap, rent, noPrice, typo, .. Enumerable.Range(0, 15).Select(i => Car(18000 + 500 * i))]);
        await RecomputeAsync(Categories.Cars);

        var market = (await MarketOf(cheap))!;
        Assert.Equal((16, GroupBasis.Exact, 18, Confidence.Medium), (market.Comparables, market.Basis, market.ActiveCount, market.Confidence));
        Assert.Equal((21250m, 8500m), (market.MedianGel!.Value, market.MedianUsd!.Value)); // between 21,000 and 21,500
        Assert.Equal(19375, market.P25Gel); // position 3.75 of 15,500 18,000 18,500 19,000 19,500
        Assert.Equal(23125, market.P75Gel); // position 11.25
        Assert.Null(market.MedianPerM2Gel);

        var v = await ValuationOf(cheap);
        // Without itself: median 21,500, P25 at 3.5 = 19,750, P75 23,250
        Assert.Equal((Verdict.Buy, 15, 21500m, 19750m, 23250m), (v.Verdict, v.Comparables, v.MarketPriceGel!.Value, v.MarketLowGel!.Value, v.MarketHighGel!.Value));
        Assert.Equal((3262.5m, null), (v.RoomGel!.Value, v.NetProfitGel)); // 19,750 x 0.95 - 15,500, no costs entered
        Assert.Equal(Verdict.NotValued, (await ValuationOf(rent)).Verdict);
        Assert.Equal(Verdict.NoPrice, (await ValuationOf(noPrice)).Verdict);
        Assert.Equal((Verdict.CheckFirst, null), ((await ValuationOf(typo)).Verdict, (await ValuationOf(typo)).MaxBuyGel));
        Assert.Contains(WarningCode.SuspiciousPrice, (await ValuationOf(typo)).Warnings);

        var saved = await Stored(cheap);
        Assert.Equal(("vin:JTDKN3DU5A0123456", 2016), (saved.DuplicateKey, saved.Group!.Ordinal));
        Assert.Null((await Stored(rent)).GroupId);
    }

    // ---- pages that the user saved (docs/TECHNICAL.md, section 4.15) ----

    [Fact]
    public async Task The_cheapest_of_a_page_by_price_are_judged_but_do_not_change_the_normal_price()
    {
        var ordinary = Cars(15, 20000);
        var cheapest = Enumerable.Range(0, 20).Select(i => Car(14100 + 40 * i, change: x => x.MarketSeenAt = null)).ToList();
        await SaveAsync([.. ordinary, .. cheapest]);
        await RecomputeAsync();
        Assert.Equal((15, 20000m), ((await MarketOf(ordinary[0]))!.Comparables, (await MarketOf(ordinary[0]))!.MedianGel!.Value));
        foreach (var car in cheapest)
            Assert.Equal((Verdict.Buy, 15, 20000m), ((await ValuationOf(car)).Verdict, (await ValuationOf(car)).Comparables, (await ValuationOf(car)).MarketPriceGel!.Value));
    }

    [Fact]
    public async Task Cheap_ones_that_are_saved_again_and_again_do_not_become_normal()
    {
        var cars = Cars(15, 20000);
        var cheapest = Cars(15, 14000);
        await SaveAsync([.. cars, .. cheapest]);
        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(l => l.MarketSeenAt, Now.AddDays(-31)).SetProperty(l => l.LastSeen, l => l.Price == 14000 ? Now : Now.AddDays(-31))));
        await RecomputeAsync();
        Assert.Null(await MarketOf(cheapest[0]));
        Assert.Equal((Verdict.NotEnoughData, null), ((await ValuationOf(cheapest[0])).Verdict, (await ValuationOf(cheapest[0])).MarketPriceGel));
    }

    [Fact]
    public async Task Repeating_it_on_the_same_day_updates_and_the_next_day_adds()
    {
        var cars = Cars(13, 20000);
        await SaveAsync(cars);
        await RecomputeAsync();
        Clock.Advance(TimeSpan.FromHours(1));
        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(x => x.PriceGel, 22000).SetProperty(x => x.LastSeen, Clock.GetUtcNow())));
        await RecomputeAsync();
        Assert.Equal(22000, (await MarketOf(cars[0]))!.MedianGel);
        Assert.Equal((22000m, Clock.GetUtcNow()), ((await ValuationOf(cars[0])).MarketPriceGel!.Value, (await ValuationOf(cars[0])).ComputedAt));
        Assert.Equal(1, await ReadAsync(db => db.MarketPrices.CountAsync()));

        Clock.Advance(TimeSpan.FromHours(8)); // 21:00 UTC is the next day in Tbilisi
        await RecomputeAsync();
        Assert.Equal(22000, (await MarketOf(cars[0], Today.AddDays(1)))!.MedianGel);
        Assert.Equal(1, await ReadAsync(db => db.ProductGroups.CountAsync()));
    }

    [Fact]
    public async Task A_group_writes_prices_only_while_it_has_one_and_once_when_it_loses_it()
    {
        var few = Car(20000, 2010);
        var cars = Cars(13, 20000);
        await SaveAsync([few, .. cars]);
        await RecomputeAsync();
        Assert.Null(await MarketOf(few)); // never had a price: no empty rows every day
        var group = (await MarketOf(cars[0]))!.GroupId;

        Clock.Advance(TimeSpan.FromDays(31)); // not seen for longer than the window
        await RecomputeAsync();
        Clock.Advance(TimeSpan.FromDays(1));
        await RecomputeAsync();
        var row = await ReadAsync(db => db.MarketPrices.SingleAsync(m => m.GroupId == group && m.Day > Today));
        Assert.Equal((null, 0, Confidence.None, Today.AddDays(31)), (row.MedianGel, row.Comparables, row.Confidence, row.Day));
        Assert.Equal(Verdict.NotEnoughData, (await ValuationOf(cars[0])).Verdict);
    }

    [Fact]
    public async Task A_price_that_is_lost_on_the_same_day_is_taken_back()
    {
        var cars = Cars(13, 20000);
        await SaveAsync(cars);
        await RecomputeAsync();
        await ReadAsync(db => db.Listings.Where(x => x.Id <= cars[4].Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DealType, DealType.Rent).SetProperty(x => x.LastSeen, Clock.GetUtcNow())));
        await RecomputeAsync(everything: false);
        Assert.Null((await MarketOf(cars[12]))!.MedianGel);
    }

    /// <summary>As after new rules for grouping: the price of the day was true, so it stays for analytics.</summary>
    [Fact]
    public async Task A_group_that_all_listings_leave_keeps_the_price_of_this_day()
    {
        var cars = Cars(13, 20000);
        await SaveAsync(cars);
        await RecomputeAsync();
        var before = (await MarketOf(cars[0]))!;
        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(x => x.DealType, DealType.Rent)));
        await RecomputeAsync();
        await RecomputeAsync();
        var kept = await ReadAsync(db => db.MarketPrices.SingleAsync());
        Assert.Equal((before.GroupId, Today, before.MedianGel, 13), (kept.GroupId, kept.Day, kept.MedianGel, (int)kept.Comparables));

        Clock.Advance(TimeSpan.FromDays(1));
        await RecomputeAsync();
        Assert.Equal([before.MedianGel, null], await ReadAsync(db => db.MarketPrices.OrderBy(m => m.Day).Select(m => m.MedianGel).ToListAsync()));
    }

    [Fact]
    public async Task A_listing_that_becomes_a_rental_leaves_its_group()
    {
        var car = Car(20000);
        await SaveAsync(car);
        await RecomputeAsync();
        Assert.Equal((Verdict.NotEnoughData, NotEnoughReason.TooFew), ((await ValuationOf(car)).Verdict, (await ValuationOf(car)).NotEnoughReason!.Value));
        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(x => x.DealType, DealType.Rent)));
        await RecomputeAsync();
        Assert.Null((await Stored(car)).GroupId);
        Assert.Equal(Verdict.NotValued, (await ValuationOf(car)).Verdict);
    }

    [Fact]
    public async Task Real_estate_stores_prices_per_m2_and_total_prices()
    {
        // 40 to 52 m2, all at 4,000 per m2 = 160,000 to 208,000. Together with the cheap one: 14.
        var flats = Enumerable.Range(0, 13).Select(i => Flat(4000 * (40 + i), 40 + i)).ToList();
        var cheap = Flat(160_000, 50);
        await SaveAsync([.. flats, cheap]);
        await RecomputeAsync(Categories.RealEstate);
        var market = (await MarketOf(cheap))!;
        Assert.Equal((4000m, 4000m, 4000m, 1600m), (market.MedianPerM2Gel!.Value, market.P25PerM2Gel!.Value, market.P75PerM2Gel!.Value, market.MedianPerM2Usd!.Value));
        Assert.Equal(182_000, market.MedianGel); // 160 160 164 168 172 176 180 | 184 188 ...
        Assert.Equal((200_000m, 20m), ((await ValuationOf(cheap)).MarketPriceGel!.Value, (await ValuationOf(cheap)).BelowMarketPct!.Value));
    }

    [Fact]
    public async Task One_absurd_listing_does_not_stop_the_category()
    {
        var plot = Flat(5_000_000, 1000);
        await SaveAsync([plot, .. Enumerable.Range(0, 12).Select(_ => Flat(4_000_000, 1000)), Flat(1_000_000, 1_000_000_000)]);
        await RecomputeAsync(Categories.RealEstate);
        Assert.Equal(4_000_000, (await ValuationOf(plot)).MarketPriceGel);
    }

    [Fact]
    public async Task A_cheap_flat_is_proven_only_among_the_same_known_kind_of_building()
    {
        // 25% below sixteen others in each case.
        var known = Flat(150_000);
        var unknown = SsGeFlat(150_000, change: x => x.City = "ბათუმი");
        var plot = Property("land", 300_000, 1000);
        await SaveAsync([known, unknown, plot, .. Enumerable.Range(0, 16).Select(_ => Flat(200_000)), .. Enumerable.Range(0, 16).Select(_ => SsGeFlat(200_000, change: x => x.City = "ბათუმი")),
            .. Enumerable.Range(0, 16).Select(_ => Property("land", 400_000, 1000))]);
        await RecomputeAsync(Categories.RealEstate);
        Assert.Equal(Verdict.Buy, (await ValuationOf(known)).Verdict);
        foreach (var x in new[] { unknown, plot })
        {
            var v = await ValuationOf(x);
            Assert.Equal((Verdict.CheckFirst, x.PriceGel, null), (v.Verdict, v.MaxBuyGel, v.RoomGel));
            Assert.Contains(WarningCode.MixedBuildings, v.Warnings);
        }
    }

    [Fact]
    public async Task Says_when_a_listing_was_not_seen_for_some_days()
    {
        var seen = Car(20000, change: x => x.LastSeen = Now.AddDays(-2.9));
        var notSeen = Car(20000, change: x => x.LastSeen = Now.AddDays(-3.1));
        var removed = Car(20000, change: Removed(5) + (x => x.LastSeen = Now.AddDays(-4)));
        await SaveAsync(seen, notSeen, removed);
        await RecomputeAsync();
        Assert.DoesNotContain(WarningCode.MaybeGone, (await ValuationOf(seen)).Warnings);
        Assert.Contains(WarningCode.MaybeGone, (await ValuationOf(notSeen)).Warnings);
        Assert.DoesNotContain(WarningCode.MaybeGone, (await ValuationOf(removed)).Warnings);
    }

    [Fact]
    public async Task The_stored_price_drops_lower_the_first_offer()
    {
        var car = Car(15500);
        await SaveAsync([car, .. Enumerable.Range(0, 15).Select(i => Car(18000 + 500 * i))]);
        ListingSnapshot Snap(int daysAgo, decimal price, SnapshotReason reason) =>
            new() { ListingId = car.Id, SeenAt = Now.AddDays(-daysAgo), Price = price, Currency = "GEL", PriceGel = price, Reason = reason };
        await SaveAsync(Snap(19, 17000, SnapshotReason.First), Snap(9, 16000, SnapshotReason.Change), Snap(8, 16000, SnapshotReason.Heartbeat), Snap(2, 15500, SnapshotReason.Change));
        await RecomputeAsync();
        Assert.Equal(13150, (await ValuationOf(car)).FirstOfferGel); // two drops: 15% of 15,500 = 13,175
    }

    [Fact]
    public async Task Trend_compares_with_the_day_closest_to_30_days_ago()
    {
        var cars = Cars(13, 19000);
        Each(cars, x => x.FirstSeen = Now.AddDays(-50));
        await SaveAsync(cars);
        await RecomputeAsync();
        var group = (await MarketOf(cars[0]))!.GroupId;
        Assert.Null((await MarketOf(cars[0]))!.TrendPct); // no earlier day stored
        MarketPrice Past(int days, decimal median, GroupBasis basis = GroupBasis.Exact) => new() { GroupId = group, Day = Today.AddDays(-days), MedianGel = median, Basis = basis };
        await SaveAsync(Past(5, 10000), Past(20, 18000), Past(30, 1000, GroupBasis.Adjacent), Past(33, 20000), Past(45, 30000));
        await RecomputeAsync();
        Assert.Equal(-5, (await MarketOf(cars[0]))!.TrendPct); // 19,000 against 20,000
        Assert.Contains(WarningCode.FallingPrices, (await ValuationOf(cars[0])).Warnings);
    }

    [Fact]
    public async Task The_trend_of_homes_is_in_dollars_so_the_exchange_rate_is_no_trend()
    {
        var flats = Enumerable.Range(0, 13).Select(_ => Flat(200_000, change: x => x.FirstSeen = Now.AddDays(-50))).ToList(); // 1,600 USD per m2
        await SaveAsync(flats);
        await RecomputeAsync();
        await SaveAsync(new MarketPrice { GroupId = (await MarketOf(flats[0]))!.GroupId, Day = Today.AddDays(-30), MedianGel = 220_000, MedianPerM2Gel = 4400, MedianPerM2Usd = 1600 });
        await RecomputeAsync();
        Assert.Equal(0, (await MarketOf(flats[0]))!.TrendPct);
    }

    [Fact]
    public async Task No_trend_before_two_weeks_of_history()
    {
        var cars = Cars(13, 19000);
        Each(cars, x => x.FirstSeen = Now.AddDays(-13));
        await SaveAsync(cars);
        await RecomputeAsync();
        await SaveAsync(new MarketPrice { GroupId = (await MarketOf(cars[0]))!.GroupId, Day = Today.AddDays(-20), MedianGel = 20000 });
        await RecomputeAsync();
        Assert.Null((await MarketOf(cars[0]))!.TrendPct);
    }

    [Fact]
    public async Task Uses_the_settings_and_cost_profile_of_the_category()
    {
        var car = Car(15000);
        await SettingsAsync(Settings with { MinComparables = 5 });
        await SaveAsync([car, .. Cars(15, 20000),
            new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 10, MinProfitGel = 3000, Costs = [Fixed(500)] }]);
        await RecomputeAsync();
        var v = await ValuationOf(car);
        // resale 18,000, minus 500 and 3,000 is 14,500, less than 17,500 / 1.1
        Assert.Equal((Verdict.Negotiate, 14500m, null), (v.Verdict, v.MaxBuyGel!.Value, v.NetProfitGel));
    }

    [Fact]
    public async Task General_goods_are_valued_too_and_other_kinds_stay_untouched()
    {
        var chair = Goods("chairs", "კარგი სკამი", 100);
        var tire = Goods("tires", "Michelin 205/55 R16", 300, new() { Condition = "used", Quantity = 4 });
        var phone = Phone(100);
        // The same tires in fifteen cities, so that none is a copy of another.
        await SaveAsync([chair, phone, tire, .. Enumerable.Range(0, 15).Select(i => Goods("tires", "Michelin 205/55 R16", 400, tire.Attributes, x => x.City = "City " + i))]);
        await RecomputeAsync(Categories.Cars);
        Assert.Equal(0, await ReadAsync(db => db.ListingValuations.CountAsync()));
        await RecomputeAsync();
        Assert.Equal((Verdict.NotValued, NotEnoughReason.NotAlike), ((await ValuationOf(chair)).Verdict, (await ValuationOf(chair)).NotEnoughReason!.Value));
        Assert.Equal(Verdict.NotEnoughData, (await ValuationOf(phone)).Verdict);
        var v = await ValuationOf(tire);
        Assert.Equal((Verdict.CheckFirst, 25m, 300m), (v.Verdict, v.BelowMarketPct!.Value, v.MaxBuyGel!.Value));
        Assert.Equal([WarningCode.AlikeByTitle, WarningCode.CostsNotSet], v.Warnings);
        Assert.True((await Stored(tire)).Group!.AlikeByTitle);
        await Assert.ThrowsAsync<ArgumentException>(() => RecomputeAsync("boats"));
    }

    [Fact]
    public async Task A_phone_or_a_car_that_does_not_say_what_decides_its_price_is_never_a_good_deal()
    {
        static Action<Listing> NotSaid(string title) => x => (x.Title, x.Attributes) = (title, x.Attributes with { StorageGb = null, CustomsCleared = null });
        var phone = Phone(1010, NotSaid("iPhone 13"));
        var car = Car(18200, change: NotSaid("Prius"));
        await SaveAsync([phone, .. Enumerable.Range(0, 20).Select(i => Phone(1150 + 18 * i, NotSaid("iPhone 13"))),
            car, .. Enumerable.Range(0, 16).Select(i => Car(23000 + 150 * i, change: NotSaid("Prius")))]);
        foreach (var (x, category) in new[] { (phone, Categories.Electronics), (car, Categories.Cars) })
        {
            await RecomputeAsync(category);
            var v = await ValuationOf(x);
            Assert.Equal((Verdict.CheckFirst, Confidence.Low, null, null, null), (v.Verdict, v.Confidence, v.MaxBuyGel, v.FirstOfferGel, v.RoomGel));
            Assert.Contains(WarningCode.DetailNotSaid, v.Warnings);
            Assert.Equal(Confidence.Low, (await MarketOf(x))!.Confidence); // so the product page says no "most to pay" either
        }
    }

    [Fact]
    public async Task A_brand_that_a_site_names_is_then_known_in_titles()
    {
        var byTitle = Goods("tires", "Sailun 205/55 R16", 300);
        await SaveAsync(byTitle, Goods("tires", "ზამთრის", 300, new() { Brand = "Sailun", Condition = "used" }));
        await RecomputeAsync();
        Assert.NotNull((await Stored(byTitle)).GroupId);
    }

    // ---- only what changed ----

    [Fact]
    public async Task After_a_reading_only_the_families_that_were_read_are_calculated()
    {
        var prius = Cars(13, 20000);
        var camry = Cars(13, 20000);
        Each(camry, x => x.Attributes = x.Attributes with { Model = "Camry" });
        await SaveAsync([.. prius, .. camry]);
        await RecomputeAsync();
        Clock.Advance(TimeSpan.FromMinutes(10));
        // Both change. Only the Prius was seen by the collector.
        await ReadAsync(db => db.Listings.Where(x => x.Id == camry[0].Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PriceGel, 15000)));
        await SetAsync(prius[0], 15000);
        await RecomputeAsync(everything: false);
        Assert.Equal((25m, 0m), ((await ValuationOf(prius[0])).BelowMarketPct!.Value, (await ValuationOf(camry[0])).BelowMarketPct!.Value));
        Assert.Equal(Clock.GetUtcNow(), (await ValuationOf(prius[12])).ComputedAt); // all similar ones too
        Assert.Equal(Now, (await ValuationOf(camry[12])).ComputedAt);
        await RecomputeAsync(everything: true);
        Assert.Equal(25, (await ValuationOf(camry[0])).BelowMarketPct);
    }

    [Fact]
    public async Task A_new_a_moved_and_a_removed_listing_are_noticed()
    {
        var cars = Cars(13, 20000);
        await SaveAsync(cars);
        await RecomputeAsync();
        Clock.Advance(TimeSpan.FromMinutes(10));
        var added = Car(14000);
        await SaveAsync(added);
        await ReadAsync(db => db.Listings.Where(x => x.Id == cars[0].Id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Attributes, cars[0].Attributes with { Model = "Camry" }).SetProperty(x => x.LastSeen, Clock.GetUtcNow())));
        await ReadAsync(db => db.Listings.Where(x => x.Id == cars[1].Id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, ListingStatus.Removed).SetProperty(x => x.RemovedAt, Clock.GetUtcNow())));
        await RecomputeAsync(everything: false);
        Assert.Equal(12, (await ValuationOf(added)).Comparables); // 13 minus the Camry, the removed one still counts
        Assert.Equal(Verdict.NotEnoughData, (await ValuationOf(cars[0])).Verdict);
        var row = (await MarketOf(cars[2]))!;
        Assert.Equal((13, 12), (row.Comparables, row.ActiveCount));
    }

    // ---- history of advice ----

    [Fact]
    public async Task Advice_is_remembered_when_it_changes()
    {
        var car = Car(15000);
        await SaveAsync([car, .. Cars(15, 20000)]);
        Task<List<AdviceHistory>> Advice() => ReadAsync(db => db.AdviceHistory.Where(a => a.ListingId == car.Id).OrderBy(a => a.Id).ToListAsync());
        async Task PriceAsync(decimal price)
        {
            Clock.Advance(TimeSpan.FromHours(1));
            await SetAsync(car, price);
            await RecomputeAsync(everything: false);
        }
        await RecomputeAsync();
        await RecomputeAsync();
        var first = Assert.Single(await Advice());
        Assert.Equal((4, Verdict.Buy, Confidence.Medium, 15, 15000m, 20000m, 25m, 15000m),
            (first.RuleVersion, first.Verdict, first.Confidence, first.Comparables, first.PriceGel!.Value, first.MarketPriceGel!.Value, first.BelowMarketPct!.Value, first.MaxBuyGel!.Value));

        await PriceAsync(14900); // 0.7%
        await PriceAsync(14860); // 0.9% since the last row, although it is the second step
        Assert.Single(await Advice());
        await PriceAsync(14850);
        Assert.Equal([15000m, 14850m], (await Advice()).Select(a => a.PriceGel!.Value));
        await PriceAsync(18000);
        Assert.Equal((Verdict.Negotiate, 3), ((await Advice())[^1].Verdict, (await Advice()).Count)); // 17,272 is the most
    }

    [Fact]
    public async Task Advice_of_the_old_rules_is_followed_by_the_new_one()
    {
        var car = Car(20000);
        await SaveAsync(car);
        await SaveAsync(new AdviceHistory { ListingId = car.Id, At = Now.AddDays(-1), RuleVersion = 1, Verdict = Verdict.NotEnoughData, PriceGel = 20000 });
        await RecomputeAsync();
        Assert.Equal([1, 4], await ReadAsync(db => db.AdviceHistory.OrderBy(a => a.Id).Select(a => a.RuleVersion).ToListAsync()));
    }

    [Fact]
    public async Task Removed_listings_get_no_new_advice()
    {
        await SaveAsync(Car(20000, change: Removed(5)));
        await RecomputeAsync();
        Assert.Equal(0, await ReadAsync(db => db.AdviceHistory.CountAsync()));
    }

    // ---- products ----

    private Task<List<Product>> Products() => ReadAsync(db => db.Products.OrderBy(p => p.Name).ToListAsync());

    [Fact]
    public async Task Every_kind_of_product_has_its_name_and_filters()
    {
        await SaveAsync(Car(1), Car(1, 2017), Flat(1), Phone(1), Part(1), Goods("tires", "x", 1, new() { Brand = "Michelin" }), Goods("chairs", "x", 1),
            Car(1, change: x => x.Attributes = x.Attributes with { Model = null }), Phone(1, x => x.CategoryCode = "phones-tablets"));
        await RecomputeAsync();
        var products = await Products();
        Assert.Equal(["Apple iPhone 13", "Chairs", "Flats, ვაკე, თბილისი", "Tires, Michelin", "Toyota Prius", "ფარი, Toyota Prius"], products.Select(p => p.Name).Order(StringComparer.Ordinal));
        var flats = products.Single(p => p.CategoryCode == "flats");
        Assert.Equal(["city:თბილისი", "district:ვაკე", "propertyType:flat"], flats.Filters.Select(f => $"{f.Key}:{f.Value.In!.Single()}").Order());
        Assert.Contains("vake", flats.SearchText);
        Assert.Contains("bina", flats.SearchText);
        Assert.Equal(2, products.Single(p => p.Name == "Toyota Prius").ActiveCount); // both years, not the one without a model
        Assert.DoesNotContain("samsung", products.Single(p => p.Name == "Apple iPhone 13").SearchText); // a name of the category, not of this phone
        Assert.Equal((await Stored(await ReadAsync(db => db.Listings.FirstAsync(x => x.CategoryCode == "flats")))).Group!.ProductId, flats.Id);
    }

    [Fact]
    public async Task Products_count_what_the_customer_will_find()
    {
        const string vin = "JTDKN3DU5A0123456";
        var deal = Car(15000, change: x => x.Vin = vin);
        await SaveAsync([.. Cars(16, 20000), deal, Car(15200, change: x => x.Vin = vin), // one good deal, listed twice
            Car(15100, change: x => (x.Vin, x.LastSeen) = (vin, Now.AddDays(-4))), // and once more, an ad not seen for some days: still the same deal
            Car(14500, change: x => x.LastSeen = Now.AddDays(-4)), // check first: not seen for some days
            Car(13000), // check first: too cheap
            Car(null, 2005), Car(100, change: x => x.DealType = DealType.Rent), Car(9000, change: Removed(5))]);
        await RecomputeAsync();
        var prius = Assert.Single(await Products());
        Assert.Equal((20, 1, 2, 13000m, Now.AddHours(-1)), (prius.ActiveCount, prius.GoodDealCount, prius.CheckFirstCount, prius.LowestPriceGel!.Value, prius.LastSeen!.Value));

        // It stays when everything is gone, with 0.
        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ListingStatus.Removed).SetProperty(x => x.RemovedAt, Clock.GetUtcNow())));
        await RecomputeAsync(everything: false);
        prius = Assert.Single(await Products());
        Assert.Equal((0, 0, 0, null, null), (prius.ActiveCount, prius.GoodDealCount, prius.CheckFirstCount, prius.LowestPriceGel, prius.LastSeen));
    }

    [Fact]
    public async Task A_place_without_a_brand_holds_the_branded_goods_too()
    {
        await SaveAsync(Goods("chairs", "a", 30), Goods("chairs", "b", 20, new() { Brand = "Ikea" }), Goods("tables", "c", 10));
        await RecomputeAsync();
        Assert.Equal([("Chairs", 2, 20m), ("Chairs, Ikea", 1, 20m), ("Tables and desks", 1, 10m)], (await Products()).Select(p => (p.Name, p.ActiveCount, p.LowestPriceGel!.Value)));
        Clock.Advance(TimeSpan.FromMinutes(1));
        await SaveAsync(Goods("chairs", "d", 15, new() { Brand = "Ikea" }, x => x.LastSeen = Clock.GetUtcNow()));
        await RecomputeAsync(everything: false);
        Assert.Equal([("Chairs", 3, 15m), ("Chairs, Ikea", 2, 15m), ("Tables and desks", 1, 10m)], (await Products()).Select(p => (p.Name, p.ActiveCount, p.LowestPriceGel!.Value)));
    }
}
