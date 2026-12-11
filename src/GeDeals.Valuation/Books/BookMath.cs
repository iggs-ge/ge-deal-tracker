using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Books;

/// <summary>
/// The numbers of the books (docs/PLAN_0.13.md, section 8.2), from purchases, their sales and other costs. His own numbers, as he typed them. Planned purchases
/// are in no sum. Sales are those of <see cref="FlipResults"/>, so the result of the books and the result of My purchases never differ.
/// </summary>
public static class BookMath
{
    /// <summary>A sale without a place.</summary>
    public const string NotSaid = "Not said";

    private static IEnumerable<Flip> Bought(IEnumerable<Flip> flips) => flips.Where(f => !f.Planned);

    private static bool In(DateOnly day, DateOnly from, DateOnly to) => day >= from && day <= to;

    public static BookSumsDto Sums(IReadOnlyCollection<Flip> flips, IReadOnlyCollection<MoneyEntry> entries, DateOnly from, DateOnly to)
    {
        var bought = Bought(flips).Where(f => In(f.BoughtAt, from, to)).ToList();
        var (boughtGel, itemCosts) = (bought.Sum(f => f.BuyPriceGel), bought.Sum(f => f.ActualCosts.Sum(c => c.AmountGel)));
        var other = entries.Where(e => In(e.Day, from, to)).Sum(e => e.AmountGel);
        decimal sold = 0, fees = 0, costOfSold = 0;
        var days = new List<decimal>();
        foreach (var flip in Bought(flips))
            foreach (var sale in FlipResults.SalesOf(flip).Where(s => In(s.Day, from, to)))
            {
                sold += sale.AmountGel;
                fees += sale.AmountGel * flip.SellingFeePct / 100;
                costOfSold += sale.Pieces * FlipResults.TiedUp(flip) / flip.Pieces;
                days.AddRange(Enumerable.Repeat((decimal)(sale.Day.DayNumber - flip.BoughtAt.DayNumber), sale.Pieces));
            }
        var (r, f, c) = (MarketMath.Round(sold), MarketMath.Round(fees), MarketMath.Round(costOfSold));
        var (b, i, o) = (MarketMath.Round(boughtGel), MarketMath.Round(itemCosts), MarketMath.Round(other));
        return new BookSumsDto(b, i, o, r, f, c, r - f - c - o, b + i + o, bought.Sum(x => x.Pieces), days.Count, days.Count == 0 ? null : MarketMath.Median(days.Order().ToList()));
    }

    /// <summary>The months of a year that have anything in them: a month with nothing is empty, not 0.</summary>
    public static IReadOnlyList<BookMonthDto> Months(IReadOnlyCollection<Flip> flips, IReadOnlyCollection<MoneyEntry> entries, int year) =>
        [.. Enumerable.Range(1, 12)
            .Select(m => new BookMonthDto(m, Sums(flips, entries, new DateOnly(year, m, 1), new DateOnly(year, m, DateTime.DaysInMonth(year, m)))))
            .Where(m => m.Sums.PiecesBought > 0 || m.Sums.PiecesSold > 0 || m.Sums.OtherCostsGel > 0 || m.Sums.ItemCostsGel > 0)];

    /// <summary>The sums of the months, so the year is exactly what its months add up to; the middle days held are those of the whole year.</summary>
    public static BookSumsDto Total(IReadOnlyList<BookMonthDto> months, IReadOnlyCollection<Flip> flips, int year)
    {
        T Sum<T>(Func<BookSumsDto, T> pick) where T : System.Numerics.INumber<T> => months.Aggregate(T.Zero, (sum, m) => sum + pick(m.Sums));
        var median = Sums(flips, [], new DateOnly(year, 1, 1), new DateOnly(year, 12, 31)).MedianDaysHeld;
        return new BookSumsDto(
            Sum(s => s.BoughtGel), Sum(s => s.ItemCostsGel), Sum(s => s.OtherCostsGel), Sum(s => s.SoldGel), Sum(s => s.FeesGel), Sum(s => s.CostOfSoldGel),
            Sum(s => s.ResultGel), Sum(s => s.MoneyOutGel), Sum(s => s.PiecesBought), Sum(s => s.PiecesSold), median);
    }

    /// <summary>Pieces bought on or before the day and not sold by it, with their part of buy price and item costs.</summary>
    public static (int Pieces, decimal CostGel) Held(IReadOnlyCollection<Flip> flips, DateOnly on)
    {
        var (pieces, cost) = (0, 0m);
        foreach (var flip in Bought(flips).Where(f => f.BoughtAt <= on))
        {
            var left = flip.Pieces - FlipResults.SalesOf(flip).Where(s => s.Day <= on).Sum(s => s.Pieces);
            pieces += left;
            cost += FlipResults.TiedUp(flip) * left / flip.Pieces;
        }
        return (pieces, MarketMath.Round(cost));
    }

    /// <summary>Years with a purchase, a sale or a cost, and this year; this year first.</summary>
    public static IReadOnlyList<int> Years(IReadOnlyCollection<Flip> flips, IReadOnlyCollection<MoneyEntry> entries, DateOnly today) =>
        [.. Bought(flips).SelectMany(f => FlipResults.SalesOf(f).Select(s => s.Day.Year).Append(f.BoughtAt.Year))
            .Concat(entries.Select(e => e.Day.Year)).Append(today.Year).Distinct().OrderDescending()];

    public static IReadOnlyList<BookGroupDto> ByKind(IReadOnlyCollection<Flip> flips, int year, Func<string, string> categoryName) =>
        Groups(flips, year, (flip, _) => categoryName(flip.Category));

    public static IReadOnlyList<BookGroupDto> ByWhere(IReadOnlyCollection<Flip> flips, int year) =>
        Groups(flips, year, (_, sale) => string.IsNullOrWhiteSpace(sale.Where) ? NotSaid : sale.Where.Trim());

    /// <summary>Sales of the year in groups, the most money in first. Other costs are not split by kind, so a group's result is before them.</summary>
    private static IReadOnlyList<BookGroupDto> Groups(IReadOnlyCollection<Flip> flips, int year, Func<Flip, FlipSale, string> key) =>
        [.. Bought(flips)
            .SelectMany(f => FlipResults.SalesOf(f).Where(s => s.Day.Year == year).Select(s => (Key: key(f, s), Sold: s.AmountGel, Pieces: s.Pieces,
                Result: s.AmountGel * (1 - f.SellingFeePct / 100) - s.Pieces * FlipResults.TiedUp(f) / f.Pieces)))
            .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new BookGroupDto(g.First().Key, MarketMath.Round(g.Sum(x => x.Sold)), MarketMath.Round(g.Sum(x => x.Result)), g.Sum(x => x.Pieces)))
            .OrderByDescending(g => g.SoldGel).ThenBy(g => g.Name, StringComparer.Ordinal)];
}
