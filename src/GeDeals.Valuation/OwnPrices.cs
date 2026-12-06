using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>A normal price where prices of the customer count, and which of them.</summary>
internal sealed record OwnAnswer(string GroupKey, string GroupName, MarketStats Stats, IReadOnlyList<OwnPrice> Prices, PriceBasis Basis, decimal? UnitResale);

/// <summary>
/// Prices the customer saw or paid (docs/TECHNICAL.md, section 7.8). They help out where too few were collected, and are never stored
/// in any calculated table. In memory they are listings of a site of their own, so everything else treats them as such.
/// </summary>
internal sealed class OwnPrices
{
    public const string Source = "own";
    public const int MinComparables = 5;
    private const int WindowDays = 180;

    private readonly Dictionary<Listing, OwnPrice> _prices;
    private readonly Kinds _kinds;
    private readonly DateTimeOffset _now;
    private readonly AppSettings _settings;
    private readonly decimal _negotiation;

    private OwnPrices(Dictionary<Listing, OwnPrice> prices, Kinds kinds, DateTimeOffset now, AppSettings settings, decimal negotiationPct)
    {
        (_prices, _kinds, _now, _negotiation) = (prices, kinds, now, 1 - negotiationPct / 100);
        _settings = settings with { MinComparables = MinComparables };
    }

    public static async Task<OwnPrices> LoadAsync(
        AppDbContext db, string category, string[] codes, IReadOnlyDictionary<string, FilterValue> filters, Kinds kinds, DateTimeOffset now, AppSettings settings,
        CostProfile profile, CancellationToken ct)
    {
        var since = TbilisiTime.DayOf(now).AddDays(-WindowDays);
        var rows = await db.OwnPrices.AsNoTracking().Where(p => codes.Contains(p.CategoryCode) && p.SeenOn >= since).OrderByDescending(p => p.SeenOn).ThenBy(p => p.Id).ToListAsync(ct);
        var prices = rows.ToDictionary(p => new Listing
        {
            SourceCode = Source, ExternalId = p.Id.ToString(), Url = "", Title = p.Title, Category = category, CategoryCode = p.CategoryCode, City = p.City, AreaM2 = p.AreaM2,
            Attributes = p.Attributes, DealType = DealType.Sale, Status = ListingStatus.Active, Price = p.Price, Currency = p.Currency, PriceGel = p.PriceGel, PriceUsd = p.PriceUsd,
            FirstSeen = now, LastSeen = now, MarketSeenAt = now,
        });
        return new OwnPrices(prices.Where(p => FocusFilters.Matches(p.Key, filters)).ToDictionary(), kinds, now, settings, profile.NegotiationPct);
    }

    public int Count => _prices.Count;

    /// <summary>Together with the collected ones of the same kind. Null: none of them is alike.</summary>
    /// <param name="judged">A listing that is not compared with itself. Its group is <paramref name="group"/>.</param>
    /// <param name="emptyAgrees">Also those that say less, when the rest is alike.</param>
    public OwnAnswer? Alike(ProductGroup group, IEnumerable<Listing> family, Listing? judged = null, bool emptyAgrees = false)
    {
        var own = new List<Listing>();
        foreach (var x in _prices.Keys)
            if (Grouping.For(x, _kinds) is { } key && (key.Family == group.FamilyKey || (emptyAgrees && Grouping.Agrees(key.Family, group.FamilyKey, bothWays: false))))
            {
                x.Group = key.Key == group.Key ? group : Group(x.Category, key);
                own.Add(x);
            }
        return Answer(group, [.. family, .. own], judged);
    }

    /// <summary>What the own prices say about things that are alike in everything that both say.</summary>
    public IEnumerable<ListingAttributes> Agreeing(GroupKey key) =>
        _prices.Keys.Where(x => Grouping.For(x, _kinds) is { } other && Grouping.Agrees(key.Family, other.Family, bothWays: true)).Select(x => x.Attributes);

