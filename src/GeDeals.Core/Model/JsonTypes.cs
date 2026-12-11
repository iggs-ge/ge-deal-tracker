namespace GeDeals.Core.Model;

// Types stored in jsonb columns and also sent by the API.

/// <summary>
/// Normalized attributes. One class for all categories; unused ones stay null.
/// The camelCase JSON name is the filter key (docs/TECHNICAL.md, "Catalog and filters").
/// </summary>
public sealed record ListingAttributes
{
    // cars and parts (for parts: the car the part fits)
    public string? Make { get; init; }
    /// <summary>Car model, or device model for electronics.</summary>
    public string? Model { get; init; }
    public int? Year { get; init; }
    /// <summary>Engine volume in litres, one decimal (1.8).</summary>
    public decimal? Engine { get; init; }
    public string? Fuel { get; init; }
    public string? Gearbox { get; init; }
    public int? Mileage { get; init; }
    public bool? CustomsCleared { get; init; }
    /// <summary>The steering wheel is on the right, as in cars from Japan. They usually sell for less. Not said means left.</summary>
    public bool? RightHandDrive { get; init; }

    // real estate (city and area are columns on Listing)
    public string? PropertyType { get; init; }
    public string? District { get; init; }
    public int? Rooms { get; init; }
    public int? Floor { get; init; }
    public int? TotalFloors { get; init; }
    public string? BuildingStatus { get; init; }

    // parts
    public string? PartType { get; init; }

    // electronics and general goods (condition also for parts)
    public string? Subcategory { get; init; }
    public string? Brand { get; init; }
    public int? StorageGb { get; init; }
    public string? Condition { get; init; }
    /// <summary>The measure that decides which goods are alike: "205/55 R16", "160x200", "42".</summary>
    public string? Size { get; init; }
    /// <summary>Pieces for this price (four tires), from the title. Not the field "quantity" of mymarket: a shop had 20 there next to the price of one phone.</summary>
    public int? Quantity { get; init; }
}

/// <summary>One filter of a focus target. Only the members that fit the field type are set.</summary>
public sealed record FilterValue
{
    /// <summary>multi: any of these values.</summary>
    public string[]? In { get; init; }
    /// <summary>range and price: inclusive limits.</summary>
    public decimal? Min { get; init; }
    public decimal? Max { get; init; }
    /// <summary>price only: GEL or USD.</summary>
    public string? Currency { get; init; }
    /// <summary>bool.</summary>
    public bool? Is { get; init; }
    /// <summary>text: every word is in the title, the place or the brand, in Georgian or Latin letters.</summary>
    public string? Contains { get; init; }
}

public sealed record RuleCondition
{
    public RuleSignal Signal { get; init; }
    /// <summary>Threshold; unused for belowSiteEstimate, sellerType and goodDeal.</summary>
    public decimal? Value { get; init; }
    /// <summary>Look-back window for priceDropCount and priceDropPct.</summary>
    public int? Days { get; init; }
    /// <summary>For sellerType only.</summary>
    public SellerType? Seller { get; init; }
}

/// <summary>Why a rule fired or why the advisor suggests something, as structured facts.</summary>
public sealed record Reason
{
    public RuleSignal Signal { get; init; }
    /// <summary>The measured value (17.5 for "17.5% below market").</summary>
    public decimal? Value { get; init; }
    public decimal? Threshold { get; init; }
    public int? Days { get; init; }
    public int? Comparables { get; init; }
    public SellerType? Seller { get; init; }
    /// <summary>English text, used for Telegram and as a UI fallback.</summary>
    public string Text { get; init; } = "";
}

public sealed record CostItem
{
    public string Name { get; init; } = "";
    public CostType Type { get; init; }
    /// <summary>GEL for fixed, GEL for each m² for perM2, percent (5 = 5%) otherwise. A saved perM2 cost does not count for land.</summary>
    public decimal Value { get; init; }
    /// <summary>Set when the cost applies only when selling on this site.</summary>
    public string? SellSourceCode { get; init; }
}

public sealed record ActualCost
{
    public string Name { get; init; } = "";
    public decimal AmountGel { get; init; }
}

/// <summary>Settings the user can change in the app. Defaults are the values used on first start.</summary>
public sealed record AppSettings
{
    /// <summary>Most sweep pages per focus target per Tbilisi day, shared by its sources.</summary>
    public int SweepPagesPerDay { get; init; } = 20;
    public int FocusMaxPages { get; init; } = 5;
    public int FocusStopAfterUnchanged { get; init; } = 15;
    public int HeartbeatHours { get; init; } = 24;
    public int DirectChecksPerSourcePerDay { get; init; } = 30;
    public int DirectCheckAfterDays { get; init; } = 3;

