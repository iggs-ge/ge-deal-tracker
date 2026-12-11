using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

public class DatabaseTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Migration_matches_the_model()
    {
        await using var db = database.NewContext();
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    /// <summary>"Same in the USA?" looks shop items up by barcode (AbroadPairEndpoints.PairsAsync): without an index that reads the whole table.</summary>
    [Fact]
    public async Task Shop_items_are_found_by_barcode_through_an_index()
    {
        await using var db = database.NewContext();
        var indexes = await db.Database.SqlQueryRaw<string>("select indexdef as \"Value\" from pg_indexes where tablename = 'shop_items'").ToListAsync();
        Assert.Contains(indexes, x => x.Contains("(barcode)", StringComparison.Ordinal) && x.Contains("barcode IS NOT NULL", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Seeder_creates_configuration_once_and_no_listings()
    {
        await using (var db = database.NewContext())
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        await using (var db = database.NewContext())
        {
            db.FocusTargets.Remove(await db.FocusTargets.FirstAsync(t => t.Category == Categories.Parts));
            await db.SaveChangesAsync();
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        }

        await using var check = database.NewContext();
        Assert.Equal(23 + ShopSites.All.Count + GeDeals.Core.Abroad.AbroadCatalog.Sources.Count + UsShops.Research.Count(r => r.Shopify), await check.Sources.CountAsync());
        Assert.Equal(276, await check.Shops.CountAsync()); // two of the rows were known before as shops without a site
        Assert.Equal(3, await check.FocusTargets.CountAsync());
        Assert.All(await check.CostProfiles.ToListAsync(), p => Assert.False(p.CostsSet));
        Assert.Empty(await check.Listings.ToListAsync());
        var cars = await check.FocusTargets.Include(t => t.Rules).SingleAsync(t => t.Category == Categories.Cars);
        Assert.Equal(4, cars.Rules.Count);
        var goodDeals = await check.Rules.Include(r => r.FocusTargets).SingleAsync(r => r.IsDefault);
        Assert.Equal((RuleSignal.GoodDeal, 3), (Assert.Single(goodDeals.Conditions).Signal, goodDeals.FocusTargets.Count));
        Assert.Equal(25000, cars.Filters["price"].Max);
        Assert.Equal(20, (await check.Settings.SingleAsync()).Data.SweepPagesPerDay);
    }

    [Fact]
    public async Task Json_columns_notice_changes_made_in_place()
    {
        int id;
        await using (var db = database.NewContext())
        {
            var target = new FocusTarget { Name = "test", Category = Categories.Cars };
            db.Add(target);
            await db.SaveChangesAsync();
            id = target.Id;
            target.Filters["year"] = new FilterValue { Min = 2016 };
            await db.SaveChangesAsync();
        }
        await using var check = database.NewContext();
        var saved = await check.FocusTargets.SingleAsync(t => t.Id == id);
        Assert.Equal(2016, saved.Filters["year"].Min);
        check.Remove(saved);
        await check.SaveChangesAsync();
    }
}
