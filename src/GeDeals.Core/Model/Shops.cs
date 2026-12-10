namespace GeDeals.Core.Model;

// New goods in shops (docs/TECHNICAL_SHOPS.md). They have nothing to do with listings, products and valuations.

/// <summary>What one price buys. Only prices for the same are ever compared. NotSaid: a floor or a cable without a unit, which is compared with nothing.</summary>
public enum PriceFor { Piece, Kg, Litre, M2, Set, NotSaid }

/// <summary>Things of different conditions are never compared. NotSaid: the shop sells new and used ones and does not say which this is.</summary>
public enum ShopCondition { New, Opened, Used, Copy, Ad, Auction, NotSaid }

/// <summary>Where a price counts and where it was read. The customer sees it at each price.</summary>
public enum ShopPlace { Online, OnlineOnly, BranchOnly, ChainOffer, SeenOnPricechek, Saved, Typed }
public enum ShopStock { Unknown, InStock, Low, SoldOut }
public enum ShopAudience { Women, Men, Children, Unisex }
public enum ShopSizeType { Clothes, Shoes }

/// <summary>In the order of the questions (docs/PRODUCT_SHOPS.md, section 4.1). GoodPrice is never said because of what the shop says.</summary>
public enum ShopVerdict { CheckFirst, CheaperElsewhere, GoodPrice, LowestSeen, AboveUsual, Normal, TooEarly }

public enum ShopFactCode
{
    /// <summary>More than 40% below the next shop, its usual price, or the earlier price of pricechek.ge.</summary>
    CheckShop, CheckUsual, CheckEarlier,
    CheaperAt, BelowUsual, BelowShops, Usual,
    /// <summary>The lowest price that we have seen here, so much below the middle of the earlier days. Those prices were reduced too, so it is no usual price.</summary>
    LowestSeen,
    /// <summary>It has had this price since that day.</summary>
    SinceDay,
    /// <summary>It was already reduced when we first saw it, on that day.</summary>
    AlreadyReduced,
    CheapestOf,
    /// <summary>Cheaper per litre, kilo or piece than the middle of its kind.</summary>
    UnitBelowKind,
    SawFall,
    /// <summary>It was dearer for some days until then, and now it is not below its usual price.</summary>
    RaisedBefore,
    EarlierOnPricechek, ShopSays,
    /// <summary>Another shop asks less, and that price is a question. It was not compared.</summary>
    DoubtfulOther,
    /// <summary>Only in lists, instead of CheaperAt: the other shop does not have the chosen size.</summary>
    CheaperNotInSize,
    OfferEnded,
    /// <summary>More than 30 times above or below the middle price of its kind (10 times for the price per unit). It may be another thing or a wrong price (docs/PLAN_0.10.md, section 5.2).</summary>
    FarFromKind,
}

/// <summary>A reason or a fact. The web app writes the sentence.</summary>
/// <param name="Shop">Code of another shop.</param>
/// <param name="Unit">The price is for one litre, kilo or piece of the kind: l, kg or piece.</param>
public sealed record ShopFact(ShopFactCode Code, decimal? Price = null, decimal? Percent = null, int? Count = null, DateOnly? Day = null, string? Shop = null, string? Unit = null);

/// <param name="Name">As the shop writes it.</param>
/// <param name="InStock">Null: the shop names its sizes and does not say which of them are there.</param>
public sealed record ShopItemSize(string Name, bool? InStock);

/// <summary>What the customer wants to see of the shops. Everything empty: everything.</summary>
public sealed record ShopSettings
{
    public const int DefaultGoodPricePct = 10;
    /// <summary>
    /// In the order of a new customer. Those that are not in <see cref="FirstBlocks"/> are hidden until somebody wants them. "glance" is the four tiles of
    /// Home, and "brief" shows "Look at these" since version 0.12 (docs/PLAN_0.12.md, section 5.2).
    /// </summary>
    public static readonly string[] AllBlocks = [Glance, "brief", "myList", "newYear", "ideas", "worthALook", "endsSoon", "secondHand", "toSell", "cheaper", "dataToday"];
    public static readonly string[] FirstBlocks = AllBlocks[..8];
    public const string Glance = "glance";

    /// <summary>The blocks of a new customer of version 0.11. Who still has them never chose, and gets those of now.</summary>
    private static readonly ShopBlock[] Blocks011 =
        [.. new[] { "myList", "newYear", "ideas", "worthALook", "endsSoon", "secondHand", "toSell", "cheaper", "brief", "dataToday" }.Select((b, i) => new ShopBlock(b, i < 6))];
    /// <summary>Each needs a value, so they can stand there several times: the name of a saved search, or the code of a kind.</summary>
    public static readonly string[] BlocksWithValue = ["search", "kind"];
    public const int MostSearches = 30;

