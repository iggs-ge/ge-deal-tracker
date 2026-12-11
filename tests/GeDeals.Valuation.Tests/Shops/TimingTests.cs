using System.Text.Json;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// When prices move, the rules alone on made-up rows (docs/PLAN_0.13.md, sections 10.2 and 10.4). History begins on 4 Dec 2026, so the first full week
/// is that of 7 Dec. Holidays are those of import-rules.json.
/// </summary>
public class TimingTests
{
    private static readonly DateOnly Start = new(2026, 12, 4), FirstWeek = new(2026, 12, 7);
    private static readonly DateTimeOffset AsOf = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static IReadOnlyList<TimingPeriodDto> Holidays => Timing.PeriodsOf(ImportCatalog.Rules);

    /// <summary>Each full week from 7 Dec gets <paramref name="usual"/> starts on its Wednesday, and each day given gets <paramref name="extra"/> more.</summary>
    private static Dictionary<DateOnly, int> Starts(DateOnly until, int usual, int extra, params DateOnly[] extraOn)
    {
        var starts = new Dictionary<DateOnly, int>();
        for (var week = FirstWeek; week.AddDays(6) <= until; week = week.AddDays(7))
            starts[week.AddDays(2)] = usual;
        foreach (var day in extraOn)
            starts[day] = starts.GetValueOrDefault(day) + extra;
        return starts;
    }

    private static TimingDto Build(DateOnly today, Dictionary<DateOnly, int>? starts = null, IReadOnlyDictionary<DateOnly, decimal?>? seen = null, IReadOnlyList<IndexLink>? index = null) =>
        Timing.Build(new TimingRows(today, Start, starts ?? [], seen ?? new Dictionary<DateOnly, decimal?>(), index ?? [], Holidays), AsOf, "phones", "Phones", null);

    /// <summary>The days before the three periods of the first months of 2027: New Year (1 Jan), March (3 Mar) and 9 Apr.</summary>
    private static readonly DateOnly[] WeekBefore = [D(2026, 12, 28), D(2027, 2, 28), D(2027, 4, 5)];

    [Fact]
    public void Holidays_less_than_14_days_apart_are_one_period()
    {
        var periods = Holidays.Where(p => p.First.Year == 2027).ToList();
        Assert.Equal((D(2027, 1, 1), D(2027, 1, 19)), (periods[0].First, periods[0].Last));
        Assert.Equal(["New Year", "Christmas", "Epiphany"], periods[0].Names);
        Assert.Equal((D(2027, 3, 3), D(2027, 3, 8)), (periods[1].First, periods[1].Last));
        // 9 Apr and 30 Apr are 21 days apart: two periods. 30 Apr to 26 May follow each other by less than 14 days: one.
        Assert.Equal((D(2027, 4, 9), D(2027, 4, 9)), (periods[2].First, periods[2].Last));
        Assert.Equal((D(2027, 4, 30), D(2027, 5, 26)), (periods[3].First, periods[3].Last));
        Assert.Contains("Easter", periods[3].Names);
        // Windows never overlap: one season is never counted twice.
        var all = Holidays.OrderBy(p => p.First).ToList();
        for (var i = 1; i < all.Count; i++)
            Assert.True(all[i - 1].Last.AddDays(Timing.WindowDays) < all[i].First.AddDays(-Timing.WindowDays));
    }

    [Fact]
    public void Periods_join_in_a_chain()
    {
        var names = new Dictionary<string, string> { ["01-01"] = "A", ["01-10"] = "B", ["01-20"] = "C" };
        var periods = Timing.Periods([D(2027, 1, 1), D(2027, 1, 10), D(2027, 1, 20), D(2027, 2, 3), D(2027, 2, 17)], names, "Other");
        Assert.Equal(3, periods.Count);
        Assert.Equal((D(2027, 1, 1), D(2027, 1, 20)), (periods[0].First, periods[0].Last));
        Assert.Equal(["A", "B", "C"], periods[0].Names);
        Assert.Equal(["Other"], periods[1].Names); // 3 Feb is 14 days after 20 Jan: not less, a period of its own
    }

    [Fact]
    public void More_offers_before_three_holiday_periods_is_said()
    {
        var today = D(2027, 6, 7); // 26 full weeks from 7 Dec
        var x = Build(today, Starts(today, 20, 20, WeekBefore));
        Assert.Equal(26, x.OfferWeeks.Count);
        Assert.NotNull(x.Holidays);
        // 30 Apr to 26 May has its window in the history too, with the usual week before it: 3 of 4 is still "more often".
        Assert.Equal((4, 3, 20m, 2.0m, true), (x.Holidays!.Periods, x.Holidays.More, x.Holidays.UsualWeek, x.Holidays.Times, x.Holidays.Met));
        Assert.Equal((40, 2.0m, true), (x.Holidays.Seen[0].WeekBefore, x.Holidays.Seen[0].Times, x.Holidays.Seen[0].More));
        Assert.Equal((20, 1.0m, false), (x.Holidays.Seen[3].WeekBefore, x.Holidays.Seen[3].Times, x.Holidays.Seen[3].More));
        Assert.Null(x.TooEarlyFrom.Holidays);
        Assert.Equal(4, x.HolidaysSeen);
    }

