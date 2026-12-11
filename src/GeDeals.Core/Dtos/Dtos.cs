using GeDeals.Core.Catalog;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Core.Dtos;

// The HTTP API contract. web/src/api/types.ts mirrors this file name by name; a test compares them.
// Amounts are GEL unless the name says otherwise. Percentages are 0-100 numbers.

public sealed record PagedDto<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

// ---- status, settings ----

/// <param name="CollectingSince">First snapshot in the database; null when nothing was collected yet.</param>
/// <param name="TrendsState">Collecting until MinHistoryDays of history exist.</param>
/// <param name="RunningJob">Text such as "focus:3" or "sweep:3"; null when idle.</param>
/// <param name="LastNewListingAt">When the newest listing was first seen.</param>
/// <param name="NewDealCount">Items found on the watch list that the customer has not seen yet. Not all of them are good deals.</param>
/// <param name="DatabaseBytes">Size of the database on disk.</param>
/// <param name="ExtensionFolder">Where the extension of "Save this page" is on this PC. The customer chooses this folder in Chrome.</param>
/// <param name="ReadsSites">False: the app was started without reading, so it looks at no site.</param>
/// <param name="NewShopFindCount">Messages of "My list" about shops that the customer has not seen yet.</param>
/// <param name="ShopPriceCount">Prices of shops that we know, also old ones.</param>
/// <param name="UsdRateDaysOld">Days from <paramref name="UsdRateValidFrom"/> to today in Tbilisi (docs/PLAN_0.11.md, section 9). Null: no rate.</param>
public sealed record StatusDto(
    DateTimeOffset? CollectingSince, int HistoryDays, int MinHistoryDays, DataState TrendsState,
    int ListingCount, int ActiveListingCount, int SnapshotCount,
    string? RunningJob, int QueuedJobs,
    decimal? UsdRate, DateOnly? UsdRateValidFrom,
    bool TelegramConnected, IReadOnlyList<string> BlockedSources,
    DateTimeOffset? LastNewListingAt, int NewDealCount, long DatabaseBytes, DateTimeOffset? LastBackupAt, string ExtensionFolder, bool ReadsSites,
    int NewShopFindCount, int ShopPriceCount,
    DateTimeOffset? LastRestoreCheckAt, bool? LastRestoreCheckOk, DateTimeOffset? SecondCopyAt, string? SecondCopyFolder, int? UsdRateDaysOld,
    bool SignIn);

// Settings use Model.AppSettings as request and response.

// ---- data health (docs/PLAN_0.10.md, section 8) ----

/// <summary>The whole database in one line.</summary>
/// <param name="ShopPrices">Goods of shops with a price, as on the page Data.</param>
/// <param name="Shops">Sites with goods that are offered now.</param>
/// <param name="SeenIn7DaysPct">Of the goods that are offered now, seen in the last 7 days. Null without any.</param>
/// <param name="HistorySince">The first day of our own history of shop prices.</param>
/// <param name="UsualFrom">From this day a usual price can be known: 14 days of history.</param>
/// <param name="Products">Products with goods that are offered now.</param>
/// <param name="InTwoOrMoreShops">Of these, in 2 or more shops.</param>
/// <param name="NeedYou">Sites of Georgia with something for the owner to do, as on the page Sites; <see cref="Errors"/> of the same list. Markets abroad: <see cref="Markets"/>.</param>
/// <param name="Errors">Sites whose health is Error.</param>
/// <param name="RestoreCheckRunning">A restore is being checked now.</param>
/// <param name="Markets">The markets abroad, also those that are off (docs/PLAN_0.11.md, section 9). Georgia is the rest of this answer.</param>
public sealed record DataHealthDto(
    int ShopPrices, int Shops, int Listings, decimal? SeenIn7DaysPct, DateOnly? HistorySince, DateOnly? UsualFrom, int Products, int InTwoOrMoreShops,
    int NeedYou, int Errors, RestoreCheckDto? LastRestoreCheck, bool RestoreCheckRunning, SecondCopyDto SecondCopy, IReadOnlyList<MarketHealthDto> Markets);
