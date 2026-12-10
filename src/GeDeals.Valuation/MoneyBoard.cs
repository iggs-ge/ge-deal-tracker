using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>
/// Dashboards, My money (docs/PLAN_0.12.md, section 10): worked out per request from the flips as My purchases shows them (<see cref="FlipResults"/>), so
/// its numbers are the numbers of that page. Few rows, no table of its own.
/// </summary>
public static class MoneyBoard
{
    /// <param name="flips">From <see cref="FlipResults.ToDto(IReadOnlyCollection{Core.Entities.Flip}, DateOnly, IReadOnlyDictionary{long, ShopNowDto}?, IReadOnlyDictionary{long, SecondHandDto}?, IReadOnlyDictionary{int, FlipHoldDto}?)"/>.</param>
    /// <param name="given">The money given to Spend my budget.</param>
    /// <param name="costsSet">Categories whose costs the owner saved (also "I have no costs").</param>
    /// <param name="days">30 or 90; null: all.</param>
    public static DashboardMoneyDto Of(FlipsDto flips, decimal given, ISet<string> costsSet, DateOnly today, int? days, DateTimeOffset at)
    {
        DateOnly? from = days is { } d ? today.AddDays(-d) : null;
        var bought = flips.Items.Where(x => !x.Planned).ToList();
        var plans = flips.Items.Where(x => x.Planned).ToList();
        var open = bought.FindAll(x => x.PiecesLeft > 0);
        var tiedUp = flips.Summary.InvestedOpenGel;

        var sold = bought.Select(x => (Flip: x, Sales: SalesOf(x).Where(s => from is null || s.Day >= from).ToList())).Where(x => x.Sales.Count > 0).ToList();
        var result = sold.Sum(x => ResultOf(x.Flip, x.Sales));
        // The total of each day is worked out from all sales up to it, so the last one is the result, not a sum of rounded parts.
        var points = new List<MoneyPointDto>();
        foreach (var day in sold.SelectMany(x => x.Sales).Select(s => s.Day).Distinct().Order())
        {
            var total = sold.Sum(x => x.Sales.Any(s => s.Day <= day) ? ResultOf(x.Flip, x.Sales.FindAll(s => s.Day <= day)) : 0);
            points.Add(new(day, total - (points.Count == 0 ? 0 : points[^1].Total), total));
        }

        var boughtNow = bought.FindAll(x => from is null || x.BoughtAt >= from);
        var hoped = open.FindAll(x => x.HopedPriceGel is not null);
        decimal? waiting = hoped.Count == 0 ? null
            : MarketMath.Round(hoped.Sum(x => x.HopedPriceGel!.Value * x.PiecesLeft * (1 - x.SellingFeePct / 100) - TiedUpLeft(x)));

        return new DashboardMoneyDto(
            days, from, given, tiedUp, open.Count, open.Sum(x => x.PiecesLeft), MarketMath.Round(plans.Sum(x => x.BuyPriceGel + x.TotalCostsGel)), plans.Count,
            given - tiedUp, result, sold.Sum(x => x.Sales.Sum(s => s.Pieces)),
            sold.TrueForAll(x => x.Flip.ActualCosts.Count > 0 || x.Flip.SellingFeePct > 0 || costsSet.Contains(x.Flip.Category)),
            waiting, open.FindAll(x => x.HopedPriceGel is null).Sum(x => x.PiecesLeft), points,
            [.. open.OrderBy(x => x.Hold?.Order ?? int.MaxValue).ThenBy(x => x.Id).Select(x => new MoneyHoldingDto(
                x.Id, x.Title, TiedUpLeft(x), x.PiecesLeft, x.BoughtAt, x.SellBy, x.Hold?.DaysLeft ?? (x.SellBy?.DayNumber - today.DayNumber), x.DaysHeld,
                x.BelowBreakEven, x.Hold?.Direction ?? HoldDirection.TooEarly, x.Hold?.JudgeOn, x.Hold?.From, x.Hold?.To))],
            at, MarketMath.Round(sold.Sum(x => x.Sales.Sum(s => s.AmountGel))), boughtNow.Sum(x => x.Pieces), MarketMath.Round(boughtNow.Sum(x => x.BuyPriceGel)));
    }

    /// <summary>Without single sales, everything was sold at once (as <see cref="FlipResults"/> reads it).</summary>
    private static IReadOnlyList<FlipSale> SalesOf(FlipDto x) =>
        x.Sales.Count > 0 || x.SellPriceGel is null ? x.Sales : [new(x.SoldAt ?? x.BoughtAt, x.Pieces, x.SellPriceGel.Value, x.SoldWhere)];

    private static decimal ResultOf(FlipDto x, IReadOnlyCollection<FlipSale> sales) =>
        ResaleMath.Result(sales.Sum(s => s.AmountGel), sales.Sum(s => s.Pieces), x.Pieces, x.BuyPriceGel + x.TotalCostsGel, x.SellingFeePct);

    private static decimal TiedUpLeft(FlipDto x) => x.Hold?.TiedUpLeft ?? MarketMath.Round((x.BuyPriceGel + x.TotalCostsGel) * x.PiecesLeft / x.Pieces);
}
