using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>"Save this page" for a shop (docs/TECHNICAL_SHOPS.md, section 11.2). The bodies are those that the extension sends.</summary>
public class ShopPageImportTests : IAsyncLifetime
{
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static ShopPageInputDto Body(string name) =>
        JsonSerializer.Deserialize<ShopPageInputDto>(PageImportBodies.Text(name), JsonDefaults.Api)!;

    private async Task<(HttpStatusCode Status, string Text)> SendAsync(object body, string? origin = "chrome-extension://" + LocalOnly.ExtensionId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/page-imports/shop") { Content = new StringContent(JsonSerializer.Serialize(body, JsonDefaults.Api), Encoding.UTF8, "application/json") };
        if (origin is not null)
            request.Headers.Add("Origin", origin);
        var response = await _app.CreateClient().SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<ShopPageDto> SaveAsync(ShopPageInputDto body)
    {
        var (status, text) = await SendAsync(body);
        Assert.True(status == HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<ShopPageDto>(text, JsonDefaults.Api)!;
    }

    /// <summary>The code of the refusal.</summary>
    private async Task<string> RefusedAsync(ShopPageInputDto body)
    {
        var (status, text) = await SendAsync(body);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        return JsonNode.Parse(text)!["code"]!.ToString();
    }

    private async Task<int> StoredAsync()
    {
        await using var db = _app.Db();
        return await db.ShopItems.CountAsync() + await db.ShopProducts.CountAsync() + await db.Shops.CountAsync(s => s.RulesSeenAt != null || s.Url == "https://icrshop.ge");
    }

    [Fact]
    public async Task A_look_stores_nothing_and_the_save_stores_what_it_showed()
    {
        var look = await SaveAsync(Body("shop-icr"));
        Assert.Equal((false, "icrshop.ge", true, false, "Bata ჩანთა", "Bata", 99m, PriceFor.Piece, "bags", null),
            (look.Stored, look.ShopName, look.NewShop, look.PrivateUse, look.Title, look.Brand, look.Price, look.PriceFor, look.KindCode, look.ProductId));
        Assert.Equal(0, await StoredAsync());

        var answers = Body("shop-icr") with { Store = true, KindCode = "bags", PriceFor = PriceFor.Piece };
        Assert.Equal("rulesNotSeen", await RefusedAsync(answers));
        Assert.Equal("notAnswered", await RefusedAsync(answers with { RulesSeen = true, KindCode = null }));
        Assert.Equal("notAnswered", await RefusedAsync(answers with { RulesSeen = true, PriceFor = null }));
        Assert.Equal(0, await StoredAsync());

        var saved = await SaveAsync(answers with { RulesSeen = true });
        Assert.Equal(look with { Stored = true, ProductId = saved.ProductId }, saved);
        var product = await _app.GetAsync<ShopProductDto>($"/shops/products/{saved.ProductId}");
        Assert.Equal((99m, ShopPlace.Saved, new DateOnly(2026, 12, 2), "icrshop.ge"),
            (product.Cheapest!.Price, product.Cheapest.Place, product.Cheapest.SavedOn!.Value, product.Cheapest.ShopName));
        await using var db = _app.Db();
        Assert.NotNull((await db.Shops.SingleAsync(s => s.Code == "icrshop.ge")).RulesSeenAt);

        // The same page again is the same thing, and its shop is known now.
        var again = await SaveAsync(answers with { Url = answers.Url + "?utm_source=x&fbclid=1#sizes" });
        Assert.Equal((saved.ProductId, false), (again.ProductId, again.NewShop));
        Assert.Equal(1, await db.ShopItems.CountAsync());
    }

    [Fact]
    public async Task What_is_saved_can_be_followed_at_once()
    {
        var body = Body("shop-icr") with { KindCode = "bags", PriceFor = PriceFor.Piece, RulesSeen = true, Track = true };
        await SaveAsync(body); // only a look
        Assert.Empty(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));
        var saved = await SaveAsync(body with { Store = true });
        await SaveAsync(body with { Store = true });
        var target = Assert.Single(await _app.GetAsync<ShopTargetDto[]>("/shops/targets"));
        Assert.Equal((saved.ProductId, 99m, true, null), (target.ProductId, target.StartPrice!.Value, target.AnyFall, target.Amount));
    }

    /// <summary>The wrong kind, or a price of another size: it must not judge the other prices for ever.</summary>
    [Fact]
    public async Task A_saved_price_can_be_deleted()
    {
        var body = Body("shop-icr") with { Store = true, KindCode = "bags", PriceFor = PriceFor.Piece, RulesSeen = true };
        var id = (await SaveAsync(body)).ProductId!.Value;
        var saved = (await _app.GetAsync<ShopProductDto>($"/shops/products/{id}")).Prices.Single();
        var typed = await _app.SendAsync<ShopTypedDto>(HttpMethod.Post, "/shops/typed",
            new ShopTypedInputDto(id, null, null, null, null, null, null, 150, PriceFor.Piece, null, "Bazari", new(2026, 12, 2), null, null));
        Assert.Equal(ShopVerdict.CheaperElsewhere, typed.Product.Prices.Single(p => p.ItemId == typed.TypedItemId).Verdict);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, "/shops/typed/" + saved.ItemId)).StatusCode);
        var left = (await _app.GetAsync<ShopProductDto>($"/shops/products/{id}")).Prices.Single();
        Assert.Equal((typed.TypedItemId, ShopVerdict.TooEarly), (left.ItemId, left.Verdict));

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, "/shops/typed/" + left.ItemId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(HttpMethod.Get, $"/shops/products/{id}")).StatusCode);
        Assert.NotNull((await SaveAsync(body)).ProductId); // it can be saved again
    }

    [Fact]
    public async Task What_the_price_is_for_is_asked_for_building_goods()
    {
        var look = await SaveAsync(Body("shop-domino"));
        Assert.Equal((null, "Domino", false, 40m), (look.PriceFor, look.ShopName, look.NewShop, look.Price));
        var saved = await SaveAsync(Body("shop-domino") with { Store = true, KindCode = look.KindCode, PriceFor = PriceFor.M2 });
        await using var db = _app.Db();
        var item = await db.ShopItems.SingleAsync();
        Assert.Equal((ShopItem.Saved, PriceFor.M2, "domino", "https://www.domino.com.ge/products/floor-coverings/laminate-flooring/laminate/kaindl-uptown/"),
            (item.ReadOn, item.PriceFor, item.ShopCode, item.Url));
        Assert.Equal(item.ProductId, saved.ProductId);
    }

    [Theory]
    [InlineData("ყველი იმერული", null)]
    [InlineData("ყველი იმერული 400 გრ", PriceFor.Piece)]
    [InlineData("იმერული", null)] // nobody knows what it is
    public async Task What_the_price_is_for_is_asked_for_goods_that_can_be_sold_by_weight(string title, PriceFor? expected)
    {
        var body = Body("shop-icr");
        var look = await SaveAsync(body with { Meta = new Dictionary<string, string>(body.Meta) { ["og:title"] = title } });
        Assert.Equal(expected, look.PriceFor);
    }

    [Theory]
    [InlineData("https://extra.ge/product/1", "forbidden")]
    [InlineData("https://www.kiabi.ge/x", "forbidden")]
    [InlineData("https://superstore.ge/x", "refused")]
    [InlineData("https://shop.aversi.ge/x", "refused")]
    [InlineData("https://www.myauto.ge/x", "secondHand")]
    public async Task Sites_that_do_not_want_it_are_refused_by_the_app_too(string url, string problem)
    {
        Assert.Equal(problem, await RefusedAsync(Body("shop-icr") with { Url = url }));
        Assert.Equal(0, await StoredAsync());
    }

    [Fact]
    public async Task For_your_own_shopping_only_stays_with_the_shop()
    {
        var body = Body("shop-icr") with { Url = "https://www.lcwaikiki.ge/x-o-1", Store = true, KindCode = "bags", PriceFor = PriceFor.Piece, RulesSeen = true };
        Assert.True((await SaveAsync(body)).PrivateUse);
        await using var db = _app.Db();
        Assert.True((await db.Shops.SingleAsync(s => s.Code == "lcwaikiki.ge")).PrivateUse);
    }

    [Fact]
    public async Task Only_the_extension_may_send_and_nothing_is_trusted()
    {
        var body = Body("shop-icr");
        foreach (var origin in new[] { null, "http://127.0.0.1:5080", "https://icrshop.ge" })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(body, origin)).Status);
        async Task<string> FieldAsync(object wrong) => JsonNode.Parse((await SendAsync(wrong)).Text)!["errors"]!.AsObject().First().Key;
        foreach (var url in new[] { "http://icrshop.ge/x", "https://127.0.0.1/x", "https://localhost/x", "file:///c:/x" })
            Assert.Equal("url", await FieldAsync(body with { Url = url }));
        Assert.Equal("kindCode", await FieldAsync(body with { KindCode = "starships" }));
        Assert.Equal("shown", await FieldAsync(body with { Shown = [new(-1, false, false, 20)] }));
        Assert.Equal("meta", await FieldAsync(body with { Meta = new Dictionary<string, string> { ["og:title"] = new('a', 301) } }));
        Assert.Equal("items", await FieldAsync(body with { Items = [new JsonObject { ["name"] = new string('a', 301) }] }));
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(new { url = body.Url })).Status);
        Assert.Equal(0, await StoredAsync());
    }

    [Fact]
    public async Task Names_and_numbers_of_people_have_no_way_in()
    {
        var item = new JsonObject
        {
            ["@type"] = "Product", ["name"] = "Bag 599 12 34 56", ["description"] = "Call Somebody", ["image"] = "https://a.example/x.jpg",
            ["review"] = new JsonObject { ["author"] = "Somebody" }, ["offers"] = new JsonObject { ["price"] = 5, ["seller"] = new JsonObject { ["name"] = "Somebody" } },
        };
        await SaveAsync(Body("shop-icr") with { Items = [item], Shown = [new(5, false, false, 20)], Store = true, KindCode = "bags", PriceFor = PriceFor.Piece, RulesSeen = true });
        await using var db = _app.Db();
        var row = await db.Database.SqlQueryRaw<string>("select row_to_json(i)::text || row_to_json(p)::text || row_to_json(s)::text as \"Value\" from shop_items i join shop_products p on p.id = i.product_id join shops s on s.code = i.shop_code").SingleAsync();
        foreach (var word in new[] { "Somebody", "599", "a.example", "Call" })
            Assert.DoesNotContain(word, row, StringComparison.OrdinalIgnoreCase);
    }
}
