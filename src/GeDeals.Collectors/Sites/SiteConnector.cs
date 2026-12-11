using System.Globalization;
using System.Text.Json.Nodes;
using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>What one site needs: build a request, read the answer into scrubbed items, normalize one item.</summary>
internal interface ISiteConnector
{
    string SourceCode { get; }

    /// <summary>The field with the listing's id in a scrubbed item.</summary>
    string IdField { get; }

    /// <summary>Listings on a full page.</summary>
    int PageSize { get; }

    /// <summary>The site has no list of everything, so every request needs a <see cref="ListQuery.SiteCategory"/>.</summary>
    bool NeedsCategory => false;

    /// <summary>Values known without calling the site. More are learned from the listings.</summary>
    IEnumerable<SiteOption> BuiltInOptions { get; }

    /// <summary>The categories of a site that has no list to load, with their places. Parents before their children.</summary>
    IEnumerable<SiteCategory> BuiltInCategories => [];

    /// <summary>Newest first. Filters the site does not support (or that were never confirmed) are left out.</summary>
    HttpRequestMessage ListRequest(ListQuery query);

    /// <summary>Returns only allow-listed fields. Throws FormatException when the page does not look as expected.</summary>
    SitePage ReadList(string body);

    /// <summary>
    /// The scrubbed item of a listing from the data inside a page that the user saved. The caller trusts nothing in it.
    /// Null: the data of such pages was never seen.
    /// </summary>
    JsonObject? ReadPageItem(JsonObject source) => null;

    /// <summary>Reads a scrubbed item. Null: not part of any category we follow. FormatException: a required field is missing.</summary>
    ListingDraft? Normalize(JsonObject item, SiteCatalog catalog);

    /// <summary>Null when the site has no confirmed detail call.</summary>
    HttpRequestMessage? DetailRequest(string externalId) => null;

    /// <summary>The scrubbed item of a detail answer; null when the answer does not show an active listing.</summary>
    JsonObject? ReadDetail(string body) => null;
}

/// <param name="Filters">Filters of the target, or only its segment for a sweep.</param>
/// <param name="SiteCategory">The site's own id or path of the category to read. It wins over the filters. Null: whatever the filters say.</param>
internal sealed record ListQuery(
    string Category, IReadOnlyDictionary<string, FilterValue> Filters, int Page, SiteCatalog Catalog, string? SiteCategory = null)
{
    /// <summary>The chosen values of a multi filter; empty when it is not set.</summary>
    public string[] Values(string field) => Filters.TryGetValue(field, out var filter) ? filter.In ?? [] : [];

    /// <summary>The site's id for a filter with exactly one value; null otherwise or when the id is not known.</summary>
    public string? SingleSiteValue(string field, string parent = "") =>
        Values(field) is [var value] ? Catalog.SiteValue(Category, field, value, parent) : null;
}

/// <summary>A category as the site names it.</summary>
/// <param name="Readable">False: rentals, services, wanted ads, or a list without the fields its kind needs.</param>
/// <param name="Place">The node of the common tree, where the connector knows it. Null: decided from the names, see <see cref="SiteCategories"/>.</param>
internal sealed record SiteCategory(string Id, string Name, string? ParentId, bool Readable = true, string? Place = null);

/// <param name="TotalPages">As reported by the site; null when it does not say.</param>
/// <param name="RateLimited">The page itself says that the site is limiting us.</param>
internal sealed record SitePage(IReadOnlyList<JsonObject> Items, int? TotalPages, int? TotalCount, bool RateLimited = false);

/// <param name="SiteValue">The site's id or path; empty when there is none.</param>
internal sealed record SiteOption(string Category, string Field, string Value, string SiteValue, string Parent = "");

internal enum OptionChange { None, New, Ambiguous }

/// <summary>Canonical values of one source and the site's ids for them, as stored and as built into the connector.</summary>
internal sealed class SiteCatalog
{
    private sealed class Entry
    {
        public required string SiteValue;
        public bool Stored, BuiltIn;
    }

    private readonly Dictionary<(string, string, string, string), Entry> _entries = [];
    private readonly Dictionary<(string Field, string SiteValue), string> _names = [];

    public void AddStored(SiteOption option)
    {
        AddName(option);
        _entries[Key(option)] = new Entry { SiteValue = option.SiteValue, Stored = true };
    }

    public void AddBuiltIn(SiteOption option)
    {
        AddName(option);
        if (!_entries.TryGetValue(Key(option), out var entry))
            _entries[Key(option)] = new Entry { SiteValue = option.SiteValue, BuiltIn = true };
        else
            (entry.SiteValue, entry.BuiltIn) = (entry.BuiltIn && entry.SiteValue != option.SiteValue ? "" : option.SiteValue, true);
    }

    /// <summary>
    /// New: it has to be stored. Ambiguous: the site uses the same text for two ids (like "other"), so neither is sent as a filter.
    /// </summary>
    public OptionChange Learn(SiteOption option)
    {
        AddName(option);
        if (!_entries.TryGetValue(Key(option), out var entry))
            _entries[Key(option)] = entry = new Entry { SiteValue = option.SiteValue };
        if (!entry.Stored)
        {
            entry.Stored = true;
            return OptionChange.New;
        }
        if (entry.BuiltIn || entry.SiteValue.Length == 0 || option.SiteValue.Length == 0 || entry.SiteValue == option.SiteValue)
            return OptionChange.None;
        entry.SiteValue = "";
        return OptionChange.Ambiguous;
    }

