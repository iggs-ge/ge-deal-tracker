using GeDeals.Core.Entities;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// How ideas turned out, the rules alone (docs/PLAN_0.13.md, sections 6.2 and 6.6). About asking prices: "held up" means the price gap was still there,
/// not that anyone earned it.
/// </summary>
public class IdeaJudgeTests
{
    private static readonly DateOnly Dec12 = new(2026, 12, 12), Dec19 = new(2026, 12, 19);

    [Theory]
    [InlineData(140, IdeaResults.Held)] // gap 40 of 50
    [InlineData(125, IdeaResults.Held)] // gap 25: exactly half
    [InlineData(120, IdeaResults.Shrank)] // gap 20
    [InlineData(100, IdeaResults.Gone)] // gap 0
    [InlineData(95, IdeaResults.Gone)]
    public void A_chance_holds_while_half_its_gap_is_left(decimal now, string result)
    {
        var judged = IdeaJudge.Gap(100, 150, now);
        Assert.Equal(result, judged.Result);
        Assert.Equal(now, judged.ReferenceNow);
        Assert.Equal(Math.Round((now / 150 - 1) * 100, 2), judged.ChangePct);
    }

    /// <summary>The compared-to shop asked no more than the price on the day it was written down: there was no gap to keep, so no later price can hold it.</summary>
    [Theory]
    [InlineData(95)]
    [InlineData(100)]
    public void A_chance_without_a_gap_then_is_unknown(decimal reference)
    {
        var judged = IdeaJudge.Gap(100, reference, 110);
        Assert.Equal((IdeaResults.Unknown, (decimal?)null, (decimal?)null), (judged.Result, judged.ReferenceNow, judged.ChangePct));
    }

    [Fact]
    public void A_chance_without_a_compared_to_price_now_is_unknown()
    {
        var judged = IdeaJudge.Gap(100, 150, null);
        Assert.Equal((IdeaResults.Unknown, (decimal?)null, (decimal?)null), (judged.Result, judged.ReferenceNow, judged.ChangePct));
    }

    [Theory]
    [InlineData(98, IdeaResults.Held)] // 2% lower
    [InlineData(97, IdeaResults.Held)] // exactly 3%
    [InlineData(96, IdeaResults.Gone)] // cheaper later
    [InlineData(105, IdeaResults.Held)]
    public void A_good_price_holds_while_nothing_went_more_than_3_percent_below_it(decimal lowest, string result)
    {
        var judged = IdeaJudge.Good(100, lowest);
        Assert.Equal((result, (decimal?)lowest), (judged.Result, judged.LowestNow));
    }

    [Fact]
    public void A_good_price_of_a_product_not_read_in_the_window_is_unknown() => Assert.Equal(IdeaResults.Unknown, IdeaJudge.Good(100, null).Result);

    [Theory]
    [InlineData(HoldAdvice.Hold, 195, IdeaResults.Held)]
    [InlineData(HoldAdvice.Hold, 194, IdeaResults.Held)] // exactly 3% lower
    [InlineData(HoldAdvice.Hold, 190, IdeaResults.Gone)]
    [InlineData(HoldAdvice.Hold, 230, IdeaResults.Held)]
    [InlineData(HoldAdvice.Sell, 205, IdeaResults.Held)]
    [InlineData(HoldAdvice.Sell, 210, IdeaResults.Gone)]
    [InlineData(HoldAdvice.Sell, 150, IdeaResults.Held)]
    public void Hold_or_sell_holds_while_the_cheapest_shop_did_not_go_the_other_way(string advice, decimal now, string result)
    {
        var judged = IdeaJudge.Hold(advice, 200, now);
        Assert.Equal((result, (decimal?)now), (judged.Result, judged.LowestNow));
        Assert.Equal(IdeaResults.Unknown, IdeaJudge.Hold(advice, 200, null).Result);
    }

    [Fact]
    public void A_niche_holds_while_it_is_shown_with_the_same_sign()
    {
        Assert.Equal(IdeaResults.Held, IdeaJudge.Niche("begin", "begin").Result);
        Assert.Equal(IdeaResults.Shrank, IdeaJudge.Niche("begin", "watch").Result);
        Assert.Equal(IdeaResults.Gone, IdeaJudge.Niche("begin", null).Result);
        Assert.Null(IdeaJudge.Niche("begin", "begin").ChangePct);
    }

    private static IdeaJudge.Case Case(string kind, DateOnly day, string? result = null, decimal? change = null) => new(kind, day, result, change);