    /// <summary>Codes of shop-kinds.json. Everything below them is meant too.</summary>
    public string[] Kinds { get; init; } = [];
    public string[] Shops { get; init; } = [];
    public string[] HiddenWords { get; init; } = [];
    /// <summary>Women, Men, Children. Never empty.</summary>
    public ShopAudience[] Audiences { get; init; } = [ShopAudience.Women, ShopAudience.Men, ShopAudience.Children];
    /// <summary>A group and type that is not here is not filtered.</summary>
    public ShopOwnSizes[] Sizes { get; init; } = [];
    /// <summary>So much below its usual price, or below the middle of other shops, is a good price.</summary>
    public int GoodPricePct { get; init; } = DefaultGoodPricePct;
    /// <summary>The home page, in this order. 3 rows a block keep Home short; 5 is a choice (docs/PLAN_0.12.md, section 5.2).</summary>
    public ShopBlock[] Blocks { get; init; } = [.. AllBlocks.Select(b => new ShopBlock(b, FirstBlocks.Contains(b), 3))];
    /// <summary>The line on the home page that leads to these settings was closed.</summary>
    public bool HintClosed { get; init; }
    public ShopSavedSearch[] SavedSearches { get; init; } = [];
    /// <summary>How the customer likes lists. What is not here has its normal order.</summary>
    public ShopOrder[] Orders { get; init; } = [];
    /// <summary>A difference between two prices below this is no idea to resell.</summary>
    public decimal SmallestDifferenceGel { get; init; } = 10;

    /// <summary>So many sites are read side by side: 1, 2, 4 or 8. At one site it is always one request after the other.</summary>
    public int Lanes { get; init; } = 8;
    /// <summary>Codes of <see cref="Core.Shops.ShopSites.Groups"/>: their sites have two turns on the first days for one of the others.</summary>
    public string[] FirstGroups { get; init; } = [];

    /// <summary>The last choices on the page of niches. Saved only by that page.</summary>
    public NicheChoices Niches { get; init; } = new();

    /// <summary>A message when a new idea fits the choices of the budget (docs/PLAN_0.9.md, section 7). Old JSON reads as off.</summary>
    public ShopChances Chances { get; init; } = new();

    /// <summary>The money brief as a message (docs/PLAN_0.9.md, section 8): every morning at first. Old JSON reads as every morning. The page works always.</summary>
    public BriefWhen Brief { get; init; } = BriefWhen.Day;

    /// <summary>A difference that is worth a look: in GEL, and as a part of the higher price.</summary>
    public bool IsLarge(decimal price, decimal reference) => reference - price >= SmallestDifferenceGel && reference - price >= GoodPricePct / 100m * reference;

    /// <summary>
    /// A later version can bring new blocks: they come at the end and are hidden, unless the customer never changed the blocks of version 0.7 or 0.11. One
    /// that is gone is dropped, and one without what it shows. The tiles are the exception: they come first and shown, as the start of Home ("At a glance",
    /// on by default); once there, the customer's switch stays.
    /// </summary>
    public ShopSettings WithAllBlocks()
    {
        string[] old = ["myList", "newYear", "worthALook", "endsSoon", "secondHand"];
        if (Blocks.SequenceEqual(old.Select(c => new ShopBlock(c, true))) || Blocks.SequenceEqual(Blocks011))
            return this with { Blocks = new ShopSettings().Blocks };
        var known = Blocks.Where(b => BlocksWithValue.Contains(b.Code) ? b.Value is not null : AllBlocks.Contains(b.Code)).DistinctBy(b => (b.Code, b.Value)).ToList();
        if (!known.Exists(b => b.Code == Glance))
            known.Insert(0, new ShopBlock(Glance, true));
        return this with { Blocks = [.. known, .. AllBlocks.Except(known.Select(b => b.Code)).Select(b => new ShopBlock(b, false))] };
    }
}

/// <param name="Path">In the web app, with its filters: "/shops/kind/boots?size=42".</param>
public sealed record ShopSavedSearch(string Name, string Path);

/// <param name="Group">food, clothes or rest.</param>
/// <param name="Order">As in the address of a list. Null: the normal one.</param>
/// <param name="Full">Full rows in place of short ones.</param>
public sealed record ShopOrder(string Group, string? Order, bool Full);

public sealed record ShopOwnSizes(ShopAudience Audience, ShopSizeType Type, string[] Names);

