using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>What a thing normally costs at one shop, from what we saw there (docs/TECHNICAL_SHOPS.md, section 7.1).</summary>
/// <param name="Days">Days that we know. Not all of them had a look.</param>
/// <param name="IsPresent">It is the price of now, because that one has been there for so long.</param>
internal sealed record UsualPrice(decimal Price, int Days, bool IsPresent)
{
    /// <summary>Only so many days before the present price began are looked at.</summary>
    private const int Window = 60;
    private const int FewestDays = 14, FewestLooks = 3;
    /// <summary>A price that is older than this is the usual one, also when the shop calls it reduced.</summary>
    private const int LongOffer = 30;

    /// <param name="periods">Of one item, the oldest first.</param>
    public static UsualPrice? Of(IReadOnlyList<ShopPrice> periods)
    {
        if (periods.Count == 0)
            return null;
        var present = periods[^1];
        if (IsLong(present))
            return new(present.Price, DaysOf(present), true);

        if (Before(periods, p => !p.Reduced || IsLong(p)) is { Count: > 0 } days)
            return new(MarketMath.Round(MarketMath.Median([.. days])), days.Count, false);
        return !present.Reduced && IsKnown(present) && DaysOf(present) >= FewestDays && present.LookDays >= FewestLooks ? new(present.Price, DaysOf(present), true) : null;
    }

    /// <summary>
    /// For goods that are always on sale, so that they have no usual price: the present price is below every other one that we saw.
    /// </summary>
    /// <returns>The middle of the earlier days, and how many they are.</returns>
    public static (decimal Price, int Days)? LowestSeen(IReadOnlyList<ShopPrice> periods) =>
        periods.Count > 0 && Before(periods, _ => true) is { Count: > 0 } days && periods[^1].Price < days[0] ? (MarketMath.Round(MarketMath.Median([.. days])), days.Count) : null;

    /// <summary>The price on each known day before the present period, the lowest first. Empty when these are too few days or looks.</summary>
    private static List<decimal> Before(IReadOnlyList<ShopPrice> periods, Func<ShopPrice, bool> counts)
    {
        var present = periods[^1];
        var began = First(present);
        var days = new Dictionary<DateOnly, decimal>();
        var looks = 0;
        foreach (var period in periods.Where(p => p.IsLike(present) && p != present && IsKnown(p) && counts(p)))
        {
            var known = 0;
            for (var day = Max(First(period), began.AddDays(-Window)); day <= Last(period) && day < began; day = day.AddDays(1), known++)
                days[day] = period.Price;
            looks += Math.Min(known, period.LookDays);
        }
        return days.Count >= FewestDays && looks >= FewestLooks ? [.. days.Values.Order()] : [];
    }

    /// <summary>The day that counts is the one that the shop named first. Making an offer longer changes nothing.</summary>
    private static bool IsLong(ShopPrice p) => IsKnown(p) && DaysOf(p) > LongOffer && !(p.FirstOfferUntil >= Last(p));

    /// <summary>With a longer time between two looks nobody saw its days.</summary>
    internal static bool IsKnown(ShopPrice p) => p.GapDays <= ShopQueries.CurrentDays;

    private static int DaysOf(ShopPrice p) => Last(p).DayNumber - First(p).DayNumber + 1;
    internal static DateOnly First(ShopPrice p) => TbilisiTime.DayOf(p.FirstSeenAt);
    internal static DateOnly Last(ShopPrice p) => TbilisiTime.DayOf(p.LastSeenAt);
    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
