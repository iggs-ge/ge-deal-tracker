using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>"Check a deal" (docs/TECHNICAL.md, section 7.8). Calculated when it is opened, nothing of it is stored.</summary>
internal sealed class DealCheckService(AppDbContext db, IEvidenceService evidence, TimeProvider clock) : IDealCheckService
{
    /// <summary>What the customer asks about is no part of the market.</summary>
    public const string Source = "check";
    private const int ComparablesShown = 20;
    private static readonly Dictionary<string, FilterValue> NoFilters = [];

    public async Task<DealCheckDto?> GetAsync(int dealCheckId, CancellationToken ct)
    {
        var check = await db.DealChecks.AsNoTracking().SingleOrDefaultAsync(c => c.Id == dealCheckId, ct);
        var tree = await CategoryTree.LoadAsync(db, ct);
        if (check is null || tree.Find(check.CategoryCode) is not { } node)
            return null;
        var now = clock.GetUtcNow();
        var settings = await db.GetSettingsAsync(ct);
        var kinds = await db.GetKindsAsync(node.Category, tree, ct);
        var profile = await db.GetCostProfileAsync(node.Category, ct);
        var x = await ListingAsync(check, node, now, ct);
        var costs = check.Input.Costs is { } entered ? Costs.ForThisItem(profile, entered) : Costs.Saved(profile, x.Attributes.PropertyType);
        var own = await OwnPrices.LoadAsync(db, node.Category, [node.Code], NoFilters, kinds, now, settings, profile, ct);

        var key = Grouping.For(x, kinds);
        FamilyMarket? market = null;
        MarketPrice? latest = null;
        OwnAnswer? ownAnswer = null;
        MarketView? view = null;
        MarketStats? stats = null;
        if (key is not null)
        {
            var link = await ListingLinks.FindAsync(db, check.Input.Url, ct);
            var answer = Compare(key, await AlikeAsync([key.Family]), emptyAgrees: false);
            if (answer.NoPrice || Grouping.HasEmptyPart(key.Family))
            {
                // A field that the customer left empty is no reason to know nothing, and never gives a better answer than a filled one. The
                // item can be one of several kinds, and each has its own price. The lowest one is the careful answer, its name says which
                // kind that is, and nothing is proven.
                var alike = (await AlikeAsync(await AgreeingFamiliesAsync(node.Category, key, ct))).ToLookup(l => l.Group!.FamilyKey);
                var possible = alike.Select(f => f.First().Group!.KeyAttributes).Concat(own.Agreeing(key)).Select(a => Grouping.For(Completed(x, a), kinds)).OfType<GroupKey>()
                    .DistinctBy(k => k.Key).Select(k => Compare(k, [.. alike[k.Family]], emptyAgrees: true)).ToList();
                var lowest = possible.Where(p => p.Final.Median is not null).MinBy(p => p.Final.Median);
                if (lowest is not null && !(answer.Final.Median <= lowest.Final.Median))
                    answer = lowest;
                else if (answer.NoPrice)
                    answer = possible.Prepend(answer).MaxBy(p => p.Final.Used.Count)!;
            }
            (market, stats, ownAnswer) = (answer.Market, answer.Stats, answer.Own);
            x.Group = await db.ProductGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Category == node.Category && g.Key == answer.Group.Key, ct) ?? answer.Group;
            latest = x.Group.Id == 0 ? null : await db.MarketPrices.AsNoTracking().Where(m => m.GroupId == x.Group.Id).OrderByDescending(m => m.Day).FirstOrDefaultAsync(ct);
            view = Judging.View(market, x, latest?.DaysOnMarket, latest?.TrendPct, costs) with { Confidence = stats.Confidence, AlikeByTitle = key.AlikeByTitle };

            Task<List<Listing>> AlikeAsync(List<string> families) => db.FamilyListings(node.Category, families).Where(l => link == null || l.Id != link).ToListAsync(ct);
        }
        if ((stats is null || stats.Reason == NotEnoughReason.TooFew) && ownAnswer?.Stats.Median is null
            && own.SameChoice(x, node) is { } chosen && (stats is null || chosen.Stats.Used.Count > stats.Used.Count))
            ownAnswer = chosen;

        Compared Compare(GroupKey kind, List<Listing> alike, bool emptyAgrees)
        {
            var group = x.Group = OwnPrices.Group(node.Category, kind);
            var family = new FamilyMarket([.. alike, x], now, settings);
            var found = family.Stats(group.Ordinal, x);
            if (emptyAgrees && found.Median is not null)
                found = found with { Confidence = Confidence.Low };
            return new Compared(group, family, found, found.Reason == NotEnoughReason.TooFew ? own.Alike(group, alike, x, emptyAgrees) : null);
        }

