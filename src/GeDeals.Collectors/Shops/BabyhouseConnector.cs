using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>LEGO, toys and New Year goods. A LEGO title ends with the number of the set, which is the same in every shop.</summary>
internal sealed partial class BabyhouseConnector : IShopConnector
{
    private const string Site = "https://babyhouse.ge", Lego = "LEGO";

    public string SourceCode => SourceCodes.Babyhouse;

    public IReadOnlyList<ShopList> Lists { get; } =
        [new("saaxalwlo", "new-year", 16, 5, Daily: true), new("satamashoebi", "toys", 17, 10), new("lego", "toys", 18, 80)];

    public string PathOf(ShopList list, int page) => $"/categories/{list.Key}{(page > 1 ? $"?page={page}" : "")}";

    public ShopPage Read(ShopList list, int page, string body)
    {
        var (drafts, skipped) = Cards.Read([.. Cards.Split(body, "<article").Select(c => c.Split("</article>")[0]).Where(c => c.Contains("data-product-availability"))], page, ToDraft);
        var last = Page().Matches(body).Where(m => m.Groups["list"].Value == list.Key).Select(m => int.Parse(m.Groups["page"].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(1).Max();
        return new(drafts, page < last, Math.Max(last, page), skipped);
    }

    private static ShopDraft? ToDraft(string card)
    {
        var link = Title().Match(card);
        if ((Cards.Text(link.Groups[3].Value), Cards.Amount(Cards.Text(Price().Match(card)))) is not ({ } title, { } price))
            return null;
        var set = title.StartsWith(Lego + " ", StringComparison.OrdinalIgnoreCase) ? Cards.Text(Set().Match(title)) : null;
        return new(Uri.UnescapeDataString(link.Groups[2].Value), title, price)
        {
            ShopCode = SourceCodes.Babyhouse, Url = Cards.Link(Site, link.Groups[1].Value), OldPrice = Cards.Amount(Cards.Text(OldPrice().Match(card))),
            Brand = title.StartsWith(Lego + " ", StringComparison.OrdinalIgnoreCase) ? Lego : null, MakerCode = set,
            Stock = Availability().Match(card).Groups[1].Value switch { "in-stock" => ShopStock.InStock, "out-of-stock" => ShopStock.SoldOut, _ => ShopStock.Unknown },
        };
    }

    [GeneratedRegex("""<h3[^>]*>\s*<a\s[^>]*?href="([^"]*/products/([^"/?#]+))"[^>]*>(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""data-product-current-price[^>]*>(.*?₾)""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex("""data-product-old-price[^>]*>(.*?)</del>""", RegexOptions.Singleline)]
    private static partial Regex OldPrice();

    [GeneratedRegex("""data-product-availability="([^"]*)["]""")]
    private static partial Regex Availability();

    [GeneratedRegex(@"\s(\d{4,7})$")]
    private static partial Regex Set();

    [GeneratedRegex("""/categories/(?<list>[\w-]+)\?page=(?<page>\d{1,4})""")]
    private static partial Regex Page();
}
