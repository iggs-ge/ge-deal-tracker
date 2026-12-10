namespace GeDeals.Core.Entities;

/// <summary>How a line of "What to look for in the USA" came about (docs/PLAN_0.11.md, section 4.1).</summary>
public enum SearchMadeBy { Ideas, Kind, Product, Words }

/// <summary>Conditions a search abroad asks for. "For parts" is never asked.</summary>
public enum AbroadCondition { New, Opened, Refurbished, Used }

/// <summary>
/// One line of "What to look for in the USA". Nothing abroad is read unless it is on this list. Each line is read by each source of its market (or only
/// <see cref="SourceCode"/>) every few hours of that source (docs/PLAN_0.11.md, sections 4.1, 4.2 and 10).
/// </summary>
public class AbroadSearch
{
    public int Id { get; set; }
    public required string Market { get; set; }
    /// <summary>Null: every source of the market.</summary>
    public string? SourceCode { get; set; }
    /// <summary>A Georgian product: its barcode, maker code or model is looked for. Deleted with the product; a join moves it.</summary>
    public long? ProductId { get; set; }
    public ShopProduct? Product { get; set; }
    /// <summary>A kind of shop-kinds.json, with <see cref="Brand"/>.</summary>
    public string? KindCode { get; set; }
    public string? Brand { get; set; }
    /// <summary>Typed by the owner, as the last way.</summary>
    public string? Words { get; set; }
    public string[] Conditions { get; set; } = [nameof(AbroadCondition.New)];
    public decimal? MaxUsd { get; set; }
    public SearchMadeBy MadeBy { get; set; }
    /// <summary>The owner's weight and box of this thing, for the forwarder (docs/PLAN_0.11.md, section 5.1). Kept here: the offers are deleted.</summary>
    public decimal? WeightKg { get; set; }
    public int[]? BoxCm { get; set; }
    public bool Paused { get; set; }
    /// <summary>Per source code: when this search was last asked there.</summary>
    public Dictionary<string, DateTimeOffset> ReadAt { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// One offer of a source abroad, held only while its licence allows (docs/PLAN_0.11.md, sections 6.3 and 10): a short copy, never history. The only table of
/// the app whose rows are deleted on purpose, by <see cref="DeleteAt"/>. It has no field for a seller, by design.
/// </summary>
public class AbroadOffer
{
    public long Id { get; set; }
    public required string SourceCode { get; set; }
    /// <summary>The source's own id: eBay's itemId, Best Buy's SKU.</summary>
    public required string ExternalId { get; set; }
    public required string Market { get; set; }
    public required string Title { get; set; }
    public AbroadCondition Condition { get; set; }
    public decimal Price { get; set; }
    public required string Currency { get; set; }
    /// <summary>To the forwarder's US address, as the source says. Null: not said, never 0.</summary>
    public decimal? Shipping { get; set; }
    public DateOnly? DeliveryFrom { get; set; }
    public DateOnly? DeliveryTo { get; set; }
    /// <summary>When the listing ends (eBay). It is deleted then.</summary>
    public DateTimeOffset? EndsAt { get; set; }
    /// <summary>The source's own page of the offer, never changed.</summary>
    public required string Url { get; set; }
    /// <summary>The category of the source: eBay's category name, Best Buy's last category.</summary>
    public string? SiteKind { get; set; }
    public string? KindCode { get; set; }
    /// <summary>As <c>shop_products.device_key</c>: "apple|phones|15|memory=128".</summary>
    public string? DeviceKey { get; set; }
    /// <summary>13 digits: Best Buy's UPC with a 0 in front, or the barcode that eBay was asked for.</summary>
    public string? Gtin13 { get; set; }
    /// <summary>As <c>shop_products.model_key</c>: "lego:43240", from Best Buy's maker and model number.</summary>
    public string? MakerKey { get; set; }
    /// <summary>What the owner's answers of PAIRS are kept for: "gtin:…", "ebay-epid:…", "device:…", else "source:id".</summary>
    public required string UsKey { get; set; }
    /// <summary>From the source (Best Buy): kilograms and centimetres.</summary>
    public decimal? WeightKg { get; set; }
    public int[]? BoxCm { get; set; }
    /// <summary>The line of "What to look for" that found it last.</summary>
    public int? SearchId { get; set; }
    /// <summary>Its place in the source's answer, 1 first: eBay's own order, never ours (section 7.3).</summary>
    public int? SourceRank { get; set; }
    public DateTimeOffset ReadAt { get; set; }
    /// <summary>Not shown after this (eBay: 6 hours, Best Buy: 24 hours, and not after it ended).</summary>
    public DateTimeOffset ShowUntil { get; set; }
    /// <summary>Deleted at this time (eBay: 24 hours or when it ended, Best Buy: 48 hours).</summary>
    public DateTimeOffset DeleteAt { get; set; }
}

/// <summary>Same: the owner said so. NotSame: never ask again, or, with a day to skip to, not before that day.</summary>
public enum PairAnswer { Same, NotSame }

/// <summary>
/// The owner's answer of "Same in the USA?" (docs/PLAN_0.11.md, sections 7.2 and 10). It is kept for the US identity, not for the offer, which is deleted
/// within hours: "gtin:0194253401234", "device:apple|phones|15|memory=128" for a whole model, else the offer's own identity.
/// </summary>
public class MarketPair
{
    public long ProductId { get; set; }
    public required string UsKey { get; set; }
    public PairAnswer Answer { get; set; }
    public DateTimeOffset SaidAt { get; set; }
    /// <summary>"Skip": asked again on this day. Null: the answer stands.</summary>
    public DateOnly? SkipUntil { get; set; }
    /// <summary>Why it was proposed (<see cref="Dtos.PairReason"/>).</summary>
    public string? Reason { get; set; }
}
