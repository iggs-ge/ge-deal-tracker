using System.Text.Json.Nodes;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// myhome.ge real estate for sale: JSON inside the result pages. The filters sent are the ones the site uses in its own links
/// (deal_types, real_estate_types, cities), one value each. Districts are only filtered locally.
/// </summary>
internal sealed class MyHomeConnector : ISiteConnector
{
    private const string Pages = "https://www.myhome.ge/udzravi-qoneba/";

    private static readonly string[] Fields =
    [
        "id", "deal_type_id", "real_estate_type_id", "status_id", "dynamic_title~", "area", "area_type_id", "room~", "bedroom",
        "floor", "total_floors", "city_id", "city_name~", "district_id", "district_name~", "urban_id", "urban_name~",
        "price.1.price_total", "price.2.price_total", "price.3.price_total", "price_negotiable", "currency_id", "statement_currency_id",
        "last_updated", "is_vip", "is_vip_plus", "is_super_vip", "is_promoted", "has_color",
    ];

    private static readonly Dictionary<string, int> TypeIds = new()
    {
        ["flat"] = 1, ["house"] = 2, ["cottage"] = 3, ["land"] = 4, ["commercial"] = 5, ["hotel"] = 6,
    };

    public string SourceCode => SourceCodes.MyHome;
    public string IdField => "id";
    public int PageSize => 24;

    public IEnumerable<SiteOption> BuiltInOptions =>
    [
        new(Categories.RealEstate, "city", "თბილისი", "1"),
        new(Categories.RealEstate, "city", "ბათუმი", "15"),
    ];

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var url = $"{Pages}?deal_types=1";
        if (query.SiteCategory is { } category)
            url += $"&real_estate_types={category}";
        else if (query.Values("propertyType") is [var type] && TypeIds.TryGetValue(type, out var typeId))
            url += $"&real_estate_types={typeId}";
        if (query.SingleSiteValue("city") is { } city)
            url += $"&cities={city}";
        return SiteValues.Get($"{url}&order_by=create_date&sequence=desc&page={query.Page}");
    }

    public SitePage ReadList(string body)
    {
        var queries = Json.ParseNextData(body).At("props", "pageProps", "dehydratedState", "queries").Objects();
        var list = queries.FirstOrDefault(q => q["queryKey"] is JsonArray key
            && key.Count > 1 && key[0].Text() == "statements" && key[1].Text() == "list");
        // The page does not say how many results there are.
        return new SitePage(list.At("state", "data", "data", "data").Objects().Select(Scrub).ToList(), null, null);
    }

    public JsonObject? ReadPageItem(JsonObject source) => Scrub(source);

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        var id = SiteValues.Required(item["id"].Id(), "id");
        var title = SiteValues.Required(item["dynamic_title"].Text(), "dynamic_title");
        var prices = item["price"] as JsonObject ?? throw new FormatException("price is missing.");
        // Here 1 is GEL and 2 is USD, unlike on myauto and mymarket.
        var currencyId = item["statement_currency_id"].Int() ?? item["currency_id"].Int();
        var currency = currencyId switch { 1 => "GEL", 2 => "USD", 3 => "EUR", _ => null };
        var price = SiteValues.Price(prices.At($"{currencyId}", "price_total").Number());
        var type = TypeIds.FirstOrDefault(t => t.Value == item["real_estate_type_id"].Int()).Key;
        var city = item["city_name"].Text();
        var district = item["urban_name"].Text() ?? item["district_name"].Text();
        var area = SiteValues.Positive(item["area"].Number());

        var options = new List<SiteOption>();
        if (city is not null && item["city_id"].Id() is { } cityId)
        {
            options.Add(new(Categories.RealEstate, "city", city, cityId));
            if (item["urban_name"].Text() is { } urban && item["urban_id"].Id() is { } urbanId)
                options.Add(new(Categories.RealEstate, "district", urban, urbanId, city));
        }

        return new ListingDraft
        {
            ExternalId = id,
            Url = $"{Pages}{item["_slug"].Text() ?? "iyideba"}-{id}/",
            Title = title,
            Category = Categories.RealEstate,
            // 2 rent, 3 pledge, 7 daily, 9 pledge, 10 lease. 8 (sale or exchange) is left out: our sale pages do not contain it.
            DealType = item["deal_type_id"].Int() switch { 1 => DealType.Sale, 2 or 3 or 7 or 9 or 10 => DealType.Rent, _ => DealType.Unknown },
            SellerType = SiteValues.Seller(item),
            City = city,
            AreaM2 = item["area_type_id"].Int() switch { 1 => area, 2 => SiteValues.Positive(area * 10_000), _ => null }, // 2 = hectare
            Attributes = new ListingAttributes
            {
                PropertyType = type,
                District = district,
                Rooms = item["room"].Int(),
                Floor = item["floor"].Int(),
                TotalFloors = item["total_floors"].Int(),
                BuildingStatus = item["status_id"].Int() switch { 1 => "old", 2 => "new", 3 => "under_construction", _ => null },
            },
            SiteOrderDate = SiteValues.LocalTime(item["last_updated"].Text()),
            Price = currency is null ? null : price,
            Currency = price is null ? null : currency,
            Promoted = new[] { "is_vip", "is_vip_plus", "is_super_vip", "is_promoted", "has_color" }.Any(flag => item[flag].Flag() == true),
            Options = options,
        };
    }

    private static JsonObject Scrub(JsonObject source)
    {
        var item = Scrubber.Keep(source, Fields);
        item["_slug"] = Scrubber.Slug(source["dynamic_slug"].Text());
        return SiteValues.SetSeller(item, source.At("user_type", "type").Text() switch
        {
            "physical" => SellerType.Private, null => SellerType.Unknown, _ => SellerType.Dealer,
        });
    }
}
