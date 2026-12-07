using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>Choosing a product and seeing what is worth buying (docs/TECHNICAL.md, sections 7.5 to 7.7).</summary>
internal sealed partial class ProductService(AppDbContext db, IEvidenceService evidence, TimeProvider clock) : IProductService
{
    private const int ProductsFound = 10, ListingsFound = 10, ListShown = 20, BestShown = 5, ProductsShown = 50, BestOfProduct = 3, ManyDeals = 5;

    /// <summary>What the customer wishes, not what the thing is. Without them there can be listings, also when the sites are stopped.</summary>
    private static readonly string[] Wishes = ["title", "price", "city", "sellerType"];

    private static readonly string[] Marketplaces = [.. CategoryCatalog.All.SelectMany(c => c.SourceCodes).Distinct()];

    /// <summary>A well-known name in all its spellings: "აიფონი" and "iphone".</summary>
    private static readonly ILookup<string, string[]> Spellings = CategorySeed.Flatten().SelectMany(n => n.Seed.Names ?? [])
        .Select(n => n.Value.Append(n.Key).Select(SearchText.Normalize).Distinct().ToArray()).SelectMany(all => all.Select(s => (s, all))).ToLookup(x => x.s, x => x.all);

    public async Task<SearchDto> SearchAsync(string text, CancellationToken ct)
    {
        var tree = await CategoryTree.LoadAsync(db, ct);
        var now = clock.GetUtcNow();
        var link = await ListingLinks.FindAsync(db, text, ct) is { } id ? (await SummariesAsync([id], now, ct)).SingleOrDefault() : null;
        var (product, price) = SearchChoices.HighestPrice(text);
        var words = SearchText.Words(product);
        if (words.Length == 0 && price is null)
            return new SearchDto([], [], [], [], null);

        var options = await db.CatalogOptions.AsNoTracking().ToListAsync(ct);
        var places = SearchChoices.Categories(product, tree).Select(n => n.Code).ToList();
        var nodes = places.Count == 0 ? [] : (await CategoryCoverage.LoadAsync(db, tree, now, ct)).Where(n => places.Contains(n.Code)).OrderBy(n => places.IndexOf(n.Code)).ToList();

        // A product has no year and no number of rooms: those lead to the choices.
        var products = db.Products.AsNoTracking();
        var named = words.Where((w, i) => !Year().IsMatch(w) && !Rooms().IsMatch(w) && !(i + 1 < words.Length && Rooms().IsMatch(words[i + 1]) && w.All(char.IsDigit))).ToList();
        foreach (var word in named)
        {
            var forms = Forms(word);
            products = products.Where(p => forms.Any(f => p.SearchText.Contains(f)));
        }
        var listings = db.Listings.Where(x => x.Status == ListingStatus.Active && x.DealType == DealType.Sale);
        if (price is not null)
            listings = listings.Where(x => (price.Currency == "USD" ? x.PriceUsd : x.PriceGel) <= price.Max);
        foreach (var word in words)
        {
            var forms = Forms(word);
            listings = listings.Where(x => forms.Any(f => x.SearchText.Contains(f)));
        }
        return new SearchDto(
            SearchChoices.Of(text, tree, options, TbilisiTime.DayOf(now).Year), nodes,
            named.Count == 0 ? [] : [.. (await products.OrderByDescending(p => p.ActiveCount).ThenBy(p => p.Name).Take(ProductsFound).ToListAsync(ct)).Select(p => p.ToDto())],
            await SummariesAsync(await listings.OrderByDescending(x => x.FirstSeen).ThenByDescending(x => x.Id).Take(ListingsFound).Select(x => x.Id).ToListAsync(ct), now, ct), link);
    }

    /// <summary>A long word also without its ending, and a well-known name in every spelling.</summary>
    private static string[] Forms(string word)
    {
        var forms = SearchText.Forms(word);
        return [.. forms.Concat(forms.SelectMany(f => Spellings[f]).SelectMany(s => s)).Distinct()];
    }