/// <param name="Rows">3, 5 or 10.</param>
/// <param name="Value">Of "search" and "kind".</param>
public sealed record ShopBlock(string Code, bool Shown, int Rows = 5, string? Value = null);

// ---- buy to resell ----

/// <summary>How many signs a niche needs (docs/PLAN_MARKET.md, section 8.3).</summary>
public enum NicheRisk { Careful, Normal, Open }

/// <summary>What the customer wants of niches (docs/PLAN_MARKET.md, section 8.4).</summary>
public sealed record NicheChoices
{
    /// <summary>To begin with, in GEL.</summary>
    public decimal Money { get; init; } = 2_000;
    /// <summary>Sold within so many days.</summary>
    public int Days { get; init; } = 60;
    /// <summary>Also things that need a car or a van.</summary>
    public bool Large { get; init; }
    /// <summary>Codes of kinds, each with everything below it. Empty: all.</summary>
    public string[] Kinds { get; init; } = [];
    public NicheRisk Risk { get; init; } = NicheRisk.Careful;
    /// <summary>New or Used. Null: both.</summary>
    public ShopCondition? Condition { get; init; }

    // "Spend my budget" (docs/PLAN_0.9.md, section 4.1). Old JSON reads with these.
    /// <summary>At most so many pieces of one thing: 1, 2, 3 or 5.</summary>
    public int MostPieces { get; init; } = 2;
    /// <summary>At most so much of the money in one kind: 25, 40, 60 or 100.</summary>
    public int MostKindPct { get; init; } = 40;
    /// <summary>At most so much of the money in one shop: 25, 50 or 100.</summary>
    public int MostShopPct { get; init; } = 50;
    /// <summary>Code of the site where the customer sells: its costs count too. Null: not said.</summary>
    public string? SellAt { get; init; }
    /// <summary>"Include the USA" (docs/PLAN_0.11.md, section 8.2): ideas from the USA join the budget while the USA is on. Off at first.</summary>
    public bool IncludeUsa { get; init; }

    public static readonly int[] PiecesChoices = [1, 2, 3, 5], KindPctChoices = [25, 40, 60, 100], ShopPctChoices = [25, 50, 100];
}

/// <summary>When the money brief comes as a message: never, every morning, or on Monday morning.</summary>
public enum BriefWhen { Off, Day, Week }

/// <summary>"New chances" (docs/PLAN_0.9.md, section 7.1). The criteria are the choices of the budget (<see cref="NicheChoices"/>): nothing else to set.</summary>
public sealed record ShopChances
{
    /// <summary>Off at first.</summary>
    public bool On { get; init; }
    /// <summary>At most so many messages a day: 1, 3 or 5.</summary>
    public int MostADay { get; init; } = 3;
    /// <summary>Each must leave at least so much: 10, 30, 50 or 100 GEL.</summary>
    public decimal SmallestLeftGel { get; init; } = 30;
    /// <summary>The last check. Only what is new since then is told. Written by the server only; switching on sets it, so the ideas of before are never told.</summary>
    public DateTimeOffset? CheckedAt { get; init; }
    /// <summary>When it was last switched on. Written by the server only; a check looks a little behind the last one, but never before this.</summary>
    public DateTimeOffset? OnSince { get; init; }

    public static readonly int[] MostADayChoices = [1, 3, 5];
    public static readonly decimal[] SmallestLeftChoices = [10, 30, 50, 100];
}

/// <summary>Why a price is an idea, the strongest first. Season, Used and ShopSays are lines only and never the reason.</summary>
public enum ResellReason { OtherShop, OwnHistory, SeenBefore, Used, Season, ShopSays }

/// <param name="AmountGel">What it is compared with.</param>
/// <param name="Source">Name of the shop or site.</param>
/// <param name="Day">When this was seen, or the first day with this price.</param>
/// <param name="Until">The last day with this price, when there were several.</param>
/// <param name="Niche">Key of the niche that the plan came from.</param>
/// <param name="Mix">The budget that the plan came from: the day and its number of that day, "2026-12-06/1".</param>
/// <param name="Exit">Where the plan hoped to sell: shop (what a shop asks) or secondHand (what used ones are asked).</param>
public sealed record ResellEvidence(ResellReason Code, decimal? AmountGel, string? Source, DateOnly? Day, DateOnly? Until = null, string? Niche = null, string? Mix = null, string? Exit = null);

/// <param name="AmountGel">Received for all these pieces, before the fee.</param>
public sealed record FlipSale(DateOnly Day, int Pieces, decimal AmountGel, string? Where);
