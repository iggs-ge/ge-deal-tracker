using GeDeals.Core.Catalog;
using GeDeals.Core.Model;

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
public sealed record StatusDto(
    DateTimeOffset? CollectingSince, int HistoryDays, int MinHistoryDays, DataState TrendsState,
    int ListingCount, int ActiveListingCount, int SnapshotCount,
    string? RunningJob, int QueuedJobs,
    decimal? UsdRate, DateOnly? UsdRateValidFrom,
    bool TelegramConnected, IReadOnlyList<string> BlockedSources,
    DateTimeOffset? LastNewListingAt, int NewDealCount, long DatabaseBytes, DateTimeOffset? LastBackupAt);

// Settings use Model.AppSettings as request and response.

// ---- catalog ----

/// <param name="Cities">Where something is for sale now. The city field of a category also has what its sites offer, such as countries of cars.</param>
public sealed record CatalogDto(IReadOnlyList<CategoryDto> Categories, IReadOnlyList<string> Cities);
public sealed record CategoryDto(
    string Code, string LabelKa, string LabelEn, bool Valued,
    IReadOnlyList<string> SourceCodes, IReadOnlyList<FieldDto> Fields);
/// <param name="IncompleteOn">Sites that do not give all values of this field, so a filter on it can miss their listings.</param>
/// <param name="Options">Only for multi fields. Empty when nothing is known yet: the UI then accepts free text.</param>
public sealed record FieldDto(
    string Key, FieldType Type, string LabelKa, string LabelEn, bool Segment, string? Unit, string? ParentKey,
    IReadOnlyList<string> IncompleteOn, IReadOnlyList<OptionDto> Options);
public sealed record OptionDto(string Value, string LabelKa, string LabelEn, string? ParentValue);

// ---- sources ----

/// <param name="WatchedPagesPerDay">The part of the daily limit for all watched products together: so often the app can look at this site.</param>
public sealed record SourceDto(
    string Code, string Name, string BaseUrl, int ConnectorLevel, IReadOnlyList<string> Categories,
    bool Enabled, decimal MinSecondsBetweenRequests,
    DateTimeOffset? BlockedAt, string? BlockedReason, StopKind? BlockedKind, DateTimeOffset? RetryAfter,
    int DailyPageLimit, int PagesToday, int WatchedPagesPerDay,
    SourceHealth Health, int ListingCount, CollectionRunDto? LastRun, DateTimeOffset? LastSuccessAt, int ErrorsLast24h);
public enum SourceHealth { Ok, Warning, Error, Blocked, Off, NeverRun }
public sealed record SourceUpdateDto(bool Enabled, decimal MinSecondsBetweenRequests, int DailyPageLimit);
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
/// <param name="SitePostedDate">True posting date, only where the site gives one.</param>
/// <param name="Copies">How often the same item is listed now, with this one. Lists show the cheapest.</param>
public sealed record ListingSummaryDto(
    long Id, string SourceCode, string Url, string Title, string Category, string? CategoryCode, DealType DealType, SellerType SellerType,
    string? City, decimal? AreaM2, ListingAttributes Attributes, ListingStatus Status,
    decimal? Price, string? Currency, decimal? PriceGel, decimal? PriceUsd, decimal? PricePerM2Gel,
    int? Views, bool Promoted, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, DateTimeOffset? SitePostedDate, int Copies,
    int? GroupId, string? GroupName, ValuationDto? Valuation);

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
public sealed record MarketGroupDto(
    int Id, string Name, string Category, string? City, ListingAttributes KeyAttributes, int ListingCount,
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
/// <param name="Text">As sent to Telegram. The web app shows the listing and the reasons instead when they are there.</param>
public sealed record AlertDto(
    long Id, DateTimeOffset CreatedAt, AlertKind Kind, AlertChannel Channel, AlertStatus Status, string? StatusDetail, string? Code,
    long? ListingId, string? ListingTitle, string? SourceCode, IReadOnlyList<Reason> Reasons, string Text, DateTimeOffset? SentAt);

// ---- cost profiles, flips ----

public sealed record CostProfileDto(
    string Category, IReadOnlyList<CostItem> Costs, bool CostsSet, decimal NegotiationPct, decimal? MinProfitGel);
/// <summary>Saving marks the costs as set, also when the list is empty ("I have no costs").</summary>
public sealed record CostProfileInputDto(IReadOnlyList<CostItem> Costs, decimal NegotiationPct, decimal? MinProfitGel);

public sealed record FlipDto(
    int Id, long? ListingId, string Title, string Category,
    decimal BuyPriceGel, DateOnly BoughtAt, string? BoughtWhere, IReadOnlyList<ActualCost> ActualCosts, decimal TotalCostsGel,
    decimal? SellPriceGel, DateOnly? SoldAt, string? SoldWhere, string? Notes,
    decimal? MarketPriceAtBuyGel, decimal? ExpectedResaleGel, decimal? ExpectedProfitGel,
    decimal? RealProfitGel, decimal? RoiPct, int DaysHeld);
/// <param name="ListingId">Only used when creating; copies the estimate of that moment.</param>
public sealed record FlipInputDto(
    long? ListingId, string Title, string Category,
    decimal BuyPriceGel, DateOnly BoughtAt, string? BoughtWhere, IReadOnlyList<ActualCost> ActualCosts,
    decimal? SellPriceGel, DateOnly? SoldAt, string? SoldWhere, string? Notes);
public sealed record FlipsDto(IReadOnlyList<FlipDto> Items, FlipSummaryDto Summary);
public sealed record FlipSummaryDto(
    int OpenCount, int SoldCount, decimal InvestedOpenGel, decimal RealProfitGel,
    decimal? AverageDaysHeld, IReadOnlyList<FlipAccuracyDto> Accuracy);
/// <summary>How good the estimates were, per category, from sold flips that have an estimate.</summary>
/// <param name="MeasuredNegotiationPct">Median of 1 - sell price / market price at buy; null below 3 flips.</param>
public sealed record FlipAccuracyDto(
    string Category, int Count, decimal ExpectedProfitGel, decimal RealProfitGel, decimal? MeasuredNegotiationPct);