/// <param name="File">The name of the daily backup.</param>
/// <param name="Counts">Rows of each counted table in the restored copy.</param>
/// <param name="Problem">Why it failed, or why it was not checked.</param>
public sealed record RestoreCheckDto(DateTimeOffset At, bool Ok, string File, IReadOnlyDictionary<string, long> Counts, string? Problem);
/// <param name="Folder">The drive that the owner chose. Null: none.</param>
/// <param name="At">The last copy that was written.</param>
/// <param name="MissingSince">Since then each copy failed, for example because the drive is not connected.</param>
/// <param name="Problem">Of the last copy that failed.</param>
public sealed record SecondCopyDto(string? Folder, DateTimeOffset? At, DateTimeOffset? MissingSince, string? Problem);
/// <summary>A drive of this PC that can hold the second copy: another one than the backups, not on the network.</summary>
/// <param name="Root">For example E:, the root of the drive.</param>
public sealed record DriveDto(string Root, string Label, long FreeBytes, bool Removable);

// ---- catalog ----

/// <param name="Cities">Where something is for sale now. The city field of a category also has what its sites offer, such as countries of cars.</param>
public sealed record CatalogDto(IReadOnlyList<CategoryDto> Categories, IReadOnlyList<string> Cities);
public sealed record CategoryDto(
    string Code, string Label, bool Valued,
    IReadOnlyList<string> SourceCodes, IReadOnlyList<FieldDto> Fields);
/// <param name="IncompleteOn">Sites that do not give all values of this field, so a filter on it can miss their listings.</param>
/// <param name="Options">Only for multi fields. Empty when nothing is known yet: the UI then accepts free text.</param>
public sealed record FieldDto(
    string Key, FieldType Type, string Label, bool Segment, string? Unit, string? ParentKey,
    IReadOnlyList<string> IncompleteOn, IReadOnlyList<OptionDto> Options);
public sealed record OptionDto(string Value, string Label, string? ParentValue);

// ---- sources ----

