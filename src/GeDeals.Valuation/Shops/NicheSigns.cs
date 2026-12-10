using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Shops;

/// <summary>A product that at least two shops sell now, in the same measure and without a doubt (<see cref="ShopRow.Resell"/>).</summary>
/// <param name="Sure">It is the same thing by its barcode or by the code of the maker, not by its title.</param>
/// <param name="Passes">The next shop asks so much more that it is large (docs/PLAN_0.8.md, section 4.2) and above the break-even.</param>
internal sealed record NicheTwoShops(long Id, decimal Cheapest, decimal Next, string Shop, bool Sure, bool Passes);

/// <summary>A product in at least 3 shops.</summary>
/// <param name="Out">Sold out now in at least 2 of them, or it went from in stock to sold out there in the last 14 days.</param>
/// <param name="First">The first day that we saw it.</param>
internal sealed record NicheInShops(long Id, bool Out, DateOnly First);

/// <summary>The pieces that one shop names for a thing, at each look that changed something, the oldest first. Null: no number at that look.</summary>
/// <param name="First">The first look at it.</param>
internal sealed record NicheCounts(long Id, string Shop, IReadOnlyList<int?> Counts, DateOnly First);

/// <summary>A good of a niche with a US offer paired with it (docs/PLAN_0.11.md, section 8.3).</summary>
/// <param name="Idea">It is an idea from the USA with the risk "Normal".</param>
/// <remarks>No offer, title or price: a niche is stored and backed up, and the licences allow only short copies of US offers (docs/PLAN_0.11.md, section 6.3).</remarks>
internal sealed record NicheImport(long Id, bool Idea);

/// <summary>The signs of docs/PLAN_MARKET.md, section 8.2, each from the numbers that it needs. Nothing here reads the database.</summary>
internal static class NicheSigns
{
    /// <summary>Signs that may stand alone (with the right risk). FewSellers, SoldOut, Season and LowestRises never make a niche alone.</summary>
    public static readonly NicheSignCode[] Strong = [NicheSignCode.OtherShops, NicheSignCode.StockFalls, NicheSignCode.AdsGo, NicheSignCode.UsedKeeps, NicheSignCode.FromUsa];

    /// <summary>SoldOut and StockFalls need two weeks of looks.</summary>
    public const int StockDays = 14;
    private const int MostGoods = 20, MostSources = 5;

    /// <summary>G: other shops ask more. Met with at least 3 goods that pass, and at least 20% of all.</summary>
    public static NicheSign? OtherShops(IReadOnlyList<NicheTwoShops> goods)
    {
        if (goods.Count == 0)
            return null;
        static bool Met(IReadOnlyList<NicheTwoShops> all) => all.Count(g => g.Passes) is var g && g >= 3 && g >= 0.2m * all.Count;
        var passing = goods.Where(g => g.Passes).ToList();
        var (met, careful) = (Met(goods), Met([.. goods.Where(g => g.Sure)]));
        if (!met && !careful)
            return null;
        var differences = passing.Select(g => g.Next - g.Cheapest).Order().ToList();
        return new(NicheSignCode.OtherShops, met, careful, passing.Count, goods.Count, MarketMath.Round(MarketMath.Median(differences)), null, null, null,
            Names(passing.Select(g => g.Shop)), Ids(passing.OrderByDescending(g => g.Next - g.Cheapest).Select(g => g.Id)));
    }

    /// <summary>
    /// I: cheaper to bring from the USA (docs/PLAN_0.11.md, section 8.3). Of the goods with a paired US offer, at least 3 and 20% are ideas from the USA.
    /// Never met with "Careful": no idea from the USA is Careful in 0.11, and its costs carry estimates. Only counts and products: no offer and no number worked
    /// out from US prices is stored (section 6.3); the page asks the offers live.
    /// </summary>
    public static NicheSign? FromUsa(IReadOnlyList<NicheImport> paired)
    {
        var ideas = paired.Where(p => p.Idea).OrderBy(p => p.Id).ToList();
        if (ideas.Count < 3 || ideas.Count < 0.2m * paired.Count)
            return null;
        return new(NicheSignCode.FromUsa, true, false, ideas.Count, paired.Count, null, null, null, null, [], Ids(ideas.Select(i => i.Id)));
    }

    /// <summary>F: few sellers. Met with 2 or 3 sellers that have it in stock, while we read at least 8 sellers of the kind. One seller is no proof of a market.</summary>
    public static NicheSign? FewSellers(IReadOnlyCollection<string> inStock, int ofKind) =>
        inStock.Count is 2 or 3 && ofKind >= 8 ? new(NicheSignCode.FewSellers, true, true, inStock.Count, ofKind, null, null, null, null, Names(inStock), []) : null;

