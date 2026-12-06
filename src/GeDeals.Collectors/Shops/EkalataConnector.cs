using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>The prices that 16 chains give to a site of the state. One page has all of them.</summary>
internal sealed partial class EkalataConnector : IShopConnector
{
    public string SourceCode => SourceCodes.Ekalata;

    public IReadOnlyList<ShopList> Lists { get; } = [new("ka", null, 0, Daily: true)];

    public string PathOf(ShopList list, int page) => "/ka";

    public ShopPage Read(ShopList list, int page, string body)
    {
        // The data is cut into many texts of scripts. Only together they are lines again.
        var lines = string.Concat(Part().Matches(body).Select(m => JsonSerializer.Deserialize<string>(m.Groups[1].Value))).Split('\n');
        var line = lines.FirstOrDefault(l => l.Contains("\"allProducts\"", StringComparison.Ordinal)) ?? throw new FormatException("The page has no list of products.");
        var data = (JsonNode.Parse(line[(line.IndexOf(':') + 1)..]) as JsonArray)?.ElementAtOrDefault(3);
        var rows = data.At("allProducts").Objects().ToList();
        if (rows.Count == 0 || rows.Count != data.At("totalDeals").Int())
            throw new FormatException("A part of the list is missing.");

        var read = rows.Select(r => (Row: r, Draft: ToDraft(r))).Where(r => r.Draft is not null).ToLookup(r => r.Draft!.ExternalId);
        // Rows with the same words: only the number of the site tells them apart. All of them get it, because their order can change.
        var drafts = read.SelectMany(same => same.Select(r => same.Count() == 1 ? r.Draft! : r.Draft! with { ExternalId = $"{same.Key}|{r.Row["id"].Text()}" })).ToList();
        return new(drafts, TotalPages: 1, Skipped: rows.Count - drafts.Count);
    }

    private static ShopDraft? ToDraft(JsonObject row)
    {
        if ((row["store_slug"].Text(), row["name_ka"].Text(), row["price_new"].Number()) is not ({ } store, { } title, { } price))
            return null;
        var (amount, unit) = (row["quantity"].Number(), row["unit"].Text());
        // Nobody knows if the number stays when the next offer begins. The words do.
        var key = string.Join('|', new[] { store, row["brand_ka"].Text(), title, row["quantity"].Text(), unit }.Select(t => ShopText.Join(ShopText.Words(t))));
        return new(key, title, price)
        {
            ShopCode = store, Url = $"https://ekalata.gov.ge/ka/stores/{Uri.EscapeDataString(store)}", OldPrice = row["price_old"].Number(),
            OfferFrom = Day(row["valid_from"]), OfferUntil = Day(row["valid_date"]), SiteKind = row["category_slug"].Text(),
            Brand = row["brand_en"].Text() ?? row["brand_ka"].Text(), SizeAmount = amount, SizeUnit = unit, Place = ShopPlace.ChainOffer,
        };
    }

    private static DateOnly? Day(JsonNode? node) =>
        DateOnly.TryParseExact(node.Text(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    [GeneratedRegex("""self\.__next_f\.push\(\[1,("[^"\\]*(?:\\.[^"\\]*)*")\]\)""", RegexOptions.Singleline)]
    private static partial Regex Part();
}