    public string? SiteValue(string category, string field, string value, string parent = "") =>
        _entries.TryGetValue(Key(new SiteOption(category, field, value, "", parent)), out var entry) && entry.SiteValue.Length > 0
            ? entry.SiteValue : null;

    /// <summary>The canonical value for one of the site's ids.</summary>
    public string? Name(string field, string? siteValue) =>
        siteValue is not null && _names.TryGetValue((field, siteValue), out var name) ? name : null;

    private void AddName(SiteOption option)
    {
        if (option.SiteValue.Length > 0)
            _names.TryAdd((option.Field, option.SiteValue), option.Value);
    }

    private static (string, string, string, string) Key(SiteOption o) =>
        (o.Category, o.Field, o.Value.ToUpperInvariant(), o.Parent.ToUpperInvariant());
}

/// <summary>A listing in the common format, before it is stored.</summary>
internal sealed record ListingDraft
{
    public required string ExternalId { get; init; }
    public required string Url { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public DealType DealType { get; init; }
    public SellerType SellerType { get; init; } = SellerType.Unknown;
    public string? City { get; init; }
    public decimal? AreaM2 { get; init; }
    public string? Vin { get; init; }
    public ListingAttributes Attributes { get; init; } = new();
    public DateTimeOffset? SiteOrderDate { get; init; }
    public DateTimeOffset? SitePostedDate { get; init; }
    /// <summary>See <see cref="SiteValues.Price"/>.</summary>
    public decimal? Price { get; init; }
    public string? Currency { get; init; }
    public int? Views { get; init; }
    public bool Promoted { get; init; }
    public decimal? EstimateGel { get; init; }
    public decimal? EstimateMinGel { get; init; }
    public decimal? EstimateMaxGel { get; init; }
    public IReadOnlyList<SiteOption> Options { get; init; } = [];
    /// <summary>The site category the listing says it belongs to, after its parents. Empty when it does not say.</summary>
    public IReadOnlyList<SiteCategory> SitePath { get; init; } = [];
    /// <summary>The place in the common tree that a site category decided.</summary>
    public string? CategoryCode { get; init; }
}

/// <summary>Conversions shared by the connectors.</summary>
internal static class SiteValues
{
    /// <summary>0 and 1 mean "no price" on all sites. Absurdly large numbers are typing errors and do not fit the column.</summary>
    public static decimal? Price(decimal? amount) => amount is > 1 and < 1_000_000_000m ? Math.Round(amount.Value, 2) : null;

    /// <summary>Currency ids of the TNET sites (myauto, mymarket, myhome).</summary>
    public static string? TnetCurrency(int? id) => id switch { 1 => "USD", 2 => "EUR", 3 => "GEL", _ => null };

    public static decimal? Positive(decimal? value) => value is > 0 and < 10_000_000_000m ? value : null;

    /// <summary>The sites show the local Tbilisi clock. ss.ge adds a suffix ("Z" or "+04:00") that says nothing, so it is ignored.</summary>
    public static DateTimeOffset? LocalTime(string? text)
    {
        if (text is null || text.Length < 16
            || !DateTime.TryParse(text[..Math.Min(text.Length, 19)], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;
        return new DateTimeOffset(local, TbilisiTime.Offset).ToUniversalTime();
    }

    /// <summary>Derived before the fields it comes from are dropped.</summary>
    public static JsonObject SetSeller(JsonObject scrubbed, SellerType seller)
    {
        scrubbed["_sellerType"] = seller.ToString();
        return scrubbed;
    }

    public static SellerType Seller(JsonObject scrubbed) =>
        Enum.TryParse<SellerType>(scrubbed["_sellerType"].Text(), out var seller) ? seller : SellerType.Unknown;

    /// <summary>Cars with the wheel on the right have a price of their own. A page that does not say the side is no page of left-hand cars.</summary>
    public static bool IsRightHand(JsonNode? value) => value.Flag() ?? throw new FormatException("The side of the steering wheel is missing.");

    public static string Required(string? text, string name) => text ?? throw new FormatException($"{name} is missing.");

    /// <summary>What sources added since v0.5 see as our name. They were tested with it.</summary>
    public const string ReaderName = "PersonalPriceReader/1.0";

    public static HttpRequestMessage Get(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Accept-Language", "ka");
        return request;
    }

    public static HttpRequestMessage GetAsReader(string url)
    {
        var request = Get(url);
        request.Headers.UserAgent.ParseAdd(ReaderName);
        return request;
    }

    /// <summary>
    /// The only request to a US shop (docs/PLAN_0.14.md, section 5.4.1): our own honest name, English, and JSON where JSON is asked. No cookie, no referer,
    /// no browser header. The default User-Agent of the client is replaced, never added to.
    /// </summary>
    public static HttpRequestMessage GetAsUsReader(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", Core.Shops.UsShops.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept-Language", "en");
        request.Headers.TryAddWithoutValidation("Accept", new Uri(url).AbsolutePath.EndsWith(".json", StringComparison.Ordinal) ? "application/json" : "text/plain, */*");
        return request;
    }
}
