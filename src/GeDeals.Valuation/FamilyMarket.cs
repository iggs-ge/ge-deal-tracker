using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <param name="UnitPrice">GEL; for real estate GEL per m².</param>
internal sealed record Comparable(Listing Listing, string ItemKey, decimal UnitPrice);

/// <param name="Used">What the numbers are based on, sorted by unit price. Without a price: what was found.</param>
/// <param name="Median">Per unit (see <see cref="Comparable"/>). Null when there are too few or too different prices: <paramref name="Reason"/>.</param>
/// <param name="Low">A quarter of the prices is lower. 0 without a median.</param>
/// <param name="High">A quarter of the prices is higher. 0 without a median.</param>
/// <param name="FromNeighbours">How many of them are from the next year or size.</param>
internal sealed record MarketStats(
    GroupBasis Basis, IReadOnlyList<Comparable> Used, decimal? Median, decimal Low, decimal High, Confidence Confidence, NotEnoughReason? Reason, int FromNeighbours)
{
    public decimal Spread => Median is null ? 0 : (High - Low) / Median.Value;
}

/// <summary>
/// The listings of one family (a car model in all years, a district in all size bands) and every number that comes
/// from them (docs/TECHNICAL.md, section 7.2). Pure calculation. Listings must have <see cref="Listing.Group"/> set.
/// </summary>
internal sealed class FamilyMarket
{
    /// <summary>Leftover rentals and typing errors: outside this range around the first median.</summary>
    private const decimal OutlierLow = 0.35m, OutlierHigh = 3m;
    /// <summary>(P75 - P25) / median. Above it the middle of the prices says nothing about one item.</summary>
    private const decimal MaxSpread = 0.40m;
    /// <summary>Cars that drove up to so much more or less are alike.</summary>
    private const decimal MileageRange = 0.30m;
    /// <summary>Homes and plots from another size band are alike up to so much more or less area. Large ones cost less per m².</summary>
    private const decimal AreaRange = 0.20m;
    private const int RemovedWindowDays = 90;
    /// <summary>When nobody looked for longer than this, the day on which a listing went is unknown.</summary>
    private const int MaxUnseenDays = 30;
    /// <summary>What is found in the first days was posted some time before, so its age is unknown.</summary>
    private const int UnknownAgeDays = 3;

    private readonly DateTimeOffset _now;
    private readonly AppSettings _settings;
    private readonly Dictionary<Listing, string> _items;
    private readonly ILookup<int?, Listing> _members;
    private readonly ILookup<int?, Comparable> _comparables;
    private readonly HashSet<string> _activeItems;
    private readonly Dictionary<string, DateTimeOffset> _firstSeenBySource;
    private readonly bool _detailNotSaid;
    /// <summary>By ordinal: what the Prices page says about the kind as a whole.</summary>
    private readonly Dictionary<int, MarketStats> _kinds = [];

    public FamilyMarket(IReadOnlyCollection<Listing> listings, DateTimeOffset now, AppSettings settings)
    {
        All = listings;
        _now = now;
        _settings = settings;
        _detailNotSaid = listings.Count > 0 && Grouping.DetailNotSaid(listings.First().Group!); // the same for the whole family
        _items = Grouping.ItemKeys(listings);
        _members = listings.ToLookup(x => x.Group!.Ordinal);
        _activeItems = listings.Where(x => x.Status == ListingStatus.Active).Select(x => _items[x]).ToHashSet();
        _firstSeenBySource = listings.GroupBy(x => x.SourceCode).ToDictionary(g => g.Key, g => g.Min(x => x.FirstSeen));
        _comparables = listings
            // The groups are from the last calculation, the listings can be newer: price or area can be gone meanwhile.
            .Where(x => x.SourceCode != DealCheckService.Source && x.DealType == DealType.Sale && x.PriceGel > 0 && (x.Category != Categories.RealEstate || x.AreaM2 > 0)
                        && x.MarketSeenAt >= Window(now, settings)) // not those seen only on a page that the user sorted by price
            .GroupBy(x => _items[x])
            .Select(g => (Item: g.Key, Listing: g.MaxBy(x => (x.LastSeen, x.Id))!))
            .Select(x => new Comparable(x.Listing, x.Item, UnitPrice(x.Listing)))
            .OrderBy(x => x.UnitPrice)
            .ToLookup(x => x.Listing.Group!.Ordinal);
        HistoryDays = HistoryOf(listings.Count == 0 ? null : listings.Min(x => x.FirstSeen), now);
    }

    /// <summary>
    /// Days since this family was first seen. Not the age of the whole category: a make added to the focus later has no
    /// history yet.
    /// </summary>
    public int HistoryDays { get; }

    public static int HistoryOf(DateTimeOffset? firstSeen, DateTimeOffset now) =>
        firstSeen is null ? 0 : Math.Max(0, (int)(now - firstSeen.Value).TotalDays);

    /// <summary>Older sightings say nothing about today's price.</summary>
    public static DateTimeOffset Window(DateTimeOffset now, AppSettings settings) => now.AddDays(-settings.ComparableWindowDays);

