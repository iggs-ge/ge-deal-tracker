using System.Net;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>
/// Sport clothes with article numbers. robots.txt forbids every address with a question mark, so only the first 18 products of each category are
/// read. Most categories are learned from the links of the first page of the site.
/// </summary>
internal sealed partial class TopsportConnector : IShopConnector
{
    private const string Site = "https://topsport.ge", Home = "/";
    private const int FullPage = 18;

    public string SourceCode => SourceCodes.Topsport;

    public IReadOnlyList<ShopList> Lists { get; } =
    [
        new("mamakatsis-qurtuki", "jackets", 3), new("qalis-qurtuki", "jackets", 4), new("qalis-tbili-qurtuki", "jackets", 5), new("sale", null, 6),
        new("mamakatsis-sportuli-fekhsatsmeli", "shoes", 7), new("qalis-sportuli-fekhsatsmeli", "shoes", 8), new("bavshvis-sportuli-fekhsatsmeli", "shoes", 9),
        new("chanta", "bags", 10), new("burti", "sport", 11), new("proteini", "fitness", 12), new(Home, null, 13, EveryDays: 7),
    ];

    public bool Learns => true;

    public ShopList? ListOf(string url) => ProductPage.ListOf(Site, url);

    public string PathOf(ShopList list, int page) => list.Key == Home ? Home : "/ka/products/" + Uri.EscapeDataString(list.Key);

    public ShopPage Read(ShopList list, int page, string body)
    {
        if (list.Key == Home)
        {
            var slugs = Category().Matches(WebUtility.HtmlDecode(body)).Select(m => m.Groups[1].Value).Distinct().ToList();
            return slugs.Count == 0 ? throw new FormatException("The page names no category.")
                : new([], TotalPages: 1) { NewLists = [.. slugs.Select(s => new ShopList(s, null, 0))] };
        }
        var cards = Cards.Split(body, "wire:key=\"prd-");
        // A category can be empty, and the page says it.
        var (drafts, skipped) = cards.Count == 0 && body.Contains("\"no-products-message\"") ? ([], 0) : Cards.Read(cards, page, ToDraft);
        return new(drafts, TotalPages: 1, Skipped: skipped) { Cut = cards.Count >= FullPage };
    }

    private static ShopDraft? ToDraft(string card)
    {
        var link = Title().Match(card);
        if ((Cards.Text(Number().Match(card)), Cards.Text(link.Groups[2].Value), Cards.Amount(Cards.Text(Price().Match(card)))) is not ({ } id, { } title, { } price))
            return null;
        var code = Cards.Text(Code().Match(card));
        return new(id, title, price)
        {
            ShopCode = SourceCodes.Topsport, Url = Cards.Link(Site, link.Groups[1].Value), OldPrice = Cards.Amount(Cards.Text(OldPrice().Match(card))),
            Brand = Cards.Text(Brand().Match(card)), MakerCode = code, ForWhom = WhomOf($"{Cards.Text(Group().Match(card))} {title}"),
        };
    }

    private static ShopAudience? WhomOf(string text)
    {
        // "მამაკაცის და ქალის" is for both.
        var (children, men, women) = (text.Contains("ბავშვ", StringComparison.Ordinal), text.Contains("მამაკაც", StringComparison.Ordinal), text.Contains("ქალ", StringComparison.Ordinal));
        return children ? ShopAudience.Children : men && women ? ShopAudience.Unisex : men ? ShopAudience.Men : women ? ShopAudience.Women : null;
    }

    [GeneratedRegex("""^wire:key="prd-(\d+)["]""")]
    private static partial Regex Number();

    [GeneratedRegex("""<h2[^>]*>\s*<a\s[^>]*?href="([^"]+)"[^>]*>(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""class="product-price">\s*<span>(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex("""class="old-price">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex OldPrice();

    [GeneratedRegex("""item_id:'([^'\\]+)'""")]
    private static partial Regex Code();

    [GeneratedRegex("""item_brand:'([^'\\]+)'""")]
    private static partial Regex Brand();

    [GeneratedRegex("""class="product-category">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Group();

    /// <summary>Without a question mark.</summary>
    [GeneratedRegex("""href="(?:https://topsport\.ge)?/ka/products/([\w-]+)["]""")]
    private static partial Regex Category();
}
