using System.Net;
using GeDeals.Core.Abroad;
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
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>
/// Dashboards, USA vs Georgia (docs/PLAN_0.12.md, section 12): every Georgian product with a paired eBay offer, in eBay's order, its landed price for the
/// chosen use against the cheapest current Georgian shop. US prices are made up and stored as a reader stores them; no request goes out.
/// </summary>
public class DashboardUsaTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly string LegoBarcode = ShopData.RealBarcode(19425340123);

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate market_pairs, flips, shop_products restart identity cascade");
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        settings.Shops = settings.Shops with { Niches = new NicheChoices() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<long> ReadAsync(string shop, string id, string title, decimal price, string? barcode = null, string? brand = null, string? code = null, string? kind = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var draft = new ShopDraft(id, title, price) { ShopCode = shop, Barcode = barcode, Brand = brand, MakerCode = code, KindCode = kind, Stock = ShopStock.InStock, Url = $"https://{shop}/{id}" };
        var stored = await new ShopIngestor(db).ApplyAsync(shop, null, [draft], factory.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return await db.ShopItems.Where(i => i.ShopCode == shop && i.ExternalId == id).Select(i => i.ProductId).SingleAsync();
    }

    private async Task<AbroadOffer> OfferAsync(string source, string id, string title, decimal price, string kind, decimal kg, int? rank = null, string? gtin = null)
    {
        var now = factory.Clock.GetUtcNow();
        var device = ShopModels.Of(kind, null, title)?.Key;
        var info = AbroadCatalog.Find(source)!;
        var offer = new AbroadOffer
        {
            SourceCode = source, ExternalId = id, Market = MarketCodes.Usa, Title = title, Condition = AbroadCondition.New, Price = price, Currency = "USD", Shipping = 0,
            Url = $"https://example.com/{source}/{id}", KindCode = kind, DeviceKey = device, Gtin13 = gtin,
            UsKey = gtin is not null ? "gtin:" + gtin : device is not null ? "device:" + device : $"{source}:{id}", WeightKg = kg, SourceRank = rank,
            ReadAt = now, ShowUntil = now.AddHours(info.ShownHours), DeleteAt = now.AddHours(info.KeptHours),
        };
        await factory.SaveAsync(offer);
        return offer;
    }

    private async Task SameAsync(long product, string usKey) =>
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(HttpMethod.Post, "/abroad/same/join", new AbroadPairInputDto(product, usKey))).StatusCode);

    // These are of eBay: US shops are the default source since 0.14 (docs/PLAN_0.14.md, section 7.5).
    private Task<DashboardUsaDto> BoardAsync(string query = "") => factory.GetAsync<DashboardUsaDto>("/dashboards/usa" + (query == "" ? "?" : query + "&") + "source=ebay-us");

    /// <summary>The phone of PLAN_0.11.md (629 $, 2,899 ₾ in Georgia), second in eBay's order; the LEGO set (49.99 $, 179 ₾ at Brickline), first.</summary>
    private async Task<(long Phone, long Lego)> TwoAsync()
    {
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2899);
        var offer = await OfferAsync(Ebay, "p1", "Apple iPhone 15 128GB Unlocked", 629, "phones", 0.5m, rank: 2);
        await SameAsync(phone, offer.UsKey);
        var lego = await ReadAsync("brickline.ge", "lego-43240", "LEGO Disney Maleficent's Dragon Form 43240", 179, LegoBarcode, "LEGO", "43240");
        await OfferAsync(Ebay, "e1", "LEGO 43240 Maleficent's Dragon Form NEW SEALED", 49.99m, "construction-sets", 1, rank: 1);
        await SameAsync(lego, "ebay-us:e1");
        return (phone, lego);
    }

    [Fact]
    public async Task Rows_are_in_eBays_order_with_the_difference_to_the_cheapest_Georgian_shop()
    {
        var (phone, lego) = await TwoAsync();

        var board = await BoardAsync();
        Assert.True(board.MarketOn);
        Assert.Equal(LandedUse.Resell, board.Use);
        Assert.Equal(new DateOnly(2026, 12, 1), board.RateDay);
        // eBay's order (rank 1 before rank 2), never the biggest difference first.
        Assert.Equal([lego, phone], board.Rows.Select(r => r.ProductId));
        var row = board.Rows[1];
        Assert.Equal((2006.29m, 2899m, "skhivistore.ge", -892.71m, -30.8m), (row.Landed!.TotalGel, row.Georgia!.Price, row.Georgia.ShopCode, row.DifferenceGel, row.DifferencePct));
        Assert.Equal((LandedUse.Resell, PairWay.Said, 1), (row.Landed.Use, row.Way, row.Shops));
        Assert.Equal("https://example.com/ebay-us/p1", row.Offer.Url);
        var set = board.Rows[0];
        Assert.Equal(set.Landed!.TotalGel - 179m, set.DifferenceGel);
        Assert.True(set.DifferenceGel > 0);
        Assert.Equal(new UsaCountsDto(2, 1, 1, 0, 0, 0), board.Counts);
        Assert.Equal((2, 1, 2), (board.Total, board.Page, board.Compared));
    }

    [Fact]
    public async Task For_your_own_use_the_landed_price_is_the_one_of_own_use()
    {
        var (phone, _) = await TwoAsync();
        var row = (await BoardAsync("?use=own")).Rows.Single(r => r.ProductId == phone);
        Assert.Equal(LandedUse.Own, row.Landed!.Use);
        Assert.Equal(row.Offer.LandedOwnGel, row.Landed.TotalGel);
        Assert.Equal(row.Landed.TotalGel - 2899m, row.DifferenceGel);
    }

    [Fact]
    public async Task The_kind_choice_keeps_its_kind_and_the_kinds_list_counts_every_kind()
    {
        var (phone, _) = await TwoAsync();
        var board = await BoardAsync("?kind=phones");
        Assert.Equal([phone], board.Rows.Select(r => r.ProductId));
        Assert.Equal("phones", board.Kind);
        Assert.Equal(new UsaCountsDto(1, 1, 0, 0, 0, 0), board.Counts);
        Assert.Equal([("construction-sets", 1), ("phones", 1)], board.Kinds.Select(k => (k.Code, k.Count)).Order());
    }

    [Fact]
    public async Task A_Best_Buy_offer_is_never_a_row()
    {
        var tv = await ReadAsync("alta", "tv", "Samsung Crystal UHD TV 55\" UE55CU7100", 2400, ShopData.RealBarcode(88772917421), kind: "tvs");
        await OfferAsync(BestBuy, "b1", "Samsung - 55\" Class CU7100 Crystal UHD", 300, "tvs", 15, gtin: ShopData.RealBarcode(88772917421));
        Assert.Equal(PairWay.Barcode, Assert.Single((await factory.GetAsync<AbroadBlockDto>($"/abroad/products/{tv}")).Parts.SelectMany(p => p.Lines)).Way);
        var board = await BoardAsync();
        Assert.Empty(board.Rows);
        Assert.Equal(0, board.Counts.Paired);
    }

    [Fact]
    public async Task Without_a_current_Georgian_price_the_row_stays_and_has_no_difference()
    {
        var (phone, _) = await TwoAsync();
        await using (var db = factory.Db())
            await db.ShopItems.Where(i => i.ProductId == phone).ExecuteUpdateAsync(x => x.SetProperty(i => i.SeenOn, TbilisiTime.Today(factory.Clock).AddDays(-8)));
        var board = await BoardAsync("?kind=phones");
        var row = Assert.Single(board.Rows);
        Assert.Equal(((ShopPriceDto?)null, (decimal?)null), (row.Georgia, row.DifferenceGel));
        Assert.NotEmpty(row.Name);
        Assert.Equal(new UsaCountsDto(1, 0, 0, 0, 0, 1), board.Counts);
    }

    [Fact]
    public async Task With_the_USA_off_nothing_is_compared_and_eBay_says_how_its_key_stands()
    {
        await TwoAsync();
        var on = await BoardAsync();
        Assert.Equal((false, false, KeyWait.Rules), (on.Ebay.On, on.Ebay.Key.Set, on.Ebay.Key.Waits));

        await ResetAsync(factory, MarketCodes.Georgia);
        var off = await BoardAsync();
        Assert.Equal((false, 0, 0, KeyWait.MarketOff), (off.MarketOn, off.Rows.Count, off.Compared, off.Ebay.Key.Waits));
        Assert.Empty(off.Kinds);
    }

    [Fact]
    public async Task A_page_past_the_end_has_no_row_but_keeps_the_total_and_the_tiles()
    {
        await TwoAsync();
        var board = await BoardAsync("?page=2");
        Assert.Empty(board.Rows);
        Assert.Equal((2, 2, 10), (board.Total, board.Page, board.PageSize));
        Assert.Equal(new UsaCountsDto(2, 1, 1, 0, 0, 0), board.Counts);
    }

    [Fact]
    public async Task A_product_with_several_offers_is_one_row_with_the_first_in_eBays_order_not_the_cheapest()
    {
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2899);
        // Stored first and cheaper, but later in eBay's order.
        await OfferAsync(Ebay, "p9", "Apple iPhone 15 128GB Unlocked", 500, "phones", 0.5m, rank: 9);
        var offer = await OfferAsync(Ebay, "p2", "Apple iPhone 15 128GB Unlocked", 629, "phones", 0.5m, rank: 2);
        await SameAsync(phone, offer.UsKey);
        var board = await BoardAsync();
        var row = Assert.Single(board.Rows);
        Assert.Equal((phone, "https://example.com/ebay-us/p2"), (row.ProductId, row.Offer.Url));
        Assert.Equal((1, 2), (board.Total, board.Compared));
    }

    [Fact]
    public async Task A_wrong_choice_is_refused_with_its_field()
    {
        foreach (var (query, field) in new[] { ("?use=gift", "use"), ("?kind=no-such-kind", "kind"), ("?page=0", "page") })
        {
            var answer = await factory.SendAsync(HttpMethod.Get, "/dashboards/usa" + query);
            Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
            Assert.Contains($"\"{field}\"", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }
}