    public static decimal UnitPrice(Listing x) =>
        x.Category == Categories.RealEstate ? x.PriceGel!.Value / x.AreaM2!.Value : x.PriceGel!.Value;

    public IReadOnlyCollection<Listing> All { get; }

    public IEnumerable<Listing> Members(int? ordinal) => _members[ordinal];

    /// <param name="judged">
    /// One of the listings of this family. It and its reposts are left out, so that it is not compared with its own price. When its
    /// building status is known, it is compared with that kind of building only, if there are enough of them. When its mileage is
    /// known, only with cars that drove about as far.
    /// </param>
    public MarketStats Stats(int? ordinal, Listing? judged = null)
    {
        if (judged?.Attributes.BuildingStatus is { } status)
        {
            var same = WithoutOutliers([.. Items(ordinal, judged).Where(x => x.Listing.Attributes.BuildingStatus == status)]);
            if (same.Count >= _settings.MinComparables)
                return WithItself(Build(GroupBasis.Exact, same, ordinal, Confidence.High), ordinal, judged);
        }
        return StatsOfAllSites(ordinal, judged);
    }

    /// <summary>
    /// Also with the listings of sites that do not give the building status. Those known to be another kind of building
    /// than <paramref name="judged"/> are left out.
    /// </summary>
    public MarketStats StatsOfAllSites(int? ordinal, Listing? judged = null)
    {
        var stats = Compared(ordinal, judged);
        if (judged is null || stats.Median is null)
            return stats;
        // Compared with its whole kind it gets no better answer than the page of the kind. Cars that drove as far are a closer choice.
        var itself = Itself(ordinal, judged);
        if (Items(ordinal, judged).Count is > 0 and var others && others + itself.Count == _comparables[ordinal].Count())
        {
            if (!_kinds.TryGetValue(ordinal ?? 0, out var kind))
                _kinds.Add(ordinal ?? 0, kind = Compared(ordinal, null));
            if (kind.Reason == NotEnoughReason.TooDifferent)
                return kind with { Used = [.. kind.Used.Except(itself)] };
        }
        return WithItself(stats, ordinal, judged);
    }

    /// <summary>It is left out only to be compared with others. Their prices must be alike together with its own.</summary>
    private MarketStats WithItself(MarketStats stats, int? ordinal, Listing judged) =>
        stats.Median is not null && Build(stats.Basis, WithoutOutliers([.. stats.Used.Concat(Itself(ordinal, judged)).OrderBy(x => x.UnitPrice)]), ordinal, stats.Confidence)
            .Reason == NotEnoughReason.TooDifferent
            ? stats with { Median = null, Low = 0, High = 0, Confidence = Confidence.None, Reason = NotEnoughReason.TooDifferent } : stats;

    private List<Comparable> Itself(int? ordinal, Listing judged) => [.. _comparables[ordinal].Where(x => x.ItemKey == _items[judged])];

    private MarketStats Compared(int? ordinal, Listing? judged)
    {
        var own = Items(ordinal, judged);
        var used = WithoutOutliers(own);
        if (used.Count >= _settings.MinComparables || ordinal is null || (own.Count == 0 && judged is null))
            return Build(GroupBasis.Exact, used, ordinal, Confidence.High);

        var area = judged?.AreaM2 ?? (own.FirstOrDefault()?.Listing.AreaM2 is null ? null : MarketMath.Median([.. own.Select(x => x.Listing.AreaM2!.Value).Order()]));
        var lower = AboutAsLarge(Items(ordinal - 1, judged), area);
        var upper = AboutAsLarge(Items(ordinal + 1, judged), area);
        if (lower.Count + upper.Count == 0)
            return Build(GroupBasis.Exact, used, ordinal, Confidence.High);

        // Only newer (or only older) cars pull the median to one side, so that is never more than a rough hint.
        var limit = lower.Count > 0 && upper.Count > 0 ? Confidence.Medium : Confidence.Low;
        return Build(GroupBasis.Adjacent, WithoutOutliers([.. own.Concat(lower).Concat(upper).OrderBy(x => x.UnitPrice)]), ordinal, limit);
    }

    /// <summary>Median time until listings are taken down. A removed listing is not proof of a sale.</summary>
    public ResaleTimeDto ResaleTime(int? ordinal, Func<Listing, bool>? channel = null)
    {
        var days = _members[ordinal]
            .Where(x => x.Status == ListingStatus.Removed && x.RemovedAt >= _now.AddDays(-RemovedWindowDays)
                        && x.RemovedAt.Value - x.LastSeen <= TimeSpan.FromDays(MaxUnseenDays))
            .Where(x => channel is null || channel(x))
            .Where(x => x.SitePostedDate is not null || x.FirstSeen >= _firstSeenBySource[x.SourceCode].AddDays(UnknownAgeDays))
            .GroupBy(x => _items[x])
            .Where(g => !_activeItems.Contains(g.Key)) // taken down and posted again
            .Select(g => Math.Max(0m, (decimal)(g.Max(GoneAt) - g.Min(PostedAt)).TotalDays))
            .Order().ToList();
        decimal? median = days.Count < _settings.MinRemovedForResaleTime ? null : MarketMath.Round(MarketMath.Median(days), 1);
        return ResaleTime(HistoryDays < _settings.MinHistoryDays ? null : median, days.Count, HistoryDays, _settings);
    }