/// <param name="WatchedPagesPerDay">The part of the daily limit for all watched products together: so often the app can look at this site.</param>
/// <param name="LastRun">Of the app. Pages that the user saved are not in it, and not in the health: they say nothing about the site.</param>
/// <param name="SavedAt">When the user last saved a page of this site.</param>
/// <param name="ReadEveryDays">Shops only: 1, 2 or 7.</param>
/// <param name="ShopItemCount">Shops only: prices that were read here, also old ones.</param>
/// <param name="NotRecognisedCount">Shops only: those of which we know only roughly what they are.</param>
/// <param name="RoundDays">Shops only: days until everything was read once, at this limit. Null: never.</param>
/// <param name="RoundDoneOn">Shops only: the day when the last round was complete.</param>
/// <param name="CutLists">Shops only: lists that show only their first part.</param>
/// <param name="Reader">The shop system, when no code of its own reads it.</param>
/// <param name="Own">Added by the customer.</param>
/// <param name="Sells">Codes of kinds. Empty: not said.</param>
/// <param name="SiteGoods">So many the shop says that it has.</param>
/// <param name="Goods">So many of them we know and did not see disappear.</param>
/// <param name="NextOn">The next day with a request. Null: never.</param>
/// <param name="NeedsYou">A person should look at it.</param>
/// <param name="TermsUrl">Its rules.</param>
/// <param name="ShopGroup">Of shop-sites.json: electronics, food and so on. Null: not a shop of the file.</param>
/// <param name="OffBecause">Off until the customer switches it on by itself: shopify, adults. The page of sites never switches it on with others.</param>
/// <param name="TroubleSince">The first day of the trouble behind <paramref name="NeedsYou"/>, when it is one of its pages.</param>
/// <param name="Moved">Its lists that the site sends to another address for good, and that are not left out (docs/PLAN_0.10.md, section 4.5).</param>
/// <param name="LastSeenOn">Shops only: the last day on which a price of it was seen. Its prices are current for 7 days from then.</param>
/// <param name="SeenIn7DaysPct">Of its goods that are offered now, seen in the last 7 days: its prices are current (docs/research/reading-check-2026-12-08.md). Null without any.</param>
/// <param name="UnknownStockPct">Of its goods that are offered now, without a word about the stock.</param>
/// <param name="NotRecognisedPct">Of all its goods, of no kind that the app knows.</param>
/// <param name="NewSinceYesterday">From the rows of source_days of today or yesterday and the day before. Null when they are missing.</param>
/// <param name="GoneSinceYesterday">Net: goods that came back count against it.</param>
/// <param name="SiteGoodsTrusted">The number that the site gives is not below what we read, so it can be used.</param>
/// <param name="ShareOfSitePct">Our goods of the number that the site gives, only when it is trusted.</param>
public sealed record SourceDto(
    string Code, string Name, string BaseUrl, int ConnectorLevel, IReadOnlyList<string> Categories,
    bool Enabled, decimal MinSecondsBetweenRequests,
    DateTimeOffset? BlockedAt, string? BlockedReason, StopKind? BlockedKind, DateTimeOffset? RetryAfter,
    int DailyPageLimit, int PagesToday, int WatchedPagesPerDay,
    SourceHealth Health, int ListingCount, CollectionRunDto? LastRun, DateTimeOffset? LastSuccessAt, DateTimeOffset? SavedAt, int ErrorsLast24h,
    SourceGroup Group, int ReadEveryDays, int ShopItemCount, int NotRecognisedCount, int? RoundDays, DateOnly? RoundDoneOn, int CutLists,
    string? Reader, bool Own, IReadOnlyList<string> Sells, int? SiteGoods, int Goods, DateOnly? NextOn, SiteTrouble? NeedsYou, string? TermsUrl, bool FirstForMe,
    string? ShopGroup, string? OffBecause, DateOnly? TroubleSince, IReadOnlyList<MovedListDto> Moved, DateOnly? LastSeenOn,
    decimal? SeenIn7DaysPct, decimal? UnknownStockPct, decimal? NotRecognisedPct, int? NewSinceYesterday, int? GoneSinceYesterday, bool SiteGoodsTrusted, decimal? ShareOfSitePct,
    string Market, AbroadSourceDto? Abroad);
/// <summary>A list of a shop that moved for good.</summary>
/// <param name="List">Its key, as in shop_lists.</param>
/// <param name="To">The whole address it moved to.</param>
/// <param name="OtherSite">On another site, or without https: it is never followed, and the list is out of the round until the customer leaves it out.</param>
public sealed record MovedListDto(string List, string To, DateTimeOffset At, bool OtherSite);
/// <summary>May a shop whose robots.txt is a web page be read as if it had none?</summary>
public sealed record NoRobotsDto(bool Yes);
/// <param name="Codes">Many at once.</param>
/// <param name="Enabled">Null: it stays.</param>
/// <param name="FirstForMe">These are read before the others. Null: it stays.</param>
public sealed record SourcesUpdateDto(string[] Codes, bool? Enabled = null, bool? FirstForMe = null);
/// <summary>How a site was before the change, for Undo. One that cannot be switched on is not in the answer.</summary>
public sealed record SourceStateDto(string Code, bool Enabled, bool FirstForMe);
/// <summary>The parts of the page "Sites". Other: the bank and the official sources of facts. Abroad: the APIs of other markets (docs/PLAN_0.11.md, section 4).</summary>
public enum SourceGroup { Shop, SecondHand, Other, Abroad }
public enum SourceHealth { Ok, Warning, Error, Blocked, Off, NeverRun }
/// <param name="ReadEveryDays">Null: it stays.</param>
public sealed record SourceUpdateDto(bool Enabled, decimal MinSecondsBetweenRequests, int DailyPageLimit, int? ReadEveryDays = null);
public sealed record LookStartDto(string Address);
/// <param name="Sells">Codes of kinds. Empty: anything.</param>
/// <param name="Codes">What the codes of the shop are.</param>
/// <param name="Condition">New, used or notSaid.</param>
public sealed record LookSaveDto(string[] Sells, ShopCodeKind Codes, ShopRowCondition Condition);
public sealed record RulesAnswerDto(RulesAnswer Answer);
/// <summary>What is known of a shop that the customer looks at. Asked and Most: its requests.</summary>
public sealed record LookDto(
    string Code, string BaseUrl, LookStep Step, int Asked, int Most, DateOnly Since, string? Problem, RulesAnswer? Answer, string? RulesUrl, IReadOnlyList<string> Links, IReadOnlyList<string> Sentences,
    string? System, int? Goods, int? Pages, IReadOnlyList<LookGood> Preview);
