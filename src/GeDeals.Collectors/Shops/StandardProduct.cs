using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// One product from the standard data of a page: JSON-LD of schema.org, or the price tags of OpenGraph. Seller, author, reviews, description and
/// pictures have no field here. The number of the shop (sku) is not read either: nobody knows if it is one of the maker.
/// </summary>
/// <param name="Category">The last part of the category, for the guess of the kind.</param>
internal sealed partial record StandardProduct(string Title, decimal Price, string? Brand, string? Barcode, string? MakerCode, string? Category, ShopStock Stock)
{
    public const string NoProduct = "noProduct", SeveralProducts = "severalProducts", NoPrice = "noPrice", SeveralPrices = "severalPrices", OtherCurrency = "otherCurrency",
        Used = "used", NotVisible = "notVisible";

    /// <returns>The product, or the reason why there is none.</returns>
    public static (StandardProduct? Product, string? Problem) Read(
        Uri page, IReadOnlyList<JsonObject> items, IReadOnlyDictionary<string, string> meta, IReadOnlyList<ShopShownDto> shown)
    {
        var products = items.SelectMany(All).Where(i => Is(i, "Product")).ToList();
        // The same product can stand there twice. Two different ones are a list, and no shop has its prices in there.
        if (products.Select(p => p["name"].Text()).Distinct().Count() > 1)
            return (null, SeveralProducts);
        var (product, problem) = products.Count > 0 ? FromData(page, products[0]) : FromTags(page, meta);
        if (product is null)
            return (null, problem);
        // The data can be older than the page, and then it still has the price that is crossed out now.
        var main = shown.Where(s => !s.Monthly && !s.CrossedOut && s.Amount > 0).GroupBy(s => s.LetterSize).MaxBy(g => g.Key)?.Select(s => s.Amount).Distinct().ToList();
        return main is null ? (null, NotVisible) : main.Count > 1 ? (null, SeveralPrices) : main[0] == product.Price ? (product, null) : (null, NotVisible);
    }

    /// <summary>Also inside "@graph".</summary>
    private static IEnumerable<JsonObject> All(JsonObject item) => item["@graph"] is JsonArray graph ? graph.OfType<JsonObject>() : [item];

    /// <summary>"Product", "http://schema.org/Product", or a list with one of them.</summary>
    private static bool Is(JsonObject item, string type) =>
        (item["@type"] is JsonArray types ? types.Select(t => t.Text()) : [item["@type"].Text()]).Any(t => t?.Split('/')[^1] == type);

    private static (StandardProduct?, string?) FromData(Uri page, JsonObject product)
    {
        if (Plain(product["name"].Text()) is not { } title)
            return (null, NoProduct);
        // Every size can be an offer of its own, and several shops can stand inside one offer.
        var offers = List(product["offers"]).SelectMany(o => o["offers"] is { } inner ? List(inner) : [o]).ToList();
        if (offers.Append(product).Any(o => o["itemCondition"].Text() is { } condition && !IsNew(condition)))
            return (null, Used);
        var prices = offers.SelectMany(o => new[] { o["price"], o["lowPrice"], o["highPrice"], o.At("priceSpecification", "price") }).Select(p => p.Number() ?? Amount(p.Text())).Where(p => p > 0).Distinct().ToList();
        if (prices.Count != 1)
            return (null, prices.Count == 0 ? NoPrice : SeveralPrices);
        if (offers.Any(o => !IsGel((o["priceCurrency"] ?? o.At("priceSpecification", "priceCurrency")).Text())))
            return (null, OtherCurrency);
        var brand = product["brand"] is JsonArray brands ? brands.FirstOrDefault() : product["brand"];
        var stock = offers.Select(o => o["availability"].Text()?.Split('/')[^1]).ToList();
        // "Joggers | TOPSPORT.GE" is the title of the page.
        if (title.Split(" | ") is [var first, .. var rest] && rest.Any(r => r.Contains(page.IdnHost.Split('.')[^2], StringComparison.OrdinalIgnoreCase)))
            title = first.Trim();
        return (new(title, prices[0]!.Value, BrandOf(page, Plain(brand.At("name").Text() ?? brand.Text()), offers.Select(o => o.At("seller", "name").Text())),
            new[] { "gtin13", "gtin", "gtin12", "gtin14", "gtin8" }.Select(f => product[f].Text()).FirstOrDefault(g => g is not null),
            Plain(product["mpn"].Text()), Plain(product["category"].Text()?.Split('>')[^1]),
            stock.Contains("InStock") ? ShopStock.InStock : stock.Contains("OutOfStock") || stock.Contains("SoldOut") ? ShopStock.SoldOut : ShopStock.Unknown), null);
    }

    private static IEnumerable<JsonObject> List(JsonNode? node) => node is JsonArray list ? list.OfType<JsonObject>() : node is JsonObject one ? [one] : [];

    private static (StandardProduct?, string?) FromTags(Uri page, IReadOnlyDictionary<string, string> meta)
    {
        string? Tag(string name) => Plain(meta.GetValueOrDefault(name));
        if (Tag("og:title") is not { } title || Tag("product:price:amount") is not { } amount)
            return (null, NoProduct);
        if (Tag("product:condition") is { } condition && !IsNew(condition))
            return (null, Used);
        if (!IsGel(Tag("product:price:currency")))
            return (null, OtherCurrency);
        if (Amount(amount) is not { } price)
            return (null, NoPrice);
        return (new(title, price, BrandOf(page, Tag("product:brand"), []), null, null, null,
            Tag("product:availability")?.Replace(" ", "").ToLowerInvariant() switch { "instock" => ShopStock.InStock, "outofstock" => ShopStock.SoldOut, _ => ShopStock.Unknown }), null);
    }

    /// <summary>"New", "NewCondition", "https://schema.org/NewCondition".</summary>
    private static bool IsNew(string condition) =>
        condition.Equals("new", StringComparison.OrdinalIgnoreCase) || condition.EndsWith("NewCondition", StringComparison.OrdinalIgnoreCase);

    private static bool IsGel(string? currency) => currency is null || currency.Equals("GEL", StringComparison.OrdinalIgnoreCase);

    /// <summary>In "1,299.00" the comma stands between the thousands. "1,299" can be both, so it is no price.</summary>
    private static decimal? Amount(string? text) =>
        text is null || ThousandOrSmall().IsMatch(text) ? null : Cards.Amount(Thousands().IsMatch(text) ? text.Replace(",", "") : text);

    /// <summary>Some shops write themselves there, or the company that brings the goods to Georgia.</summary>
    private static string? BrandOf(Uri page, string? brand, IEnumerable<string?> sellers)
    {
        if (brand is null || Company().IsMatch(brand) || sellers.Any(s => brand.Equals(s?.Trim(), StringComparison.OrdinalIgnoreCase)))
            return null;
        var own = string.Concat(brand.ToLowerInvariant().Where(char.IsLetterOrDigit));
        return page.IdnHost.Split('.').Any(part => part.Replace("-", "") == own) || own == page.IdnHost.Replace(".", "") ? null : brand;
    }

    private static string? Plain(string? text) => text is null ? null : Cards.Text(WebUtility.HtmlDecode(text));

    [GeneratedRegex(@"^\s*\d{1,3}(?:,\d{3})+\.\d{1,2}(?!\d)")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"^\s*\d{1,3},\d{3}(?![\d.])")]
    private static partial Regex ThousandOrSmall();

    /// <summary>Limited company and the like, in Georgian and English.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:შპს|სს|ი/მ|llc|ltd|jsc)(?!\p{L})", RegexOptions.IgnoreCase)]
    private static partial Regex Company();
}
