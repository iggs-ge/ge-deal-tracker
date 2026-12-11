namespace GeDeals.Core.Model;

public static class Categories
{
    public const string Cars = "cars";
    public const string RealEstate = "real_estate";
    public const string Parts = "parts";
    public const string Electronics = "electronics";
    public const string General = "general";
}

public static class SourceCodes
{
    public const string MyAuto = "myauto";
    public const string MyMarket = "mymarket";
    public const string MyParts = "myparts";
    public const string SsGe = "ssge";
    public const string MyHome = "myhome";
    public const string AutoPapa = "autopapa";
    public const string Gancxadebebi = "gancxadebebi";
    public const string Nbg = "nbg";
    // Official sources of evidence. They have no listings (docs/TECHNICAL.md, section 7.9).
    public const string Geostat = "geostat";
    public const string Nhtsa = "nhtsa";
    // Shops with new goods (docs/TECHNICAL_SHOPS.md, section 9).
    public const string Ekalata = "ekalata";
    public const string Nabiji = "2nabiji";
    public const string Dressup = "dressup";
    public const string Europroduct = "europroduct";
    public const string Zgapari = "zgapari";
    public const string Domino = "domino";
    public const string Gorgia = "gorgia";
    public const string Pricechek = "pricechek";
    public const string Topsport = "topsport";
    public const string Biblusi = "biblusi";
    public const string Alta = "alta";
    public const string Babyhouse = "babyhouse";
    public const string Breezy = "breezy";

    public static readonly string[] Shops = [Ekalata, Nabiji, Dressup, Europroduct, Zgapari, Domino, Gorgia, Pricechek, Topsport, Biblusi, Alta, Babyhouse, Breezy];

    /// <summary>Sites that can be asked for one listing. On the others only a complete sweep finds out what is gone.</summary>
    public static readonly string[] WithDirectChecks = [MyAuto];
}

// Enums are stored as their names in the database and sent as camelCase strings in the API.

public enum ListingStatus { Active, Removed }
public enum DealType { Sale, Rent, Unknown }
public enum SellerType { Private, Dealer, Unknown }
public enum SnapshotReason { First, Change, Heartbeat }

/// <summary>Catalog runs are recorded only when the site refused. Rotation reads the whole market, LiveCheck is "Check now".
/// Import is "Save this page": the user's own save, which asks the site nothing. Shop reads new goods. Api is one call of the official API of a source of
/// another market, ApiToken the token request that eBay needs before it (docs/PLAN_0.11.md, sections 4.2 and 6.4).</summary>
public enum RunKind { Focus, Sweep, Check, Rates, Catalog, Rotation, LiveCheck, Evidence, Import, Shop, Robots, Api, ApiToken }
public enum RunStatus { Running, Ok, Partial, Failed, Blocked, Interrupted }
/// <summary>DailyLimit: the source has no pages left today.</summary>
public enum StopReason { EndOfResults, UnchangedRun, PageCap, Error, Blocked, Interrupted, DailyLimit }

/// <summary>Why a source is stopped: it refused us, it asked us to slow down, or its robots.txt does not allow our reading. All wait for the user.</summary>
public enum StopKind { Refused, RateLimited, Forbidden }

/// <summary>
/// Why a shop needs a look (docs/PLAN_MARKET.md, section 4.6). WrongPrices: half of its prices changed by the same 10 or 100. NoPrices: most of them are gone, or in
/// another currency. OtherThings: its numbers mean other goods now. FewCards: fewer than half of the last round. SoldOut: hardly anything is in stock.
/// PageChanged: no goods can be found on it. NoAnswer: it says nothing, and after <see cref="Entities.Source.ClosedAfterDays"/> days it is probably closed.
/// NoRobots: its robots.txt is a web page, and nothing is read until the customer says if it may be read without one (docs/PLAN_0.10.md, section 4.2).
/// These three are never stored: Stopped, it refused or its rules changed. ReadRules: it waits until the customer has read its rules. Moved: a list of it sends
/// us to another site (shop_lists.moved_to). KeyRefused: the API of a source abroad refused the owner's key; it is stopped until he saves a key or continues
/// (docs/PLAN_0.11.md, section 6.4).
/// </summary>
public enum SiteTrouble { WrongPrices, NoPrices, OtherThings, FewCards, SoldOut, PageChanged, NoAnswer, Stopped, ReadRules, NoRobots, Moved, KeyRefused }

