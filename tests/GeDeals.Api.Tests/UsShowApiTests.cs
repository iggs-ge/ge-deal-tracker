using System.Net;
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
/// US shop prices on the screens (docs/PLAN_0.14.md, section 7.7): the part "US shops" of a product page, search, "Same in the USA?", From the USA and USA vs
/// Georgia. Items are stored as the US reader stores them; no request goes out. Nothing is paired without the owner's "Same".
/// </summary>
public class UsShowApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post;
    private const string ShopA = "bricks-a.com", ShopB = "bricks-b.com", Phones = "phones-us.com";

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate market_pairs, flips, shop_products, us_shops, us_items, us_prices restart identity cascade");
        await db.Database.ExecuteSqlRawAsync("delete from sources where reader = 'shopify-us' and (code like '%-us.com' or code like 'bricks-%')");
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings(), UsShops = settings.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting>() } };
        settings.Shops = settings.Shops with { Niches = new NicheChoices() };
        await db.SaveChangesAsync();
        foreach (var (code, name) in new[] { (ShopA, "Bricks A"), (ShopB, "Bricks B"), (Phones, "Phones US") })
            await db.Database.ExecuteSqlAsync($"""
                insert into sources (code, name, base_url, connector_level, enabled, min_seconds_between_requests, daily_page_limit, read_every_days, reader, market, offers_deleted)
                values ({code}, {name}, {"https://" + code}, 1, true, 15, 20, 7, 'shopify-us', 'US', 0);
                insert into us_shops (host, name, state, group_code, source_code, sells_used, off_by_owner, added_at, last_read_at, next_page, only_first_page, dns_check, check_tries)
                values ({code}, {name}, 'Ok', 'toys', {code}, false, false, now(), now(), 1, false, false, 0);
                """);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<long> ReadAsync(string shop, string id, string title, decimal price, string? brand = null, string? code = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var draft = new ShopDraft(id, title, price) { ShopCode = shop, Brand = brand, MakerCode = code, Stock = ShopStock.InStock, Url = $"https://{shop}/{id}" };
        var stored = await new ShopIngestor(db).ApplyAsync(shop, null, [draft], factory.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return await db.ShopItems.Where(i => i.ShopCode == shop && i.ExternalId == id).Select(i => i.ProductId).SingleAsync();
    }

    /// <summary>A Georgian LEGO set of 1,900 ₾, its maker code its set number.</summary>
    private Task<long> VenatorAsync() => ReadAsync("brickline.ge", "75367", "LEGO Star Wars Venator-Class Republic Attack Cruiser 75367", 1900, "LEGO", "75367");

    /// <summary>A page of a US shop as the reader stores it, at <paramref name="at"/> (now by default).</summary>
    private async Task UsAsync(string shop, DateTimeOffset? at, params UsDraft[] drafts)
    {
        await using var db = factory.Db();
        await new UsShopIngestor(db).ApplyAsync(shop, "https://" + shop, false, drafts, 2.5902m, [], at ?? factory.Clock.GetUtcNow(), default);
    }

    private static UsDraft Draft(string id, string title, decimal price, string? vendor = "LEGO", int? grams = 7300, bool inStock = true) =>
        new(id, title, "h-" + id, price, null, false, inStock, grams, null, vendor, null, []);

    private Task<UsShopBlockDto> BlockAsync(long product) => factory.GetAsync<UsShopBlockDto>($"/products/{product}/us-shops");

    private async Task SameAsync(long product, string key) =>
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(product, key))).StatusCode);

    // ---- the product page ----

    [Fact]
    public async Task A_product_shows_US_shop_proposals_by_LEGO_number_the_cheapest_landed_first_and_from_how_many_shops()
    {
        var venator = await VenatorAsync();
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m), Draft("2", "LED Light Kit for LEGO 75367 Venator", 89.99m, "Brickfans"));
        await UsAsync(ShopB, null, Draft("3", "LEGO 75367 Venator-Class Republic Attack Cruiser", 599.99m, grams: null), Draft("4", "LEGO 75367 Venator, pre-owned", 399));

        var block = await BlockAsync(venator);
        Assert.Equal((true, 2, 2, 3), (block.MarketOn, block.Total, block.Shops, block.ShopsKept));
        Assert.All(block.Lines, l => Assert.Equal((PairWay.Proposed, PairReason.LegoSet), (l.Way, l.Reason)));
        Assert.Equal(["Bricks B", "Bricks A"], block.Lines.Select(l => l.Offer.SourceName));
        Assert.True(block.Lines[0].Offer.LandedResellGel < block.Lines[1].Offer.LandedResellGel);
        // Every line has its price, its age and how its weight is known.
        Assert.Equal((599.99m, (int?)null), (block.Lines[0].Offer.PriceUsd, block.Lines[0].Offer.Shop!.Grams));
        Assert.Equal(7300, block.Lines[1].Offer.Shop!.Grams);
        Assert.All(block.Lines, l => Assert.Equal(factory.Clock.GetUtcNow(), l.Offer.SeenAt));
    }

    [Fact]
    public async Task A_LEGO_set_whose_US_title_names_a_year_first_is_still_proposed()
    {
        var calendar = await ReadAsync("brickline.ge", "75395", "LEGO Star Wars Advent Calendar 2024 75395", 150, "LEGO", "75395");
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Advent Calendar 2024 75395", 44.99m));

        var line = Assert.Single((await BlockAsync(calendar)).Lines);
        Assert.Equal((PairWay.Proposed, PairReason.LegoSet, ShopA), (line.Way, line.Reason, line.Offer.Source));
    }

    [Fact]
    public async Task The_shops_said_to_be_read_leave_out_those_stopped_switched_off_or_never_read()
    {
        await using (var db = factory.Db())
        {
            await db.Database.ExecuteSqlRawAsync("""
                insert into us_shops (host, name, state, group_code, sells_used, off_by_owner, added_at, last_read_at, next_page, only_first_page, dns_check, check_tries) values
                ('stopped-us.com', 'Stopped', 'Ok', 'toys', false, true, now(), now(), 1, false, false, 0),
                ('never-us.com', 'Never read', 'Ok', 'toys', false, false, now(), null, 1, false, false, 0),
                ('games-us.com', 'Group off', 'Ok', 'games', false, false, now(), now(), 1, false, false, 0)
                """);
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { UsShops = settings.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting> { ["games"] = new(false, 100) } } };
            await db.SaveChangesAsync();
        }
        var venator = await VenatorAsync();

        Assert.Equal(3, (await BlockAsync(venator)).ShopsKept);
        Assert.Equal(3, (await factory.GetAsync<DashboardUsaDto>("/dashboards/usa")).UsShops!.Kept);
    }

    [Fact]
    public async Task Same_pairs_only_that_item_and_no_Georgian_table_changes()
    {
        var venator = await VenatorAsync();
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m));
        await UsAsync(ShopB, null, Draft("3", "LEGO 75367 Venator-Class Republic Attack Cruiser", 599.99m));
        await using var db = factory.Db();
        var before = (await db.ShopItems.CountAsync(), await db.ShopProducts.CountAsync(), await db.ShopPrices.CountAsync());

        await SameAsync(venator, $"{ShopA}:1");
        var block = await BlockAsync(venator);
        Assert.Equal(PairWay.Said, block.Lines.Single(l => l.Offer.Source == ShopA).Way);
        Assert.Equal(PairWay.Proposed, block.Lines.Single(l => l.Offer.Source == ShopB).Way);
        Assert.Equal(before, (await db.ShopItems.CountAsync(), await db.ShopProducts.CountAsync(), await db.ShopPrices.CountAsync()));

        // A key that no rule proposes is refused.
        var answer = await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(venator, $"{ShopA}:999"));
        Assert.Equal("notAPair", await ConflictAsync(answer));

        await factory.SendAsync(Post, "/abroad/same/not", new AbroadPairInputDto(venator, $"{ShopB}:3"));
        Assert.Equal([ShopA], (await BlockAsync(venator)).Lines.Select(l => l.Offer.Source));
    }

    [Fact]
    public async Task The_product_says_the_cheapest_Georgian_shop_to_set_the_US_lines_against()
    {
        var venator = await VenatorAsync();
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m));
        Assert.Equal(1900m, (await BlockAsync(venator)).GeorgiaGel);
    }

    [Fact]
    public async Task Items_of_a_shop_stopped_by_the_owner_or_of_a_type_switched_off_leave_the_screens()
    {
        var venator = await VenatorAsync();
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m));
        await UsAsync(ShopB, null, Draft("3", "LEGO 75367 Venator-Class Republic Attack Cruiser", 599.99m));
        await using (var db = factory.Db())
            await db.UsShops.Where(s => s.Host == ShopB).ExecuteUpdateAsync(x => x.SetProperty(s => s.OffByOwner, true));

        Assert.Equal([ShopA], (await BlockAsync(venator)).Lines.Select(l => l.Offer.Source));
        Assert.Equal([ShopA], (await factory.GetAsync<UsShopFindDto>("/search/us-shops?q=venator")).Lines.Select(l => l.Source));
        Assert.Equal([ShopA], (await factory.GetAsync<UsShopPairsDto>("/abroad/same/us-shops")).Lines.Select(l => l.Offer.Source));

        // Toys switched off: none of them is shown.
        await using (var db = factory.Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { UsShops = settings.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting> { ["toys"] = new(false, 600) } } };
            await db.SaveChangesAsync();
        }
        Assert.Empty((await BlockAsync(venator)).Lines);
        Assert.Empty((await factory.GetAsync<UsShopFindDto>("/search/us-shops?q=venator")).Lines);
        Assert.Empty((await factory.GetAsync<UsShopPairsDto>("/abroad/same/us-shops")).Lines);
    }

    [Fact]
    public async Task With_the_USA_off_nothing_is_said()
    {
        var venator = await VenatorAsync();
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m));
        await ResetAsync(factory, MarketCodes.Georgia);
        var block = await BlockAsync(venator);
        Assert.Equal((false, 0), (block.MarketOn, block.Lines.Count));
        Assert.False((await factory.GetAsync<UsShopFindDto>("/search/us-shops?q=venator")).MarketOn);
    }

    // ---- search ----

    [Fact]
    public async Task Search_shows_the_US_shop_items_most_like_the_words()
    {
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator-Class Republic Attack Cruiser 75367", 649.99m), Draft("2", "Hot Wheels Monster Truck", 9.99m, "Mattel"));
        var found = await factory.GetAsync<UsShopFindDto>("/search/us-shops?q=venator%20cruiser");
        var line = Assert.Single(found.Lines);
        Assert.Equal(("Bricks A", 649.99m), (line.SourceName, line.PriceUsd));
        Assert.NotNull(line.LandedResellGel);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.SendAsync(HttpMethod.Get, "/search/us-shops?q=")).StatusCode);
    }

    // ---- "Same in the USA?" ----

    [Fact]
    public async Task Same_in_the_USA_asks_about_US_shop_items_page_by_page_and_forgets_what_was_answered()
    {
        var venator = await VenatorAsync();
        for (var shop = 0; shop < 2; shop++)
            await UsAsync(shop == 0 ? ShopA : ShopB, null,
                [.. Enumerable.Range(1, 12).Select(i => Draft($"{shop}{i:00}", $"LEGO Star Wars Venator 75367 no. {i}", 600 + i))]);

        var first = await factory.GetAsync<UsShopPairsDto>("/abroad/same/us-shops");
        Assert.Equal(20, first.Lines.Count);
        Assert.NotNull(first.Next);
        Assert.All(first.Lines, l => Assert.Equal((venator, PairReason.LegoSet), (l.Product.ProductId, l.Reason)));
        var second = await factory.GetAsync<UsShopPairsDto>($"/abroad/same/us-shops?after={first.Next}");
        Assert.Equal((4, (long?)null), (second.Lines.Count, second.Next));

        await SameAsync(venator, first.Lines[0].UsKey);
        var again = await factory.GetAsync<UsShopPairsDto>("/abroad/same/us-shops");
        Assert.DoesNotContain(again.Lines, l => l.UsKey == first.Lines[0].UsKey);
    }

    // ---- From the USA and USA vs Georgia ----

    /// <summary>A phone of 2,899 ₾ in Georgia; two US shops with the same model, said Same for the whole model.</summary>
    private async Task<long> PhoneAsync()
    {
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2899);
        await UsAsync(Phones, null, Draft("p1", "Apple iPhone 15 128GB Black", 629, "Apple", 500));
        await UsAsync(ShopA, factory.Clock.GetUtcNow().AddDays(-3), Draft("p2", "Apple iPhone 15 128GB Black", 649, "Apple", 500));
        // Older than 8 days, out of stock, refurbished: none of them counts.
        await UsAsync(ShopB, factory.Clock.GetUtcNow().AddDays(-9), Draft("p3", "Apple iPhone 15 128GB Black", 399, "Apple", 500));
        await UsAsync(ShopB, null, Draft("p4", "Apple iPhone 15 128GB Black", 450, "Apple", 500, inStock: false), Draft("p5", "Apple iPhone 15 128GB Black Refurbished", 350, "Apple", 500));
        var block = await BlockAsync(phone);
        var proposal = block.Lines.First(l => l.Reason == PairReason.Model);
        Assert.StartsWith("device:", proposal.UsKey);
        await SameAsync(phone, proposal.UsKey!);
        return phone;
    }

    [Fact]
    public async Task From_the_USA_takes_the_cheapest_landed_of_the_US_shops_said_same_and_says_of_how_many()
    {
        var phone = await PhoneAsync();
        var ideas = await factory.GetAsync<ImportIdeasDto>("/resell/import?risk=open");
        var idea = Assert.Single(ideas.Ideas);
        Assert.Equal((phone, Phones, 629m), (idea.Limit.ProductId, idea.Offer.Source, idea.Offer.PriceUsd));
        Assert.Equal((2, factory.Clock.GetUtcNow().AddDays(-3)), (idea.Offer.Shop!.Shops, idea.Offer.Shop.OldestSeenAt));
        Assert.Equal(PairWay.Said, idea.Way);
    }

    [Fact]
    public async Task From_the_USA_leaves_out_a_shop_stopped_by_the_owner()
    {
        await PhoneAsync();
        await using (var db = factory.Db())
            await db.UsShops.Where(s => s.Host == Phones).ExecuteUpdateAsync(x => x.SetProperty(s => s.OffByOwner, true));
        var idea = Assert.Single((await factory.GetAsync<ImportIdeasDto>("/resell/import?risk=open")).Ideas);
        Assert.Equal((ShopA, 649m, 1), (idea.Offer.Source, idea.Offer.PriceUsd, idea.Offer.Shop!.Shops));
    }

    [Fact]
    public async Task USA_vs_Georgia_shows_US_shops_first_with_the_shops_and_ages_it_rests_on()
    {
        var phone = await PhoneAsync();
        var board = await factory.GetAsync<DashboardUsaDto>("/dashboards/usa");
        Assert.Equal(("us-shops", 1, 2), (board.Source, board.Total, board.Shops));
        var row = Assert.Single(board.Rows);
        Assert.Equal((phone, Phones), (row.ProductId, row.Offer.Source));
        Assert.Equal((factory.Clock.GetUtcNow(), factory.Clock.GetUtcNow().AddDays(-3)), (board.NewestAt, board.OldestAt));
        Assert.Equal(new UsaShopsDto(false, 3), board.UsShops);

        // eBay has none here; a source that is not one of the three is refused.
        Assert.Empty((await factory.GetAsync<DashboardUsaDto>("/dashboards/usa?source=ebay-us")).Rows);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.SendAsync(HttpMethod.Get, "/dashboards/usa?source=amazon")).StatusCode);
    }

    [Fact]
    public async Task The_landed_cost_of_an_item_counts_its_grams()
    {
        await UsAsync(ShopA, null, Draft("1", "LEGO Star Wars Venator 75367", 649.99m, grams: 7300));
        await using var db = factory.Db();
        var id = await db.UsItems.Select(i => i.Id).SingleAsync();
        var cost = await factory.GetAsync<ImportCostDto>($"/us-items/{id}/landed");
        Assert.Equal(7.3m, cost.Resell.Kg);
        Assert.Contains(cost.Resell.Parts, p => p.Part == LandedPart.Freight && p.Why.Contains("weight from Bricks A", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(HttpMethod.Get, "/us-items/999999/landed")).StatusCode);
    }
}
