using System.Text.Json.Nodes;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>myparts.ge: open JSON API. The category path is required. A make is part of that path, as on the site itself.</summary>
internal sealed class MyPartsConnector : ISiteConnector
{
    private static readonly string[] Fields =
    [
        "product_id", "pr_type_id", "cond_type_id", "order_date", "vip", "color", "title~", "subtitle~", "city~",
        "price.currency.GEL", "price.currency.USD",
        "manufacturers.id", "manufacturers.name~",
        "manufacturers.models.id", "manufacturers.models.name~", "manufacturers.models.year", "manufacturers.models.year_to",
    ];

    public string SourceCode => SourceCodes.MyParts;
    public string IdField => "product_id";
    public int PageSize => 20;

    /// <summary>Makes whose path the site shows on its parts page. The path of other makes is not known and not guessed.</summary>
    public IEnumerable<SiteOption> BuiltInOptions => new (string Make, string Path)[]
    {
        ("Toyota", "toyota"), ("Mercedes-Benz", "mercedes-benz"), ("BMW", "bmw"), ("Honda", "honda"),
        ("Ford", "ford"), ("Subaru", "subaru"), ("Lexus", "lexus"), ("Hyundai", "hyundai"),
    }.Select(m => new SiteOption(Categories.Parts, "make", m.Make, m.Path));

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var make = query.SingleSiteValue("make") is { } path ? "/" + path : "";
        return SiteValues.Get($"https://api.myparts.ge/api/ka/search/results/?per_page={PageSize}&page={query.Page}&path={query.SiteCategory ?? "nawilebi/manqana"}{make}");
    }

    public SitePage ReadList(string body)
    {
        var answer = Json.ParseObject(body);
        return new SitePage(
            answer["data"].Objects().Select(i => Scrubber.Keep(i, Fields)).ToList(),
            answer.At("pagination", "total_pages").Int(), answer.At("pagination", "total_count").Int());
    }

    public JsonObject? ReadPageItem(JsonObject source) => Scrubber.Keep(source, Fields);

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        if (item["pr_type_id"].Int() is not 1)
            return null; // services, dismantled cars
        var id = SiteValues.Required(item["product_id"].Id(), "product_id");
        var (price, currency) = Price(item.At("price", "currency") as JsonObject ?? throw new FormatException("price is missing."));
        var partType = item["subtitle"].Text();
        // A part can fit several cars. The first one is used for grouping.
        var car = (item["manufacturers"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault();
        var model = (car?["models"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault();
        var makeName = MakeName(car?["name"].Text());
        var modelName = model?["name"].Text();

        var options = new List<SiteOption>();
        if (partType is not null)
            options.Add(new(Categories.Parts, "partType", partType, ""));
        if (makeName is not null)
            options.Add(new(Categories.Parts, "make", makeName, ""));
        if (makeName is not null && modelName is not null)
            options.Add(new(Categories.Parts, "model", modelName, "", makeName));

        return new ListingDraft
        {
            ExternalId = id,
            Url = $"https://myparts.ge/ka/pr/{id}/",
            Title = Title(partType, makeName, modelName, model) ?? SiteValues.Required(item["title"].Text() ?? partType, "title"),
            Category = Categories.Parts,
            DealType = DealType.Sale,
            City = item["city"].Text(),
            Attributes = new ListingAttributes
            {
                PartType = partType,
                Make = makeName,
                Model = modelName,
                // 0 used, 1 new, 2 like new, 3 restored, 4 damaged
                Condition = item["cond_type_id"].Int() switch { 0 or 2 or 3 => "used", 1 => "new", 4 => "for_parts", _ => null },
            },
            SiteOrderDate = SiteValues.LocalTime(item["order_date"].Text()),
            Price = price,
            Currency = currency,
            Promoted = item["vip"].Int() > 0 || item["color"].Int() > 0,
            Options = options,
        };
    }

    /// <summary>
    /// The site sends GEL and USD but not which one the seller typed. A whole USD amount next to a broken GEL amount means USD.
    /// Otherwise the GEL amount would move with the exchange rate every day and look like a new price.
    /// </summary>
    internal static (decimal? Price, string? Currency) Price(JsonObject prices)
    {
        var gel = SiteValues.Price(prices["GEL"].Number());
        var usd = SiteValues.Price(prices["USD"].Number());
        if (usd is not null && (gel is null || (usd % 1 == 0 && gel % 1 != 0)))
            return (usd, "USD");
        return gel is null ? (null, null) : (gel, "GEL");
    }

    /// <summary>"TOYOTA" becomes "Toyota", the spelling used for cars.</summary>
    internal static string? MakeName(string? name) =>
        MyAutoData.Makes.Values.FirstOrDefault(m => m.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name;

    /// <summary>The site's own title is only the car and its years ("TOYOTA Prius 2000-2026").</summary>
    private static string? Title(string? partType, string? make, string? modelName, JsonObject? model)
    {
        if (partType is null || make is null)
            return null;
        var years = string.Join('-', new[] { model?["year"].Int(), model?["year_to"].Int() }.Where(y => y > 0));
        return string.Join(' ', new[] { partType, make, modelName, years }.Where(t => !string.IsNullOrEmpty(t)));
    }
}
