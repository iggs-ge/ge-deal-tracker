using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class DealCheckServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private static readonly ListingAttributes Prius = Car(1).Attributes;

    private static DealCheckInputDto Input(string node, string title, decimal price, ListingAttributes attributes, decimal? area = null, string? city = null,
        IReadOnlyList<CostItem>? costs = null, string? url = null) => new(node, title, attributes, city, area, price, "GEL", url, null, costs);

    private async Task<DealCheckDto> CheckAsync(DealCheckInputDto input)
    {
        var check = new DealCheck { CategoryCode = input.CategoryCode, Input = input, CreatedAt = Now, UpdatedAt = Now };
        await SaveAsync(check);
        return (await DealsAsync(d => d.GetAsync(check.Id, default)))!;
    }

    [Fact]
    public async Task Is_judged_like_a_collected_listing_and_nothing_is_stored()
    {
        await SaveAsync(Enumerable.Range(0, 16).Select(i => Car(i < 8 ? 19000 : 21000)));
        await RecomputeAsync();
        var check = await CheckAsync(Input("cars", "Prius", 15000, Prius));
        // resale 19,000 x 0.95 = 18,050, without costs the most is 18,050 / 1.1 = 16,409
        Assert.Equal((Verdict.Buy, 20000m, 25m, 15000m, 14250m, 3050m, null),
            (check.Plan.Verdict, check.Plan.Valuation!.MarketPriceGel!.Value, check.Plan.Valuation.BelowMarketPct!.Value, check.Plan.Valuation.MaxBuyGel!.Value,
                check.Plan.Valuation.FirstOfferGel!.Value, check.Plan.Valuation.RoomGel!.Value, check.Plan.Valuation.NetProfitGel));
        Assert.Equal((PriceBasis.Collected, 19000m, 20000m, 21000m, 16, 0), (check.NormalPrice!.Basis, check.NormalPrice.LowGel, check.NormalPrice.TypicalGel,
            check.NormalPrice.HighGel, check.NormalPrice.Comparables, check.NormalPrice.OwnComparables));
        Assert.Equal("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs cleared", check.NormalPrice.GroupName);
        Assert.Equal((16, 12), (check.Comparables.Count, check.Plan.MinComparables));
        Assert.Single(check.Plan.WhereToSell);
        Assert.Equal("customs", check.Checklist.Single(c => c.Code == "customs").Code);
        Assert.Equal((16, 16), (await ReadAsync(db => db.Listings.CountAsync()), await ReadAsync(db => db.ListingValuations.CountAsync())));
        Assert.Null(await DealsAsync(d => d.GetAsync(-1, default)));
    }

    [Fact]
    public async Task Costs_of_this_item_replace_the_saved_ones()
    {
        await SaveAsync([.. Enumerable.Range(0, 16).Select(i => Car(i < 8 ? 19000 : 21000)),
            new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, Costs = [Fixed(1000)] }]);
        await RecomputeAsync();
        Assert.Equal(2050, (await CheckAsync(Input("cars", "Prius", 15000, Prius))).Plan.Valuation!.NetProfitGel); // 18,050 - 15,000 - 1,000
        var plan = (await CheckAsync(Input("cars", "Prius", 15000, Prius, costs: [Fixed(300)]))).Plan;
        Assert.Equal((2750m, 300m), (plan.Valuation!.NetProfitGel!.Value, Assert.Single(plan.Costs).AmountGel));
    }

    [Fact]
    public async Task The_stored_listing_behind_its_link_is_not_compared_with_itself()
    {
        var itself = Car(15000);
        itself.ExternalId = "123456789";
        await SaveAsync([itself, .. Enumerable.Range(0, 12).Select(_ => Car(20000)), new Source { Code = "myauto", Name = "myauto.ge", BaseUrl = "https://www.myauto.ge" }]);
        await RecomputeAsync();
        Assert.Equal(13, (await CheckAsync(Input("cars", "Prius", 15000, Prius))).Plan.Valuation!.Comparables);
        Assert.Equal(12, (await CheckAsync(Input("cars", "Prius", 15000, Prius, url: "https://www.myauto.ge/ka/pr/123456789/prius?x=1"))).Plan.Valuation!.Comparables);
    }

    private static OwnPrice Own(decimal price, bool sold = false, ListingAttributes? attributes = null, string node = "cars", int daysAgo = 10, string title = "Own", decimal? area = null,
        string? city = null) => new()
    {
        CategoryCode = node, Title = title, Attributes = attributes ?? Prius, Price = price, Currency = "GEL", PriceGel = price, PriceUsd = price / Rate, Sold = sold,
        SeenOn = new DateOnly(2027, 3, 10).AddDays(-daysAgo), AreaM2 = area, City = city, CreatedAt = Now,
    };

    private static OwnPrice[] FiveCars => [Own(19000), Own(20000), Own(21000), Own(18000, sold: true), Own(22000, sold: true)];

    [Fact]
    public async Task Five_own_prices_give_an_answer_but_never_a_good_deal()
    {
        await SaveAsync([.. FiveCars[..4], Own(20000, daysAgo: 181), Own(20000, attributes: Prius with { Fuel = "diesel" })]);
        var four = await CheckAsync(Input("cars", "Prius", 15000, Prius));
        Assert.Equal((Verdict.NotEnoughData, NotEnoughReason.TooFew, 4, 5), (four.Plan.Verdict, four.Plan.Valuation!.NotEnoughReason!.Value, four.Plan.Valuation.Comparables, four.Plan.MinComparables));
        Assert.Null(four.NormalPrice);
        Assert.Equal(4, four.OwnPrices.Count);

        await SaveAsync(FiveCars[4]);
        var check = await CheckAsync(Input("cars", "Prius", 15000, Prius));
        Assert.Equal((PriceBasis.Own, 19000m, 20000m, 21000m, 5, 5, Confidence.Low), (check.NormalPrice!.Basis, check.NormalPrice.LowGel, check.NormalPrice.TypicalGel,
            check.NormalPrice.HighGel, check.NormalPrice.Comparables, check.NormalPrice.OwnComparables, check.NormalPrice.Confidence));
        var v = check.Plan.Valuation!;
        Assert.Equal((Verdict.CheckFirst, 25m, 15000m, 14250m, null), (check.Plan.Verdict, v.BelowMarketPct!.Value, v.MaxBuyGel!.Value, v.FirstOfferGel!.Value, v.NetProfitGel));
        Assert.Empty(check.Comparables);
        Assert.Empty(check.Plan.WhereToSell);

        // Paid prices without a discount: 18,000 18,050 19,000 19,950 22,000. A quarter is at 18,050.
        v = (await CheckAsync(Input("cars", "Prius", 15000, Prius, costs: [Fixed(500)]))).Plan.Valuation!;
        Assert.Equal((18050m, 2550m, Verdict.CheckFirst), (v.ExpectedResaleGel!.Value, v.NetProfitGel!.Value, v.Verdict));
        Assert.Equal(Verdict.Negotiate, (await CheckAsync(Input("cars", "Prius", 17000, Prius))).Plan.Verdict); // 16,409 is the most
    }

    [Fact]
    public async Task Own_prices_help_out_only_when_there_are_too_few_collected_ones()
    {
        await SaveAsync([.. Enumerable.Range(0, 6).Select(_ => Car(20000)), Own(30000), Own(30000)]);
        await RecomputeAsync();
        var both = (await CheckAsync(Input("cars", "Prius", 15000, Prius))).NormalPrice!;
        Assert.Equal((PriceBasis.Both, 8, 2, 20000m, Confidence.Low), (both.Basis, both.Comparables, both.OwnComparables, both.TypicalGel, both.Confidence));
        await SaveAsync(Enumerable.Range(0, 6).Select(_ => Car(20000)));
        await RecomputeAsync();
        var collected = (await CheckAsync(Input("cars", "Prius", 15000, Prius))).NormalPrice!;
        Assert.Equal((PriceBasis.Collected, 12, 0), (collected.Basis, collected.Comparables, collected.OwnComparables));
        Assert.Equal(0, await ReadAsync(db => db.MarketPrices.CountAsync(m => m.Comparables > 12))); // they never reach the stored prices
    }

    [Fact]
    public async Task Five_chairs_from_a_market_are_enough_for_a_chair()
    {
        var used = new ListingAttributes { Condition = "used" };
        Assert.Equal((Verdict.NotValued, NotEnoughReason.NotAlike), await Answer(60, used));
        await SaveAsync([Own(100, attributes: used, node: "chairs", title: "Office chair"), Own(110, attributes: used, node: "chairs"), Own(100, attributes: used, node: "chairs"),
            Own(90, attributes: used, node: "chairs"), Own(500, attributes: new() { Condition = "new" }, node: "chairs"), Own(300, attributes: used with { Quantity = 4 }, node: "chairs"),
            Own(100, attributes: used, node: "tables")]);
        Assert.Equal((Verdict.NotEnoughData, NotEnoughReason.TooFew), await Answer(80, used));
        await SaveAsync(Own(100, attributes: used, node: "chairs"));
        Assert.Equal((Verdict.CheckFirst, null), await Answer(80, used)); // resale 95, the most 86
        Assert.Equal((Verdict.NotEnoughData, NotEnoughReason.TooFew), await Answer(80, used with { Quantity = 4 }));
        var price = (await CheckAsync(Input("chairs", "კარგი სკამი", 80, used))).NormalPrice!;
        Assert.Equal(("Chairs, used", 5, 100m), (price.GroupName, price.OwnComparables, price.TypicalGel));
        Assert.Equal((Verdict.NotValued, NotEnoughReason.NotAlike), await AnswerFor("გატეხილი სკამი")); // a broken one is no chair for 100
        Assert.Equal((Verdict.NotValued, NotEnoughReason.NotAlike), await Answer(80, new() { Condition = "for_parts" }));

        async Task<(Verdict, NotEnoughReason?)> Answer(decimal p, ListingAttributes a) => await CheckAsync(Input("chairs", "კარგი სკამი", p, a)) is var c ? (c.Plan.Verdict, c.Plan.Valuation!.NotEnoughReason) : default;
        async Task<(Verdict, NotEnoughReason?)> AnswerFor(string title) => await CheckAsync(Input("chairs", title, 80, used)) is var c ? (c.Plan.Verdict, c.Plan.Valuation!.NotEnoughReason) : default;
    }

    [Fact]
    public async Task One_tire_is_not_a_set_and_another_size_is_not_alike()
    {
        ListingAttributes Tire(int? pieces, string? size = "205/55 R16", string? brand = null) => new() { Condition = "used", Quantity = pieces, Size = size, Brand = brand };
        await SaveAsync([.. Enumerable.Range(0, 3).Select(_ => Own(400, attributes: Tire(4), node: "tires")), Own(400, attributes: Tire(4, null), node: "tires"),
            Own(400, attributes: Tire(4, brand: "Nokian"), node: "tires"), Own(100, attributes: Tire(1), node: "tires"), Own(900, attributes: Tire(4, "225/45 R18"), node: "tires")]);
        async Task<int> Alike(ListingAttributes a) => (await CheckAsync(Input("tires", "ზამთრის საბურავები", 300, a))).Plan.Valuation!.Comparables;
        Assert.Equal(5, await Alike(Tire(4)));
        Assert.Equal(1, await Alike(Tire(1)));
        Assert.Equal(4, await Alike(Tire(4, brand: "Michelin"))); // not the Nokian
        Assert.Equal(0, await Alike(Tire(null)));
    }

    // ---- fields that were left empty ----

    private static readonly ListingAttributes PriusWithoutDetails = new() { Make = "Toyota", Model = "Prius", Year = 2016, Fuel = "hybrid" };

    private static IEnumerable<Listing> Cars(int count, Func<ListingAttributes, ListingAttributes>? change = null, decimal price = 20000) =>
        Enumerable.Range(0, count).Select(i => Car(price + (i % 2 == 0 ? -1000 : 1000), change: x => x.Attributes = change is null ? x.Attributes : change(x.Attributes)));

    [Fact]
    public async Task An_empty_field_agrees_with_every_collected_one_but_is_never_proven()
    {
        await SaveAsync([.. Cars(31), .. Cars(13, a => a with { Fuel = "diesel" }, 40000)]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails));
        var v = check.Plan.Valuation!;
        Assert.Equal((Verdict.CheckFirst, 31, Confidence.Low), (check.Plan.Verdict, v.Comparables, v.Confidence));
        Assert.Equal((null, null, null, null), (v.MaxBuyGel, v.FirstOfferGel, v.RoomGel, v.NetProfitGel));
        // All of them are one kind, and the customer sees which one.
        Assert.Equal(("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs cleared", PriceBasis.Collected), (check.NormalPrice!.GroupName, check.NormalPrice.Basis));
        Assert.Equal(20, check.Comparables.Count);
        Assert.Equal(Verdict.Buy, (await CheckAsync(Input("cars", "Prius", 15000, Prius))).Plan.Verdict);
        // What was filled in must agree.
        Assert.Equal((Verdict.NotEnoughData, 0), (await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails with { Gearbox = "manual" }))).Plan is var p ? (p.Verdict, p.Valuation!.Comparables) : default);
    }

    [Fact]
    public async Task Of_several_kinds_that_agree_the_answer_is_for_the_cheapest_and_says_which_one()
    {
        static ListingAttributes NotCleared(ListingAttributes a) => a with { CustomsCleared = false };
        await SaveAsync([.. Cars(36, price: 26000), .. Cars(20, NotCleared, 16400)]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("cars", "Prius", 14300, PriusWithoutDetails));
        Assert.Equal(("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs not cleared", 20, 16400m, 15400m, 17400m, Confidence.Low), (check.NormalPrice!.GroupName,
            check.NormalPrice.Comparables, check.NormalPrice.TypicalGel, check.NormalPrice.LowGel, check.NormalPrice.HighGel, check.NormalPrice.Confidence));
        Assert.Equal((12.8m, null), (Math.Round(check.Plan.Valuation!.BelowMarketPct!.Value, 1), check.Plan.Valuation.MaxBuyGel));
        Assert.All(check.Comparables, c => Assert.False(c.Attributes.CustomsCleared));
        // Where it is said, only that kind counts.
        Assert.Equal(26000, (await CheckAsync(Input("cars", "Prius", 14300, PriusWithoutDetails with { CustomsCleared = true }))).NormalPrice!.TypicalGel);
    }

    [Fact]
    public async Task Too_few_of_each_kind_are_not_enough_together()
    {
        await SaveAsync([.. Cars(8), .. Cars(9, a => a with { CustomsCleared = false }, 19000)]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails));
        Assert.Equal((NotEnoughReason.TooFew, 9, null), (check.Plan.Valuation!.NotEnoughReason!.Value, check.Plan.Valuation.Comparables, check.NormalPrice));
    }

    [Fact]
    public async Task Used_and_new_goods_have_no_price_together()
    {
        var washer = new ListingAttributes { Brand = "Bosch", Model = "WAT28" };
        await SaveAsync([.. Enumerable.Range(0, 20).Select(i => Goods("washing-machines", "Bosch WAT28", 530 + 2 * i, washer with { Condition = "used" })),
            .. Enumerable.Range(0, 20).Select(i => Goods("washing-machines", "Bosch WAT28", 1130 + 2 * i, washer with { Condition = "new" }))]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("washing-machines", "Bosch", 500, washer));
        Assert.Equal(("Bosch WAT28, used", 20, 549m), (check.NormalPrice!.GroupName, check.NormalPrice.Comparables, check.NormalPrice.TypicalGel));
    }

    [Fact]
    public async Task Own_prices_of_different_kinds_are_not_put_together_either()
    {
        var notCleared = Prius with { CustomsCleared = false };
        await SaveAsync([.. Enumerable.Range(0, 3).Select(i => Own(20000 + i)), .. Enumerable.Range(0, 3).Select(i => Own(17000 + i, attributes: notCleared))]);
        Assert.Equal((NotEnoughReason.TooFew, 3), (await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails))).Plan.Valuation is var few ? (few!.NotEnoughReason, few.Comparables) : default);
        // One that does not say it agrees with both.
        await SaveAsync(Own(17000, attributes: PriusWithoutDetails), Own(17000, attributes: PriusWithoutDetails));
        var price = (await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails))).NormalPrice!;
        Assert.Equal(("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs not cleared", 5), (price.GroupName, price.OwnComparables));

        var chairs = Enumerable.Range(0, 5).SelectMany(i => new[] { Own(100 + i, attributes: new() { Condition = "used" }, node: "chairs"), Own(130 + i, attributes: new() { Condition = "new" }, node: "chairs") });
        await SaveAsync(chairs);
        price = (await CheckAsync(Input("chairs", "სკამი", 80, new()))).NormalPrice!;
        Assert.Equal(("Chairs, used", 5, 102m), (price.GroupName, price.OwnComparables, price.TypicalGel));

        ListingAttributes Tires(string? size) => new() { Condition = "used", Quantity = 4, Size = size };
        await SaveAsync(Enumerable.Range(0, 5).SelectMany(i => new[] { Own(400 + i, attributes: Tires("205/55 R16"), node: "tires"), Own(500 + i, attributes: Tires("225/45 R18"), node: "tires") }));
        price = (await CheckAsync(Input("tires", "საბურავები", 300, Tires(null)))).NormalPrice!;
        Assert.Equal(("Tires, 205/55 R16, used, 4 pieces", 5, 402m), (price.GroupName, price.OwnComparables, price.TypicalGel));
    }

    [Fact]
    public async Task Phones_without_storage_and_goods_without_a_condition_have_similar_ones()
    {
        var washer = new ListingAttributes { Brand = "Bosch", Model = "WAT28", Condition = "used" };
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => Phone(1400)), .. Enumerable.Range(0, 16).Select(i => Goods("washing-machines", "Bosch WAT28", 700 + i, washer))]);
        await RecomputeAsync();
        var phone = await CheckAsync(Input("phones", "iPhone 13", 1040, new() { Brand = "Apple", Model = "iPhone 13", Condition = "used" }));
        Assert.Equal((16, "Apple iPhone 13, 128 GB, used"), (phone.Plan.Valuation!.Comparables, phone.NormalPrice!.GroupName));
        var bosch = await CheckAsync(Input("washing-machines", "Bosch", 500, washer with { Condition = null }));
        Assert.Equal((16, "Bosch WAT28, used"), (bosch.Plan.Valuation!.Comparables, bosch.NormalPrice!.GroupName));
    }

    [Fact]
    public async Task An_empty_storage_gives_no_better_answer_than_the_smallest_one_also_when_many_do_not_say_it()
    {
        static IEnumerable<Listing> Phones(int count, int? storage, decimal from, decimal step) =>
            Enumerable.Range(0, count).Select(i => Phone(from + step * i, x => x.Attributes = x.Attributes with { StorageGb = storage }));
        await SaveAsync([.. Phones(30, 128, 1000, 5), .. Phones(30, 512, 1400, 5), .. Phones(20, null, 1150, 18)]);
        await RecomputeAsync();
        ListingAttributes Iphone(int? storage) => new() { Brand = "Apple", Model = "iPhone 13", Condition = "used", StorageGb = storage };
        Assert.Equal(Verdict.Skip, (await CheckAsync(Input("phones", "iPhone 13", 1010, Iphone(128)))).Plan.Verdict);
        var check = await CheckAsync(Input("phones", "iPhone 13", 1010, Iphone(null)));
        Assert.Equal((Verdict.Skip, "Apple iPhone 13, 128 GB, used", Confidence.Low), (check.Plan.Verdict, check.NormalPrice!.GroupName, check.NormalPrice.Confidence));
        Assert.Contains(WarningCode.DetailNotSaid, check.Plan.Valuation!.Warnings);
    }

    [Fact]
    public async Task An_empty_customs_status_gives_no_better_answer_than_not_cleared()
    {
        await SaveAsync([.. Cars(30, price: 26000), .. Cars(30, a => a with { CustomsCleared = false }, 18100), .. Cars(16, a => a with { CustomsCleared = null }, 24000)]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("cars", "Prius", 18200, Prius with { CustomsCleared = null }));
        Assert.Equal((Verdict.Skip, "Toyota Prius 2016, 1.8 l, hybrid, automatic, customs not cleared"), (check.Plan.Verdict, check.NormalPrice!.GroupName));
    }

    [Fact]
    public async Task Where_nobody_says_a_detail_and_the_others_do_the_lower_price_counts_but_one_that_does_not_exist_is_no_doubt()
    {
        var washer = new ListingAttributes { Brand = "Bosch", Model = "WAT28", Condition = "used" };
        await SaveAsync([.. Enumerable.Range(0, 16).Select(i => Goods("washing-machines", "Bosch WAT28", 700 + i, washer))]);
        await RecomputeAsync();
        Assert.Equal(Verdict.Buy, (await CheckAsync(Input("washing-machines", "Bosch", 520, washer))).Plan.Verdict); // nobody says a size
        await SaveAsync([.. Enumerable.Range(0, 16).Select(i => Goods("washing-machines", "Bosch WAT28", 500 + i, washer with { Size = "6 kg" }))]);
        await RecomputeAsync();
        var check = await CheckAsync(Input("washing-machines", "Bosch", 520, washer));
        Assert.Equal((Verdict.Skip, "Bosch WAT28, 6 kg, used"), (check.Plan.Verdict, check.NormalPrice!.GroupName));
    }

    [Fact]
    public async Task Tires_are_found_by_their_fields_and_nobody_guesses_how_many()
    {
        // As the collector stores them: size and number of pieces come from the title, so they are there twice.
        string[] titles = ["Michelin 205/55 R16 4 ცალი", "Michelin 205/55R16 4 ცალი", "მიშლენი 205/55/R16 4ცალი", "Michelin 205/55 R16 4 ცალი 2022 წელი"];
        await SaveAsync(Enumerable.Range(0, 16).Select(i => Goods("tires", titles[i % 4], 400 + i, new() { Condition = "used", Quantity = 4, Size = "205/55 R16" })));
        await RecomputeAsync();
        var michelin = new ListingAttributes { Brand = "Michelin", Size = "205/55 R16", Quantity = 4 };
        Assert.Equal(16, (await CheckAsync(Input("tires", "ზამთრის საბურავები", 300, michelin))).Plan.Valuation!.Comparables);
        Assert.Equal(0, (await CheckAsync(Input("tires", "ზამთრის საბურავები", 300, michelin with { Quantity = null }))).Plan.Valuation!.Comparables);
        var check = await CheckAsync(Input("tires", "Michelin 205/55 R16", 340, new() { Condition = "used", Size = "205/55 R16", Quantity = 4 }));
        Assert.Equal((Verdict.CheckFirst, 16), (check.Plan.Verdict, check.Plan.Valuation!.Comparables));
        Assert.EndsWith(" 205/55 R16, used, 4 pieces", check.NormalPrice!.GroupName); // the brand as the first ad writes it
    }

    [Fact]
    public async Task An_empty_field_agrees_with_every_own_price_and_the_other_way_round()
    {
        await SaveAsync([.. FiveCars, .. Enumerable.Range(0, 5).Select(i => Own(100 + i, attributes: new() { Condition = "used" }, node: "chairs"))]);
        var car = await CheckAsync(Input("cars", "Prius", 15000, PriusWithoutDetails));
        Assert.Equal((Verdict.CheckFirst, PriceBasis.Own, 5), (car.Plan.Verdict, car.NormalPrice!.Basis, car.NormalPrice.OwnComparables));
        var chair = await CheckAsync(Input("chairs", "სკამი", 80, new()));
        Assert.Equal(("Chairs, used", 5), (chair.NormalPrice!.GroupName, chair.NormalPrice.OwnComparables));

        await SaveAsync(Enumerable.Range(0, 5).Select(i => Own(7000 + i, attributes: PriusWithoutDetails with { Model = "Aqua" })));
        Assert.Equal(5, (await CheckAsync(Input("cars", "Aqua", 6000, Prius with { Model = "Aqua" }))).NormalPrice!.OwnComparables);
    }

    [Fact]
    public async Task Too_different_own_prices_give_no_price()
    {
        await SaveAsync(Own(8000), Own(9000), Own(20000), Own(27000), Own(28000)); // (27,000 - 9,000) / 20,000
        Assert.Equal(NotEnoughReason.TooDifferent, (await CheckAsync(Input("cars", "Prius", 15000, Prius))).Plan.Valuation!.NotEnoughReason);
    }

    [Fact]
    public async Task A_car_with_a_known_mileage_is_compared_with_own_prices_without_one()
    {
        await SaveAsync([.. Enumerable.Range(0, 5).Select(_ => Own(20000, attributes: Prius with { Mileage = null })), Own(20000, attributes: Prius with { Mileage = 20 })]);
        Assert.Equal(5, (await CheckAsync(Input("cars", "Prius", 15000, Prius))).NormalPrice!.OwnComparables);
    }

    [Fact]
    public async Task A_flat_is_compared_per_m2()
    {
        var a = Flat(1).Attributes;
        await SaveAsync(Enumerable.Range(0, 5).Select(i => Own(4000 * (45 + i), attributes: a with { BuildingStatus = null }, node: "flats", area: 45 + i, city: "თბილისი")));
        var check = await CheckAsync(Input("flats", "ბინა", 160_000, a, 50, "თბილისი"));
        Assert.Equal((true, 4000m, 200_000m, 20m), (check.NormalPrice!.PerM2, check.NormalPrice.TypicalGel, check.Plan.Valuation!.MarketPriceGel!.Value, check.Plan.Valuation.BelowMarketPct!.Value));
        Assert.Contains(WarningCode.MixedBuildings, check.Plan.Valuation.Warnings);
    }

    [Fact]
    public async Task A_plan_with_other_costs_is_not_saved()
    {
        var car = Car(15000);
        await SaveAsync([car, .. Enumerable.Range(0, 16).Select(i => Car(i < 8 ? 19000 : 21000))]);
        await RecomputeAsync();
        var plan = (await DealsAsync(d => d.PlanWithCostsAsync(car.Id, [Fixed(500), new() { Name = "Wash", Type = CostType.PercentOfBuy, Value = 1 }], default)))!;
        // 18,050 - 500 = 17,550, / 1.11 = 15,810. Net: 18,050 - 15,000 - 500 - 150
        Assert.Equal((Verdict.Buy, 2400m, 15000m), (plan.Verdict, plan.Valuation!.NetProfitGel!.Value, plan.Valuation.MaxBuyGel!.Value));
        Assert.Equal([500m, 150m], plan.Costs.Select(c => c.AmountGel));
        Assert.Equal(Verdict.Negotiate, (await DealsAsync(d => d.PlanWithCostsAsync(car.Id, [Fixed(3000)], default)))!.Verdict); // 15,050 / 1.1 = 13,681
        Assert.False((await DealsAsync(d => d.PlanWithCostsAsync(car.Id, null, default)))!.Valuation!.CostsSet);
        Assert.Null((await ReadAsync(db => db.ListingValuations.SingleAsync(v => v.ListingId == car.Id))).NetProfitGel);
        Assert.Null(await DealsAsync(d => d.PlanWithCostsAsync(-1, null, default)));
    }
}
