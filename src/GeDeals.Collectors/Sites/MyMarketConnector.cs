using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>mymarket.ge: open JSON API. The only tested filter is one site category (CatID).</summary>
internal sealed partial class MyMarketConnector : ISiteConnector
{
    /// <summary>Electronics without a subcategory filter means this category, not the whole marketplace.</summary>
    public const string Phones = "მობილური ტელეფონები";

    private const string Api = "https://api.mymarket.ge/api/ka";
    private static readonly string?[] ElectronicsRoots = ["1064", "6930"];
    private const string RentalRoot = "1038", ServicesRoot = "160";

    private static readonly string[] Fields =
    [
        "product_id", "title~", "price", "old_price", "discount", "currency_id", "order_date", "views", "loc_id", "cond_type_id",
        "has_cond_type", "adtype_id", "vip", "color", "brand_id", "brand_title~", "model_id", "model_title~", "quantity",
        "category_tree.cat_id", "category_tree.title~",
    ];

    public string SourceCode => SourceCodes.MyMarket;
    public string IdField => "product_id";
    public int PageSize => 28;

    public IEnumerable<SiteOption> BuiltInOptions => [new(Categories.Electronics, "subcategory", Phones, "69")];

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var body = new JsonObject { ["Page"] = query.Page, ["Limit"] = PageSize, ["SortID"] = 1 };
        if ((query.SiteCategory ?? query.SingleSiteValue("subcategory")) is { } category)
            body["CatID"] = int.Parse(category, CultureInfo.InvariantCulture);
        var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}/products")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Accept-Language", "ka");
        return request;
    }

    public SitePage ReadList(string body)
    {
        var data = Json.ParseObject(body).At("data");
        return new SitePage(
            data.At("Prs").Objects().Select(Scrub).ToList(), data.At("pagination", "totalPages").Int(), data.At("totalCount").Int());
    }

    /// <summary>All categories. The path comes from the site's script; the answer was never seen (unverified).</summary>
    public static HttpRequestMessage CategoriesRequest() => SiteValues.Get($"{Api}/categories");

    /// <summary>Takes cat_id and title wherever they appear together. The parent is the category around it, or parent_id.</summary>
    public static IReadOnlyList<SiteCategory> ReadCategories(string body)
    {
        var found = new Dictionary<string, (string Name, string? Parent)>();
        Add(JsonNode.Parse(body), null);
        return [.. found.OrderBy(c => Path(c.Key).Count).Select(c => new SiteCategory(c.Key, c.Value.Name, c.Value.Parent, IsForSale(Path(c.Key))))];

        void Add(JsonNode? node, string? parent)
        {
            if (node is JsonArray items)
                foreach (var child in items)
                    Add(child, parent);
            if (node is not JsonObject item)
                return;
            var id = item["cat_id"].Id();
            if (id is not null && item["title"].Text() is { } title)
                found.TryAdd(id, (title, item["parent_id"].Id() is { } given and not "0" ? given : parent));
            foreach (var (_, child) in item)
                Add(child, id ?? parent);
        }

        // The category and its parents. Never endless, whatever the answer says.
        HashSet<string> Path(string id)
        {
            var path = new HashSet<string>();
            for (var next = id; next is not null && path.Add(next); next = found.GetValueOrDefault(next).Parent!) { }
            return path;
        }
    }

    private static bool IsForSale(IEnumerable<string> path) => !path.Any(id => id is RentalRoot or ServicesRoot);

    /// <summary>City names for loc_id. The path and both field names come from the site's script; the answer was never seen (unverified).</summary>
    public static HttpRequestMessage LocationsRequest() => SiteValues.Get($"{Api}/locations");

    /// <summary>Takes loc_id and title wherever they appear together, and nothing else.</summary>
    public static IEnumerable<SiteOption> ReadLocations(string body)
    {
        var pending = new Stack<JsonNode?>([JsonNode.Parse(body)]);
        while (pending.TryPop(out var node))
        {
            if (node is JsonArray items)
            {
                foreach (var child in items)
                    pending.Push(child);
                continue;
            }
            if (node is not JsonObject item)
                continue;
            if (item["loc_id"].Id() is { } id && item["title"].Text() is { } title)
                foreach (var category in new[] { Categories.Electronics, Categories.General })
                    yield return new SiteOption(category, "city", title, id);
            foreach (var (_, child) in item)
                pending.Push(child);
        }
    }

    public JsonObject? ReadPageItem(JsonObject source) => Scrub(source);

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        if (!item.ContainsKey("price"))
            throw new FormatException("price is missing.");
        var id = SiteValues.Required(item["product_id"].Id(), "product_id");
        var title = SiteValues.Required(item["title"].Text(), "title");
        var path = item["category_tree"].Objects().ToList();
        var root = path.FirstOrDefault()?["cat_id"].Id();
        var category = ElectronicsRoots.Contains(root) ? Categories.Electronics : Categories.General;
        var subcategory = path.LastOrDefault()?["title"].Text();
        var brand = item["brand_title"].Text();
        var model = item["model_title"].Text();
        var price = SiteValues.Price(item["price"].Number());
        var currency = SiteValues.TnetCurrency(item["currency_id"].Int());

        var options = new List<SiteOption>();
        if (subcategory is not null && path[^1]["cat_id"].Id() is { } subcategoryId)
            options.Add(new(category, "subcategory", subcategory, subcategoryId));
        if (subcategory is not null && brand is not null && item["brand_id"].Id() is { } brandId)
        {
            options.Add(new(category, "brand", brand, brandId, subcategory));
            if (model is not null && item["model_id"].Id() is { } modelId)
                options.Add(new(category, "model", model, modelId, brand));
        }

        return new ListingDraft
        {
            ExternalId = id,
            Url = $"https://www.mymarket.ge/product/{id}/",
            Title = title,
            Category = category,
            // adtype_id 1 is a "wanted" ad ("I buy ..."): its price is not an asking price.
            DealType = root == RentalRoot ? DealType.Rent
                : root == ServicesRoot || item["adtype_id"].Int() == 1 ? DealType.Unknown : DealType.Sale,
            SellerType = SiteValues.Seller(item),
            City = catalog.Name("city", item["loc_id"].Id()),
            Attributes = new ListingAttributes
            {
                Subcategory = subcategory,
                Brand = brand,
                Model = model,
                StorageGb = category == Categories.Electronics ? StorageGb(title) : null,
                // 0 used, 1 new, 2 like new, 3 for parts, 4 outlet
                Condition = item["has_cond_type"].Flag() == false ? null : item["cond_type_id"].Int() switch
                {
                    0 or 2 => "used", 1 => "new", 3 => "for_parts", _ => null,
                },
            },
            SiteOrderDate = SiteValues.LocalTime(item["order_date"].Text()),
            Price = currency is null ? null : price,
            Currency = price is null ? null : currency,
            Views = item["views"].Int(),
            Promoted = item["vip"].Int() > 0 || item["color"].Int() > 0,
            Options = options,
            SitePath = SitePath(path),
        };
    }

    private static List<SiteCategory> SitePath(List<JsonObject> path)
    {
        var named = path.Where(c => c["cat_id"].Id() is not null && c["title"].Text() is not null).Select(c => (Id: c["cat_id"].Id()!, Name: c["title"].Text()!)).ToList();
        var forSale = IsForSale(named.Select(c => c.Id));
        return [.. named.Select((c, i) => new SiteCategory(c.Id, c.Name, i == 0 ? null : named[i - 1].Id, forSale))];
    }

    /// <summary>Storage from the title ("128GB", "256 გბ", "1TB", "iPhone 13 128"). Null when it names more than one size.</summary>
    internal static int? StorageGb(string title)
    {
        var sizes = Storage().Matches(title).Select(m =>
            int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) * (m.Groups["tb"].Success ? 1024 : 1)).Distinct().ToList();
        return sizes is [var size] ? size : null;
    }

    private static JsonObject Scrub(JsonObject source) =>
        SiteValues.SetSeller(Scrubber.Keep(source, Fields), source["shop_id"].Id() is not null ? SellerType.Dealer
            : source.ContainsKey("shop_id") ? SellerType.Private : SellerType.Unknown);

    [GeneratedRegex(@"(?<!\w)(?:(?<n>[1248])\s?(?<tb>tb|ტბ)|(?<n>16|32|64|128|256|512)\s?(?:gb|გბ)|(?<n>64|128|256|512))(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex Storage();
}
