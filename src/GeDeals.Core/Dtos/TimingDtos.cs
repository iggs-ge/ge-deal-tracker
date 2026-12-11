namespace GeDeals.Core.Dtos;

// When prices move, from our own history only (docs/PLAN_0.13.md, section 10). What we saw, never what will happen; Geostat stays in its own view.

/// <summary>One full week, Monday to Sunday in Tbilisi, of shop offers that started.</summary>
/// <param name="Week">The Monday.</param>
/// <param name="SeenShare">Of the goods of the shop sites, the part seen in the 7 days up to the end of the week (0 to 1). Null: no row can tell.</param>
/// <param name="Gap">Fewer than half of the goods were seen: "Few sites read", never a low week.</param>
/// <param name="Holiday">The first day of a holiday period that has a day in this week.</param>
public sealed record TimingWeekDto(DateOnly Week, int Starts, decimal? SeenShare, bool Gap, DateOnly? Holiday);

/// <summary>Public holidays less than 14 days apart, as one period (Labour Code Art. 30, from import-rules.json).</summary>
/// <param name="Names">In the order of their first day, each once.</param>
public sealed record TimingPeriodDto(DateOnly First, DateOnly Last, IReadOnlyList<string> Names);

/// <summary>The last 8 weeks of the kind's index that have a link.</summary>
/// <param name="From">100 before the first of them.</param>
/// <param name="To">100 times every link of them.</param>
public sealed record TimingLatelyDto(int Weeks, int Down, int Up, DateOnly FirstWeek, DateOnly LastWeek, decimal From, decimal To);

/// <summary>A holiday period whose whole window is in our history with enough offer starts.</summary>
/// <param name="WindowStarts">Offer starts from 7 days before its first day to 7 days after its last.</param>
/// <param name="WeekBefore">Offer starts in the 7 days before its first day.</param>
/// <param name="Times">The week before against the usual (median) week. Null: the usual week has no start.</param>
/// <param name="More">At least 1.5 times the usual week.</param>
public sealed record TimingHolidayDto(TimingPeriodDto Period, int WindowStarts, int WeekBefore, decimal? Times, bool More);

/// <param name="UsualWeek">The median of the full weeks that are not gaps.</param>
/// <param name="More">Periods with more offer starts in the week before.</param>
/// <param name="Times">The median of the periods' times. Null: none can be told.</param>
/// <param name="Met">More in at least 2 of every 3 periods: "more often". Else "no clear change".</param>
public sealed record TimingHolidaysDto(int Periods, int More, decimal UsualWeek, decimal? Times, bool Met, IReadOnlyList<TimingHolidayDto> Seen);

/// <summary>A calendar month of the kind's index: the weeks by their Monday.</summary>
/// <param name="ChangePct">All links of its weeks together, in percent, signed.</param>
public sealed record TimingMonthDto(int Year, int Month, decimal ChangePct, int Weeks);

/// <summary>The first day each part can say something. Null: it can already, or the day is not known (no list of holidays that far).</summary>
public sealed record TimingTooEarlyDto(DateOnly? Offers, DateOnly? Lately, DateOnly? Holidays, DateOnly? Months);

/// <summary>A product's own offers.</summary>
/// <param name="Starts">Offers of it that started in the last 30 days.</param>
/// <param name="Shops">Shops of those offers.</param>
/// <param name="LastEnded">The newest day an offer of it was seen ended.</param>
public sealed record TimingProductDto(long Id, string Name, int Starts, int Shops, DateOnly? LastEnded);

/// <summary>Resell, When to buy, From our prices (docs/PLAN_0.13.md, section 10.3).</summary>
/// <param name="HistoryFrom">The first day of shop prices.</param>
/// <param name="Weeks">Weeks of the kind's index with a link.</param>
/// <param name="HolidaysSeen">Holiday periods whose whole window is in the history, with enough offer starts.</param>
/// <param name="MonthsSeen">Calendar months with enough weeks of the kind's index.</param>
/// <param name="RecentStarts">Offers that started in the last 28 days, up to yesterday.</param>
/// <param name="OfferWeeks">At most the last 26 full weeks, from the first full week of the history.</param>
/// <param name="Periods">Holiday periods that have a day in <paramref name="OfferWeeks"/>, for the bands.</param>
public sealed record TimingDto(
    DateTimeOffset AsOf, string KindCode, string KindName, TimingProductDto? Product, DateOnly? HistoryFrom,
    int Weeks, int WeeksNeeded, int HolidaysSeen, int HolidaysNeeded, int MonthsSeen, int MonthsNeeded, int RecentStarts,
    IReadOnlyList<TimingWeekDto> OfferWeeks, IReadOnlyList<TimingPeriodDto> Periods,
    TimingLatelyDto? Lately, TimingHolidaysDto? Holidays, IReadOnlyList<TimingMonthDto>? Months, TimingTooEarlyDto TooEarlyFrom);
