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

    /// <summary>Sites that can be asked for one listing. On the others only a complete sweep finds out what is gone.</summary>
    public static readonly string[] WithDirectChecks = [MyAuto];
}

// Enums are stored as their names in the database and sent as camelCase strings in the API.

public enum ListingStatus { Active, Removed }
public enum DealType { Sale, Rent, Unknown }
public enum SellerType { Private, Dealer, Unknown }
public enum SnapshotReason { First, Change, Heartbeat }

/// <summary>Catalog runs are recorded only when the site refused. Rotation reads the whole market, LiveCheck is "Check now".</summary>
public enum RunKind { Focus, Sweep, Check, Rates, Catalog, Rotation, LiveCheck, Evidence }
public enum RunStatus { Running, Ok, Partial, Failed, Blocked, Interrupted }
/// <summary>DailyLimit: the source has no pages left today.</summary>
public enum StopReason { EndOfResults, UnchangedRun, PageCap, Error, Blocked, Interrupted, DailyLimit }

/// <summary>Why a source is stopped: it refused us, or it asked us to slow down. Both wait for the user.</summary>
public enum StopKind { Refused, RateLimited }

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
public enum AlertKind { Deal, Health }
public enum AlertStatus { Sent, NotSent, Failed }
