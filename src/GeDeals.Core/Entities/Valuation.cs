using GeDeals.Core.Model;

namespace GeDeals.Core.Entities;

public class ProductGroup
{
    public int Id { get; set; }
    public required string Category { get; set; }
    /// <summary>Grouping key, unique inside the category.</summary>
    public required string Key { get; set; }
    /// <summary>The key without its ordered part (year, size band).</summary>
    public required string FamilyKey { get; set; }
    /// <summary>Year or size band number. Neighbours are the same family with Ordinal +-1. Null: no neighbours.</summary>
    public int? Ordinal { get; set; }
    public required string Name { get; set; }
    public string? City { get; set; }
    public ListingAttributes KeyAttributes { get; set; } = new();
    /// <summary>Goods without brand and model: only their titles look alike. Never more than "check first".</summary>
    public bool AlikeByTitle { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
}

/// <summary>
/// A kind of product as a customer would name it: "Toyota Prius", "flats in Vake", "iPhone 13". It holds all product groups
/// (years, sizes, conditions) of that kind. Every recompute refreshes the counts.
/// </summary>
public class Product
{
    public int Id { get; set; }
    public required string Category { get; set; }
    public required string CategoryCode { get; set; }
    public CategoryNode? CategoryNode { get; set; }
    /// <summary>Unique inside the category.</summary>
    public required string Key { get; set; }
    public required string Name { get; set; }
    /// <summary>The filters that describe exactly this kind. Together with the category code they open its page.</summary>
    public Dictionary<string, FilterValue> Filters { get; set; } = [];
    public string SearchText { get; set; } = "";
    public int ActiveCount { get; set; }
    public int GoodDealCount { get; set; }
    public int CheckFirstCount { get; set; }
    public decimal? LowestPriceGel { get; set; }
    public DateTimeOffset? LastSeen { get; set; }
}

/// <summary>Daily valuation of a group. Prices are null when there were too few comparables.</summary>
public class MarketPrice
{
    public int GroupId { get; set; }
    public ProductGroup? Group { get; set; }
    /// <summary>Tbilisi day.</summary>
    public DateOnly Day { get; set; }
    public GroupBasis Basis { get; set; }
    public int Comparables { get; set; }
    public decimal? MedianGel { get; set; }
    public decimal? MedianUsd { get; set; }
    public decimal? P25Gel { get; set; }
    public decimal? P75Gel { get; set; }
    /// <summary>Real estate only.</summary>
    public decimal? MedianPerM2Gel { get; set; }
    public decimal? P25PerM2Gel { get; set; }
    public decimal? P75PerM2Gel { get; set; }
    /// <summary>Real estate trends are measured in USD, because that is what most sellers ask.</summary>
    public decimal? MedianPerM2Usd { get; set; }
    public int ActiveCount { get; set; }
    public int RemovedCount { get; set; }
    /// <summary>Median days on market; null while collecting data.</summary>
    public decimal? DaysOnMarket { get; set; }
    /// <summary>Median change over 30 days; null while collecting data.</summary>
    public decimal? TrendPct { get; set; }
    public Confidence Confidence { get; set; }
}

/// <summary>Latest advisor result for one listing. Rewritten by every recompute.</summary>
public class ListingValuation
{
    public long ListingId { get; set; }
    public Verdict Verdict { get; set; }
    public Confidence Confidence { get; set; }
    public int Comparables { get; set; }
    /// <summary>Group median; for real estate the median per m2 times this listing's area.</summary>
    public decimal? MarketPriceGel { get; set; }
    /// <summary>Half of the similar ones ask between these two. For this listing's area.</summary>
    public decimal? MarketLowGel { get; set; }
    public decimal? MarketHighGel { get; set; }
    /// <summary>For NotEnoughData and NotValued.</summary>
    public NotEnoughReason? NotEnoughReason { get; set; }
    /// <summary>Positive = below market.</summary>
    public decimal? BelowMarketPct { get; set; }
    /// <summary>The careful resale price: from the cheaper quarter of similar ones, not from the middle.</summary>
    public decimal? ExpectedResaleGel { get; set; }
    /// <summary>Resale minus asking price: what is left for all costs and the profit.</summary>
    public decimal? RoomGel { get; set; }
    public decimal? CostsGel { get; set; }
    public bool CostsSet { get; set; }
    /// <summary>Null while the costs are not set.</summary>
    public decimal? NetProfitGel { get; set; }
    /// <summary>Asking price plus costs.</summary>
    public decimal? TotalCostGel { get; set; }
    public decimal? MaxBuyGel { get; set; }
    public decimal? FirstOfferGel { get; set; }
    public decimal? RoiPct { get; set; }
    /// <summary>0 to 100.</summary>
    public decimal? Score { get; set; }
    public decimal? RoiFactor { get; set; }
    public decimal? SpeedFactor { get; set; }
    public decimal? ConfidenceFactor { get; set; }
    public List<WarningCode> Warnings { get; set; } = [];
    public DateTimeOffset ComputedAt { get; set; }
}

/// <summary>What the app advised, and when it changed its mind. Append-only.</summary>
public class AdviceHistory
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>1 = the formulas of v0.4, 2 = v0.5.</summary>
    public int RuleVersion { get; set; }
    public Verdict Verdict { get; set; }
    public Confidence Confidence { get; set; }
    public int Comparables { get; set; }
    public decimal? PriceGel { get; set; }
    public decimal? MarketPriceGel { get; set; }
    public decimal? BelowMarketPct { get; set; }
    public decimal? MaxBuyGel { get; set; }
    public decimal? NetProfitGel { get; set; }
}

