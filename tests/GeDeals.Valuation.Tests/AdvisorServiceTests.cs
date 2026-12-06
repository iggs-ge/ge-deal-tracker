using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class AdvisorServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private static IEnumerable<Listing> Cars(int count, decimal price, Action<Listing>? change = null, int year = 2016) =>
        Enumerable.Range(0, count).Select(_ => Car(price, year, change));
    private Task<int> GroupOf(Listing x) => ReadAsync(async db => (await db.Listings.SingleAsync(l => l.Id == x.Id)).GroupId!.Value);

    [Fact]
    public async Task Real_estate_compares_the_two_sites()
    {
        // As the connectors deliver them: only myhome knows the building status.
        static Listing On(string source, decimal perM2, decimal area) => source == "ssge" ? SsGeFlat(perM2 * area, area) : Flat(perM2 * area, area);
        var flat = On("ssge", 3000, 50);
        await SaveAsync([flat,
            .. Enumerable.Range(0, 6).Select(i => On("myhome", 4000, 41 + 2 * i)), .. Enumerable.Range(0, 6).Select(i => On("ssge", 3600, 41 + 2 * i))]);
        await RecomputeAsync();
        var plan = (await AdviseAsync(a => a.GetBuyPlanAsync(flat.Id, default)))!;
        Assert.Equal([("myhome", 200_000m, 4000m), ("ssge", 180_000m, 3600m)], plan.WhereToSell.Select(c => (c.SourceCode, c.MedianGel, c.MedianPerM2Gel!.Value)));
        // Cheap, but ss.ge does not say the condition of the building: nothing says what this one would bring.
        Assert.Equal((Verdict.CheckFirst, null), (plan.Verdict, plan.SuggestedListPriceGel));
        Assert.All(plan.WhereToSell, c => Assert.Null(c.ExpectedNetGel));
        Assert.Equal(190_000, plan.Valuation!.MarketPriceGel); // middle of 3,600 and 4,000 x 50 m2
        var view = (await ProductsAsync(p => p.GetProductAsync(new("flats", new Dictionary<string, FilterValue>()), default)))!;
        Assert.Equal(["ssge", "myhome"], view.WhereToBuy.Select(c => c.SourceCode));
    }

    [Fact]
    public async Task Buy_plan_has_amounts_costs_and_reasons()
    {
        var car = Car(16500, change: x => x.SiteEstimateMinGel = 17000);
        ListingSnapshot Snap(int daysAgo, decimal price, long listing) => new() { ListingId = listing, SeenAt = Now.AddDays(-daysAgo), Price = price, Currency = "GEL", PriceGel = price, Reason = SnapshotReason.Change };
        await SaveAsync([car, .. Cars(16, 20000),
            new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, MinProfitGel = 1000, Costs = [Fixed(800)] }]);
        await SaveAsync(Snap(12, 18000, car.Id), Snap(8, 17000, car.Id), Snap(2, 16500, car.Id));
        await RecomputeAsync();
        var plan = (await AdviseAsync(a => a.GetBuyPlanAsync(car.Id, default)))!;
        Assert.Equal((Verdict.Buy, 16500m, 20000m, 5m, 1000m, 12),
            (plan.Verdict, plan.AskingGel!.Value, plan.SuggestedListPriceGel!.Value, plan.NegotiationPct, plan.MinProfitGel!.Value, plan.MinComparables));
        Assert.Equal((16500m, 14000m, 1700m), (plan.Valuation!.MaxBuyGel!.Value, plan.Valuation.FirstOfferGel!.Value, plan.Valuation.NetProfitGel!.Value));
        Assert.Equal(800, Assert.Single(plan.Costs).AmountGel);
        Assert.Equal([RuleSignal.BelowMarketPct, RuleSignal.PriceDropCount, RuleSignal.BelowSiteEstimate], plan.Reasons.Select(r => r.Signal));
        Assert.Equal(("17.5% below the normal price of 16 similar listings", null, 2m), (plan.Reasons[0].Text, plan.Reasons[0].Threshold, plan.Reasons[1].Value!.Value));
        Assert.Equal(16, Assert.Single(plan.WhereToSell).ListingCount); // without the listing itself
    }

    [Fact]
    public async Task A_normal_price_has_the_costs_at_the_most_to_pay_and_says_what_it_was_compared_with()
    {
        var car = Car(20000);
        await SaveAsync([car, .. Cars(10, 20000), .. Cars(3, 20000, year: 2015), .. Cars(3, 20000, year: 2017),
            new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, Costs = [Fixed(800), new() { Name = "Tax", Type = CostType.PercentOfBuy, Value = 2 }] }]);
        await RecomputeAsync();
        var plan = (await AdviseAsync(a => a.GetBuyPlanAsync(car.Id, default)))!;
        // (19,000 - 800) / 1.12 = 16,250
        Assert.Equal((Verdict.Skip, 16250m, null, 6), (plan.Verdict, plan.Valuation!.MaxBuyGel!.Value, plan.Valuation.FirstOfferGel, plan.FromNeighbours));
        Assert.Equal([800m, 325m], plan.Costs.Select(c => c.AmountGel));

        // Costs that are more than it brings leave nothing to pay. They are shown all the same, at the asking price.
        await ReadAsync(db => db.CostProfiles.Where(p => p.Category == Categories.Cars).ExecuteDeleteAsync());
        await SaveAsync(new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, Costs = [Fixed(30000), new() { Name = "Tax", Type = CostType.PercentOfBuy, Value = 2 }] });
        await RecomputeAsync();
        plan = (await AdviseAsync(a => a.GetBuyPlanAsync(car.Id, default)))!;
        Assert.Equal((Verdict.Skip, null), (plan.Verdict, plan.Valuation!.MaxBuyGel));
        Assert.Equal([30000m, 400m], plan.Costs.Select(c => c.AmountGel));
    }

    [Fact]
    public async Task Buy_plan_gives_no_advice_without_data()
    {
        var alone = Car(15000);
        var unpriced = Phone(null);
        var general = Goods("chairs", "სკამი", 50);
        await SaveAsync([alone, .. Cars(3, 20000), unpriced, general]);
        await RecomputeAsync();
        var plan = (await AdviseAsync(a => a.GetBuyPlanAsync(alone.Id, default)))!;
        Assert.Equal((Verdict.NotEnoughData, null, 3), (plan.Verdict, plan.SuggestedListPriceGel, plan.Valuation!.Comparables));
        Assert.Empty(plan.WhereToSell);
        Assert.Empty(plan.Costs);
        Assert.Empty(plan.Reasons);
        Assert.Equal(3, (await AdviseAsync(a => a.GetComparablesAsync(alone.Id, 20, default))).Count); // still shown, without a median
        Assert.Equal(Verdict.NoPrice, (await AdviseAsync(a => a.GetBuyPlanAsync(unpriced.Id, default)))!.Verdict);
        Assert.Equal(Verdict.NotValued, (await AdviseAsync(a => a.GetBuyPlanAsync(general.Id, default)))!.Verdict);
        Assert.Null(await AdviseAsync(a => a.GetBuyPlanAsync(-1, default)));
    }

    /// <summary>The collector saves page by page, the calculation follows when the run is over.</summary>
    [Fact]
    public async Task Answers_between_collecting_and_calculating()
    {
        var car = Car(15000);
        var flat = Flat(150_000);
        var changed = Flat(200_000);
        await SaveAsync([car, .. Cars(16, 20000), flat, changed, .. Enumerable.Range(0, 16).Select(_ => Flat(200_000))]);
        await RecomputeAsync();
        await ReadAsync(db => db.Listings.Where(x => x.Id == car.Id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Price, (decimal?)null).SetProperty(x => x.Currency, (string?)null).SetProperty(x => x.PriceGel, (decimal?)null).SetProperty(x => x.PriceUsd, (decimal?)null)));
        await ReadAsync(db => db.Listings.Where(x => x.Id == changed.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AreaM2, (decimal?)null)));

        var noPrice = (await AdviseAsync(a => a.GetBuyPlanAsync(car.Id, default)))!;
        Assert.Equal((Verdict.NoPrice, null, null, null), (noPrice.Verdict, noPrice.Valuation, noPrice.AskingGel, noPrice.SuggestedListPriceGel));
        Assert.Empty(noPrice.Costs);
        Assert.Equal(Verdict.Buy, (await AdviseAsync(a => a.GetBuyPlanAsync(flat.Id, default)))!.Verdict);
        Assert.NotNull(await AdviseAsync(async a => await a.GetMarketGroupAsync(await GroupOf(flat), 180, default)));
        Assert.NotNull(await ProductsAsync(p => p.GetProductAsync(new("cars", new Dictionary<string, FilterValue>()), default)));
        var found = await ProductsAsync(p => p.DiscoverAsync(new(null, null, null, null), default));
        Assert.DoesNotContain(found.GoodDeals, x => x.Category == Categories.Cars);
        Assert.Equal(16, (await AdviseAsync(a => a.GetComparablesAsync(flat.Id, 20, default))).Count);
    }

    [Fact]
    public async Task Market_groups_are_found_with_English_and_Georgian_words()
    {
        await SaveAsync([Flat(200_000), Car(20000), Phone(1000),
            new CatalogOption { SourceCode = "ssge", Category = Categories.RealEstate, Field = "district", Value = "ვაკე", SourceValue = "47", ParentValue = "თბილისი" }]);
        await RecomputeAsync();
        async Task<string?> FindAsync(string text) => (await AdviseAsync(a => a.GetMarketGroupsAsync(null, text, 1, 50, default))).Items.SingleOrDefault()?.Category;
        Assert.Equal(Categories.RealEstate, await FindAsync("ბინა"));
        Assert.Equal(Categories.RealEstate, await FindAsync("Flat"));
        Assert.Equal(Categories.Cars, await FindAsync("ჰიბრიდი"));
        Assert.Equal(Categories.Electronics, await FindAsync("მეორადი"));
        Assert.Equal(Categories.RealEstate, await FindAsync("ვაკე"));
        Assert.Equal(Categories.RealEstate, await FindAsync("Vake")); // as the customer sees it
        foreach (var text in new[] { "Tbilisi, Vake", "vake flat", "Tbilisi, Vake, 2-room flat", "ბინა ვაკე თბილისი" })
            Assert.Equal(Categories.RealEstate, await FindAsync(text)); // word by word, in any order
        Assert.Equal(Categories.Cars, await FindAsync("prius ჰიბრიდი 2016"));
        Assert.Null(await FindAsync("vake prius"));
        Assert.Null(await FindAsync("ვერტმფრენი"));
    }

    [Fact]
    public async Task Comparables_are_the_closest_prices_without_the_listing_itself()
    {
        var car = Car(19900);
        await SaveAsync([car, .. Enumerable.Range(0, 10).Select(i => Car(18000 + 500 * i)), Car(300), Car(20000, change: x => x.DealType = DealType.Rent)]);
        await RecomputeAsync();
        var items = await AdviseAsync(a => a.GetComparablesAsync(car.Id, 3, default));
        Assert.Equal([20000m, 19500m, 20500m], items.Select(x => x.PriceGel!.Value));
        Assert.All(items, x => Assert.NotNull(x.GroupName));
        Assert.Empty(await AdviseAsync(a => a.GetComparablesAsync(-1, 3, default)));
    }

    [Fact]
    public async Task Market_groups_are_searched_sorted_and_paged()
    {
        var sameCar = Enumerable.Range(0, 2).Select(_ => Car(22000, 2020, x => x.Vin = "JTDKB20U403012345"));
        await SaveAsync([.. Cars(13, 20000), .. Cars(2, 22000, year: 2020), .. sameCar, .. Enumerable.Range(0, 14).Select(_ => Phone(1500))]);
        await RecomputeAsync();
        await SaveAsync(new ProductGroup { Category = Categories.Cars, Key = "new", FamilyKey = "new", Name = "Nothing in it" });

        var all = await AdviseAsync(a => a.GetMarketGroupsAsync(null, null, 1, 50, default));
        Assert.Equal((3, 1, 50), (all.Total, all.Page, all.PageSize));
        Assert.Equal([14, 13, 0], all.Items.Select(g => g.Latest?.Comparables ?? 0));
        Assert.Equal([DataState.Ok, DataState.Ok, DataState.NotEnoughData], all.Items.Select(g => g.State));
        Assert.Equal([(14, null), (13, null), (3, NotEnoughReason.TooFew)], all.Items.Select(g => (g.ListingCount, g.NotEnoughReason)));
        Assert.Equal([14, 13, 3], all.Items.Select(g => g.Comparables)); // also when they are too few for a price
        Assert.Equal(1500, all.Items[0].Latest!.MedianGel);
        Assert.Equal(DataState.NotEnoughData, all.Items[0].ResaleTime.State); // 20 days of history, nothing was removed

        var page = await AdviseAsync(a => a.GetMarketGroupsAsync(Categories.Cars, " PRIUS ", 2, 1, default));
        Assert.Equal(2, page.Total);
        Assert.Equal(2020, Assert.Single(page.Items).KeyAttributes.Year);
        Assert.Equal(0, (await AdviseAsync(a => a.GetMarketGroupsAsync(null, "%", 1, 50, default))).Total); // not a wildcard
    }

    [Fact]
    public async Task Market_group_returns_its_history()
    {
        var cars = Cars(13, 20000, x => x.FirstSeen = Now.AddDays(-3)).ToList();
        await SaveAsync(cars);
        await RecomputeAsync();
        var id = await GroupOf(cars[0]);
        await SaveAsync(new MarketPrice { GroupId = id, Day = new(2027, 3, 1), MedianGel = 1 }, new MarketPrice { GroupId = id, Day = new(2026, 3, 1), MedianGel = 2 });
        var detail = (await AdviseAsync(a => a.GetMarketGroupAsync(id, 180, default)))!;
        Assert.Equal([1m, 20000m], detail.Points.Select(p => p.MedianGel!.Value));
        Assert.Equal(20000, detail.Group.Latest!.MedianGel);
        Assert.Equal((DataState.Collecting, DataState.Collecting), (detail.Group.ResaleTime.State, detail.Group.Trend.State));
        Assert.Null(await AdviseAsync(a => a.GetMarketGroupAsync(-1, 180, default)));
    }
}
