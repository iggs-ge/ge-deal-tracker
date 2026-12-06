using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>Two supermarkets with the same kind of pages. One has the barcode in the name of the picture, the other at the end of the title.</summary>
/// <param name="slash">Between the number of the page and the question mark.</param>
internal sealed partial class ProductCardConnector(string sourceCode, string site, string slash, bool barcodeInTitle, ShopList[] lists) : IShopConnector
{
    private const string Offers = "Promo=1";

    public static readonly ProductCardConnector Europroduct = new(SourceCodes.Europroduct, "https://europroduct.ge", "", barcodeInTitle: false,
    [
        new(Offers, null, 9, 50),
        Category("135", "bread", 10, 5), Category("132", "food", 11, 10), Category("139", "food", 12, 29), Category("152", "food", 13, 10),
        Category("126", "food", 14, 20), Category("143", "snacks", 15, 10), Category("147", "coffee-tea", 16, 10), Category("145", "sweets", 17, 10),
        Category("130", "frozen", 18, 5), Category("140", "household", 19, 10), Category("146", "cleaning", 20, 10),
    ]);

    public static readonly ProductCardConnector Zgapari = new(SourceCodes.Zgapari, "https://online.zgapari.ge", "/", barcodeInTitle: true,
    [
        new(Offers, null, 8, 7, Daily: true),
        Category("236", "eggs", 9, 2),
        Category("232,331,338,339,332,344,345,346,348,349,333,350,352,334,335", "dairy", 10, 20),
        Category("145,146,147,148,149,150,151,152,153,154,373,375", "soft-drinks", 11, 13),
        Category("157,171,172,173,175", "washing", 12, 15),
    ]);

    private static ShopList Category(string numbers, string kind, int rank, int pages) => new("pcat_idIn=" + numbers, kind, rank, pages);

    public string SourceCode => sourceCode;

    public IReadOnlyList<ShopList> Lists => lists;

    public ShopList? ListOf(string url) => sourceCode == SourceCodes.Europroduct ? ProductPage.ListOf(site, url) : null;

    public string PathOf(ShopList list, int page) => $"/products{(page > 1 ? $"/page-{page}{slash}" : "")}?{list.Key.Replace(",", "%2c")}";

    public ShopPage Read(ShopList list, int page, string body)
    {
        var (drafts, skipped) = Cards.Read(Cards.Split(body, "js-product-item"), page, card => ToDraft(card, list));
        // The links at the side name pages of other categories. The page list is the last thing after the cards.
        var after = body[(body.LastIndexOf("js-product-item", StringComparison.Ordinal) is var at and >= 0 ? at : 0)..];
        var last = Cards.LastPage(Page().Matches(PageList().Match(after).Value));
        return new(drafts, page < last, last is null ? null : Math.Max(last.Value, page), skipped);
    }

    private ShopDraft? ToDraft(string card, ShopList list)
    {
        var (link, prices) = (Name().Match(card), Prices().Match(card).Groups[1].Value);
        if ((Cards.Text(link.Groups[3].Value), Cards.Amount(Cards.Text(New().Match(prices)))) is not ({ } title, { } price))
            return null;
        string? barcode;
        if (barcodeInTitle)
        {
            barcode = LastNumber().Match(title) is { Success: true } end ? end.Groups[1].Value : null;
            if (Barcode.Parse(barcode) is not null || barcode?.Length > 7)
                title = title[..^barcode!.Length].TrimEnd();
        }
        else
            barcode = Picture().Match(card) is { Success: true } picture ? picture.Groups[1].Value : null; // only the number, never the picture
        var category = list.Key.Split('=')[1];
        return new(link.Groups[2].Value, title, price)
        {
            ShopCode = sourceCode, Url = Cards.Link(site, link.Groups[1].Value), OldPrice = Cards.Amount(Cards.Text(Old().Match(prices))), Barcode = barcode,
            SiteKind = list.Key == Offers || category.Contains(',') ? null : category,
        };
    }

    [GeneratedRegex("""class="product-name">\s*<a\s[^>]*?href="([^"]*/products/product/([^"/?]+))"[^>]*>(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Name();

    [GeneratedRegex("""class="product-price">((?:\s*<span[^>]*>[^<]*</span>)+)""")]
    private static partial Regex Prices();

    /// <summary>Two prices stand next to each other, so the old one is known by its class.</summary>
    [GeneratedRegex("""<span(?:\s+class="new")?>(.*?)</span>""")]
    private static partial Regex New();

    [GeneratedRegex("""<span\s+class="old">(.*?)</span>""")]
    private static partial Regex Old();

    [GeneratedRegex("""(?<!\d)(\d{8,13})$""")]
    private static partial Regex LastNumber();

    /// <summary>A digit more than 13 is the number of the picture: 48601173800221.jpg.</summary>
    [GeneratedRegex("""<img[^>]+src="[^"]*?(?<!\d)(\d{13}(?=\d?\.)|\d{12}(?=\.)|\d{8}(?=\.))\d?\.\w+(?:\?[^"]*)?["]""")]
    private static partial Regex Picture();

    [GeneratedRegex("""<ul>.*?</ul>""", RegexOptions.Singleline)]
    private static partial Regex PageList();

    [GeneratedRegex("""/page-(\d{1,4})\b""")]
    private static partial Regex Page();
}