public sealed record CollectionRunDto(
    int Id, RunKind Kind, string SourceCode, int? FocusTargetId, string? FocusTargetName, string? CategoryCode,
    DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, RunStatus Status, StopReason? StopReason,
    int? FirstPage, int? LastPage, int PagesFetched, int? TotalPages,
    int ItemsSeen, int NewCount, int ChangedCount, int RemovedCount, bool Complete, string? Error);

// ---- focus targets ----

public sealed record FocusTargetDto(
    int Id, string Name, string Category, string? CategoryCode, IReadOnlyList<string> SourceCodes,
    IReadOnlyDictionary<string, FilterValue> Filters, int RefreshMinutes, IReadOnlyList<int> RuleIds,
    bool AlertsEnabled, bool Active,
    DateTimeOffset? LastFocusRunAt, DateTimeOffset? NextFocusRunAt, int MatchCount, int NewDealCount,
    IReadOnlyList<CoverageDto> Coverage);
/// <summary>How much of the segment the rolling sweep has read on one source.</summary>
/// <param name="PagesCovered">Pages read in the current pass.</param>
/// <param name="Percent">Null when the site does not report a total.</param>
/// <param name="DaysForFullPass">At the current cap; null when the total is unknown.</param>
/// <param name="RemovalsDetected">False: the segment does not fit in the pages of one day, so sold listings are not noticed.</param>
public sealed record CoverageDto(
    string SourceCode, int PagesCovered, int? TotalPages, int? TotalCount, decimal? Percent,
    int PageCapPerDay, int? DaysForFullPass, DateTimeOffset? LastSweepAt, DateTimeOffset? LastFullPassAt, bool RemovalsDetected);
public sealed record FocusTargetInputDto(
    string Name, string Category, string? CategoryCode, IReadOnlyList<string> SourceCodes,
    IReadOnlyDictionary<string, FilterValue> Filters, int RefreshMinutes, IReadOnlyList<int> RuleIds,
    bool AlertsEnabled, bool Active);
/// <param name="Kind">Focus or Sweep.</param>
public sealed record RunRequestDto(RunKind Kind);
/// <param name="Reason">alreadyQueued, noSite, sweepDone, dailyLimit or workerOff when it was not queued.</param>
public sealed record RunQueuedDto(bool Queued, string? Reason);

// ---- listings ----

