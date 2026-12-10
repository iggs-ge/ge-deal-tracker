using System.Net;
using System.Text;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>
/// The first US sources (docs/PLAN_0.11.md, section 6.6): what is sent, what is kept, for how long, and what is never kept. Saved answers in the formats of
/// the official APIs, made up; no live call and never the real secrets file.
/// </summary>
public class AbroadReaderTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string BestBuyKey = "BB-SECRET-KEY-77";

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<List<AbroadOffer>> OffersAsync()
    {
        await using var db = factory.Db();
        return await db.AbroadOffers.AsNoTracking().OrderBy(o => o.SourceCode).ThenBy(o => o.SourceRank).ToListAsync();
    }

    private async Task CleanAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAbroadReader>().CleanAsync(default);
    }

    private Task<AbroadOffersDto> ShownAsync(string query = "") => factory.GetAsync<AbroadOffersDto>("/abroad/offers" + query);

    /// <summary>An eBay answer of fixed-price items, in the format of the Browse API.</summary>
    private static string EbayAnswer(params (string Id, string Title, string Price, string Category, string? Ends)[] items) =>
        "{\"itemSummaries\":[" + string.Join(',', items.Select(i =>
            $$"""{"itemId":"{{i.Id}}","title":"{{i.Title}}","price":{"value":"{{i.Price}}","currency":"USD"},"conditionId":"1000","buyingOptions":["FIXED_PRICE"],"categories":[{"categoryName":"{{i.Category}}"}],"seller":{"username":"made-up"},"itemWebUrl":"https://www.ebay.com/itm/{{i.Id}}"{{(i.Ends is null ? "" : $",\"itemEndDate\":\"{i.Ends}\"")}}}""")) + "]}";

    private void EbayAnswers(string body)
    {
        var saved = Answer(HttpStatusCode.OK);
        factory.Sites.Answer = url => url.Contains("/item_summary/search", StringComparison.Ordinal) ? FakeSites.Ok(body) : saved(url);
    }

    // ---- 1: eBay ----

    [Fact]
    public async Task eBay_asks_for_one_token_and_keeps_fixed_prices_without_anything_of_a_seller()
    {
        await ReadyAsync(factory, Ebay, "app");
        var search = await SearchAsync(factory, "lego dragon");
        await SearchAsync(factory, "lego castle");

        Assert.True(await NextAsync(factory));
        var token = Assert.Single(factory.Sites.Sent, s => s.Url.Contains(EbayTokenPath, StringComparison.Ordinal));
        Assert.Contains("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("app:app-cert")), token.Headers);
        Assert.Contains("grant_type=client_credentials", token.Body);
        Assert.Contains("scope=" + Uri.EscapeDataString("https://api.ebay.com/oauth/api_scope"), token.Body);
        var asked = Assert.Single(factory.Sites.Sent, s => s.Url.Contains("/item_summary/search", StringComparison.Ordinal));
        Assert.Contains("Bearer v^1.1#made-up-application-token", asked.Headers);
        Assert.Contains("X-EBAY-C-MARKETPLACE-ID: EBAY_US", asked.Headers);
        Assert.DoesNotContain("sort=", asked.Url);

        // New and open box; for parts and the auction are left out.
        var offers = await OffersAsync();
        Assert.Equal([("v1|110000000001|0", AbroadCondition.New, 1), ("v1|110000000002|0", AbroadCondition.Opened, 2)],
            offers.Select(o => (o.ExternalId, o.Condition, o.SourceRank!.Value)));
        var first = offers[0];
        Assert.Equal((MarketCodes.Usa, 54.99m, "USD", 6.50m, search.Id), (first.Market, first.Price, first.Currency, first.Shipping, first.SearchId));
        Assert.Equal(("https://www.ebay.com/itm/110000000001", "construction-sets"), (first.Url, first.KindCode));
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 14)), (first.DeliveryFrom, first.DeliveryTo));
        Assert.Null(offers[1].Shipping);
        // eBay's catalogue id when it has one; the barcode is not known (the search was by words).
        Assert.Equal(("ebay-epid:19033548721", null, "ebay-us:v1|110000000002|0"), (first.UsKey, first.Gtin13, offers[1].UsKey));

        // The table has no place for a seller, and nothing of one is in a row.
        string[] seller = ["seller", "user", "feedback", "username"];
        Assert.DoesNotContain(typeof(AbroadOffer).GetProperties(), p => seller.Any(s => p.Name.Contains(s, StringComparison.OrdinalIgnoreCase)));
        await using (var db = factory.Db())
        {
            var columns = await db.Database.SqlQueryRaw<string>("select column_name::text as \"Value\" from information_schema.columns where table_name = 'abroad_offers'").ToListAsync();
            Assert.DoesNotContain(columns, c => seller.Any(s => c.Contains(s, StringComparison.Ordinal)));
        }
        Assert.DoesNotContain(offers, o => o.Title.Contains("made-up-seller", StringComparison.Ordinal) || o.Url.Contains("made-up-seller", StringComparison.Ordinal));

        // The second line within 2 hours: no new token.
        Assert.True(await NextAsync(factory));
        Assert.Equal((1, 2), (factory.Tokens(), factory.Calls().Count));
    }

    // ---- 2: Best Buy ----

    [Fact]
    public async Task Best_Buy_gets_its_key_only_in_the_query_and_a_later_403_names_both_causes_without_the_key()
    {
        await ReadyAsync(factory, BestBuy, BestBuyKey);
        foreach (var words in new[] { "lego dragon", "lego castle", "lego train" })
            await SearchAsync(factory, words);
        var (saved, calls) = (Answer(HttpStatusCode.OK), 0);
        factory.Sites.Answer = url => url.Contains("api.bestbuy.com/v1/products", StringComparison.Ordinal) && ++calls == 3
            ? new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"errorCode":"403","errorMessage":"made-up"}""") }
            : saved(url);

        Assert.True(await NextAsync(factory));
        Assert.True(await NextAsync(factory));
        Assert.True(await NextAsync(factory));
        Assert.False(await NextAsync(factory)); // stopped
        Assert.Equal(3, factory.Calls().Count);
        Assert.All(factory.Calls(), c => Assert.Contains("apiKey=" + BestBuyKey, c));
        var robots = Assert.Single(factory.Sites.Sent, s => s.Url.EndsWith("/robots.txt", StringComparison.Ordinal));
        Assert.DoesNotContain(BestBuyKey, robots.Url + robots.Headers);

        var source = await SourceAsync(factory, BestBuy);
        Assert.Equal((StopKind.Refused, (SiteTrouble?)null), (source.BlockedKind!.Value, source.Trouble));
        Assert.Contains("the key is not valid or today's calls are used", source.BlockedReason);
        await using (var db = factory.Db())
        {
            var texts = (await db.CollectionRuns.AsNoTracking().Select(r => r.Error).ToListAsync()).Append(source.BlockedReason).Append(source.KeyError);
            Assert.DoesNotContain(texts, t => t?.Contains(BestBuyKey, StringComparison.Ordinal) == true || t?.Contains("apiKey", StringComparison.Ordinal) == true);
        }
        Assert.DoesNotContain(factory.Logs, l => l.Contains(BestBuyKey, StringComparison.Ordinal));

        // Kept from the first two answers: the weight in kg (to 10 g) and the box in whole cm rounded up of Best Buy, its UPC as 13 digits and its maker code.
        var lego = (await OffersAsync()).First(o => o.ExternalId == "6500001"); // a copy for each of the two lines read
        Assert.Equal((47.99m, 0.68m, "0673419372345", "lego:43240"), (lego.Price, lego.WeightKg, lego.Gtin13, lego.MakerKey));
        Assert.Equal([38, 29, 9], lego.BoxCm!);
    }

    // ---- 3: what Best Buy gives no rights to, and its words ----

    [Fact]
    public async Task A_Best_Buy_game_is_never_kept_and_every_Best_Buy_offer_says_where_it_is_from()
    {
        await ReadyAsync(factory, BestBuy, BestBuyKey);
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));

        Assert.Equal(["6500001", "6500002"], (await OffersAsync()).Select(o => o.ExternalId).Order(StringComparer.Ordinal));
        var shown = await ShownAsync();
        Assert.Equal(2, shown.Offers.Count);
        Assert.All(shown.Offers, o => Assert.Equal(("Data from Best Buy", "Best Buy"), (o.Attribution, o.SourceName)));
        Assert.Equal(["https://api.bestbuy.com/click/-/6500001/pdp", "https://api.bestbuy.com/click/-/6500002/pdp"], shown.Offers.Select(o => o.Url).Order(StringComparer.Ordinal));
        // Best Buy may be sorted: the cheapest landed first.
        Assert.Equal(shown.Offers.Select(o => o.LandedResellGel).Order(), shown.Offers.Select(o => o.LandedResellGel));
    }

    // ---- 7.3: eBay's own order ----

    [Fact]
    public async Task eBay_offers_are_shown_in_eBays_order_even_when_a_later_one_lands_cheaper()
    {
        await ReadyAsync(factory, Ebay, "app-order");
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));

        var shown = (await ShownAsync()).Offers;
        Assert.Equal([1, 2], shown.Select(o => o.Rank!.Value));
        Assert.True(shown[0].LandedResellGel > shown[1].LandedResellGel); // 54.99 $ and its shipping before 41.00 $
        Assert.All(shown, o => Assert.Null(o.Attribution));
    }

    // ---- 4: refused keys ----

    [Fact]
    public async Task Best_Buy_403_on_the_first_call_of_a_day_is_a_refused_key_and_nothing_more_is_asked()
    {
        await ReadyAsync(factory, BestBuy, BestBuyKey);
        await SearchAsync(factory);
        await SearchAsync(factory, "lego castle");
        factory.Sites.Answer = Answer(HttpStatusCode.Forbidden);

        Assert.True(await NextAsync(factory));
        var source = await SourceAsync(factory, BestBuy);
        Assert.Equal((SiteTrouble.KeyRefused, "HTTP 403"), (source.Trouble!.Value, source.KeyError));
        var asked = factory.Sites.Requests.Count;
        Assert.False(await NextAsync(factory));
        Assert.Equal(asked, factory.Sites.Requests.Count);
        Assert.Empty(await OffersAsync());
    }

    [Fact]
    public async Task eBay_refusing_the_App_ID_is_a_refused_key_and_nothing_more_is_asked()
    {
        await ReadyAsync(factory, Ebay, "app-wrong");
        await SearchAsync(factory);
        await SearchAsync(factory, "lego castle");
        var saved = Answer(HttpStatusCode.OK);
        factory.Sites.Answer = url => url.Contains(EbayTokenPath, StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("""{"error":"invalid_client","error_description":"client authentication failed"}""") }
            : saved(url);

        Assert.True(await NextAsync(factory));
        var source = await SourceAsync(factory, Ebay);
        Assert.Equal((SiteTrouble.KeyRefused, "invalid_client"), (source.Trouble!.Value, source.KeyError));
        var asked = factory.Sites.Requests.Count;
        Assert.False(await NextAsync(factory));
        Assert.Equal(asked, factory.Sites.Requests.Count);
        Assert.Empty(factory.Calls());
    }

    // ---- 5: short copies ----

    [Fact]
    public async Task An_eBay_offer_is_shown_for_6_hours_and_deleted_after_24()
    {
        await ReadyAsync(factory, Ebay, "app-short");
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        var read = (await OffersAsync())[0].ReadAt;
        var id = (await ShownAsync()).Offers[0].Id;

        factory.Clock.Advance(read.AddHours(6).AddMinutes(-1) - factory.Clock.GetUtcNow());
        Assert.Equal(2, (await ShownAsync()).Offers.Count);
        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var late = await ShownAsync();
        Assert.Equal((0, 2, 2), (late.Offers.Count, late.Held, late.NotShown));
        Assert.Equal("tooOld", await ConflictAsync(await factory.SendAsync(HttpMethod.Get, $"/abroad/offers/{id}/landed")));
        await CleanAsync();
        Assert.Equal(2, (await OffersAsync()).Count); // held until its 24 hours

        factory.Clock.Advance(read.AddHours(24).AddMinutes(1) - factory.Clock.GetUtcNow());
        await CleanAsync();
        Assert.Empty(await OffersAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(HttpMethod.Get, $"/abroad/offers/{id}/landed")).StatusCode);
    }

    [Fact]
    public async Task A_Best_Buy_offer_is_shown_for_24_hours_and_deleted_after_48()
    {
        await ReadyAsync(factory, BestBuy, BestBuyKey);
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        var read = (await OffersAsync())[0].ReadAt;

        factory.Clock.Advance(read.AddHours(24).AddMinutes(-1) - factory.Clock.GetUtcNow());
        Assert.Equal(2, (await ShownAsync()).Offers.Count);
        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Empty((await ShownAsync()).Offers);
        factory.Clock.Advance(read.AddHours(47) - factory.Clock.GetUtcNow());
        await CleanAsync();
        Assert.Equal(2, (await OffersAsync()).Count);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await CleanAsync();
        Assert.Empty(await OffersAsync());
    }

    [Fact]
    public async Task An_eBay_offer_that_ended_is_not_shown_and_goes_at_the_next_cleanup()
    {
        await ReadyAsync(factory, Ebay, "app-ends");
        await SearchAsync(factory);
        var ends = factory.Clock.GetUtcNow().AddHours(1);
        EbayAnswers(EbayAnswer(("v1|1|0", "LEGO 43240 Dragon", "50.00", "LEGO Complete Sets & Packs", ends.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
            ("v1|2|0", "LEGO 43240 Dragon sealed", "52.00", "LEGO Complete Sets & Packs", null)));
        Assert.True(await NextAsync(factory));
        Assert.Equal(2, (await ShownAsync()).Offers.Count);

        factory.Clock.Advance(TimeSpan.FromMinutes(61));
        Assert.Equal(["LEGO 43240 Dragon sealed"], (await ShownAsync()).Offers.Select(o => o.Title));
        await CleanAsync();
        Assert.Equal(["v1|2|0"], (await OffersAsync()).Select(o => o.ExternalId));
    }

    [Fact]
    public async Task A_line_read_again_keeps_only_what_the_source_answers_now()
    {
        await ReadyAsync(factory, Ebay, "app-again");
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        Assert.Equal(2, (await OffersAsync()).Count);

        EbayAnswers(EbayAnswer(("v1|110000000002|0", "LEGO 43240 Maleficent's Dragon", "39.00", "LEGO Complete Sets & Packs", null)));
        factory.Clock.Advance(TimeSpan.FromHours(6));
        Assert.True(await NextAsync(factory));
        var offers = await OffersAsync();
        Assert.Equal([("v1|110000000002|0", 39.00m, 1)], offers.Select(o => (o.ExternalId, o.Price, o.SourceRank!.Value)));
    }

    [Fact]
    public async Task Two_lines_that_find_the_same_item_both_show_it_each_in_its_own_order()
    {
        await ReadyAsync(factory, Ebay, "app-two");
        var dragon = await SearchAsync(factory, "lego dragon");
        var code = await SearchAsync(factory, "lego 43240");
        Assert.True(await NextAsync(factory));
        Assert.True(await NextAsync(factory));
        string[] both = ["https://www.ebay.com/itm/110000000001", "https://www.ebay.com/itm/110000000002"];
        foreach (var line in new[] { dragon, code })
            Assert.Equal(both.Select((url, i) => (url, i + 1)), (await ShownAsync($"?searchId={line.Id}")).Offers.Select(o => (o.Url, o.Rank!.Value)));

        // The second line now finds only the open box, first: the first line keeps both, in eBay's order.
        var saved = Answer(HttpStatusCode.OK);
        var openBox = EbayAnswer(("v1|110000000002|0", "LEGO 43240 Maleficent's Dragon", "41.00", "LEGO Complete Sets & Packs", null)).Replace("/itm/v1|110000000002|0", "/itm/110000000002", StringComparison.Ordinal);
        factory.Sites.Answer = url => url.Contains("/item_summary/search", StringComparison.Ordinal) && url.Contains("43240", StringComparison.Ordinal) ? FakeSites.Ok(openBox) : saved(url);
        factory.Clock.Advance(TimeSpan.FromHours(6));
        Assert.True(await NextAsync(factory));
        Assert.True(await NextAsync(factory));
        Assert.Equal(both.Select((url, i) => (url, i + 1)), (await ShownAsync($"?searchId={dragon.Id}")).Offers.Select(o => (o.Url, o.Rank!.Value)));
        Assert.Equal([(both[1], 1)], (await ShownAsync($"?searchId={code.Id}")).Offers.Select(o => (o.Url, o.Rank!.Value)));
    }

    // ---- free shipping ----

    [Fact]
    public async Task Free_eBay_shipping_is_0_from_eBay_and_no_estimate()
    {
        await ReadyAsync(factory, Ebay, "app-free");
        await SearchAsync(factory);
        EbayAnswers("""{"itemSummaries":[{"itemId":"v1|20|0","title":"LEGO 43240 Dragon","price":{"value":"50.00","currency":"USD"},"conditionId":"1000","buyingOptions":["FIXED_PRICE"],"shippingOptions":[{"shippingCostType":"FIXED","shippingCost":{"value":"0.00","currency":"USD"}}],"itemWebUrl":"https://www.ebay.com/itm/20"}]}""");
        Assert.True(await NextAsync(factory));

        var offer = Assert.Single((await ShownAsync()).Offers);
        Assert.Equal(0m, offer.ShippingUsd);
        var shipping = (await factory.GetAsync<ImportCostDto>($"/abroad/offers/{offer.Id}/landed")).Resell.Parts.Single(p => p.Part == LandedPart.UsShipping);
        Assert.Equal((PartFrom.Source, false, 0m, "From eBay"), (shipping.From, shipping.Estimate, shipping.Usd!.Value, shipping.Why));
    }

    // ---- a source that says we call too much ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_429_of_eBay_stops_it_as_rate_limited_without_the_key_in_any_text(bool onToken)
    {
        var key = onToken ? "app-429-token" : "app-429-search";
        await ReadyAsync(factory, Ebay, key);
        await SearchAsync(factory);
        await SearchAsync(factory, "lego castle");
        var saved = Answer(HttpStatusCode.OK);
        factory.Sites.Answer = url => url.Contains(onToken ? EbayTokenPath : "/item_summary/search", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("""{"errors":[{"errorId":2001,"message":"Too many requests."}]}""") }
            : saved(url);

        Assert.True(await NextAsync(factory));
        var source = await SourceAsync(factory, Ebay);
        Assert.Equal((StopKind.RateLimited, "eBay answered HTTP 429: too many calls.", (SiteTrouble?)null, (string?)null),
            (source.BlockedKind!.Value, source.BlockedReason, source.Trouble, source.KeyError));
        Assert.Equal(source.BlockedAt!.Value.AddDays(1), source.RetryAfter);
        var asked = factory.Sites.Requests.Count;
        Assert.False(await NextAsync(factory));
        Assert.Equal(asked, factory.Sites.Requests.Count);
        Assert.Empty(await OffersAsync());
        await using (var db = factory.Db())
        {
            var texts = (await db.CollectionRuns.AsNoTracking().Select(r => r.Error).ToListAsync()).Append(source.BlockedReason);
            Assert.DoesNotContain(texts, t => t?.Contains(key, StringComparison.Ordinal) == true);
        }
        Assert.DoesNotContain(factory.Logs, l => l.Contains(key, StringComparison.Ordinal));
    }

    // ---- no dollar rate ----

    [Fact]
    public async Task Without_a_dollar_rate_an_offer_has_no_landed_price_and_says_why()
    {
        await ReadyAsync(factory, Ebay, "app-norate");
        await SearchAsync(factory);
        await using (var db = factory.Db())
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        Assert.True(await NextAsync(factory));

        var shown = await ShownAsync();
        Assert.Null(shown.RateDay);
        Assert.Equal(2, shown.Offers.Count);
        Assert.All(shown.Offers, o => Assert.Equal(("No dollar rate yet", (decimal?)null, (decimal?)null, 0), (o.Missing, o.LandedResellGel, o.LandedOwnGel, o.Estimates)));
        Assert.Equal("noRate", await ConflictAsync(await factory.SendAsync(HttpMethod.Get, $"/abroad/offers/{shown.Offers[0].Id}/landed")));
    }

    // ---- 6: kinds and models ----

    [Fact]
    public async Task A_case_for_a_phone_is_no_phone_and_a_phone_gets_its_model()
    {
        await ReadyAsync(factory, Ebay, "app-kind");
        await SearchAsync(factory, "iphone 15");
        EbayAnswers(EbayAnswer(("v1|10|0", "Case for iPhone 15 Pro Max", "9.00", "Cases, Covers & Skins", null),
            ("v1|11|0", "Apple iPhone 15 128GB Unlocked", "629.00", "Cell Phones & Smartphones", null)));
        Assert.True(await NextAsync(factory));

        var offers = await OffersAsync();
        Assert.Equal(("phone-cases", null), (offers[0].KindCode, offers[0].DeviceKey));
        var model = ShopModels.Of("phones", null, "Apple iPhone 15 128GB Unlocked");
        Assert.Equal("Apple iPhone 15, 128 GB", model!.Shown);
        Assert.Equal(("phones", model.Key, "device:" + model.Key), (offers[1].KindCode, offers[1].DeviceKey, offers[1].UsKey));
    }

    // ---- 7: robots.txt of the API host ----

    [Fact]
    public async Task What_the_robots_txt_of_the_API_forbids_stops_eBay_with_no_query_in_the_reason()
    {
        await ReadyAsync(factory, Ebay, "app-robots");
        await SearchAsync(factory, "lego dragon");
        factory.Sites.Answer = Answer(HttpStatusCode.OK, "User-agent: *\nDisallow: /buy/");

        await NextAsync(factory);
        var source = await SourceAsync(factory, Ebay);
        Assert.Equal(StopKind.Forbidden, source.BlockedKind);
        Assert.Contains("/buy/browse/v1/item_summary/search", source.BlockedReason);
        Assert.DoesNotContain("?", source.BlockedReason);
        Assert.DoesNotContain("lego", source.BlockedReason);
        Assert.Empty(factory.Calls());
    }

    // ---- 8: no Georgian table changes ----

    [Fact]
    public async Task Reading_the_USA_changes_no_Georgian_table()
    {
        async Task<(int, int, int, int)> CountAsync()
        {
            await using var db = factory.Db();
            return (await db.ShopItems.CountAsync(), await db.ShopPrices.CountAsync(), await db.ShopProducts.CountAsync(), await db.Finds.CountAsync());
        }
        var before = await CountAsync();
        await ReadyAsync(factory, Ebay, "app-ge");
        await ReadyAsync(factory, BestBuy, BestBuyKey);
        await SearchAsync(factory);
        while (await NextAsync(factory)) { }
        Assert.Equal(4, (await OffersAsync()).Count);
        Assert.Equal(before, await CountAsync());
    }

    // ---- Read now, and the landed price of an offer ----

    [Fact]
    public async Task Read_now_makes_a_line_due_at_once_within_the_calls_of_the_day()
    {
        await ReadyAsync(factory, Ebay, "app-now");
        var search = await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        Assert.False(await NextAsync(factory)); // read: it waits its 6 hours

        Assert.Equal(HttpStatusCode.Accepted, (await factory.SendAsync(HttpMethod.Post, $"/abroad/searches/{search.Id}/now")).StatusCode);
        Assert.True(await NextAsync(factory));
        Assert.Equal(2, factory.Calls().Count);

        await using (var db = factory.Db())
            await db.AbroadSearches.Where(s => s.Id == search.Id).ExecuteUpdateAsync(x => x.SetProperty(s => s.Paused, true));
        Assert.Equal("paused", await ConflictAsync(await factory.SendAsync(HttpMethod.Post, $"/abroad/searches/{search.Id}/now")));
    }

    [Fact]
    public async Task The_landed_price_of_an_offer_names_its_source_and_its_own_shipping()
    {
        await ReadyAsync(factory, Ebay, "app-landed");
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        var offer = (await ShownAsync()).Offers[0];

        var cost = await factory.GetAsync<ImportCostDto>($"/abroad/offers/{offer.Id}/landed");
        var item = cost.Resell.Parts.Single(p => p.Part == LandedPart.Item);
        Assert.Equal((PartFrom.Source, false, 54.99m, "From eBay"), (item.From, item.Estimate, item.Usd!.Value, item.Why));
        var shipping = cost.Resell.Parts.Single(p => p.Part == LandedPart.UsShipping);
        Assert.Equal((PartFrom.Source, false, 6.50m), (shipping.From, shipping.Estimate, shipping.Usd!.Value));
        Assert.Equal((offer.LandedResellGel, offer.LandedOwnGel), (cost.Resell.TotalGel, cost.Own.TotalGel));
        Assert.Equal(cost.Resell.Estimates, offer.Estimates);
        // The second offer did not say its shipping: the setting, marked as an estimate.
        var second = await factory.GetAsync<ImportCostDto>($"/abroad/offers/{(await ShownAsync()).Offers[1].Id}/landed");
        Assert.True(second.Resell.Parts.Single(p => p.Part == LandedPart.UsShipping).Estimate);
    }

    [Fact]
    public async Task With_the_USA_off_no_offer_is_shown()
    {
        await ReadyAsync(factory, Ebay, "app-off");
        await SearchAsync(factory);
        Assert.True(await NextAsync(factory));
        await using (var db = factory.Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { Markets = [MarketCodes.Georgia] };
            await db.SaveChangesAsync();
        }
        var shown = await ShownAsync();
        Assert.Equal((false, 0), (shown.MarketOn, shown.Offers.Count));
    }
}
