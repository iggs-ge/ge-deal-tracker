using System.Net;
using System.Text;
using GeDeals.Collectors.Abroad;
using GeDeals.Core.Abroad;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Collectors.Tests;

/// <summary>What is asked of the APIs abroad and what is read of their answers (docs/PLAN_0.11.md, sections 4.2 and 4.6), on made-up answers in their format.</summary>
public class AbroadApiTests
{
    private static readonly AbroadSourceInfo Ebay = AbroadCatalog.Find(ApiRefusals.Ebay)!, BestBuy = AbroadCatalog.Find(ApiRefusals.BestBuy)!;

    private static AbroadSearch Search(params string[] conditions) =>
        new() { Market = MarketCodes.Usa, MadeBy = SearchMadeBy.Product, Conditions = conditions.Length == 0 ? ["New"] : conditions };

    private static ShopProduct Product(string? barcode = null, string? modelKey = null, string? brand = null) =>
        new() { KindCode = "toys", Barcode = barcode, ModelKey = modelKey, Brand = brand };

    // ---- 9: what is asked ----

    [Fact]
    public void A_barcode_goes_to_eBay_as_it_is_and_to_Best_Buy_as_its_UPC()
    {
        var wanted = AbroadWanted.Of(Search(), Product("0194253401234"), null, "Some phone", null);
        Assert.StartsWith("gtin=0194253401234&", EbayApi.Query(wanted));
        Assert.Equal("upc=194253401234", BestBuyApi.Query(wanted));
    }

    [Fact]
    public void A_maker_code_goes_as_words_to_eBay_and_as_model_and_maker_to_Best_Buy()
    {
        var wanted = AbroadWanted.Of(Search(), Product(modelKey: "lego:43240", brand: "LEGO"), null, "LEGO 43240 Dragon", null);
        Assert.StartsWith("q=LEGO 43240&", Uri.UnescapeDataString(EbayApi.Query(wanted)));
        Assert.Equal("modelNumber=43240&manufacturer=LEGO", BestBuyApi.Query(wanted));
    }

    [Theory]
    [InlineData("4860001234567", null)] // a Georgian barcode is no UPC
    [InlineData("0012345678905", "012345678905")]
    [InlineData("0412345678901", null)] // 040 to 049 are numbers of shops
    [InlineData("0612345678901", "612345678901")]
    [InlineData("12345678", null)]
    public void Only_a_US_barcode_is_a_UPC(string barcode, string? upc) => Assert.Equal(upc, AbroadWanted.Upc(barcode));

    [Fact]
    public void Words_of_a_model_are_as_shops_in_the_USA_write_them() =>
        Assert.Equal("Apple iPhone 15 128GB", AbroadWanted.ModelWords("Apple iPhone 15, 128 GB"));

    [Fact]
    public void A_kind_with_a_brand_is_asked_as_words()
    {
        var wanted = AbroadWanted.Of(new AbroadSearch { Market = MarketCodes.Usa, KindCode = "headphones", Brand = "Sony", MadeBy = SearchMadeBy.Kind }, null, null, null, "Headphones");
        Assert.Equal("Sony Headphones", wanted.Words);
        Assert.Equal("search=Sony&search=Headphones", BestBuyApi.Query(wanted));
    }

    [Fact]
    public void eBay_is_asked_for_fixed_prices_of_US_items_in_the_chosen_conditions_and_never_for_parts()
    {
        var wanted = AbroadWanted.Of(Search("New", "Refurbished"), Product("0194253401234"), null, null, null) with { MaxUsd = 300 };
        var filter = Uri.UnescapeDataString(EbayApi.Query(wanted));
        Assert.Contains("itemLocationCountry:US,buyingOptions:{FIXED_PRICE},conditionIds:{1000|2000|2010|2020|2030|2500},price:[5..300],priceCurrency:USD", filter);
        Assert.DoesNotContain("7000", filter);
        Assert.DoesNotContain("sort=", filter);
        Assert.EndsWith("&limit=50", filter);
        // Only a lowest price: eBay's filters reference writes it without the two dots.
        Assert.Contains(",price:[5],priceCurrency:USD", Uri.UnescapeDataString(EbayApi.Query(wanted with { MaxUsd = null })));
    }

    /// <summary>eBay works out shipping for the place of this header: the forwarder's warehouse (docs/PLAN_0.11.md, sections 5.2 and 6.2).</summary>
    [Fact]
    public void eBay_is_asked_with_the_warehouse_of_the_forwarder_as_the_place()
    {
        using var request = EbayApi.SearchRequest(EbayApi.Host + EbayApi.SearchPath + "?q=lego", "made-up-token");
        Assert.Equal("Bearer made-up-token", request.Headers.Authorization!.ToString());
        Assert.Equal(["EBAY_US"], request.Headers.GetValues("X-EBAY-C-MARKETPLACE-ID"));
        Assert.Equal(["contextualLocation=country%3DUS%2Czip%3D19726"], request.Headers.GetValues("X-EBAY-C-ENDUSERCTX"));
    }

    // ---- what is read ----

