using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Core.Entities;

public class Source
{
    /// <summary>Without an answer for so many days a shop is probably closed. Then it is asked once a week.</summary>
    public const int ClosedAfterDays = 14;

    /// <summary>Primary key, see <see cref="SourceCodes"/>.</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string BaseUrl { get; set; }
    /// <summary>1 = site JSON API, 2 = JSON embedded in pages.</summary>
    public int ConnectorLevel { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>Never below 3.</summary>
    public decimal MinSecondsBetweenRequests { get; set; } = 3;
    /// <summary>Set when the site answered 401, 403, 429 or a challenge page. No calls until the user resumes it.</summary>
    public DateTimeOffset? BlockedAt { get; set; }
    public string? BlockedReason { get; set; }
    public StopKind? BlockedKind { get; set; }
    /// <summary>RateLimited only: from here on it makes sense to continue. The app does not continue by itself.</summary>
    public DateTimeOffset? RetryAfter { get; set; }
    /// <summary>Most requests on one Tbilisi day, for everything together. Starts low: ss.ge limited the app after a few dozen pages.</summary>
    public int DailyPageLimit { get; set; } = 30;
    /// <summary>Shops only: 1, 2 or 7.</summary>
    public int ReadEveryDays { get; set; } = 1;
    // Shops only: what their robots.txt said, kept for a day (docs/TECHNICAL_SHOPS.md, section 8.2).
    public string? RobotsText { get; set; }
    public DateTimeOffset? RobotsReadAt { get; set; }
    /// <summary>The last try without a usable answer. Null after a good one.</summary>
    public DateTimeOffset? RobotsFailedAt { get; set; }

    // Shops that are read by a row of shop-sites.json or of the customer (docs/PLAN_MARKET.md, section 3).
    /// <summary>The shop system. Null: a reader in code, or no shop.</summary>
    public string? Reader { get; set; }
    /// <summary>Only of a shop that the customer added.</summary>
    public ShopRow? ReaderRow { get; set; }
    public bool FirstForMe { get; set; }
    public string? TermsUrl { get; set; }
    public DateOnly? TermsReadOn { get; set; }
    /// <summary>So many words about programs, copying and personal use were in the terms at the last look.</summary>
    public int? TermsWords { get; set; }
    /// <summary>So many goods the shop says that it has.</summary>
    public int? SiteGoods { get; set; }
    /// <summary>What the customer said after reading the rules of the shop.</summary>
    public RulesAnswer? RulesAnswer { get; set; }
    public DateOnly? RulesAnsweredOn { get; set; }
    /// <summary>What was wrong with its pages at the last reading. Null: nothing.</summary>
    public SiteTrouble? Trouble { get; set; }
    public DateOnly? TroubleSince { get; set; }
    /// <summary>The customer looks at a shop that is not in the app yet. As long as this is here nothing else reads it.</summary>
    public SiteLook? Look { get; set; }
    /// <summary>Its robots.txt was a web page, and the customer said this. Forgotten when it is a list of rules again.</summary>
    public NoRobotsAnswer? NoRobotsAnswer { get; set; }

    /// <summary>Code of markets.json (docs/PLAN_0.11.md, section 4.2). Not read while its market is off, except the sources of <see cref="Abroad.AbroadCatalog.NoMarket"/>.</summary>
    public string Market { get; set; } = MarketCodes.Georgia;
    /// <summary>A source abroad: the last call with the owner's key that the API answered. Null: never.</summary>
    public DateTimeOffset? KeyWorkedAt { get; set; }
    /// <summary>A source abroad: the API's own word for a refused key ("invalid_client", "HTTP 403"). Never the key. Null after an answer.</summary>
    public string? KeyError { get; set; }
    /// <summary>A source abroad: the Tbilisi day of <see cref="OffersDeleted"/> (docs/PLAN_0.11.md, section 9).</summary>
    public DateOnly? OffersDeletedOn { get; set; }
    /// <summary>A source abroad: its offers deleted by their licence on <see cref="OffersDeletedOn"/>. Our own bookkeeping, nothing of an offer.</summary>
    public int OffersDeleted { get; set; }

    public bool IsShop => Reader is not null || Look is not null || SourceCodes.Shops.Contains(Code);

    /// <summary>Its robots.txt is a web page, and the customer has not said yet if it may be read without one. Nothing is asked there until then.</summary>
    public bool WaitsForRobots => Trouble == SiteTrouble.NoRobots;

    /// <summary>A page of its rules was not read yet, or the customer is not sure of them. Nothing is asked before that. Every source abroad starts so.</summary>
    public bool WaitsForRules => RulesAnswer != Model.RulesAnswer.Read && (Look is not null || ShopSites.Find(Code)?.Off == "rules" || Abroad.AbroadCatalog.Find(Code) is not null);

    /// <summary>Off for another reason than its rules, until the customer switches it on by itself: shopify (decision D1), adults, noRobots (the customer said no).</summary>
    public string? OffBecause => ShopSites.Find(Code)?.Off is { } off and not "rules" ? off : !Enabled && NoRobotsAnswer == Model.NoRobotsAnswer.No ? NoRobotsOff : null;

    public const string NoRobotsOff = "noRobots";
}

/// <summary>
/// Requests sent to a source on one Tbilisi day for one kind of reading. Counted for every request, whatever its result.
/// How many each kind may send: <see cref="Config.DailyPages"/>.
/// </summary>
public class SourceUsage
{
    public required string SourceCode { get; set; }
    public DateOnly Day { get; set; }
    public RunKind Kind { get; set; }
    public int Pages { get; set; }
}

/// <summary>
/// A category of the common tree. Most nodes come from Catalog/category-tree.json. A site category without a place there
/// gets its own node below its parent, so new kinds of products need no code.
/// </summary>
public class CategoryNode
{
    /// <summary>Primary key: "chairs", or "{source}-{id}" for a node that a site brought.</summary>
    public required string Code { get; set; }
    public string? ParentCode { get; set; }
    public CategoryNode? Parent { get; set; }
    /// <summary>Which fields, grouping and costs apply, see <see cref="Categories"/>.</summary>
    public required string Category { get; set; }
    /// <summary>The Georgian name, for the search and for placing the categories of the sites.</summary>
    public required string LabelKa { get; set; }
    /// <summary>What the customer sees.</summary>
    public required string LabelEn { get; set; }
    /// <summary>More words a customer may type for it, as <see cref="Catalog.SearchText.Normalize"/> writes them.</summary>
    public string Words { get; set; } = "";
    public ItemSize Size { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Off here means off for everything below it too.</summary>
    public bool RotationEnabled { get; set; } = true;
}

/// <summary>
/// A category of one site, its place in the common tree, and where the slow reading of it continues.
/// One readable row is one thing the rotation can read.
/// </summary>
public class SourceCategory
{
    public required string SourceCode { get; set; }
    /// <summary>The site's own id or path.</summary>
    public required string ExternalId { get; set; }
    public required string Name { get; set; }
    public string? ParentExternalId { get; set; }
    public required string CategoryCode { get; set; }
    public CategoryNode? Category { get; set; }
    /// <summary>False: a parent whose children are read, rentals, or services.</summary>
    public bool Readable { get; set; } = true;
    public int NextPage { get; set; } = 1;
    /// <summary>As reported by the site; null when it does not say.</summary>
    public int? TotalPages { get; set; }
    public int? TotalCount { get; set; }
    /// <summary>The newest page is read once a day, before the pass continues.</summary>
    public DateOnly? NewestReadOn { get; set; }
    public DateTimeOffset? PassStartedAt { get; set; }
    public DateTimeOffset? LastFullPassAt { get; set; }
    public DateTimeOffset? LastReadAt { get; set; }
}

/// <summary>"Check now": one product, read at once by the worker.</summary>
public class LiveCheck
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string CategoryCode { get; set; }
    public CategoryNode? Category { get; set; }
    public Dictionary<string, FilterValue> Filters { get; set; } = [];
    public KeepMode Keep { get; set; }
    /// <summary>For <see cref="KeepMode.Follow"/>.</summary>
    public int? RefreshMinutes { get; set; }
    public LiveCheckStatus Status { get; set; }
    /// <summary>The user pressed Stop. The worker looks before every page.</summary>
    public bool StopRequested { get; set; }
    /// <summary>The sites it asks.</summary>
    public string[] SourceCodes { get; set; } = [];
    /// <summary>The site that is being read now.</summary>
    public string? CurrentSource { get; set; }
    public int PagesPlanned { get; set; }
    public int PagesRead { get; set; }
    public int ListingsRead { get; set; }
    public int NewCount { get; set; }
    /// <summary>refused, rateLimited, dailyLimit or failed, when a site did not give everything. Null when all went well.</summary>
    public string? Problem { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    /// <summary>When the temporary listings are removed. Null when the check is followed.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }
    /// <summary>Set by "Save and follow".</summary>
    public int? FocusTargetId { get; set; }
    public FocusTarget? FocusTarget { get; set; }
}

/// <summary>
/// A listing seen in a live check. New ones live here only and never enter the history unless the customer saves the check.
/// Listings the app already knew are stored as always, and the row only points to them.
/// </summary>
public class LiveCheckListing
{
    public int LiveCheckId { get; set; }
    public LiveCheck? LiveCheck { get; set; }
    public required string SourceCode { get; set; }
    public required string ExternalId { get; set; }
    public long? ListingId { get; set; }
    public Listing? Listing { get; set; }
    /// <summary>Null when the listing is stored.</summary>
    public TemporaryListing? Data { get; set; }
    public DateTimeOffset SeenAt { get; set; }
}

/// <summary>A listing that is not stored, with the same values a stored one has.</summary>
public sealed record TemporaryListing
{
    public required string Url { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public string? CategoryCode { get; init; }
    public DealType DealType { get; init; }
    public SellerType SellerType { get; init; }
    public string? City { get; init; }
    public decimal? AreaM2 { get; init; }
    public string? Vin { get; init; }
    public ListingAttributes Attributes { get; init; } = new();
    public DateTimeOffset? SiteOrderDate { get; init; }
    public DateTimeOffset? SitePostedDate { get; init; }
    public decimal? Price { get; init; }
    public string? Currency { get; init; }
    public decimal? PriceGel { get; init; }
    public decimal? PriceUsd { get; init; }
    public DateOnly? RateDay { get; init; }
    public int? Views { get; init; }
    public bool Promoted { get; init; }
    public decimal? SiteEstimateGel { get; init; }
    public decimal? SiteEstimateMinGel { get; init; }
    public decimal? SiteEstimateMaxGel { get; init; }

    /// <summary>For calculations, and for storing it when the customer saves the check. Id is 0.</summary>
    public Listing ToListing(string sourceCode, string externalId, DateTimeOffset seenAt)
    {
        var listing = new Listing
        {
            SourceCode = sourceCode, ExternalId = externalId, Url = Url, Title = Title, Category = Category, CategoryCode = CategoryCode,
            DealType = DealType, SellerType = SellerType, City = City, AreaM2 = AreaM2, Vin = Vin, Attributes = Attributes,
            FirstSeen = seenAt, LastSeen = seenAt, MarketSeenAt = seenAt, SiteOrderDate = SiteOrderDate, SitePostedDate = SitePostedDate,
            Status = ListingStatus.Active, Price = Price, Currency = Currency, PriceGel = PriceGel, PriceUsd = PriceUsd,
            Views = Views, Promoted = Promoted,
            SiteEstimateGel = SiteEstimateGel, SiteEstimateMinGel = SiteEstimateMinGel, SiteEstimateMaxGel = SiteEstimateMaxGel,
        };
        listing.SearchText = Catalog.SearchText.Of(listing);
        return listing;
    }
}

/// <summary>An answer of an official source. Append-only: a new answer is a new row.</summary>
public class ExternalFact
{
    /// <summary>With the name of the goods. How the price in the whole country changed: "2026-11" = 101.5, 100 is none. Replaced as a whole, it is no history of ours.</summary>
    public const string PriceChanges = "cpi:";
    /// <summary>Of the whole country, a row for each month: "Egg|10 piece" = 5.62 GEL.</summary>
    public const string AveragePrices = "prices:country";

