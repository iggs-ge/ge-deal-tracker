using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// autopapa.ge: cars in Georgia, most of them on the Rustavi market. The page has the cars as JSON-LD; the city, the customs state, the side of
/// the steering wheel and the paid place are only in the HTML card next to it (docs/research/new-sources.md).
/// </summary>
/// <remarks>The prices are read in USD. The site does not say which currency the seller typed.</remarks>
internal sealed partial class AutoPapaConnector : ISiteConnector
{
    private static readonly string[] Fields =
    [
        "id", "cleared", "rightHand", "top", "city~", "name~", "url", "brand.name~", "model~", "vehicleModelDate", "mileageFromOdometer.value",
        "vehicleEngine.engineDisplacement.value", "fuelType~", "vehicleTransmission~", "offers.price", "offers.priceCurrency",
    ];

    public string SourceCode => SourceCodes.AutoPapa;
    public string IdField => "id";
    public int PageSize => 10;
    public IEnumerable<SiteOption> BuiltInOptions => AutoPapaData.Options.Select(o => new SiteOption(Categories.Cars, o.Field, o.Value, o.SiteValue, o.Make));
    public IEnumerable<SiteCategory> BuiltInCategories => [new("cars", "ავტომობილები", null, Place: "cars")];

    /// <summary>Country 2 is Georgia. Only filters that were tried are sent: one make, one model of it, the years.</summary>
    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var url = $"https://autopapa.ge/ge/usd/search?order=date_desc&page={query.Page}&s%5Bcountry_id%5D=2";
        if (query.SingleSiteValue("make") is { } make)
        {
            url += $"&s%5Bbrand_id%5D%5B%5D={make}";
            if (query.SingleSiteValue("model", query.Values("make")[0]) is { } model)
                url += $"&s%5Bmodel_id%5D%5B%5D={model}";
        }
        if (query.Filters.TryGetValue("year", out var year) && (year.Min ?? year.Max) is not null) // 0 is "any" in the form of the site
            url += string.Create(CultureInfo.InvariantCulture, $"&s%5Byear_from%5D={year.Min ?? 0:0}&s%5Byear_to%5D={year.Max ?? 0:0}");
        return SiteValues.GetAsReader(url);
    }

    public SitePage ReadList(string body)
    {
        var data = JsonLd().Match(body) is { Success: true } script ? Json.ParseObject(script.Groups[1].Value) : throw new FormatException("The page has no JSON-LD.");
        var cards = Card().Matches(body).DistinctBy(c => c.Groups["id"].Value).ToDictionary(c => c.Groups["id"].Value, c => c.Value);
        var items = data.At("mainEntity", "itemListElement").Objects().Select(e => e["item"]).OfType<JsonObject>().Select(car =>
        {
            var id = SiteValues.Required(car["url"].Text(), "url").Split('/')[^1];
            car["id"] = id;
            if (cards.TryGetValue(id, out var card))
            {
                car["top"] = card.Contains("badge-top", StringComparison.Ordinal);
                car["cleared"] = card.Contains(">Განბაჟებული<", StringComparison.Ordinal) ? true : card.Contains(">Განუბაჟებელი<", StringComparison.Ordinal) ? false : null;
                car["rightHand"] = Steering().Match(card).Groups[1].Value switch { "მარჯვენა" => true, "მარცხენა" => false, _ => null };
                car["city"] = WebUtility.HtmlDecode(City().Match(card).Groups[1].Value).Replace("(AUTOPAPA)", "", StringComparison.Ordinal).Trim();
            }
            return Scrubber.Keep(car, Fields);
        }).ToList();
        var pages = PageNumber().Matches(Pager().Match(body).Value).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(1).Max();
        return new SitePage(items, pages, int.TryParse(Total().Match(body).Groups[1].Value, CultureInfo.InvariantCulture, out var total) ? total : null);
    }

    /// <summary>The only site whose link comes from the page itself.</summary>
    public JsonObject? ReadPageItem(JsonObject source) => Link().IsMatch(source["url"].Text() ?? "") && source["url"].Text()!.EndsWith($"/{source["id"].Text()}", StringComparison.Ordinal)
        ? Scrubber.Keep(source, Fields) : throw new FormatException("The link is not one of the site.");

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        var make = MyPartsConnector.MakeName(item.At("brand", "name").Text());
        var model = item["model"].Text();
        var price = SiteValues.Price(item.At("offers", "price").Number());
        var options = new List<SiteOption>();
        if (make is not null)
            options.Add(new(Categories.Cars, "make", make, ""));
        if (make is not null && model is not null)
            options.Add(new(Categories.Cars, "model", model, "", make));
        return new ListingDraft
        {
            ExternalId = SiteValues.Required(item["id"].Id(), "id"),
            Url = SiteValues.Required(item["url"].Text(), "url"),
            Title = SiteValues.Required(item["name"].Text(), "name"),
            Category = Categories.Cars,
            DealType = DealType.Sale,
            City = item["city"].Text(),
            Attributes = new ListingAttributes
            {
                Make = make,
                Model = model,
                Year = item["vehicleModelDate"].Int(),
                Engine = item.At("vehicleEngine", "engineDisplacement", "value").Number() is > 0 and < 100 and var litres ? Math.Round(litres, 1) : null,
                Fuel = item["fuelType"].Text() switch
                {
                    "ბენზინზე" => "petrol", "დიზელზე" => "diesel", "ჰიბრიდი" => "hybrid", "დატენვადი ჰიბრიდი" => "plugin_hybrid",
                    "ელექტრო" => "electric", "თხევადი გაზი" => "lpg", "ბენზინი/გაზი" => "other", _ => null,
                },
                Gearbox = item["vehicleTransmission"].Text() switch { "ავტომატიკა" => "automatic", "მექანიკა" => "manual", _ => null },
                Mileage = item.At("mileageFromOdometer", "value").Int(),
                CustomsCleared = item["cleared"].Flag(),
                RightHandDrive = SiteValues.IsRightHand(item["rightHand"]),
            },
            Price = price,
            Currency = price is null ? null : SiteValues.Required(item.At("offers", "priceCurrency").Text(), "priceCurrency"),
            Promoted = item["top"].Flag() is true,
            Options = options,
        };
    }

    [GeneratedRegex(@"^https://autopapa\.ge/[\w%.-]+(/[\w%.-]+)*\z")]
    private static partial Regex Link();

    [GeneratedRegex("""<script type="application/ld\+json">(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex JsonLd();

    [GeneratedRegex("""<article class="result[^>]*data-car-id="(?<id>\d+)".*?</article>""", RegexOptions.Singleline)]
    private static partial Regex Card();

    /// <summary>"2023 წელი · რუსთავი (AUTOPAPA)"</summary>
    [GeneratedRegex("""class="result__meta">[^<·]*·([^<·]*)""")]
    private static partial Regex City();

    /// <summary>The line has an icon before the word.</summary>
    [GeneratedRegex("""<li title="საჭე">.*?(მარცხენა|მარჯვენა)</li>""")]
    private static partial Regex Steering();

    [GeneratedRegex("""<nav class="pager".*?</nav>""", RegexOptions.Singleline)]
    private static partial Regex Pager();

    [GeneratedRegex(@">(\d+)</")]
    private static partial Regex PageNumber();

    [GeneratedRegex(@"<h1>[^<\d]*(\d+)")]
    private static partial Regex Total();
}
