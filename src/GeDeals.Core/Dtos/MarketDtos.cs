using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// Contract of v0.5: categories, products, discovery, checking a deal, live check, own prices and evidence.
// Same rules as Dtos.cs. Examples and behaviour: docs/TECHNICAL.md, section 8.

// ---- categories and coverage ----

/// <param name="RotationEnabled">The whole-market reading in total. Each node has its own switch too.</param>
/// <param name="Nodes">Parents before children, in the order to show.</param>
public sealed record CategoryTreeDto(bool RotationEnabled, IReadOnlyList<CategoryNodeDto> Nodes);

/// <summary>Counts and sight include everything below the node.</summary>
/// <param name="ListingCount">Active items for sale; one that is listed twice counts once, as on the product page.</param>
/// <param name="Category">The kind: which filter fields and costs apply.</param>
/// <param name="LabelKa">The Georgian name, to look for it in the titles of a wider category.</param>
/// <param name="Mixed">
/// Different kinds of things are below it. It has no product page, no filters, nothing to watch and no live check: show its children and
/// what discovery finds below it.
/// </param>
/// <param name="RotationEnabled">This node's own switch. Off above it counts too.</param>
/// <param name="Sites">The sites for this kind of thing, also the stopped ones. All of it comes from <see cref="Catalog.CategoryCoverage"/>.</param>
public sealed record CategoryNodeDto(
    string Code, string? ParentCode, string Category, string Label, string LabelKa, ItemSize Size, bool Mixed,
    MarketSight Sight, int ListingCount, int GoodDealCount, int CheckFirstCount, DateTimeOffset? LastNewListingAt,
    bool RotationEnabled, IReadOnlyList<CategorySiteDto> Sites);

/// <param name="Health">Blocked, Off and so on, as in Sources.</param>
/// <param name="CategoryKnown">False: the app does not know which category of the site this is, so it reads nothing for it there.</param>
/// <param name="PagesCovered">Pages read in the current pass of the slow reading.</param>
/// <param name="Percent">Null when the site does not report a total.</param>
/// <param name="DaysForFullPass">At the speed allowed now; null when unknown, switched off or stopped.</param>
/// <param name="LastReadAt">The newest successful reading of any kind: whole market, watched product or live check.</param>
/// <param name="SavedAt">When the user last saved a listing of this place on a page of the site.</param>
/// <param name="WiderCode">Only without an own category there: the place above this one that the site has as a whole. Chairs are in its "furniture".</param>
public sealed record CategorySiteDto(
    string SourceCode, SourceHealth Health, bool CategoryKnown, int PagesCovered, int? TotalPages, int? TotalCount, decimal? Percent, int? DaysForFullPass,
    DateTimeOffset? LastReadAt, DateTimeOffset? SavedAt, DateTimeOffset? LastFullPassAt, string? WiderCode);
public sealed record CategoryUpdateDto(bool RotationEnabled);

// ---- search and products ----

/// <param name="Choices">What the words mean: a category with filters ("Toyota Prius 2016"). Also without a stored listing.</param>
/// <param name="Categories">At least one word fits, the most words first.</param>
/// <param name="Link">The stored listing when the text is the address or number of one.</param>
public sealed record SearchDto(
    IReadOnlyList<ProductQuery> Choices, IReadOnlyList<CategoryNodeDto> Categories, IReadOnlyList<ProductSummaryDto> Products, IReadOnlyList<ListingSummaryDto> Listings,
    ListingSummaryDto? Link);

/// <param name="Filters">Together with the category code they open the product page.</param>
public sealed record ProductSummaryDto(
    int Id, string Name, string Category, string CategoryCode, IReadOnlyDictionary<string, FilterValue> Filters,
    int ActiveCount, int GoodDealCount, int CheckFirstCount, decimal? LowestPriceGel, DateTimeOffset? LastSeen);

/// <summary>What similar ones ask. Half of them are between low and high.</summary>
/// <param name="GroupName">Which ones exactly: "Toyota Prius 2016, hybrid, 1.8 l, customs cleared". Always shown next to the amounts.</param>
/// <param name="PerM2">Real estate: the three amounts are GEL per m².</param>
/// <param name="OwnComparables">How many of them the customer entered.</param>
/// <param name="FromNeighbours">How many are from the next year or size, because there were too few.</param>
public sealed record PriceRangeDto(
    string GroupName, decimal LowGel, decimal TypicalGel, decimal HighGel, bool PerM2, PriceBasis Basis,
    int Comparables, int OwnComparables, int FromNeighbours, Confidence Confidence);