    public static ResaleTimeDto ResaleTime(decimal? days, int removedCount, int historyDays, AppSettings settings) =>
        new(State(days, historyDays, settings), days, removedCount);

    public static TrendDto Trend(decimal? pct, int historyDays, AppSettings settings) => new(State(pct, historyDays, settings), pct);

    private static DataState State(decimal? value, int historyDays, AppSettings settings) =>
        value is not null ? DataState.Ok
        : historyDays < settings.MinHistoryDays ? DataState.Collecting
        : DataState.NotEnoughData;

    /// <summary>The bump date can only be later than the posting date, so an earlier one is closer to the truth.</summary>
    public static DateTimeOffset PostedAt(Listing x) =>
        x.SitePostedDate ?? (x.SiteOrderDate < x.FirstSeen ? x.SiteOrderDate.Value : x.FirstSeen);

    /// <summary>
    /// Between the last time we saw it and the moment we noticed that it was gone. That can take many days, and the day we
    /// noticed would make everything look slow, the day we last saw it everything fast. So it is the middle.
    /// </summary>
    private static DateTimeOffset GoneAt(Listing x) =>
        x.LastSeen < x.RemovedAt!.Value ? x.LastSeen + (x.RemovedAt.Value - x.LastSeen) / 2 : x.RemovedAt.Value;

    private List<Comparable> Items(int? ordinal, Listing? judged)
    {
        IEnumerable<Comparable> items = _comparables[ordinal];
        if (judged is null)
            return [.. items];
        var item = _items[judged];
        var status = judged.Attributes.BuildingStatus;
        var mileage = judged.Category == Categories.Cars && judged.Attributes.Mileage > 0 ? judged.Attributes.Mileage : null;
        if (judged.Category == Categories.RealEstate && ordinal is not null && Grouping.HasNoUpperEnd(judged.Attributes.PropertyType, ordinal.Value))
            items = AboutAsLarge(items, judged.AreaM2);
        return [.. items.Where(x => x.ItemKey != item
            && (status is null || x.Listing.Attributes.BuildingStatus is null || x.Listing.Attributes.BuildingStatus == status)
            && (mileage is null || Math.Abs((x.Listing.Attributes.Mileage ?? 0) - mileage.Value) <= MileageRange * mileage.Value
                || (x.Listing.SourceCode == OwnPrices.Source && x.Listing.Attributes.Mileage is not > 0)))]; // the customer says it is alike
    }

    /// <param name="area">Null: no home and no plot.</param>
    private static List<Comparable> AboutAsLarge(IEnumerable<Comparable> items, decimal? area) =>
        [.. items.Where(x => area is null || Math.Abs(x.Listing.AreaM2!.Value - area.Value) <= AreaRange * area.Value)];

    private static List<Comparable> WithoutOutliers(List<Comparable> sorted)
    {
        if (sorted.Count == 0)
            return sorted;
        var median = MarketMath.Median([.. sorted.Select(x => x.UnitPrice)]);
        return [.. sorted.Where(x => x.UnitPrice >= OutlierLow * median && x.UnitPrice <= OutlierHigh * median)];
    }

    private MarketStats Build(GroupBasis basis, List<Comparable> used, int? ordinal, Confidence limit)
    {
        var neighbours = used.Count(x => x.Listing.Group!.Ordinal != ordinal);
        if (used.Count < _settings.MinComparables)
            return new MarketStats(basis, used, null, 0, 0, Confidence.None, NotEnoughReason.TooFew, neighbours);
        List<decimal> prices = [.. used.Select(x => x.UnitPrice)];
        var (low, median, high) = (MarketMath.Percentile(prices, 0.25m), MarketMath.Median(prices), MarketMath.Percentile(prices, 0.75m));
        var spread = (high - low) / median;
        if (spread > MaxSpread)
            return new MarketStats(basis, used, null, 0, 0, Confidence.None, NotEnoughReason.TooDifferent, neighbours);
        var level = _detailNotSaid ? Confidence.Low : ConfidenceOf(used.Count, spread, HistoryDays);
        return new MarketStats(basis, used, median, low, high, level < limit ? level : limit, null, neighbours);
    }

    /// <summary>For a spread that gives a price. Medium needs no history, so that a live check can give an answer.</summary>
    public static Confidence ConfidenceOf(int comparables, decimal spread, int historyDays) =>
        comparables >= 30 && spread <= 0.25m && historyDays >= 30 ? Confidence.High
        : comparables >= 15 ? Confidence.Medium
        : Confidence.Low;
}
