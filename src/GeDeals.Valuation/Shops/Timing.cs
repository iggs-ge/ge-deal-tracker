using GeDeals.Core.Abroad;
using GeDeals.Core.Dtos;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>A written week of a kind's index (kind_index_weeks). <paramref name="Link"/> null: the first week of a chain, or a gap.</summary>
public sealed record IndexLink(DateOnly Week, decimal? Link);

/// <summary>What the rules of timing read.</summary>
/// <param name="Today">In Tbilisi. The history goes up to the day before.</param>
/// <param name="HistoryStart">The first day of shop prices. Null: none yet.</param>
/// <param name="Starts">Shop offers that started, per day.</param>
/// <param name="SeenShares">Per week (its Monday): the part of the goods seen. Missing or null: nobody can tell.</param>
/// <param name="Index">The kind's written weeks, oldest first.</param>
public sealed record TimingRows(
    DateOnly Today, DateOnly? HistoryStart, IReadOnlyDictionary<DateOnly, int> Starts, IReadOnlyDictionary<DateOnly, decimal?> SeenShares,
    IReadOnlyList<IndexLink> Index, IReadOnlyList<TimingPeriodDto> Periods);

/// <summary>
/// When prices move, from our own history only (docs/PLAN_0.13.md, section 10.2): shop offers that start per week, around holiday periods, and the
/// kind's index lately and month to month. Each part says something only when its rule is met, else the first day it can. What we saw, never a forecast.
/// Pure: reads only the rows it is given.
/// </summary>
public static class Timing
{
    /// <summary>The chart of offer starts needs so many full weeks that are not gaps.</summary>
    public const int OfferWeeksNeeded = 4;
    public const int WeeksNeeded = 8, HolidaysNeeded = 3, MonthsNeeded = 3;
    /// <summary>At most so many weeks are drawn.</summary>
    public const int ShownWeeks = 26;
    /// <summary>Holidays less than so many days apart are one period.</summary>
    public const int JoinDays = 14;
    /// <summary>A period's window starts so many days before its first day and ends so many after its last. "The week before" is the first of them.</summary>
    public const int WindowDays = 7;
    /// <summary>A period counts only with so many offer starts in its window.</summary>
    public const int FewestWindowStarts = 20;
    /// <summary>The week before is "more" from so many times the usual week.</summary>
    public const decimal MoreTimes = 1.5m;
    /// <summary>A week with a smaller part of the goods seen is a gap: "Few sites read".</summary>
    public const decimal GapShare = 0.5m;
    /// <summary>A month counts with so many weeks with a link (by their Monday).</summary>
    public const int MonthWeeks = 3;
    public const int RecentDays = 28;

    /// <summary>The holiday periods of import-rules.json, all years.</summary>
    public static IReadOnlyList<TimingPeriodDto> PeriodsOf(ImportRules rules) =>
        Periods(rules.Holidays.Values.SelectMany(d => d), rules.HolidayNames ?? new Dictionary<string, string>(), rules.HolidayOther ?? "Holiday");

    /// <summary>Joins days less than <see cref="JoinDays"/> apart in a chain: 1, 2, 7 and 19 Jan are one period.</summary>
    public static IReadOnlyList<TimingPeriodDto> Periods(IEnumerable<DateOnly> days, IReadOnlyDictionary<string, string> names, string other)
    {
        var periods = new List<TimingPeriodDto>();
        var chain = new List<DateOnly>();
        foreach (var day in days.Distinct().Order())
        {
            if (chain.Count > 0 && day.DayNumber - chain[^1].DayNumber >= JoinDays)
            {
                periods.Add(Period(chain, names, other));
                chain = [];
            }
            chain.Add(day);
        }
        if (chain.Count > 0)
            periods.Add(Period(chain, names, other));
        return periods;
    }

    private static TimingPeriodDto Period(List<DateOnly> days, IReadOnlyDictionary<string, string> names, string other) =>
        new(days[0], days[^1], [.. days.Select(d => names.GetValueOrDefault(d.ToString("MM-dd"), other)).Distinct()]);

    public static DateOnly WindowFrom(TimingPeriodDto p) => p.First.AddDays(-WindowDays);
    public static DateOnly WindowTo(TimingPeriodDto p) => p.Last.AddDays(WindowDays);