    public int Id { get; set; }
    public required string SourceCode { get; set; }
    /// <summary>What it is about: "vin:JTDKB20U403", "recalls:toyota:prius:2010", "rppi:tbilisi".</summary>
    public required string Key { get; set; }
    /// <summary>The day or quarter the answer is about.</summary>
    public required string Period { get; set; }
    public Dictionary<string, string> Values { get; set; } = [];
    /// <summary>The page a person can open to see it.</summary>
    public required string Url { get; set; }
    public DateTimeOffset FetchedAt { get; set; }

    /// <summary>The last day of a period like "2026-Q3".</summary>
    public static DateOnly EndOfQuarter(string period) => new DateOnly(int.Parse(period[..4]), 3 * (period[^1] - '0'), 1).AddMonths(1).AddDays(-1);
}

public class FocusTarget
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Category { get; set; }
    public string[] SourceCodes { get; set; } = [];
    /// <summary>Filter key to value; keys come from CategoryCatalog.</summary>
    public Dictionary<string, FilterValue> Filters { get; set; } = [];
    public int RefreshMinutes { get; set; } = 60;
    public bool AlertsEnabled { get; set; } = true;
    public bool Active { get; set; } = true;
    /// <summary>Only listings in this part of the common tree. Null = the whole category.</summary>
    public string? CategoryCode { get; set; }
    public CategoryNode? CategoryNode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    /// <summary>Null: not evaluated since it was created or changed. That first evaluation records deals but sends no alerts.</summary>
    public DateTimeOffset? LastEvaluatedAt { get; set; }
    /// <summary>Deleted by the user: hidden everywhere, but its deals stay for analytics.</summary>
    public DateTimeOffset? DeletedAt { get; set; }
    /// <summary>Start of the last focus run, successful or not.</summary>
    public DateTimeOffset? LastFocusRunAt { get; set; }
    /// <summary>Start of the last sweep, successful or not.</summary>
    public DateTimeOffset? LastSweepAt { get; set; }
    public List<Rule> Rules { get; set; } = [];
}

/// <summary>Where the rolling sweep of one target on one source continues.</summary>
public class SweepState
{
    public int FocusTargetId { get; set; }
    public FocusTarget? FocusTarget { get; set; }
    public required string SourceCode { get; set; }
    /// <summary>Canonical JSON of the segment filters; when it changes, the sweep restarts at page 1.</summary>
    public required string ScopeKey { get; set; }
    public int NextPage { get; set; } = 1;
    /// <summary>As reported by the site; null when it does not say.</summary>
    public int? TotalPages { get; set; }
    public int? TotalCount { get; set; }
    public DateTimeOffset PassStartedAt { get; set; }
    public DateTimeOffset? LastFullPassAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class CollectionRun
{
    public int Id { get; set; }
    public RunKind Kind { get; set; }
    public required string SourceCode { get; set; }
    public int? FocusTargetId { get; set; }
    public FocusTarget? FocusTarget { get; set; }
    /// <summary>The "Update now" that asked for it. Such a run is no part of the round.</summary>
    public int? UpdateId { get; set; }
    /// <summary>The place in the common tree of the site category that was read, or which numbers of Geostat. Null for other runs that read no lists, and for old ones.</summary>
    public string? CategoryCode { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public RunStatus Status { get; set; }
    public StopReason? StopReason { get; set; }
    public int? FirstPage { get; set; }
    public int? LastPage { get; set; }
    public int PagesFetched { get; set; }
    public int? TotalPages { get; set; }
    public int ItemsSeen { get; set; }
    public int NewCount { get; set; }
    public int ChangedCount { get; set; }
    public int RemovedCount { get; set; }
    /// <summary>True only when one run read every page of its scope, from page 1 to the end.</summary>
    public bool Complete { get; set; }
    /// <summary>Short message without response bodies or personal data.</summary>
    public string? Error { get; set; }
}

/// <summary>A filter value a site offers (make, model, district ...), mapped to the site's own id or path.</summary>
public class CatalogOption
{
    public int Id { get; set; }
    public required string SourceCode { get; set; }
    public required string Category { get; set; }
    public required string Field { get; set; }
    /// <summary>Canonical value, the same text as in ListingAttributes.</summary>
    public required string Value { get; set; }
    /// <summary>The site's id or path for this value.</summary>
    public required string SourceValue { get; set; }
    public string? LabelKa { get; set; }
    public string? LabelEn { get; set; }
    /// <summary>Canonical value of the parent field (make for a model); empty when there is none.</summary>
    public string ParentValue { get; set; } = "";
}

public class ExchangeRate
{
    public required string Currency { get; set; }
    /// <summary>First day the rate applies. The rate for day D is the newest one with ValidFrom &lt;= D.</summary>
    public DateOnly ValidFrom { get; set; }
    /// <summary>GEL for ONE unit (already divided by the NBG quantity).</summary>
    public decimal GelPerUnit { get; set; }
}

/// <summary>Single row (Id = 1).</summary>
public class SettingsRow
{
    public int Id { get; set; } = 1;
    public AppSettings Data { get; set; } = new();
    /// <summary>Starter rules and focus targets were created once; deleting them must not bring them back.</summary>
    public bool StarterDataCreated { get; set; }
    /// <summary>In a column of its own, so that saving the other settings cannot lose it.</summary>
    public ShopSettings Shops { get; set; } = new();
    /// <summary>The one US lane: its waits and pauses (docs/PLAN_0.14.md, section 5.4.3). In a column of its own, as <see cref="Shops"/>.</summary>
    public UsLaneState UsLane { get; set; } = new();
    /// <summary>What the rules of version 0.8 change in stored goods was done once, see <see cref="Core.Shops.ShopRepair"/>.</summary>
    public bool ShopsRepaired { get; set; }
    /// <summary>Used goods stored as new and twins of version 0.10 were put right once, see <see cref="Core.Shops.ShopRepair010"/>.</summary>
    public bool Repaired010 { get; set; }
    // Versions of the files behind stored facts and the table of finds. Another one: they are built again (docs/PLAN_MARKET.md, sections 5.1 and 6.2).
    public string? FindsVersion { get; set; }
    public string? FactsVersion { get; set; }
}
