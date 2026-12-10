using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeDeals.Collectors.Http;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Collectors.Abroad;

/// <summary>
/// One offer of an answer, with only what docs/PLAN_0.11.md, section 6.2 takes. There is no field for a seller, by design: his name, feedback and id are never
/// read out of an answer.
/// </summary>
/// <param name="Rank">The place in the source's answer, 1 first: eBay's own order (section 7.3).</param>
/// <param name="Epid">eBay's product id, when the item is in its catalogue.</param>
internal sealed record AbroadOfferDraft(
    string ExternalId, string Title, AbroadCondition Condition, decimal Price, string Currency, decimal? Shipping, DateOnly? DeliveryFrom, DateOnly? DeliveryTo,
    DateTimeOffset? EndsAt, string Url, string? SiteKind, string? Upc, string? ModelNumber, string? Manufacturer, decimal? WeightKg, int[]? BoxCm, int Rank, string? Epid = null);

/// <summary>A search of an API: one call, its answer read into offers.</summary>
internal interface IAbroadApi
{
    string SourceCode { get; }

    /// <summary>One counted call. <paramref name="test"/>: the smallest search, to try the key.</summary>
    Task<SiteAnswer> SearchAsync(SiteClient client, IReadOnlyDictionary<string, string> key, AbroadWanted? wanted, bool keyTest, CancellationToken ct);

    IReadOnlyList<AbroadOfferDraft> Read(string body);

    /// <summary>The source can be asked for this at all.</summary>
    bool Can(AbroadWanted wanted);
}

/// <summary>
/// The application tokens of eBay, kept in memory only and never written anywhere; a restart asks for a new one. Renewed 5 minutes before the end of its
/// 2 hours (docs/PLAN_0.11.md, section 6.2).
/// </summary>
internal sealed class ApiTokens(TimeProvider clock)
{
    private static readonly TimeSpan Early = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<string, (string Of, string Token, DateTimeOffset Until)> _tokens = new();

    /// <param name="of">Which key it belongs to: a new key needs a new token.</param>
    public string? Get(string source, string of) =>
        _tokens.TryGetValue(source, out var held) && held.Of == of && clock.GetUtcNow() < held.Until - Early ? held.Token : null;

    public void Keep(string source, string of, string token, int seconds) => _tokens[source] = (of, token, clock.GetUtcNow().AddSeconds(seconds));

    public void Forget(string source) => _tokens.TryRemove(source, out _);

    /// <summary>A short mark of the key that says nothing about it.</summary>
    public static string Mark(IReadOnlyDictionary<string, string> key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', key.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value)))))[..16];
}

/// <summary>eBay Browse API, EBAY_US (docs/research/usa-sources.md, section 2.1).</summary>
internal sealed class EbayApi(ApiTokens tokens) : IAbroadApi
{
    public const string Host = "https://api.ebay.com";
    public const string TokenPath = "/identity/v1/oauth2/token", SearchPath = "/buy/browse/v1/item_summary/search";
    public const string Scope = "https://api.ebay.com/oauth/api_scope";
    /// <summary>Items in one answer: the default of the API.</summary>
    public const int Limit = 50;

    public string SourceCode => ApiRefusals.Ebay;

    public bool Can(AbroadWanted wanted) => wanted.Barcode is not null || wanted.Code is not null || !string.IsNullOrWhiteSpace(wanted.Words);

    public async Task<SiteAnswer> SearchAsync(SiteClient client, IReadOnlyDictionary<string, string> key, AbroadWanted? wanted, bool keyTest, CancellationToken ct)
    {
        var token = await TokenAsync(client, key, keyTest, ct);
        var url = Host + SearchPath + "?" + (wanted is null ? "q=lego&limit=1" : Query(wanted));
        return await client.SendAsync(SourceCode, RunKind.Api, () => SearchRequest(url, token), ct, keyTest: keyTest);
    }

    /// <summary>
    /// The ZIP code of the place eBay works out shipping for: the US address of USA2Georgia, the default forwarder (8 McCullough Dr, New Castle, DE 19726;
    /// docs/research/usa-import-costs.md, F1). Fixed until the chosen forwarder of LANDED gives it.
    /// </summary>
    public const string WarehouseZip = "19726";

