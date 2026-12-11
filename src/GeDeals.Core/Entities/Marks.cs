namespace GeDeals.Core.Entities;

// How ideas turned out (docs/PLAN_0.13.md, section 6): every idea is written down on the day it is shown and looked at again after 7, 30 and 90 days.
// Both tables only grow; nothing in them is changed.

/// <summary>The kinds of idea that are written down. Stored in words.</summary>
public static class IdeaKinds
{
    public const string Chance = "chance", Budget = "budget", Niche = "niche", Good = "good", Usa = "usa", Hold = "hold";
    public static readonly string[] All = [Chance, Budget, Niche, Good, Usa, Hold];
}

/// <summary>What a look after so many days found. Stored in words.</summary>
public static class IdeaResults
{
    public const string Held = "held", Shrank = "shrank", Gone = "gone", Unknown = "unknown";
}

/// <summary>Hold or sell: what the facts of the day pointed to (docs/PLAN_0.13.md, section 6.2). Only written down here, never shown as advice.</summary>
public static class HoldAdvice
{
    public const string Hold = "hold", Sell = "sell";
}

/// <summary>One idea as it was shown on one day: at most one a day for each kind and thing.</summary>
public class IdeaMark
{
    public long Id { get; set; }
    public DateOnly Day { get; set; }
    /// <summary>One of <see cref="IdeaKinds"/>.</summary>
    public required string Kind { get; set; }
    /// <summary>The shop item to buy. Null for a niche, an idea from the USA and a purchase, or when its site was deleted (then judged unknown).</summary>
    public long? ItemId { get; set; }
    public long? ProductId { get; set; }
    public string? KindCode { get; set; }
    public string? NicheKey { get; set; }
    public int? FlipId { get; set; }
    /// <summary>The price then: the price to buy, the landed cost of the USA, or the cheapest shop price for a purchase held.</summary>
    public decimal? Price { get; set; }
    /// <summary>What it was compared to: the selling price, the usual price, the cheapest Georgian shop, or the break-even.</summary>
    public decimal? Reference { get; set; }
    public DateTimeOffset? PriceSeenAt { get; set; }
    /// <summary>When the compared-to shop price was seen (a chance, a budget line, the USA). Null for a usual price, a break-even, or no price.</summary>
    public DateTimeOffset? ReferenceSeenAt { get; set; }
    /// <summary>A <c>ResellReason</c> code, the group of a niche, or the advice of a purchase (<see cref="HoldAdvice"/>).</summary>
    public string? Reason { get; set; }
    /// <summary>The shop of the item to buy: its compared-to prices are of the other shops.</summary>
    public string? SourceCode { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
}

/// <summary>What one look after 7, 30 or 90 days found.</summary>
public class IdeaOutcome
{
    public long MarkId { get; set; }
    public IdeaMark? Mark { get; set; }
    public short AfterDays { get; set; }
    public DateOnly JudgedOn { get; set; }
    /// <summary>One of <see cref="IdeaResults"/>.</summary>
    public required string Result { get; set; }
    /// <summary>The compared-to price on that day.</summary>
    public decimal? ReferenceNow { get; set; }
    /// <summary>The lowest like-for-like price of the product in the window (good prices), or the cheapest shop now (purchases).</summary>
    public decimal? LowestNow { get; set; }
    /// <summary>Compared-to after / then − 1, in percent.</summary>
    public decimal? ChangePct { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
}
