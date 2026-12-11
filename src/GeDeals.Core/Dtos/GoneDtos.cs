namespace GeDeals.Core.Dtos;

// Goods that disappear (docs/PLAN_0.13.md, section 5). Always "disappeared", never "sold": we see asking prices, not sales.

/// <summary>Fast: at least half of the cases disappeared within 14 days. Slow: at most 10% within 30 days. Between: neither.</summary>
public enum GoneVerdict { Fast, Slow, Between, NotEnough, TooEarly }

/// <summary>
/// Why a disappearance or an item is not counted (docs/PLAN_0.13.md, section 5.2). Relisted: within 14 days of the card going, the same shop offered the
/// same product under another card.
/// </summary>
public enum GoneReason { StartedBefore, RareReads, SiteTrouble, Aggregator, RotatingList, CameBack, Waiting, CannotTell, Relisted }

/// <param name="Gone">Of <paramref name="Cases"/>, disappeared within the window.</param>
/// <param name="Cases">Clean items first seen long enough ago to judge the window: the cohort.</param>
public sealed record GoneShareDto(int Gone, int Cases);

public sealed record GoneLeftOutDto(GoneReason Reason, int Count);

/// <param name="Cohort">Of the window chosen.</param>
/// <param name="Shops">Shops of that cohort.</param>
/// <param name="Within14">Null: no item is old enough yet.</param>
/// <param name="MedianDays">Of those that disappeared within the window chosen. Days = the last day we saw it minus the first, plus one.</param>
/// <param name="CameBack">Seen again within 14 days of being noticed gone: not counted.</param>
/// <param name="Needed">Cases a verdict needs.</param>
/// <param name="TooEarlyFrom">With <see cref="GoneVerdict.TooEarly"/>: the first day it can say something.</param>
/// <param name="FirstDay">First seen day of the first case of the cohort.</param>
public sealed record GoneKindDto(
    string Kind, string Name, int Cohort, int Shops, GoneShareDto? Within14, GoneShareDto? Within30, decimal? MedianDays, int CameBack,
    GoneVerdict Verdict, int Needed, DateOnly? TooEarlyFrom, DateOnly? FirstDay, DateOnly? LastDay);

public sealed record GoneChoiceDto(string Code, string Name);

/// <param name="Removed">Second-hand ads that we saw go.</param>
/// <param name="SitesRead">Second-hand sites that are read.</param>
/// <param name="SitesStopped">Second-hand sites that are stopped.</param>
public sealed record GoneSecondHandDto(int Removed, int SitesRead, int SitesStopped);

/// <summary>Dashboards, Disappeared (docs/PLAN_0.13.md, section 5.1).</summary>
/// <param name="AsOf">Counted live at this time.</param>
/// <param name="Window">14 or 30 days.</param>
/// <param name="Cases">The cohort of the window: clean items, old enough to judge.</param>
/// <param name="Within">Of <paramref name="Cases"/>, disappeared within the window.</param>
/// <param name="MedianDays">Of those within the window. Null: none.</param>
/// <param name="TooEarlyFrom">With no case yet: the first day the window can be judged. Null: there are cases, or no item to wait for.</param>
/// <param name="KeptSince">The first day disappearances were kept. Those before it are partly lost.</param>
/// <param name="PeriodFrom">Only items first seen from this day on are counted.</param>
/// <param name="Kinds">With at least one clean item, of the filter.</param>
/// <param name="KindChoices">For the filter: kinds with at least one clean item, of all shops.</param>
/// <param name="ShopChoices">For the filter: shops with at least one clean item.</param>
/// <param name="Products">With one kind chosen: its products with a counted case, those that can be judged first, the fastest first, at most 50. Else empty.</param>
/// <param name="ProductCount">With one kind chosen: all its products with a counted case.</param>
public sealed record DashboardGoneDto(
    DateTimeOffset AsOf, int Window, int Cases, int Within, decimal? MedianDays, DateOnly? TooEarlyFrom, IReadOnlyList<GoneLeftOutDto> LeftOut,
    IReadOnlyList<GoneKindDto> Kinds, IReadOnlyList<GoneChoiceDto> KindChoices, IReadOnlyList<GoneChoiceDto> ShopChoices, GoneSecondHandDto SecondHand,
    DateOnly? KeptSince, DateOnly PeriodFrom, IReadOnlyList<GoneProductRowDto> Products, int ProductCount);

/// <summary>One product of the chosen kind, from the same counts as <see cref="ProductGoneDto"/>: the 14-day window, each shop item one case.</summary>
/// <param name="Name">The title of one of its shop items.</param>
/// <param name="MedianDays">Of its cases that disappeared within 14 days. Null: none.</param>
public sealed record GoneProductRowDto(long ProductId, string Name, int Cohort, int Shops, GoneShareDto? Within14, decimal? MedianDays, GoneVerdict Verdict, DateOnly? TooEarlyFrom);

/// <param name="LeftOut">Why it is not counted. Null: it counts.</param>
/// <param name="CountsFrom">Not left out, but its good is too young for the 14-day cohort: it counts from this day. Null: it counts now, or it is left out.</param>
public sealed record GoneCaseDto(string Shop, DateOnly FirstSeen, DateOnly LastSeen, DateOnly GoneOn, DateOnly? BackOn, GoneReason? LeftOut, DateOnly? CountsFrom = null);

/// <summary>A product page, How fast it disappears (docs/PLAN_0.13.md, section 5.1): each shop of it is one case.</summary>
/// <param name="Within14">Null: no shop of it is old enough yet.</param>
public sealed record ProductGoneDto(GoneVerdict Verdict, int Cohort, int Shops, GoneShareDto? Within14, int Needed, int NeededShops, DateOnly? TooEarlyFrom, IReadOnlyList<GoneCaseDto> Cases);

/// <summary>The tag of an idea row: only Fast or Slow, with its numbers.</summary>
/// <param name="Window">14 for Fast, 30 for Slow.</param>
public sealed record GoneSpeedDto(GoneVerdict Verdict, int Gone, int Cases, int Window);
