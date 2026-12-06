using System.Net;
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

/// <summary>"Buy to resell": ideas, the calculator, plans and purchases of several pieces (docs/PLAN_0.8.md, section 4).</summary>
public class ResellEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static readonly DateOnly Today = new(2026, 12, 2);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    /// <summary>One TV in two shops.</summary>
    private async Task<long> ReadTvsAsync()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ShopDraft Tv(string shop, decimal price) => new("1|" + shop.ToLowerInvariant(), "Samsung Crystal UHD 55", price) { ShopName = shop, KindCode = "tvs", Brand = "Samsung", Place = ShopPlace.SeenOnPricechek };
        var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, [Tv("Alta", 1269), Tv("Zoommer", 1600)], _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return stored.ProductIds.Single();
    }

    private static FlipInputDto Input(long? product = null, int pieces = 1) =>
        new(null, "TV", Categories.Electronics, 3807, Today.AddDays(-1), "Alta", [new() { Name = "Transport", AmountGel = 60 }], null, null, null, null, product, pieces, SellingFeePct: 5);

    [Fact]
    public async Task Everything_answers_before_the_first_price()
    {
        var ideas = await _app.GetAsync<ResellIdeasDto>("/resell/ideas");
        Assert.Equal((0, 0, null, null), (ideas.Total, ideas.ToLookAt, ideas.Next, ideas.HistorySince));
        Assert.Equal((null, 0), await _app.GetAsync<SeasonsDto>("/resell/seasons") is var seasons ? (seasons.Month, seasons.Seasons.Count) : default);
        foreach (var (wrong, field) in new[] { ("money=-1", "money"), ("kind=starships", "kind"), ("evidence=feeling", "evidence"), ("sort=random", "sort"), ("page=0", "page"), ("min=-1", "min") })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/resell/ideas?" + wrong, new { }));
    }

    [Fact]
    public async Task A_tv_has_no_second_hand_price_and_an_unknown_product_is_not_found()
    {
        var id = await ReadTvsAsync();
        var tv = await _app.GetAsync<SecondHandDto>($"/resell/secondhand/{id}");
        Assert.Equal((SecondHandState.NotComparable, null, null), (tv.State, tv.Price, tv.ShopUsed));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/resell/secondhand/987654")).StatusCode);
        Assert.Null(Assert.Single((await _app.GetAsync<ResellIdeasDto>("/resell/ideas")).Ideas).SecondHand);

        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", Input(id), HttpStatusCode.Created);
        Assert.Equal((SecondHandState.NotComparable, null, null), (flip.SecondHand!.State, flip.AskGel, flip.AskLeftOverGel));
        Assert.Equal(SecondHandState.NotComparable, Assert.Single((await _app.GetAsync<FlipsDto>("/flips")).Items).SecondHand!.State);
    }

    [Fact]
    public async Task An_idea_becomes_a_plan_a_purchase_and_three_sales()
    {
        var id = await ReadTvsAsync();
        var idea = Assert.Single((await _app.GetAsync<ResellIdeasDto>("/resell/ideas?money=1500&kind=tech&evidence=otherShop&sort=difference")).Ideas);
        Assert.Equal((1269m, 1600m, 331m, false, Categories.Electronics), (idea.Line.Price.Price, idea.Reference, idea.Difference, idea.Tracked, idea.Category));
        Assert.Equal((0, new ResellNextDto(2000, 1)), await _app.GetAsync<ResellIdeasDto>("/resell/ideas?money=1000") is var poor ? (poor.Total, poor.Next) : default);

        var sum = await _app.SendAsync<ResaleSumDto>(Post, "/resell/calculate", new ResaleSumInputDto(id, Categories.Electronics, 3, 1269, 60, 5, 1600, Today, Today.AddDays(30)));
        Assert.Equal((3867m, 1356.85m, 693m, 30), (sum.TiedUp, sum.BreakEven, sum.LeftOver, sum.Days));
        Assert.Equal([("Alta", 1269m), ("Zoommer", 1600m)], sum.ShopsNow.Select(s => (s.ShopName, s.Price)));
        Assert.Null((await _app.SendAsync<ResaleSumDto>(Post, "/resell/calculate", new ResaleSumInputDto(null, Categories.Electronics, 1, 100))).LeftOver);

        // A plan is in no sum.
        var plan = await _app.SendAsync<FlipDto>(Post, "/flips", Input(id, 3) with { Planned = true, BoughtAt = Today.AddDays(5), Evidence = idea.Evidence[0] }, HttpStatusCode.Created);
        Assert.Equal((true, 1356.85m, "Alta", 1269m, true), (plan.Planned, plan.BreakEvenGel, plan.ShopNow!.ShopName, plan.ShopNow.Price, plan.BelowBreakEven));
        Assert.Equal((0, 0, 0m), (await _app.GetAsync<FlipsDto>("/flips")).Summary is var none ? (none.OpenCount, none.SoldCount, none.InvestedOpenGel) : default);
        Assert.Equal(["day"], await _app.RefusedAsync(Post, $"/flips/{plan.Id}/sales", new FlipSaleInputDto(Today, 1, 1600)));

        var buy = $"/flips/{plan.Id}/buy";
        Assert.Equal(["day"], await _app.RefusedAsync(Post, buy, new FlipBuyInputDto(Today.AddDays(1))));
        var bought = await _app.SendAsync<FlipDto>(Post, buy, new FlipBuyInputDto(Today.AddDays(-1), Track: true));
        Assert.Equal((false, Today.AddDays(-1), 3807m, ResellReason.OtherShop), (bought.Planned, bought.BoughtAt, bought.BuyPriceGel, bought.Evidence!.Code));
        Assert.Equal(id, Assert.Single(await _app.GetAsync<ShopTargetDto[]>("/shops/targets")).ProductId);
        // Hold or sell: no shop price of the day before is known, so his own price each is the line. Our own history began today.
        Assert.Null(plan.Hold);
        Assert.Equal(new FlipHoldDto(1269, 1269, false, false, HoldDirection.TooEarly, null, 1269, Today.AddDays(14), null, 1, 3867, 1), bought.Hold);
        Assert.Equal(HttpStatusCode.Conflict, (await _app.SendAsync(Post, buy, new FlipBuyInputDto(Today))).StatusCode);
        Assert.Equal(3867, (await _app.GetAsync<FlipsDto>("/flips")).Summary.InvestedOpenGel);

        // 1 piece, then 2.
        var sales = $"/flips/{plan.Id}/sales";
        var first = await _app.SendAsync<FlipDto>(Post, sales, new FlipSaleInputDto(Today, 1, 1600, "mymarket"));
        Assert.Equal((2, 231m, null), (first.PiecesLeft, first.RealProfitGel, first.SoldAt)); // 1600 without 5%, less 3867 / 3
        Assert.Equal(["pieces"], await _app.RefusedAsync(Post, sales, new FlipSaleInputDto(Today, 3, 1600)));
        Assert.Equal(["day"], await _app.RefusedAsync(Post, sales, new FlipSaleInputDto(Today.AddDays(1), 1, 1600)));
        var all = await _app.SendAsync<FlipDto>(Post, sales, new FlipSaleInputDto(Today, 2, 3200));
        Assert.Equal((0, 693m, 4800m, Today), (all.PiecesLeft, all.RealProfitGel, all.SellPriceGel, all.SoldAt));

        // The dialog of the purchase cannot change what was sold.
        var changed = await _app.SendAsync<FlipDto>(Put, $"/flips/{plan.Id}", Input(id, 3) with { Title = "Three TVs", SellPriceGel = 5, SoldAt = Today });
        Assert.Equal(("Three TVs", 4800m, 693m, 2, ResellReason.OtherShop), (changed.Title, changed.SellPriceGel, changed.RealProfitGel, changed.Sales.Count, changed.Evidence!.Code));
        Assert.Equal(["pieces"], await _app.RefusedAsync(Put, $"/flips/{plan.Id}", Input(id, 2)));
        Assert.Equal(["planned"], await _app.RefusedAsync(Put, $"/flips/{plan.Id}", Input(id, 3) with { Planned = true }));

        var undone = await _app.SendAsync<FlipDto>(Delete, sales + "/1", new { });
        Assert.Equal((2, null, 231m), (undone.PiecesLeft, undone.SoldAt, undone.RealProfitGel));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, sales + "/1")).StatusCode);
    }

    [Fact]
    public async Task What_cannot_be_bought_or_calculated()
    {
        async Task RefusedAsync(FlipInputDto input, string field) => Assert.Equal([field], await _app.RefusedAsync(Post, "/flips", input));
        await RefusedAsync(Input(99), "shopProductId");
        await RefusedAsync(Input(pieces: 0), "pieces");
        await RefusedAsync(Input() with { SellingFeePct = 51 }, "sellingFeePct");
        await RefusedAsync(Input() with { SellBy = Today.AddDays(-2) }, "sellBy");
        await RefusedAsync(Input() with { Planned = true, SellPriceGel = 5, SoldAt = Today }, "soldAt");
        await RefusedAsync(Input() with { HopedPriceGel = -1 }, "hopedPriceGel");
        var sum = new ResaleSumInputDto(null, Categories.Electronics, 1, 100);
        foreach (var (wrong, field) in new[] { (sum with { Category = "boats" }, "category"), (sum with { Pieces = 0 }, "pieces"), (sum with { ShopProductId = 99 }, "shopProductId"), (sum with { SellingFeePct = 60 }, "sellingFeePct"), (sum with { SellBy = Today.AddDays(-1) }, "sellBy") })
            Assert.Equal([field], await _app.RefusedAsync(Post, "/resell/calculate", wrong));
        // An older web app does not know of pieces.
        var old = await _app.SendAsync<FlipDto>(Post, "/flips",
            new { title = "Chair", category = "general", buyPriceGel = 10, boughtAt = Today, boughtWhere = (string?)null, actualCosts = Array.Empty<object>(), listingId = (long?)null, sellPriceGel = 25, soldAt = Today, soldWhere = (string?)null, notes = (string?)null }, HttpStatusCode.Created);
        Assert.Equal((1, 0, 15m), (old.Pieces, old.PiecesLeft, old.RealProfitGel));
    }
}
