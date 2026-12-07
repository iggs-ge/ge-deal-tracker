using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>How complete, fresh and safe the data is (docs/PLAN_0.10.md, section 8).</summary>
internal static class DataEndpoints
{
    /// <summary>A usual price needs 14 days of our own history (UsualPrice in GeDeals.Valuation).</summary>
    private const int UsualPriceDays = 14;

    public static void MapData(this RouteGroupBuilder api)
    {
        api.MapGet("/data/health", HealthAsync);
        api.MapPost("/data/restore-check", (BackupChecker checker, IHostApplicationLifetime lifetime) =>
            checker.TryStart(lifetime.ApplicationStopping) ? Results.Accepted() : Validation.Conflict("running", "A backup is being checked now."));
        api.MapGet("/data/drives", (IDisks disks, Backup backup) => disks.Drives(backup.Folder));
    }

    private static async Task<DataHealthDto> HealthAsync(AppDbContext db, IShopReader shops, BackupChecker checker, TimeProvider clock, CancellationToken ct)
    {
        var fresh = clock.GetUtcNow() - SourceEndpoints.SeenRecently;
        // Read by the app: a typed or saved price is never "seen" by a round.
        var current = db.ShopItems.Where(i => i.GoneOn == null && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved);
        var (here, seen) = (await current.CountAsync(ct), await current.CountAsync(i => i.SeenAt >= fresh, ct));
        var first = await db.ShopItems.MinAsync(i => (DateTimeOffset?)i.FirstSeenAt, ct);
        var since = first is null ? (DateOnly?)null : TbilisiTime.DayOf(first.Value);
        var shopsOfProduct = current.GroupBy(i => i.ProductId).Select(g => g.Select(i => i.ShopCode).Distinct().Count());
        var sources = await SourceEndpoints.ToDtosAsync(db, await db.Sources.AsNoTracking().ToListAsync(ct), shops, clock, ct);
        var restore = await db.BackupChecks.AsNoTracking().Where(c => c.Kind == BackupCheckKind.Restore).OrderByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        return new DataHealthDto(
            await db.ShopItems.CountAsync(ct), await current.Select(i => i.ReadOn).Distinct().CountAsync(ct), await db.Listings.CountAsync(ct),
            SourceEndpoints.Pct(seen, here), since, since?.AddDays(UsualPriceDays), await shopsOfProduct.CountAsync(ct), await shopsOfProduct.CountAsync(n => n >= 2, ct),
            sources.Count(s => s.NeedsYou is not null), sources.Count(s => s.Health == SourceHealth.Error),
            restore is null ? null : new RestoreCheckDto(restore.At, restore.Ok, restore.File, restore.Counts, restore.Problem), checker.Running,
            await BackupChecker.SecondCopyAsync(db, (await db.AppSettingsAsync(ct)).BackupCopyFolder, ct));
    }
}