/// <param name="Id">0: seen in a live check only, so it has no page of its own.</param>
/// <param name="SavedAt">Only when the user saw it last, on a page that they saved. The same time as LastSeen then.</param>
/// <param name="SitePostedDate">True posting date, only where the site gives one.</param>
/// <param name="Copies">How often the same item is listed now, with this one. Lists show the cheapest.</param>
/// <param name="StaleSince">Its site stopped us and it was not seen for more than 3 days: the day it was seen last. It may be gone.</param>
public sealed record ListingSummaryDto(
    long Id, string SourceCode, string Url, string Title, string Category, string? CategoryCode, DealType DealType, SellerType SellerType,
    string? City, decimal? AreaM2, ListingAttributes Attributes, ListingStatus Status,
    decimal? Price, string? Currency, decimal? PriceGel, decimal? PriceUsd, decimal? PricePerM2Gel,
    int? Views, bool Promoted, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, DateTimeOffset? SavedAt, DateTimeOffset? SitePostedDate, int Copies,
    int? GroupId, string? GroupName, ValuationDto? Valuation, DateOnly? StaleSince = null);

/// <summary>Null on a listing that was never valued. Which amounts a verdict has: TECHNICAL.md, section 7.3.</summary>
/// <param name="MarketLowGel">Half of the similar ones ask between low and high.</param>
/// <param name="ExpectedResaleGel">Careful: from the cheaper quarter of similar ones.</param>
/// <param name="RoomGel">Resale minus asking price: left for all costs and the profit.</param>
/// <param name="NetProfitGel">Null while the costs are not set.</param>
/// <param name="MaxBuyGel">Never above the asking price.</param>
public sealed record ValuationDto(
    Verdict Verdict, NotEnoughReason? NotEnoughReason, Confidence Confidence, int Comparables,
    decimal? MarketPriceGel, decimal? MarketLowGel, decimal? MarketHighGel, decimal? BelowMarketPct,
    decimal? ExpectedResaleGel, decimal? RoomGel, decimal? CostsGel, bool CostsSet, decimal? NetProfitGel, decimal? TotalCostGel,
    decimal? MaxBuyGel, decimal? FirstOfferGel, decimal? RoiPct, ScoreDto? Score,
    IReadOnlyList<WarningCode> Warnings);

/// <summary>Score = 100 x RoiFactor x SpeedFactor x ConfidenceFactor. Only for the order of lists, customers do not see it.</summary>
public sealed record ScoreDto(decimal Value, decimal RoiFactor, decimal SpeedFactor, decimal ConfidenceFactor);

public sealed record SnapshotDto(
    DateTimeOffset SeenAt, SnapshotReason Reason, ListingStatus Status,
    decimal? Price, string? Currency, decimal? PriceGel, decimal? PriceUsd, int? Views, bool Promoted);

public sealed record SiteEstimateDto(decimal? EstimateGel, decimal? MinGel, decimal? MaxGel);

/// <param name="Duplicates">Same item posted more than once (same VIN, or same property data and price).</param>
/// <param name="Versions">Title, category and attributes as they were, oldest first.</param>
/// <param name="FlipId">The newest purchase made from this listing.</param>
public sealed record ListingDetailDto(
    ListingSummaryDto Listing, string? Vin,
    DateTimeOffset? SiteOrderDate, DateTimeOffset? SitePostedDate, DateTimeOffset? RemovedAt,
    SiteEstimateDto? SiteEstimate, IReadOnlyList<SnapshotDto> Snapshots,
    MarketPointDto? Market, BuyPlanDto BuyPlan,
    IReadOnlyList<ListingSummaryDto> Comparables, IReadOnlyList<ListingSummaryDto> Duplicates,
    IReadOnlyList<ListingVersionDto> Versions, IReadOnlyList<EvidenceDto> Evidence, IReadOnlyList<ChecklistItemDto> Checklist, int? FlipId);

// ---- advisor ----

/// <param name="Days">Median days on market; null unless State is Ok.</param>
/// <param name="RemovedCount">Removed listings the estimate is based on.</param>
public sealed record ResaleTimeDto(DataState State, decimal? Days, int RemovedCount);

/// <param name="Pct">Median change over 30 days; null unless State is Ok.</param>
public sealed record TrendDto(DataState State, decimal? Pct);

