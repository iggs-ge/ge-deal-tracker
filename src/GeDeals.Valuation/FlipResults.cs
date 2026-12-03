using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;

namespace GeDeals.Valuation;

/// <summary>Results of "My flips". Called by the flip endpoints of the host.</summary>
public static class FlipResults
{
    /// <summary>Fewer sold flips say nothing about the usual discount.</summary>
    private const int MinFlipsForNegotiation = 3;

    public static FlipDto ToDto(Flip x, DateOnly today)
    {
        var costs = x.ActualCosts.Sum(c => c.AmountGel);
        var invested = x.BuyPriceGel + costs;
        var profit = x.SellPriceGel - invested;
        return new FlipDto(
            x.Id, x.ListingId, x.Title, x.Category, x.BuyPriceGel, x.BoughtAt, x.BoughtWhere, x.ActualCosts, costs,
            x.SellPriceGel, x.SoldAt, x.SoldWhere, x.Notes,
            x.MarketPriceAtBuyGel, x.ExpectedResaleGel, x.ExpectedProfitGel,
            profit, profit is not null && invested > 0 ? MarketMath.Round(100 * profit.Value / invested) : null,
            (x.SoldAt ?? today).DayNumber - x.BoughtAt.DayNumber);
    }

    /// <summary>All flips, newest purchase first, with the summary.</summary>
    public static FlipsDto ToDto(IEnumerable<Flip> flips, DateOnly today)
    {
        var items = flips.OrderByDescending(x => x.BoughtAt).ThenByDescending(x => x.Id).Select(x => ToDto(x, today)).ToList();
        var sold = items.Where(x => x.RealProfitGel is not null).ToList();
        var open = items.Where(x => x.RealProfitGel is null).ToList();
        return new FlipsDto(items, new FlipSummaryDto(
            open.Count, sold.Count,
            open.Sum(x => x.BuyPriceGel + x.TotalCostsGel),
            sold.Sum(x => x.RealProfitGel!.Value),
            sold.Count == 0 ? null : MarketMath.Round(sold.Average(x => (decimal)x.DaysHeld), 1),
            [.. sold.Where(x => x.ExpectedProfitGel is not null).GroupBy(x => x.Category).OrderBy(g => g.Key).Select(Accuracy)]));
    }

    private static FlipAccuracyDto Accuracy(IGrouping<string, FlipDto> flips)
    {
        var discounts = flips.Where(x => x.MarketPriceAtBuyGel > 0)
            .Select(x => 100 * (1 - x.SellPriceGel!.Value / x.MarketPriceAtBuyGel!.Value)).Order().ToList();
        return new FlipAccuracyDto(
            flips.Key, flips.Count(), flips.Sum(x => x.ExpectedProfitGel!.Value), flips.Sum(x => x.RealProfitGel!.Value),
            discounts.Count < MinFlipsForNegotiation ? null : MarketMath.Round(MarketMath.Median(discounts)));
    }
}