    public int MinComparables { get; init; } = 12;
    public int ComparableWindowDays { get; init; } = 30;
    /// <summary>Days of history needed before resale time and trends are shown.</summary>
    public int MinHistoryDays { get; init; } = 14;
    public int MinRemovedForResaleTime { get; init; } = 5;
    public decimal FirstOfferPct { get; init; } = 5;
    public decimal SuspiciousBelowPct { get; init; } = 30;
    /// <summary>Part of the buying price that must be left: as profit, and for the costs while they are not set.</summary>
    public decimal MarginPct { get; init; } = 10;
    /// <summary>An ad that is on the site for longer, without a price drop, is not presented as a good deal.</summary>
    public int OldAdDays { get; init; } = 90;

    /// <summary>The slow reading of the whole market.</summary>
    public bool RotationEnabled { get; init; } = true;
    /// <summary>Most pages of one "Check now" on each site.</summary>
    public int LiveCheckMaxPages { get; init; } = 10;

    public int TelegramMaxPerRun { get; init; } = 10;

    /// <summary>
    /// The root of another drive of this PC, chosen from GET /data/drives, for a second copy of each daily backup (docs/PLAN_0.10.md, section 8.3). Null: none.
    /// Old JSON reads as none.
    /// </summary>
    public string? BackupCopyFolder { get; init; }

    /// <summary>Codes of markets-json that are switched on (docs/PLAN_0.11.md, section 4.1). Georgia alone at first. Old JSON reads as Georgia alone.</summary>
    public IReadOnlyList<string> Markets { get; init; } = [MarketCodes.Georgia];

    /// <summary>"What to look for in the USA": the products of so many current Georgian ideas and of My list become searches. 0, 25, 50 or 100.</summary>
    public int AbroadIdeaProducts { get; init; } = 50;

    /// <summary>Per source code: what the owner said about the approval that a source of abroad-sources.json with needsApproval wants. None: not applied.</summary>
    public IReadOnlyDictionary<string, SourceApproval> Approvals { get; init; } = new Dictionary<string, SourceApproval>();

    /// <summary>Import costs: the forwarder, the US side, the weights per kind and which taxes are shown (docs/PLAN_0.11.md, section 5.1). Old JSON reads as the defaults.</summary>
    public ImportSettings Import { get; init; } = new();

    /// <summary>Messages on the phone (docs/PLAN_0.13.md, section 7). Changed only through /api/telegram. Old JSON reads as all off.</summary>
    public PhoneSettings Phone { get; init; } = new();

    /// <summary>The books (docs/PLAN_0.13.md, section 8). Changed only through /api/books/status. Old JSON reads as "I don't know".</summary>
    public BooksSettings Books { get; init; } = new();

    /// <summary>US Shopify shops (docs/PLAN_0.14.md, section 6.5). Changed only through /api/settings/us-shops. Old JSON reads as off.</summary>
    public UsShopSettings UsShops { get; init; } = new();

    /// <summary>By value, also of the list and the dictionary: two settings with the same markets are the same settings.</summary>
    public bool Equals(AppSettings? other) => other is not null && Text(this) == Text(other);

    public override int GetHashCode() => Text(this).GetHashCode(StringComparison.Ordinal);

    private static string Text(AppSettings settings) => System.Text.Json.JsonSerializer.Serialize(
        settings with
        {
            Approvals = new SortedDictionary<string, SourceApproval>(settings.Approvals.ToDictionary(), StringComparer.Ordinal),
            Import = settings.Import with { Weights = new SortedDictionary<string, ParcelSize>(settings.Import.Weights.ToDictionary(), StringComparer.Ordinal) },
            UsShops = settings.UsShops with { Groups = new SortedDictionary<string, UsGroupSetting>(settings.UsShops.Groups.ToDictionary(), StringComparer.Ordinal) },
        }, Config.JsonDefaults.Storage);
}

/// <summary>What goes to the phone by Telegram. The token and the chat are in the secrets file (Keys:telegram), never here.</summary>
/// <param name="Kinds">Switched on. All off at first.</param>
/// <param name="PerDay">Most messages a day: 10, 20 or 50.</param>
/// <param name="OnSince">When the first kind was switched on: only alerts made after it are sent, so nothing old goes out.</param>
public sealed record PhoneSettings
{
    public static readonly int[] PerDayChoices = [10, 20, 50];

    public IReadOnlyList<PhoneKind> Kinds { get; init; } = [];
    public int PerDay { get; init; } = 20;
    public DateTimeOffset? OnSince { get; init; }
}

/// <summary>What the owner chose for US shops (docs/PLAN_0.14.md, section 6.5).</summary>
/// <param name="On">"Read US shops": off at first. It needs the USA switched on too.</param>
/// <param name="Groups">Per group code of us-shops.json: switched off, or another "most shops". A group without a line has its defaults.</param>
/// <param name="LeftOutKinds">Kind codes whose items are not stored.</param>
/// <param name="OnSince">When the owner last switched it on, after the dialog that says what it means.</param>
public sealed record UsShopSettings
{
    public bool On { get; init; }
    public IReadOnlyDictionary<string, UsGroupSetting> Groups { get; init; } = new Dictionary<string, UsGroupSetting>();
    public IReadOnlyList<string> LeftOutKinds { get; init; } = [];
    public DateTimeOffset? OnSince { get; init; }
}

