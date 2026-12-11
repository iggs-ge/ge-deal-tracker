using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// Goods that disappear, the rules alone (docs/PLAN_0.13.md, sections 5.2 and 5.6). A made-up site "s" whose first round ended on 12 Dec; its list "a" is
/// read every 3 days, "c" every 6 days. Never "sold": a disappearance is only a disappearance.
/// </summary>
public class GoneCountTests
{
    private static readonly DateOnly Dec12 = new(2026, 12, 12), Dec13 = new(2026, 12, 13);
    private static DateOnly D(int month, int day) => new(month == 1 ? 2027 : 2026, month, day);

    private static GoneFacts Facts(int every = 3, string list = "a")
    {
        var facts = new GoneFacts();
        facts.ListStart[("s", list)] = Dec12;
        facts.Rounds[("s", list)] = [.. Enumerable.Range(0, 40).Select(i => new ListRound { SourceCode = "s", ListKey = list, RoundDoneOn = Dec12.AddDays(i * every), LiveItems = 10 })];
        return facts;
    }

    private static GoneItem Item(long id, DateOnly first, string shop = "x", string source = "s", string? list = "a") => new(id, id, "phones", shop, source, list, first);

    private static GoneEvent Event(long id, DateOnly first, DateOnly last, DateOnly gone, DateOnly? back = null, string? why = null) => new(id, first, last, gone, back, why);