/// <summary>One place to buy or sell: site + city, and seller type when buying.</summary>
/// <param name="ExpectedNetGel">When selling: median after negotiation and the costs of selling there.</param>
public sealed record ChannelDto(
    string SourceCode, string? City, SellerType? SellerType, int ListingCount,
    decimal MedianGel, decimal? MedianPerM2Gel, decimal? ExpectedNetGel, ResaleTimeDto ResaleTime);

public sealed record PlanCostDto(string Name, decimal AmountGel);

/// <summary>When Verdict is NotEnoughData, NoPrice or NotValued there is no recommendation and the amounts are null.</summary>
/// <param name="MinProfitGel">Null = not set by the user, only MarginPct was used.</param>
/// <param name="MarginPct">Part of the buying price that must be left, also for costs that are not set.</param>
/// <param name="FromNeighbours">How many of the similar ones are from the next year or size, because there were too few.</param>
public sealed record BuyPlanDto(
    ValuationDto? Valuation, Verdict Verdict, int MinComparables, int FromNeighbours,
    decimal? AskingGel, decimal? SuggestedListPriceGel, decimal NegotiationPct, decimal? MinProfitGel, decimal MarginPct,
    IReadOnlyList<PlanCostDto> Costs, ResaleTimeDto ResaleTime, TrendDto Trend,
    IReadOnlyList<ChannelDto> WhereToSell, IReadOnlyList<Reason> Reasons);

// ---- market ----

public sealed record MarketPointDto(
    DateOnly Day, GroupBasis Basis, int Comparables, decimal? MedianGel, decimal? MedianUsd,
    decimal? P25Gel, decimal? P75Gel, decimal? MedianPerM2Gel, decimal? P25PerM2Gel, decimal? P75PerM2Gel, int ActiveCount, int RemovedCount,
    decimal? DaysOnMarket, Confidence Confidence);

/// <param name="ListingCount">Active listings, one per item. On a product page and in a live check only those of the choice.</param>
/// <param name="State">NotEnoughData when Latest has no median.</param>
/// <param name="NotEnoughReason">Why there is no normal price; null when there is one.</param>
/// <param name="Latest">Null when the group never had a normal price.</param>
/// <param name="Comparables">How many count for the normal price, also when they are too few. Listings from a page sorted by price do not.</param>
public sealed record MarketGroupDto(
    int Id, string Name, string Category, string? City, ListingAttributes KeyAttributes, int ListingCount, int Comparables,
    DataState State, NotEnoughReason? NotEnoughReason, MarketPointDto? Latest, ResaleTimeDto ResaleTime, TrendDto Trend);

public sealed record MarketGroupDetailDto(MarketGroupDto Group, IReadOnlyList<MarketPointDto> Points);

// ---- rules, deals, alerts ----

public sealed record RuleDto(
    int Id, string Name, MatchMode Match, IReadOnlyList<RuleCondition> Conditions, AlertChannel Channel, bool Enabled,
    bool IsDefault, IReadOnlyList<int> FocusTargetIds, int DealCount);
/// <summary>Rules are attached to focus targets from the focus target side.</summary>
public sealed record RuleInputDto(
    string Name, MatchMode Match, IReadOnlyList<RuleCondition> Conditions, AlertChannel Channel, bool Enabled);

/// <summary>One listing with everything that fired for it.</summary>
public sealed record DealDto(
    ListingSummaryDto Listing, DateTimeOffset FiredAt, DealStatus Status, IReadOnlyList<DealHitDto> Hits);
public sealed record DealHitDto(
    long DealId, int RuleId, string RuleName, int FocusTargetId, string FocusTargetName,
    DateTimeOffset FiredAt, decimal PriceGel, IReadOnlyList<Reason> Reasons);
public sealed record DealStatusInputDto(DealStatus Status);
/// <summary>The new finds that were on the screen are no longer new.</summary>
public sealed record DealsSeenDto(IReadOnlyList<long> ListingIds);

