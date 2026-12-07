using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class ProductServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private static FilterValue In(params string[] values) => new() { In = values };

    private static ProductQuery Prius(params (string, FilterValue)[] more) => Query("cars", [("make", In("Toyota")), ("model", In("Prius")), .. more]);

    private static ProductQuery Query(string node, params (string Key, FilterValue Value)[] filters) => new(node, filters.ToDictionary(f => f.Key, f => f.Value));

    private Task<ProductViewDto> ViewAsync(ProductQuery query) => ProductsAsync(async p => (await p.GetProductAsync(query, default))!);

    /// <summary>Sixteen cars: median 20,000, a quarter is at 19,000.</summary>
    private static IEnumerable<Listing> Market(int year = 2016) => Enumerable.Range(0, 16).Select(i => Car(i < 8 ? 19000 : 21000, year));

    private static Source Site(string code, Action<Source>? change = null)
    {
        var site = new Source { Code = code, Name = code, BaseUrl = $"https://www.{code}.ge", Enabled = true };
        change?.Invoke(site);
        return site;
    }

    // ---- product page ----

    [Fact]
    public async Task The_price_is_of_one_named_kind_and_not_of_the_cheap_ones_only()
    {
        var deal = Car(15000);
        await SaveAsync([.. Market(), deal, .. Enumerable.Range(0, 3).Select(_ => Car(25000, 2018))]);
        await RecomputeAsync();
        var view = await ViewAsync(Prius(("year", new() { Min = 2015, Max = 2018 }), ("price", new() { Max = 16000, Currency = "GEL" }), ("rooms", new())));
        Assert.Equal((1, 1, null, null), (view.ListingCount, view.JudgedCount, view.EmptyReason, view.NotEnoughReason));
        Assert.Equal([("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs cleared", 17, DataState.Ok, null),
                ("Toyota Prius 2018, 1.8 l, hybrid, automatic, customs cleared", 3, DataState.NotEnoughData, NotEnoughReason.TooFew)],
            view.Groups.Select(g => (g.Name, g.ListingCount, g.State, g.NotEnoughReason)));
        // With the deal: 15,000, 8 x 19,000, 8 x 21,000. The middle is the ninth.
        Assert.Equal((view.Groups[0].Name, 19000m, 19000m, 21000m, false, PriceBasis.Collected, 17, 0, 0, Confidence.Medium),
            (view.NormalPrice!.GroupName, view.NormalPrice.LowGel, view.NormalPrice.TypicalGel, view.NormalPrice.HighGel, view.NormalPrice.PerM2, view.NormalPrice.Basis,
                view.NormalPrice.Comparables, view.NormalPrice.OwnComparables, view.NormalPrice.FromNeighbours, view.NormalPrice.Confidence));
        Assert.Equal(16400, view.MostToPayGel); // 19,000 x 0.95 / 1.1 = 16,409
        Assert.Equal((deal.Id, 1, 0), (Assert.Single(view.GoodDeals).Id, view.GoodDealsTotal, view.CheckFirstTotal));
        Assert.Empty(view.Others);
        Assert.DoesNotContain("rooms", view.Query.Filters.Keys); // empty filters are left out
        Assert.Null(view.Product); // a product has no year and no price
        Assert.Single(view.WhereToSell);
        Assert.Equal(["usdRate"], view.Evidence.Select(e => e.Code));
        Assert.Null(await ProductsAsync(p => p.GetProductAsync(Query("no-such-place"), default)));
    }

    [Fact]
    public async Task The_page_of_a_product_knows_it_and_shows_every_item_once()
    {
        const string vin = "JTDKN3DU5A0123456";
        await SaveAsync([.. Market(), Car(16400, change: x => x.Vin = vin), Car(15000, change: x => x.Vin = vin), Car(null), Car(18000, change: Removed(5)), Car(100, change: x => x.DealType = DealType.Rent)]);
        await RecomputeAsync();
        var view = await ViewAsync(Prius());
        Assert.Equal(("Toyota Prius", 18, 17, 17), (view.Product!.Name, view.ListingCount, view.PricedCount, view.JudgedCount)); // the one without a price is not judged
        Assert.Equal((1, 15000m, 2), (view.GoodDealsTotal, view.GoodDeals[0].PriceGel!.Value, view.GoodDeals[0].Copies));
        Assert.Equal(17, view.Others.Count);
        Assert.Equal(Now.AddDays(-20), view.LastNewListingAt);
    }

    [Fact]
    public async Task Several_products_have_no_common_price()
    {
        await SaveAsync([.. Enumerable.Range(0, 13).Select(_ => Flat(200_000)), .. Enumerable.Range(0, 14).Select(_ => Flat(300_000, change: x => x.Attributes = x.Attributes with { District = "საბურთალო" }))]);
        await RecomputeAsync();
        var both = await ViewAsync(Query("flats", ("city", In("თბილისი"))));
        Assert.Equal((null, null, 27), (both.NormalPrice, both.NotEnoughReason, both.ListingCount));
        Assert.Equal([14, 13], both.Groups.Select(g => g.ListingCount));
        Assert.Equal([6000m, 4000m], both.Groups.Select(g => g.Latest!.MedianPerM2Gel!.Value));
        var vake = await ViewAsync(Query("flats", ("city", In("თბილისი")), ("district", In("ვაკე"))));
        Assert.Equal((true, 4000m, null), (vake.NormalPrice!.PerM2, vake.NormalPrice.TypicalGel, vake.MostToPayGel)); // how much depends on the area
        Assert.Equal("Flats, ვაკე, თბილისი", vake.Product!.Name);
    }

    [Fact]
    public async Task Others_show_what_is_offered_the_best_first()
    {
        var noPrice = Car(null);
        var unknown = Car(9000, 2005);
        var notFresh = Car(17300, change: x => x.LastSeen = Now.AddDays(-5));
        var negotiate = Car(17500);
        await SaveAsync([noPrice, unknown, notFresh, negotiate, .. Market()]);
        await RecomputeAsync();
        var view = await ViewAsync(Prius());
        Assert.Equal(20, view.ListingCount);
        Assert.Equal(20, view.Others.Count);
        Assert.Equal((negotiate.Id, 19000m), (view.Others[0].Id, view.Others[1].PriceGel!.Value));
        Assert.Equal([unknown.Id, noPrice.Id, notFresh.Id], view.Others.TakeLast(3).Select(x => x.Id));
    }

    [Fact]
    public async Task What_to_check_first_begins_with_the_most_believable()
    {
        var suspicious = SsGeFlat(100_000);
        var notFresh = SsGeFlat(148_000, 51, x => x.LastSeen = Now.AddDays(-10));
        var fair = SsGeFlat(150_000, 52);
        var best = SsGeFlat(150_000, 53);
        await SaveAsync([suspicious, notFresh, fair, best, .. Enumerable.Range(0, 20).Select(_ => SsGeFlat(200_000))]);
        await RecomputeAsync();
        var view = await ViewAsync(Query("flats"));
        Assert.Equal([best.Id, fair.Id, notFresh.Id, suspicious.Id], view.CheckFirst.Select(x => x.Id));
        Assert.Equal((4, 0), (view.CheckFirstTotal, view.GoodDealsTotal));
    }

    /// <summary>An ad of a site that stopped us, not seen for more than 3 days (docs/PLAN_0.10.md, section 5.3): shown with its day, counted in no "seen now" number.</summary>
    [Fact]
    public async Task An_ad_of_a_stopped_site_not_seen_for_3_days_is_shown_with_its_day_and_not_counted()
    {
        var (stale, seen) = (Car(18000, change: x => (x.FirstSeen, x.LastSeen) = (Now.AddDays(-5), Now.AddDays(-4))), Car(18500, change: x => x.LastSeen = Now.AddDays(-3)));
        await SaveAsync([.. Market(), stale, seen, Site("myauto", s => s.BlockedAt = Now.AddDays(-5))]);
        await RecomputeAsync();

        var view = await ViewAsync(Prius());
        var shown = view.GoodDeals.Concat(view.CheckFirst).Concat(view.Others).ToDictionary(x => x.Id, x => x.StaleSince);
        Assert.Equal((new DateOnly(2027, 3, 6), null), (shown[stale.Id], shown[seen.Id]));
        Assert.Equal(17, view.Groups[0].ListingCount);
        Assert.Equal(17, view.Product!.ActiveCount);
        var found = await SearchAsync("prius");
        Assert.Equal(17, Assert.Single(found.Products).ActiveCount);
        Assert.Equal(new DateOnly(2027, 3, 6), found.Listings.Single(x => x.Id == stale.Id).StaleSince);
        Assert.Equal(17, (await AdviseAsync(a => a.GetMarketGroupsAsync("cars", null, 1, 10, default))).Items[0].ListingCount);
        var cars = await ReadAsync(async db => (await CategoryCoverage.LoadAsync(db, await CategoryTree.LoadAsync(db, default), Now, default)).Single(n => n.Code == "cars"));
        Assert.Equal(17, cars.ListingCount);
    }

    [Theory]
    [InlineData("stopped", EmptyReason.SiteStopped)]
    [InlineData("unknown", EmptyReason.NoSite)]
    [InlineData("unread", EmptyReason.NotReadYet)]
    [InlineData("read", EmptyReason.NothingFound)]
    public async Task Says_why_there_is_nothing(string state, EmptyReason reason)
    {
        await SaveAsync(Site("myauto", s => s.BlockedAt = state == "stopped" ? Now : null));
        if (state is "unread" or "read")
            await SaveAsync(new SourceCategory { SourceCode = "myauto", ExternalId = "1", Name = "Cars", CategoryCode = "cars" });
        if (state == "read")
            await SaveAsync(new CollectionRun { SourceCode = "myauto", Kind = RunKind.Rotation, CategoryCode = "cars", Status = RunStatus.Ok, PagesFetched = 1, ItemsSeen = 30, StartedAt = Now, FinishedAt = Now });
        var view = await ViewAsync(Prius());
        Assert.Equal((reason, 0, NotEnoughReason.NotAlike), (view.EmptyReason!.Value, view.ListingCount, view.NotEnoughReason!.Value));
        Assert.Equal("myauto", Assert.Single(view.Sites).SourceCode);
    }

    [Fact]
    public async Task Listings_hidden_by_a_wish_are_no_fault_of_the_site()
    {
        await SaveAsync([Car(20000), Car(21000), Site("myauto", s => s.BlockedAt = Now)]);
        async Task<(EmptyReason?, int)> Why(string key, FilterValue filter) => await ViewAsync(Prius((key, filter))) is var view ? (view.EmptyReason, view.WithoutWordsCount) : default;
        Assert.Equal((EmptyReason.NothingFound, 2), await Why("title", new() { Contains = "under 300,000" }));
        Assert.Equal((EmptyReason.NothingFound, 0), await Why("price", new() { Max = 5000, Currency = "GEL" }));
        Assert.Equal((EmptyReason.SiteStopped, 0), await Why("year", new() { Min = 2020 })); // the site may have one
        Assert.Equal((null, 0), await Why("title", new() { Contains = "prius" }));
    }

    private static OwnPrice Own(decimal price, string node, ListingAttributes attributes, bool sold = false) => new()
    {
        CategoryCode = node, Title = "Own", Attributes = attributes, Price = price, Currency = "GEL", PriceGel = price, PriceUsd = price / Rate, Sold = sold, SeenOn = new(2027, 3, 1), CreatedAt = Now,
    };

    [Fact]
    public async Task Own_prices_give_a_price_where_no_site_can_be_read()
    {
        var a = Car(1).Attributes;
        await SaveAsync([Own(19000, "cars", a), Own(20000, "cars", a), Own(21000, "cars", a), Own(18000, "cars", a, true), Own(20000, "cars", a with { Model = "Camry" })]);
        var view = await ViewAsync(Prius());
        Assert.Equal((4, null, NotEnoughReason.TooFew), (view.OwnPriceCount, view.NormalPrice, view.NotEnoughReason!.Value));
        await SaveAsync(Own(22000, "cars", a, true));
        view = await ViewAsync(Prius(("year", new() { Min = 2016 })));
        Assert.Equal((PriceBasis.Own, 5, 20000m, 16400m, null), (view.NormalPrice!.Basis, view.NormalPrice.OwnComparables, view.NormalPrice.TypicalGel, view.MostToPayGel!.Value, view.NotEnoughReason)); // 18,050 / 1.1
        Assert.Equal(EmptyReason.SiteStopped, view.EmptyReason); // there is still nothing for sale
    }

    [Fact]
    public async Task Own_prices_of_chairs_are_grouped_by_their_condition()
    {
        await SaveAsync([.. Enumerable.Range(0, 5).Select(i => Own(100 + i, "chairs", new() { Condition = "used" })), Own(500, "chairs", new() { Condition = "new" })]);
        var view = await ViewAsync(Query("chairs"));
        Assert.Equal(("Chairs, used", 102m, 5, 6), (view.NormalPrice!.GroupName, view.NormalPrice.TypicalGel, view.NormalPrice.Comparables, view.OwnPriceCount));
    }

    [Fact]
    public async Task Own_prices_do_not_replace_a_market_that_is_too_different()
    {
        var a = Car(1).Attributes;
        await SaveAsync([.. Enumerable.Range(0, 12).Select(i => Car(10000 + 2000 * i)), .. Enumerable.Range(0, 5).Select(_ => Own(20000, "cars", a))]);
        await RecomputeAsync();
        var view = await ViewAsync(Prius());
        Assert.Equal((null, NotEnoughReason.TooDifferent), (view.NormalPrice, view.NotEnoughReason!.Value));
    }

    [Fact]
    public async Task Knows_if_it_is_followed_and_checked()
    {
        var target = Target(Categories.Cars, AlertChannel.App);
        (target.CategoryCode, target.Filters) = ("cars", new(Prius().Filters));
        LiveCheck Check(ProductQuery q) => new() { Name = "c", CategoryCode = "cars", Filters = new(q.Filters), Status = LiveCheckStatus.Done, CreatedAt = Now };
        var mine = Check(Prius());
        await SaveAsync(target, mine);
        await SaveAsync(Check(Prius(("year", new() { Min = 2016 }))));
        var view = await ViewAsync(Prius());
        Assert.Equal((target.Id, mine.Id), (view.FocusTargetId!.Value, view.RecentCheck!.Id));
        Assert.Null((await ViewAsync(Query("cars"))).FocusTargetId);
        await ReadAsync(db => db.LiveChecks.Where(c => c.Id == mine.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, (DateTimeOffset?)Now)));
        Assert.Null((await ViewAsync(Prius())).RecentCheck); // its results are gone, also before they are cleaned up
    }

    // ---- search ----

    private Task<SearchDto> SearchAsync(string text) => ProductsAsync(p => p.SearchAsync(text, default));

    [Fact]
    public async Task Search_leads_somewhere_before_anything_is_stored()
    {
        await SaveAsync(new CatalogOption { SourceCode = "myauto", Category = "cars", Field = "make", Value = "Toyota", SourceValue = "41", ParentValue = "" });
        var found = await SearchAsync("Toyota Prius 2016");
        var choice = Assert.Single(found.Choices);
        Assert.Equal(("cars", "Toyota", 2016m), (choice.CategoryCode, choice.Filters["make"].In!.Single(), choice.Filters["year"].Min!.Value));
        Assert.Contains("chairs", (await SearchAsync("სკამი")).Categories.Select(c => c.Code));
        Assert.Empty((await SearchAsync("   ")).Categories);
    }

    [Fact]
    public async Task Search_finds_products_and_listings_in_both_alphabets()
    {
        var old = Flat(1, change: x => (x.Title, x.FirstSeen) = ("ბინა ვაკეში", Now.AddDays(-30)));
        var fresh = Flat(1, change: x => (x.Title, x.FirstSeen) = ("ბინა ვაკეში", Now.AddDays(-1)));
        await SaveAsync(old, fresh, Car(1), Car(1, change: Removed(5)), Phone(1));
        await RecomputeAsync();
        Assert.Equal("Toyota Prius", Assert.Single((await SearchAsync("pri 2016")).Products).Name);
        Assert.Equal("Flats, ვაკე, თბილისი", Assert.Single((await SearchAsync("2 ოთახი ვაკეში")).Products).Name);
        Assert.Equal([fresh.Id, old.Id], (await SearchAsync("vakeshi bina")).Listings.Select(x => x.Id));
        Assert.Single((await SearchAsync("prius")).Listings); // not the removed one
        Assert.Equal("Apple iPhone 13", Assert.Single((await SearchAsync("აიფონი 13")).Products).Name);
        Assert.Empty((await SearchAsync("100%")).Listings); // no wildcard

        await SaveAsync(Car(30000), Car(900, change: x => x.Attributes = x.Attributes with { Make = "BMW", Model = "X5" }));
        Assert.Equal(1, Assert.Single((await SearchAsync("prius under 5,000")).Listings).PriceGel);
        Assert.Equal(2, (await SearchAsync("prius under $100k")).Listings.Count);
        Assert.Equal("Toyota Prius", Assert.Single((await SearchAsync("prius under 5,000")).Products).Name);

        var chair = Goods("chairs", "Office chairs", 50);
        await SaveAsync(chair, Goods("appliances", "ქვაბების ჩაბარება", 50)); // "chabareba"
        Assert.Equal(chair.Id, Assert.Single((await SearchAsync("chair")).Listings).Id);
        Assert.Equal(chair.Id, Assert.Single((await SearchAsync("chairs")).Listings).Id);
    }

    [Fact]
    public async Task The_address_or_number_of_a_stored_listing_finds_it()
    {
        var flat = Flat(1, change: x => (x.SourceCode, x.ExternalId) = ("ssge", "34567890"));
        await SaveAsync(flat, Site("ssge", s => s.BaseUrl = "https://home.ss.ge"), Site("myauto"));
        foreach (var text in new[] { "https://home.ss.ge/ka/udzravi-qoneba/iyideba-2-otaxiani-bina-vakeshi-34567890", "home.ss.ge/34567890?from=12345", "https://ss.ge/34567890", " 34567890 " })
            Assert.Equal(flat.Id, (await SearchAsync(text)).Link?.Id);
        foreach (var text in new[] { "https://www.myauto.ge/34567890", "https://example.test/34567890", "https://home.ss.ge/11111111", "1234", "https://home.ss.ge/" })
            Assert.Null((await SearchAsync(text)).Link);
    }

    // ---- what is worth buying ----

    private Task<DiscoverDto> DiscoverAsync(decimal? budget = null, string? city = null, ItemSize? size = null, string? node = null) =>
        ProductsAsync(p => p.DiscoverAsync(new DiscoverQuery(budget, city, size, node), default));

    [Fact]
    public async Task Discovery_compares_all_kinds_of_product()
    {
        // Car: room 18,050 - 15,000 = 3,050, 20.33% minus 10 points: 100 x 0.5167 x 0.75 x 0.8 = 31.
        // Phone: 1,425 - 1,100 = 325, 29.55% minus 10 points: 100 x 0.9773 x 0.75 x 0.8 = 58.64.
        var car = Car(15000);
        var phone = Phone(1100, x => x.City = "ბათუმი");
        var flat = SsGeFlat(150_000);
        await SaveAsync([.. Market(), car, .. Enumerable.Range(0, 16).Select(_ => Phone(1500)), phone, .. Enumerable.Range(0, 16).Select(_ => SsGeFlat(200_000)), flat]);
        await RecomputeAsync();

        var all = await DiscoverAsync();
        Assert.Equal([phone.Id, car.Id], all.GoodDeals.Select(x => x.Id));
        Assert.Equal((2, 1, flat.Id, 3), (all.GoodDealsTotal, all.CheckFirstTotal, all.CheckFirst[0].Id, all.ProductsTotal));
        Assert.Equal(["Apple iPhone 13", "Toyota Prius", "Flats, ვაკე, თბილისი"], all.Products.Select(p => p.Product.Name));
        Assert.Equal((35.18m, 29.55m, 1210m, ItemSize.Small, 1, Confidence.Medium), // one deal: 0.5 + 0.5 x 1/5 = 0.6
            (all.Products[0].Score, all.Products[0].TypicalReturnPct!.Value, all.Products[0].MoneyNeededGel!.Value, all.Products[0].Size, all.Products[0].GoodDealCount, all.Products[0].Confidence));
        Assert.Equal((0m, null, 165_000m, 1), (all.Products[2].Score, all.Products[2].TypicalReturnPct, all.Products[2].MoneyNeededGel!.Value, all.Products[2].CheckFirstCount));
        Assert.Equal((1100m, false), (all.LowestPriceGel!.Value, all.CanReadAnySite));
        Assert.All(all.Products, p => Assert.False(p.CostsSet)); // so the return is only the room for them

        Assert.Equal([phone.Id], (await DiscoverAsync(budget: 16499)).GoodDeals.Select(x => x.Id)); // the car needs 16,500 with its costs
        Assert.Equal(2, (await DiscoverAsync(budget: 16500)).GoodDealsTotal);
        Assert.Equal([phone.Id], (await DiscoverAsync(city: " ბათუმი ")).GoodDeals.Select(x => x.Id));
        Assert.Equal([phone.Id], (await DiscoverAsync(size: ItemSize.Large)).GoodDeals.Select(x => x.Id));
        Assert.Equal([car.Id], (await DiscoverAsync(node: "vehicles")).GoodDeals.Select(x => x.Id)); // also a place with different kinds below it
        Assert.Equal((0, null), (await DiscoverAsync(node: "chairs") is var none ? (none.ProductsTotal, none.LowestPriceGel) : default));
    }

    [Fact]
    public async Task The_budget_also_pays_the_costs()
    {
        var a15 = Car(15000);
        var a14 = Car(14500);
        await SaveAsync([.. Market(), a15, a14, new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, Costs = [Fixed(500)] }]);
        await RecomputeAsync();
        Assert.Equal([a14.Id, a15.Id], (await DiscoverAsync(budget: 15500)).GoodDeals.Select(x => x.Id));
        Assert.Equal(a14.Id, Assert.Single((await DiscoverAsync(budget: 15499)).GoodDeals).Id);
        Assert.Empty((await DiscoverAsync(budget: 14999)).GoodDeals);
    }

    [Fact]
    public async Task What_to_check_first_also_needs_the_costs_of_buying()
    {
        var flat = SsGeFlat(150_000);
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => SsGeFlat(250_000)), flat, new CostProfile
        {
            Category = Categories.RealEstate, CostsSet = true, NegotiationPct = 5,
            Costs = [Fixed(3000), new() { Name = "Agent", Type = CostType.PercentOfBuy, Value = 1 }, new() { Name = "Sale", Type = CostType.PercentOfSell, Value = 2 }],
        }]);
        await RecomputeAsync();
        var found = await DiscoverAsync(budget: 154_500);
        Assert.Equal((flat.Id, 154_500m), (Assert.Single(found.CheckFirst).Id, Assert.Single(found.Products).MoneyNeededGel!.Value)); // 150,000 + 1% + 3,000
        Assert.Equal((0, 0), (await DiscoverAsync(budget: 154_499)) is var none ? (none.CheckFirstTotal, none.ProductsTotal) : default);
    }

    [Fact]
    public async Task Removed_stale_suspicious_and_repeated_listings_are_not_suggested()
    {
        Action<Listing> vin = x => x.Vin = "JTDKN3DU5A0123456";
        var best = Car(15000, change: vin);
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => Car(20000)), best,
            Car(15500, change: vin + (x => x.LastSeen = Now.AddDays(-2))), // the same car, posted earlier
            Car(14500, change: Removed(5)), Car(14500, change: x => x.LastSeen = Now.AddDays(-4)), Car(5000)]);
        await RecomputeAsync();
        var found = await DiscoverAsync();
        Assert.Equal(best.Id, Assert.Single(found.GoodDeals).Id);
        Assert.Equal(1, Assert.Single(found.Products).GoodDealCount);
    }

    [Fact]
    public async Task A_product_compares_cities_and_seller_types()
    {
        IEnumerable<Listing> Cars(int count, decimal price, string city, SellerType seller = SellerType.Private) =>
            Enumerable.Range(0, count).Select(_ => Car(price, change: x => (x.City, x.SellerType) = (city, seller)));
        await SaveAsync([
            .. Cars(3, 21000, "თბილისი", SellerType.Dealer), .. Cars(12, 20000, "თბილისი"), .. Cars(3, 16000, "ქუთაისი"),
            .. Cars(2, 12000, "ბათუმი"), // too few for a channel
            new CostProfile
            {
                Category = Categories.Cars, CostsSet = true, NegotiationPct = 5,
                Costs = [Fixed(700), Fixed(100, "myauto"), new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 1 }],
            }]);
        await RecomputeAsync();
        var view = await ViewAsync(Prius());
        Assert.Equal([("ქუთაისი", SellerType.Private, 16000m, 3), ("თბილისი", SellerType.Private, 20000m, 12), ("თბილისი", SellerType.Dealer, 21000m, 3)],
            view.WhereToBuy.Select(c => (c.City!, c.SellerType!.Value, c.MedianGel, c.ListingCount)));
        Assert.All(view.WhereToBuy, c => Assert.Null(c.ExpectedNetGel));
        // Tbilisi: 15 listings, median 20,000. 20,000 x 0.95 = 19,000, minus 1% and 100. The 700 is no selling cost.
        Assert.Equal([("თბილისი", 20000m, 18710m), ("ქუთაისი", 16000m, 14948m)], view.WhereToSell.Select(c => (c.City!, c.MedianGel, c.ExpectedNetGel!.Value)));
        Assert.Null(view.WhereToSell[0].SellerType);
    }

    [Fact]
    public async Task While_the_sites_are_stopped_there_is_still_something_to_check()
    {
        var flat = SsGeFlat(150_000, change: x => x.LastSeen = Now.AddDays(-20));
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => SsGeFlat(200_000)), flat, .. Market(), Car(15000, change: x => x.LastSeen = Now.AddDays(-5)),
            Site("ssge", s => (s.BlockedAt, s.BlockedKind) = (Now, StopKind.RateLimited)), Site("nbg")]);
        await RecomputeAsync();
        var found = await DiscoverAsync();
        Assert.Equal((0, 2, false), (found.GoodDealsTotal, found.CheckFirstTotal, found.CanReadAnySite)); // a bank is no market
        await SaveAsync(Site("myhome"));
        Assert.True((await DiscoverAsync()).CanReadAnySite);
    }

    [Fact]
    public async Task A_good_deal_that_nobody_has_seen_for_days_is_none_also_before_it_is_calculated_again()
    {
        await SaveAsync([.. Market(), Car(15000)]);
        await RecomputeAsync();
        Assert.Equal((1, 1), ((await DiscoverAsync()).GoodDealsTotal, (await ViewAsync(Prius())).GoodDealsTotal));
        Clock.Advance(TimeSpan.FromDays(4));
        Assert.Equal(1, await ReadAsync(db => db.ListingValuations.CountAsync(v => v.Verdict == Verdict.Buy)));
        var (found, view) = (await DiscoverAsync(), await ViewAsync(Prius()));
        Assert.Equal((0, 0, 0), (found.GoodDealsTotal, view.GoodDealsTotal, view.GoodDeals.Count));
        Assert.Contains(view.Others, x => x.PriceGel == 15000);
    }

    // ---- live check ----

    private static LiveCheckListing Read(int check, Listing x) => new()
    {
        LiveCheckId = check, SourceCode = x.SourceCode, ExternalId = x.ExternalId, SeenAt = Now,
        Data = new TemporaryListing
        {
            Url = x.Url, Title = x.Title, Category = x.Category, CategoryCode = x.CategoryCode, DealType = x.DealType, SellerType = x.SellerType, City = x.City, AreaM2 = x.AreaM2,
            Attributes = x.Attributes, Price = x.Price, Currency = x.Currency, PriceGel = x.PriceGel, PriceUsd = x.PriceUsd,
        },
    };

    [Fact]
    public async Task A_live_check_judges_what_it_read_and_stores_nothing()
    {
        var check = new LiveCheck { Name = "c", CategoryCode = "cars", Status = LiveCheckStatus.Running, CreatedAt = Now, Filters = new(Prius(("price", new() { Max = 16000, Currency = "GEL" })).Filters) };
        var known = Car(15500);
        // Ten stored and six read ones at 19,000 to 21,000.
        await SaveAsync([.. Enumerable.Range(0, 10).Select(i => Car(i < 5 ? 19000 : 21000)), Car(5000, change: x => x.MarketSeenAt = x.LastSeen = Now.AddDays(-31)), known, check]);
        var deal = Car(15000);
        await SaveAsync([.. Enumerable.Range(0, 6).Select(i => Read(check.Id, Car(i < 3 ? 19000 : 21000))), Read(check.Id, deal), Read(check.Id, Car(12000, change: x => x.DealType = DealType.Rent)),
            new LiveCheckListing { LiveCheckId = check.Id, SourceCode = known.SourceCode, ExternalId = known.ExternalId, ListingId = known.Id, SeenAt = Now }]);
        var result = (await ProductsAsync(p => p.GetLiveCheckResultAsync(check.Id, default)))!;
        Assert.Equal((2, 18, 19000m), (result.MatchCount, result.Comparables, result.NormalPrice!.TypicalGel)); // 15,000 15,500 8 x 19,000 8 x 21,000: the ninth and tenth
        Assert.Equal([(0L, 15000m), (known.Id, 15500m)], result.GoodDeals.Select(x => (x.Id, x.PriceGel!.Value)));
        Assert.Equal((0, 18), (Assert.Single(result.Groups).Id, result.Groups[0].ListingCount));
        Assert.Equal((0, 0), (await ReadAsync(db => db.ProductGroups.CountAsync()), await ReadAsync(db => db.ListingValuations.CountAsync())));
        Assert.Null(await ProductsAsync(p => p.GetLiveCheckResultAsync(-1, default)));
    }

    [Fact]
    public async Task A_live_check_that_found_little_still_shows_the_offers_and_why_there_is_no_price()
    {
        var check = new LiveCheck { Name = "c", CategoryCode = "chairs", Status = LiveCheckStatus.Done, CreatedAt = Now };
        await SaveAsync(check);
        await SaveAsync(Read(check.Id, Goods("chairs", "კარგი სკამი", 50)), Read(check.Id, Goods("chairs", "სკამი", 40)));
        var result = (await ProductsAsync(p => p.GetLiveCheckResultAsync(check.Id, default)))!;
        Assert.Equal((2, null, NotEnoughReason.NotAlike), (result.MatchCount, result.NormalPrice, result.NotEnoughReason!.Value));
        Assert.Equal([40m, 50m], result.Others.Select(x => x.PriceGel!.Value));
    }
}