    [Fact]
    public void A_small_rise_before_holidays_is_no_clear_change()
    {
        var today = D(2027, 4, 20);
        var x = Build(today, Starts(today, 20, 5, WeekBefore));
        Assert.Equal((3, 0, 1.25m, false), (x.Holidays!.Periods, x.Holidays.More, x.Holidays.Times, x.Holidays.Met));
    }

    [Fact]
    public void Two_whole_windows_wait_for_the_day_after_the_third_ends()
    {
        var today = D(2027, 4, 11); // history up to 10 Apr: the window of 9 Apr ends on 16 Apr
        var x = Build(today, Starts(today, 20, 20, WeekBefore));
        Assert.Equal(2, x.HolidaysSeen);
        Assert.Null(x.Holidays);
        Assert.Equal(D(2027, 4, 17), x.TooEarlyFrom.Holidays);
    }

    [Fact]
    public void Only_the_January_holidays_are_one_of_three()
    {
        var today = D(2027, 2, 2); // history up to 1 Feb
        var x = Build(today, Starts(today, 20, 20, WeekBefore));
        Assert.Equal((1, 3), (x.HolidaysSeen, x.HolidaysNeeded));
        Assert.Equal(D(2027, 4, 17), x.TooEarlyFrom.Holidays);
    }

    [Fact]
    public void A_period_with_few_starts_in_its_window_is_not_seen()
    {
        var today = D(2027, 2, 2);
        var x = Build(today, Starts(today, 3, 0));
        Assert.Equal(0, x.HolidaysSeen); // 4 Wednesdays of 3 in the New Year window: 12, fewer than 20
    }

    [Fact]
    public void A_kind_too_small_to_fill_a_window_names_no_day()
    {
        // 2 starts a week: no window of the year, the longest 41 days, can reach 20 starts. A day the rule never reaches is not shown.
        var x = Build(D(2027, 2, 2), Starts(D(2027, 2, 2), 2, 0));
        Assert.Equal(0, x.HolidaysSeen);
        Assert.Null(x.Holidays);
        Assert.Null(x.TooEarlyFrom.Holidays);
    }

    [Fact]
    public void A_middling_kind_waits_only_for_windows_it_can_fill()
    {
        // 5 starts a week: 30 Apr to 26 May (41 days, about 29 starts) can be seen; 3 to 8 Mar (20 days, about 14) and 9 Apr (15 days, about 11) cannot.
        var x = Build(D(2027, 2, 2), Starts(D(2027, 2, 2), 5, 0));
        Assert.Equal(1, x.HolidaysSeen); // New Year: 4 Wednesdays in its window, 20 starts
        var after = Holidays.Where(p => p.First > D(2027, 5, 26) && (Timing.WindowTo(p).DayNumber - Timing.WindowFrom(p).DayNumber + 1) * 5m / 7 >= Timing.FewestWindowStarts).First();
        Assert.Equal(Timing.WindowTo(after).AddDays(1), x.TooEarlyFrom.Holidays);
    }

    [Fact]
    public void Lately_needs_8_weeks_with_a_link()
    {
        // 7 Dec is the first week, written without a link; 7 weeks with a link from 14 Dec to 25 Jan.
        var links = new decimal?[] { 1.01m, 0.98m, 0.99m, 1.00m, 0.97m, 1.02m, 0.99m, 0.995m };
        List<IndexLink> seven = [new(FirstWeek, null), .. links.Take(7).Select((l, i) => new IndexLink(FirstWeek.AddDays(7 * (i + 1)), l))];
        var early = Build(D(2027, 2, 2), index: seven);
        Assert.Null(early.Lately);
        Assert.Equal((7, 8), (early.Weeks, early.WeeksNeeded));
        Assert.Equal(D(2027, 2, 8), early.TooEarlyFrom.Lately); // the 8th week is that of 1 Feb; the Monday after it

        List<IndexLink> eight = [.. seven, new(FirstWeek.AddDays(56), links[7])];
        var x = Build(D(2027, 2, 9), index: eight);
        Assert.NotNull(x.Lately);
        Assert.Null(x.TooEarlyFrom.Lately);
        Assert.Equal((8, 5, 2), (x.Lately!.Weeks, x.Lately.Down, x.Lately.Up));
        Assert.Equal(100m, x.Lately.From);
        Assert.Equal(Math.Round(100 * links.Aggregate(1m, (a, l) => a * l!.Value), 1), x.Lately.To);
    }