/// <param name="Most">One of 0, 100, 300, 500, 1000, 2000.</param>
public sealed record UsGroupSetting(bool On, int Most);

/// <summary>
/// The state of the one US lane (docs/PLAN_0.14.md, section 5.4.3), kept in a column of its own so that saving the settings cannot lose it.
/// </summary>
/// <param name="WaitUntil">After a 429 or 430: no US request before this.</param>
/// <param name="Hits">The 429 and 430 answers of the last hour: when, and which host.</param>
/// <param name="PausedUntil">Three of them in an hour from different shops: no US request until the next Tbilisi day.</param>
/// <param name="PausedOn">The Tbilisi days on which the lane was paused, the last few.</param>
/// <param name="StoppedOn">Three paused days in a row switched "Read US shops" off on this day.</param>
public sealed record UsLaneState
{
    public DateTimeOffset? WaitUntil { get; init; }
    public IReadOnlyList<UsLaneHit> Hits { get; init; } = [];
    public DateTimeOffset? PausedUntil { get; init; }
    public IReadOnlyList<DateOnly> PausedOn { get; init; } = [];
    public DateOnly? StoppedOn { get; init; }
}

public sealed record UsLaneHit(DateTimeOffset At, string Host);

/// <summary>What the owner says he is for the tax office. It changes only which limit notes the books show; it is never sent anywhere.</summary>
public enum SellerStatus { Unknown, NotRegistered, Individual, Micro, Small, Vat }

/// <summary>The books (docs/PLAN_0.13.md, section 8.5).</summary>
public sealed record BooksSettings
{
    public SellerStatus Status { get; init; } = SellerStatus.Unknown;
}

/// <summary>How the cost of bringing a thing from abroad is counted (docs/PLAN_0.11.md, section 5.1). Every value is chosen from a list.</summary>
/// <remarks>Equality goes through <see cref="AppSettings"/>, which compares the dictionary by value.</remarks>
public sealed record ImportSettings
{
    /// <summary>A code of forwarders.json.</summary>
    public string Forwarder { get; init; } = "usa2georgia";

    /// <summary>USD per kg of the forwarder "other", from 7.00 to 12.00 in steps of 0.05. Null for the others.</summary>
    public decimal? OtherUsdPerKg { get; init; }

    /// <summary>Where the forwarder's US address is: "DE", "OR" or "other" (then <see cref="SalesTaxPct"/>). Null: as the forwarder says.</summary>
    public string? UsState { get; init; }

    /// <summary>Sales tax of the state "other", 0 to 10 in steps of 0.25.</summary>
    public decimal SalesTaxPct { get; init; }

    /// <summary>US shipping to the forwarder when the shop does not say: 0, 4, 7, 10 or 15 USD.</summary>
    public decimal UsShippingUsd { get; init; } = 7;

    /// <summary>Insurance, a part of the item: 0, 1, 2 or 3.</summary>
    public decimal InsurancePct { get; init; }

    /// <summary>Per kind code: the owner's weight and box instead of our guess.</summary>
    public IReadOnlyDictionary<string, ParcelSize> Weights { get; init; } = new Dictionary<string, ParcelSize>();

    /// <summary>Which taxes the product page shows. Ideas, the budget and niches always count "to resell".</summary>
    public TaxesFor TaxesFor { get; init; } = TaxesFor.Both;
}

/// <param name="Kg">From the list of weights.</param>
/// <param name="BoxCm">Length, width and height in cm, from the list of boxes. Null: not known.</param>
public sealed record ParcelSize(decimal Kg, IReadOnlyList<int>? BoxCm = null);

public enum TaxesFor { Resell, Own, Both }

/// <summary>What the owner said about the approval of an API, eBay's Buy APIs for one (docs/PLAN_0.11.md, section 4.1).</summary>
/// <param name="On">The day it was approved. Only with <see cref="ApprovalState.Approved"/>.</param>
public sealed record SourceApproval(ApprovalState State, DateOnly? On = null);

public enum ApprovalState { NotApplied, Waiting, Approved }

public static class MarketCodes
{
    public const string Georgia = "GE";
    public const string Usa = "US";
}

/// <summary>What the customer looks for: a category of the common tree and optional filters (keys of CategoryCatalog).</summary>
public sealed record ProductQuery(string CategoryCode, IReadOnlyDictionary<string, FilterValue> Filters);

/// <summary>What the customer tells about an item they found themselves. No seller data and no description.</summary>
/// <param name="Url">Only to find the item again. The app never opens it.</param>
/// <param name="Costs">For this item only. Null: the costs saved for the category.</param>
public sealed record DealCheckInputDto(
    string CategoryCode, string Title, ListingAttributes Attributes, string? City, decimal? AreaM2,
    decimal Price, string Currency, string? Url, string? Vin, IReadOnlyList<CostItem>? Costs);
