namespace GeDeals.Core.Entities;

// The market of version 0.12 (docs/PLAN_0.12.md, sections 9 and 13): numbers worked out from shop_prices by jobs, so that a dashboard reads a small table.
// Both tables can be rebuilt from shop_prices at any time.

/// <summary>
/// A new price period of a shop item after an earlier one of the same item, like with like (same "priced for", currency, "from" flag and condition),
/// in lari, not a "from" price, not a price the owner typed or saved, and another price (docs/PLAN_0.12.md, section 9.1). Written by the job Changes.
/// Kind and product are read through the item when asked, so a later "Same product?" join or a new kind moves them.
/// </summary>
public class PriceChange
{
    public long Id { get; set; }
    public long ItemId { get; set; }
    public ShopItem? Item { get; set; }
    public long OldPriceId { get; set; }
    /// <summary>One change per new period: a period read twice adds nothing.</summary>
    public long NewPriceId { get; set; }
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    /// <summary>New minus old.</summary>
    public decimal ChangeGel { get; set; }
    /// <summary>Of the old price, signed.</summary>
    public decimal ChangePct { get; set; }
    /// <summary>The Tbilisi day of the last look at the old price. The change happened after it.</summary>
    public DateOnly OldLastDay { get; set; }
    /// <summary>The Tbilisi day of the first look at the new price.</summary>
    public DateOnly NewFirstDay { get; set; }
    /// <summary>More than 40% either way: often a wrong match or another size.</summary>
    public bool CheckFirst { get; set; }
    /// <summary>The new period says it is reduced: the shop starts an offer.</summary>
    public bool OfferStarted { get; set; }
    /// <summary>The old period was reduced and the new price is exactly its old price: the shop ends an offer.</summary>
    public bool OfferEnded { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
}

/// <summary>Why a week of a kind has no index.</summary>
public enum IndexGap
{
    /// <summary>Fewer than 20 products or 3 shops to compare with the week before (in the first week of the history: priced in it).</summary>
    TooFew,
}

/// <summary>
/// The chained price index of one kind for one week, Monday to Sunday in Tbilisi (docs/PLAN_0.12.md, section 9.2). Written once by the job KindIndex;
/// later reads of that week do not change it.
/// </summary>
public class KindIndexWeek
{
    public required string KindCode { get; set; }
    /// <summary>The Monday.</summary>
    public DateOnly Week { get; set; }
    /// <summary>The geometric mean of the products' price ratios against the week before. Null without enough prices.</summary>
    public decimal? Link { get; set; }
    /// <summary>100 in the first good week of a chain, then the one before times the link. Null in a gap.</summary>
    public decimal? IndexValue { get; set; }
    public int MatchedItems { get; set; }
    public int MatchedProducts { get; set; }
    public int Shops { get; set; }
    /// <summary>Items whose price ratio was below 0.5 or above 2.0: left out.</summary>
    public int LeftOut { get; set; }
    /// <summary>The middle change of the products, in percent.</summary>
    public decimal? MedianChangePct { get; set; }
    public IndexGap? Gap { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
}
