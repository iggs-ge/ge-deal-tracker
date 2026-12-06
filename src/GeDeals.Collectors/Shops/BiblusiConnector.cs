using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>Books, toys and presents with a lower price. The newest pages come every day. Names of authors are not read.</summary>
internal sealed partial class BiblusiConnector : IShopConnector
{
    private const string Presents = "presents";
    private const int NewestPages = 5;

    public string SourceCode => SourceCodes.Biblusi;

    public IReadOnlyList<ShopList> Lists { get; } = [new("newest", Presents, 6, NewestPages, Daily: true, GoesOn: true), new("rest", Presents, 7, 80, FirstPage: NewestPages + 1)];

    public string PathOf(ShopList list, int page) => $"/discounts?page={page}";

    public ShopPage Read(ShopList list, int page, string body)
    {
        var (drafts, skipped) = Cards.Read(Cards.Split(body, "<a href=\"/products/").Where(c => Number().IsMatch(c)).ToList(), page, ToDraft);
        var last = Cards.LastPage(Page().Matches(body));
        return new(drafts, last is null ? drafts.Count > 0 : page < last, last is null ? null : Math.Max(last.Value, page), skipped);
    }

    private static ShopDraft? ToDraft(string card)
    {
        var id = Number().Match(card).Groups[1].Value;
        if ((Cards.Text(Title().Match(card)), Cards.Amount(Cards.Text(Price().Match(card)))) is not ({ } title, { } price))
            return null;
        return new(id, title, price)
        {
            ShopCode = SourceCodes.Biblusi, Url = "https://biblusi.ge/products/" + id, OldPrice = Cards.Amount(Cards.Text(OldPrice().Match(card))),
        };
    }

    [GeneratedRegex("""^<a href="/products/(\d+)["]""")]
    private static partial Regex Number();

    [GeneratedRegex("""<acronym title="([^"]+)["]""")]
    private static partial Regex Title();

    [GeneratedRegex("""class="text-primary font-weight-700"[^>]*>(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex("""__discount-text"[^>]*>(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex OldPrice();

    [GeneratedRegex("""href="/discounts\?page=(\d{1,4})["]""")]
    private static partial Regex Page();
}