/// <summary>What the customer said about a shop whose robots.txt is a web page: read it as if it had none, or not at all.</summary>
public enum NoRobotsAnswer { Yes, No }

/// <summary>What the customer said after reading the rules of a shop.</summary>
public enum RulesAnswer { Read, Forbidden, NotSure }

/// <summary>Why a number is or is not available.</summary>
public enum DataState { Ok, NotEnoughData, Collecting }
public enum Confidence { None, Low, Medium, High }

/// <summary>Comparables came from the group itself, or also from its neighbours (next year or size band).</summary>
public enum GroupBasis { Exact, Adjacent }
/// <summary>CheckFirst: cheaper than similar ones, but not proven to be a good deal.</summary>
public enum Verdict { Buy, Negotiate, CheckFirst, Skip, NotEnoughData, NoPrice, NotValued }

/// <summary>Why there is no market price. NotAlike: nothing says which other items are the same.</summary>
public enum NotEnoughReason { TooFew, TooDifferent, NotAlike }

/// <summary>Where the prices behind a normal price come from.</summary>
public enum PriceBasis { Collected, Own, Both }

/// <summary>How hard an item is to move: in the hand, in a car, with a van, by itself, or not at all.</summary>
public enum ItemSize { Small, Medium, Large, Vehicle, Fixed }

/// <summary>Can the app see this part of the market now?</summary>
public enum MarketSight { Visible, Partly, NotYet }

/// <summary>Why there is nothing to show for a product. NoSite: no site that can be read has a known category for it.</summary>
public enum EmptyReason { SiteStopped, NoSite, NotReadYet, NothingFound }

public enum KeepMode { Once, Follow }
public enum LiveCheckStatus { Queued, Running, Done, Stopped, Failed }

/// <summary>NotChecked is never shown as "fine".</summary>
public enum EvidenceState { Found, NotChecked }
public enum EvidenceEffect { For, Against, Info }
public enum ChecklistResult { Ok, Problem }
public enum WarningCode
{
    SlowSeller, FallingPrices, FewComparables, WidePriceSpread, SuspiciousPrice, CustomsNotCleared, CostsNotSet,
    /// <summary>
    /// Real estate: what decides the price is not known. Homes: old and new buildings were compared. Land, shops and hotels always:
    /// no site says in its lists what may be built there, or in what state it is.
    /// </summary>
    MixedBuildings,
    /// <summary>Still active for us, but not seen on the site for some days.</summary>
    MaybeGone,
    /// <summary>On the site for long without a price drop: many buyers have seen it and passed.</summary>
    OldAd,
    /// <summary>The similar items were found by the words in their titles.</summary>
    AlikeByTitle,
    /// <summary>The ad does not say something that decides the price: the storage of a phone, the customs status of a car.</summary>
    DetailNotSaid,
    /// <summary>Cars: the saved page does not say on which side the wheel is. Those with the wheel on the right cost less.</summary>
    WheelNotSaid,
    FirstFloor, LastFloor,
    UnknownMileage,
}

public enum CostType { Fixed, PercentOfBuy, PercentOfSell, PerM2 }

public enum MatchMode { All, Any }
public enum RuleSignal
{
    BelowMarketPct, BelowM2MedianPct, BelowSiteEstimate, PriceDropCount, PriceDropPct,
    MaxDaysOnMarket, FirstSeenWithinHours, SellerType, MinNetProfitGel,
    /// <summary>
    /// The default rule of everything the customer follows: a good deal, or a cheap one whose only doubt is something its site or
    /// its kind never tells (docs/TECHNICAL.md, section 7.10).
    /// </summary>
    GoodDeal,
}
public enum AlertChannel { App, Telegram }
public enum DealStatus { New, Seen, Dismissed }
public enum AlertKind { Deal, Health, ShopPrice }
public enum AlertStatus { Sent, NotSent, Failed }
/// <summary>What the owner chose to get on his phone (docs/PLAN_0.13.md, section 7.1). Told apart by the fields of an alert, not by a new alert kind.</summary>
public enum PhoneKind
{
    /// <summary>Price drops of My list and of saved searches of shop goods.</summary>
    Drops,
    /// <summary>Good prices and new chances, second-hand deals and niche news.</summary>
    Chances,
    /// <summary>Sites that stopped: one silent message a day at 09:00.</summary>
    Sites,
    /// <summary>The money brief is ready.</summary>
    Brief,
    /// <summary>Hold or sell.</summary>
    Hold,
}