        if (ownAnswer is not null)
        {
            stats = ownAnswer.Stats;
            view = new MarketView(stats.Median, stats.Low, stats.High, stats.Used.Count, stats.Confidence, latest?.DaysOnMarket, latest?.TrendPct, stats.Reason,
                MixedBuildings: Judging.OtherBuildings(stats, x), AlikeByTitle: key?.AlikeByTitle == true, UnitResale: ownAnswer.UnitResale, Own: true);
        }
        var valuation = ListingValuer.Value(x, view, costs, settings, now, AdHistory.None);
        var sell = market is null || ownAnswer is not null || valuation.MarketPriceGel is null ? [] : Channels.Sell(market, x.Group!.Ordinal, costs, x);
        return new DealCheckDto(check.Id, check.CreatedAt, check.Input, node.Category,
            BuyPlans.Plan(x, valuation, valuation.Verdict, costs, sell,
                FamilyMarket.ResaleTime(latest?.DaysOnMarket, latest?.RemovedCount ?? 0, market?.HistoryDays ?? settings.MinHistoryDays, settings),
                FamilyMarket.Trend(latest?.TrendPct, market?.HistoryDays ?? settings.MinHistoryDays, settings), [], settings,
                ownAnswer is null ? settings.MinComparables : OwnPrices.MinComparables, stats?.FromNeighbours ?? 0),
            stats is null ? null : Markets.Range(ownAnswer?.GroupName ?? x.Group!.Name, stats, node.Category == Categories.RealEstate, ownAnswer),
            stats is null ? [] : Markets.Closest(stats, x.PriceGel, ComparablesShown),
            [.. (ownAnswer?.Prices ?? []).Select(p => p.ToDto())],
            await evidence.ForDealCheckAsync(check.Id, ct), await evidence.ChecklistAsync(null, check.Id, ct));
    }

    /// <summary>The item as one kind that it can be.</summary>
    /// <param name="Own">When there are too few collected ones.</param>
    private sealed record Compared(ProductGroup Group, FamilyMarket Market, MarketStats Stats, OwnAnswer? Own)
    {
        public MarketStats Final => Own?.Stats ?? Stats;
        public bool NoPrice => Stats.Reason == NotEnoughReason.TooFew && Own?.Stats.Median is null;
    }

    /// <summary>The item with what another one says where the customer left a field empty. The number of pieces is never guessed.</summary>
    private static Listing Completed(Listing x, ListingAttributes other)
    {
        var a = x.Attributes;
        return new Listing
        {
            SourceCode = x.SourceCode, ExternalId = x.ExternalId, Url = x.Url, Title = x.Title, Category = x.Category, CategoryCode = x.CategoryCode, DealType = x.DealType,
            City = x.City, AreaM2 = x.AreaM2,
            Attributes = a with
            {
                Engine = a.Engine ?? other.Engine, Gearbox = a.Gearbox ?? other.Gearbox, CustomsCleared = a.CustomsCleared ?? other.CustomsCleared,
                Rooms = a.Rooms ?? other.Rooms, StorageGb = a.StorageGb ?? other.StorageGb, Condition = a.Condition ?? other.Condition, Size = a.Size ?? other.Size,
            },
        };
    }

    /// <summary>The stored families that agree with everything the customer said.</summary>
    private async Task<List<string>> AgreeingFamiliesAsync(string category, GroupKey key, CancellationToken ct)
    {
        var said = key.Family.Split("|?")[0];
        var families = await db.ProductGroups.Where(g => g.Category == category && g.FamilyKey.StartsWith(said)).Select(g => g.FamilyKey).Distinct().ToListAsync(ct);
        return [.. families.Where(f => Grouping.Agrees(key.Family, f, bothWays: false))];
    }

    public Task<BuyPlanDto?> PlanWithCostsAsync(long listingId, IReadOnlyList<CostItem>? costs, CancellationToken ct) =>
        BuyPlans.ForListingAsync(db, listingId, costs, clock.GetUtcNow(), ct);

    /// <summary>What the customer told, as if it was collected now. It is never saved.</summary>
    private async Task<Listing> ListingAsync(DealCheck check, CategoryNode node, DateTimeOffset now, CancellationToken ct)
    {
        var input = check.Input;
        var rates = await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == input.Currency || r.Currency == "USD")
            .GroupBy(r => r.Currency).Select(g => g.OrderByDescending(r => r.ValidFrom).First()).ToDictionaryAsync(r => r.Currency, r => r.GelPerUnit, ct);
        var gel = input.Currency == "GEL" ? input.Price : rates.TryGetValue(input.Currency, out var rate) ? MarketMath.Round(input.Price * rate) : (decimal?)null;
        return new Listing
        {
            SourceCode = Source, ExternalId = check.Id.ToString(), Url = input.Url ?? "", Title = input.Title, Category = node.Category, CategoryCode = node.Code,
            DealType = DealType.Sale, Status = ListingStatus.Active, City = input.City, AreaM2 = input.AreaM2, Vin = input.Vin, Attributes = input.Attributes,
            Price = input.Price, Currency = input.Currency, PriceGel = gel,
            PriceUsd = input.Currency == "USD" ? input.Price : gel is not null && rates.TryGetValue("USD", out var usd) ? MarketMath.Round(gel.Value / usd) : null,
            FirstSeen = now, LastSeen = now,
        };
    }
}
