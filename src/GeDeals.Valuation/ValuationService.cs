using System.Reflection;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace GeDeals.Valuation;

internal sealed class ValuationService(AppDbContext db, TimeProvider clock) : IValuationService
{
    public async Task RecomputeAsync(string? category, bool everything, CancellationToken ct)
    {
        var categories = category is null ? CategoryCatalog.All : [CategoryCatalog.Get(category)];
        var tree = await CategoryTree.LoadAsync(db, ct);
        var settings = await db.GetSettingsAsync(ct);
        foreach (var valued in categories.Where(c => c.Valued))
        {
            var kinds = await db.GetKindsAsync(valued.Code, tree, ct);
            var run = new CategoryCalculation(db, valued.Code, tree, kinds, settings, await db.GetCostProfileAsync(valued.Code, ct), clock.GetUtcNow());
            await run.RunAsync(everything, ct);
        }
    }
}

/// <summary>
/// One recompute of one kind of product. It works in batches and writes only rows that changed, so that a reading of a few pages
/// costs a moment and a whole category fits into memory.
/// </summary>
internal sealed class CategoryCalculation(
    AppDbContext db, string category, CategoryTree tree, Kinds kinds, AppSettings settings, CostProfile profile, DateTimeOffset now)
{
    private const int BatchSize = 5000, TrendDays = 30, TrendSearchDays = 60;
    /// <summary>Counting more products one by one takes longer than reading the whole category once.</summary>
    private const int CountedOneByOne = 10;

    private readonly DateOnly _today = TbilisiTime.DayOf(now);
    private readonly HashSet<string> _families = [];
    private readonly HashSet<string> _products = [];
    private readonly Dictionary<string, Product> _knownProducts = [];

    public async Task RunAsync(bool everything, CancellationToken ct)
    {
        db.ChangeTracker.Clear(); // the collector may have used the same context and changed rows without it
        foreach (var product in await db.Products.AsNoTracking().Where(p => p.Category == category).ToListAsync(ct))
            _knownProducts.Add(product.Key, product);

        var changed = db.Listings.Where(x => x.Category == category);
        if (!everything)
            changed = changed.Where(x => x.Valuation == null || x.LastSeen >= x.Valuation.ComputedAt || x.RemovedAt >= x.Valuation.ComputedAt);
        foreach (var ids in (await changed.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct)).Chunk(BatchSize))
            await FindGroupsAsync(ids, ct);

        // Also families without any listing left: their groups lose their price today.
        var families = everything ? await db.ProductGroups.Where(g => g.Category == category).Select(g => g.FamilyKey).Distinct().ToListAsync(ct) : [.. _families];
        var sizes = await db.Listings.Where(x => x.Category == category && x.GroupId != null && (everything || families.Contains(x.Group!.FamilyKey))).GroupBy(x => x.Group!.FamilyKey)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        foreach (var batch in Batches(families, sizes))
            await CalculateAsync(batch, ct);

        await CountProductsAsync(everything, ct);
    }

    private static IEnumerable<List<string>> Batches(List<string> families, Dictionary<string, int> sizes)
    {
        var (batch, size) = (new List<string>(), 0);
        foreach (var family in families)
        {
            batch.Add(family);
            size += sizes.GetValueOrDefault(family) + 1;
            if (size < BatchSize)
                continue;
            yield return batch;
            (batch, size) = ([], 0);
        }
        if (batch.Count > 0)
            yield return batch;
    }

    /// <summary>Puts changed listings into their groups, and gives those without a group their answer.</summary>
    private async Task FindGroupsAsync(long[] ids, CancellationToken ct)
    {
        var listings = await db.Listings.AsNoTracking().Include(x => x.Group).Include(x => x.Valuation).Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        var keys = listings.ToDictionary(x => x, x => Grouping.For(x, kinds));
        var products = listings.ToDictionary(x => x, ProductOf);
        await AddProductsAsync(products.Values.OfType<ProductKey>(), ct);

        var wanted = keys.Values.OfType<GroupKey>().Select(k => k.Key).Distinct().ToList();
        var groups = await db.ProductGroups.Where(g => g.Category == category && wanted.Contains(g.Key)).ToDictionaryAsync(g => g.Key, ct);
        foreach (var x in listings)
        {
            if (keys[x] is not { } key)
                continue;
            if (!groups.TryGetValue(key.Key, out var group))
            {
                groups.Add(key.Key, group = new ProductGroup
                {
                    Category = category, Key = key.Key, FamilyKey = key.Family, Ordinal = key.Ordinal, Name = key.Name, City = key.City,
                    KeyAttributes = key.Attributes, AlikeByTitle = key.AlikeByTitle,
                });
                db.ProductGroups.Add(group);
            }
            group.ProductId ??= products[x] is { } product ? _knownProducts[product.Key].Id : null;
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        // The items of a group are found in CalculateAsync. Copies of homes need the others of their group, so homes without one have none.
        var items = Grouping.DuplicateKeys(listings);
        string? Item(Listing x) => keys[x] is not null ? x.DuplicateKey : category == Categories.RealEstate ? null : items[x];
        var moved = new List<Listing>();
        foreach (var x in listings)
        {
            var group = keys[x] is { } key ? groups[key.Key] : null;
            foreach (var family in new[] { x.Group?.FamilyKey, group?.FamilyKey }.OfType<string>())
                _families.Add(family);
            if (x.GroupId != group?.Id || x.DuplicateKey != Item(x))
                moved.Add(x);
            (x.Group, x.GroupId) = (group, group?.Id);
        }
        await SaveItemsAsync(moved, Item, ct);

        var alone = listings.Where(x => x.Group is null).ToList();
        await SaveValuationsAsync(alone, x => ListingValuer.Value(x, null, Costs.Saved(profile, x.Attributes.PropertyType), settings, now, AdHistory.None), ct);
    }

    private ProductKey? ProductOf(Listing x)
    {
        var product = ProductKey.For(category, x.CategoryCode, x.City, x.Attributes, tree, kinds);
        if (product is not null)
        {
            _products.Add(product.Key);
            if (product.WholeNode(category) is { } node)
                _products.Add(node);
        }
        return product;
    }

    private async Task AddProductsAsync(IEnumerable<ProductKey> products, CancellationToken ct)
    {
        foreach (var product in products.DistinctBy(p => p.Key).Where(p => !_knownProducts.ContainsKey(p.Key)))
        {
            _knownProducts.Add(product.Key, product.ToProduct(category, tree));
            db.Products.Add(_knownProducts[product.Key]);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>All numbers of these families: daily prices, what is a copy, and the advice for every listing.</summary>
    private async Task CalculateAsync(List<string> families, CancellationToken ct)
    {
        var groups = await db.ProductGroups.AsNoTracking().Where(g => g.Category == category && families.Contains(g.FamilyKey)).ToDictionaryAsync(g => g.Id, ct);
        var ids = groups.Keys.Select(id => (int?)id).ToList();
        var listings = await db.Listings.AsNoTracking().Include(x => x.Valuation).Where(x => ids.Contains(x.GroupId)).ToListAsync(ct);
        foreach (var x in listings)
            x.Group = groups[x.GroupId!.Value];
        listings.ForEach(x => ProductOf(x));

        var ads = await db.AdHistoriesAsync([.. listings.Select(x => x.Id)], ct);
        var last = await db.LatestMarketPrices(db.ProductGroups.Where(g => ids.Contains(g.Id))).ToDictionaryAsync(m => m.GroupId, ct);
        var earlier = (await db.MarketPrices.AsNoTracking()
                .Where(m => ids.Contains(m.GroupId) && m.MedianGel != null
                            && m.Day >= _today.AddDays(-TrendSearchDays) && m.Day <= _today.AddDays(-settings.MinHistoryDays)).ToListAsync(ct))
            .ToLookup(m => m.GroupId);

        var views = new Dictionary<Listing, MarketView>();
        var byFamily = listings.ToLookup(x => x.Group!.FamilyKey);
        var items = new Dictionary<Listing, string?>();
        foreach (var family in groups.Values.GroupBy(g => g.FamilyKey))
        {
            List<Listing> members = [.. byFamily[family.Key]];
            var market = new FamilyMarket(members, now, settings);
            foreach (var (listing, item) in Grouping.DuplicateKeys(members))
                items.Add(listing, item);
            foreach (var group in family)
            {
                var row = MarketRow(market, group, earlier[group.Id]);
                // A group without a price has no row, except on the day it loses the price: else its last one would look current for ever.
                // A group that all its listings left today keeps what was true today, and gets that row tomorrow.
                var known = last.GetValueOrDefault(group.Id);
                if (row.MedianGel is not null || known?.MedianGel is not null && (known.Day != _today || market.Members(group.Ordinal).Any()))
                    db.Entry(row).State = known?.Day == _today ? EntityState.Modified : EntityState.Added;
                foreach (var x in market.Members(group.Ordinal))
                    views.Add(x, Judging.View(market, x, row.DaysOnMarket, row.TrendPct, Costs.Saved(profile, x.Attributes.PropertyType)));
            }
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await SaveItemsAsync(listings.Where(x => x.DuplicateKey != items[x]), x => items[x], ct);
        await SaveValuationsAsync(listings, x => ListingValuer.Value(x, views[x], Costs.Saved(profile, x.Attributes.PropertyType), settings, now, ads.GetValueOrDefault(x.Id, AdHistory.None)), ct);
    }

    private MarketPrice MarketRow(FamilyMarket market, ProductGroup group, IEnumerable<MarketPrice> earlier)
    {
        var row = Markets.Row(market, group, market.Stats(group.Ordinal), _today);
        if (market.HistoryDays >= settings.MinHistoryDays)
            row.TrendPct = Trend(row, earlier);
        return row;
    }

    /// <summary>
    /// Against the stored day closest to 30 days ago. Only days with the same basis are comparable. Homes in USD per m², because that
    /// is what most sellers ask: in GEL every move of the exchange rate would look like a trend.
    /// </summary>
    private decimal? Trend(MarketPrice current, IEnumerable<MarketPrice> earlier)
    {
        decimal? Price(MarketPrice m) => category == Categories.RealEstate ? m.MedianPerM2Usd : m.MedianGel;
        var past = earlier.Where(m => m.Basis == current.Basis && Price(m) > 0).MinBy(m => Math.Abs(m.Day.DayNumber - _today.AddDays(-TrendDays).DayNumber));
        return past is null || Price(current) is not { } price ? null : MarketMath.Round(100 * (price / Price(past)!.Value - 1));
    }

    /// <summary>The group (as set on the listing) and the key of the item.</summary>
    private async Task SaveItemsAsync(IEnumerable<Listing> listings, Func<Listing, string?> item, CancellationToken ct)
    {
        var rows = listings.ToList();
        if (rows.Count == 0)
            return;
        await db.Database.ExecuteSqlRawAsync(
            """
            update listings l set group_id = v.group_id, duplicate_key = v.item
            from unnest(@ids, @groups, @items) as v(id, group_id, item) where l.id = v.id
            """,
            [
                new NpgsqlParameter("ids", rows.Select(x => x.Id).ToArray()),
                new NpgsqlParameter("groups", rows.Select(x => x.GroupId).ToArray()),
                new NpgsqlParameter("items", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = rows.Select(item).ToArray() },
            ], ct);
        foreach (var x in rows)
            x.DuplicateKey = item(x);
    }

    /// <summary>Rows that did not change only get the time, so that the next recompute knows that they are done.</summary>
    private async Task SaveValuationsAsync(List<Listing> listings, Func<Listing, ListingValuation> value, CancellationToken ct)
    {
        var ids = listings.Select(x => x.Id).ToList();
        var advised = (await db.AdviceHistory.AsNoTracking().Where(a => ids.Contains(a.ListingId))
                .GroupBy(a => a.ListingId).Select(g => g.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).First()).ToListAsync(ct))
            .ToDictionary(a => a.ListingId);
        var same = new List<long>();
        foreach (var x in listings)
        {
            var valuation = value(x);
            valuation.ComputedAt = now;
            if (x.Valuation is not null && SameAnswer(x.Valuation, valuation))
                same.Add(x.Id);
            else
                db.Entry(valuation).State = x.Valuation is null ? EntityState.Added : EntityState.Modified;
            if (x.Status == ListingStatus.Active && IsNewAdvice(advised.GetValueOrDefault(x.Id), x, valuation))
                db.AdviceHistory.Add(new AdviceHistory
                {
                    ListingId = x.Id, At = now, RuleVersion = ListingValuer.RuleVersion, Verdict = valuation.Verdict, Confidence = valuation.Confidence,
                    Comparables = valuation.Comparables, PriceGel = x.PriceGel, MarketPriceGel = valuation.MarketPriceGel, BelowMarketPct = valuation.BelowMarketPct,
                    MaxBuyGel = valuation.MaxBuyGel, NetProfitGel = valuation.NetProfitGel,
                });
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await db.ListingValuations.Where(v => same.Contains(v.ListingId)).ExecuteUpdateAsync(s => s.SetProperty(v => v.ComputedAt, now), ct);
    }

    private static readonly PropertyInfo[] Answer =
        [.. typeof(ListingValuation).GetProperties().Where(p => p.Name is not (nameof(ListingValuation.ComputedAt) or nameof(ListingValuation.Warnings)))];

    private static bool SameAnswer(ListingValuation a, ListingValuation b) =>
        Answer.All(p => Equals(p.GetValue(a), p.GetValue(b))) && a.Warnings.SequenceEqual(b.Warnings);

    private static bool IsNewAdvice(AdviceHistory? last, Listing x, ListingValuation v) =>
        last is null || last.RuleVersion != ListingValuer.RuleVersion || last.Verdict != v.Verdict || last.Confidence != v.Confidence
        || Moved(last.PriceGel, x.PriceGel) || Moved(last.MarketPriceGel, v.MarketPriceGel);

    private static bool Moved(decimal? from, decimal? to) =>
        from is null || to is null ? from != to : from == 0 || Math.Abs(to.Value / from.Value - 1) >= 0.01m;

    private async Task CountProductsAsync(bool everything, CancellationToken ct)
    {
        var counted = _knownProducts.Values.Where(p => everything || _products.Contains(p.Key)).ToList();
        List<IQueryable<Listing>> sources = everything || counted.Count > CountedOneByOne
            ? [db.Listings.Where(x => x.Category == category)]
            : [.. counted.Select(p => db.SearchListings(category, [p.CategoryCode], p.Filters))];
        var fresh = now.AddDays(-settings.DirectCheckAfterDays);
        var counts = counted.ToDictionary(p => p.Key, _ => new Counts());
        var read = new HashSet<long>();
        foreach (var source in sources)
        {
            var rows = await source.AsNoTracking().Where(x => x.Status == ListingStatus.Active && x.DealType == DealType.Sale).Where(ListingStale.NotStale(db, now)).Select(x => new
            {
                x.Id, x.CategoryCode, x.City, x.Attributes, x.PriceGel, x.LastSeen, x.DuplicateKey, Verdict = (Verdict?)x.Valuation!.Verdict,
            }).ToListAsync(ct);
            foreach (var x in rows.Where(x => read.Add(x.Id)))
            {
                if (ProductKey.For(category, x.CategoryCode, x.City, x.Attributes, tree, kinds) is not { } key)
                    continue;
                var item = x.DuplicateKey ?? $"id:{x.Id}";
                // The page of a place without a brand lists all its goods. A deal counts for one product only, so that sums are right.
                foreach (var count in new[] { key.Key, key.WholeNode(category) }.OfType<string>().Select(counts.GetValueOrDefault).OfType<Counts>())
                {
                    count.Active.Add(item);
                    if (x.PriceGel > 0 && !(x.PriceGel >= count.Lowest))
                        count.Lowest = x.PriceGel;
                    if (!(x.LastSeen <= count.LastSeen))
                        count.LastSeen = x.LastSeen;
                }
                if (x.Verdict == Verdict.Buy && x.LastSeen >= fresh)
                    counts.GetValueOrDefault(key.Key)?.Good.Add(item);
                if (x.Verdict == Verdict.CheckFirst)
                    counts.GetValueOrDefault(key.Key)?.Check.Add(item);
            }
        }
        foreach (var product in counted)
        {
            var count = counts[product.Key];
            count.Check.ExceptWith(count.Good); // one copy of it is a good deal, so it is shown there
            if ((product.ActiveCount, product.GoodDealCount, product.CheckFirstCount, product.LowestPriceGel, product.LastSeen)
                == (count.Active.Count, count.Good.Count, count.Check.Count, count.Lowest, count.LastSeen))
                continue;
            (product.ActiveCount, product.GoodDealCount, product.CheckFirstCount, product.LowestPriceGel, product.LastSeen) =
                (count.Active.Count, count.Good.Count, count.Check.Count, count.Lowest, count.LastSeen);
            db.Entry(product).State = EntityState.Modified;
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private sealed class Counts
    {
        public decimal? Lowest;
        public DateTimeOffset? LastSeen;
        public readonly HashSet<string> Active = [], Good = [], Check = [];
    }
}

/// <summary>Puts the calculation of a family and the rules for one listing together. Used by every place that gives advice.</summary>
internal static class Judging
{
    /// <param name="x">One of the listings of the family.</param>
    public static MarketView View(FamilyMarket market, Listing x, decimal? daysOnMarket, decimal? trendPct, Costs costs)
    {
        var ordinal = x.Group!.Ordinal;
        var stats = market.Stats(ordinal, x);
        return new MarketView(
            stats.Median, stats.Low, stats.High, stats.Used.Count, stats.Confidence, daysOnMarket, trendPct, stats.Reason,
            OtherBuildings(stats, x),
            x.Group.AlikeByTitle,
            // Which site sells best matters only when selling costs something else on each.
            costs.Items.Any(c => c.SellSourceCode is not null) ? Channels.Sell(market, ordinal, costs, x).FirstOrDefault()?.SourceCode : null);
    }

    /// <summary>An unknown or another kind of building among those it was compared with. Counts for homes only.</summary>
    public static bool OtherBuildings(MarketStats stats, Listing x) =>
        stats.Used.Any(c => c.Listing.Attributes.BuildingStatus is not { } status || status != x.Attributes.BuildingStatus);
}

internal static class ValuationQueries
{
    public static async Task<AppSettings> GetSettingsAsync(this AppDbContext db, CancellationToken ct) =>
        (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();

    /// <summary>An empty, not saved profile when there is none.</summary>
    public static async Task<CostProfile> GetCostProfileAsync(this AppDbContext db, string category, CancellationToken ct) =>
        await db.CostProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.Category == category, ct) ?? new CostProfile { Category = category };

    /// <summary>With the brands of stored goods. The other kinds do not look for brands in titles.</summary>
    public static async Task<Kinds> GetKindsAsync(this AppDbContext db, string category, CategoryTree tree, CancellationToken ct) => new(tree,
        category != Categories.General ? [] :
            (await db.Database.SqlQuery<BrandRow>(
                $"select distinct category_code as code, attributes->>'brand' as brand from listings where category = {category} and category_code is not null and attributes->>'brand' <> ''")
                .ToListAsync(ct)).Select(b => (b.Code, b.Brand)));

    private sealed record BrandRow(string Code, string Brand);

    /// <summary>The newest daily row of each of these groups.</summary>
    public static IQueryable<MarketPrice> LatestMarketPrices(this AppDbContext db, IQueryable<ProductGroup> groups) =>
        groups.SelectMany(g => db.MarketPrices.Where(m => m.GroupId == g.Id).OrderByDescending(m => m.Day).Take(1)).AsNoTracking();

    /// <summary>Listings without a change of price are not in the result.</summary>
    public static async Task<Dictionary<long, AdHistory>> AdHistoriesAsync(this AppDbContext db, long[] listingIds, CancellationToken ct) =>
        (await db.ListingSnapshots.AsNoTracking()
            .Where(s => listingIds.Contains(s.ListingId) && s.Reason != SnapshotReason.Heartbeat && s.Price != null
                        && db.ListingSnapshots.Any(c => c.ListingId == s.ListingId && c.Reason == SnapshotReason.Change))
            .OrderBy(s => s.SeenAt).ThenBy(s => s.Id).ToListAsync(ct))
        .GroupBy(s => s.ListingId).ToDictionary(g => g.Key, g => RuleSignals.Drops([.. g]));
}