/// <summary>A price the customer saw or paid. Kept apart from collected data and never part of market_prices.</summary>
public class OwnPrice
{
    public int Id { get; set; }
    public required string CategoryCode { get; set; }
    public CategoryNode? CategoryNode { get; set; }
    public required string Title { get; set; }
    public ListingAttributes Attributes { get; set; } = new();
    public string? City { get; set; }
    public decimal? AreaM2 { get; set; }
    public decimal Price { get; set; }
    public required string Currency { get; set; }
    public decimal PriceGel { get; set; }
    public decimal PriceUsd { get; set; }
    /// <summary>True: really paid. False: an asking price.</summary>
    public bool Sold { get; set; }
    public DateOnly SeenOn { get; set; }
    /// <summary>A site or a market, never a person.</summary>
    public string? Place { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>An item the customer found themselves. The answer is calculated when it is opened.</summary>
public class DealCheck
{
    public int Id { get; set; }
    public required string CategoryCode { get; set; }
    public CategoryNode? CategoryNode { get; set; }
    public required DealCheckInputDto Input { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>One point of the checklist before paying, ticked by the customer. No names and no document numbers.</summary>
public class ChecklistTick
{
    public int Id { get; set; }
    /// <summary>Exactly one of the two ids is set.</summary>
    public long? ListingId { get; set; }
    public Listing? Listing { get; set; }
    public int? DealCheckId { get; set; }
    public DealCheck? DealCheck { get; set; }
    /// <summary>See <see cref="Catalog.Checklists"/>.</summary>
    public required string Code { get; set; }
    public ChecklistResult Result { get; set; }
    public DateTimeOffset CheckedAt { get; set; }
}

public class CostProfile
{
    /// <summary>Primary key.</summary>
    public required string Category { get; set; }
    public List<CostItem> Costs { get; set; } = [];
    /// <summary>False until the user saves the profile; the app then shows "costs not set".</summary>
    public bool CostsSet { get; set; }
    public decimal NegotiationPct { get; set; } = 5;
    /// <summary>Null = not set, treated as 0.</summary>
    public decimal? MinProfitGel { get; set; }
}

public class Flip
{
    public int Id { get; set; }
    public long? ListingId { get; set; }
    public Listing? Listing { get; set; }
    public required string Title { get; set; }
    public required string Category { get; set; }
    public decimal BuyPriceGel { get; set; }
    public DateOnly BoughtAt { get; set; }
    public string? BoughtWhere { get; set; }
    public List<ActualCost> ActualCosts { get; set; } = [];
    public decimal? SellPriceGel { get; set; }
    public DateOnly? SoldAt { get; set; }
    public string? SoldWhere { get; set; }
    public string? Notes { get; set; }
    /// <summary>What it is in the shops.</summary>
    public long? ShopProductId { get; set; }
    public ShopProduct? ShopProduct { get; set; }
    /// <summary><see cref="BuyPriceGel"/> is for all of them.</summary>
    public int Pieces { get; set; } = 1;
    /// <summary>Not bought yet, so it is in no sum of money. <see cref="BoughtAt"/> is the planned day.</summary>
    public bool Planned { get; set; }
    /// <summary>For one piece. A number of the customer, never ours.</summary>
    public decimal? HopedPriceGel { get; set; }
    public DateOnly? SellBy { get; set; }
    public decimal SellingFeePct { get; set; }
    /// <summary>Empty with a selling price: everything was sold at once. When it is not empty, it decides, and the three fields of the sale are worked out from it.</summary>
    public List<FlipSale> Sales { get; set; } = [];
    /// <summary>Why it was bought, as it was at that time.</summary>
    public ResellEvidence? Evidence { get; set; }
    // Copied from the valuation when the flip is created from a listing.
    public decimal? MarketPriceAtBuyGel { get; set; }
    public decimal? ExpectedResaleGel { get; set; }
    public decimal? ExpectedProfitGel { get; set; }
    /// <summary>
    /// The choices of "Help me sell" (docs/PLAN_0.13.md, section 9.3) as JSON, so the next visit starts where he left. Null: none yet. Kept as text here so the
    /// sell helper can give it its own shape without another migration.
    /// </summary>
    public string? SellFacts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