    /// <summary>
    /// Goods that nothing but the customer's choice makes alike: the same place and number of pieces, and the same condition, brand and
    /// size where both say one. Not for those whose model or title says what they are. Without a condition or a size it can be one of
    /// several kinds: the answer is for the cheapest.
    /// </summary>
    public OwnAnswer? SameChoice(Listing judged, CategoryNode node)
    {
        var a = judged.Attributes;
        if (node.Category != Categories.General || Grouping.IsNotTheThing(judged)
            || !Grouping.Missing(a.Brand, a.Model) || Grouping.Signature(judged.Title, null, null, judged.CategoryCode, _kinds) is not null)
            return null;
        var alike = _prices.Keys.Where(x => x.CategoryCode == judged.CategoryCode && !Grouping.IsNotTheThing(x) && Grouping.Quantity(x, _kinds) == Grouping.Quantity(judged, _kinds)
            && Fits(x.Attributes.Condition, a.Condition) && Fits(x.Attributes.Brand, a.Brand) && Fits(x.Attributes.Size, a.Size)).ToList();
        var answers = alike.Select(x => (Condition: a.Condition ?? x.Attributes.Condition, Size: a.Size ?? x.Attributes.Size)).Distinct()
            .Select(kind => Together(alike.Where(x => Agrees(x.Attributes.Condition, kind.Condition) && Agrees(x.Attributes.Size, kind.Size)), node, judged)).OfType<OwnAnswer>().ToList();
        return answers.Where(o => o.Stats.Median is not null).MinBy(o => o.Stats.Median) ?? answers.MaxBy(o => o.Stats.Used.Count);
    }

    /// <summary>The kinds that own prices alone describe, the one with the most prices first.</summary>
    public IEnumerable<OwnAnswer> Answers(CategoryTree tree)
    {
        var keyed = _prices.Keys.Select(x => (Listing: x, Key: Grouping.For(x, _kinds))).ToList();
        var answers = keyed.Where(x => x.Key is not null).DistinctBy(x => x.Key!.Key).Select(x => Alike(Group(x.Listing.Category, x.Key!), []))
            .Concat(keyed.Where(x => x.Key is null && x.Listing.Category == Categories.General && !Grouping.IsNotTheThing(x.Listing)).Select(x => x.Listing)
                .GroupBy(x => (x.CategoryCode, Kind(x))).Select(g => Together(g, tree.Nodes[g.Key.CategoryCode!], null)));
        return answers.OfType<OwnAnswer>().OrderByDescending(a => a.Prices.Count);
    }

    public static ProductGroup Group(string category, GroupKey key) => new()
    {
        Category = category, Key = key.Key, FamilyKey = key.Family, Ordinal = key.Ordinal, Name = key.Name, City = key.City, KeyAttributes = key.Attributes, AlikeByTitle = key.AlikeByTitle,
    };

    private (string? Condition, int? Quantity) Kind(Listing x) => (x.Attributes.Condition?.Trim().ToLowerInvariant(), Grouping.Quantity(x, _kinds));

    private static bool Agrees(string? own, string? kind) => string.IsNullOrWhiteSpace(own) || Grouping.Words(own) == Grouping.Words(kind);

    private static bool Fits(string? a, string? b) =>
        string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || Grouping.Words(a) == Grouping.Words(b);

    private OwnAnswer? Together(IEnumerable<Listing> own, CategoryNode node, Listing? judged)
    {
        var all = own.ToList();
        if (all.Count == 0)
            return null;
        // What all of them that say it have in common.
        string? Common(Func<ListingAttributes, string?> value) => all.Select(x => value(x.Attributes)).Where(v => !string.IsNullOrWhiteSpace(v)).DistinctBy(Grouping.Words).ToList() is [var one] ? one : null;
        var group = new ProductGroup
        {
            Category = node.Category, Key = Source, FamilyKey = Source,
            Name = string.Join(", ", new[] { node.LabelEn, Common(a => a.Size), Common(a => a.Condition)?.Replace('_', ' '), Grouping.Pieces(Grouping.Quantity(all[0], _kinds) ?? 1) }.Where(t => !string.IsNullOrEmpty(t))),
        };
        all.ForEach(x => x.Group = group);
        return Answer(group, all, judged);
    }

    private OwnAnswer? Answer(ProductGroup group, List<Listing> all, Listing? judged)
    {
        if (judged is not null)
        {
            judged.Group = group;
            all.Add(judged);
        }
        var stats = new FamilyMarket(all, _now, _settings).StatsOfAllSites(group.Ordinal, judged);
        var prices = stats.Used.Select(u => _prices.GetValueOrDefault(u.Listing)).OfType<OwnPrice>().ToList();
        if (prices.Count == 0)
            return null;
        // A price that was really paid needs no discount.
        var resale = stats.Used.Select(u => _prices.GetValueOrDefault(u.Listing)?.Sold == true ? u.UnitPrice : u.UnitPrice * _negotiation).Order().ToList();
        return new OwnAnswer(group.Key, group.Name, stats with { Confidence = stats.Median is null ? Confidence.None : Confidence.Low }, prices,
            prices.Count == stats.Used.Count ? PriceBasis.Own : PriceBasis.Both, stats.Median is null ? null : MarketMath.Percentile(resale, 0.25m));
    }
}
