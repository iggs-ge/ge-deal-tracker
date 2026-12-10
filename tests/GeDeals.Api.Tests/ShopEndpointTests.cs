using System.Net;
using System.Text;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>The addresses below /api/shops, and what shops change in the others.</summary>
public class ShopEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    /// <summary>The day of the clock of the tests in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 2);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private async Task ReadAsync(string readOn, params ShopDraft[] drafts)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(readOn, null, drafts, _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        await scope.ServiceProvider.GetRequiredService<IShopTargetService>().EvaluateAsync(default);
    }

    private Task ReadMilkAsync() => ReadAsync("2nabiji", ShopData.Milk("2nabiji", 4), ShopData.Milk("2nabiji", 5, 6, number: 2) with { OfferUntil = Today.AddDays(1) });

    // ---- reading ----

    [Fact]
    public async Task Everything_answers_before_the_first_price()
    {
        var shops = await _app.GetAsync<ShopsDto>("/shops");
        Assert.Equal((276, true, null), (shops.Shops.Count, shops.NewYear, shops.Reading.FirstDay));
        Assert.All(shops.Kinds, k => Assert.Equal(0, k.PriceCount));
        Assert.Equal(["brief", "myList", "ideas", "secondHand"], (await _app.GetAsync<ShopHomeDto>("/shops/home")).Blocks.Select(b => b.Code));
        Assert.Equal(4, (await _app.GetAsync<ShopNewYearDto>("/shops/new-year")).Parts.Count);
        Assert.Equal(0, (await _app.GetAsync<ShopPricesDto>("/shops/prices")).Total);
        Assert.Equal((0, null), (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk")) is var milk ? (milk.Total, milk.Planned) : default);
        Assert.Null((await _app.GetAsync<ShopSearchDto>("/shops/search?q=milk")).FirstAnswer); // Enter opens no empty kind
        Assert.Empty(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/shops/products/1")).StatusCode);
        Assert.Equal((0, 0), (await _app.GetAsync<StatusDto>("/status")) is var status ? (status.NewShopFindCount, status.ShopPriceCount) : default);
    }

    [Fact]
    public async Task The_list_takes_its_filters_from_the_address()
    {
        await ReadMilkAsync();
        Assert.Equal(2, (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk&order=price&page=1&priceFor=piece&shop=&brand=")).Total);
        Assert.Equal(1, (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=food&offers=true&max=5.5&size=1%20l&brand=Atena&mine=true")).Total);
        foreach (var (several, found) in new[] { ("brand=Nobody|Atena", 2), ("brand=Nobody|Other", 0), ("shop=nobody|2nabiji", 2), ("shop=nobody|other", 0) })
            Assert.Equal((several, found), (several, (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk&" + several.Replace("|", "%7C"))).Total));
        Assert.Equal(1, (await _app.GetAsync<ShopPricesDto>("/shops/prices?part=table&q=milk&order=ends")) is var table ? table.Page : 0);
        Assert.Equal(0, (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk&for=women")).Total);
        Assert.Empty((await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk&page=2")).Lines);
        foreach (var (wrong, field) in new[] { ("kind=starships", "kind"), ("part=easter", "part"), ("order=random", "order"), ("for=dogs", "for"), ("priceFor=pound", "priceFor"), ("page=0", "page"), ("min=-1", "min"), ("model=%00", "model") })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/shops/prices?" + wrong, new { }));
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(Get, "/shops/search?q=" + new string('a', 201))).StatusCode);
        Assert.Equal(("Milk, Atena, 1.2%, 1 l", 4m), (await _app.GetAsync<ShopProductDto>("/shops/products/1")) is var page ? (page.Name, page.Cheapest!.Price) : default);
    }

    [Theory]
    [InlineData("Milk 1 l", "milk")]
    [InlineData("ზამთრის ქურთუკი", "jackets")]
    [InlineData("Something that nobody knows", null)]
    [InlineData("", null)]
    public async Task The_kind_of_a_name(string name, string? kind) =>
        Assert.Equal(kind, (await _app.GetAsync<ShopKindOfDto>("/shops/kind-of?name=" + Uri.EscapeDataString(name))).Code);

    // ---- finding anything ----

    [Fact]
    public async Task Any_product_is_found_with_filters_from_the_address()
    {
        ShopDraft Phone(string id, string title, decimal price) => new(id, title, price) { ShopCode = "gorgia" };
        await ReadAsync("gorgia", Phone("a", "Apple iPhone 15 256GB Black", 2500), Phone("b", "Apple iPhone 15 128GB Blue", 2200) with { Condition = ShopCondition.Used }, Phone("c", "Samsung Galaxy S24 8/256GB", 1900));
        var found = await _app.GetAsync<FindsDto>("/finds?kind=phones&f.memory=256&order=price");
        Assert.Equal(["Samsung Galaxy S24 8/256GB", "Apple iPhone 15 256GB Black"], found.Lines.Select(l => l.Title));
        Assert.Equal(1, (await _app.GetAsync<FindsDto>("/finds?kind=phones&f.memory=64-128&condition=used%7Copened")).Total);
        var words = await _app.GetAsync<FindsDto>("/finds?q=iphone%20256&brand=&min=100&max=3000&shop=gorgia&page=1");
        Assert.Equal(1, words.Total);
        Assert.Equal(["kind", "f.memory"], words.Understood.Select(u => u.Filter));
        Assert.Contains("\"conditions\":{\"new\":2,\"used\":1}", (await (await _app.SendAsync(Get, "/finds?kind=phones")).Content.ReadAsStringAsync()).Replace("\"used\":1,\"new\":2", "\"new\":2,\"used\":1"));
        // A used phone is no cheaper phone.
        Assert.Equal(2, (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=phones")).Total);
        foreach (var (wrong, field) in new[]
                 {
                     ("kind=starships", "kind"), ("condition=broken", "condition"), ("for=dogs", "for"), ("order=random", "order"), ("page=0", "page"), ("min=-1", "min"), ("f.memory=much", "f.memory"), ("f.weather=1", "f.weather"),
                     ("q=" + new string('a', 201), "q"), ("shop=%00", "shop"),
                 })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/finds?" + wrong, new { }));
        // What a person types is data.
        foreach (var odd in new[] { "'; drop table finds; --", "a:* | !b", "\\", "'", "f & (", "%", "<b>" })
            Assert.Equal(HttpStatusCode.OK, (await _app.SendAsync(Get, $"/finds?q={Uri.EscapeDataString(odd)}&brand={Uri.EscapeDataString(odd)}&size={Uri.EscapeDataString(odd)}&f.colour={Uri.EscapeDataString(odd)}")).StatusCode);
    }

    [Fact]
    public async Task Coverage_names_the_sellers_that_we_know()
    {
        await ReadAsync("gorgia", new ShopDraft("a", "Michelin 205/55 R16 ზამთრის საბურავი", 250) { ShopCode = "gorgia" });
        var of = await _app.GetAsync<FindCoverageDto>("/finds/coverage?q=winter%20tyres");
        Assert.Equal((1, of.In.Count + of.Later.Count + of.Outside.Count), (of.Read, of.Known));
        Assert.True(of.Later.Count > 3 && of.Outside.Count > 10);
        Assert.All(of.Later, s => Assert.Contains(s.Reason, (string[])["next", "off", "rules", "stopped", "notBuilt"]));
        Assert.Contains(of.Later, s => s.Reason is "rules" or "off");
        Assert.Equal(["kind"], await _app.RefusedAsync(Get, "/finds/coverage?kind=starships", new { }));
    }

    // ---- where goods belong ----

    [Fact]
    public async Task One_choice_moves_a_whole_category_of_a_shop()
    {
        ShopDraft Thing(string id) => new(id, "Zorbo " + id, 10) { ShopCode = "gorgia", SiteKind = "სამაგრები" };
        await ReadAsync("gorgia", Thing("a"), Thing("b"), Thing("c"), new ShopDraft("milk", "რძე სანტე 3.2% 1ლ", 4) { ShopCode = "gorgia", SiteKind = "რძე" });
        var line = Assert.Single(await _app.GetAsync<UnsortedDto[]>("/shops/unsorted"));
        Assert.Equal(("gorgia", "სამაგრები", 3, 3, "other", null), (line.Source, line.SiteKind, line.Goods, line.Titles.Count, line.Kind, line.Chosen));

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Put, "/shops/unsorted/gorgia", new SiteKindInputDto("სამაგრები", "screws"))).StatusCode);
        Assert.Equal(3, (await _app.GetAsync<FindsDto>("/finds?kind=screws")).Total);
        await ReadAsync("gorgia", Thing("a"), Thing("d")); // also the next reading, and what is new
        Assert.Equal(4, (await _app.GetAsync<FindsDto>("/finds?kind=screws")).Total);
        Assert.Equal("screws", Assert.Single(await _app.GetAsync<UnsortedDto[]>("/shops/unsorted")).Chosen);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Put, "/shops/unsorted/gorgia", new SiteKindInputDto("სამაგრები", null))).StatusCode);
        Assert.Equal(("other", null), Assert.Single(await _app.GetAsync<UnsortedDto[]>("/shops/unsorted")) is var undone ? (undone.Kind, undone.Chosen) : default);
        Assert.Equal(["kind"], await _app.RefusedAsync(Put, "/shops/unsorted/gorgia", new SiteKindInputDto("სამაგრები", "starships")));
        Assert.Equal(["siteKind"], await _app.RefusedAsync(Put, "/shops/unsorted/gorgia", new SiteKindInputDto("", "screws")));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/shops/unsorted/nobody", new SiteKindInputDto("სამაგრები", "screws"))).StatusCode);
    }

    [Fact]
    public async Task One_product_is_corrected_on_its_page()
    {
        await ReadMilkAsync();
        Assert.Equal(("toys", true), (await _app.SendAsync<ShopProductDto>(Put, "/shops/products/1/kind", new ProductKindInputDto("toys"))) is var toy ? (toy.Kind, toy.KindChosen) : default);
        Assert.Equal(("milk", false), (await _app.SendAsync<ShopProductDto>(Put, "/shops/products/1/kind", new ProductKindInputDto(null))) is var milk ? (milk.Kind, milk.KindChosen) : default);
        Assert.Equal(["kind"], await _app.RefusedAsync(Put, "/shops/products/1/kind", new ProductKindInputDto("starships")));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/shops/products/99/kind", new ProductKindInputDto("toys"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/shops/products/1/same/2", new SameInputDto(true))).StatusCode); // two milks, and no question
    }

    /// <summary>"Title and site disagree" (docs/PLAN_0.10.md, section 6.3): what the title took away from the kind of its category, and one click to answer.</summary>
    [Fact]
    public async Task Title_and_site_disagree_lists_what_moved_and_an_answer_ends_it()
    {
        ShopDraft Thing(string shop, string id, string category, string title, decimal price) => new(id, title, price) { ShopCode = shop, SiteKind = category };
        ShopDraft[] terracom = [Thing("terracom.ge", "hub", "ნოუთბუქები", "MacBook 6-in-2 USB-C Hub Adapter | Docking station", 92),
            Thing("terracom.ge", "mba", "ნოუთბუქები", "Apple MacBook Air 13 M2 8/256GB", 2900),
            Thing("terracom.ge", "case", "ყურსასმენები", "For Apple AirPods 2nd gen. Silicone Earphone Case", 15)];
        await ReadAsync("terracom.ge", terracom);
        await ReadAsync("lovelyroses.ge", Thing("lovelyroses.ge", "cake", "თაიგულები", "ტორტი ნუტელა", 45), Thing("lovelyroses.ge", "roses", "თაიგულები", "ვარდების თაიგული", 120));

        var moved = await _app.GetAsync<UnsortedDisagreeDto>("/shops/unsorted?tab=disagree");
        Assert.Equal((2, 1, 50), (moved.Total, moved.Page, moved.PageSize)); // the cake stays in bouquets: no rule C
        Assert.Equal(["terracom.ge", "terracom.ge"], moved.Lines.Select(l => l.Source));
        var hub = moved.Lines.Single(l => l.Title.StartsWith("MacBook", StringComparison.Ordinal));
        Assert.Equal(("ნოუთბუქები", "laptops", "Laptops", "laptop-accessories", 92m), (hub.SiteCategory, hub.SiteKind, hub.SiteKindName, hub.Kind, hub.Price));
        var earphones = moved.Lines.Single(l => l.Title.StartsWith("For", StringComparison.Ordinal));
        Assert.Equal("headphones", earphones.SiteKind);
        Assert.NotEqual("headphones", earphones.Kind);

        // "The site was right" and another kind from the list: each chooses a kind, and the line goes.
        Assert.Equal("headphones", (await _app.SendAsync<ShopProductDto>(Put, $"/shops/products/{earphones.ProductId}/kind", new ProductKindInputDto(earphones.SiteKind))).Kind);
        Assert.Equal(1, (await _app.GetAsync<UnsortedDisagreeDto>("/shops/unsorted?tab=disagree")).Total);
        Assert.Equal("laptops", (await _app.SendAsync<ShopProductDto>(Put, $"/shops/products/{hub.ProductId}/kind", new ProductKindInputDto("laptops"))).Kind);
        Assert.Equal(0, (await _app.GetAsync<UnsortedDisagreeDto>("/shops/unsorted?tab=disagree")).Total);

        // What the customer chose stays, whatever the title says at the next reading.
        await ReadAsync("terracom.ge", terracom);
        Assert.Equal("laptops", (await _app.GetAsync<ShopProductDto>($"/shops/products/{hub.ProductId}")).Kind);
        Assert.Equal(0, (await _app.GetAsync<UnsortedDisagreeDto>("/shops/unsorted?tab=disagree")).Total);
        Assert.Equal(["tab"], await _app.RefusedAsync(Get, "/shops/unsorted?tab=nothing", new { }));
        Assert.Equal(["page"], await _app.RefusedAsync(Get, "/shops/unsorted?tab=disagree&page=0", new { }));
    }

    /// <summary>"Same product?" (docs/PLAN_0.10.md, sections 9.2 to 9.5): the same phone in three shops, one click joins a pair, "Not the same" ends one.</summary>
    [Fact]
    public async Task Same_product_offers_pairs_and_the_owner_joins_them()
    {
        ShopDraft Phone(string shop, string title, decimal price) => new(shop + "-15", title, price) { ShopCode = shop, Stock = ShopStock.InStock };
        await ReadAsync("skhivistore.ge", Phone("skhivistore.ge", "Apple iPhone 15 128GB Black", 2400));
        await ReadAsync("gstore.ge", Phone("gstore.ge", "iPhone 15 128 GB (Blue)", 2350));
        await ReadAsync("usmobi.ge", Phone("usmobi.ge", "Smartphone Apple iPhone 15 128GB Dual SIM", 2450));

        var list = await _app.GetAsync<SameCandidatesDto>("/shops/same");
        Assert.Equal((2, 1, 30), (list.Total, list.Page, list.PageSize));
        var first = list.Lines[0];
        Assert.Equal((SameReason.Model, "Apple iPhone 15, 128 GB", null, "phones"), (first.Reason, first.Model, first.Doubt, first.Kind));
        Assert.NotEqual(first.A.ShopName, first.B.ShopName);
        Assert.Equal(1, first.A.ShopCount);

        var joined = await _app.SendAsync<SameJoinedDto>(Post, "/shops/same/join", new SamePairInputDto(first.B.ProductId, first.A.ProductId));
        Assert.Equal(Math.Min(first.A.ProductId, first.B.ProductId), joined.Id);
        var product = await _app.GetAsync<ShopProductDto>($"/shops/products/{joined.Id}");
        Assert.Equal(2, product.ShopCount);
        Assert.True(product.JoinedByTitles); // a join by titles counts as Normal in the budget, and the page says so
        Assert.Equal(new[] { first.A.Title, first.B.Title }.Order(StringComparer.Ordinal), product.Prices.Select(p => p.Title!).Order(StringComparer.Ordinal)); // each shop's own title

        var last = Assert.Single((await _app.GetAsync<SameCandidatesDto>("/shops/same")).Lines);
        Assert.Equal(HttpStatusCode.OK, (await _app.SendAsync(Post, "/shops/same/not", new SamePairInputDto(last.A.ProductId, last.B.ProductId))).StatusCode);
        Assert.Equal(0, (await _app.GetAsync<SameCandidatesDto>("/shops/same")).Total);
        Assert.Equal(HttpStatusCode.Conflict, (await _app.SendAsync(Post, "/shops/same/join", new SamePairInputDto(last.A.ProductId, last.B.ProductId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/same/join", new SamePairInputDto(last.A.ProductId, 999_999))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/same/skip", new SamePairInputDto(last.A.ProductId, 999_999))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _app.SendAsync(Post, "/shops/same/skip", new SamePairInputDto(last.A.ProductId, last.B.ProductId))).StatusCode);
        Assert.Equal(["a"], await _app.RefusedAsync(Post, "/shops/same/join", new SamePairInputDto(0, 1)));
        Assert.Equal(["page"], await _app.RefusedAsync(Get, "/shops/same?page=0", new { }));
        // The answer of "Perhaps the same" still needs one fact key.
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, $"/shops/products/{last.A.ProductId}/same/{last.B.ProductId}", new SameInputDto(true))).StatusCode);
    }

    [Fact]
    public async Task Same_product_shows_30_pairs_at_a_time()
    {
        ShopDraft Phone(string shop, int model, string colour) => new($"{shop}-a{model}", $"Samsung Galaxy A{model} 128GB {colour}", 900 + model) { ShopCode = shop, Stock = ShopStock.InStock };
        await ReadAsync("gstore.ge", [.. Enumerable.Range(10, 31).Select(m => Phone("gstore.ge", m, "Black"))]);
        await ReadAsync("usmobi.ge", [.. Enumerable.Range(10, 31).Select(m => Phone("usmobi.ge", m, "Blue"))]);
        var first = await _app.GetAsync<SameCandidatesDto>("/shops/same");
        Assert.Equal((31, 30), (first.Total, first.Lines.Count));
        Assert.Equal("Samsung Galaxy A40, 128 GB", first.Lines[0].Model); // the dearer pairs first
        Assert.Single((await _app.GetAsync<SameCandidatesDto>("/shops/same?page=2")).Lines);
    }

    [Fact]
    public async Task The_search_can_be_built_again()
    {
        await ReadMilkAsync();
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Finds.ExecuteDeleteAsync();
        Assert.Equal(0, (await _app.GetAsync<FindsDto>("/finds?kind=milk")).Total);
        Assert.Equal(HttpStatusCode.Accepted, (await _app.SendAsync(Post, "/finds/build")).StatusCode);
        Assert.Equal(JobKind.ShopVerdicts, scope.ServiceProvider.GetRequiredService<JobQueue>().Take()!.Kind);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(null, default);
        Assert.Equal(2, (await _app.GetAsync<FindsDto>("/finds?kind=milk")).Total);
    }

    // ---- typed ----

    private static ShopTypedInputDto Typed(decimal price, long? product = null) =>
        new(product, product is null ? "Cola 2 l" : null, product is null ? "cola" : null, null, null, null, null, price, PriceFor.Piece, null, "Bazari", Today, null, null);

    [Fact]
    public async Task I_saw_another_price()
    {
        await ReadMilkAsync();
        var answer = await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(5, 1) with { ShopName = null, ShopCode = "spar", Url = "https://spargeorgia.com/milk#top" });
        Assert.Equal((1, 4m), (answer.Product.Id, answer.Product.Cheapest!.Price));
        Assert.Empty(answer.PerhapsSame);
        var typed = answer.Product.Prices.Single(p => p.ItemId == answer.TypedItemId);
        Assert.Equal((ShopPlace.Typed, "Spar", ShopVerdict.CheaperElsewhere, "https://spargeorgia.com/milk"), (typed.Place, typed.ShopName, typed.Verdict, typed.Url));
        Assert.Equal((4m, "2nabiji"), typed.Facts.Single(f => f.Code == ShopFactCode.CheaperAt) is var fact ? (fact.Price, fact.Shop) : default);

        // Typing it again goes on with its history, and only forward.
        Assert.Equal(answer.TypedItemId, (await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(4.5m, 1) with { ShopName = null, ShopCode = "spar" })).TypedItemId);
        var older = await _app.SendAsync(Post, "/shops/typed", Typed(6, 1) with { ShopName = null, ShopCode = "spar", Day = Today.AddDays(-1) });
        Assert.Equal((HttpStatusCode.Conflict, true), (older.StatusCode, (await older.Content.ReadAsStringAsync()).Contains("olderPrice")));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/typed", Typed(5, 99))).StatusCode);

        // Only what was typed can be deleted.
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, "/shops/typed/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, "/shops/typed/" + answer.TypedItemId)).StatusCode);
        Assert.Single((await _app.GetAsync<ShopProductDto>("/shops/products/1")).Prices);

        // It has the title of the site, also when it is the only current one.
        _app.Clock.Advance(TimeSpan.FromDays(8));
        var only = (await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(5, 1) with { Day = Today.AddDays(8) })).Product;
        Assert.Equal((ShopPlace.Typed, false), (only.Cheapest!.Place, only.OwnWords));
    }

    [Fact]
    public async Task A_name_without_a_match_shows_what_has_the_same_words()
    {
        await ReadMilkAsync();
        var answer = await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(5) with { Name = "Atena 1.2%", KindCode = "milk" });
        Assert.NotEqual(1, answer.Product.Id);
        Assert.Equal((1, 4m), Assert.Single(answer.PerhapsSame) is var line ? (line.ProductId, line.Price.Price) : default);
    }

    [Fact]
    public async Task Anything_can_be_typed_and_taken_back()
    {
        var answer = await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed",
            Typed(120) with { Name = "Winter tires 205/55 R16, call 599 12 34 56", KindCode = "tires", ShopName = "icrshop.ge", PriceFor = PriceFor.Set, Day = Today.AddDays(-3) });
        Assert.Equal("Winter tires 205/55 R16, call [...]", answer.Product.Title);
        Assert.Equal((120m, PriceFor.Set, "icrshop.ge", Today.AddDays(-3)),
            (answer.Product.Cheapest!.Price, answer.Product.Cheapest.PriceFor, answer.Product.Cheapest.ShopCode, answer.Product.Cheapest.SeenOn));
        Assert.Equal(answer.Product.Id, (await _app.GetAsync<ShopSearchDto>("/shops/search?q=winter tires 205")).Products.Single().ProductId);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, "/shops/typed/" + answer.TypedItemId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/shops/products/" + answer.Product.Id)).StatusCode);
    }

    [Fact]
    public async Task Two_things_with_the_same_name_keep_the_words_of_the_customer()
    {
        foreach (var name in new[] { "Walnuts", "Tomatoes" })
        {
            var product = (await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(18) with { Name = name, KindCode = "fruit-vegetables", PriceFor = PriceFor.Kg })).Product;
            Assert.Equal(("Fruit and vegetables", name, true), (product.Name, product.Title, product.OwnWords));
            var target = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(3, null, product.Id), HttpStatusCode.Created);
            Assert.Equal(("Fruit and vegetables", name, true), (target.Name, target.Title, target.OwnWords));
        }
        Assert.Equal([("Tomatoes", true), ("Walnuts", true)], (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=fruit-vegetables")).Lines.Select(l => (l.Title, l.OwnWords)).Order());
    }

    [Fact]
    public async Task What_cannot_be_typed()
    {
        async Task RefusedAsync(ShopTypedInputDto input, params string[] fields) => Assert.Equal(fields, await _app.RefusedAsync(Post, "/shops/typed", input));
        await RefusedAsync(Typed(0), "price");
        await RefusedAsync(Typed(1_000_001), "price");
        await RefusedAsync(Typed(3) with { Day = Today.AddDays(1) }, "day");
        await RefusedAsync(Typed(3) with { Day = Today.AddDays(-61) }, "day");
        await RefusedAsync(Typed(3) with { OfferUntil = Today.AddDays(-1) }, "offerUntil");
        await RefusedAsync(Typed(3) with { Url = "http://192.168.1.1/" }, "url");
        await RefusedAsync(Typed(3) with { ShopName = null }, "shopCode");
        await RefusedAsync(Typed(3) with { ShopName = "Giorgi 599123456" }, "shopCode");
        await RefusedAsync(Typed(3) with { ShopCode = "nobody" }, "shopCode");
        await RefusedAsync(Typed(3) with { Name = "x" }, "name");
        await RefusedAsync(Typed(3) with { Name = null, KindCode = null }, "name", "kindCode");
        await RefusedAsync(Typed(3) with { Name = "სიგარეტი" }, "name");
        await RefusedAsync(Typed(3) with { Barcode = "2102285000008" }, "barcode");
        await RefusedAsync(Typed(3) with { SizeAmount = 2 }, "sizeAmount");
        await RefusedAsync(Typed(3) with { SizeAmount = 2, SizeUnit = "gallon" }, "sizeUnit");
        await using var db = _app.Db();
        Assert.Equal((0, 0), (await db.ShopItems.CountAsync(), await db.ShopProducts.CountAsync()));
    }

    // ---- my list ----

    private static ShopTargetInputDto Target(decimal? amount, string? kind = "milk", long? product = null) => new(product, kind, null, null, null, null, null, null, amount is null, amount, false, true);

    [Fact]
    public async Task A_line_of_my_list_and_its_message()
    {
        await ReadMilkAsync();
        var preview = await _app.SendAsync<ShopTargetPreviewDto>(Post, "/shops/targets/preview", Target(3));
        Assert.Equal((2, 4m, false), (preview.PriceCount, preview.Now!.Price.Price, preview.Reached));
        Assert.Empty(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));

        var target = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(3), HttpStatusCode.Created);
        Assert.Equal(("Milk", "l", false, true, Today), (target.Name, target.Unit, target.Reached, target.Active, target.LastSeenOn));
        Assert.Equal((null, false), (target.Title, target.OwnWords));
        _app.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 2.8m));
        Assert.Equal(1, (await _app.GetAsync<StatusDto>("/status")).NewShopFindCount);
        var alert = (await _app.GetAsync<AlertDto[]>("/alerts")).Single(a => a.Kind == AlertKind.ShopPrice);
        Assert.Equal((1, null, "2 Nabiji, online price"), (alert.ShopProductId, alert.ListingId, alert.Text.Split('\n')[3]));
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Post, "/shops/finds/seen")).StatusCode);
        Assert.Equal(0, (await _app.GetAsync<StatusDto>("/status")).NewShopFindCount);

        // Changing it is no news. Its messages stay when it is gone.
        var changed = await _app.SendAsync<ShopTargetDto>(Put, $"/shops/targets/{target.Id}", Target(2.9m, null, 1));
        Assert.Equal((1, null, "Milk, Atena, 1.2%, 1 l", true), (changed.ProductId, changed.KindCode, changed.Name, changed.Reached));
        var product = await _app.GetAsync<ShopProductDto>("/shops/products/1");
        Assert.Equal((target.Id, product.Title, false), (product.TargetId, changed.Title, changed.OwnWords));
        Assert.False((await _app.SendAsync<ShopTargetDto>(Put, $"/shops/targets/{target.Id}", Target(2.9m) with { Active = false })).Active);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/shops/targets/{target.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, $"/shops/targets/{target.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, $"/shops/targets/{target.Id}", Target(3))).StatusCode);
        Assert.Single((await _app.GetAsync<AlertDto[]>("/alerts")), a => a.Kind == AlertKind.ShopPrice);
    }

    [Fact]
    public async Task A_line_for_clothes_says_for_whom_and_a_line_for_milk_does_not()
    {
        Assert.Equal(ShopAudience.Men, (await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(99, "jackets") with { ForWhom = ShopAudience.Men }, HttpStatusCode.Created)).ForWhom);
        Assert.Null((await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(3) with { ForWhom = ShopAudience.Men }, HttpStatusCode.Created)).ForWhom);
    }

    [Fact]
    public async Task What_cannot_be_watched()
    {
        async Task RefusedAsync(ShopTargetInputDto input, params string[] fields) => Assert.Equal(fields, await _app.RefusedAsync(Post, "/shops/targets", input));
        await RefusedAsync(Target(3, null), "kindCode");
        await RefusedAsync(Target(3, "milk", 1), "kindCode", "productId");
        await RefusedAsync(Target(3, "starships"), "kindCode");
        await RefusedAsync(Target(3, null, 77), "productId");
        await RefusedAsync(Target(0), "amount");
        await RefusedAsync(Target(3) with { GoodPrice = true }, "amount");
        await RefusedAsync(Target(3) with { AnyFall = true }, "amount");
        await RefusedAsync(Target(null) with { AnyFall = true }, "amount");
        await RefusedAsync(Target(3) with { LookAgainDays = 5 }, "lookAgainDays");
        await RefusedAsync(Target(3) with { RemindMonth = 13 }, "remindMonth");
        await RefusedAsync(Target(3, "jackets") with { PerUnit = true }, "perUnit");
        await RefusedAsync(Target(3) with { ShopCode = "nobody" }, "shopCode");
        await RefusedAsync(Target(3) with { SizeUnit = "l" }, "sizeAmount");
        await RefusedAsync(Target(3, "jackets") with { ForWhom = ShopAudience.Unisex }, "forWhom");
        Assert.Empty(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));
    }

    [Fact]
    public async Task A_product_is_followed_once_and_without_a_goal()
    {
        await ReadMilkAsync();
        var track = Target(null, null, 1) with { GoodPrice = false };
        var first = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track, HttpStatusCode.Created);
        Assert.Equal((4m, 4m, 1, false, TrackState.ReadToday), (first.StartPrice, first.Lowest, first.DaysSeen, first.Reached, first.State));
        Assert.Equal(new ShopPointDto(Today, 4), Assert.Single(first.Points));
        // "Track" at another place, and "Tell me when": it is the same line.
        Assert.Equal(first.Id, (await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track)).Id);
        Assert.Equal((first.Id, 3m), await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(3, null, 1)) is var goal ? (goal.Id, goal.Amount!.Value) : default);
        Assert.Equal((first.Id, 3m), await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track) is var still ? (still.Id, still.Amount!.Value) : default);
        Assert.Single(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));

        // Only those products.
        var response = await _app.SendAsync(Get, "/export/shop_prices.csv?tracked=true");
        Assert.Equal(2, Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(["tracked"], await _app.RefusedAsync(Get, "/export/price_history.csv?tracked=true", new { }));
    }

    [Fact]
    public async Task Another_shop_begins_with_its_own_first_price()
    {
        await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 4));
        var track = Target(null, null, 1) with { GoodPrice = false, AnyFall = true };
        var line = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track, HttpStatusCode.Created);
        foreach (var price in new[] { 5, 4.5m })
        {
            _app.Clock.Advance(TimeSpan.FromDays(2));
            await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 4));
            await ReadAsync("libre", ShopData.Milk("libre", price));
        }
        Task<ShopTargetDto> ChangeAsync(ShopTargetInputDto input) => _app.SendAsync<ShopTargetDto>(Put, $"/shops/targets/{line.Id}", input);
        (decimal?, DateOnly, decimal, decimal?, decimal?) Of(ShopTargetDto x) => (x.StartPrice, TbilisiTime.DayOf(x.CreatedAt), x.Now!.Price.Price, x.Lowest, x.Highest);

        Assert.Equal((4m, Today, 4m, 4m, 4m), Of(await ChangeAsync(track with { AnyFall = false, Amount = 3 }))); // the goal is no other choice
        // Libre never asked 4, and nobody saw its price on the first day.
        Assert.Equal((5m, Today.AddDays(2), 4.5m, 4.5m, 5m), Of(await ChangeAsync(track with { ShopCode = "libre" })));
        Assert.Equal((4m, Today.AddDays(2), 4m, 4m, 4m), Of(await ChangeAsync(track)));
        // Nobody has it in this size, so there is no first price.
        Assert.Equal((null, Today.AddDays(2)), await ChangeAsync(track with { SizeName = "M" }) is var none ? (none.StartPrice, TbilisiTime.DayOf(none.CreatedAt)) : default);
    }

    [Fact]
    public async Task A_deleted_line_comes_back_as_it_was()
    {
        await ReadMilkAsync();
        var track = Target(null, null, 1) with { GoodPrice = false, AnyFall = true };
        var line = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track, HttpStatusCode.Created);
        _app.Clock.Advance(TimeSpan.FromDays(3));
        await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 3));
        await _app.SendAsync(Delete, $"/shops/targets/{line.Id}");
        var undo = track with { CreatedAt = line.CreatedAt, StartPrice = line.StartPrice };
        var back = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", undo, HttpStatusCode.Created);
        Assert.Equal((line.CreatedAt, 4m, 3m, 4m), (back.CreatedAt, back.StartPrice!.Value, back.Lowest!.Value, back.Highest!.Value));
        // A line that is there keeps its own, and no line begins tomorrow.
        Assert.Equal(line.CreatedAt, (await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", undo with { CreatedAt = line.CreatedAt.AddDays(-9), Amount = 2, AnyFall = false })).CreatedAt);
        await _app.SendAsync(Delete, $"/shops/targets/{back.Id}");
        var late = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", track with { CreatedAt = _app.Clock.GetUtcNow().AddDays(1) }, HttpStatusCode.Created);
        Assert.Equal(Today.AddDays(3), TbilisiTime.DayOf(late.CreatedAt));
        Assert.Equal(["startPrice"], await _app.RefusedAsync(Post, "/shops/targets", Target(3) with { StartPrice = -1 }));
    }

    [Fact]
    public async Task I_looked_again()
    {
        var typed = (await _app.SendAsync<ShopTypedDto>(Post, "/shops/typed", Typed(9.95m) with { Name = "Nutella 350g", KindCode = "sweets" })).Product;
        var line = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(null, null, typed.Id) with { GoodPrice = false, LookAgainDays = 7 }, HttpStatusCode.Created);
        _app.Clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal(TrackState.YouMustLook, (await _app.GetAsync<ShopTargetDto[]>("/shops/targets")).Single().State);
        var look = $"/shops/targets/{line.Id}/look";
        var same = await _app.SendAsync<ShopTargetDto>(Post, look, new ShopLookInputDto(Same: true));
        Assert.Equal((9.95m, 2, TrackState.ReadToday), (same.Now!.Price.Price, same.DaysSeen, same.State));
        _app.Clock.Advance(TimeSpan.FromDays(1));
        var other = await _app.SendAsync<ShopTargetDto>(Post, look, new ShopLookInputDto(8.5m));
        Assert.Equal((8.5m, 9.95m, 8.5m), (other.Now!.Price.Price, other.StartPrice!.Value, other.Lowest!.Value));
        Assert.Equal(typed.Title, other.Title);
        foreach (var wrong in new[] { new ShopLookInputDto(), new(5, true), new(0) })
            Assert.Equal(["price"], await _app.RefusedAsync(Post, look, wrong));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/targets/99/look", new ShopLookInputDto(Same: true))).StatusCode);
        // A goal for the same product changes nothing else of its line. Only the editor can take the rest away.
        var goal = Target(8, null, typed.Id);
        await _app.SendAsync<ShopTargetDto>(Put, $"/shops/targets/{line.Id}", goal with { LookAgainDays = 7, RemindMonth = 8 });
        Assert.Equal((line.Id, 7m, 7, 8), await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", goal with { Amount = 7 }) is var kept ? (kept.Id, kept.Amount, kept.LookAgainDays, kept.RemindMonth) : default);
        Assert.Equal(14, (await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", goal with { LookAgainDays = 14 })).LookAgainDays);
        Assert.Equal((null, null), await _app.SendAsync<ShopTargetDto>(Put, $"/shops/targets/{line.Id}", goal) is var cleared ? (cleared.LookAgainDays, cleared.RemindMonth) : default);
        // What the app reads itself needs no look.
        await ReadMilkAsync();
        var milk = (await _app.GetAsync<ShopPricesDto>("/shops/prices?kind=milk")).Lines[0].ProductId;
        var read = await _app.SendAsync<ShopTargetDto>(Post, "/shops/targets", Target(null, null, milk) with { GoodPrice = false }, HttpStatusCode.Created);
        Assert.Equal(["price"], await _app.RefusedAsync(Post, $"/shops/targets/{read.Id}/look", new ShopLookInputDto(Same: true)));
    }

    // ---- help with typing ----

    [Fact]
    public async Task Help_with_typing()
    {
        await ReadMilkAsync();
        await using (var db = _app.Db())
            await db.ShopItems.Where(i => i.ProductId == 1).ExecuteUpdateAsync(s => s.SetProperty(i => i.Url, "https://2nabiji.ge/ka/product/milk"));
        using (var scope = _app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(null, default);
        Task<ShopSuggestDto> AskAsync(string q, string more = "") => _app.GetAsync<ShopSuggestDto>($"/shops/suggest?q={Uri.EscapeDataString(q)}{more}");
        Assert.Equal("milk", (await AskAsync("mlik")).DidYouMean);
        var milk = await AskAsync("milk 1l");
        Assert.Equal((null, "milk", "1 l"), (milk.DidYouMean, milk.Understood!.KindCode, milk.Understood.Size));
        Assert.Contains((await AskAsync("ate", "&for=brand&kind=milk")).Brands, b => b.Name == "Atena");
        Assert.Contains((await AskAsync("2 na", "&for=shop")).Shops, s => s.Value == "2nabiji");

        // The address of a page is longer than a question. Nothing is asked there.
        var address = "https://shop.example.ge/p?x=" + new string('a', 1_472);
        Assert.Equal((true, null), await AskAsync(address) is var link ? (link.IsLink, link.Link) : default);
        Assert.Equal(HttpStatusCode.OK, (await _app.SendAsync(Get, "/shops/search?q=" + Uri.EscapeDataString(address))).StatusCode);
        Assert.Equal(1, (await AskAsync("https://www.2nabiji.ge/ka/product/milk/?utm_source=x#a")).Link);
        Assert.Equal("/shops/products/1", (await _app.GetAsync<ShopSearchDto>("/shops/search?q=" + Uri.EscapeDataString("https://2nabiji.ge/ka/product/milk"))).FirstAnswer);

        foreach (var (wrong, field) in new[] { ("q=" + new string('a', 201), "q"), ("q=https://a.ge/" + new string('a', 2_100), "q"), ("q=a&for=dogs", "for"), ("q=a&kind=starships", "kind") })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/shops/suggest?" + wrong, new { }));
        Assert.Empty(_app.Sites.Requests);
    }

    [Fact]
    public async Task The_answer_to_check_it_first()
    {
        await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 2));
        await ReadAsync("libre", ShopData.Milk("libre", 5));
        async Task<ShopPriceDto> CheapAsync() => (await _app.GetAsync<ShopProductDto>("/shops/products/1")).Prices.Single(p => p.Price == 2);
        var price = await CheapAsync();
        Assert.Equal((ShopVerdict.CheckFirst, null), (price.Verdict, price.Answer));
        var answer = $"/shops/items/{price.ItemId}/answer";
        await _app.SendAsync<ShopProductDto>(Post, answer, new ShopAnswerInputDto(ShopAnswer.Right));
        Assert.Equal((ShopVerdict.TooEarly, ShopAnswer.Right), await CheapAsync() is var right ? (right.Verdict, right.Answer) : default);
        await _app.SendAsync(Post, answer, new ShopAnswerInputDto(ShopAnswer.Other));
        Assert.Equal((ShopVerdict.CheckFirst, ShopAnswer.Other), await CheapAsync() is var other ? (other.Verdict, other.Answer) : default);
        await _app.SendAsync(Post, answer, new ShopAnswerInputDto(ShopAnswer.Undo));
        Assert.Equal((ShopVerdict.CheckFirst, null), await CheapAsync() is var undone ? (undone.Verdict, undone.Answer) : default);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/items/999/answer", new ShopAnswerInputDto(ShopAnswer.Right))).StatusCode);
    }

    /// <summary>The repair of 0.10 left the twin out (docs/PLAN_0.10.md, section 5.6). An answer about the same price of the real one keeps it out.</summary>
    [Fact]
    public async Task An_answer_leaves_a_twin_as_it_is()
    {
        await ReadAsync("2nabiji", ShopData.Milk("2nabiji", 2));
        await ReadAsync(SourceCodes.Ekalata, ShopData.Milk("2nabiji", 2) with { ExternalId = "ori nabiji|atena|rdze 1l|1|l" });
        long twinId, realId;
        await using (var db = _app.Db())
        {
            var items = await db.ShopItems.ToListAsync();
            Assert.Equal((2, 1, "2nabiji"), (items.Count, items.Select(i => i.ProductId).Distinct().Count(), items.Select(i => i.ShopCode).Distinct().Single()));
            (twinId, realId) = (items.Single(i => i.ReadOn == SourceCodes.Ekalata).Id, items.Single(i => i.ReadOn != SourceCodes.Ekalata).Id);
            await db.ShopItems.Where(i => i.Id == twinId).ExecuteUpdateAsync(s => s.SetProperty(i => i.LeftOut, true));
        }

        foreach (var answer in new[] { ShopAnswer.Right, ShopAnswer.Undo })
        {
            await _app.SendAsync<ShopProductDto>(Post, $"/shops/items/{realId}/answer", new ShopAnswerInputDto(answer));
            await using var db = _app.Db();
            Assert.True((await db.ShopItems.SingleAsync(i => i.Id == twinId)).IsTwin, answer.ToString());
        }
    }

    // ---- settings ----

    [Fact]
    public async Task What_I_want_to_see_is_kept_apart_from_the_other_settings()
    {
        var settings = await _app.GetAsync<ShopSettings>("/shops/settings");
        Assert.Equal((10, 11, 3), (settings.GoodPricePct, settings.Blocks.Length, settings.Audiences.Length));
        Assert.Equal(["glance", "brief", "myList", "newYear", "ideas", "worthALook", "endsSoon", "secondHand"], settings.Blocks.Where(b => b.Shown).Select(b => b.Code));
        var mine = settings with
        {
            Kinds = ["food", "food"], Shops = ["2nabiji"], HiddenWords = [" fur "], GoodPricePct = 20, HintClosed = true,
            Sizes = [new(ShopAudience.Women, ShopSizeType.Clothes, ["S", "36"])], Blocks = [new("endsSoon", false), new("gone", true)],
        };
        var saved = await _app.SendAsync<ShopSettings>(Put, "/shops/settings", mine);
        Assert.Equal(["food", "fur"], saved.Kinds.Concat(saved.HiddenWords));
        Assert.Equal(["glance", "endsSoon", "brief", "myList", "newYear", "ideas", "worthALook", "secondHand", "toSell", "cheaper", "dataToday"], saved.Blocks.Select(b => b.Code));
        Assert.Equal("glance", Assert.Single(saved.Blocks, b => b.Shown).Code); // the tiles come back shown: this list never had them
        Assert.Equal(1, _app.Queue.WaitingCount); // another limit judges everything again
        await _app.SendAsync<ShopSettings>(Put, "/shops/settings", saved with { HintClosed = false });
        Assert.Equal(1, _app.Queue.WaitingCount);

        var app = await _app.GetAsync<AppSettings>("/settings");
        await _app.SendAsync<AppSettings>(Put, "/settings", app with { MinComparables = 15 });
        Assert.Equal(20, (await _app.GetAsync<ShopSettings>("/shops/settings")).GoodPricePct);
        await _app.SendAsync<ShopSettings>(Put, "/shops/settings", settings);
        Assert.Equal(15, (await _app.GetAsync<AppSettings>("/settings")).MinComparables);

        async Task RefusedAsync(ShopSettings input, string field) => Assert.Equal([field], await _app.RefusedAsync(Put, "/shops/settings", input));
        await RefusedAsync(settings with { Kinds = ["starships"] }, "kinds");
        await RefusedAsync(settings with { Shops = ["nobody"] }, "shops");
        await RefusedAsync(settings with { HiddenWords = ["x"] }, "hiddenWords");
        await RefusedAsync(settings with { Audiences = [] }, "audiences");
        await RefusedAsync(settings with { Sizes = [new(ShopAudience.Unisex, ShopSizeType.Shoes, ["42"])] }, "sizes");
        await RefusedAsync(settings with { GoodPricePct = 41 }, "goodPricePct");
        await RefusedAsync(settings with { HiddenWords = [null!] }, "hiddenWords");
        await RefusedAsync(settings with { Sizes = [null!] }, "sizes");
        await RefusedAsync(settings with { Sizes = [new(ShopAudience.Men, ShopSizeType.Shoes, [null!])] }, "sizes");
        await RefusedAsync(settings with { Blocks = [null!] }, "blocks");
        await RefusedAsync(settings with { Blocks = [new("myList", true, 4)] }, "blocks");
        await RefusedAsync(settings with { Blocks = [new("kind", true, 5, "starships")] }, "blocks");
        await RefusedAsync(settings with { SmallestDifferenceGel = -1 }, "smallestDifferenceGel");
        await RefusedAsync(settings with { SavedSearches = [new("Boots", "/shops/kind/boots"), new("Boots", "/shops/kind/shoes")] }, "savedSearches");
        await RefusedAsync(settings with { SavedSearches = [new("Away", "https://example.com/")] }, "savedSearches");
        await RefusedAsync(settings with { SavedSearches = [new("Away", "//example.com/")] }, "savedSearches");
        await RefusedAsync(settings with { SavedSearches = [.. Enumerable.Range(0, 31).Select(i => new ShopSavedSearch("Search " + i, "/shops/kind/boots"))] }, "savedSearches");
        await RefusedAsync(settings with { Orders = [new("food", "random", false)] }, "orders");
        await RefusedAsync(settings with { Orders = [new("cars", "price", false)] }, "orders");
        await RefusedAsync(settings with { Kinds = [null!] }, "kinds");
        await RefusedAsync(settings with { Shops = [null!] }, "shops");
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(Put, "/shops/settings", new { kinds = (string[]?)null })).StatusCode);
    }

    [Fact]
    public async Task Home_can_have_one_kind_and_one_search_several_times()
    {
        var settings = await _app.GetAsync<ShopSettings>("/shops/settings");
        ShopBlock[] blocks = [new("kind", true, 3, "milk"), new("kind", true, 10, "boots"), new("search", true, 5, "Boots, 42"), new("search", true), new("cheaper", true)];
        var saved = await _app.SendAsync<ShopSettings>(Put, "/shops/settings", settings with
        {
            Blocks = blocks, SavedSearches = [new("Boots, 42", "/shops/kind/boots?size=42")], Orders = [new("food", "price", true)], SmallestDifferenceGel = 25,
        });
        // The tiles of Home come back first: a web app of before 0.12 does not know them.
        Assert.Equal(["glance  5", "kind milk 3", "kind boots 10", "search Boots, 42 5", "cheaper  5"], saved.Blocks.Where(b => b.Shown).Select(b => $"{b.Code} {b.Value} {b.Rows}"));
        Assert.Equal(("/shops/kind/boots?size=42", "price", 25m), (saved.SavedSearches[0].Path, saved.Orders[0].Order, saved.SmallestDifferenceGel));
        // What an older web app sends has none of the new fields.
        var old = await _app.SendAsync<ShopSettings>(Put, "/shops/settings", new { kinds = Array.Empty<string>(), audiences = new[] { "men" }, blocks = new[] { new { code = "myList", shown = true } } });
        Assert.Equal((5, 10m, true), (old.Blocks[0].Rows, old.SmallestDifferenceGel, old.Blocks[0].Shown));
    }

    /// <summary>
    /// Version 0.7 had five blocks, 0.11 ten. Who never changed them gets the new ones, and a changed order stays. The tiles of 0.12 come first and shown
    /// once, then the switch of the customer stays (docs/PLAN_0.12.md, section 5.2).
    /// </summary>
    [Fact]
    public void The_blocks_of_an_older_version()
    {
        ShopBlock[] old = [.. new[] { "myList", "newYear", "worthALook", "endsSoon", "secondHand" }.Select(c => new ShopBlock(c, true))];
        ShopBlock[] of011 = [.. new[] { "myList", "newYear", "ideas", "worthALook", "endsSoon", "secondHand", "toSell", "cheaper", "brief", "dataToday" }.Select((c, i) => new ShopBlock(c, i < 6))];
        string Shown(ShopBlock[] blocks) => string.Join(' ', new ShopSettings { Blocks = blocks }.WithAllBlocks().Blocks.Where(b => b.Shown).Select(b => b.Code));
        const string Now = "glance brief myList newYear ideas worthALook endsSoon secondHand";
        Assert.Equal(Now, Shown(old));
        Assert.Equal(Now, Shown(of011));
        Assert.Equal(Now, Shown(new ShopSettings().Blocks));
        Assert.Equal("glance newYear myList worthALook endsSoon secondHand", Shown([old[1], old[0], .. old[2..]]));
        Assert.Equal("glance myList newYear worthALook endsSoon", Shown([.. old[..4], old[4] with { Shown = false }]));
        Assert.Equal("glance newYear myList ideas worthALook endsSoon secondHand", Shown([of011[1], of011[0], .. of011[2..]]));
        Assert.Equal("myList brief", Shown([new("myList", true), new("glance", false), new("brief", true)]));
        // Who never chose gets 3 rows a block, so that Home stays short; 5 is a choice (docs/PLAN_0.12.md, section 5.2).
        Assert.All(new ShopSettings { Blocks = of011 }.WithAllBlocks().Blocks, b => Assert.Equal(3, b.Rows));
    }

    // ---- the other addresses ----

    [Fact]
    public async Task Shops_are_sites_with_rules_of_their_own()
    {
        await ReadMilkAsync();
        await ReadAsync("2nabiji", new ShopDraft("x", "something", 1) { ShopCode = "2nabiji" });
        var sources = await _app.GetAsync<SourceDto[]>("/sources");
        Assert.Equal([.. SourceCodes.Shops, .. ShopSites.All.Select(r => r.SourceCode)], sources.Where(s => s.Group == SourceGroup.Shop).Select(s => s.Code));
        Assert.Equal((7, 3), (sources.Count(s => s.Group == SourceGroup.SecondHand), sources.Count(s => s.Group == SourceGroup.Other)));
        Assert.Equal((40, 5m, 1, 3, 1), sources.Single(s => s.Code == "2nabiji") is var n ? (n.DailyPageLimit, n.MinSecondsBetweenRequests, n.ReadEveryDays, n.ShopItemCount, n.NotRecognisedCount) : default);
        Assert.Equal(2, sources.Single(s => s.Code == "ekalata").DailyPageLimit); // one page, and one for an error
        Assert.Equal(((DateOnly?)Today, (DateOnly?)null), (sources.Single(s => s.Code == "2nabiji").LastSeenOn, sources.First(s => s.Group == SourceGroup.Shop && s.ShopItemCount == 0).LastSeenOn));

        Assert.Equal(7, (await _app.SendAsync<SourceDto>(Put, "/sources/2nabiji", new SourceUpdateDto(true, 5, 40, 7))).ReadEveryDays);
        Assert.Equal(7, (await _app.SendAsync<SourceDto>(Put, "/sources/2nabiji", new SourceUpdateDto(true, 6, 40))).ReadEveryDays);
        Assert.Equal(["minSecondsBetweenRequests"], await _app.RefusedAsync(Put, "/sources/2nabiji", new SourceUpdateDto(true, 4.9m, 40)));
        Assert.Equal(["readEveryDays"], await _app.RefusedAsync(Put, "/sources/2nabiji", new SourceUpdateDto(true, 5, 40, 3)));

        // A shop that stopped us is no news for the page of the second-hand market.
        await using var db = _app.Db();
        await db.Sources.Where(s => s.Code == "2nabiji").ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, _app.Clock.GetUtcNow()));
        Assert.DoesNotContain("2nabiji", (await _app.GetAsync<StatusDto>("/status")).BlockedSources);
    }

    [Fact]
    public async Task A_site_says_how_long_its_round_is_and_a_kind_when_it_is_read()
    {
        await using var other = new ApiFactory { WithShops = true };
        await other.InitializeAsync();
        try
        {
            await using (var db = other.Db())
            {
                db.AddRange(
                    new ShopListState { SourceCode = "gorgia", Key = "sales", RoundDoneOn = Today, TotalPages = 3 },
                    new ShopListState { SourceCode = "gorgia", Key = "sayofacxovrebo/sadgesaswaulo-nivtebi", RoundDoneOn = Today.AddDays(-1), TotalPages = 5, Cut = true },
                    new SourceUsage { SourceCode = "gorgia", Day = Today, Kind = RunKind.Shop, Pages = 8 }, new SourceUsage { SourceCode = "gorgia", Day = Today, Kind = RunKind.Robots, Pages = 1 });
                await db.SaveChangesAsync();
            }
            var sources = await other.GetAsync<SourceDto[]>("/sources");
            Assert.Equal((1, Today.AddDays(-1), 1, 8), sources.Single(s => s.Code == "gorgia") is var g ? (g.RoundDays!.Value, g.RoundDoneOn!.Value, g.CutLists, g.PagesToday) : default);
            Assert.Equal((6, null, 0), sources.Single(s => s.Code == "europroduct") is var e ? (e.RoundDays!.Value, e.RoundDoneOn, e.CutLists) : default);
            Assert.Null(sources.Single(s => s.Code == "ssge").RoundDays);

            Assert.Null((await other.GetAsync<ShopPricesDto>("/shops/prices?kind=milk")).Planned); // reading is off
            other.Queue.ReadsSites = true;
            Assert.Equal(new ShopPlannedDto("2 Nabiji", Today), (await other.GetAsync<ShopPricesDto>("/shops/prices?kind=milk")).Planned);
            Assert.Null((await other.GetAsync<ShopPricesDto>("/shops/prices?kind=tires")).Planned); // nobody lets us read them

            // "Continue reading" looks at the rules of the site again first.
            await using (var db = other.Db())
                await db.Sources.Where(s => s.Code == "gorgia").ExecuteUpdateAsync(s => s.SetProperty(x => x.RobotsText, "x").SetProperty(x => x.RobotsReadAt, other.Clock.GetUtcNow())
                    .SetProperty(x => x.BlockedAt, other.Clock.GetUtcNow()).SetProperty(x => x.BlockedKind, StopKind.Forbidden));
            Assert.Null((await other.SendAsync<SourceDto>(Post, "/sources/gorgia/resume", new { })).BlockedAt);
            await using (var db = other.Db())
                Assert.Equal((null, null), await db.Sources.Where(s => s.Code == "gorgia").Select(s => new ValueTuple<string?, DateTimeOffset?>(s.RobotsText, s.RobotsReadAt)).SingleAsync());
        }
        finally
        {
            await ((IAsyncLifetime)other).DisposeAsync();
        }
    }

    [Fact]
    public async Task Prices_can_be_saved_as_csv()
    {
        await ReadMilkAsync();
        async Task<string[]> LinesAsync(string name)
        {
            var response = await _app.SendAsync(Get, $"/export/{name}.csv");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }
        var products = await LinesAsync("shop_products");
        Assert.Equal(3, products.Length);
        Assert.Contains("რძე", products[1]);
        var prices = await LinesAsync("shop_prices");
        Assert.Equal((3, true), (prices.Length, prices[0].Contains("first_day,last_day,look_days")));
        Assert.Equal(["category"], await _app.RefusedAsync(Get, "/export/shop_prices.csv?category=cars", new { }));
    }

    // ---- many shops (docs/PLAN_MARKET.md, section 10) ----

    private async Task<(HttpStatusCode Status, string? Code)> ProblemAsync(HttpMethod method, string path, object? body = null)
    {
        var response = await _app.SendAsync(method, path, body);
        using var problem = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync() is { Length: > 0 } text ? text : "{}");
        return (response.StatusCode, problem.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null);
    }

    [Fact]
    public async Task Many_sites_are_changed_at_once_and_back()
    {
        var waiting = ShopSites.All.First(r => r.Off == "rules").SourceCode;
        Assert.Equal((SiteTrouble.ReadRules, false), (await _app.GetAsync<SourceDto[]>("/sources")).Single(s => s.Code == waiting) is var w ? (w.NeedsYou!.Value, w.Enabled) : default);
        Assert.Equal(["enabled"], await _app.RefusedAsync(Put, "/sources/" + waiting, new SourceUpdateDto(true, 5, 40)));

        string[] codes = ["kubiki.ge", "dekor.ge", waiting, "ssge"];
        var before = await _app.SendAsync<SourceStateDto[]>(Put, "/sources", new SourcesUpdateDto(codes, Enabled: false));
        Assert.Equal([.. new[] { "dekor.ge", "kubiki.ge", waiting }.Order(StringComparer.Ordinal)], before.Select(b => b.Code).Order(StringComparer.Ordinal)); // second-hand is never among them
        Assert.DoesNotContain((await _app.GetAsync<SourceDto[]>("/sources")).Where(s => codes.Contains(s.Code) && s.Code != "ssge"), s => s.Enabled);
        // Undo. What waits for its rules is not switched on by it.
        await _app.SendAsync<SourceStateDto[]>(Put, "/sources", new SourcesUpdateDto([.. before.Where(b => b.Enabled).Select(b => b.Code)], Enabled: true));
        Assert.Empty(await _app.SendAsync<SourceStateDto[]>(Put, "/sources", new SourcesUpdateDto([waiting], Enabled: true)));
        await _app.SendAsync<SourceStateDto[]>(Put, "/sources", new SourcesUpdateDto(["kubiki.ge"], FirstForMe: true));
        var after = (await _app.GetAsync<SourceDto[]>("/sources")).ToDictionary(s => s.Code);
        Assert.Equal((true, true, true, false), (after["kubiki.ge"].Enabled, after["dekor.ge"].Enabled, after["kubiki.ge"].FirstForMe, after[waiting].Enabled));
        Assert.Equal(("toys", "furniture", null), (after["kubiki.ge"].ShopGroup, after["dekor.ge"].ShopGroup, after["ssge"].ShopGroup)); // the group of the page of sites
    }

    [Fact]
    public async Task A_site_off_for_a_decision_says_why()
    {
        var (shopify, adults, rules) = (ShopSites.All.First(r => r.Off == "shopify").SourceCode, ShopSites.All.Single(r => r.Off == "adults").SourceCode, ShopSites.All.First(r => r.Off == "rules").SourceCode);
        var sources = (await _app.GetAsync<SourceDto[]>("/sources")).ToDictionary(s => s.Code);
        Assert.Equal(("shopify", "adults", null, null, false), (sources[shopify].OffBecause, sources[adults].OffBecause, sources[rules].OffBecause, sources["kubiki.ge"].OffBecause, sources[shopify].Enabled));
    }

    [Fact]
    public async Task The_answer_about_the_rules_of_a_site()
    {
        var waiting = ShopSites.All.Last(r => r.Off == "rules").SourceCode;
        Assert.Null((await _app.SendAsync<SourceDto>(Post, $"/sources/{waiting}/rules", new RulesAnswerDto(RulesAnswer.NotSure))).NeedsYou);
        Assert.Equal((true, null), (await _app.SendAsync<SourceDto>(Post, $"/sources/{waiting}/rules", new RulesAnswerDto(RulesAnswer.Read))) is var s ? (s.Enabled, s.NeedsYou) : default);
        Assert.Equal((HttpStatusCode.Conflict, "answered"), await ProblemAsync(Post, $"/sources/{waiting}/rules", new RulesAnswerDto(RulesAnswer.Read)));
        Assert.Equal((HttpStatusCode.Conflict, "answered"), await ProblemAsync(Post, "/sources/dekor.ge/rules", new RulesAnswerDto(RulesAnswer.Read)));
        Assert.Equal(HttpStatusCode.NotFound, (await ProblemAsync(Post, "/sources/nobody.ge/rules", new RulesAnswerDto(RulesAnswer.Read))).Status);
        Assert.Equal((HttpStatusCode.Conflict, "kept"), await ProblemAsync(Delete, "/sources/" + waiting));
    }

    [Fact]
    public async Task Adding_a_shop_by_its_address()
    {
        foreach (var (address, status, code) in new[]
        {
            ("https://192.168.1.1", HttpStatusCode.BadRequest, "address"), ("https://localhost", HttpStatusCode.BadRequest, "address"), ("", HttpStatusCode.BadRequest, "address"),
            ("https://bigdeal.ge", HttpStatusCode.Conflict, "forbidden"), ("https://superstore.ge", HttpStatusCode.Conflict, "refused"), ("https://mymarket.ge", HttpStatusCode.Conflict, "secondHand"),
            ("https://www.kubiki.ge/x", HttpStatusCode.Conflict, "known"),
        })
            Assert.Equal((address, status, code), (address, await ProblemAsync(Post, "/sources/looks", new LookStartDto(address)) is var p ? p.Status : default, p.Code));

        var look = await _app.SendAsync<LookDto>(Post, "/sources/looks", new LookStartDto("https://www.smallshop.ge/a?b=c"));
        Assert.Equal(("smallshop.ge", "https://www.smallshop.ge", LookStep.Begun, 0, 6), (look.Code, look.BaseUrl, look.Step, look.Asked, look.Most));
        Assert.Equal((HttpStatusCode.Conflict, "answered"), await ProblemAsync(Post, "/sources/looks/smallshop.ge/rules", new RulesAnswerDto(RulesAnswer.Read)));
        Assert.Equal((HttpStatusCode.Conflict, "notReady"), await ProblemAsync(Post, "/sources/looks/smallshop.ge/save", new LookSaveDto([], ShopCodeKind.Own, ShopRowCondition.New)));
        Assert.Equal(["sells"], await _app.RefusedAsync(Post, "/sources/looks/smallshop.ge/save", new LookSaveDto(["starships"], ShopCodeKind.Own, ShopRowCondition.New)));
        Assert.Equal(["condition"], await _app.RefusedAsync(Post, "/sources/looks/smallshop.ge/save", new LookSaveDto([], ShopCodeKind.Own, ShopRowCondition.Auction)));
        Assert.Equal(HttpStatusCode.NotFound, (await ProblemAsync(Get, "/sources/looks/kubiki.ge")).Status);

        // The site refused the look: nobody can send us there again.
        await using (var db = _app.Db())
        {
            var source = await db.Sources.SingleAsync(s => s.Code == "smallshop.ge");
            (source.BlockedAt, source.BlockedKind, source.Enabled, source.Look) = (_app.Clock.GetUtcNow(), StopKind.Refused, false, source.Look! with { Step = LookStep.Refused });
            await db.SaveChangesAsync();
        }
        Assert.Equal((HttpStatusCode.Conflict, "kept"), await ProblemAsync(Post, "/sources/smallshop.ge/resume", new { }));
        Assert.Equal(["enabled"], await _app.RefusedAsync(Put, "/sources/smallshop.ge", new SourceUpdateDto(true, 5, 40)));
        Assert.Empty(await _app.SendAsync<SourceStateDto[]>(Put, "/sources", new SourcesUpdateDto(["smallshop.ge"], Enabled: true)));
        Assert.Equal((HttpStatusCode.Conflict, "kept"), await ProblemAsync(Delete, "/sources/smallshop.ge"));
        Assert.Equal(LookStep.Refused, (await _app.SendAsync<LookDto>(Post, "/sources/looks", new LookStartDto("https://smallshop.ge"))).Step);
    }

    // ---- broken sites back (docs/PLAN_0.10.md, section 4.5) ----

    private async Task<SourceDto> SourceAsync(string code) => (await _app.GetAsync<SourceDto[]>("/sources")).Single(s => s.Code == code);

    [Fact]
    public async Task A_list_sent_to_another_site_needs_you_until_it_is_left_out()
    {
        await using (var db = _app.Db())
        {
            db.AddRange(
                new ShopListState { SourceCode = "gorgia", Key = "ka/გაყიდვა", MovedTo = "https://other.ge/x", MovedAt = ApiFactory.Start },
                new ShopListState { SourceCode = "gorgia", Key = "a", MovedTo = "https://gorgia.ge/ka/a", MovedAt = ApiFactory.Start },
                new ShopListState { SourceCode = "gorgia", Key = "old", MovedTo = "https://other.ge/old", MovedAt = ApiFactory.Start, ClosedOn = Today });
            await db.SaveChangesAsync();
        }
        var gorgia = await SourceAsync("gorgia");
        Assert.Equal(SiteTrouble.Moved, gorgia.NeedsYou);
        Assert.Equal([new("a", "https://gorgia.ge/ka/a", ApiFactory.Start, false), new MovedListDto("ka/გაყიდვა", "https://other.ge/x", ApiFactory.Start, true)], gorgia.Moved);

        // A trouble of its pages comes first, and the list stays in the answer.
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == "gorgia").ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.PageChanged).SetProperty(x => x.TroubleSince, Today.AddDays(-1)));
        gorgia = await SourceAsync("gorgia");
        Assert.Equal((SiteTrouble.PageChanged, Today.AddDays(-1), 2), (gorgia.NeedsYou, gorgia.TroubleSince, gorgia.Moved.Count));

        Assert.Equal((HttpStatusCode.Conflict, "notMoved"), await ProblemAsync(Post, "/sources/gorgia/lists/a/leave-out"));
        Assert.Equal((HttpStatusCode.Conflict, "notMoved"), await ProblemAsync(Post, "/sources/gorgia/lists/nothing/leave-out"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/sources/ebay/lists/a/leave-out")).StatusCode);
        var left = await _app.SendAsync<SourceDto>(Post, $"/sources/gorgia/lists/{Uri.EscapeDataString("ka/გაყიდვა")}/leave-out", new { });
        Assert.Equal(["a"], left.Moved.Select(m => m.List));
        await using (var db = _app.Db())
            Assert.Equal(Today, (await db.ShopLists.SingleAsync(l => l.Key == "ka/გაყიდვა")).ClosedOn);
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == "gorgia").ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null));
        Assert.Null((await SourceAsync("gorgia")).NeedsYou); // a list on its own site needs nobody
    }

    /// <summary>The other answer to "Leave it out?": the list is asked again in the next round, and stored again if the site still sends it away.</summary>
    [Fact]
    public async Task A_list_sent_to_another_site_can_be_read_again()
    {
        await using (var db = _app.Db())
        {
            db.AddRange(
                new ShopListState { SourceCode = "gorgia", Key = "b", MovedTo = "https://other.ge/b", MovedAt = ApiFactory.Start },
                new ShopListState { SourceCode = "gorgia", Key = "a", MovedTo = "https://gorgia.ge/ka/a", MovedAt = ApiFactory.Start });
            await db.SaveChangesAsync();
        }
        Assert.Equal((HttpStatusCode.Conflict, "notMoved"), await ProblemAsync(Post, "/sources/gorgia/lists/a/read-again"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/sources/ebay/lists/b/read-again")).StatusCode);
        var again = await _app.SendAsync<SourceDto>(Post, "/sources/gorgia/lists/b/read-again", new { });
        Assert.Equal(["a"], again.Moved.Select(m => m.List));
        Assert.Null(again.NeedsYou);
        await using (var db = _app.Db())
        {
            var list = await db.ShopLists.SingleAsync(l => l.Key == "b");
            Assert.Equal((null, null, null), (list.MovedTo, list.MovedAt, list.ClosedOn));
        }
    }

    [Fact]
    public async Task A_robots_txt_that_is_a_web_page_is_answered_with_yes_or_no()
    {
        Assert.Equal((HttpStatusCode.Conflict, "noRobots"), await ProblemAsync(Post, "/sources/gorgia/no-robots", new NoRobotsDto(true)));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/sources/ebay/no-robots", new NoRobotsDto(true))).StatusCode);
        async Task WaitsAsync(string code)
        {
            await using var db = _app.Db();
            await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.NoRobots).SetProperty(x => x.TroubleSince, Today)
                .SetProperty(x => x.RobotsText, "").SetProperty(x => x.RobotsFailedAt, ApiFactory.Start));
        }
        await WaitsAsync("gorgia");
        Assert.Equal((SiteTrouble.NoRobots, Today), await SourceAsync("gorgia") is var w ? (w.NeedsYou, w.TroubleSince) : default);

        var yes = await _app.SendAsync<SourceDto>(Post, "/sources/gorgia/no-robots", new NoRobotsDto(true));
        Assert.Equal((true, null), (yes.Enabled, yes.NeedsYou));
        await using (var db = _app.Db())
            Assert.Equal((NoRobotsAnswer.Yes, null, null, null), await db.Sources.SingleAsync(s => s.Code == "gorgia") is var s ? (s.NoRobotsAnswer, s.Trouble, s.RobotsText, s.RobotsFailedAt) : default);
        Assert.Equal((HttpStatusCode.Conflict, "noRobots"), await ProblemAsync(Post, "/sources/gorgia/no-robots", new NoRobotsDto(true)));

        await WaitsAsync("domino");
        var no = await _app.SendAsync<SourceDto>(Post, "/sources/domino/no-robots", new NoRobotsDto(false));
        Assert.Equal((false, null, "noRobots"), (no.Enabled, no.NeedsYou, no.OffBecause));
        // Switched on again by itself: it is asked again, and so are you when it still is a page.
        var again = await _app.SendAsync<SourceDto>(Put, "/sources/domino", new SourceUpdateDto(true, 5, 40));
        Assert.Equal((true, null, null), (again.Enabled, again.NeedsYou, again.OffBecause));
        await using (var db = _app.Db())
            Assert.Equal((null, null), await db.Sources.SingleAsync(s => s.Code == "domino") is var s ? (s.NoRobotsAnswer, s.RobotsText) : default);
    }
}