    public static TimingDto Build(TimingRows rows, DateTimeOffset asOf, string kindCode, string kindName, TimingProductDto? product)
    {
        var today = rows.Today;
        var yesterday = today.AddDays(-1);
        var lastEnded = KindIndex.LastEnded(today);
        DateOnly? firstWeek = rows.HistoryStart is { } start ? KindIndex.FirstWeek(start) : null;
        int Sum(DateOnly from, DateOnly to) => rows.Starts.Where(s => s.Key >= from && s.Key <= to).Sum(s => s.Value);
        decimal? Share(DateOnly week) => rows.SeenShares.GetValueOrDefault(week);
        bool IsGap(DateOnly week) => Share(week) is { } share && share < GapShare;

        // Every full week of the history: the median and the chart read them.
        var weeks = new List<TimingWeekDto>();
        if (firstWeek is { } first)
            for (var week = first; week <= lastEnded; week = week.AddDays(7))
                weeks.Add(new(week, Sum(week, week.AddDays(6)), Share(week), IsGap(week), rows.Periods.FirstOrDefault(p => p.First <= week.AddDays(6) && p.Last >= week)?.First));
        var clean = weeks.Where(w => !w.Gap).ToList();
        var shown = weeks.TakeLast(ShownWeeks).ToList();
        var bands = shown.Count == 0 ? [] : rows.Periods.Where(p => p.First <= shown[^1].Week.AddDays(6) && p.Last >= shown[0].Week).ToList();
        DateOnly? offersFrom = clean.Count >= OfferWeeksNeeded ? null : Max(lastEnded, (firstWeek ?? lastEnded.AddDays(7)).AddDays(-7)).AddDays(7 * (OfferWeeksNeeded - clean.Count) + 7);

        // Holiday periods whose whole window is in the history, with no gap week in it and enough starts.
        var usual = Median(clean.Select(w => (decimal)w.Starts).ToList());
        var seen = rows.HistoryStart is not { } from0 ? [] : rows.Periods
            .Where(p => WindowFrom(p) >= from0 && WindowTo(p) <= yesterday && Sum(WindowFrom(p), WindowTo(p)) >= FewestWindowStarts)
            .Where(p => !Weeks(WindowFrom(p), WindowTo(p)).Any(IsGap))
            .Select(p =>
            {
                var before = Sum(WindowFrom(p), p.First.AddDays(-1));
                decimal? times = usual > 0 ? Math.Round(before / usual, 2) : null;
                return new TimingHolidayDto(p, Sum(WindowFrom(p), WindowTo(p)), before, times, times >= MoreTimes);
            }).ToList();
        TimingHolidaysDto? holidays = null;
        DateOnly? holidaysFrom = null;
        if (seen.Count >= HolidaysNeeded)
        {
            var more = seen.Count(h => h.More);
            var told = seen.Where(h => h.Times is not null).Select(h => h.Times!.Value).ToList();
            holidays = new(seen.Count, more, usual, told.Count == 0 ? null : Math.Round(Median(told), 2), more * 3 >= seen.Count * 2, seen);
        }
        else if (rows.HistoryStart is { } from1)
            // Once a usual week is known, only periods whose window it can fill: a kind too small for any names no day the rule never reaches.
            holidaysFrom = rows.Periods.Where(p => WindowFrom(p) >= from1 && WindowTo(p) >= today)
                .Where(p => clean.Count == 0 || usual * (WindowTo(p).DayNumber - WindowFrom(p).DayNumber + 1) / 7 >= FewestWindowStarts).OrderBy(p => p.First)
                .Skip(HolidaysNeeded - seen.Count - 1).Select(p => (DateOnly?)WindowTo(p).AddDays(1)).FirstOrDefault();

        // The kind's index: the last week that can still get a link is the one after the newest written (or the first, which never has one).
        var links = rows.Index.Where(w => w.Link is not null).OrderBy(w => w.Week).ToList();
        var written = rows.Index.Count > 0 ? rows.Index.Max(w => w.Week) : firstWeek ?? lastEnded.AddDays(-7);
        var anchor = Max(written, lastEnded.AddDays(-7));
        TimingLatelyDto? lately = null;
        DateOnly? latelyFrom = null;
        if (links.Count >= WeeksNeeded)
        {
            var last = links.TakeLast(WeeksNeeded).ToList();
            var to = last.Aggregate(100m, (index, w) => index * w.Link!.Value);
            lately = new(last.Count, last.Count(w => w.Link < 1), last.Count(w => w.Link > 1), last[0].Week, last[^1].Week, 100, Math.Round(to, 1));
        }
        else
            latelyFrom = anchor.AddDays(7 * (WeeksNeeded - links.Count) + 7);

        // Month to month: a month counts when it has ended and has enough weeks with a link.
        var months = links.GroupBy(w => (w.Week.Year, w.Week.Month))
            .Where(g => g.Count() >= MonthWeeks && LastMonday(g.Key.Year, g.Key.Month) <= lastEnded)
            .Select(g => new TimingMonthDto(g.Key.Year, g.Key.Month, Math.Round((g.Aggregate(1m, (a, w) => a * w.Link!.Value) - 1) * 100, 1), g.Count()))
            .OrderBy(m => m.Year).ThenBy(m => m.Month).ToList();
        DateOnly? monthsFrom = null;
        if (months.Count < MonthsNeeded)
        {
            var next = anchor.AddDays(7);
            var needed = MonthsNeeded - months.Count;
            for (var month = new DateOnly(next.Year, next.Month, 1); needed > 0 && month.Year <= next.Year + 1; month = month.AddMonths(1))
            {
                var mondays = Weeks(month, month.AddMonths(1).AddDays(-1)).Where(w => w.Month == month.Month).ToList();
                var can = links.Count(w => w.Week.Year == month.Year && w.Week.Month == month.Month && w.Week < next) + mondays.Count(w => w >= next);
                if (can >= MonthWeeks && !months.Any(m => m.Year == month.Year && m.Month == month.Month) && --needed == 0)
                    monthsFrom = mondays[^1].AddDays(7);
            }
        }

        return new TimingDto(
            asOf, kindCode, kindName, product, rows.HistoryStart, links.Count, WeeksNeeded, seen.Count, HolidaysNeeded, months.Count, MonthsNeeded,
            Sum(today.AddDays(-RecentDays), yesterday), shown, bands, lately, holidays, months.Count >= MonthsNeeded ? months : null,
            new TimingTooEarlyDto(offersFrom, latelyFrom, holidaysFrom, months.Count >= MonthsNeeded ? null : monthsFrom));
    }

    /// <summary>The Mondays of the weeks that have a day from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static IEnumerable<DateOnly> Weeks(DateOnly from, DateOnly to)
    {
        for (var week = KindIndex.Monday(from); week <= to; week = week.AddDays(7))
            yield return week;
    }

    private static DateOnly LastMonday(int year, int month)
    {
        var end = new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
        return KindIndex.Monday(end);
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static decimal Median(List<decimal> values)
    {
        if (values.Count == 0)
            return 0;
        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}