    [Fact]
    public void Of_an_eBay_answer_only_fixed_prices_that_are_no_parts_are_read_and_nothing_of_a_seller()
    {
        var offers = new EbayApi(new ApiTokens(TimeProvider.System)).Read(SiteHarness.Fixture("ebay-us-search.json"));
        Assert.Equal(["v1|110000000001|0", "v1|110000000002|0"], offers.Select(o => o.ExternalId));
        var first = offers[0];
        Assert.Equal((54.99m, "USD", 6.50m, AbroadCondition.New, 1), (first.Price, first.Currency, first.Shipping, first.Condition, first.Rank));
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 14)), (first.DeliveryFrom, first.DeliveryTo));
        Assert.Equal(("LEGO Complete Sets & Packs", "19033548721"), (first.SiteKind, first.Epid));
        Assert.Null(offers[1].Epid);
        Assert.Equal(AbroadCondition.Opened, offers[1].Condition);
        Assert.Null(offers[1].Shipping); // not known, never 0
        Assert.DoesNotContain(offers, o => o.ToString().Contains("seller", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>One eBay item of the Browse API format, with its condition and, when given, its first shipping cost.</summary>
    private static string EbayItem(string id, int conditionId, string? shipping) =>
        $$"""{"itemId":"{{id}}","title":"LEGO 43240","price":{"value":"50.00","currency":"USD"},"conditionId":"{{conditionId}}","buyingOptions":["FIXED_PRICE"],"itemWebUrl":"https://www.ebay.com/itm/1"{{(shipping is null ? "" : ",\"shippingOptions\":[{\"shippingCostType\":\"FIXED\",\"shippingCost\":{\"value\":\"" + shipping + "\",\"currency\":\"USD\"}}]")}}}""";

    [Fact]
    public void Free_eBay_shipping_is_0_and_no_shipping_said_is_unknown()
    {
        var offers = new EbayApi(new ApiTokens(TimeProvider.System)).Read("{\"itemSummaries\":[" + EbayItem("free", 1000, "0.00") + "," + EbayItem("none", 1000, null) + "]}");
        Assert.Equal([("free", 0m), ("none", (decimal?)null)], offers.Select(o => (o.ExternalId, o.Shipping)));
    }

    /// <summary>Like New, and Pre-owned Excellent and Fair of clothing, are used goods (eBay's condition ids, read 2026-12-07).</summary>
    [Theory]
    [InlineData(2750)]
    [InlineData(2990)]
    [InlineData(3010)]
    public void eBay_like_new_and_pre_owned_of_clothing_are_asked_and_read_as_used(int conditionId)
    {
        Assert.Contains(conditionId, EbayApi.ConditionIds(AbroadCondition.Used));
        var offer = Assert.Single(new EbayApi(new ApiTokens(TimeProvider.System)).Read("{\"itemSummaries\":[" + EbayItem("x", conditionId, null) + "]}"));
        Assert.Equal(AbroadCondition.Used, offer.Condition);
    }

    /// <summary>Best Buy's freeShipping and shippingCost (its Products API docs, "Shipping and Delivery", read 2026-12-07).</summary>
    [Theory]
    [InlineData("\"freeShipping\":true,\"shippingCost\":5.99", 0.0)]
    [InlineData("\"freeShipping\":false,\"shippingCost\":5.99", 5.99)]
    [InlineData("\"freeShipping\":false,\"shippingCost\":\"\"", null)]
    [InlineData("\"freeShipping\":false", null)]
    public void Best_Buy_says_its_shipping_when_it_gives_it(string fields, double? shipping)
    {
        Assert.Contains("freeShipping", BestBuyApi.Fields);
        Assert.Contains("shippingCost", BestBuyApi.Fields);
        var body = $$"""{"products":[{"sku":1,"name":"LEGO 43240","type":"HardGood","regularPrice":49.99,"salePrice":49.99,"url":"https://api.bestbuy.com/click/-/1/pdp",{{fields}}}]}""";
        Assert.Equal((decimal?)shipping, Assert.Single(new BestBuyApi().Read(body)).Shipping);
    }

    /// <summary>0.3 lb is 0.136 kg: rounded to 0.1 it would be 0.1 kg, and the forwarder's 0.1 kg step would charge one step too little.</summary>
    [Fact]
    public void A_light_Best_Buy_weight_is_not_rounded_down_to_a_tenth()
    {
        var body = """{"products":[{"sku":1,"name":"LEGO 43240","type":"HardGood","regularPrice":9.99,"salePrice":9.99,"url":"https://api.bestbuy.com/click/-/1/pdp","shippingWeight":0.3}]}""";
        Assert.Equal(0.14m, Assert.Single(new BestBuyApi().Read(body)).WeightKg);
    }

    [Fact]
    public void Of_a_Best_Buy_answer_games_are_dropped_and_sizes_are_in_kilograms_and_centimetres()
    {
        var offers = new BestBuyApi().Read(SiteHarness.Fixture("bestbuy-products.json"));
        Assert.Equal(["6500001", "6500002"], offers.Select(o => o.ExternalId));
        var first = offers[0];
        // 1.5 lb is 0.68 kg (to 0.01 kg, as LandedParcel.FromSource); 14.88 x 11.15 x 3.19 in, each up to a whole cm so that the volume weight is never low.
        Assert.Equal((47.99m, "673419372345", "43240", "LEGO", 0.68m), (first.Price, first.Upc, first.ModelNumber, first.Manufacturer, first.WeightKg));
        Assert.Equal([38, 29, 9], first.BoxCm!);
        Assert.Equal("LEGO", first.SiteKind);
        Assert.Equal(AbroadCondition.Opened, offers[1].Condition);
    }

    // ---- refusals ----

    private static HttpResponseMessage Answer(HttpStatusCode status) => new(status) { Content = new StringContent("", Encoding.UTF8) };

    [Fact]
    public void A_robots_txt_closed_to_programs_is_a_question_and_no_refusal()
    {
        Assert.Null(ApiRefusals.Of(BestBuy, RunKind.Robots, Answer(HttpStatusCode.Forbidden), "", false, false));
        Assert.Null(ApiRefusals.Of(Ebay, RunKind.Robots, Answer(HttpStatusCode.Unauthorized), "", false, false));
    }

    [Fact]
    public void eBay_refusing_the_App_ID_is_a_refused_key_with_its_word()
    {
        var refusal = ApiRefusals.Of(Ebay, RunKind.ApiToken, Answer(HttpStatusCode.Unauthorized), """{"error":"invalid_client","error_description":"client authentication failed"}""", true, false)!;
        Assert.Equal(("invalid_client", "eBay refused your key: invalid_client."), (refusal.KeyError, refusal.Reason));
        Assert.Equal("HTTP 401", ApiRefusals.Of(Ebay, RunKind.Api, Answer(HttpStatusCode.Unauthorized), "", false, false)!.KeyError);
    }

    [Fact]
    public void Best_Buy_403_is_a_refused_key_only_on_the_test_and_on_the_first_call_of_the_day()
    {
        Assert.Equal("HTTP 403", ApiRefusals.Of(BestBuy, RunKind.Api, Answer(HttpStatusCode.Forbidden), "", true, false)!.KeyError);
        Assert.Equal("HTTP 403", ApiRefusals.Of(BestBuy, RunKind.Api, Answer(HttpStatusCode.Forbidden), "", false, true)!.KeyError);
        var later = ApiRefusals.Of(BestBuy, RunKind.Api, Answer(HttpStatusCode.Forbidden), "", false, false)!;
        Assert.Null(later.KeyError);
        Assert.Contains("today's calls are used", later.Reason);
    }

    /// <summary>A 429 of an API, also of eBay's token request or of its robots.txt, is a source that asks us to slow down (docs/PLAN_0.11.md, section 6.4).</summary>
    [Theory]
    [InlineData(ApiRefusals.Ebay, RunKind.Api)]
    [InlineData(ApiRefusals.Ebay, RunKind.ApiToken)]
    [InlineData(ApiRefusals.Ebay, RunKind.Robots)]
    [InlineData(ApiRefusals.BestBuy, RunKind.Api)]
    public void A_429_of_an_API_is_rate_limited_and_no_refused_key(string code, RunKind kind)
    {
        var source = AbroadCatalog.Find(code)!;
        var refusal = ApiRefusals.Of(source, kind, Answer(HttpStatusCode.TooManyRequests), "", true, true)!;
        Assert.Equal((StopKind.RateLimited, (string?)null), (refusal.Kind, refusal.KeyError));
        Assert.Equal($"{source.Name} answered HTTP 429: too many calls.", refusal.Reason);
    }

    [Fact]
    public void A_challenge_page_with_429_stays_a_refusal()
    {
        var answer = Answer(HttpStatusCode.TooManyRequests);
        answer.Headers.Add("cf-mitigated", "challenge");
        var refusal = ApiRefusals.Of(Ebay, RunKind.Api, answer, "", false, false)!;
        Assert.Equal((StopKind.Refused, "Challenge page (HTTP 429)."), (refusal.Kind, refusal.Reason));
    }

    [Fact]
    public void eBay_asks_to_opt_out_of_account_deletion_notifications_in_its_steps() =>
        Assert.Contains(Ebay.HowTo, s => s.Contains("Not persisting eBay data", StringComparison.Ordinal));

    [Fact]
    public void Every_source_abroad_has_its_steps_links_and_rules()
    {
        Assert.Equal([ApiRefusals.Ebay, ApiRefusals.BestBuy], AbroadCatalog.Sources.Select(s => s.Code));
        Assert.All(AbroadCatalog.Sources, s =>
        {
            Assert.Equal(MarketCodes.Usa, s.Market);
            Assert.NotEmpty(s.HowTo);
            Assert.NotEmpty(s.KeyFields);
            Assert.StartsWith("https://", s.TermsUrl);
            Assert.True(s.DailyLimit < s.QuotaPerDay);
        });
        Assert.True(Ebay.NeedsApproval);
        Assert.False(BestBuy.NeedsApproval);
    }
}
