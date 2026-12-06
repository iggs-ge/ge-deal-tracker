using System.Globalization;
using System.Text.Json.Nodes;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>myauto.ge: open JSON API. Only filters that were tested are sent: one make, year, price in USD.</summary>
internal sealed class MyAutoConnector : ISiteConnector
{
    private const string Api = "https://api2.myauto.ge/ka/products";

    private static readonly string[] Fields =
    [
        "car_id", "status_id", "vehicle_type", "man_id", "man_name~", "model_id", "model_name~", "prod_year", "engine_volume",
        "fuel_type_id", "gear_type_id", "car_run_km", "price", "price_usd", "price_value", "currency_id", "predicted_price",
        "pred_min_price", "pred_max_price", "order_date", "views", "location_id", "customs_passed", "right_wheel", "for_rent",
        "paid_add", "prom_color", "stickers~", "vin",
    ];

    public string SourceCode => SourceCodes.MyAuto;
    public string IdField => "car_id";
    public int PageSize => 30;

    public IEnumerable<SiteOption> BuiltInOptions =>
        MyAutoData.Makes.Select(m => new SiteOption(Categories.Cars, "make", m.Value, m.Key.ToString()))
            .Concat(MyAutoData.Locations.Select(l => new SiteOption(Categories.Cars, "city", l.Value, l.Key.ToString())));

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var url = $"{Api}?SortOrder=1";
        if (query.SingleSiteValue("make") is { } make)
            url += $"&Mans={make}";
        if (query.Filters.TryGetValue("year", out var year))
            url += Range("ProdYear", year);
        if (query.Filters.TryGetValue("price", out var price) && price.Currency == "USD" && (price.Min ?? price.Max) is not null)
            url += "&CurrencyID=1" + Range("Price", price);
        return SiteValues.Get($"{url}&Page={query.Page}");
    }

    public SitePage ReadList(string body)
    {
        var data = Json.ParseObject(body).At("data");
        return new SitePage(
            data.At("items").Objects().Select(Scrub).ToList(), data.At("meta", "last_page").Int(), data.At("meta", "total").Int());
    }

    public HttpRequestMessage DetailRequest(string externalId) => SiteValues.Get($"{Api}/{externalId}");

    public JsonObject? ReadDetail(string body) =>
        Json.ParseObject(body).At("data", "info") is JsonObject info && Scrub(info) is var item && item["status_id"].Int() == 1 ? item : null;

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        if (item["vehicle_type"].Int() is > 0)
            return null; // machinery and motorcycles
        foreach (var field in new[] { "price", "currency_id", "model_name", "prod_year", "for_rent", "customs_passed", "order_date" })
            if (!item.ContainsKey(field))
                throw new FormatException($"{field} is missing.");

        var id = SiteValues.Required(item["car_id"].Id(), "car_id");
        var makeId = item["man_id"].Int() ?? 0;
        var make = SiteValues.Required(item["man_name"].Text() ?? MyAutoData.Makes.GetValueOrDefault(makeId), "man_name");
        var model = item["model_name"].Text();
        int? year = item["prod_year"].Int() is > 1900 and var y ? y : null;
        var price = SiteValues.Price(item["price"].Number());
        var currency = SiteValues.TnetCurrency(item["currency_id"].Int());
        // Without a range the site does not show its estimate either.
        var hasEstimate = item["pred_min_price"].Number() > 0 && item["pred_max_price"].Number() > 0;

        var options = new List<SiteOption>();
        if (makeId > 0)
            options.Add(new(Categories.Cars, "make", make, makeId.ToString(CultureInfo.InvariantCulture)));
        if (model is not null && item["model_id"].Id() is { } modelId)
            options.Add(new(Categories.Cars, "model", model, modelId, make));

        return new ListingDraft
        {
            ExternalId = id,
            Url = Url(id),
            Title = Title(make, model, year),
            Category = Categories.Cars,
            DealType = item["for_rent"].Flag() switch { true => DealType.Rent, false => DealType.Sale, null => DealType.Unknown },
            SellerType = SiteValues.Seller(item),
            City = MyAutoData.Locations.GetValueOrDefault(item["location_id"].Int() ?? 0),
            Vin = item["vin"].Text(),
            Attributes = new ListingAttributes
            {
                Make = make,
                Model = model,
                Year = year,
                Engine = item["engine_volume"].Number() is > 0 and < 100_000 and var volume ? Math.Round(volume / 1000, 1) : null,
                Fuel = item["fuel_type_id"].Int() switch
                {
                    2 => "petrol", 3 => "diesel", 6 or 11 => "hybrid", 7 => "electric", 8 => "cng", 9 => "lpg", 10 => "plugin_hybrid",
                    12 => "hydrogen", 5 => "other", _ => null, // 5: gas or petrol, not specified further
                },
                Gearbox = item["gear_type_id"].Int() switch
                {
                    1 => "manual", 2 or 5 => "automatic", 3 => "tiptronic", 4 => "variator", _ => null,
                },
                Mileage = item["car_run_km"].Int(),
                CustomsCleared = item["customs_passed"].Flag(),
                RightHandDrive = SiteValues.IsRightHand(item["right_wheel"]),
            },
            SiteOrderDate = SiteValues.LocalTime(item["order_date"].Text()),
            Price = currency is null ? null : price,
            Currency = price is null ? null : currency,
            Views = item["views"].Int(),
            Promoted = item["paid_add"].Int() > 0 || item["prom_color"].Int() > 0,
            EstimateGel = hasEstimate ? SiteValues.Positive(item["predicted_price"].Number()) : null,
            EstimateMinGel = hasEstimate ? SiteValues.Positive(item["pred_min_price"].Number()) : null,
            EstimateMaxGel = hasEstimate ? SiteValues.Positive(item["pred_max_price"].Number()) : null,
            Options = options,
        };
    }

    internal static string Url(string id) => $"https://www.myauto.ge/ka/pr/{id}";

    internal static string Title(string make, string? model, int? year) =>
        string.Join(' ', new[] { make, model, year?.ToString(CultureInfo.InvariantCulture) }.OfType<string>());

    private static string Range(string name, FilterValue filter) =>
        (filter.Min is { } min ? $"&{name}From={min.ToString("0", CultureInfo.InvariantCulture)}" : "")
        + (filter.Max is { } max ? $"&{name}To={max.ToString("0", CultureInfo.InvariantCulture)}" : "");

    private static JsonObject Scrub(JsonObject source)
    {
        var item = Scrubber.Keep(source, Fields);
        item["vin"] = Scrubber.Vin(item["vin"].Text());
        var isDealer = source["dealer_user_id"].Id() is not null || source["dealerId"].Id() is not null;
        return SiteValues.SetSeller(item, isDealer ? SellerType.Dealer
            : source.ContainsKey("dealer_user_id") ? SellerType.Private : SellerType.Unknown);
    }
}
