using System.Net;
using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>Choosing a product, watching it, what is worth buying, checking a deal, own prices. The rules are tested in GeDeals.Valuation.Tests.</summary>
public class MarketEndpointsTests : IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static readonly Dictionary<string, FilterValue> NoFilters = [];
    private static readonly DateOnly Today = new(2026, 12, 2);
    private readonly ApiFactory _app = new();
    private int _nextId;

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private Listing Prius(decimal priceGel)
    {
        var x = new Listing
        {
            SourceCode = SourceCodes.MyAuto, ExternalId = $"{++_nextId}", Url = "https://example.test/1", Title = $"Toyota Prius {_nextId}",
            Category = Categories.Cars, CategoryCode = "cars", City = "თბილისი", DealType = DealType.Sale, SellerType = SellerType.Private,
            Attributes = new() { Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", CustomsCleared = true, RightHandDrive = false, Mileage = 100_000 + 1000 * _nextId },
            Price = priceGel, Currency = "GEL", PriceGel = priceGel, PriceUsd = priceGel / 2.5m, FirstSeen = ApiFactory.Start.AddDays(-20), LastSeen = ApiFactory.Start, MarketSeenAt = ApiFactory.Start,
        };
        x.SearchText = SearchText.Of(x);
        return x;
    }

    /// <summary>Sixteen cars from 19,250 to 20,750 GEL in steps of 100, and one for 15,000.</summary>
    private async Task<Listing> SaveCarsAsync()
    {
        var bargain = Prius(15_000);
        await _app.SaveAsync([.. Enumerable.Range(0, 16).Select(i => Prius(19_250 + 100 * i)), bargain]);
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IValuationService>().RecomputeAsync(null, true, default);
        return bargain;
    }

    private static ProductQuery PriusQuery(params (string Key, FilterValue Value)[] more) => new("cars", new Dictionary<string, FilterValue>(
        [new("make", new() { In = ["Toyota"] }), new("model", new() { In = ["Prius"] }), .. more.Select(m => KeyValuePair.Create(m.Key, m.Value))]));

    // ---- search, product page, discovery ----

    [Fact]
    public async Task Search_finds_a_product_before_and_after_it_was_collected()
    {
        var before = await _app.GetAsync<SearchDto>("/search?q=prius");
        Assert.Equal("cars", Assert.Single(before.Choices).CategoryCode);
        Assert.Empty(before.Products);
        await SaveCarsAsync();
        var after = await _app.GetAsync<SearchDto>("/search?q=" + Uri.EscapeDataString("Toyota Prius"));
        Assert.Equal(("Toyota Prius", 17), (Assert.Single(after.Products).Name, after.Products[0].ActiveCount));
        Assert.Empty((await _app.GetAsync<SearchDto>("/search")).Choices);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/search?q=" + new string('x', 201))).StatusCode);
    }

    [Fact]
    public async Task Product_page_shows_the_normal_price_and_the_good_deal()
    {
        var bargain = await SaveCarsAsync();
        var page = await _app.SendAsync<ProductViewDto>(Post, "/products/view", PriusQuery(("year", new())));
        Assert.Equal(["make", "model"], page.Query.Filters.Keys.Order()); // empty filters are left out
        Assert.Equal((17, 1), (page.ListingCount, page.GoodDealsTotal));
        Assert.Equal(19_950m, page.NormalPrice!.TypicalGel); // the ninth of the seventeen: 15,000, then 19,250 + 7 x 100
        Assert.Equal(bargain.Id, Assert.Single(page.GoodDeals).Id);

        var flats = await _app.SendAsync<ProductViewDto>(Post, "/products/view", new ProductQuery("flats", NoFilters));
        Assert.Equal(["flat"], flats.Query.Filters["propertyType"].In!);
    }

    [Theory]
    [InlineData("spaceships", null, "categoryCode")]
    [InlineData("vehicles", null, "categoryCode")] // cars, boats and motorcycles together have no common filters
    [InlineData("cars", "rooms", "filters.rooms")]
    public async Task A_choice_that_makes_no_sense_is_refused_everywhere(string code, string? filter, string field)
    {
        var query = new ProductQuery(code, filter is null ? NoFilters : new() { [filter] = new() { Min = 2 } });
        Assert.Equal([field], await _app.RefusedAsync(Post, "/products/view", query));
        Assert.Equal([field], await _app.RefusedAsync(Post, "/follows", new FollowInputDto(query, "x", 60, true)));
        Assert.Equal([field], await _app.RefusedAsync(Post, "/live-checks/estimate", query));
        Assert.Equal([field], await _app.RefusedAsync(Post, "/live-checks", new LiveCheckInputDto(query, "x", KeepMode.Once, null, false)));
    }

    [Fact]
    public async Task Discovery_filters_by_money_size_and_category()
    {
        var bargain = await SaveCarsAsync();
        Assert.Equal(bargain.Id, Assert.Single((await _app.GetAsync<DiscoverDto>("/discover")).GoodDeals).Id);
        Assert.Single((await _app.GetAsync<DiscoverDto>("/discover?budgetGel=16500&category=vehicles")).GoodDeals); // also below a place with different kinds
        // 15,000 and the 10% that are kept for costs which are not known yet.
        var tooDear = await _app.GetAsync<DiscoverDto>("/discover?budgetGel=16499");
        Assert.Empty(tooDear.GoodDeals);
        Assert.Equal(1, tooDear.AboveBudget);
        Assert.Equal(0, (await _app.GetAsync<DiscoverDto>("/discover?budgetGel=16500")).AboveBudget);
        Assert.Equal(0, (await _app.GetAsync<DiscoverDto>("/discover")).AboveBudget);
        Assert.Empty((await _app.GetAsync<DiscoverDto>("/discover?maxSize=large")).GoodDeals);
        Assert.Empty((await _app.GetAsync<DiscoverDto>("/discover?category=chairs")).GoodDeals);
        Assert.Empty((await _app.GetAsync<DiscoverDto>("/discover?city=" + Uri.EscapeDataString("ბათუმი"))).GoodDeals);
        foreach (var wrong in new[] { "maxSize=vehicle", "maxSize=huge", "category=spaceships", "budgetGel=-1", "city=" + new string('x', 201) })
            Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/discover?" + wrong)).StatusCode);
    }

    // ---- watch this ----

    [Fact]
    public async Task Watch_this_creates_the_target_shows_its_matches_and_calls_nothing_new()
    {
        await SaveCarsAsync();
        var input = new FollowInputDto(PriusQuery(), " Toyota Prius ", 10_080, true);
        var target = await _app.SendAsync<FocusTargetDto>(Post, "/follows", input, HttpStatusCode.Created);
        Assert.Equal(("Toyota Prius", "cars", 10_080, true, 17), (target.Name, target.CategoryCode, target.RefreshMinutes, target.AlertsEnabled, target.MatchCount));
        Assert.Equal((await _app.GetAsync<RuleDto[]>("/rules")).Where(r => r.IsDefault).Select(r => r.Id), target.RuleIds);
        Assert.Equal(0, target.NewDealCount); // the customer is looking at them right now
        Assert.Equal(target.Id, (await _app.SendAsync<ProductViewDto>(Post, "/products/view", PriusQuery())).FocusTargetId);

        // The same choice again changes the target that is there.
        var again = await _app.SendAsync<FocusTargetDto>(Post, "/follows", input with { RefreshMinutes = 15, Alerts = false }, HttpStatusCode.Created);
        Assert.Equal((target.Id, 15, false), (again.Id, again.RefreshMinutes, again.AlertsEnabled));
        Assert.Equal(["refreshMinutes"], await _app.RefusedAsync(Post, "/follows", input with { RefreshMinutes = 14 }));
        Assert.Equal(["refreshMinutes"], await _app.RefusedAsync(Post, "/follows", input with { RefreshMinutes = 10_081 }));
        Assert.Equal(["name"], await _app.RefusedAsync(Post, "/follows", input with { Name = " " }));
    }

    [Fact]
    public async Task Deals_that_were_on_the_screen_are_seen()
    {
        Deal Deal(Listing x, DealStatus status) => new()
            { Listing = x, FocusTargetId = 1, RuleId = 1, FiredAt = ApiFactory.Start, Price = 1, Currency = "GEL", PriceGel = 1, Status = status };
        var (a, b, c) = (Prius(1), Prius(2), Prius(3));
        await _app.SaveAsync(Deal(a, DealStatus.New), Deal(b, DealStatus.New), Deal(c, DealStatus.Dismissed));
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Post, "/deals/seen", new DealsSeenDto([a.Id, c.Id, 999_999]))).StatusCode);
        await using var db = _app.Db();
        Assert.Equal([DealStatus.Seen, DealStatus.New, DealStatus.Dismissed], await db.Deals.OrderBy(d => d.ListingId).Select(d => d.Status).ToListAsync());
        Assert.Equal(["listingIds"], await _app.RefusedAsync(Post, "/deals/seen", new DealsSeenDto([.. Enumerable.Range(1, 501).Select(i => (long)i)])));
    }

    // ---- check a deal ----

    private static DealCheckInputDto Item(decimal price = 15_000, string code = "cars") => new(
        code, "Toyota Prius", new() { Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", CustomsCleared = true, Mileage = 100_000 },
        "თბილისი", null, price, "GEL", "https://example.test/ad/5", "jtdkn3du5a0123456", null);

    [Fact]
    public async Task A_deal_is_checked_changed_and_deleted()
    {
        await SaveCarsAsync();
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Item(), HttpStatusCode.Created);
        Assert.Equal((Categories.Cars, "JTDKN3DU5A0123456", Verdict.Buy), (check.Category, check.Input.Vin, check.Plan.Verdict));
        Assert.Equal(check.Id, (await _app.GetAsync<DealCheckDto>($"/deal-checks/{check.Id}")).Id);

        var dearer = await _app.SendAsync<DealCheckDto>(Put, $"/deal-checks/{check.Id}", Item(25_000));
        Assert.Equal((check.Id, 25_000m, Verdict.Skip), (dearer.Id, dearer.Input.Price, dearer.Plan.Verdict));
        await using (var db = _app.Db())
            Assert.Equal(17, await db.Listings.CountAsync()); // it never becomes a collected listing

        var newer = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Item(), HttpStatusCode.Created);
        Assert.Equal([newer.Id, check.Id], (await _app.GetAsync<DealCheckDto[]>("/deal-checks")).Select(c => c.Id));
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/deal-checks/{check.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, $"/deal-checks/{check.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(HttpMethod.Get, $"/deal-checks/{check.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, $"/deal-checks/{check.Id}", Item())).StatusCode);
    }

    [Fact]
    public async Task Only_the_newest_twenty_checks_are_listed()
    {
        await _app.SaveAsync([.. Enumerable.Range(1, 21).Select(i => new DealCheck { CategoryCode = "cars", Input = Item(i * 1000), CreatedAt = ApiFactory.Start, UpdatedAt = ApiFactory.Start })]);
        var list = await _app.GetAsync<DealCheckDto[]>("/deal-checks");
        Assert.Equal((20, 21_000m), (list.Length, list[0].Input.Price));
    }

    [Fact]
    public async Task Phone_numbers_that_were_pasted_are_not_stored()
    {
        var input = Item() with { Title = "Prius 599 12 34 56", City = "თბილისი 599-12-34-56", Attributes = Item().Attributes with { Model = "Prius 599123456" } };
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", input, HttpStatusCode.Created);
        Assert.Equal(("Prius [...]", "თბილისი [...]", "Prius [...]"), (check.Input.Title, check.Input.City, check.Input.Attributes.Model));
        var price = Assert.Single(await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices",
            new[] { Chair() with { Title = "Chair, 599 12 34 56", Place = "Lilo 599123456", City = "599 12 34 56", Attributes = new() { Brand = "599123456" } } }, HttpStatusCode.Created));
        Assert.Equal(("Chair, [...]", "Lilo [...]", "[...]", "[...]"), (price.Title, price.Place, price.City, price.Attributes.Brand));
    }

    [Fact]
    public async Task The_kind_of_a_property_comes_from_its_category()
    {
        var flat = Item(code: "flats") with { Title = "Flat in Vake", Attributes = new() { District = "ვაკე", Rooms = 2 }, AreaM2 = 50, Vin = null };
        Assert.Equal("flat", (await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", flat, HttpStatusCode.Created)).Input.Attributes.PropertyType);
    }

    [Fact]
    public async Task Size_and_pieces_of_goods_come_from_the_title_as_for_collected_ones()
    {
        async Task<(string?, int?)> Check(string code, string title, ListingAttributes attributes) =>
            (await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Item(code: code) with { Title = title, Attributes = attributes, Vin = null }, HttpStatusCode.Created))
                .Input.Attributes is var a ? (a.Size, a.Quantity) : default;
        Assert.Equal(("205/55 R16", 4), await Check("tires", "Michelin 205/55R16 4 ცალი", new()));
        Assert.Equal(("195/65 R15", 1), await Check("tires", "Michelin 205/55R16 4 ცალი", new() { Size = "195/65r15", Quantity = 1 })); // what was entered counts, in the same spelling
        Assert.Equal(("XL", null), await Check("clothes", "Jacket", new() { Size = "XL" }));
        Assert.Equal((null, null), await Check("phones", "iPhone 13, 4 ცალი, 160x200", new()));
        var price = Assert.Single(await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices",
            new[] { Chair() with { CategoryCode = "tires", Title = "Michelin 205/55/R16", Attributes = new() { Quantity = 4 } } }, HttpStatusCode.Created));
        Assert.Equal(("205/55 R16", 4), (price.Attributes.Size, price.Attributes.Quantity));
    }

    [Theory]
    [InlineData("https://example.test/ka/iPhone-599-00-00-02-GEO900001", "https://example.test/ka/iPhone-%5B...%5D-GEO900001")]
    [InlineData("https://example.test/iphone-599000002", "https://example.test/iphone-%5B...%5D")]
    [InlineData("https://example.test/?q=%2B995%20599%20000%20002&page=1", "https://example.test/?q=%5B...%5D&page=1")]
    [InlineData("https://www.myauto.ge/ka/pr/599000002/iyideba", null)] // the number of an ad
    [InlineData("https://example.test/tires-205-55-16/123456789012", null)]
    [InlineData("https://example.test/item?id=599000002", null)]
    public async Task A_phone_number_in_an_address_is_not_stored(string url, string? stored)
    {
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Item() with { Url = url }, HttpStatusCode.Created);
        Assert.Equal(stored ?? url, check.Input.Url);
    }

    private static IEnumerable<(string Field, DealCheckInputDto Input)> WrongItems =>
    [
        ("categoryCode", Item() with { CategoryCode = "spaceships" }),
        ("categoryCode", Item() with { CategoryCode = "vehicles" }),
        ("title", Item() with { Title = "x" }),
        ("title", Item() with { Title = new string('x', 201) }),
        ("price", Item() with { Price = 1 }),
        ("price", Item() with { Price = 1_000_000_000 }),
        ("currency", Item() with { Currency = "RUB" }),
        ("url", Item() with { Url = "javascript:alert(1)" }),
        ("url", Item() with { Url = "file:///c:/windows" }),
        ("url", Item() with { Url = "example.test/5" }),
        ("url", Item() with { Url = "https://example.test/5" + (char)0 }),
        ("url", Item() with { Url = "https://example.test/" + new string('x', 500) }),
        ("vin", Item() with { Vin = "123" }),
        ("city", Item() with { City = new string('x', 201) }),
        ("areaM2", Item() with { AreaM2 = 0 }),
        ("attributes.totalFloors", Item() with { Attributes = new() { TotalFloors = 201 } }),
        ("attributes.quantity", Item() with { Attributes = new() { Quantity = 0 } }),
        ("attributes.quantity", Item() with { Attributes = new() { Quantity = 1001 } }),
        ("attributes.year", Item() with { Attributes = new() { Year = 1700 } }),
        ("attributes.mileage", Item() with { Attributes = new() { Mileage = -1 } }),
        ("attributes.fuel", Item() with { Attributes = new() { Fuel = "steam" } }),
        ("attributes.model", Item() with { Attributes = new() { Model = new string('x', 201) } }),
        ("costs", Item() with { Costs = [new() { Name = "", Value = 5 }] }),
        ("costs", Item() with { Costs = [new() { Name = "Fee", Type = CostType.PercentOfBuy, Value = 101 }] }),
    ];

    [Fact]
    public async Task A_wrong_item_is_refused_with_the_field()
    {
        foreach (var (field, input) in WrongItems)
            Assert.Equal((field, input), (Assert.Single(await _app.RefusedAsync(Post, "/deal-checks", input)), input));
        Assert.Empty(await _app.GetAsync<DealCheckDto[]>("/deal-checks"));
    }

    [Fact]
    public async Task Points_are_ticked_and_unticked()
    {
        var bargain = await SaveCarsAsync();
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Item(), HttpStatusCode.Created);
        foreach (var path in new[] { $"/deal-checks/{check.Id}/checklist", $"/listings/{bargain.Id}/checklist" })
        {
            ChecklistItemDto Vin(ChecklistItemDto[] list) => list.Single(i => i.Code == "vin");
            Assert.Equal((ChecklistResult.Ok, ApiFactory.Start), (Vin(await _app.SendAsync<ChecklistItemDto[]>(Put, path, new ChecklistTickDto("vin", ChecklistResult.Ok))) is { } ok ? ok.Result!.Value : default, ApiFactory.Start));
            Assert.Equal(ChecklistResult.Problem, Vin(await _app.SendAsync<ChecklistItemDto[]>(Put, path, new ChecklistTickDto("vin", ChecklistResult.Problem))).Result);
            Assert.Null(Vin(await _app.SendAsync<ChecklistItemDto[]>(Put, path, new ChecklistTickDto("vin", null))).Result);
            Assert.Equal(["code"], await _app.RefusedAsync(Put, path, new ChecklistTickDto("battery", ChecklistResult.Ok))); // of a phone
        }
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/deal-checks/999/checklist", new ChecklistTickDto("vin", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/listings/999999/checklist", new ChecklistTickDto("vin", null))).StatusCode);
        await _app.SendAsync<ChecklistItemDto[]>(Put, $"/deal-checks/{check.Id}/checklist", new ChecklistTickDto("vin", ChecklistResult.Ok));
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/deal-checks/{check.Id}")).StatusCode); // with its ticks
    }

    [Fact]
    public async Task Costs_for_one_listing_only_are_calculated_and_not_saved()
    {
        var bargain = await SaveCarsAsync();
        var path = $"/listings/{bargain.Id}/plan";
        var plan = await _app.SendAsync<BuyPlanDto>(Post, path, new PlanInputDto([new() { Name = "Transport", Value = 500 }]));
        Assert.Equal(500m, Assert.Single(plan.Costs).AmountGel);
        Assert.False((await _app.GetAsync<CostProfileDto[]>("/cost-profiles")).Single(p => p.Category == Categories.Cars).CostsSet);
        Assert.Empty((await _app.SendAsync<BuyPlanDto>(Post, path, new PlanInputDto(null))).Costs);
        Assert.Equal(["costs"], await _app.RefusedAsync(Post, path, new PlanInputDto([new() { Name = "Transport", Value = -5 }])));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/listings/999999/plan", new PlanInputDto(null))).StatusCode);
    }

    // ---- own prices ----

    private static OwnPriceInputDto Chair(decimal price = 100, string currency = "GEL", DateOnly? seenOn = null, string code = "chairs") =>
        new(code, "Chair", new() { Condition = "used" }, "თბილისი", null, price, currency, false, seenOn ?? Today, "Lilo market");

    [Fact]
    public async Task Own_prices_use_the_rate_of_their_day()
    {
        ExchangeRate Rate(string currency, int day, decimal gel) => new() { Currency = currency, ValidFrom = new(2026, 11, day), GelPerUnit = gel };
        await _app.SaveAsync(Rate("USD", 10, 2.5m), Rate("USD", 20, 2.7m), Rate("EUR", 10, 3m));
        var saved = await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices", new[]
        {
            Chair(100, "USD", new(2026, 11, 15)), Chair(100, "USD", new(2026, 11, 20)), Chair(100, "USD", new(2026, 10, 1)), Chair(50, "EUR"), Chair(270),
        }, HttpStatusCode.Created);
        Assert.Equal([250m, 270m, 250m, 150m, 270m], saved.Select(p => p.PriceGel)); // before the first rate: the oldest one
        await using (var db = _app.Db())
            Assert.Equal([100m, 100m, 100m, 55.56m, 100m], await db.OwnPrices.OrderBy(p => p.Id).Select(p => p.PriceUsd).ToListAsync());

        // Of the place and everything below it, the newest first.
        Assert.Equal([new(2026, 12, 2), new(2026, 12, 2), new(2026, 11, 20), new(2026, 11, 15), new DateOnly(2026, 10, 1)], (await _app.GetAsync<OwnPriceDto[]>("/own-prices?categoryCode=furniture")).Select(p => p.SeenOn));
        Assert.Equal(5, (await _app.GetAsync<OwnPriceDto[]>("/own-prices")).Length);
        Assert.Empty(await _app.GetAsync<OwnPriceDto[]>("/own-prices?categoryCode=cars"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/own-prices?categoryCode=spaceships")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/own-prices/{saved[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, $"/own-prices/{saved[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Without_any_rate_only_lari_can_be_entered()
    {
        Assert.Equal(["currency"], await _app.RefusedAsync(Post, "/own-prices", new[] { Chair(100, "USD") }));
        Assert.Equal(100m, Assert.Single(await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices", new[] { Chair() }, HttpStatusCode.Created)).PriceGel);
    }

    [Fact]
    public async Task Wrong_own_prices_are_refused_and_none_of_them_is_saved()
    {
        async Task RefusedAsync(string field, params OwnPriceInputDto[] prices) => Assert.Equal([field], await _app.RefusedAsync(Post, "/own-prices", prices));
        await RefusedAsync("seenOn", Chair(), Chair(seenOn: Today.AddDays(1)));
        await RefusedAsync("seenOn", Chair(seenOn: Today.AddYears(-2).AddDays(-1)));
        await RefusedAsync("price", Chair(1));
        await RefusedAsync("categoryCode", Chair(code: "spaceships"));
        await RefusedAsync("place", Chair() with { Place = new string('x', 201) });
        await RefusedAsync("attributes.condition", Chair() with { Attributes = new() { Condition = "shiny" } });
        await RefusedAsync("prices");
        await RefusedAsync("prices", [.. Enumerable.Repeat(Chair(), 51)]);
        Assert.Empty(await _app.GetAsync<OwnPriceDto[]>("/own-prices"));
    }

    [Fact]
    public async Task Five_own_prices_of_chairs_answer_a_deal_check()
    {
        await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices", new[] { Chair(90), Chair(95), Chair(100), Chair(105), Chair(110) }, HttpStatusCode.Created);
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks",
            new DealCheckInputDto("chairs", "Chair", new() { Condition = "used" }, null, null, 60, "GEL", null, null, null), HttpStatusCode.Created);
        Assert.Equal((100m, PriceBasis.Own, 5), (check.NormalPrice!.TypicalGel, check.NormalPrice.Basis, check.OwnPrices.Count));
        Assert.Equal(5, (await _app.SendAsync<ProductViewDto>(Post, "/products/view", new ProductQuery("chairs", NoFilters))).OwnPriceCount);
    }
}
