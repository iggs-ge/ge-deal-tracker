using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Core.Contracts;

// What the host (GeDeals.Api) calls in the other projects. All are registered as scoped services.

/// <param name="RunIds">One collection_runs row per source.</param>
public sealed record CollectionResult(IReadOnlyList<int> RunIds, int NewCount, int ChangedCount, int RemovedCount);

/// <summary>Implemented in GeDeals.Collectors. Site errors are recorded in collection_runs, not thrown.</summary>
public interface ICollectionService
{
    /// <summary>Reads the newest listings of the target on each of its enabled, unblocked sources.</summary>
    /// <param name="atOnce">The customer pressed "Run now": the pages of the day are not spread (DailyPages.Free).</param>
    Task<CollectionResult> RunFocusTargetAsync(int focusTargetId, bool atOnce, CancellationToken ct);

    /// <summary>Continues the rolling sweep. Does nothing when today's page cap is used up.</summary>
    Task<CollectionResult> SweepFocusTargetAsync(int focusTargetId, CancellationToken ct);

    /// <summary>
    /// Reads one small slice of the whole market: the source category that waits longest, on each usable source that has pages left.
    /// No runs in the result: nothing was due.
    /// </summary>
    Task<CollectionResult> RotateAsync(CancellationToken ct);

    /// <summary>Asks the sites directly about listings not seen for a while, within the daily limit.</summary>
    Task<CollectionResult> CheckMissingListingsAsync(CancellationToken ct);

    /// <summary>Loads makes, districts, part types and so on into catalog_options where the site offers them.</summary>
    /// <returns>The run of every site that refused, for the health check.</returns>
    Task<IReadOnlyList<int>> RefreshCatalogAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors. "Check now" (docs/TECHNICAL.md, section 4.13).</summary>
public interface ILiveCheckService
{
    /// <summary>What a check would ask. Calls no site.</summary>
    Task<LiveCheckEstimateDto> EstimateAsync(ProductQuery query, CancellationToken ct);

    /// <summary>Reads the sites, page by page, until enough is read, the user stops it, or a limit is reached.</summary>
    Task<CollectionResult> RunAsync(int liveCheckId, CancellationToken ct);

    /// <summary>Moves the temporary listings of the check into the history and follows the product. Null: the results are gone.</summary>
    /// <returns>The id of the focus target.</returns>
    Task<int?> KeepAsync(int liveCheckId, int refreshMinutes, bool alerts, CancellationToken ct);

    /// <summary>Removes the temporary listings of checks that are older than their time.</summary>
    Task DeleteExpiredAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors. Official sources behind the suggestions (section 7.9).</summary>
public interface IEvidenceCollector
{
    /// <summary>Asks the official sources for what is due and stores new answers in external_facts.</summary>
    /// <returns>One run per source that was asked.</returns>
    Task<CollectionResult> RefreshAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors.</summary>
public interface IRateService
{
    /// <summary>Stores the NBG rates that apply today (Tbilisi). Records a Rates run.</summary>
    Task RefreshAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IValuationService
{
    /// <summary>Groups listings, writes today's market prices and listing valuations. Category null = every valued one.</summary>
    /// <param name="everything">
    /// True when the rules of the calculation changed (costs, settings) and once a day. False after a reading: only families with a
    /// listing that was seen, changed or removed since their last calculation.
    /// </param>
    Task RecomputeAsync(string? category, bool everything, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. Read-only answers for the screens.</summary>
public interface IAdvisorService
{
    /// <summary>Null when the listing does not exist.</summary>
    Task<BuyPlanDto?> GetBuyPlanAsync(long listingId, CancellationToken ct);
    /// <summary>Listings the market price of this listing is based on, closest price first.</summary>
    Task<IReadOnlyList<ListingSummaryDto>> GetComparablesAsync(long listingId, int take, CancellationToken ct);
    /// <summary>Groups with the most comparables first.</summary>
    Task<PagedDto<MarketGroupDto>> GetMarketGroupsAsync(string? category, string? search, int page, int pageSize, CancellationToken ct);
    Task<MarketGroupDetailDto?> GetMarketGroupAsync(int groupId, int days, CancellationToken ct);
}

/// <param name="MaxSize">The hardest to move that is still fine: Small, Medium or Large. Null: everything, also vehicles and property.</param>
/// <param name="CategoryCode">Only below this node.</param>
public sealed record DiscoverQuery(decimal? BudgetGel, string? City, ItemSize? MaxSize, string? CategoryCode);

/// <summary>Implemented in GeDeals.Valuation. Read-only answers about products (sections 7.5 to 7.7).</summary>
public interface IProductService
{
    Task<SearchDto> SearchAsync(string text, CancellationToken ct);
    /// <summary>Null when the category does not exist.</summary>
    Task<ProductViewDto?> GetProductAsync(ProductQuery query, CancellationToken ct);
    Task<DiscoverDto> DiscoverAsync(DiscoverQuery query, CancellationToken ct);
    /// <summary>Null when the check does not exist.</summary>
    Task<LiveCheckResultDto?> GetLiveCheckResultAsync(int liveCheckId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. "Check a deal" (section 7.8).</summary>
public interface IDealCheckService
{
    /// <summary>Calculated now from collected listings and the customer's own prices. Null when it does not exist.</summary>
    Task<DealCheckDto?> GetAsync(int dealCheckId, CancellationToken ct);
    /// <summary>The buy plan of a collected listing with costs for this item only. Saves nothing.</summary>
    Task<BuyPlanDto?> PlanWithCostsAsync(long listingId, IReadOnlyList<CostItem>? costs, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. Reads external_facts and the customer's ticks (section 7.9).</summary>
public interface IEvidenceService
{
    Task<IReadOnlyList<EvidenceDto>> ForProductAsync(ProductQuery query, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ForListingAsync(long listingId, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ForDealCheckAsync(int dealCheckId, CancellationToken ct);
    /// <summary>Exactly one of the two ids.</summary>
    Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(long? listingId, int? dealCheckId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IRuleService
{
    /// <summary>Refreshes focus_matches, records new deals and their alerts. Returns the number of new deals.</summary>
    Task<int> EvaluateAsync(int focusTargetId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IAlertService
{
    /// <summary>True when a bot token and chat id are configured. Does not call Telegram.</summary>
    bool TelegramConnected { get; }

    /// <summary>Records a health alert when the given runs failed, were blocked or suddenly returned nothing.</summary>
    Task CheckHealthAsync(IReadOnlyList<int> runIds, CancellationToken ct);
}
