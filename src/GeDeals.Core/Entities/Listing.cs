using GeDeals.Core.Model;

namespace GeDeals.Core.Entities;

public class Listing
{
    public long Id { get; set; }
    public required string SourceCode { get; set; }
    public required string ExternalId { get; set; }
    public required string Url { get; set; }
    /// <summary>Phone-like sequences are already redacted.</summary>
    public required string Title { get; set; }
    public required string Category { get; set; }
    /// <summary>Its place in the common tree.</summary>
    public string? CategoryCode { get; set; }
    public CategoryNode? CategoryNode { get; set; }
    /// <summary>What searches look in, see <see cref="Catalog.SearchText"/>.</summary>
    public string SearchText { get; set; } = "";
    public DealType DealType { get; set; }
    public SellerType SellerType { get; set; }
    public string? City { get; set; }
    public decimal? AreaM2 { get; set; }
    public string? Vin { get; set; }
    public ListingAttributes Attributes { get; set; } = new();

    /// <summary>When WE first saw it.</summary>
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }
    /// <summary>When the user last saved a page with it ("Save this page"). Equal to <see cref="LastSeen"/>: the user saw it last, not the app.</summary>
    public DateTimeOffset? SavedAt { get; set; }
    /// <summary>Last time in a list that was not chosen by price. Only then its price says something about the normal price.</summary>
    public DateTimeOffset? MarketSeenAt { get; set; }
    /// <summary>
    /// What <see cref="MarketSeenAt"/> was before each save of the user since the app saw it, oldest first. So a wrong "not sorted by price"
    /// can be taken back. Empty: the date is not from a save of the user.
    /// </summary>
    public DateTimeOffset?[] MarketSeenBefore { get; set; } = [];
    /// <summary>The site's bump date. Not the posting date.</summary>
    public DateTimeOffset? SiteOrderDate { get; set; }
    /// <summary>True posting date, only where the site gives one (ss.ge).</summary>
    public DateTimeOffset? SitePostedDate { get; set; }

    public ListingStatus Status { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    /// <summary>Days in a row with a complete sweep of its scope that did not contain it. Reset when seen.</summary>
    public int MissedSweeps { get; set; }
    /// <summary>Tbilisi day of the last miss: several sweeps on one day count once.</summary>
    public DateOnly? LastMissedOn { get; set; }
    public DateTimeOffset? LastCheckedAt { get; set; }

    // Latest state; history is in Snapshots.
    /// <summary>Null means "no price" (0 and 1 on the sites).</summary>
    public decimal? Price { get; set; }
    /// <summary>GEL, USD or EUR, as asked by the seller.</summary>
    public string? Currency { get; set; }
    public decimal? PriceGel { get; set; }
    public decimal? PriceUsd { get; set; }
    public int? Views { get; set; }
    public bool Promoted { get; set; }

    // myauto's own estimate
    public decimal? SiteEstimateGel { get; set; }
    public decimal? SiteEstimateMinGel { get; set; }
    public decimal? SiteEstimateMaxGel { get; set; }

    // Written by GeDeals.Valuation only.
    public int? GroupId { get; set; }
    public ProductGroup? Group { get; set; }
    /// <summary>Listings with the same key are the same item posted more than once.</summary>
    public string? DuplicateKey { get; set; }
    public ListingValuation? Valuation { get; set; }

    public List<ListingSnapshot> Snapshots { get; set; } = [];
    public List<ListingVersion> Versions { get; set; } = [];
}

/// <summary>
/// What a listing says besides its price, as it was from this moment on. Append-only: one row when the listing is new, and
/// one whenever one of these values changes.
/// </summary>
public class ListingVersion
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset SeenAt { get; set; }
    public required string Title { get; set; }
    public required string Category { get; set; }
    public string? CategoryCode { get; set; }
    public DealType DealType { get; set; }
    public SellerType SellerType { get; set; }
    public string? City { get; set; }
    public decimal? AreaM2 { get; set; }
    public ListingAttributes Attributes { get; set; } = new();
}

/// <summary>Written on change of price, currency, status or promoted flag, and as a heartbeat.</summary>
public class ListingSnapshot
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset SeenAt { get; set; }
    public SnapshotReason Reason { get; set; }
    public ListingStatus Status { get; set; }
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public decimal? PriceGel { get; set; }
    public decimal? PriceUsd { get; set; }
    /// <summary>Tbilisi day whose NBG rates were used; null when there is no price.</summary>
    public DateOnly? RateDay { get; set; }
    public int? Views { get; set; }
    public bool Promoted { get; set; }
    /// <summary>The site's bump date at that moment.</summary>
    public DateTimeOffset? SiteOrderDate { get; set; }
}
