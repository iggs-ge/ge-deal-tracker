using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>2 Nabiji shows the first 24 products of a category and has no second page, so the smallest categories are read.</summary>
internal sealed partial class NabijiConnector : IShopConnector
{
    private const string Site = "https://2nabiji.ge";
    private const int FullPage = 24;

    private static readonly string[] Tobacco = ["thambaqos-natsarmi-102", "hithsi", "thuthuni", "eleqtro-sigareti-103"];

    public string SourceCode => SourceCodes.Nabiji;

    /// <summary>What people buy every week. The site writes one of them with a Cyrillic letter. All others are learned.</summary>
    public IReadOnlyList<ShopList> Lists { get; } =
        [.. new[] { "skhva-rdzis-natsarmi", "thethri", "shavi", "kverсkhi", "karaqi-52", "kola", "bostneuli", "matsoni-50", "arazhani-49" }
            .Select(slug => new ShopList(slug, KindOf(slug), 1, Daily: true))];

    public bool Learns => true;

    private static string? KindOf(string slug) => ShopKinds.Of(SourceCodes.Nabiji, slug, "").Code is var kind && kind != ShopKinds.Other ? kind : null;

    public string PathOf(ShopList list, int page) => "/ge/category/" + Uri.EscapeDataString(list.Key);

    public ShopPage Read(ShopList list, int page, string body)
    {
        var data = Json.ParseNextData(body).At("props", "pageProps");
        var rows = data.At("products").Objects().ToList();
        var drafts = rows.Select(r => ToDraft(r, list.Key)).OfType<ShopDraft>().ToList();
        return new(drafts, TotalPages: 1, Skipped: rows.Count - drafts.Count) { Cut = rows.Count >= FullPage, NewLists = Smallest(data.At("categories")) };
    }

    /// <summary>The tree stands there in pieces, and a part of it twice. A category that is nobody's parent has the products.</summary>
    private static List<ShopList> Smallest(JsonNode? categories)
    {
        var all = new Dictionary<string, (string? Parent, string Slug)>();
        void Collect(JsonNode? nodes)
        {
            foreach (var node in (nodes as JsonArray ?? []).OfType<JsonObject>())
            {
                if ((node["_id"].Text(), node["nameSlug"].Text()) is ({ } id, { } slug))
                    all.TryAdd(id, (node["parent"].Text(), slug));
                Collect(node["children"]);
            }
        }
        Collect(categories);
        var parents = all.Values.Select(c => c.Parent).ToHashSet();
        return [.. all.Where(c => !parents.Contains(c.Key)).Select(c => c.Value.Slug).Distinct().Except(Tobacco).Select(slug => new ShopList(slug, KindOf(slug), 0))];
    }

    private static ShopDraft? ToDraft(JsonObject row, string category)
    {
        if ((row["_id"].Text(), row["title"].Text(), row.At("stock", "price").Number()) is not ({ } id, { } title, { } price))
            return null;
        // "loyaltyDiscount" is for points of the card, so it is nobody's price.
        var offer = row["discount"] as JsonObject;
        var reduced = offer.At("price").Number();
        return new(id, title, reduced ?? price)
        {
            ShopCode = SourceCodes.Nabiji, OldPrice = reduced is null ? null : price, OfferUntil = reduced is null ? null : LastDay(offer.At("dateTo").Text()),
            Url = row["nameSlug"].Text() is { } slug ? Cards.Link(Site, "/ge/product/" + Uri.EscapeDataString(slug)) : null,
            SiteKind = category, Barcode = row["barCode"].Text(), Brand = Cards.Text(Quoted().Match(title)),
            Place = reduced is not null && offer.At("isOnlineOnly").Flag() == true ? ShopPlace.OnlineOnly : ShopPlace.Online,
            Stock = row.At("totalStock").Number() switch { null => ShopStock.Unknown, <= 0 => ShopStock.SoldOut, _ => ShopStock.InStock },
        };
    }

    /// <summary>An offer ends at midnight, which is already the next day.</summary>
    private static DateOnly? LastDay(string? dateTo) =>
        DateTimeOffset.TryParse(dateTo, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var end) ? TbilisiTime.DayOf(end.AddSeconds(-1)) : null;

    [GeneratedRegex("""["„“]([^"„“”]+)["“”]""")]
    private static partial Regex Quoted();
}
