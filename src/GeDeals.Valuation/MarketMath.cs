namespace GeDeals.Valuation;

internal static class MarketMath
{
    public static decimal Median(IReadOnlyList<decimal> sorted) => Percentile(sorted, 0.5m);

    /// <summary>Linear interpolation between the two nearest values. The list must be sorted and not empty.</summary>
    public static decimal Percentile(IReadOnlyList<decimal> sorted, decimal p)
    {
        var position = p * (sorted.Count - 1);
        var index = (int)position;
        return index + 1 == sorted.Count
            ? sorted[index]
            : sorted[index] + (position - index) * (sorted[index + 1] - sorted[index]);
    }

    public static decimal Round(decimal value, int digits = 2) => Math.Round(value, digits, MidpointRounding.AwayFromZero);

    /// <summary>Down to a price a person would offer. Under 100 GEL (small parts) whole GEL.</summary>
    public static decimal RoundDown(decimal value)
    {
        var step = value switch { < 100 => 1, < 5_000 => 10, < 50_000 => 50, _ => 100 };
        return Math.Floor(value / step) * step;
    }
}
