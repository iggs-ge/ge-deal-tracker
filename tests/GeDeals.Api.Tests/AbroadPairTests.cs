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
/// US prices next to Georgian ones (docs/PLAN_0.11.md, section 7.5): pairs by codes of a shop, "Same in the USA?", the blocks of the product page and of
/// search, and that no Georgian line changes. Offers are stored as a reader would store them; no request goes out.
/// </summary>
public class AbroadPairTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post;
    private static readonly string LegoBarcode = ShopData.RealBarcode(19425340123);

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate market_pairs, shop_products restart identity cascade");
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<long> ReadAsync(string shop, string id, string title, decimal price, string? barcode = null, string? brand = null, string? code = null, string? kind = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var draft = new ShopDraft(id, title, price)
            { ShopCode = shop, Barcode = barcode, Brand = brand, MakerCode = code, KindCode = kind, Stock = ShopStock.InStock, Url = $"https://{shop}/{id}" };
        var stored = await new ShopIngestor(db).ApplyAsync(shop, null, [draft], factory.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return await db.ShopItems.Where(i => i.ShopCode == shop && i.ExternalId == id).Select(i => i.ProductId).SingleAsync();
    }

    private Task<long> LegoAsync(string shop = "brickline.ge", decimal price = 299) =>
        ReadAsync(shop, "lego-43240", "LEGO Disney Maleficent's Dragon Form 43240", price, LegoBarcode, "LEGO", "43240");

    /// <summary>An offer as the reader keeps it: read now, shown and deleted by its source's hours, 1 kg so that it has a landed price.</summary>
    private async Task<AbroadOffer> OfferAsync(string source, string id, string title, decimal price, string? kind, string? gtin = null, string? maker = null, int? rank = null,
        int? search = null, AbroadCondition condition = AbroadCondition.New)
    {
        var now = factory.Clock.GetUtcNow();
        var device = kind is null ? null : ShopModels.Of(kind, null, title)?.Key;
        var info = AbroadCatalog.Find(source)!;
        var offer = new AbroadOffer
        {
            SourceCode = source, ExternalId = id, Market = MarketCodes.Usa, Title = title, Condition = condition, Price = price, Currency = "USD", Shipping = 0,
            Url = $"https://example.com/{source}/{id}", KindCode = kind, DeviceKey = device, Gtin13 = gtin, MakerKey = maker,
            UsKey = gtin is not null ? "gtin:" + gtin : device is not null ? "device:" + device : $"{source}:{id}", WeightKg = 1, SearchId = search, SourceRank = rank,
            ReadAt = now, ShowUntil = now.AddHours(info.ShownHours), DeleteAt = now.AddHours(info.KeptHours),
        };
        await factory.SaveAsync(offer);
        return offer;
    }

    private async Task<int> LookAsync(long product)
    {
        var search = new AbroadSearch { Market = MarketCodes.Usa, ProductId = product, MadeBy = SearchMadeBy.Product, CreatedAt = factory.Clock.GetUtcNow() };
        await factory.SaveAsync(search);
        return search.Id;
    }

    private Task<AbroadBlockDto> BlockAsync(long product) => factory.GetAsync<AbroadBlockDto>($"/abroad/products/{product}");

    private static List<AbroadLineDto> Lines(AbroadBlockDto block, string source) => [.. block.Parts.Where(p => p.Source == source).SelectMany(p => p.Lines)];

    private Task<AbroadPairsDto> SameAsync() => factory.GetAsync<AbroadPairsDto>("/abroad/same");

    // ---- 1: barcodes ----

    [Fact]
    public async Task A_UPC_of_Best_Buy_pairs_with_the_Georgian_barcode_by_itself()
    {
        var lego = await LegoAsync();
        var juice = await ReadAsync("2nabiji", "juice", "Juice Natakhtari 1 l", 4, ShopData.RealBarcode(460069950657));
        var juiceBarcode = ShopData.RealBarcode(460069950657);
        await OfferAsync(BestBuy, "6500001", "LEGO - Disney Maleficent's Dragon Form 43240", 47.99m, "construction-sets", gtin: LegoBarcode);
        await OfferAsync(BestBuy, "6500002", "Natakhtari juice", 3, null, gtin: "0" + juiceBarcode[1..]);

        var block = await BlockAsync(lego);
        Assert.Equal((true, AbroadBlockState.Offers, 1), (block.MarketOn, block.State, block.Total));
        var line = Assert.Single(Lines(block, BestBuy));
        Assert.Equal((PairWay.Barcode, $"By Best Buy's barcode {LegoBarcode}", "Data from Best Buy"), (line.Way, line.Why, line.Offer.Attribution));
        Assert.NotNull(line.Offer.LandedResellGel);

        // 4600699506577 is no UPC: Best Buy's 0600699506577 is another code.
        Assert.Equal((AbroadBlockState.NotLookedFor, 0), (await BlockAsync(juice)) is var other ? (other.State, other.Total) : default);
        Assert.Empty((await SameAsync()).Lines); // Best Buy is never proposed: its copy is for display only
    }

    // ---- 2: LEGO set numbers ----

    [Fact]
    public async Task A_LEGO_set_pairs_by_maker_code_and_eBay_titles_with_its_number_are_proposed()
    {
        var lego = await LegoAsync();
        await OfferAsync(BestBuy, "6500003", "LEGO - Maleficent's Dragon Form", 47.99m, "construction-sets", maker: "lego:43240");
        await OfferAsync(Ebay, "e1", "LEGO 43240 Maleficent's Dragon Form NEW SEALED", 54.99m, "construction-sets", rank: 1);
        await OfferAsync(Ebay, "e2", "LEGO 43240 minifigure only", 9.99m, "construction-sets", rank: 2);
        await OfferAsync(Ebay, "e3", "Compatible with LEGO 43240 light kit", 19.99m, "construction-sets", rank: 3);

        var block = await BlockAsync(lego);
        Assert.Equal(PairWay.MakerCode, Assert.Single(Lines(block, BestBuy)).Way);
        var proposed = Assert.Single(Lines(block, Ebay));
        Assert.Equal((PairWay.Proposed, PairReason.LegoSet, "Same LEGO set number 43240", "ebay-us:e1"), (proposed.Way, proposed.Reason, proposed.Why, proposed.UsKey));

        var pair = Assert.Single((await SameAsync()).Lines);
        Assert.Equal((lego, "e1", PairReason.LegoSet, false), (pair.Product.ProductId, Assert.IsType<AbroadOfferDto>(pair.Offer).Url.Split('/')[^1], pair.Reason, pair.WholeModel));
        Assert.Equal(("Brickline", 299m), (pair.Product.Shops[0].ShopName, pair.Product.Shops[0].Price));
    }

    // ---- 3: models ----

    [Fact]
    public async Task Same_for_a_model_pairs_new_offers_of_that_model_later_but_no_refurbished_one()
    {
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2400);
        await OfferAsync(Ebay, "p1", "Apple iPhone 15 128GB Unlocked", 629, "phones", rank: 1);

        var pair = Assert.Single((await SameAsync()).Lines);
        Assert.Equal((PairReason.Model, "Apple iPhone 15, 128 GB", true), (pair.Reason, pair.Model, pair.WholeModel));
        Assert.StartsWith("device:apple|phones|", pair.UsKey);
        Assert.Contains(pair.Notes, n => n.Contains("eSIM", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(phone, pair.UsKey))).StatusCode);
        Assert.Empty((await SameAsync()).Lines);
        Assert.Equal(PairWay.Said, Assert.Single(Lines(await BlockAsync(phone), Ebay)).Way);

        // The next day: that offer may not be shown any more; a new one of the same model is paired without a question, a refurbished one is not.
        factory.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2400);
        await OfferAsync(Ebay, "p2", "Apple iPhone 15 128GB Black", 615, "phones", rank: 1);
        await OfferAsync(Ebay, "p3", "Apple iPhone 15 128GB Refurbished", 480, "phones", rank: 2);
        var line = Assert.Single(Lines(await BlockAsync(phone), Ebay));
        Assert.Equal((PairWay.Said, PairReason.Model, "https://example.com/ebay-us/p2"), (line.Way, line.Reason, line.Offer.Url));
        Assert.NotNull(line.SaidAt);
        Assert.Empty((await SameAsync()).Lines);
    }

    // ---- words ----

    [Fact]
    public async Task Words_propose_a_product_whose_brand_is_written_otherwise_and_Same_holds_for_that_offer_only()
    {
        // A shop writes "LiquiMoly"; eBay's title says "Liqui Moly". eBay found the offer by a barcode that no Georgian product has.
        var offer = await OfferAsync(Ebay, "w1", "Liqui Moly Top Tec 4200 5W-30 Longlife Diesel Synthetic 5L", 45, "engine-oil", gtin: "0673419999999", rank: 1);
        var landed = Assert.Single(Lines(await factory.GetAsync<AbroadBlockDto>("/abroad/finds?q=liqui"), Ebay)).Offer.LandedResellGel!.Value;
        var oil = await ReadAsync("2nabiji", "oil", "LiquiMoly Top Tec 4200 5W-30 Longlife Diesel Synthetic 5L", Math.Round(landed * 1.2m), brand: "LiquiMoly", kind: "engine-oil");
        await ReadAsync("2nabiji", "oil-4l", "LiquiMoly Top Tec 4200 5W-30 Longlife Diesel Synthetic 4L", Math.Round(landed * 1.2m), brand: "LiquiMoly", kind: "engine-oil"); // another size

        var pair = Assert.Single((await SameAsync()).Lines);
        Assert.Equal((oil, PairReason.Words, "ebay-us:w1", false), (pair.Product.ProductId, pair.Reason, pair.UsKey, pair.WholeModel));
        Assert.Equal("gtin:0673419999999", offer.UsKey);
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(oil, pair.UsKey))).StatusCode);
        Assert.Equal(PairWay.Said, Assert.Single(Lines(await BlockAsync(oil), Ebay)).Way);

        // Another listing of that barcode is not paired by the answer on words: it is proposed again.
        await OfferAsync(Ebay, "w2", "Liqui Moly Top Tec 4200 5W-30 Longlife Diesel Synthetic 5L", 46, "engine-oil", gtin: "0673419999999", rank: 2);
        Assert.Equal("ebay-us:w2", Assert.Single((await SameAsync()).Lines).UsKey);
    }

    // ---- no dollar rate ----

    [Fact]
    public async Task Without_a_dollar_rate_offers_are_shown_without_a_landed_price_and_nothing_is_proposed_by_words()
    {
        await using (var db = factory.Db())
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        var lego = await LegoAsync();
        await OfferAsync(BestBuy, "r1", "LEGO - Dragon", 90, "construction-sets", maker: "lego:43240");
        await OfferAsync(BestBuy, "r2", "LEGO - Dragon, other listing", 80, "construction-sets", maker: "lego:43240");
        await OfferAsync(Ebay, "r3", "LEGO Disney Maleficent's Dragon Form", 50, "construction-sets", rank: 1);

        var block = await BlockAsync(lego);
        Assert.Null(block.RateDay);
        Assert.Equal(["r1", "r2"], Lines(block, BestBuy).Select(l => l.Offer.Url.Split('/')[^1])); // no landed price to sort by: in their own order
        Assert.All(Lines(block, BestBuy), l => Assert.Null(l.Offer.LandedResellGel));
        Assert.Empty(Lines(block, Ebay)); // words compare landed prices: none without a rate
        Assert.Empty((await SameAsync()).Lines);
        Assert.Null((await factory.GetAsync<AbroadBlockDto>("/abroad/finds?q=dragon")).RateDay);

        await factory.SaveAsync(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        Assert.Equal(PairReason.Words, Assert.Single(Lines(await BlockAsync(lego), Ebay)).Reason);
    }

    // ---- 4: answers ----

    [Fact]
    public async Task Not_the_same_never_comes_back_and_skip_comes_back_after_7_days()
    {
        var lego = await LegoAsync();
        await OfferAsync(Ebay, "g1", "Maleficent dragon building set", 51, "construction-sets", gtin: LegoBarcode, rank: 1);
        var pair = Assert.Single((await SameAsync()).Lines);
        Assert.Equal((PairReason.Gtin, "gtin:" + LegoBarcode), (pair.Reason, pair.UsKey));
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/not", new AbroadPairInputDto(lego, pair.UsKey))).StatusCode);
        Assert.Empty((await SameAsync()).Lines);
        await OfferAsync(Ebay, "g2", "LEGO dragon 43240 set", 49, "construction-sets", gtin: LegoBarcode, rank: 2); // a new listing of the same barcode
        Assert.Empty((await SameAsync()).Lines);
        Assert.Empty(Lines(await BlockAsync(lego), Ebay));
        Assert.Equal("notAPair", await ConflictAsync(await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(lego, "ebay-us:nothing"))));

        var other = await ReadAsync("kubiki.ge", "lego-10497", "LEGO Galaxy Explorer 10497", 450, null, "LEGO", "10497");
        await OfferAsync(Ebay, "s1", "LEGO 10497 Galaxy Explorer", 99.99m, "construction-sets", rank: 3);
        var skip = Assert.Single((await SameAsync()).Lines);
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/skip", new AbroadPairInputDto(other, skip.UsKey))).StatusCode);
        Assert.Empty((await SameAsync()).Lines);
        factory.Clock.Advance(TimeSpan.FromDays(8));
        await ReadAsync("kubiki.ge", "lego-10497", "LEGO Galaxy Explorer 10497", 450, null, "LEGO", "10497");
        await OfferAsync(Ebay, "s1", "LEGO 10497 Galaxy Explorer", 99.99m, "construction-sets", rank: 1, search: await LookAsync(other));
        Assert.Equal(skip.UsKey, Assert.Single((await SameAsync()).Lines).UsKey);

        Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(Post, "/abroad/same/skip", new AbroadPairInputDto(999_999, skip.UsKey))).StatusCode);
        Assert.Equal(["usKey"], await factory.RefusedAsync(Post, "/abroad/same/not", new AbroadPairInputDto(other, " ")));
    }

    // ---- 5 and 6: Georgian lines do not change ----

    [Fact]
    public async Task Georgian_lines_verdicts_and_finds_are_the_same_with_US_offers()
    {
        var lego = await LegoAsync();
        await LegoAsync("kubiki.ge", 320);
        await LegoAsync("thetoyshop.ge", 340);
        await ResetAsync(factory, MarketCodes.Georgia);
        var client = factory.CreateClient();
        async Task<string[]> GeorgianAsync() =>
            [await client.GetStringAsync($"/api/shops/products/{lego}"), await client.GetStringAsync("/api/finds?q=lego%2043240"), await FindsRowAsync()];
        var before = await GeorgianAsync();
        var off = await factory.GetAsync<AbroadBlockDto>("/abroad/finds?q=lego%2043240");
        Assert.Equal((false, 0), (off.MarketOn, off.Parts.Count));
        Assert.False((await BlockAsync(lego)).MarketOn);

        await ResetAsync(factory);
        await OfferAsync(Ebay, "f1", "LEGO 43240 Maleficent's Dragon Form", 54.99m, "construction-sets", rank: 1, search: await LookAsync(lego));
        await OfferAsync(Ebay, "f2", "LEGO 76948 Gondor", 54.99m, "construction-sets", rank: 2);
        var on = await factory.GetAsync<AbroadBlockDto>("/abroad/finds?q=lego%2043240");
        Assert.Equal((true, 1, "LEGO 43240 Maleficent's Dragon Form"), (on.MarketOn, on.Total, Assert.Single(Lines(on, Ebay)).Offer.Title));
        Assert.Null(Lines(on, Ebay)[0].Way);
        var join = await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(lego, "ebay-us:f1"));
        Assert.Equal(HttpStatusCode.OK, join.StatusCode);
        Assert.Equal(PairWay.Said, Assert.Single(Lines(await BlockAsync(lego), Ebay)).Way);
        Assert.Equal(before, await GeorgianAsync());
    }

    /// <summary>The finds row of the product, field by field as the table has it.</summary>
    private async Task<string> FindsRowAsync()
    {
        await using var db = factory.Db();
        return string.Join('\n', await db.Database.SqlQueryRaw<string>("select row(f.*)::text as \"Value\" from finds f order by 1").ToListAsync());
    }

    // ---- 7: order ----

    [Fact]
    public async Task eBay_offers_keep_eBays_order_and_Best_Buy_offers_go_cheapest_landed_first()
    {
        var lego = await LegoAsync();
        var search = await LookAsync(lego);
        await OfferAsync(Ebay, "o1", "LEGO 43240 Dragon A", 100, "construction-sets", rank: 1, search: search);
        await OfferAsync(Ebay, "o2", "LEGO 43240 Dragon B", 60, "construction-sets", rank: 2, search: search);
        await OfferAsync(Ebay, "o3", "LEGO 43240 Dragon C", 80, "construction-sets", rank: 3, search: search);
        await OfferAsync(BestBuy, "b1", "LEGO - Dragon", 90, "construction-sets", maker: "lego:43240", search: search);
        await OfferAsync(BestBuy, "b2", "LEGO - Dragon, other listing", 80, "construction-sets", maker: "lego:43240", search: search);

        var block = await BlockAsync(lego);
        Assert.Equal([(BestBuy, false), (Ebay, true)], block.Parts.Select(p => (p.Source, p.InSourceOrder)));
        Assert.Equal(["o1", "o2", "o3"], Lines(block, Ebay).Select(l => l.Offer.Url.Split('/')[^1]));
        Assert.Equal(["b2", "b1"], Lines(block, BestBuy).Select(l => l.Offer.Url.Split('/')[^1]));
        var landed = Lines(block, Ebay).Select(l => l.Offer.LandedResellGel!.Value).ToList();
        Assert.True(landed[0] > landed[2] && landed[2] > landed[1], "eBay's order, not ours");
        Assert.Empty(block.Notes); // construction sets have no notes of US versions
    }

    // ---- the block's states ----

    [Fact]
    public async Task The_block_says_whether_the_product_was_looked_for()
    {
        var lego = await LegoAsync();
        Assert.Equal(AbroadBlockState.NotLookedFor, (await BlockAsync(lego)).State);
        await LookAsync(lego);
        var block = await BlockAsync(lego);
        Assert.Equal((AbroadBlockState.NothingNow, false, (DateTimeOffset?)null), (block.State, block.Readable, block.NextLookAt));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(HttpMethod.Get, "/abroad/products/999999")).StatusCode);
        Assert.Equal(["q"], await factory.RefusedAsync(HttpMethod.Get, "/abroad/finds?q=", new { }));
    }

    [Fact]
    public async Task Offers_that_the_products_own_search_found_but_that_are_not_paired_are_counted()
    {
        var lego = await LegoAsync();
        var search = await LookAsync(lego);
        await OfferAsync(Ebay, "u1", "LEGO 43240 minifigure only", 9.99m, "construction-sets", rank: 1, search: search);
        await OfferAsync(BestBuy, "u2", "LEGO - Castle 43241", 80, "construction-sets", maker: "lego:43241", search: search);
        await OfferAsync(Ebay, "u3", "LEGO 43241 Castle", 50, "construction-sets", rank: 2); // not found by its search
        var block = await BlockAsync(lego);
        Assert.Equal((AbroadBlockState.NothingNow, 0, 2), (block.State, block.Total, block.Unpaired));

        await OfferAsync(Ebay, "u4", "LEGO 43240 Maleficent's Dragon Form", 54.99m, "construction-sets", rank: 3, search: search);
        block = await BlockAsync(lego);
        Assert.Equal((AbroadBlockState.Offers, 1, 2), (block.State, block.Total, block.Unpaired));
    }
}
