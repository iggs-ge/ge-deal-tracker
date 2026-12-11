namespace GeDeals.Core.Entities;

/// <summary>Where a US shop host stands (docs/PLAN_0.14.md, sections 5.4.3 and 6.3). Every state but Waiting and Ok is final until the owner or the refresh changes it.</summary>
public enum UsShopState
{
    /// <summary>Not checked yet.</summary>
    Waiting,
    /// <summary>Read once a round.</summary>
    Ok,
    RobotsForbids,
    /// <summary>401, 403, 429, 430, a challenge or a login. Never asked again.</summary>
    Refused,
    PasswordPage,
    NotShopify,
    NotDollars,
    NotUsa,
    TooSmall,
    GroupFull,
    NeverRead,
    /// <summary>It sends us to another host (with or without "www", or a new domain). That host waits for the check as a candidate of its own.</summary>
    Moved,
    /// <summary>Its first page has none of the 12 groups the owner resells (books, food, pets, …).</summary>
    OtherGoods,
}

/// <summary>
/// A US Shopify shop, or a candidate host (docs/PLAN_0.14.md, sections 5.1 and 8). Its paging state lives here, never in shop_lists. No city, province, e-mail
/// or phone column, by design: <c>/meta.json</c> gives a city and a province, and they are never kept.
/// </summary>
public class UsShop
{
    public int Id { get; set; }
    /// <summary>Lower case, without "www." taken off: the host as it is asked.</summary>
    public required string Host { get; set; }
    /// <summary>The shop's own name from <c>/meta.json</c>. Null: not checked yet.</summary>
    public string? Name { get; set; }
    public UsShopState State { get; set; }
    /// <summary>Shown beside the state: "Refused: HTTP 403", "robots.txt forbids it".</summary>
    public string? Reason { get; set; }
    /// <summary>A group code of us-shops.json.</summary>
    public string? GroupCode { get; set; }
    public string? Country { get; set; }
    public string? Currency { get; set; }
    public int? ProductsCount { get; set; }
    public bool? ShipsToUs { get; set; }
    /// <summary>Of the variants of its first page, the part with grams above 0, 0 to 1.</summary>
    public decimal? GramsShare { get; set; }
    /// <summary>Its place in the owner's file. Lower first; null last.</summary>
    public int? Rank { get; set; }
    /// <summary>The name of the file it came from, or "research".</summary>
    public string? FromList { get; set; }
    /// <summary>Its source, made when it passes. Null until then; never a <c>shops</c> row.</summary>
    public string? SourceCode { get; set; }
    /// <summary>Its name or description speaks of used goods (docs/PLAN_0.14.md, section 5.2).</summary>
    public bool SellsUsed { get; set; }
    /// <summary>The owner pressed "Stop reading".</summary>
    public bool OffByOwner { get; set; }
    public DateTimeOffset AddedAt { get; set; }
    public DateOnly? CheckedOn { get; set; }
    public DateOnly? NextCheckOn { get; set; }
    /// <summary>The owner asked for Shopify addresses only: the DNS check comes before any request (docs/PLAN_0.14.md, section 6.1, way B).</summary>
    public bool DnsCheck { get; set; }
    /// <summary>Days on which the check got no usable answer. After <see cref="Shops.UsList.MostTries"/> it is given up.</summary>
    public int CheckTries { get; set; }

    // Paging (docs/PLAN_0.14.md, section 5.3).
    /// <summary>The page the round goes on with. 1 when a round is done.</summary>
    public int NextPage { get; set; } = 1;
    public DateOnly? RoundStartedOn { get; set; }
    public DateOnly? RoundDoneOn { get; set; }
    /// <summary>Page 2 repeats page 1, or is empty while the shop says it has more: only the first 250 products can be read.</summary>
    public bool OnlyFirstPage { get; set; }
    /// <summary>The last page that was read, whatever came of it.</summary>
    public DateTimeOffset? LastReadAt { get; set; }

    // robots.txt for our name, kept a day (docs/PLAN_0.14.md, section 5.4.2). Also for a host without a source.
    public string? RobotsText { get; set; }
    public DateTimeOffset? RobotsReadAt { get; set; }
    /// <summary>When it refused us. With a 429 or 430 it counts for the back-off of the lane.</summary>
    public DateTimeOffset? RefusedAt { get; set; }
}

/// <summary>
/// One product of a US shop, in dollars (docs/PLAN_0.14.md, section 5.2). Never a Georgian shop item. The lowest variant price; no description, image, tag
/// or option, and no field for a person.
/// </summary>
public class UsItem
{
    public long Id { get; set; }
    public required string SourceCode { get; set; }
    /// <summary>Shopify's product id.</summary>
    public required string ExternalId { get; set; }
    public required string Url { get; set; }
    public required string Title { get; set; }
    /// <summary>The shop's vendor.</summary>
    public string? Brand { get; set; }
    /// <summary>The shop's product_type.</summary>
    public string? SiteKind { get; set; }
    public required string KindCode { get; set; }
    /// <summary>Of the cheapest variant.</summary>
    public string? Sku { get; set; }
    /// <summary>As <c>shop_products.device_key</c>, only for New items.</summary>
    public string? DeviceKey { get; set; }
    /// <summary>"samsung:smf946b": brand and the code in the sku or title.</summary>
    public string? MakerKey { get; set; }
    /// <summary>The LEGO set number of the title or sku.</summary>
    public string? LegoSet { get; set; }
    public AbroadCondition Condition { get; set; }
    /// <summary>Of the cheapest variant. Null: the shop gave 0 or none.</summary>
    public int? Grams { get; set; }
    public decimal PriceUsd { get; set; }
    /// <summary>compare_at_price, only when above the price.</summary>
    public decimal? OldUsd { get; set; }
    /// <summary>Other variants cost more.</summary>
    public bool PriceFrom { get; set; }
    public bool InStock { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset SeenAt { get; set; }
    public DateOnly SeenOn { get; set; }
    public DateOnly? GoneOn { get; set; }
}

/// <summary>A period of one US price, written only when the price, the old price or "from" changes (as <c>shop_prices</c>).</summary>
public class UsPrice
{
    public long Id { get; set; }
    public long UsItemId { get; set; }
    public decimal PriceUsd { get; set; }
    public decimal? OldUsd { get; set; }
    public bool PriceFrom { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateOnly FirstDay { get; set; }
    public DateOnly LastDay { get; set; }
}

/// <summary>US requests of one clock hour (UTC), for the limits of the hour and the day and the bytes of the day (docs/PLAN_0.14.md, section 5.4.2).</summary>
public class UsHour
{
    public DateTimeOffset Hour { get; set; }
    public int Requests { get; set; }
    public long Bytes { get; set; }
    /// <summary>Of the requests, those of the check of candidates (docs/PLAN_0.14.md, section 6.3): its share of the day is counted with them.</summary>
    public int Checks { get; set; }
}