    /// <summary>
    /// A search with the token. X-EBAY-C-ENDUSERCTX is needed for calculated shipping; its pairs are URL-encoded, as in eBay's Browse API overview
    /// (developer.ebay.com/api-docs/buy/static/api-browse.html, read 2026-12-07).
    /// </summary>
    public static HttpRequestMessage SearchRequest(string url, string token)
    {
        var request = SiteValues.GetAsReader(url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-EBAY-C-MARKETPLACE-ID", "EBAY_US");
        request.Headers.Add("X-EBAY-C-ENDUSERCTX", "contextualLocation=" + Uri.EscapeDataString($"country=US,zip={WarehouseZip}"));
        return request;
    }

    /// <summary>The query of one search: a barcode alone (it cannot go with words), or words; fixed prices of US items only, no sort: eBay's own order.</summary>
    public static string Query(AbroadWanted wanted)
    {
        var what = wanted.Barcode is { } barcode ? "gtin=" + barcode
            : "q=" + Uri.EscapeDataString(wanted.Code is { } code ? $"{wanted.Brand} {code}" : wanted.Words ?? "");
        var conditions = string.Join('|', wanted.Conditions.SelectMany(ConditionIds));
        var price = wanted.MaxUsd is { } max ? $"price:[5..{max.ToString(CultureInfo.InvariantCulture)}]" : "price:[5]"; // a lowest price alone has no dots (eBay's Buy API field filters)
        var filter = $"itemLocationCountry:US,buyingOptions:{{FIXED_PRICE}},conditionIds:{{{conditions}}},{price},priceCurrency:USD";
        return $"{what}&filter={Uri.EscapeDataString(filter)}&limit={Limit}";
    }

    /// <summary>
    /// eBay's condition ids (developer.ebay.com, item condition ID values, read 2026-12-07). 7000, for parts, is never asked. 2750 Like New is opened and used
    /// lightly, if at all; 2990 and 3010 are Pre-owned Excellent and Fair of clothing.
    /// </summary>
    public static IEnumerable<int> ConditionIds(AbroadCondition condition) => condition switch
    {
        AbroadCondition.New => [1000],
        AbroadCondition.Opened => [1500, 1750],
        AbroadCondition.Refurbished => [2000, 2010, 2020, 2030, 2500],
        _ => [2750, 2990, 3000, 3010, 4000, 5000, 6000],
    };

    private static AbroadCondition? ConditionOf(int id) => id switch
    {
        1000 => AbroadCondition.New,
        1500 or 1750 => AbroadCondition.Opened,
        >= 2000 and <= 2500 => AbroadCondition.Refurbished,
        >= 2750 and <= 6000 => AbroadCondition.Used,
        _ => null,
    };

    /// <summary>The token of the app, asked once in 2 hours with the App ID and the Cert ID. Its own kind of request, not in the calls of the day.</summary>
    private async Task<string> TokenAsync(SiteClient client, IReadOnlyDictionary<string, string> key, bool keyTest, CancellationToken ct)
    {
        var mark = ApiTokens.Mark(key);
        if (tokens.Get(SourceCode, mark) is { } held)
            return held;
        var answer = await client.SendAsync(SourceCode, RunKind.ApiToken, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, Host + TokenPath)
            {
                Content = new FormUrlEncodedContent([new("grant_type", "client_credentials"), new("scope", Scope)]),
            };
            request.Headers.UserAgent.ParseAdd(SiteValues.ReaderName);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes(key.GetValueOrDefault("AppId") + ":" + key.GetValueOrDefault("CertId"))));
            return request;
        }, ct, keyTest: keyTest);
        if (answer.Status != HttpStatusCode.OK)
            throw new SiteErrorException($"The token request answered HTTP {(int)answer.Status}.");
        using var json = JsonDocument.Parse(answer.Body);
        var token = json.RootElement.TryGetProperty("access_token", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new SiteErrorException("The token answer has no access_token.");
        var seconds = json.RootElement.TryGetProperty("expires_in", out var expires) && expires.TryGetInt32(out var s) ? s : 7200;
        tokens.Keep(SourceCode, mark, token, seconds);
        return token;
    }

    public IReadOnlyList<AbroadOfferDraft> Read(string body)
    {
        using var json = JsonDocument.Parse(body);
        if (!json.RootElement.TryGetProperty("itemSummaries", out var items) || items.ValueKind != JsonValueKind.Array)
            return []; // no item: the field is left out
        var result = new List<AbroadOfferDraft>();
        var rank = 0;
        foreach (var item in items.EnumerateArray())
        {
            rank++;
            // Only what is taken; "seller", "image" and "shortDescription" are never read.
            if (Text(item, "itemId") is not { } id || Text(item, "title") is not { } title || Text(item, "itemWebUrl") is not { } url
                || !item.TryGetProperty("price", out var price) || Money(price) is not { } amount || Text(price, "currency") is not { } currency
                || !int.TryParse(Text(item, "conditionId"), CultureInfo.InvariantCulture, out var conditionId) || ConditionOf(conditionId) is not { } condition)
                continue;
            if (item.TryGetProperty("buyingOptions", out var options) && options.ValueKind == JsonValueKind.Array && !options.EnumerateArray().Any(o => o.GetString() == "FIXED_PRICE"))
                continue; // a bid is no price to buy at
            var shipping = item.TryGetProperty("shippingOptions", out var ways) && ways.ValueKind == JsonValueKind.Array && ways.GetArrayLength() > 0 ? ways[0] : (JsonElement?)null;
            result.Add(new(id, title, condition, amount, currency,
                shipping is { } first && first.TryGetProperty("shippingCost", out var cost) ? Shipping(cost) : null,
                Day(shipping, "minEstimatedDeliveryDate"), Day(shipping, "maxEstimatedDeliveryDate"),
                DateTimeOffset.TryParse(Text(item, "itemEndDate"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var ends) ? ends : null,
                url, item.TryGetProperty("categories", out var categories) && categories.ValueKind == JsonValueKind.Array && categories.GetArrayLength() > 0 ? Text(categories[0], "categoryName") : null,
                null, null, null, null, null, rank, Text(item, "epid")));
        }
        return result;
    }

    private static DateOnly? Day(JsonElement? element, string name) =>
        element is { } e && DateTimeOffset.TryParse(Text(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? DateOnly.FromDateTime(at.UtcDateTime) : null;

    internal static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        } : null;

    private static decimal? Money(JsonElement element) =>
        decimal.TryParse(Text(element, "value"), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;

    /// <summary>A shipping cost: 0 is free shipping, which eBay said.</summary>
    private static decimal? Shipping(JsonElement element) =>
        decimal.TryParse(Text(element, "value"), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value >= 0 ? value : null;
}

/// <summary>Best Buy Products API (docs/research/usa-sources.md, section 2.2). The key is a query parameter: the address exists only in the request factory.</summary>
internal sealed class BestBuyApi : IAbroadApi
{
    public const string Host = "https://api.bestbuy.com";
    public const string Fields = "sku,name,type,upc,modelNumber,manufacturer,condition,preowned,regularPrice,salePrice,onSale,priceUpdateDate,shippingWeight,weight,width,height,depth,url,categoryPath.name,freeShipping,shippingCost";
    public const int PageSize = 100;

    /// <summary>The licence gives no rights to them: dropped when the answer is read, never stored (section 4.2).</summary>
    private static readonly string[] NoRights = ["game", "movie", "music"];

    public string SourceCode => ApiRefusals.BestBuy;

    public Task<SiteAnswer> SearchAsync(SiteClient client, IReadOnlyDictionary<string, string> key, AbroadWanted? wanted, bool keyTest, CancellationToken ct)
    {
        var (what, show, size) = wanted is null ? ("search=lego", "sku", 1) : (Query(wanted), Fields, PageSize);
        // Without the key, for robots.txt and every text that can be stored. The key is added in the factory only.
        var address = $"{Host}/v1/products({what})?format=json&show={show}&pageSize={size}";
        return client.SendAsync(SourceCode, RunKind.Api, () => SiteValues.GetAsReader(address + "&apiKey=" + Uri.EscapeDataString(key.GetValueOrDefault("ApiKey") ?? "")), ct, keyTest: keyTest);
    }

    /// <summary>A US barcode as its UPC, a maker code as model number and maker, else the words.</summary>
    public static string Query(AbroadWanted wanted) =>
        AbroadWanted.Upc(wanted.Barcode) is { } upc ? "upc=" + upc
        : wanted.Code is { } code ? $"modelNumber={Uri.EscapeDataString(code)}&manufacturer={Uri.EscapeDataString(wanted.Brand ?? "")}"
        : string.Join('&', Words(wanted.Words).Select(w => "search=" + Uri.EscapeDataString(w)));

    /// <summary>Best Buy can be asked for this: a US barcode, a maker code or words.</summary>
    public bool Can(AbroadWanted wanted) => Query(wanted).Length > 0;

    private static IEnumerable<string> Words(string? text) =>
        (text ?? "").Split([' ', ',', '/', '-', '(', ')', '&', '='], StringSplitOptions.RemoveEmptyEntries).Where(w => w.All(char.IsLetterOrDigit)).Take(8);

    public IReadOnlyList<AbroadOfferDraft> Read(string body)
    {
        using var json = JsonDocument.Parse(body);
        if (!json.RootElement.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
            return [];
        var result = new List<AbroadOfferDraft>();
        var rank = 0;
        foreach (var product in products.EnumerateArray())
        {
            rank++;
            if (NoRights.Contains(EbayApi.Text(product, "type")?.ToLowerInvariant()))
                continue;
            if (EbayApi.Text(product, "sku") is not { } sku || EbayApi.Text(product, "name") is not { } name || EbayApi.Text(product, "url") is not { } url
                || (Number(product, "salePrice") ?? Number(product, "regularPrice")) is not { } price || price <= 0)
                continue;
            var condition = product.TryGetProperty("preowned", out var preowned) && preowned.ValueKind == JsonValueKind.True ? AbroadCondition.Used
                : EbayApi.Text(product, "condition")?.ToLowerInvariant() switch
                {
                    null or "new" => AbroadCondition.New,
                    var c when c.Contains("refurbished", StringComparison.Ordinal) => AbroadCondition.Refurbished,
                    var c when c.Contains("open", StringComparison.Ordinal) => AbroadCondition.Opened,
                    _ => AbroadCondition.Used,
                };
            var (width, height, depth) = (Number(product, "width"), Number(product, "height"), Number(product, "depth"));
            var kind = product.TryGetProperty("categoryPath", out var path) && path.ValueKind == JsonValueKind.Array && path.GetArrayLength() > 0
                ? EbayApi.Text(path[path.GetArrayLength() - 1], "name") : null;
            // Its own shipping (docs, "Shipping and Delivery", read 2026-12-07: freeShipping, and shippingCost "the product's lowest shipping costs"); else not known.
            var shipping = product.TryGetProperty("freeShipping", out var free) && free.ValueKind == JsonValueKind.True ? 0m
                : Number(product, "shippingCost") is { } cost && cost >= 0 ? cost : (decimal?)null;
            result.Add(new(sku, name, condition, price, "USD", shipping, null, null, null, url, kind, EbayApi.Text(product, "upc"), EbayApi.Text(product, "modelNumber"),
                EbayApi.Text(product, "manufacturer"), Number(product, "shippingWeight") is { } pounds ? Math.Round(pounds * 0.4536m, 2, MidpointRounding.AwayFromZero) : null,
                width is { } w && height is { } h && depth is { } d ? [Cm(w), Cm(h), Cm(d)] : null, rank));
        }
        return result;
    }

    /// <summary>Inches to whole centimetres, up, so that the volume weight is never low (the column keeps whole cm): 10 in is 26 cm.</summary>
    private static int Cm(decimal inches) => (int)Math.Ceiling(inches * 2.54m);

    /// <summary>A number, or the number at the start of a text such as "2.71 inches".</summary>
    private static decimal? Number(JsonElement element, string name) =>
        EbayApi.Text(element, name)?.Trim().Split(' ')[0] is { } text && decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
}
