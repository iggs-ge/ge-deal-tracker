using System.Net;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>Two shops for house and garden with the same shop software. Only one of them says what its price is for.</summary>
/// <param name="saysUnit">"/ც", "/მ2". Without it, floors and tiles are left out: nobody can know if it is for a piece or for a square metre.</param>
internal sealed partial class CsCartConnector(string sourceCode, string site, bool saysUnit, ShopList[] lists) : IShopConnector
{
    private const string SaleOfDomino = "products.on_sale", SaleOfGorgia = "sales";

    public static readonly CsCartConnector Domino = new(SourceCodes.Domino, "https://www.domino.com.ge", saysUnit: true,
        [new("products/ახალი-წელი-2026-ka", "new-year", 4, 30), new(SaleOfDomino, null, 5, 10)]);

    public static readonly CsCartConnector Gorgia = new(SourceCodes.Gorgia, "https://gorgia.ge", saysUnit: false,
        [new("sayofacxovrebo/sadgesaswaulo-nivtebi", "new-year", 5, 10, Daily: true), new(SaleOfGorgia, null, 6, 4, Daily: true)]);

    /// <summary>The own brands of the shop are no maker.</summary>
    private static readonly string[] OwnBrands = ["Domino", "Domino Christmas"];

    public string SourceCode => sourceCode;

    public IReadOnlyList<ShopList> Lists => lists;

    public ShopList? ListOf(string url) => ProductPage.ListOf(site, url);

    public string PathOf(ShopList list, int page) => list.Key switch
    {
        SaleOfDomino => $"/index.php?dispatch={SaleOfDomino}&items_per_page=128{(page > 1 ? $"&page={page}" : "")}",
        SaleOfGorgia => $"/ka/{SaleOfGorgia}/{(page > 1 ? $"?page={page}" : "")}",
        _ => $"{(sourceCode == SourceCodes.Gorgia ? "/ka" : "")}/{list.Key}/{(page > 1 ? $"page-{page}/" : "")}",
    };

    public ShopPage Read(ShopList list, int page, string body)
    {
        var all = Cards.Split(body, "<div class=\"ut2-gl__item");
        var cards = all.Where(c => saysUnit || !IsSoldByArea(c)).ToList();
        var (drafts, skipped) = all.Count > 0 && cards.Count == 0 ? ([], 0) : Cards.Read(cards, page, ToDraft);
        // "2 - 16": the pages that the list does not show one by one.
        var last = Cards.LastPage(Page().Matches(body).Concat(Range().Matches(body)));
        return new(drafts, NextPage().IsMatch(body), saysUnit && last is not null ? Math.Max(last.Value, page) : null, skipped);
    }

    private static bool IsSoldByArea(string card) => Area().IsMatch(Title().Match(card).Groups[2].Value);

    private ShopDraft? ToDraft(string card)
    {
        var link = Title().Match(card);
        if ((Cards.Text(Number().Match(card)), Cards.Text(link.Groups[2].Value), Cards.Amount(Cards.Text(Price().Match(card)))) is not ({ } id, { } title, { } price))
            return null;
        PriceFor? unit = !saysUnit ? PriceFor.Piece : Cards.Text(Unit().Match(card)) switch
        {
            "/ც" => PriceFor.Piece,
            "/მ2" or "/მ²" => PriceFor.M2,
            "/ნაკრ" => PriceFor.Set,
            _ => null,
        };
        if (unit is null)
            return null;
        var brand = Attribute(Brand().Match(card));
        return new(id, title, price, unit.Value)
        {
            ShopCode = sourceCode, Url = Cards.Link(site, link.Groups[1].Value), OldPrice = Cards.Amount(Cards.Text(OldPrice().Match(card))),
            SiteKind = Attribute(Kind().Match(card)), Brand = OwnBrands.Contains(brand) ? null : brand, Stock = StockOf(card),
            Place = card.Contains("მხოლოდ ფილიალში", StringComparison.Ordinal) ? ShopPlace.BranchOnly : ShopPlace.Online,
        };
    }

    private static string? Attribute(Match match) => match.Success && WebUtility.HtmlDecode(match.Groups[1].Value).Trim() is { Length: > 0 } text ? text : null;

    private static ShopStock StockOf(string card) =>
        Cards.Amount(Cards.Text(Pieces().Match(card))) is { } pieces ? pieces > 0 ? ShopStock.InStock : ShopStock.SoldOut
            : card.Contains("მარაგი იწურება", StringComparison.Ordinal) ? ShopStock.Low
            : card.Contains("მარაგშია", StringComparison.Ordinal) ? ShopStock.InStock
            : ShopStock.Unknown;

    /// <summary>Laminate, parquet, tiles.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:ლამინატ|ლამინირებული იატაკ|პარკეტ|ფილა(?!\p{L})|ფილები)")]
    private static partial Regex Area();

    [GeneratedRegex("""name="product_data\[(\d+)\]\[product_id\]""")]
    private static partial Regex Number();

    /// <summary>The order of the attributes is the same in both shops.</summary>
    [GeneratedRegex("""<a\s[^>]*?href="([^"]+)"[^>]*?class="product-title"[^>]*>(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""id="sec_discounted_price_\d+"[^>]*>(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex("""id="sec_list_price_\d+"[^>]*>(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex OldPrice();

    [GeneratedRegex("""class="domino_unit">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Unit();

    [GeneratedRegex("""class="gp_amount_product">(.*?)</bdi>""", RegexOptions.Singleline)]
    private static partial Regex Pieces();

    [GeneratedRegex("""data-cpga-cm="([^"]*)["]""")]
    private static partial Regex Kind();

    [GeneratedRegex("""data-cpga-brand="([^"]*)["]""")]
    private static partial Regex Brand();

    [GeneratedRegex("""data-ca-page="(\d{1,4})["]""")]
    private static partial Regex Page();

    [GeneratedRegex("""data-ca-page="\d+"[^>]*>\d+ - (\d{1,4})</a>""")]
    private static partial Regex Range();

    [GeneratedRegex("""<link rel="next"|ty-pagination__next[^>]*href=""")]
    private static partial Regex NextPage();
}