    private async Task<IReadOnlyList<ListingSummaryDto>> SummariesAsync(List<long> ids, DateTimeOffset now, CancellationToken ct)
    {
        var stopped = await ListingStale.StoppedAsync(db, ct);
        return [.. (await db.Listings.AsNoTracking().Include(x => x.Group).Include(x => x.Valuation).Where(x => ids.Contains(x.Id)).ToListAsync(ct))
            .OrderBy(x => ids.IndexOf(x.Id)).Select(x => x.ToSummaryDto(staleSince: ListingStale.Since(x, stopped, now)))];
    }

    // ---- product page ----

    public async Task<ProductViewDto?> GetProductAsync(ProductQuery query, CancellationToken ct)
    {
        query = Follows.Normalize(query);
        var tree = await CategoryTree.LoadAsync(db, ct);
        if (tree.Find(query.CategoryCode) is not { } node)
            return null;
        var now = clock.GetUtcNow();
        var settings = await db.GetSettingsAsync(ct);
        var profile = await db.GetCostProfileAsync(node.Category, ct);
        var kinds = await db.GetKindsAsync(node.Category, tree, ct);
        var codes = tree.WithDescendants(node.Code);
        var forPrice = FocusFilters.ForPrice(node.Category, query.Filters);

        var offers = await OffersAsync(OnSale(db.SearchListings(node.Category, codes, query.Filters)), now, ct);
        var ranked = new RankedOffers(offers, now, settings);
        var market = FocusFilters.Key(forPrice) == FocusFilters.Key(query.Filters) ? offers
            : await OffersAsync(OnSale(db.SearchListings(node.Category, codes, forPrice)), now, ct);
        var own = await OwnPrices.LoadAsync(db, node.Category, codes, forPrice, kinds, now, settings, profile, ct);
        var prices = await PricesAsync(node, market, own, tree, profile, settings, now, ct);

        var sites = (await CategoryCoverage.LoadAsync(db, tree, now, ct)).Single(n => n.Code == node.Code).Sites;
        var key = FocusFilters.Key(query.Filters);
        async Task<int> CountWithoutAsync(params string[] fields) =>
            offers.Count > 0 || !fields.Any(query.Filters.ContainsKey) ? 0
            : (await OffersAsync(OnSale(db.SearchListings(node.Category, codes, query.Filters.Where(f => !fields.Contains(f.Key)).ToDictionary())), now, ct)).Select(o => o.Item).Distinct().Count();
        var withoutWords = await CountWithoutAsync("title");
        return new ProductViewDto(
            query, (await ProductAsync(node, query, tree, kinds, ct))?.ToDto(), ranked.Items.Count, ranked.Items.Count(o => o.PriceGel > 0), ranked.Items.Count(o => o.MarketPriceGel is not null),
            offers.Count > 0 ? null : withoutWords > 0 || await CountWithoutAsync(Wishes) > 0 ? EmptyReason.NothingFound : WhyEmpty(sites), withoutWords, prices.Reason, sites, offers.Max(o => (DateTimeOffset?)o.FirstSeen),
            prices.NormalPrice, prices.MostToPayGel, prices.Groups,
            await ranked.LoadAsync(db, ranked.Good.Take(ListShown), ct), ranked.Good.Count,
            await ranked.LoadAsync(db, ranked.CheckFirst.Take(ListShown), ct), ranked.CheckFirst.Count,
            await ranked.LoadAsync(db, ranked.Others.Take(ListShown), ct),
            prices.WhereToBuy, prices.WhereToSell, prices.ResaleTime, prices.Trend,
            (await Follows.FindAsync(db, query, ct))?.Id,
            (await db.LiveChecks.AsNoTracking().Where(c => c.CategoryCode == node.Code && (c.ExpiresAt == null || c.ExpiresAt > now)).OrderByDescending(c => c.Id).ToListAsync(ct))
                .FirstOrDefault(c => FocusFilters.Key(Follows.Normalize(new(c.CategoryCode, c.Filters)).Filters) == key)?.ToDto(),
            own.Count, await evidence.ForProductAsync(query, ct));
    }