/// <summary>One page for whatever the customer chose: a category, a product, or a product with more filters.</summary>
/// <param name="ListingCount">Active items of the choice; one that is listed twice counts once.</param>
/// <param name="PricedCount">How many of them have a price.</param>
/// <param name="JudgedCount">How many of them have a normal price to compare with.</param>
/// <param name="EmptyReason">Why there are no listings; null when there are some.</param>
/// <param name="WithoutWordsCount">When there are no listings: how many there would be without the words in the title.</param>
/// <param name="NotEnoughReason">Why there is no normal price, also when there are listings.</param>
/// <param name="NormalPrice">Of the kind with the most listings in the choice, named in it. Null when the choice holds several products.</param>
/// <param name="MostToPayGel">The highest price for that kind that still leaves the margin. Null without a normal price, and for real estate (it depends on the area).</param>
/// <param name="Groups">All kinds inside the choice (years, sizes, customs), the most listings first, up to 20. Each has its own price, or the reason why not.</param>
/// <param name="GoodDeals">The best 20, seen in the last days.</param>
/// <param name="CheckFirst">Cheap but not proven, up to 20. Without any profit. Also those not seen for some days: show LastSeen.</param>
/// <param name="Others">
/// The best 20 of all other listings: only at a lower price, normal price, or nothing to compare with. Whoever chooses a product sees what is offered.
/// </param>
/// <param name="FocusTargetId">Set when exactly this choice is followed.</param>
/// <param name="RecentCheck">The last live check of this choice, as long as its results exist.</param>
public sealed record ProductViewDto(
    ProductQuery Query, ProductSummaryDto? Product, int ListingCount, int PricedCount, int JudgedCount, EmptyReason? EmptyReason, int WithoutWordsCount, NotEnoughReason? NotEnoughReason,
    IReadOnlyList<CategorySiteDto> Sites, DateTimeOffset? LastNewListingAt,
    PriceRangeDto? NormalPrice, decimal? MostToPayGel, IReadOnlyList<MarketGroupDto> Groups,
    IReadOnlyList<ListingSummaryDto> GoodDeals, int GoodDealsTotal, IReadOnlyList<ListingSummaryDto> CheckFirst, int CheckFirstTotal,
    IReadOnlyList<ListingSummaryDto> Others,
    IReadOnlyList<ChannelDto> WhereToBuy, IReadOnlyList<ChannelDto> WhereToSell, ResaleTimeDto ResaleTime, TrendDto Trend,
    int? FocusTargetId, LiveCheckDto? RecentCheck, int OwnPriceCount, IReadOnlyList<EvidenceDto> Evidence);

/// <summary>"Watch this": creates the focus target with the default rule.</summary>
public sealed record FollowInputDto(ProductQuery Query, string Name, int RefreshMinutes, bool Alerts);

// ---- what is worth buying ----

/// <param name="GoodDeals">The best five of the whole market that fit the filters.</param>
/// <param name="CheckFirst">The best five that are cheap but not proven. Also those not seen for some days: show LastSeen.</param>
/// <param name="Products">Kinds of product with good deals first, best score first, then those with something to check. Up to 50.</param>
/// <param name="AboveBudget">Good deals and things to check first that cost more than the budget.</param>
/// <param name="LowestPriceGel">The cheapest active listing there is, for "you need at least".</param>
/// <param name="CanReadAnySite">False: every site is stopped or off, so nothing new arrives.</param>
public sealed record DiscoverDto(
    IReadOnlyList<ListingSummaryDto> GoodDeals, int GoodDealsTotal, IReadOnlyList<ListingSummaryDto> CheckFirst, int CheckFirstTotal,
    IReadOnlyList<DiscoverProductDto> Products, int ProductsTotal,
    int AboveBudget, decimal? LowestPriceGel, DateTimeOffset? LastNewListingAt, bool CanReadAnySite);

/// <param name="CostsSet">False: <paramref name="TypicalReturnPct"/> is the room before all costs, and <paramref name="MoneyNeededGel"/> has the margin instead of them.</param>
/// <param name="TypicalReturnPct">Median return of its good deals; null when there are only listings to check.</param>
/// <param name="MoneyNeededGel">Price and costs of the cheapest good deal, or of the cheapest listing to check.</param>
/// <param name="Score">0 to 100, only for the order. Not shown.</param>
public sealed record DiscoverProductDto(
    ProductSummaryDto Product, ItemSize Size, int GoodDealCount, int CheckFirstCount, bool CostsSet, decimal? TypicalReturnPct, decimal? MoneyNeededGel,
    ResaleTimeDto ResaleTime, Confidence Confidence, decimal Score, ListingSummaryDto BestListing);

// ---- check a deal, own prices ----

