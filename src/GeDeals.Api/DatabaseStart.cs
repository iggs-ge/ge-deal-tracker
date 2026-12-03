using GeDeals.Api.Worker;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api;

/// <summary>What happens to the database before the port opens.</summary>
internal static class DatabaseStart
{
    public static async Task RunAsync(IServiceProvider services, ILogger logger)
    {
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
    }
}
