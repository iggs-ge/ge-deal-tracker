using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// ss.ge real estate for sale: JSON inside the Georgian result pages.
/// Tested together on 2026-12-02: type and deal in the path, one city, districts, rooms, order and page.
/// </summary>
internal sealed partial class SsGeConnector : ISiteConnector
{
    private const string Pages = "https://home.ss.ge/ka/udzravi-qoneba";

    private static readonly string[] Fields =
    [
        "applicationId", "status", "title~", "type", "dealType", "totalArea", "totalAmountOfFloor", "floorNumber", "numberOfBedrooms",
        "address.cityId", "address.cityTitle~", "address.districtId", "address.districtTitle~",
        "address.subdistrictId", "address.subdistrictTitle~",
        "price.priceGeo", "price.priceUsd", "price.currencyType",
        "orderDate", "createDate", "vipStatus", "isMovedUp", "isHighlighted", "isUrgent", "landType", "commercialRealEstateType",
    ];

    private static readonly Dictionary<string, string> TypePaths = new()
    {
        ["flat"] = "bina", ["house"] = "kerdzo-saxli", ["cottage"] = "agaraki", ["land"] = "mitsis-nakveti",
        ["commercial"] = "komerciuli", ["hotel"] = "sastumro",
    };

    public string SourceCode => SourceCodes.SsGe;
    public string IdField => "applicationId";
    public int PageSize => 16;

    public IEnumerable<SiteOption> BuiltInOptions => new (string City, string Id)[]
        {
            ("თბილისი", "95"), ("ბათუმი", "96"), ("ქუთაისი", "97"), ("რუსთავი", "98"), ("ახალციხე", "78"),
        }.Select(c => new SiteOption(Categories.RealEstate, "city", c.City, c.Id))
        .Concat(new (string District, string Id)[]
        {
            ("ვაკე", "47"), ("საბურთალო", "3"), ("დიდი დიღომი", "45"), ("დიღმის მასივი", "28"), ("ნუცუბიძის ფერდობი", "2"),
            ("ლისის ტბა", "26"), ("გლდანი", "33"), ("მუხიანი", "40"), ("თემქა", "37"), ("ნაძალადევი", "41"), ("დიდუბე", "1"),
            ("ჩუღურეთი", "31"), ("ისანი", "10"), ("ვარკეთილი", "9"), ("ორთაჭალა", "14"), ("ნავთლუღი", "24"), ("ვერა", "23"),
            ("სოლოლაკი", "52"),
        }.Select(d => new SiteOption(Categories.RealEstate, "district", d.District, d.Id, "თბილისი")));

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var path = query.SiteCategory ?? (query.Values("propertyType") is [var value] ? TypePaths.GetValueOrDefault(value) : null);
        var type = path is null ? "" : path + "/";
        var url = $"{Pages}/l/{type}iyideba?";
        if (query.SingleSiteValue("city") is { } city)
        {
            url += $"cityIdList={city}&";
            var districts = query.Values("district")
                .Select(d => query.Catalog.SiteValue(query.Category, "district", d, query.Values("city")[0])).ToList();
            if (districts.Count > 0 && !districts.Contains(null))
                url += $"subdistrictIds={string.Join(',', districts)}&";
        }
        if (query.Filters.TryGetValue("rooms", out var rooms) && rooms.Min is > 0 && rooms.Min == rooms.Max)
            url += $"rooms={rooms.Min.Value.ToString("0", CultureInfo.InvariantCulture)}&";
        return SiteValues.Get($"{url}order=1&page={query.Page}");
    }

    public SitePage ReadList(string body)
    {
        var page = Json.ParseNextData(body).At("props", "pageProps");
        var total = page.At("initialTotalApplicationCount").Int();
        var limited = page.At("rateLimited").Flag() == true;
        var list = page.At("applicationList", "realStateItemModel");
        return new SitePage(
            limited && list is null ? [] : list.Objects().Select(Scrub).ToList(), // the request to stop counts, also without a list
            total is null ? null : (total + PageSize - 1) / PageSize, total, limited);
    }

    public JsonObject? ReadPageItem(JsonObject source) => Scrub(source);

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        var id = SiteValues.Required(item["applicationId"].Id(), "applicationId");
        var title = SiteValues.Required(item["title"].Text(), "title");
        var prices = item["price"] as JsonObject ?? throw new FormatException("price is missing.");
        var currency = prices["currencyType"].Int() switch { 1 => "GEL", 2 => "USD", _ => null };
        var price = SiteValues.Price(prices[currency == "USD" ? "priceUsd" : "priceGeo"].Number());
        var address = item["address"];
        var city = address.At("cityTitle").Text();
        var district = address.At("subdistrictTitle").Text();
        var rooms = Rooms().Match(title);

        var options = new List<SiteOption>();
        if (city is not null && address.At("cityId").Id() is { } cityId)
        {
            options.Add(new(Categories.RealEstate, "city", city, cityId));
            if (district is not null && address.At("subdistrictId").Id() is { } districtId)
                options.Add(new(Categories.RealEstate, "district", district, districtId, city));
        }

        return new ListingDraft
        {
            ExternalId = id,
            Url = $"{Pages}/{item["_slug"].Text() ?? "iyideba"}-{id}",
            Title = title,
            Category = Categories.RealEstate,
            DealType = item["dealType"].Int() switch { 4 => DealType.Sale, 0 or 1 or 2 or 3 => DealType.Rent, _ => DealType.Unknown },
            SellerType = SiteValues.Seller(item),
            City = city,
            AreaM2 = SiteValues.Positive(item["totalArea"].Number()),
            Attributes = new ListingAttributes
            {
                PropertyType = item["type"].Int() switch
                {
                    0 or 1 => "cottage", 2 => "hotel", 3 => "land", 4 => "house", 5 => "flat", 6 => "commercial", _ => null,
                },
                District = district,
                Rooms = rooms.Success ? int.Parse(rooms.Groups[1].Value, CultureInfo.InvariantCulture) : null,
                Floor = item["floorNumber"].Int(),
                TotalFloors = item["totalAmountOfFloor"].Int() is > 0 and var floors ? floors : null,
            },
            SiteOrderDate = SiteValues.LocalTime(item["orderDate"].Text()),
            SitePostedDate = SiteValues.LocalTime(item["createDate"].Text()),
            Price = currency is null ? null : price,
            Currency = price is null ? null : currency,
            Promoted = item["vipStatus"].Int() > 0
                || new[] { "isMovedUp", "isHighlighted", "isUrgent" }.Any(flag => item[flag].Flag() == true),
            Options = options,
        };
    }

    private static JsonObject Scrub(JsonObject source)
    {
        var item = Scrubber.Keep(source, Fields);
        // detailUrl is "{site-made text}-{id}"
        if (source["detailUrl"].Text() is { } link && link.LastIndexOf('-') is > 0 and var cut)
            item["_slug"] = Scrubber.Slug(link[..cut]);
        // userInfo is only there for companies; the kind of the other sellers is not shown.
        return SiteValues.SetSeller(item, source.At("userInfo", "userType").Int() > 0 ? SellerType.Dealer : SellerType.Unknown);
    }

    [GeneratedRegex(@"(?<!\d)(\d{1,2}) ოთახიანი")]
    private static partial Regex Rooms();
}