    /// <summary>O: sold out in several shops. Met with at least 3 goods and 10%, after two weeks.</summary>
    public static NicheSign? SoldOut(IReadOnlyList<NicheInShops> goods, DateOnly today)
    {
        if (goods.Count == 0)
            return null;
        if (goods.Min(g => g.First).AddDays(StockDays) is var from && from > today)
            return new(NicheSignCode.SoldOut, false, false, 0, goods.Count, null, null, StockDays, from, [], []);
        var gone = goods.Where(g => g.Out).ToList();
        return gone.Count >= 3 && gone.Count >= 0.1m * goods.Count
            ? new(NicheSignCode.SoldOut, true, true, gone.Count, goods.Count, null, Percent(gone.Count, goods.Count), StockDays, null, [], Ids(gone.Select(g => g.Id))) : null;
    }

    /// <summary>
    /// N: the pieces that shops name fall. For each thing the falls between two looks that both have a number are added. A rise is a delivery and is not
    /// taken off. A fall of more than half and more than 10 pieces can be a correction and does not count. Met with all four: at least 10 pieces, at least
    /// 5 goods, at least 25% of the pieces at the first look, at least 30% of the goods with a number.
    /// </summary>
    public static NicheSign? StockFalls(IReadOnlyList<NicheCounts> goods, DateOnly today)
    {
        var counted = goods.Where(g => g.Counts.Any(c => c is not null)).ToList();
        if (counted.Count == 0)
            return null;
        if (counted.Min(g => g.First).AddDays(StockDays) is var from && from > today)
            return new(NicheSignCode.StockFalls, false, false, 0, counted.Count, null, null, StockDays, from, [], []);
        var falls = counted.Select(g => (Good: g, Fall: Fall(g.Counts))).ToList();
        var (first, fewer, fell) = (counted.Sum(g => g.Counts.First(c => c is not null)!.Value), falls.Sum(f => f.Fall), falls.Where(f => f.Fall > 0).ToList());
        return fewer >= 10 && fell.Count >= 5 && fewer >= 0.25m * first && fell.Count >= 0.3m * counted.Count
            ? new(NicheSignCode.StockFalls, true, true, fell.Count, counted.Count, fewer, Percent(fewer, first), StockDays, null, Names(fell.Select(f => f.Good.Shop)),
                Ids(fell.OrderByDescending(f => f.Fall).Select(f => f.Good.Id)))
            : null;
    }

    /// <summary>Pieces that went, between looks that both have a number.</summary>
    public static int Fall(IReadOnlyList<int?> counts)
    {
        var fall = 0;
        for (var i = 1; i < counts.Count; i++)
            if (counts[i - 1] is { } before && counts[i] is { } after && before - after is > 0 and var less && !(less > before / 2m && less > 10))
                fall += less;
        return fall;
    }

    /// <summary>U: used ones keep their price. The middle of at least 5 used prices of at least 2 sellers, of the cheapest new one. Met with 70%.</summary>
    public static NicheSign? UsedKeeps(IReadOnlyList<(long Id, decimal Price, string Seller)> used, decimal? cheapestNew)
    {
        if (cheapestNew is not > 0 || used.Count < 5 || used.Select(u => u.Seller).Distinct().Count() < 2)
            return null;
        var middle = MarketMath.Median([.. used.Select(u => u.Price).Order()]);
        var share = Percent(middle, cheapestNew.Value);
        return share >= 70 ? new(NicheSignCode.UsedKeeps, true, true, used.Count, used.Select(u => u.Seller).Distinct().Count(), MarketMath.Round(middle), share, null, null,
            Names(used.Select(u => u.Seller)), Ids(used.OrderBy(u => u.Price).Select(u => u.Id))) : null;
    }

    /// <summary>
    /// W: in many years of Geostat the level was at least 8% higher in a later month. <see cref="NicheSign.Days"/> says in how many days that month
    /// begins: with the time that the customer gave it is met when it is not more. Null: no month of the next twelve.
    /// </summary>
    public static NicheSign? Season(SeasonDto season, DateOnly today)
    {
        var now = season.Levels[today.Month - 1];
        for (var ahead = 1; ahead <= 11; ahead++)
        {
            var month = new DateOnly(today.Year, today.Month, 1).AddMonths(ahead);
            if (now > 0 && Percent(season.Levels[month.Month - 1] - now, now) is var higher && higher >= 8)
                return new(NicheSignCode.Season, true, true, 0, 0, null, higher, month.DayNumber - today.DayNumber, null, [season.Name], []);
        }
        return null;
    }

    private static decimal Percent(decimal part, decimal of) => MarketMath.Round(100 * part / of, 1);

    private static IReadOnlyList<string> Names(IEnumerable<string> names) =>
        [.. names.GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).Take(MostSources)];

    private static IReadOnlyList<long> Ids(IEnumerable<long> ids) => [.. ids.Distinct().Take(MostGoods)];
}