    [Fact]
    public void A_good_we_saw_appear_and_go_soon_after_a_round_is_a_clean_case_of_its_days()
    {
        var judged = GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], Facts(), 14, D(1, 13));
        Assert.Equal(new GoneJudged(null, true, true, 2, 0), judged);
    }

    [Fact]
    public void What_was_on_sale_before_the_first_round_or_comes_through_an_aggregator_is_left_out()
    {
        Assert.Equal(GoneReason.StartedBefore, GoneCount.Judge(Item(1, D(12, 4)), [Event(1, D(12, 4), D(12, 14), D(12, 15))], Facts(), 14, D(1, 13)).LeftOut);
        var facts = Facts();
        facts.ListStart[(SourceCodes.Pricechek, "a")] = Dec12;
        Assert.Equal(GoneReason.Aggregator, GoneCount.Judge(Item(1, Dec13, source: SourceCodes.Pricechek), [], facts, 14, D(1, 13)).LeftOut);
        Assert.Equal(GoneReason.StartedBefore, GoneCount.Judge(Item(1, Dec13, source: "t"), [], facts, 14, D(1, 13)).LeftOut); // its site has no round yet
        // First seen on the day of the first round: that round was our first whole look, so it was on sale already.
        Assert.Equal(GoneReason.StartedBefore, GoneCount.Judge(Item(1, Dec12), [], Facts(), 14, D(1, 13)).LeftOut);
    }

    [Fact]
    public void A_list_found_later_starts_on_its_own_first_round_and_leaves_the_other_lists_as_they_were()
    {
        var facts = Facts();
        facts.ListStart[("s", "b")] = D(12, 20);
        facts.Rounds[("s", "b")] = [.. Enumerable.Range(0, 20).Select(i => new ListRound { SourceCode = "s", ListKey = "b", RoundDoneOn = D(12, 20).AddDays(i * 3), LiveItems = 10 })];
        Assert.Equal(new GoneJudged(null, true, true, 2, 0), GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], facts, 14, D(1, 13)));
        Assert.Equal(GoneReason.StartedBefore, GoneCount.Judge(Item(2, D(12, 20), list: "b"), [], facts, 14, D(1, 20)).LeftOut);
        Assert.Null(GoneCount.Judge(Item(3, D(12, 21), list: "b"), [], facts, 14, D(1, 20)).LeftOut);
    }

    [Fact]
    public void A_reason_kept_when_it_was_written_leaves_the_case_out()
    {
        Assert.Equal(GoneReason.RareReads, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 10), D(12, 15), why: GoneWhy.RareReads)], Facts(), 14, D(1, 13)).LeftOut);
        Assert.Equal(GoneReason.RotatingList, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15), why: GoneWhy.RotatingList)], Facts(), 14, D(1, 13)).LeftOut);
    }

    [Fact]
    public void Seen_again_within_14_days_it_came_back_and_stays_in_the_cohort_as_on_sale_later_it_counts()
    {
        var back = GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15), back: D(12, 20))], Facts(), 14, D(1, 13));
        Assert.Equal(new GoneJudged(null, true, false, null, 1), back);
        var late = GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15), back: D(1, 1))], Facts(), 14, D(1, 13));
        Assert.Equal(new GoneJudged(null, true, true, 2, 0), late);
        // Until 14 days have passed it waits.
        Assert.Equal(GoneReason.Waiting, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], Facts(), 14, D(12, 20)).LeftOut);
    }

    [Fact]
    public void Trouble_of_the_site_or_the_list_in_its_time_leaves_it_out()
    {
        var facts = Facts();
        facts.FailedDays["s"] = [D(12, 14)];
        Assert.Equal(GoneReason.SiteTrouble, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], facts, 14, D(1, 13)).LeftOut);
        // A failed day after the case is no trouble of it.
        facts.FailedDays["s"] = [D(12, 16)];
        Assert.Null(GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], facts, 14, D(1, 13)).LeftOut);
        facts.ListTroubleSince[("s", "a")] = D(12, 15);
        Assert.Equal(GoneReason.SiteTrouble, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 15))], facts, 14, D(1, 13)).LeftOut);
        facts.ListTroubleSince.Clear();
        facts.TroubleSince["s"] = D(12, 20);
        Assert.Equal(GoneReason.SiteTrouble, GoneCount.Judge(Item(2, Dec13), [], facts, 14, D(1, 13)).LeftOut);
    }

    [Fact]
    public void A_good_that_goes_on_the_last_day_of_the_window_waits_until_it_can_be_noticed_and_back()
    {
        var events = new[] { Event(1, Dec13, D(12, 26), D(12, 29)) };
        // 10 Jan: in no cohort, and not counted as still on sale: it waits to see if it comes back.
        Assert.Equal(new GoneJudged(GoneReason.Waiting, false, false, null, 0), GoneCount.Judge(Item(1, Dec13), events, Facts(), 14, D(1, 10)));
        Assert.Equal(D(1, 13), GoneCount.JudgedFrom(Dec13, 14));
        Assert.Equal(new GoneJudged(null, true, true, 14, 0), GoneCount.Judge(Item(1, Dec13), events, Facts(), 14, D(1, 13)));
    }

    private static GoneCount.Group Group(int items, int gone, int window, DateOnly today, int shops = 3, DateOnly? first = null, int days = 5)
    {
        var start = first ?? Dec13;
        var judged = Enumerable.Range(1, items).Select(i =>
        {
            var item = Item(i, start, shop: $"shop{i % shops}");
            GoneEvent[] events = i <= gone ? [Event(i, start, start.AddDays(days - 1), start.AddDays(days))] : [];
            return (item, GoneCount.Judge(item, events, Facts(), window, today));
        });
        return GoneCount.Sum(judged);
    }

    [Fact]
    public void Half_of_20_cases_of_3_shops_within_14_days_goes_fast_19_are_not_enough_and_before_the_day_it_is_too_early()
    {
        var on = D(1, 13);
        var fast = Group(20, 10, 14, on);
        Assert.Equal((20, 10, 3), (fast.Cohort, fast.Within, fast.Shops));
        Assert.Equal((GoneVerdict.Fast, (DateOnly?)null), GoneCount.Verdict(fast, Group(20, 10, 30, on), 20, 3));
        Assert.Equal(GoneVerdict.NotEnough, GoneCount.Verdict(Group(19, 10, 14, on), Group(19, 10, 30, on), 20, 3).Verdict);
        Assert.Equal(GoneVerdict.NotEnough, GoneCount.Verdict(Group(20, 10, 14, on, shops: 2), Group(20, 10, 30, on, shops: 2), 20, 3).Verdict);
        Assert.Equal((GoneVerdict.TooEarly, (DateOnly?)D(1, 13)), GoneCount.Verdict(Group(20, 0, 14, D(12, 20)), Group(20, 0, 30, D(12, 20)), 20, 3));
        Assert.Equal(5m, GoneCount.Median(fast.Days));
    }

    [Fact]
    public void Ten_percent_within_30_days_goes_slow_fifteen_is_in_between()
    {
        var on = D(1, 29);
        Assert.Equal(GoneVerdict.Slow, GoneCount.Verdict(Group(20, 2, 14, on), Group(20, 2, 30, on), 20, 3).Verdict);
        Assert.Equal(GoneVerdict.Between, GoneCount.Verdict(Group(20, 3, 14, on), Group(20, 3, 30, on), 20, 3).Verdict);
        // Before 30 days can be judged, few that went within 14 days could still be slow: it says when.
        var early = D(1, 13);
        Assert.Equal((GoneVerdict.TooEarly, (DateOnly?)D(1, 29)), GoneCount.Verdict(Group(20, 2, 14, early), Group(20, 2, 30, early), 20, 3));
        Assert.Equal(GoneVerdict.Between, GoneCount.Verdict(Group(20, 3, 14, early), Group(20, 3, 30, early), 20, 3).Verdict);
        // Some 30-day cases, but too few: their day has passed, so it is not enough cases, not a past day to wait for.
        var late = new DateOnly(2027, 2, 20);
        Assert.Equal((GoneVerdict.NotEnough, (DateOnly?)null), GoneCount.Verdict(Group(25, 2, 14, late), Group(10, 1, 30, late), 20, 3));
    }

    [Fact]
    public void A_list_read_every_6_days_gives_no_case_at_all_so_never_a_false_slow()
    {
        var facts = Facts(every: 6, list: "c");
        var judged = Enumerable.Range(1, 20).Select(i =>
        {
            var item = Item(i, Dec13, shop: $"shop{i % 3}", list: "c");
            GoneEvent[] events = i <= 10 ? [Event(i, Dec13, D(12, 17), D(12, 18))] : [];
            return (item, GoneCount.Judge(item, events, facts, 14, D(1, 29)));
        }).ToList();
        Assert.All(judged, x => Assert.Equal(GoneReason.RareReads, x.Item2.LeftOut));
        var group = GoneCount.Sum(judged);
        Assert.Equal((GoneVerdict.NotEnough, 0), (GoneCount.Verdict(group, group, 20, 3).Verdict, group.Cohort));
    }

    [Fact]
    public void A_site_that_cannot_tell_what_is_gone_gives_no_case_so_never_a_false_slow()
    {
        // One list of the site is cut, so the reader never marks any of its goods gone: 20 goods that look unsold must not make it slow.
        var facts = Facts();
        facts.CannotTell.Add("s");
        var judged = Enumerable.Range(1, 20).Select(i => Item(i, Dec13, shop: $"shop{i % 3}")).Select(item => (item, GoneCount.Judge(item, [], facts, 30, D(1, 29)))).ToList();
        Assert.All(judged, x => Assert.Equal(GoneReason.CannotTell, x.Item2.LeftOut));
        var group = GoneCount.Sum(judged);
        Assert.Equal((GoneVerdict.NotEnough, 0), (GoneCount.Verdict(group, group, 20, 3).Verdict, group.Cohort));
    }

    [Fact]
    public void A_good_that_no_list_shows_any_more_cannot_tell_when_it_goes_and_was_not_on_sale_before_we_began()
    {
        var judged = GoneCount.Judge(Item(1, Dec13, list: null), [Event(1, Dec13, D(12, 14), D(12, 15), back: D(12, 16))], Facts(), 14, D(1, 13));
        Assert.Equal(GoneReason.CannotTell, judged.LeftOut);
    }

    [Fact]
    public void One_gap_of_5_days_between_first_seen_and_gone_leaves_that_item_out_of_count_and_cohort()
    {
        var facts = Facts();
        facts.Rounds[("s", "a")].RemoveAll(r => r.RoundDoneOn == D(12, 15));
        Assert.Equal(GoneReason.RareReads, GoneCount.Judge(Item(1, Dec13), [Event(1, Dec13, D(12, 14), D(12, 18))], facts, 14, D(1, 13)).LeftOut);
        Assert.Equal(GoneReason.RareReads, GoneCount.Judge(Item(2, Dec13), [], facts, 14, D(1, 13)).LeftOut);
        Assert.True(GoneCount.ReadOften(Facts().Rounds[("s", "a")], Dec13, D(12, 30)));
    }

    [Fact]
    public void A_list_rotates_when_over_30_percent_of_30_or_more_go_and_a_third_come_back()
    {
        Assert.True(Disappearances.Rotates(40, 13, 5));
        Assert.False(Disappearances.Rotates(40, 13, 1));
        Assert.False(Disappearances.Rotates(40, 12, 12));
        Assert.False(Disappearances.Rotates(10, 4, 2));
        ListRound Round(int day, bool rotating) => new() { SourceCode = "s", ListKey = "a", RoundDoneOn = Dec12.AddDays(day), Rotating = rotating };
        Assert.False(Disappearances.IsFlagged([Round(0, true), Round(3, false), Round(6, false)], D(12, 20)));
        Assert.True(Disappearances.IsFlagged([Round(0, true), Round(3, false), Round(6, true)], D(12, 20)));
        // Flagged for 60 days after the second rotating round.
        Assert.True(Disappearances.IsFlagged([Round(0, true), Round(3, true)], Dec12.AddDays(62)));
        Assert.False(Disappearances.IsFlagged([Round(0, true), Round(3, true)], Dec12.AddDays(63)));
    }
}
