using GeDeals.Core.Model;

namespace GeDeals.Core.Entities;

public class Rule
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public MatchMode Match { get; set; }
    public List<RuleCondition> Conditions { get; set; } = [];
    public AlertChannel Channel { get; set; } = AlertChannel.Telegram;
    public bool Enabled { get; set; } = true;
    /// <summary>The "good deals" rule that everything the customer follows uses.</summary>
    public bool IsDefault { get; set; }
    /// <summary>Deleted by the user: hidden everywhere, but its deals stay for analytics.</summary>
    public DateTimeOffset? DeletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<FocusTarget> FocusTargets { get; set; } = [];
}

/// <summary>Listings that currently pass the filters of a focus target. Refreshed before rules are evaluated.</summary>
public class FocusMatch
{
    public int FocusTargetId { get; set; }
    public FocusTarget? FocusTarget { get; set; }
    public long ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset MatchedAt { get; set; }
}

/// <summary>One rule fired for one listing. A new row is added only when the price dropped further since the last one.</summary>
public class Deal
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public Listing? Listing { get; set; }
    public int FocusTargetId { get; set; }
    public FocusTarget? FocusTarget { get; set; }
    public int RuleId { get; set; }
    public Rule? Rule { get; set; }
    public DateTimeOffset FiredAt { get; set; }
    /// <summary>Asking price in the listing's own currency when the rule fired.</summary>
    public decimal Price { get; set; }
    public required string Currency { get; set; }
    public decimal PriceGel { get; set; }
    public List<Reason> Reasons { get; set; } = [];
    public DealStatus Status { get; set; }
}

public class Alert
{
    public long Id { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public AlertKind Kind { get; set; }
    public AlertChannel Channel { get; set; }
    public AlertStatus Status { get; set; }
    /// <summary>telegram_not_connected, limit_reached, or a short error without the bot token.</summary>
    public string? StatusDetail { get; set; }
    public long? ListingId { get; set; }
    public Listing? Listing { get; set; }
    public string? SourceCode { get; set; }
    /// <summary>Health alerts: refused, rateLimited, failed or empty. The web app writes the sentence.</summary>
    public string? Code { get; set; }
    /// <summary>Deal alerts: why, so that the web app can write the sentence.</summary>
    public List<Reason> Reasons { get; set; } = [];
    /// <summary>As sent to Telegram.</summary>
    public required string Text { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    // Shop finds only.
    public int? ShopTargetId { get; set; }
    public ShopTarget? ShopTarget { get; set; }
    public long? ShopItemId { get; set; }
    public ShopItem? ShopItem { get; set; }
    public DateTimeOffset? SeenAt { get; set; }
    /// <summary>The purchase that a message of "Hold or sell" is about (docs/PLAN_0.9.md, section 6.3). It also tells that it was told.</summary>
    public int? FlipId { get; set; }
    public Flip? Flip { get; set; }
    /// <summary>What goes to the phone, when it must differ from <see cref="Text"/>: only the fields he chose, never his buying price, break-even or profit
    /// (docs/PLAN_0.13.md, section 7.1). Not stored: it is sent at once or never.</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? PhoneText { get; set; }
}