/// <param name="Code">Health alerts: refused, rateLimited, failed or empty.</param>
/// <param name="ListingName">In English, see <see cref="Catalog.ListingName"/>.</param>
/// <param name="Text">As sent to Telegram. The web app shows the listing and the reasons instead when they are there.</param>
public sealed record AlertDto(
    long Id, DateTimeOffset CreatedAt, AlertKind Kind, AlertChannel Channel, AlertStatus Status, string? StatusDetail, string? Code,
    long? ListingId, string? ListingName, string? SourceCode, IReadOnlyList<Reason> Reasons, string Text, DateTimeOffset? SentAt, long? ShopProductId, int? FlipId = null);

// ---- cost profiles, flips ----

public sealed record CostProfileDto(
    string Category, IReadOnlyList<CostItem> Costs, bool CostsSet, decimal NegotiationPct, decimal? MinProfitGel);
/// <summary>Saving marks the costs as set, also when the list is empty ("I have no costs").</summary>
public sealed record CostProfileInputDto(IReadOnlyList<CostItem> Costs, decimal NegotiationPct, decimal? MinProfitGel);

/// <param name="BuyPriceGel">For all pieces.</param>
/// <param name="RealProfitGel">Of what was sold, without its costs and the selling fee. Null before the first sale.</param>
/// <param name="BreakEvenGel">Each piece must bring at least so much.</param>
/// <param name="Sales">Empty with a selling price: everything was sold at once.</param>
/// <param name="ShopNow">The cheapest shop now. Null: no current price, or no product of shops.</param>
/// <param name="BelowBreakEven">Shops ask less than the break-even.</param>
/// <param name="SecondHand">What private ads of the same model ask (docs/PLAN_0.9.md, section 5). Null: no product of shops.</param>
/// <param name="AskGel">The price to ask for each piece: the middle of the ads. Null: we cannot say, or nothing is left.</param>
/// <param name="AskLeftOverGel">If the pieces that are left sell at <paramref name="AskGel"/>, after the fee. Below 0: short of what was put in.</param>
/// <param name="CarefulLeftOverGel">If they sell at the careful price of <paramref name="SecondHand"/>.</param>
public sealed record FlipDto(
    int Id, long? ListingId, string Title, string Category,
    decimal BuyPriceGel, DateOnly BoughtAt, string? BoughtWhere, IReadOnlyList<ActualCost> ActualCosts, decimal TotalCostsGel,
    decimal? SellPriceGel, DateOnly? SoldAt, string? SoldWhere, string? Notes,
    decimal? MarketPriceAtBuyGel, decimal? ExpectedResaleGel, decimal? ExpectedProfitGel,
    decimal? RealProfitGel, decimal? RoiPct, int DaysHeld,
    long? ShopProductId, int Pieces, int PiecesLeft, bool Planned, decimal? HopedPriceGel, DateOnly? SellBy, decimal SellingFeePct,
    IReadOnlyList<FlipSale> Sales, ResellEvidence? Evidence, decimal BreakEvenGel, ShopNowDto? ShopNow, bool BelowBreakEven,
    SecondHandDto? SecondHand = null, decimal? AskGel = null, decimal? AskLeftOverGel = null, decimal? CarefulLeftOverGel = null, FlipHoldDto? Hold = null);