/// <param name="Comparables">Collected listings it was compared with, closest price first, up to 20.</param>
/// <param name="OwnPrices">The customer's own prices it was compared with.</param>
/// <param name="Plan">Verdict, most to pay, costs and profit, as for a collected listing.</param>
public sealed record DealCheckDto(
    int Id, DateTimeOffset CreatedAt, DealCheckInputDto Input, string Category, BuyPlanDto Plan, PriceRangeDto? NormalPrice,
    IReadOnlyList<ListingSummaryDto> Comparables, IReadOnlyList<OwnPriceDto> OwnPrices,
    IReadOnlyList<EvidenceDto> Evidence, IReadOnlyList<ChecklistItemDto> Checklist);

/// <summary>Costs for one item only. Null: the costs saved for the category.</summary>
public sealed record PlanInputDto(IReadOnlyList<CostItem>? Costs);

public sealed record OwnPriceDto(
    int Id, string CategoryCode, string Title, ListingAttributes Attributes, string? City, decimal? AreaM2,
    decimal Price, string Currency, decimal PriceGel, bool Sold, DateOnly SeenOn, string? Place);
public sealed record OwnPriceInputDto(
    string CategoryCode, string Title, ListingAttributes Attributes, string? City, decimal? AreaM2,
    decimal Price, string Currency, bool Sold, DateOnly SeenOn, string? Place);

// ---- live check ----

/// <param name="Pages">Most pages it will read.</param>
/// <param name="Seconds">About how long that takes.</param>
/// <param name="Recent">Finished less than 30 minutes ago: show it first and offer to check again.</param>
public sealed record LiveCheckEstimateDto(
    IReadOnlyList<LiveCheckSiteDto> Sites, int Pages, int Seconds, LiveCheckDto? Recent);

/// <param name="PagesLeftToday">Of the part of the day that is kept for live checks, not of the whole limit.</param>
/// <param name="Reason">off, stopped, categoryUnknown or dailyLimit when Pages is 0.</param>
public sealed record LiveCheckSiteDto(string SourceCode, int Pages, int PagesLeftToday, int DailyPageLimit, string? Reason);

/// <param name="RefreshMinutes">For Follow. Null: every hour.</param>
public sealed record LiveCheckInputDto(ProductQuery Query, string Name, KeepMode Keep, int? RefreshMinutes, bool Alerts);

/// <param name="Problem">refused, rateLimited, dailyLimit or failed, when a site did not give everything. appClosed or readingOff, when the app gave it up.</param>
/// <param name="ExpiresAt">When results that are not saved are removed.</param>
public sealed record LiveCheckDto(
    int Id, ProductQuery Query, string Name, KeepMode Keep, LiveCheckStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt, DateTimeOffset? ExpiresAt,
    IReadOnlyList<string> SourceCodes, string? CurrentSource, int PagesPlanned, int PagesRead, int ListingsRead, int NewCount,
    string? Problem, int? FocusTargetId);

/// <summary>Grows while the check runs. Listings that are not stored have the id 0 and open on the site only.</summary>
/// <param name="MatchCount">Listings that pass all filters, also the price.</param>
/// <param name="Groups">As on the product page. The id is 0 for a kind that is not stored.</param>
/// <param name="Others">As on the product page: the ordinary offers among the matches.</param>
public sealed record LiveCheckResultDto(
    LiveCheckDto Check, int MatchCount, int Comparables, PriceRangeDto? NormalPrice, NotEnoughReason? NotEnoughReason, decimal? MostToPayGel,
    IReadOnlyList<MarketGroupDto> Groups,
    IReadOnlyList<ListingSummaryDto> GoodDeals, IReadOnlyList<ListingSummaryDto> CheckFirst, IReadOnlyList<ListingSummaryDto> Others);

/// <summary>Changes "Just this once" to "Save and follow" while the results exist.</summary>
public sealed record KeepLiveCheckDto(int RefreshMinutes, bool Alerts);

// ---- evidence and checklist ----

/// <summary>One fact from outside the marketplaces. The web app writes the sentence from the code and the values.</summary>
/// <param name="Code">See TECHNICAL.md, section 7.9.</param>
/// <param name="Date">The day the fact is about or was read; null when not checked.</param>
public sealed record EvidenceDto(
    string Code, string SourceName, string? SourceUrl, EvidenceState State, EvidenceEffect Effect, DateOnly? Date,
    IReadOnlyDictionary<string, string> Values);

/// <param name="Result">Null = not ticked.</param>
public sealed record ChecklistItemDto(
    string Code, string Label, string? Url, ChecklistResult? Result, DateTimeOffset? CheckedAt);
/// <param name="Result">Null removes the tick.</param>
public sealed record ChecklistTickDto(string Code, ChecklistResult? Result);

// ---- history of one listing ----

public sealed record ListingVersionDto(
    DateTimeOffset SeenAt, string Title, string Category, string? CategoryCode, SellerType SellerType, string? City, decimal? AreaM2,
    ListingAttributes Attributes);
