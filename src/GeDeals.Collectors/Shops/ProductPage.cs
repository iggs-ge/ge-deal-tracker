using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>
/// The page of one product that we know, read again because no list brings it (docs/PLAN_0.8.md, section 6.3). Only its price and its stock are taken,
/// and only when the page proves that it is the same thing. Its "sku" proves nothing, because the lists have another number.
/// </summary>
internal static partial class ProductPage
{
    /// <summary>Begins with "p/". No list of these sites has such a key.</summary>
    public const string Key = "p";

    public static ShopList? ListOf(string site, string url) =>
        Cards.Link(site, url) is { } page ? new(Key + new Uri(page).PathAndQuery, null, 0, OfProduct: true, OnlyPrice: true) : null;

    public static string PathOf(ShopList list) => list.Key[Key.Length..];

    /// <returns>One draft that has only a price and the stock.</returns>
    public static ShopPage Read(ShopList list, string body)
    {
        var products = Data().Matches(body).Select(m => Parse(m.Groups[1].Value)).SelectMany(d => d is JsonArray all ? all.OfType<JsonObject>() : d is JsonObject one ? [one] : [])
            .Where(d => d["@type"].Text()?.Split('/')[^1] == "Product").ToList();
        if (products is not [var product])
            throw new FormatException($"The page has {products.Count} products.");
        var offers = product["offers"] is JsonArray several ? several.OfType<JsonObject>().ToList() : product["offers"] is JsonObject offer ? [offer] : [];
        // At Dressup the address of the offer has one more number, and the address of the product has not.
        if (Plain(product["url"].Text() ?? offers.Select(o => o["url"].Text()).FirstOrDefault()) is not { } address || address != Plain(PathOf(list)))
            throw new FormatException("The page is about another product.");
        if (offers.Exists(o => o["priceCurrency"].Text() != "GEL") || offers.Select(o => o["price"].Number()).Distinct().ToList() is not [{ } price and >= ShopIngestor.LowestPrice and <= ShopIngestor.HighestPrice])
            throw new FormatException("The page does not have one price in GEL.");
        var stock = offers.Select(o => o["availability"].Text()?.Split('/')[^1]).ToList();
        return new([new("", "", price)
        {
            Stock = stock.Contains("InStock") ? ShopStock.InStock : stock.Contains("OutOfStock") || stock.Contains("SoldOut") ? ShopStock.SoldOut : ShopStock.Unknown,
        }], TotalPages: 1);
    }

    /// <summary>Without host, query and percent signs.</summary>
    private static string? Plain(string? address) =>
        address is null ? null : Uri.UnescapeDataString((Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" ? uri.AbsolutePath : address).Split('?', '#')[0]);

    /// <summary>Other data of the page can be broken. Without the product there is an error anyway.</summary>
    private static JsonNode? Parse(string data)
    {
        try
        {
            return JsonNode.Parse(data);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("""<script[^>]*application/ld\+json[^>]*>(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex Data();
}
