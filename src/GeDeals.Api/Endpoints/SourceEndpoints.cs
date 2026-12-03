using System.Linq.Expressions;
using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Sites and their collection runs.</summary>
internal static class SourceEndpoints
{
    /// <summary>Seconds. A site that asked for less gets at least a tenth of it as its pause.</summary>
    private const decimal SlowestPause = 600;

    private static readonly Expression<Func<CollectionRun, CollectionRunDto>> ToDto = r => new CollectionRunDto(
        r.Id, r.Kind, r.SourceCode, r.FocusTargetId, r.FocusTarget == null ? null : r.FocusTarget.Name, r.CategoryCode,
        r.StartedAt, r.FinishedAt, r.Status, r.StopReason,
        r.FirstPage, r.LastPage, r.PagesFetched, r.TotalPages,
        r.ItemsSeen, r.NewCount, r.ChangedCount, r.RemovedCount, r.Complete, r.Error);

    public static void MapSources(this RouteGroupBuilder api)
    {
        api.MapGet("/sources", async (AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var result = new List<SourceDto>();
            var health = await db.SourceHealthAsync(clock.GetUtcNow(), ct);
            foreach (var source in await db.Sources.AsNoTracking().ToListAsync(ct))
                result.Add(await ToDtoAsync(db, source, health, clock, ct));
            // In the order of the categories, the bank last.
            var order = CategoryCatalog.All.SelectMany(c => c.SourceCodes).Distinct().ToList();
            return result.OrderBy(s => order.IndexOf(s.Code) is var index && index < 0 ? int.MaxValue : index).ToList();
        });

        api.MapPut("/sources/{code}", async (string code, SourceUpdateDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Range(input.MinSecondsBetweenRequests, 3, SlowestPause, "minSecondsBetweenRequests");
            check.Range(input.DailyPageLimit, 0, 5000, "dailyPageLimit");
            if (check.Failed)
                return check.Problem();
            return await UpdateAsync(code, s => (s.Enabled, s.MinSecondsBetweenRequests, s.DailyPageLimit) = (input.Enabled, input.MinSecondsBetweenRequests, input.DailyPageLimit), db, queue, clock, ct);
        });

        api.MapPost("/sources/{code}/resume", (string code, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
            UpdateAsync(code, s =>
            {
                if (s.BlockedKind == StopKind.RateLimited) // it asked us to slow down
                    s.MinSecondsBetweenRequests = Math.Clamp(2 * s.MinSecondsBetweenRequests, SlowestPause / 10, SlowestPause);
                (s.BlockedAt, s.BlockedReason, s.BlockedKind, s.RetryAfter) = (null, null, null, null);
            }, db, queue, clock, ct));

        api.MapGet("/runs", async (AppDbContext db, string? source, int? focusTargetId, int limit = 50, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Range(limit, 1, 500, "limit");
            return check.Failed
                ? check.Problem()
                : Results.Ok(await db.CollectionRuns
                    .Where(r => (source == null || r.SourceCode == source) && (focusTargetId == null || r.FocusTargetId == focusTargetId))
                    .OrderByDescending(r => r.Id).Take(limit).Select(ToDto).ToListAsync(ct));
        });
    }

    private static async Task<IResult> UpdateAsync(
        string code, Action<Source> change, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct) is not { } source)
            return Results.NotFound();
        var wasUsable = source is { Enabled: true, BlockedAt: null };
        change(source);
        await db.SaveChangesAsync(ct);
        // Its targets may have been swept today without this site. The sites that had their pages today are not read again.
        if (!wasUsable && source is { Enabled: true, BlockedAt: null })
        {
            await db.FocusTargets.Where(t => t.SourceCodes.Contains(code)).ExecuteUpdateAsync(s => s.SetProperty(t => t.LastSweepAt, (DateTimeOffset?)null), ct);
            if (code == SourceCodes.MyMarket) // the only one with a list of its categories, and without it little can be read there
                queue.Add(new Job(JobKind.Catalog));
        }
        queue.Wake();
        return Results.Ok(await ToDtoAsync(db, source, await db.SourceHealthAsync(clock.GetUtcNow(), ct), clock, ct));
    }

    private static async Task<SourceDto> ToDtoAsync(
        AppDbContext db, Source source, IReadOnlyDictionary<string, (SourceHealth Health, int Errors)> health, TimeProvider clock, CancellationToken ct)
    {
        var runs = db.CollectionRuns.Where(r => r.SourceCode == source.Code);
        var lastRun = await runs.OrderByDescending(r => r.Id).Select(ToDto).FirstOrDefaultAsync(ct);
        var today = TbilisiTime.Today(clock);
        return new SourceDto(
            source.Code, source.Name, source.BaseUrl, source.ConnectorLevel,
            [.. CategoryCatalog.All.Where(c => c.SourceCodes.Contains(source.Code)).Select(c => c.Code)],
            source.Enabled, source.MinSecondsBetweenRequests, source.BlockedAt, source.BlockedReason, source.BlockedKind, source.RetryAfter,
            source.DailyPageLimit, await db.SourceUsage.Where(u => u.SourceCode == source.Code && u.Day == today).SumAsync(u => u.Pages, ct),
            DailyPages.Quota(source.Code, source.DailyPageLimit, RunKind.Focus),
            health[source.Code].Health, await db.Listings.CountAsync(l => l.SourceCode == source.Code, ct), lastRun,
            await runs.Where(r => r.Status == RunStatus.Ok).MaxAsync(r => r.FinishedAt, ct), health[source.Code].Errors);
    }
}
