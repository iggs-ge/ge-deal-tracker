using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>"Help me sell" (docs/PLAN_0.13.md, section 9.4) through the API: the same used price as My purchases, his choices saved, the sites, and nothing else written.</summary>
public class SellEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Put = HttpMethod.Put, Post = HttpMethod.Post;
    private readonly ApiFactory _app = new();
    private DateOnly Today => DateOnly.FromDateTime(_app.Clock.GetUtcNow().UtcDateTime);

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private async Task<IReadOnlyList<long>> ReadAsync(string readOn, params ShopDraft[] drafts)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(readOn, null, drafts, _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return stored.ProductIds;
    }

    /// <summary>A new Galaxy S24 at Zoommer for 1,299 ₾ and 14 private ads of the same model at Yarmarka, 1,150 to 1,215 ₾ (middle 1,182.50 ₾).</summary>
    private async Task<long> ReadPhoneAsync()
    {
        var product = (await ReadAsync("zoommer.ge", new ShopDraft("s24", "Samsung Galaxy S24 128GB Black", 1_299)
        {
            ShopCode = "zoommer.ge", KindCode = "phones", Brand = "Samsung", Stock = ShopStock.InStock, Url = "https://zoommer.ge/s24",
        })).Single();
        await ReadAsync("yarmarka.ge", [.. Enumerable.Range(0, 14).Select(i => new ShopDraft($"ad{i}", "Samsung Galaxy S24 128GB", 1_150 + 5 * i)
        {
            ShopCode = "yarmarka.ge", KindCode = "phones", Brand = "Samsung", Condition = ShopCondition.Ad, Url = $"https://yarmarka.ge/ad{i}",
        })]);
        return product;
    }

    private static Listing Ad(string source, string id, string categoryCode, DateTimeOffset seen) => new()
    {
        SourceCode = source, ExternalId = id, Url = $"https://example.test/{source}/{id}", Title = "Phone", Category = Categories.Electronics, CategoryCode = categoryCode,
        PriceGel = 1_000, Price = 1_000, Currency = "GEL", FirstSeen = seen, LastSeen = seen,
    };

    /// <summary>Bought for 1,050 ₾, 40 ₾ of costs, a fee of 5%: break-even 1,147.37 ₾.</summary>
    private FlipInputDto Purchase(long? product, bool planned = false) =>
        new(null, "My Galaxy S24", Categories.Electronics, 1_050, Today.AddDays(-1), "Zoommer", [new() { Name = "Transport", AmountGel = 40 }], null, null, null, null, product, 1,
            Planned: planned, SellingFeePct: 5);

    private static SellFactsDto Facts(SellCondition condition, string? note = null) =>
        new(condition, true, SellWarranty.Shop, "2027-05", ["charger", "cable", "case"], SellCity.Tbilisi, true, true, note);

    [Fact]
    public async Task A_phone_gets_a_range_the_ad_text_and_the_sites()
    {
        var product = await ReadPhoneAsync();
        var now = _app.Clock.GetUtcNow();
        await _app.SaveAsync(
            Ad(SourceCodes.Gancxadebebi, "g1", "phones", now.AddDays(-3)), Ad(SourceCodes.Gancxadebebi, "g2", "phones", now.AddDays(-1)),
            Ad(SourceCodes.Gancxadebebi, "g3", "tablets", now.AddDays(-2)), Ad(SourceCodes.SsGe, "s1", "phones", now.AddDays(-9)),
            Ad(SourceCodes.Gancxadebebi, "g4", "laptops", now));
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.SsGe).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, now));
        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(product), HttpStatusCode.Created);

        var sell = await _app.GetAsync<SellDto>($"/flips/{flip.Id}/sell");
        Assert.Equal((SellCondition.NewSealed, false, (string?)null), (sell.Facts.Condition, sell.Facts.Georgian, sell.Text.Ka));
        var price = sell.Price;
        Assert.Equal((1_147.37m, 1_148m, 1_299m, 1_299m, SellBasis.Shop, false), (price.BreakEven, price.Bottom, price.Top, price.Start, price.Basis, price.Below));
        // The shop and the used price are those of My purchases: the same rules and the same numbers.
        var mine = Assert.Single((await _app.GetAsync<FlipsDto>("/flips")).Items);
        Assert.Equal((mine.ShopNow!.ShopName, mine.ShopNow.Price, true, now), (price.Shop!.ShopName, price.Shop.Price, price.Shop.Current, price.Shop.SeenAt));
        Assert.Equal((SecondHandState.Known, 14), (price.Used!.State, price.Used.Count));
        Assert.Equal(mine.AskGel, price.Used.Middle);
        Assert.Equal((Today, Today), (price.UsedFrom, price.UsedTo));
        Assert.Equal("Samsung Galaxy S24, 128 GB, new, sealed", sell.Text.En.Split('\n')[0]);
        Assert.Equal(("Samsung Galaxy S24, 128 GB", "Phones and tablets", 1, 1_299m), (sell.Name, sell.Place, sell.PiecesLeft, sell.Text.Price));
        Assert.Equal(["charger", "cable", "case", "earphones", "papers", "other"], sell.IncludedChoices);

        // Ads of the branch "Phones and tablets": gancxadebebi first; sites we cannot read last (ss.ge blocks us; mymarket, named by the tree, is off here).
        Assert.Equal([(SourceCodes.Gancxadebebi, 3, true), (SourceCodes.SsGe, 1, false), (SourceCodes.MyMarket, 0, false)],
            sell.Sites.Select(s => (s.Code, s.Ads, s.CanRead)));
        Assert.Equal((now.AddDays(-1), (DateTimeOffset?)null), (sell.Sites[0].LastSeen, sell.Sites[2].LastSeen));
        Assert.StartsWith("https://", sell.Sites[0].Url);

        // Nothing was written by asking.
        await using (var db = _app.Db())
            Assert.Null((await db.Flips.SingleAsync()).SellFacts);

        var used = await _app.SendAsync<SellDto>(Put, $"/flips/{flip.Id}/sell-facts", Facts(SellCondition.UsedLikeNew, "call 555 12 34 56 after six"));
        Assert.Equal((mine.AskGel, SellBasis.Used, mine.AskGel), (used.Price.Top, used.Price.Basis, used.Price.Start));
        Assert.True(used.Text.RemovedPhone);
        Assert.DoesNotContain("555", used.Text.En);
        Assert.EndsWith("call after six", used.Text.En);
        Assert.StartsWith("ტელეფონი Samsung Galaxy S24, 128 GB, მეორადი, როგორც ახალი", used.Text.Ka);
        Assert.Equal("call after six", used.Facts.Note);

        // The next visit starts where he left, and the number never reached the database.
        var again = await _app.GetAsync<SellDto>($"/flips/{flip.Id}/sell");
        Assert.Equal(used.Facts with { Included = [] }, again.Facts with { Included = [] });
        Assert.Equal(["charger", "cable", "case"], again.Facts.Included);
        Assert.False(again.Text.RemovedPhone);
        await using (var db = _app.Db())
            Assert.DoesNotContain("555", (await db.Flips.SingleAsync()).SellFacts);

        // 8 days later the shop price is shown with its age and used for nothing.
        _app.Clock.Advance(TimeSpan.FromDays(8));
        var late = (await _app.GetAsync<SellDto>($"/flips/{flip.Id}/sell")).Price;
        Assert.Equal((false, now), (late.Shop!.Current, late.Shop.SeenAt));
        Assert.NotEqual(SellBasis.Shop, late.Basis);
        Assert.NotEqual(1_299m, late.Top);
    }

    [Fact]
    public async Task A_purchase_without_a_product_has_only_its_break_even_and_the_sites_of_its_category()
    {
        await _app.SaveAsync(Ad(SourceCodes.Gancxadebebi, "g1", "computers", _app.Clock.GetUtcNow()));
        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(null) with { HopedPriceGel = 1_250 }, HttpStatusCode.Created);
        var sell = await _app.GetAsync<SellDto>($"/flips/{flip.Id}/sell");
        Assert.Equal((null, null, SellBasis.None, null, null), (sell.Price.Top, sell.Price.Start, sell.Price.Basis, sell.Price.Shop, sell.Price.Used));
        Assert.Equal((1_148m, 1_250m), (sell.Price.Bottom, sell.Text.Price));
        Assert.Equal(("My Galaxy S24", "Phones and electronics"), (sell.Name, sell.Place));
        Assert.Equal([SourceCodes.Gancxadebebi, SourceCodes.MyMarket], sell.Sites.Select(s => s.Code).Order());
        Assert.Equal(1, sell.Sites.Single(s => s.Code == SourceCodes.Gancxadebebi).Ads);
    }

    [Fact]
    public async Task A_car_starts_used_with_no_box_and_only_papers_and_other_things()
    {
        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(null) with { Title = "Toyota Prius 2015", Category = Categories.Cars, HopedPriceGel = 30_000 },
            HttpStatusCode.Created);
        var sell = await _app.GetAsync<SellDto>($"/flips/{flip.Id}/sell");
        Assert.Equal((SellCondition.UsedLikeNew, false, false), (sell.Facts.Condition, sell.Facts.WithBox, sell.Boxed));
        Assert.Equal(["papers", "other"], sell.IncludedChoices);
        Assert.Equal("Toyota Prius 2015, used, like new\nCondition: used, like new. No warranty.", string.Join('\n', sell.Text.En.Split('\n').Take(2)));

        // A phone keeps its box.
        var phone = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(null), HttpStatusCode.Created);
        var other = await _app.GetAsync<SellDto>($"/flips/{phone.Id}/sell");
        Assert.Equal((SellCondition.NewSealed, true, true), (other.Facts.Condition, other.Facts.WithBox, other.Boxed));
    }

    [Fact]
    public async Task What_cannot_be_asked_or_saved()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/flips/987654/sell")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/flips/987654/sell-facts", Facts(SellCondition.NewSealed))).StatusCode);
        var plan = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(null, planned: true), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict, (await _app.SendAsync(Get, $"/flips/{plan.Id}/sell")).StatusCode);

        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", Purchase(null), HttpStatusCode.Created);
        var path = $"/flips/{flip.Id}/sell-facts";
        Assert.Equal(["included"], await _app.RefusedAsync(Put, path, Facts(SellCondition.NewSealed) with { Included = ["phone number"] }));
        Assert.Equal(["warrantyUntil"], await _app.RefusedAsync(Put, path, Facts(SellCondition.NewSealed) with { WarrantyUntil = null }));
        Assert.Equal(["warrantyUntil"], await _app.RefusedAsync(Put, path, Facts(SellCondition.NewSealed) with { WarrantyUntil = "2020-01" }));
        Assert.Equal(["note"], await _app.RefusedAsync(Put, path, Facts(SellCondition.NewSealed, new string('a', 201))));
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(Put, path, new { condition = "broken", withBox = true, warranty = "none", included = Array.Empty<string>(), city = "tbilisi" })).StatusCode);
        await using (var db = _app.Db())
            Assert.Null((await db.Flips.SingleAsync(f => f.Id == flip.Id)).SellFacts);

        // Without a warranty its month is not kept.
        var saved = await _app.SendAsync<SellDto>(Put, path, Facts(SellCondition.NewSealed) with { Warranty = SellWarranty.None, Included = ["case", "case"] });
        Assert.Null(saved.Facts.WarrantyUntil);
        Assert.Equal(["case"], saved.Facts.Included);

        // All sold: nothing to sell.
        await _app.SendAsync<FlipDto>(Post, $"/flips/{flip.Id}/sales", new FlipSaleInputDto(Today, 1, 1_200, null));
        Assert.Equal(HttpStatusCode.Conflict, (await _app.SendAsync(Get, $"/flips/{flip.Id}/sell")).StatusCode);
    }
}