    private static EmptyReason WhyEmpty(IReadOnlyList<CategorySiteDto> sites)
    {
        var usable = sites.Where(s => CanRead(s.Health)).ToList();
        return usable.Count == 0 ? EmptyReason.SiteStopped
            : !usable.Any(s => s.CategoryKnown) ? EmptyReason.NoSite
            : usable.Any(s => s is { CategoryKnown: true, LastReadAt: null }) ? EmptyReason.NotReadYet
            : EmptyReason.NothingFound;
    }

    private static bool CanRead(SourceHealth health) => health is not (SourceHealth.Blocked or SourceHealth.Off);

    private static IQueryable<Listing> OnSale(IQueryable<Listing> listings) =>
        listings.AsNoTracking().Where(x => x.Status == ListingStatus.Active && x.DealType == DealType.Sale);

    private async Task<List<Offer>> OffersAsync(IQueryable<Listing> listings, DateTimeOffset now, CancellationToken ct)
    {
        var (stopped, staleBefore) = ((await ListingStale.StoppedAsync(db, ct)).ToList(), now.AddDays(-ListingStale.Days));
        return (await listings.Select(x => new
        {
            x.Id, x.DuplicateKey, x.GroupId, x.PriceGel, x.FirstSeen, x.LastSeen, Verdict = (Verdict?)x.Valuation!.Verdict, Confidence = (Confidence?)x.Valuation.Confidence,
            x.Valuation.BelowMarketPct, x.Valuation.MarketPriceGel, x.Valuation.Score, x.Valuation.Warnings, Stale = x.LastSeen < staleBefore && stopped.Contains(x.SourceCode),
        }).ToListAsync(ct)).ConvertAll(x => new Offer(
            x.Id, x.DuplicateKey ?? $"id:{x.Id}", x.GroupId, x.PriceGel, x.FirstSeen, x.LastSeen, x.Verdict ?? Verdict.NotValued, x.Confidence ?? Confidence.None,
            x.BelowMarketPct, x.MarketPriceGel, x.Score, x.Warnings?.Contains(WarningCode.SuspiciousPrice) == true, Stale: x.Stale));
    }

