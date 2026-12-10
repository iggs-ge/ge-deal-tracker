using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>The points of a tracked line keep the days nobody looked as a gap (docs/PLAN_0.12.md, section 4.2).</summary>
public class TrackHistoryTests
{
    private static readonly DateOnly Dec1 = new(2026, 12, 1);

    private static ShopItem Item(long id = 1) => new() { Id = id, ShopCode = "dressup", ReadOn = "dressup", ExternalId = $"x{id}", Title = "Puma Jacket 849", KindCode = "jackets", Price = 90 };

    private static ShopPrice Period(DateOnly first, DateOnly last, decimal price, long item = 1) => new()
    {
        ItemId = item, Price = price, FirstSeenAt = TbilisiTime.StartOfDayUtc(first).AddHours(10), LastSeenAt = TbilisiTime.StartOfDayUtc(last).AddHours(10),
        LookDays = last.DayNumber - first.DayNumber + 1, GapDays = 1,
    };

    private static TrackHistory Of(params ShopPrice[] periods)
    {
        var items = periods.Select(p => p.ItemId).Distinct().Select(Item).ToList();
        var row = new ShopRow(new ShopProduct { Id = 1, KindCode = "jackets" }, items, items, Dec1.AddDays(30));
        return TrackHistory.Of(new ShopTarget { ProductId = 1, CreatedAt = TbilisiTime.StartOfDayUtc(Dec1) }, row, periods, known: true);
    }

    [Fact]
    public void A_gap_between_looks_is_kept_with_the_last_day_before_it()
    {
        var history = Of(Period(Dec1, Dec1.AddDays(4), 100), Period(Dec1.AddDays(19), Dec1.AddDays(21), 90));

        Assert.Equal(
            [new(Dec1, 100), new(Dec1.AddDays(4), 100), new(Dec1.AddDays(19), 90, AfterGap: true), new(Dec1.AddDays(21), 90)],
            history.Points);
        Assert.Equal((90m, 100m), (history.Lowest!.Price, history.Highest!.Price));
    }

    [Fact]
    public void The_same_price_after_a_gap_starts_again()
    {
        var history = Of(Period(Dec1, Dec1.AddDays(2), 100), Period(Dec1.AddDays(10), Dec1.AddDays(11), 100));

        Assert.Equal([new(Dec1, 100), new(Dec1.AddDays(2), 100), new(Dec1.AddDays(10), 100, AfterGap: true), new(Dec1.AddDays(11), 100)], history.Points);
    }

    [Fact]
    public void Days_next_to_each_other_have_no_gap()
    {
        var history = Of(Period(Dec1, Dec1.AddDays(2), 100), Period(Dec1.AddDays(3), Dec1.AddDays(5), 90));

        Assert.Equal([new(Dec1, 100), new(Dec1.AddDays(3), 90), new(Dec1.AddDays(5), 90)], history.Points);
        Assert.DoesNotContain(history.Points, p => p.AfterGap);
    }

    [Fact]
    public void A_price_seen_on_one_day_between_gaps_is_one_point()
    {
        var history = Of(Period(Dec1, Dec1, 100), Period(Dec1.AddDays(5), Dec1.AddDays(5), 80), Period(Dec1.AddDays(9), Dec1.AddDays(9), 70));

        Assert.Equal([new(Dec1, 100), new(Dec1.AddDays(5), 80, AfterGap: true), new(Dec1.AddDays(9), 70, AfterGap: true)], history.Points);
    }
}
