using System.Net;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>
/// Clothes and shoes with brand, article number and sizes. The shop has thousands of pages, so its lower prices are read, and of New Year everything:
/// together never more than one round of 6 days allows.
/// </summary>
internal sealed partial class DressupConnector : IShopConnector
{
    private const string Site = "https://dressup.ge", OnlyReduced = "ფასდაკლებული=1";

    /// <summary>The lists of chosen kinds share these.</summary>
    private const int PagesOfChosen = 35;

    public string SourceCode => SourceCodes.Dressup;

    public IReadOnlyList<ShopList> Lists { get; } =
    [
        new("22-ქურთუკი-პალტო", "jackets", 2, 10),
        new("1518-ქურთუკი-პალტო", "jackets", 3, 10),
        new("10-kalis-fexsacmeli", "shoes", 4, 20),
        new("11-kacis-fexsacmeli", "shoes", 5, 20),
        new("30328-ახალი-წელი" + ShopReader.WithoutFilter, "new-year", 6, 30),
        new("12-bavshvis-fexsacmeli", "shoes", 7, 15),
        new("9-bavshvis-tansacmeli", "clothes", 8, 25),
        new("1403-სათამაშოები", "toys", 9, 15),
        new("7-qalis-tansacmeli", "clothes", 10, PagesOfChosen, OnlyWhenChosen: true),
        new("8-კაცის-ტანსაცმელი", "clothes", 11, PagesOfChosen, OnlyWhenChosen: true),
        new("54-qalis-chanta", "bags", 12, PagesOfChosen, OnlyWhenChosen: true),
        new("6265-sakhli", "home-garden", 13, PagesOfChosen, OnlyWhenChosen: true),
        new("7767-sunamo", "perfume", 14, PagesOfChosen, OnlyWhenChosen: true),
    ];

    private static bool IsFiltered(ShopList list) => !list.Key.EndsWith(ShopReader.WithoutFilter, StringComparison.Ordinal);

    private static ShopAudience? AudienceOf(string key) => key.Split('-')[0] switch
    {
        "22" or "10" or "7" or "54" => ShopAudience.Women,
        "1518" or "11" or "8" => ShopAudience.Men,
        "9" or "12" => ShopAudience.Children,
        _ => null,
    };

    public ShopList? ListOf(string url) => ProductPage.ListOf(Site, url);

    public string PathOf(ShopList list, int page)
    {
        var filtered = IsFiltered(list);
        var query = new[] { filtered ? OnlyReduced : null, page > 1 ? $"page={page}" : null }.OfType<string>().ToList();
        return $"/ka/{(filtered ? list.Key : list.Key[..^ShopReader.WithoutFilter.Length])}{(query.Count > 0 ? "?" + string.Join('&', query) : "")}";
    }

    public ShopPage Read(ShopList list, int page, string body)
    {
        var start = body.IndexOf("js-product-list", StringComparison.Ordinal);
        var cards = start < 0 ? [] : Cards.Split(body[start..], "<article").Select(c => c.Split("</article>")[0]).ToList();
        var (drafts, skipped) = Cards.Read(cards, page, card => ToDraft(card, AudienceOf(list.Key)));
        var last = Cards.LastPage(Page().Matches(WebUtility.HtmlDecode(body)));
        return new(drafts, page < last, last is null ? null : Math.Max(last.Value, page), skipped)
        {
            NoFilter = page == 1 && IsFiltered(list) && drafts.Count(d => d.OldPrice is not null) * 2 < drafts.Count,
        };
    }

    private static ShopDraft? ToDraft(string card, ShopAudience? whom)
    {
        var link = Title().Match(card);
        if ((Cards.Text(Number().Match(card)), Cards.Text(link.Groups[2].Value), Cards.Amount(Cards.Text(Price().Match(card)))) is not ({ } id, { } title, { } price))
            return null;
        var sizes = Size().Matches(Sizes().Match(card).Value).Select(m => (Name: Cards.Text(m.Groups[2].Value), InStock: !m.Groups[1].Value.Contains("unavailable", StringComparison.Ordinal)))
            .Where(s => s.Name is not null).Select(s => new ShopItemSize(s.Name!, s.InStock)).ToList();
        return new(id, title, price)
        {
            ShopCode = SourceCodes.Dressup, Url = Cards.Link(Site, link.Groups[1].Value), OldPrice = Cards.Amount(Cards.Text(Regular().Match(card))),
            SiteKind = Cards.Text(Kind().Match(card)), Brand = Cards.Text(Brand().Match(card)), MakerCode = Cards.Text(Reference().Match(card)), ForWhom = whom,
            Stock = sizes.Count == 0 ? ShopStock.Unknown : sizes.Exists(s => s.InStock == true) ? ShopStock.InStock : ShopStock.SoldOut,
            Sizes = [.. sizes.Where(s => s.Name != "ერთი ზომა").DistinctBy(s => s.Name)], // "one size"
        };
    }

    [GeneratedRegex("""data-id-product="(\d+)[^\d]""")]
    private static partial Regex Number();

    [GeneratedRegex("""product-title">\s*<a\s[^>]*?href="([^"]+)"[^>]*>(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""class="product-price"\s+content="([\d.]+)[^\d.]""")]
    private static partial Regex Price();

    [GeneratedRegex("""class="regular-price[^"]*">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Regular();

    [GeneratedRegex("""class="product-category-name[^"]*">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Kind();

    [GeneratedRegex("""class="product-brand[^"]*">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Brand();

    [GeneratedRegex("""class="product-reference[^"]*">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Reference();

    [GeneratedRegex("""iqitsizeguide-avaiable-sizes.*?</div>""", RegexOptions.Singleline)]
    private static partial Regex Sizes();

    [GeneratedRegex("""<span([^>]*)>(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Size();

    [GeneratedRegex("""[?&]page=(\d{1,4})\b""")]
    private static partial Regex Page();
}
