namespace GeDeals.Core.Entities;

// Goods that disappear (docs/PLAN_0.13.md, section 5): a shop offer that a whole round no longer has may have sold, sold out or moved. Each such event is
// kept with its return, so that only the cases we can trust are counted. Derived from shop_items: deleting a site deletes its rows.

/// <summary>Why a disappearance, or an item still on sale, is not counted (docs/PLAN_0.13.md, section 5.2). Stored in words, so a later rule can add one.</summary>
public static class GoneWhy
{
    /// <summary>Rule 1: it was there before the first whole round of its site, so we did not see it appear.</summary>
    public const string StartedBefore = "started_before";
    /// <summary>Rule 2: noticed gone more than 3 days after it was last seen, or its list was read less often than every 3 days.</summary>
    public const string RareReads = "rare_reads";
    /// <summary>Rule 3: an error, a stop or a trouble of the site, or its list closed or moved, in its time.</summary>
    public const string SiteTrouble = "site_trouble";
    /// <summary>Rule 4: pricechek and ekalata say only that a shop is no longer listed.</summary>
    public const string Aggregator = "aggregator";
    /// <summary>Rule 5: its list shows a part of its goods each round and brings them back.</summary>
    public const string RotatingList = "rotating_list";
}

/// <summary>
/// One disappearance of a shop item: the day a whole round of its site no longer had it, and the day it was seen again. Written by the reader when it
/// sets <see cref="ShopItem.GoneOn"/>, in the same transaction; the return is written when a look takes it away (docs/PLAN_0.13.md, section 5.5).
/// </summary>
public class ItemDisappearance
{
    public long Id { get; set; }
    public long ItemId { get; set; }
    public ShopItem? Item { get; set; }
    public long ProductId { get; set; }
    public string? KindCode { get; set; }
    public required string SourceCode { get; set; }
    public string? ListKey { get; set; }
    /// <summary>The Tbilisi day of the first look at the item.</summary>
    public DateOnly FirstSeenOn { get; set; }
    /// <summary>The last day we saw it on sale (<see cref="ShopItem.SeenOn"/>).</summary>
    public DateOnly LastSeenOn { get; set; }
    /// <summary>The day it was noticed gone.</summary>
    public DateOnly GoneOn { get; set; }
    /// <summary>Seen again on this day. Within 14 days of <see cref="GoneOn"/> it "came back" and is not counted.</summary>
    public DateOnly? BackOn { get; set; }
    /// <summary>
    /// The round of its list after which it was gone: the <see cref="ListRound.RoundDoneOn"/> of its list when it was marked. Null: the list has no round
    /// yet. Not in the plan: it ties the case to its round, so rule 5 counts what one round lost and how many of those the next round saw again.
    /// </summary>
    public DateOnly? RoundOn { get; set; }
    /// <summary>The share of its list's live goods gone in that round, once the next round has ended.</summary>
    public decimal? RoundShare { get; set; }
    /// <summary>One of <see cref="GoneWhy"/>, as known when it was written or when its round was settled. Site trouble is checked when counted.</summary>
    public string? WhyLeftOut { get; set; }
    /// <summary>Written at the first start of 0.13 for an item gone then: its earlier returns are lost.</summary>
    public bool Backfilled { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
}

/// <summary>
/// A finished round of one list of a site: how many goods it had and how many it lost (docs/PLAN_0.13.md, section 5.5). Several rounds of one day are one
/// row. Rule 2 reads the days of these rows; rule 5 the shares and returns.
/// </summary>
public class ListRound
{
    public required string SourceCode { get; set; }
    public required string ListKey { get; set; }
    public DateOnly RoundDoneOn { get; set; }
    /// <summary>Its goods that were not gone when the round ended, plus those gone after it.</summary>
    public int LiveItems { get; set; }
    public int GoneItems { get; set; }
    /// <summary>Of the gone ones, how many the next round of the list saw again. Null until that round ends.</summary>
    public int? BackNextRound { get; set; }
    /// <summary>More than 30% of at least 30 live goods gone, and a third of those back the next round. Null until that round ends.</summary>
    public bool? Rotating { get; set; }
}
