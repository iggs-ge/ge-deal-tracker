using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>Results of "My flips". Called by the flip endpoints of the host.</summary>
public static class FlipResults
{
    /// <summary>Fewer sold flips say nothing about the usual discount.</summary>
    private const int MinFlipsForNegotiation = 3;
    /// <summary>Fewer say nothing about a reason to buy.</summary>
    private const int MinFlipsForReason = 5;

    /// <summary>Rows without single sales were sold at once, as before version 0.8.</summary>
    private static IReadOnlyList<FlipSale> SalesOf(Flip x) =>
        x.Sales.Count > 0 || x.SellPriceGel is null ? x.Sales : [new(x.SoldAt ?? x.BoughtAt, x.Pieces, x.SellPriceGel.Value, x.SoldWhere)];

    public static int PiecesLeft(Flip x) => x.Pieces - SalesOf(x).Sum(s => s.Pieces);

    internal static decimal TiedUp(Flip x) => x.BuyPriceGel + x.ActualCosts.Sum(c => c.AmountGel);

    /// <param name="shopNow">Of its product.</param>
    /// <param name="secondHand">Of its product.</param>
    public static FlipDto ToDto(Flip x, DateOnly today, ShopNowDto? shopNow = null, SecondHandDto? secondHand = null, FlipHoldDto? hold = null)
    {
        var (costs, invested, sales) = (x.ActualCosts.Sum(c => c.AmountGel), TiedUp(x), SalesOf(x));
        var sold = sales.Sum(s => s.Pieces);
        decimal? profit = sold == 0 ? null : ResaleMath.Result(sales.Sum(s => s.AmountGel), sold, x.Pieces, invested, x.SellingFeePct);
        var breakEven = ResaleMath.BreakEven(x.Pieces, invested, x.SellingFeePct);
        var ask = Shops.SecondHandPrices.Ask(secondHand, x.Pieces, x.Pieces - sold, invested, x.SellingFeePct);
        return new FlipDto(
            x.Id, x.ListingId, x.Title, x.Category, x.BuyPriceGel, x.BoughtAt, x.BoughtWhere, x.ActualCosts, costs,
            x.SellPriceGel, x.SoldAt, x.SoldWhere, x.Notes,
            x.MarketPriceAtBuyGel, x.ExpectedResaleGel, x.ExpectedProfitGel,
            profit, profit is not null && invested > 0 ? MarketMath.Round(100 * profit.Value / (invested * sold / x.Pieces)) : null,
            x.Planned ? 0 : (sold == x.Pieces ? x.SoldAt ?? today : today).DayNumber - x.BoughtAt.DayNumber,
            x.ShopProductId, x.Pieces, x.Pieces - sold, x.Planned, x.HopedPriceGel, x.SellBy, x.SellingFeePct, x.Sales, x.Evidence, breakEven, shopNow, shopNow?.Price < breakEven,
            secondHand, ask?.Ask, ask?.AskLeftOver, ask?.CarefulLeftOver, hold);
    }

    /// <summary>All flips, newest purchase first, with the summary. Plans are in no number of it.</summary>
    public static FlipsDto ToDto(IReadOnlyCollection<Flip> flips, DateOnly today, IReadOnlyDictionary<long, ShopNowDto>? shopsNow = null, IReadOnlyDictionary<long, SecondHandDto>? secondHands = null,
        IReadOnlyDictionary<int, FlipHoldDto>? holds = null)
    {
        var items = flips.OrderByDescending(x => x.BoughtAt).ThenByDescending(x => x.Id).Select(x => ToDto(x, today, x.ShopProductId is { } id ? shopsNow?.GetValueOrDefault(id) : null, x.ShopProductId is { } p ? secondHands?.GetValueOrDefault(p) : null, holds?.GetValueOrDefault(x.Id))).ToList();
        var bought = items.FindAll(x => !x.Planned);
        var sold = bought.FindAll(x => x.PiecesLeft == 0);
        var open = bought.FindAll(x => x.PiecesLeft > 0);
        return new FlipsDto(items, new FlipSummaryDto(
            open.Count, sold.Count,
            MarketMath.Round(open.Sum(x => (x.BuyPriceGel + x.TotalCostsGel) * x.PiecesLeft / x.Pieces)),
            bought.Sum(x => x.RealProfitGel ?? 0),
            sold.Count == 0 ? null : MarketMath.Round(sold.Average(x => (decimal)x.DaysHeld), 1),
            [.. sold.Where(x => x.ExpectedProfitGel is not null).GroupBy(x => x.Category).OrderBy(g => g.Key).Select(Accuracy)],
            [.. sold.Where(x => x.Evidence is not null).GroupBy(x => x.Evidence!.Code).Where(g => g.Count() >= MinFlipsForReason).OrderBy(g => g.Key)
                .Select(g => new FlipReasonDto(g.Key, g.Count(), g.Count(x => x.RealProfitGel > 0)))]));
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