    [Fact]
    public void Before_any_week_the_days_follow_the_history()
    {
        var x = Build(D(2026, 12, 11));
        Assert.Empty(x.OfferWeeks);
        Assert.Equal(0, x.Weeks);
        Assert.Equal(D(2027, 1, 4), x.TooEarlyFrom.Offers); // 4 full weeks from 7 Dec
        Assert.Equal(D(2027, 2, 8), x.TooEarlyFrom.Lately);
        Assert.Equal(D(2027, 3, 1), x.TooEarlyFrom.Months); // December, January and February
        Assert.Equal(D(2027, 4, 17), x.TooEarlyFrom.Holidays);
        Assert.Equal((0, 0), (x.HolidaysSeen, x.MonthsSeen));
    }

    [Fact]
    public void Once_the_listed_holidays_run_out_holidays_wait_without_a_day()
    {
        // import-rules.json lists holidays up to 2028; with fewer periods left than needed there is no day to give.
        Assert.DoesNotContain(Holidays, p => Timing.WindowTo(p) >= D(2029, 1, 10));
        var x = Build(D(2029, 1, 10));
        Assert.Null(x.Holidays);
        Assert.Null(x.TooEarlyFrom.Holidays);
        Assert.Equal(0, x.HolidaysSeen);
    }

    [Fact]
    public void Month_to_month_needs_3_months_with_enough_weeks()
    {
        List<IndexLink> index = [new(FirstWeek, null)];
        for (var week = FirstWeek.AddDays(7); week <= D(2027, 2, 22); week = week.AddDays(7))
            index.Add(new(week, week.Month == 1 ? 0.99m : 1.00m));
        var early = Build(D(2027, 2, 24), index: [.. index.Where(w => w.Week <= D(2027, 2, 15))]); // February has not ended
        Assert.Null(early.Months);
        Assert.Equal(2, early.MonthsSeen);
        Assert.Equal(D(2027, 3, 1), early.TooEarlyFrom.Months);

        var x = Build(D(2027, 3, 2), index: index);
        Assert.Equal(3, x.MonthsSeen);
        Assert.Equal([(2026, 12, 0m, 3), (2027, 1, -3.9m, 4), (2027, 2, 0m, 4)], x.Months!.Select(m => (m.Year, m.Month, m.ChangePct, m.Weeks)));
    }

    [Fact]
    public void A_week_with_few_goods_seen_is_a_gap_not_a_zero()
    {
        var today = D(2027, 1, 5);
        var seen = new Dictionary<DateOnly, decimal?> { [FirstWeek] = 0.9m, [FirstWeek.AddDays(7)] = 0.3m, [FirstWeek.AddDays(14)] = null };
        var x = Build(today, Starts(today, 20, 0), seen);
        Assert.Equal(4, x.OfferWeeks.Count);
        Assert.Equal((false, 0.9m), (x.OfferWeeks[0].Gap, x.OfferWeeks[0].SeenShare));
        Assert.Equal((true, 0.3m), (x.OfferWeeks[1].Gap, x.OfferWeeks[1].SeenShare));
        Assert.False(x.OfferWeeks[2].Gap); // nobody can tell: not called a gap
        // Only 3 weeks that are not gaps: the chart waits one more week.
        Assert.Equal(D(2027, 1, 11), x.TooEarlyFrom.Offers);
    }

    [Fact]
    public void A_holiday_window_with_a_gap_week_is_not_seen()
    {
        var today = D(2027, 2, 2);
        var x = Build(today, Starts(today, 20, 20, WeekBefore), new Dictionary<DateOnly, decimal?> { [D(2027, 1, 11)] = 0.2m });
        Assert.Equal(0, x.HolidaysSeen);
    }

    [Fact]
    public void Weeks_are_the_last_26_and_name_their_holiday_period()
    {
        var today = D(2027, 8, 5);
        var x = Build(today, Starts(today, 20, 0));
        Assert.Equal(26, x.OfferWeeks.Count);
        Assert.Equal(KindWeek(today), x.OfferWeeks[^1].Week);
        Assert.Equal(D(2027, 4, 30), x.OfferWeeks.Single(w => w.Week == D(2027, 5, 10)).Holiday);
        Assert.Contains(x.Periods, p => p.First == D(2027, 4, 30));
        Assert.Equal(D(2027, 2, 1), x.OfferWeeks[0].Week);
        Assert.DoesNotContain(x.Periods, p => p.First == D(2027, 1, 1)); // before the weeks shown
        Assert.Equal(60, x.RecentStarts); // the Wednesdays 14, 21 and 28 Jul in the 28 days before
    }

    private static DateOnly KindWeek(DateOnly today) => GeDeals.Core.Shops.KindIndex.LastEnded(today);

    [Fact]
    public void No_answer_holds_a_number_of_Geostat()
    {
        var json = JsonSerializer.Serialize(Build(D(2027, 6, 7), Starts(D(2027, 6, 7), 20, 20, WeekBefore)), JsonDefaults.Api);
        Assert.DoesNotContain("geostat", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("levels", json, StringComparison.OrdinalIgnoreCase);
    }
}
