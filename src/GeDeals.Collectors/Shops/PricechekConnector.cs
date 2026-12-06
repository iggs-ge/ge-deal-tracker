using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>A site that compares the prices of shops for electronics. Its cards are prices of those shops, so "Seen on pricechek.ge" stands at each.</summary>
internal sealed partial class PricechekConnector : IShopConnector
{
    private const string Site = "https://pricechek.ge", ProductKey = "p/";

    public string SourceCode => SourceCodes.Pricechek;

    public IReadOnlyList<ShopList> Lists { get; } = [new("c/discounts", "tech", 7, Daily: true, Partial: true)];

    /// <summary>The page of one product has its price in every shop, so it says more than the list.</summary>
    public ShopList? ListOf(string url) =>
        Link().Match(url) is { Success: true } link ? new(ProductKey + link.Groups[1].Value, null, 8, OfProduct: true) : null;

    public string PathOf(ShopList list, int page) => "/en/" + list.Key;

    public ShopPage Read(ShopList list, int page, string body)
    {
        if (list.Key.StartsWith(ProductKey, StringComparison.Ordinal))
            return ReadProduct(body);
        var found = new List<(string Section, string Card)>();
        foreach (var section in Cards.Split(body, "<section"))
            found.AddRange(Cards.Split(section, "<a class=\"card\"").Select(c => (SectionOf(Cards.Text(Heading().Match(section))), c.Split("</a>")[0])));
        // "Biggest discounts" repeats cards of the other sections, which also say what the thing is.
        var sections = found.Where(f => f.Section != "Biggest discounts").ToLookup(f => Link().Match(f.Card).Groups[2].Value, f => f.Section);
        var (drafts, skipped) = Cards.Read([.. found.Select(f => f.Card)], page, card => ToDraft(card, sections[Link().Match(card).Groups[2].Value].FirstOrDefault()));
        return new(drafts, TotalPages: 1, Skipped: skipped);
    }

    /// <summary>"Phones &amp; gadgets: discounts".</summary>
    private static string SectionOf(string? heading) => (heading ?? "").Split(':')[0];

    private static ShopDraft? ToDraft(string card, string? section)
    {
        var link = Link().Match(card);
        if (!link.Success || (Cards.Text(Shop().Match(card)), Cards.Text(Title().Match(card)), Amount(Cards.Text(Price().Match(card)))) is not ({ } shop, { } title, { } price))
            return null;
        return Draft(link, shop, title, price) with { OldPrice = Amount(Cards.Text(Was().Match(card))), SiteKind = section };
    }

    private static ShopDraft Draft(Match link, string shop, string title, decimal price) => new($"{link.Groups[2].Value}|{shop}", title, price)
    {
        ShopName = shop, Url = Cards.Link(Site, "/en/p/" + link.Groups[1].Value), Place = ShopPlace.SeenOnPricechek, Stock = ShopStock.InStock,
    };

    /// <summary>The "seller" of this page is a shop with a site of its own, see <see cref="ShopPage.ShopLinks"/>.</summary>
    private static ShopPage ReadProduct(string body)
    {
        var product = Script().Matches(body).Select(m => JsonNode.Parse(m.Groups[1].Value) as JsonObject).FirstOrDefault(j => j.At("@type").Text() == "Product")
            ?? throw new FormatException("The page has no product.");
        var link = Link().Match(product["url"].Text() ?? "");
        if (!link.Success || product["name"].Text() is not { } title)
            throw new FormatException("The product has no address or name.");
        var offers = product.At("offers", "offers").Objects().ToList();
        var section = Cards.Text(Crumb().Match(body));
        // Only that it is reduced. The amount is a word of the shop, and no earlier price.
        var reduced = Cards.Split(body, "class=\"compare-item\"").Where(r => r.Contains("class=\"compare-was\"")).Select(r => Cards.Text(Shop().Match(r))).ToHashSet();
        var drafts = new List<ShopDraft>();
        var links = new Dictionary<string, string?>();
        foreach (var offer in offers)
            if (offer["priceCurrency"].Text() == "GEL" && (offer.At("seller", "name").Text(), offer["price"].Number()) is ({ } shop, { } price))
            {
                links[shop] = offer["url"].Text();
                drafts.Add(Draft(link, shop, title, price) with
                {
                    Brand = product.At("brand", "name").Text(), SiteKind = section, SaysNoOldPrice = true, Reduced = reduced.Contains(shop),
                    ShopRef = offer["url"].Text() is { } page && AtAlta().Match(page) is { Success: true } alta ? $"{SourceCodes.Alta}:{alta.Groups[1].Value}" : null,
                    Stock = offer["availability"].Text()?.EndsWith("InStock", StringComparison.Ordinal) == true ? ShopStock.InStock : ShopStock.Unknown,
                });
            }
        return new([.. drafts.DistinctBy(d => d.ExternalId)], TotalPages: 1, Skipped: offers.Count - drafts.Count) { ShopLinks = links };
    }

    /// <summary>Here the comma stands between the thousands: "2,399 ₾", "1,199.99 ₾".</summary>
    private static decimal? Amount(string? text) => Cards.Amount(text?.Replace("was", "", StringComparison.Ordinal).Replace(",", ""));

    [GeneratedRegex("""/en/p/([\w-]*?(v[0-9a-f]{8,}))(?![\w-])""")]
    private static partial Regex Link();

    /// <summary>The address there ends with the number that Alta has for it.</summary>
    [GeneratedRegex(@"^https://(?:www\.)?alta\.ge/[^?#]*-p(\d+)/?(?:[?#]|$)")]
    private static partial Regex AtAlta();

    [GeneratedRegex("""<h2[^>]*>(.*?)</h2>""", RegexOptions.Singleline)]
    private static partial Regex Heading();

    [GeneratedRegex("""class="store-name">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Shop();

    [GeneratedRegex("""class="card-title"[^>]*>(.*?)</h3>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""class="price">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex("""class="card-was">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Was();

    [GeneratedRegex("""<script type="application/ld\+json">(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex Script();

    [GeneratedRegex("""<a href="/en/c/[^"]+">(.*?)</a></li>""", RegexOptions.Singleline)]
    private static partial Regex Crumb();
}