    private async Task<ChoicePrices> PricesAsync(
        CategoryNode node, List<Offer> market, OwnPrices own, CategoryTree tree, CostProfile profile, AppSettings settings, DateTimeOffset now, CancellationToken ct)
    {
        var counts = market.Where(o => o.GroupId is not null && !o.Stale).GroupBy(o => o.GroupId!.Value).ToDictionary(g => g.Key, g => g.Select(o => o.Item).Distinct().Count());
        var several = await db.ProductGroups.Where(g => counts.Keys.Contains(g.Id) && g.ProductId != null).Select(g => g.ProductId).Distinct().CountAsync(ct) > 1;
        var ids = counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).Take(ChoicePrices.GroupsShown).Select(c => c.Key).ToList();
        var groups = (await db.ProductGroups.AsNoTracking().Where(g => ids.Contains(g.Id)).ToListAsync(ct)).OrderBy(g => ids.IndexOf(g.Id)).ToList();
        var trends = await db.LatestMarketPrices(db.ProductGroups.Where(g => ids.Contains(g.Id))).ToDictionaryAsync(m => m.GroupId, m => m.TrendPct, ct);
        return ChoicePrices.Of(node, [.. groups.Select(g => (g, counts[g.Id]))], several, await db.FamiliesAsync(groups, now, settings, ct), trends, own, tree, profile, settings,
            TbilisiTime.DayOf(now));
    }

    /// <summary>The product that is exactly this choice, or null.</summary>
    private async Task<Product?> ProductAsync(CategoryNode node, ProductQuery query, CategoryTree tree, Kinds kinds, CancellationToken ct)
    {
        string? Only(string field) => query.Filters.GetValueOrDefault(field)?.In is [var value] ? value : null;
        var attributes = new ListingAttributes { Make = Only("make"), Model = Only("model"), Brand = Only("brand"), PartType = Only("partType"), PropertyType = Only("propertyType"), District = Only("district") };
        var key = ProductKey.For(node.Category, node.Code, Only("city"), attributes, tree, kinds);
        return key is null || key.Filters.Count != query.Filters.Count ? null
            : await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Category == node.Category && p.Key == key.Key, ct);
    }

    // ---- what is worth buying ----

    public async Task<DiscoverDto> DiscoverAsync(DiscoverQuery query, CancellationToken ct)
    {
        var tree = await CategoryTree.LoadAsync(db, ct);
        var now = clock.GetUtcNow();
        var settings = await db.GetSettingsAsync(ct);
        var city = query.City?.Trim().ToLowerInvariant();
        var onSale = db.Listings.Where(x => x.Status == ListingStatus.Active && x.DealType == DealType.Sale);
        if (query.CategoryCode is not null || query.MaxSize is not null)
        {
            var codes = (query.CategoryCode is null ? tree.Nodes.Keys : tree.WithDescendants(query.CategoryCode))
                .Where(c => query.MaxSize is null || tree.Nodes[c].Size <= query.MaxSize).ToList();
            onSale = onSale.Where(x => codes.Contains(x.CategoryCode!));
        }
        if (!string.IsNullOrEmpty(city))
            onSale = onSale.Where(x => x.City!.ToLower() == city);

        var margin = 1 + settings.MarginPct / 100;
        var profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);
        // A check first listing has no resale price, so only the costs of buying are known. Without costs the margin stands for them.
        decimal Needed(string category, string source, string? propertyType, decimal? area, decimal price) =>
            profiles.GetValueOrDefault(category) is not { CostsSet: true } profile ? price * margin
            : Costs.Saved(profile, propertyType).On(source) is var costs ? price * (1 + costs.Percent(CostType.PercentOfBuy)) + costs.Fixed(area ?? 0) : price;
        var rows = (await onSale.Where(x => x.PriceGel > 0 && (x.Valuation!.Verdict == Verdict.Buy || x.Valuation.Verdict == Verdict.CheckFirst))
            .Select(x => new
            {
                x.Id, x.DuplicateKey, x.GroupId, x.PriceGel, x.FirstSeen, x.LastSeen, x.Group!.ProductId, x.Valuation!.Verdict, x.Valuation.Confidence, x.Valuation.BelowMarketPct,
                x.Valuation.MarketPriceGel, x.Valuation.Score, x.Valuation.Warnings, x.Valuation.CostsSet, x.Valuation.RoiPct, x.Valuation.RoomGel, x.Valuation.TotalCostGel,
                x.Category, x.SourceCode, x.AreaM2, x.Attributes,
            }).ToListAsync(ct))
            .Select(x => (Row: x, Total: x.TotalCostGel ?? Needed(x.Category, x.SourceCode, x.Attributes.PropertyType, x.AreaM2, x.PriceGel!.Value))).ToList();
        var facts = rows.ToDictionary(x => x.Row.Id, x => x.Row);
        var needed = rows.ToDictionary(x => x.Row.Id, x => x.Total);
        var offers = facts.Values.Select(x => new Offer(
            x.Id, x.DuplicateKey ?? $"id:{x.Id}", x.GroupId, x.PriceGel, x.FirstSeen, x.LastSeen, x.Verdict, x.Confidence, x.BelowMarketPct, x.MarketPriceGel, x.Score,
            x.Warnings.Contains(WarningCode.SuspiciousPrice))).ToLookup(o => query.BudgetGel is null || needed[o.Id] <= query.BudgetGel);
        var ranked = new RankedOffers(offers[true], now, settings);
        var above = new RankedOffers(offers[false], now, settings);

        var checks = ranked.CheckFirst.ToLookup(o => facts[o.Id].ProductId);
        var products = ranked.Good.ToLookup(o => facts[o.Id].ProductId) is var good
            ? good.Select(g => g.Key).Union(checks.Select(g => g.Key)).OfType<int>().Select(id => (Id: id, Good: good[id].ToList(), Check: checks[id].ToList(), Score: ScoreOf([.. good[id]])))
                .OrderByDescending(p => p.Good.Count > 0).ThenByDescending(p => p.Score).ThenByDescending(p => p.Check.Count).ThenBy(p => p.Id).ToList()
            : [];
        var shown = products.Take(ProductsShown).ToList();
        var ids = shown.Select(p => p.Id).ToList();
        var stored = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var best = (await ranked.LoadAsync(db, shown.Select(p => p.Good.Concat(p.Check).First()), ct)).ToDictionary(x => x.Id);
        var groupIds = best.Values.Select(x => x.GroupId!.Value).Distinct().ToList();
        var markets = await db.LatestMarketPrices(db.ProductGroups.Where(g => groupIds.Contains(g.Id))).ToDictionaryAsync(m => m.GroupId, ct);

        var health = await db.SourceHealthAsync(now, ct);
        return new DiscoverDto(
            await ranked.LoadAsync(db, ranked.Good.Take(BestShown), ct), ranked.Good.Count, await ranked.LoadAsync(db, ranked.CheckFirst.Take(BestShown), ct), ranked.CheckFirst.Count,
            [.. shown.Where(p => stored.ContainsKey(p.Id)).Select(Product)], products.Count, above.Good.Count + above.CheckFirst.Count,
            await onSale.Where(x => x.PriceGel > 0).MinAsync(x => x.PriceGel, ct), await onSale.MaxAsync(x => (DateTimeOffset?)x.FirstSeen, ct),
            Marketplaces.Any(s => health.TryGetValue(s, out var h) && CanRead(h.Health)));

        // A single lucky number counts half as much as five deals.
        static decimal ScoreOf(List<Offer> good) =>
            good.Count == 0 ? 0 : good.Take(BestOfProduct).Average(o => o.Score ?? 0) * (0.5m + 0.5m * Math.Min(1, (decimal)good.Count / ManyDeals));

        DiscoverProductDto Product((int Id, List<Offer> Good, List<Offer> Check, decimal Score) p)
        {
            var product = stored[p.Id];
            var first = p.Good.Concat(p.Check).First();
            var market = markets.GetValueOrDefault(first.GroupId!.Value);
            var returns = p.Good.Select(o => facts[o.Id]).Select(x => x.RoiPct ?? 100 * x.RoomGel / x.PriceGel).OfType<decimal>().Order().ToList();
            return new DiscoverProductDto(
                product.ToDto(), tree.Nodes[product.CategoryCode].Size, p.Good.Count, p.Check.Count, facts[first.Id].CostsSet, returns.Count == 0 ? null : MarketMath.Round(MarketMath.Median(returns)),
                MarketMath.Round((p.Good.Count > 0 ? p.Good : p.Check).Min(o => needed[o.Id])),
                FamilyMarket.ResaleTime(market?.DaysOnMarket, market?.RemovedCount ?? 0, market?.DaysOnMarket is null ? 0 : settings.MinHistoryDays, settings),
                first.Confidence, MarketMath.Round(p.Score), best[first.Id]);
        }
    }

    // ---- result of a live check ----

    public async Task<LiveCheckResultDto?> GetLiveCheckResultAsync(int liveCheckId, CancellationToken ct)
    {
        var check = await db.LiveChecks.AsNoTracking().SingleOrDefaultAsync(c => c.Id == liveCheckId, ct);
        var tree = await CategoryTree.LoadAsync(db, ct);
        if (check is null || tree.Find(check.CategoryCode) is not { } node)
            return null;
        var now = clock.GetUtcNow();
        var settings = await db.GetSettingsAsync(ct);
        var profile = await db.GetCostProfileAsync(node.Category, ct);
        var kinds = await db.GetKindsAsync(node.Category, tree, ct);
        var codes = tree.WithDescendants(node.Code);
        var filters = Follows.Normalize(new(check.CategoryCode, check.Filters)).Filters;
        var forPrice = FocusFilters.ForPrice(node.Category, filters);

        // What the check has read, and what the app has stored of the same kind.
        var read = await db.LiveCheckListings.AsNoTracking().Include(l => l.Listing).Where(l => l.LiveCheckId == liveCheckId).ToListAsync(ct);
        var since = FamilyMarket.Window(now, settings);
        var stored = await db.SearchListings(node.Category, codes, FocusFilters.Similar(node.Category, filters)).AsNoTracking().Where(x => x.LastSeen >= since).ToListAsync(ct);
        List<Listing> all =
        [
            .. read.Select(l => l.Listing ?? l.Data?.ToListing(l.SourceCode, l.ExternalId, l.SeenAt)).OfType<Listing>().Where(x => x.Category == node.Category)
                .Concat(stored).DistinctBy(x => (x.SourceCode, x.ExternalId)),
        ];

        var keys = all.ToDictionary(x => x, x => Grouping.For(x, kinds));
        var wanted = keys.Values.OfType<GroupKey>().Select(k => k.Key).Distinct().ToList();
        var groups = await db.ProductGroups.AsNoTracking().Where(g => g.Category == node.Category && wanted.Contains(g.Key)).ToDictionaryAsync(g => g.Key, ct);
        foreach (var x in all)
        {
            var key = keys[x];
            if (key is not null && !groups.ContainsKey(key.Key))
                groups.Add(key.Key, OwnPrices.Group(node.Category, key));
            x.Group = key is null ? null : groups[key.Key];
            x.GroupId = x.Group?.Id;
        }
        var families = all.Where(x => x.Group is not null).GroupBy(x => x.Group!.FamilyKey).ToDictionary(g => g.Key, g => new FamilyMarket([.. g], now, settings));
        var storedGroups = groups.Values.Where(g => g.Id != 0).Select(g => g.Id).ToList();
        var latest = await db.LatestMarketPrices(db.ProductGroups.Where(g => storedGroups.Contains(g.Id))).ToDictionaryAsync(m => m.GroupId, ct);

        var items = Grouping.ItemKeys(all);
        bool ForSale(Listing x) => x.Status == ListingStatus.Active && x.DealType == DealType.Sale;
        var matches = all.Where(x => ForSale(x) && codes.Contains(x.CategoryCode) && FocusFilters.Matches(x, filters)).ToList();
        var ads = await db.AdHistoriesAsync([.. matches.Where(x => x.Id != 0).Select(x => x.Id)], ct);
        foreach (var x in matches)
        {
            var costs = Costs.Saved(profile, x.Attributes.PropertyType);
            var row = x.Group is null ? null : latest.GetValueOrDefault(x.Group.Id);
            x.Valuation = ListingValuer.Value(x, x.Group is null ? null : Judging.View(families[x.Group.FamilyKey], x, row?.DaysOnMarket, row?.TrendPct, costs),
                costs, settings, now, ads.GetValueOrDefault(x.Id, AdHistory.None));
        }
        var ranked = new RankedOffers(matches.Select(x => Offer.Of(x, items[x])), now, settings);

        var market = all.Where(x => ForSale(x) && codes.Contains(x.CategoryCode) && FocusFilters.Matches(x, forPrice)).ToList();
        var stopped = await ListingStale.StoppedAsync(db, ct);
        var counted = market.Where(x => x.Group is not null && ListingStale.Since(x, stopped, now) is null).GroupBy(x => x.Group!).Select(g => (g.Key, Count: g.Select(x => items[x]).Distinct().Count()))
            .OrderByDescending(g => g.Count).ThenBy(g => g.Key.Name, StringComparer.Ordinal).Take(ChoicePrices.GroupsShown).ToList();
        var several = market.Where(x => x.Group is not null).Select(x => ProductKey.For(node.Category, x.CategoryCode, x.City, x.Attributes, tree, kinds)?.Key).OfType<string>().Distinct().Count() > 1;
        var own = await OwnPrices.LoadAsync(db, node.Category, codes, forPrice, kinds, now, settings, profile, ct);
        var prices = ChoicePrices.Of(node, counted, several, families, latest.ToDictionary(m => m.Key, m => m.Value.TrendPct), own, tree, profile, settings, TbilisiTime.DayOf(now));
        return new LiveCheckResultDto(
            check.ToDto(), ranked.Items.Count, prices.NormalPrice?.Comparables ?? 0, prices.NormalPrice, prices.Reason, prices.MostToPayGel, prices.Groups,
            await ranked.LoadAsync(db, ranked.Good.Take(ListShown), ct), await ranked.LoadAsync(db, ranked.CheckFirst.Take(ListShown), ct), await ranked.LoadAsync(db, ranked.Others.Take(ListShown), ct));
    }

    [GeneratedRegex("^(19|20)[0-9]{2}$")]
    private static partial Regex Year();

    [GeneratedRegex("^(otakh|room)")]
    private static partial Regex Rooms();
}