    [Fact]
    public void A_kind_needs_10_judged_cases_for_a_share()
    {
        var nine = Enumerable.Range(0, 9).Select(_ => Case(IdeaKinds.Chance, Dec12, IdeaResults.Held, 1)).ToList();
        var kind = IdeaJudge.Kinds(nine, 7, Dec19).Single();
        Assert.Equal((IdeaKinds.Chance, 9, 9, 9, false), (kind.Kind, kind.Written, kind.Judged, kind.Held, kind.Enough));

        var ten = nine.Append(Case(IdeaKinds.Chance, Dec12, IdeaResults.Gone, -10)).ToList();
        kind = IdeaJudge.Kinds(ten, 7, Dec19).Single();
        Assert.Equal((10, 9, 1, true, (decimal?)1), (kind.Judged, kind.Held, kind.Gone, kind.Enough, kind.MedianChangePct));
    }

    /// <summary>Unknown means nothing was measured: such cases are counted as judged, but a share rests only on those with a price.</summary>
    [Fact]
    public void Unknown_cases_do_not_make_a_share()
    {
        var cases = Enumerable.Range(0, 9).Select(_ => Case(IdeaKinds.Chance, Dec12, IdeaResults.Held, 1))
            .Append(Case(IdeaKinds.Chance, Dec12, IdeaResults.Unknown)).ToList();
        var kind = IdeaJudge.Kinds(cases, 7, Dec19).Single();
        Assert.Equal((10, 1, false), (kind.Judged, kind.Unknown, kind.Enough));
    }

    [Fact]
    public void The_window_that_has_not_passed_names_its_day()
    {
        var cases = new[] { Case(IdeaKinds.Good, Dec12), Case(IdeaKinds.Good, Dec12.AddDays(1)) };
        Assert.Equal(Dec19, IdeaJudge.Kinds(cases, 7, Dec12).Single().TooEarlyFrom);
        Assert.Equal(new DateOnly(2027, 3, 12), IdeaJudge.Kinds(cases, 90, Dec12).Single().TooEarlyFrom);
        // Judged ones wait for nothing; an unknown is judged too.
        var judged = new[] { Case(IdeaKinds.Hold, Dec12, IdeaResults.Unknown) };
        var kind = IdeaJudge.Kinds(judged, 7, Dec19).Single();
        Assert.Equal((1, 1, (DateOnly?)null, (decimal?)null, 0), (kind.Judged, kind.Unknown, kind.TooEarlyFrom, kind.MedianChangePct, kind.MedianOf));
        // A look due on a day that has come but not done yet (before 07:00, or after the job failed): not before tomorrow.
        Assert.Equal(Dec19.AddDays(1), IdeaJudge.Kinds([Case(IdeaKinds.Good, Dec12.AddDays(-3))], 7, Dec19).Single().TooEarlyFrom);
    }

    [Fact]
    public void The_middle_change_names_how_many_cases_it_rests_on()
    {
        var cases = new[] { Case(IdeaKinds.Chance, Dec12, IdeaResults.Held, 4), Case(IdeaKinds.Chance, Dec12, IdeaResults.Gone, -2), Case(IdeaKinds.Chance, Dec12, IdeaResults.Unknown) };
        var kind = IdeaJudge.Kinds(cases, 7, Dec19).Single();
        Assert.Equal((3, (decimal?)1, 2), (kind.Judged, kind.MedianChangePct, kind.MedianOf));
    }

    /// <summary>The page counts in the database: cases of the same result and change come as one, with their count, and weigh as many.</summary>
    [Fact]
    public void Counted_cases_weigh_as_many_as_they_are()
    {
        var one = IdeaJudge.Kinds(
            [new(IdeaKinds.Chance, Dec12, IdeaResults.Held, 4, 3), new(IdeaKinds.Chance, Dec12, IdeaResults.Gone, -2, 2), new(IdeaKinds.Chance, Dec12.AddDays(-1), null, null, 4)], 7, Dec19).Single();
        Assert.Equal((9, 5, 3, 2, (decimal?)4, 5, (DateOnly?)Dec19.AddDays(1)), (one.Written, one.Judged, one.Held, one.Gone, one.MedianChangePct, one.MedianOf, one.TooEarlyFrom));
    }

    [Fact]
    public void Kinds_come_in_a_fixed_order_and_only_when_written()
    {
        var cases = new[] { Case(IdeaKinds.Hold, Dec12), Case(IdeaKinds.Chance, Dec12), Case(IdeaKinds.Good, Dec12) };
        Assert.Equal([IdeaKinds.Chance, IdeaKinds.Good, IdeaKinds.Hold], IdeaJudge.Kinds(cases, 7, Dec12).Select(k => k.Kind));
    }

    [Fact]
    public void The_cap_keeps_the_largest_gaps()
    {
        var finds = Enumerable.Range(1, 250).Select(i => (Id: (long)i, Gap: (decimal)i)).ToList();
        var kept = IdeaJudge.Largest(finds, x => x.Gap, IdeaJudge.MostGoodADay);
        Assert.Equal(200, kept.Count);
        Assert.Equal(51, kept.Min(x => x.Id));
    }
}
