using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>
/// Used phones, laptops, tablets and watches with a warranty. One thing is a model with its memory and a grade, whatever its colour. What the site knows
/// beside the price (its price for dealers, the numbers of the single devices, where they lie) is never read, and its old price proves nothing.
/// robots.txt forbids every address with a question mark, so only the first page of each list is read. What has a price stands there first.
/// </summary>
internal sealed partial class BreezyConnector : IShopConnector
{
    private const string Site = "https://breezy.ge";

    public string SourceCode => SourceCodes.Breezy;

    /// <summary>Links of the pages of the site. No two of them have the same model, or its price would change with the colours of a list.</summary>
    public IReadOnlyList<ShopList> Lists { get; } =
    [
        .. new[]
        {
            "15", "15-pro", "15-pro-max", "15-plus", "16", "16-pro", "16-pro-max", "16-plus", "17", "17-pro", "17-pro-max", "14", "14-pro", "14-pro-max", "13-pro-max", "12-pro",
        }.Select((s, i) => new ShopList($"smartphone/vendor=apple/series=iphone-{s}", "phones", 19 + i)),
        new("smartphone/vendor=apple/series=iphone-air", "phones", 35),
        .. new[] { "s22", "s23", "s24", "s24-plus", "s25", "s25-ultra", "s26-ultra", "z-fold-6" }.Select(s => new ShopList($"smartphone/vendor=samsung/series=galaxy-{s}", "phones", 36)),
        .. new[] { "google", "honor", "xiaomi" }.Select(v => new ShopList($"smartphone/vendor={v}", "phones", 37)),
        .. new[] { "apple", "asus", "dell", "hp-inc", "lenovo", "msi" }.Select(v => new ShopList($"laptop/vendor={v}", "laptops", 38)),
        new("tablet/vendor=apple", "tablets", 39), new("smartwatch/vendor=apple", "smart-watches", 40),
    ];

    public string PathOf(ShopList list, int page) => "/en/" + list.Key;

    public ShopPage Read(ShopList list, int page, string body)
    {
        var cards = Cards.Split(body, "<div class=\"product_list_item");
        if (cards.Count == 0)
            throw new FormatException("The page has no cards.");
        // "Price forming" and "Not available" are normal here.
        var priced = cards.Where(c => !c.Contains("class=\"product_not_available\"")).ToList();
        var read = priced.ConvertAll(Offers);
        var drafts = read.OfType<List<ShopDraft>>().SelectMany(d => d).GroupBy(d => d.ExternalId).Select(g => g.OrderBy(d => d.Stock == ShopStock.SoldOut).ThenBy(d => d.Price).First()).ToList();
        return new(drafts, TotalPages: 1, Skipped: read.Count(d => d is null)) { Cut = priced.Count == cards.Count && Total().Match(body) is { Success: true } total && int.Parse(total.Groups[1].Value) > cards.Count };
    }

    /// <summary>One for each grade. Null: the card cannot be read. New devices have no grade, and here they are not read.</summary>
    private static List<ShopDraft>? Offers(string card)
    {
        if (Data().Match(card) is not { Success: true } data || Parse(WebUtility.HtmlDecode(data.Groups[1].Value)) is not { } product)
            return null;
        if (product["state"].Text() == "new")
            return [];
        if ((product["name_en"].Text(), product["category"].Text(), product["link"].Text(), product["grades"] as JsonObject) is not ({ } name, { } category, { } link, { } grades) || product["state"].Text() != "used")
            return null;
        var (model, vendor) = (UntilMemory().Match(name) is { Success: true } memory ? memory.Value : name, product["vendor"].Text());
        var plain = string.Join('-', ShopText.Words(model).SkipWhile((w, i) => i == 0 && w == vendor));
        var drafts = new List<ShopDraft>();
        foreach (var (grade, offer) in grades)
            if (offer.At("price").Number() is > 0 and var price)
                drafts.Add(new($"{plain}|{grade}", $"{model}, used, grade {grade}", price)
                {
                    ShopCode = SourceCodes.Breezy, Url = Cards.Link(Site, link), SiteKind = category, Brand = vendor, Condition = ShopCondition.Used,
                    Stock = offer.At("quantity").Number() switch { null => ShopStock.Unknown, <= 0 => ShopStock.SoldOut, _ => ShopStock.InStock },
                });
        return drafts;
    }

    private static JsonObject? Parse(string data)
    {
        try
        {
            return JsonNode.Parse(data) as JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("""data-mindbox-product='([^']*)'""")]
    private static partial Regex Data();

    /// <summary>"Apple iPhone 15 256 GB Blue", "MacBook Air 13" Intel Core i3, 8 GB, 256 GB, Space Gray": the colour is what comes after the last memory.</summary>
    [GeneratedRegex(@"^.*\d\s*[GT]B\b")]
    private static partial Regex UntilMemory();

    /// <summary>Of the list, also what is on pages that we may not ask for.</summary>
    [GeneratedRegex(""""pagination":\{[^}]*"total":(\d{1,6})[,}]"""")]
    private static partial Regex Total();
}
