using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api;

/// <summary>What happens to the database before the port opens.</summary>
internal static class DatabaseStart
{
    /// <param name="server">Server mode passed its start checks (docs/PLAN_0.13.md, section 11.2).</param>
    public static async Task RunAsync(IServiceProvider services, ILogger logger, bool server)
    {
        // Before any connection, dump, migration or repair: a copy on another port must never change ge_deals (docs/PLAN_0.10.md, section 8.4).
        var configuration = services.GetRequiredService<IConfiguration>();
        if (AppHost.Refusal(AppHost.ConnectionString(configuration), AppHost.Port(configuration), server) is { } refusal)
        {
            logger.LogCritical("{Refusal}", refusal);
            throw new InvalidOperationException(refusal);
        }
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        if ((await db.Database.GetAppliedMigrationsAsync()).Any() && (await db.Database.GetPendingMigrationsAsync()).Any())
        {
            // When this fails the app does not start, and nothing has changed.
            logger.LogInformation("The database is saved before it is updated");
            await scope.ServiceProvider.GetRequiredService<Backup>().BeforeUpdateAsync(clock.GetUtcNow(), default);
        }
        await db.Database.MigrateAsync();
        await DatabaseSeeder.EnsureAsync(db, clock);
        if (await new ShopRepair(db).RunAsync(default) is { } repaired)
            logger.LogInformation("Goods of shops after the update: {Kinds} kinds, {Sizes} sizes, {Brands} brands and {Barcodes} barcodes corrected, {Joined} products joined",
                repaired.Kinds, repaired.Sizes, repaired.Brands, repaired.Barcodes, repaired.Joined);
        if (await new ShopRepair010(db).RunAsync(clock.GetUtcNow(), default) is { } right)
        {
            logger.LogInformation("{Repair}", right.Text);
            if (right.ProductIds.Count > 0)
                try
                {
                    await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(right.ProductIds, default);
                }
                catch (Exception e)
                {
                    logger.LogError(e, "The repaired goods could not be judged again. The next reading of their sites does it");
                }
        }

        // After an update the listings have no advice. The worker can be switched off, so it is not left to it.
        if (await db.Listings.AnyAsync() && !await db.ListingValuations.AnyAsync())
            try
            {
                await scope.ServiceProvider.GetRequiredService<IValuationService>().RecomputeAsync(null, true, default);
            }
            catch (Exception e)
            {
                logger.LogError(e, "The first calculation failed. The app opens without advice");
            }

        // The lists read a table that did not exist before version 0.8. Later versions of it are made by the worker.
        if ((await db.Settings.AsNoTracking().SingleAsync()).FindsVersion is null && (await db.ShopItems.AnyAsync() || await db.Listings.AnyAsync()))
            try
            {
                logger.LogInformation("Goods of shops sorted by the rules of this version: {Moved} products got another kind", await new ShopSorter(db).SortAllAsync(default));
                await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(null, default);
            }
            catch (Exception e)
            {
                logger.LogError(e, "The table behind the lists could not be written. The worker tries it again");
            }
    }
}