/// <summary>Facts with their day, never advice: "sell" stands only on the button that records a sale (docs/PLAN_0.9.md, section 6.2).</summary>
/// <param name="BoughtDayPrice">The cheapest daily price of shops on the day of the purchase. Its own price each when no shop price of that day is known.</param>
/// <param name="Line">The lower of the break-even and <paramref name="BoughtDayPrice"/>. Shops below the break-even alone would be true from the first day.</param>
/// <param name="BelowLine">The cheapest shop now asks less than <paramref name="Line"/>.</param>
/// <param name="LowestSinceBought">The cheapest daily price of today is below that of the day of the purchase and not above any day since.</param>
/// <param name="From">The cheapest daily price 14 days ago. Null unless the direction is known.</param>
/// <param name="To">The cheapest daily price of today. Null: no price of shops is known.</param>
/// <param name="JudgeOn">With TooEarly: 14 days after the first own price. Null: it can be said, or nobody knows when (no price, or too few looks).</param>
/// <param name="DaysLeft">Until the day he gave. Below 0: past it. Null: no day.</param>
/// <param name="TiedUpLeft">What the pieces that are left cost, with their costs.</param>
/// <param name="Order">1 is the first to look at: past the day, below the line, falling, fewest days left, longest held.</param>
public sealed record FlipHoldDto(
    decimal BoughtDayPrice, decimal Line, bool BelowLine, bool LowestSinceBought, HoldDirection Direction, decimal? From, decimal? To, DateOnly? JudgeOn,
    int? DaysLeft, int DaysHeld, decimal TiedUpLeft, int Order);

/// <summary>The cheapest daily price of shops today against 14 days ago: 3% and more up is rising, 3% and more down is falling.</summary>
public enum HoldDirection { Rising, Steady, Falling, TooEarly }
/// <param name="ListingId">Only used when creating; copies the estimate of that moment.</param>
/// <param name="SellPriceGel">Not used when there are single sales: those decide.</param>
/// <param name="BoughtAt">Of a plan: the planned day.</param>
/// <param name="Evidence">Why it is bought. Only used when creating.</param>
/// <param name="Track">Only used when creating: follow the product in "My list", so that its price in shops stays current.</param>
public sealed record FlipInputDto(
    long? ListingId, string Title, string Category,
    decimal BuyPriceGel, DateOnly BoughtAt, string? BoughtWhere, IReadOnlyList<ActualCost> ActualCosts,
    decimal? SellPriceGel, DateOnly? SoldAt, string? SoldWhere, string? Notes,
    long? ShopProductId = null, int Pieces = 1, bool Planned = false, decimal? HopedPriceGel = null, DateOnly? SellBy = null, decimal SellingFeePct = 0,
    ResellEvidence? Evidence = null, bool Track = false);
/// <param name="AmountGel">Received for all these pieces, before the fee.</param>
public sealed record FlipSaleInputDto(DateOnly Day, int Pieces, decimal AmountGel, string? Where = null);
/// <summary>A plan becomes a purchase.</summary>
/// <param name="BuyPriceGel">For all pieces. Null: as planned.</param>
public sealed record FlipBuyInputDto(DateOnly Day, decimal? BuyPriceGel = null, string? Where = null, bool Track = false);
public sealed record FlipsDto(IReadOnlyList<FlipDto> Items, FlipSummaryDto Summary);
/// <summary>Plans are in none of these numbers.</summary>
/// <param name="InvestedOpenGel">In the pieces that are not sold.</param>
/// <param name="RealProfitGel">Of everything that was sold, also of a part.</param>
/// <param name="Reasons">How purchases ended that were made for one reason, from 5 on.</param>
public sealed record FlipSummaryDto(
    int OpenCount, int SoldCount, decimal InvestedOpenGel, decimal RealProfitGel,
    decimal? AverageDaysHeld, IReadOnlyList<FlipAccuracyDto> Accuracy, IReadOnlyList<FlipReasonDto> Reasons);
/// <param name="Better">So many brought more than they cost.</param>
public sealed record FlipReasonDto(ResellReason Code, int Count, int Better);
/// <summary>How good the estimates were, per category, from sold flips that have an estimate.</summary>
/// <param name="MeasuredNegotiationPct">Median of 1 - sell price / market price at buy; null below 3 flips.</param>
public sealed record FlipAccuracyDto(
    string Category, int Count, decimal ExpectedProfitGel, decimal RealProfitGel, decimal? MeasuredNegotiationPct);
