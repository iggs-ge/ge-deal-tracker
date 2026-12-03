using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>Decides what is due and runs it, one job at a time (docs/TECHNICAL.md, section 5).</summary>
internal sealed class JobRunner(IServiceScopeFactory scopes, JobQueue queue, Backup backup, TimeProvider clock, ILogger<JobRunner> logger)
{
    private static readonly TimeSpan RatesEvery = TimeSpan.FromHours(6), RatesRetry = TimeSpan.FromMinutes(15),
        RotationEvery = TimeSpan.FromMinutes(15), RotationRecomputeEvery = TimeSpan.FromHours(1), ExpiredEvery = TimeSpan.FromHours(1),
        BackupRetry = TimeSpan.FromHours(1), LiveCheckWaitsAtMost = TimeSpan.FromHours(1);
    private const int CatalogEveryDays = 7;

    // Doing these again after a restart is harmless: the limits for requests are counted in the database.
    private DateOnly? _catalogDay, _checkDay, _valuationDay, _evidenceDay;
    private DateTimeOffset? _rotationAt, _rotationRecomputedAt, _expiredAt, _backupTriedAt;
    /// <summary>Kinds of product the slow reading has changed since their last calculation.</summary>
    private readonly SortedSet<string> _rotated = [];

    /// <summary>What was cut off when the app stopped.</summary>
    public async Task MarkInterruptedRunsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset? now = clock.GetUtcNow();
        await db.CollectionRuns.Where(r => r.Status == RunStatus.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RunStatus.Interrupted)
                .SetProperty(r => r.StopReason, StopReason.Interrupted).SetProperty(r => r.FinishedAt, now), ct);
        // Somebody may still wait for a check from a moment ago. An older one would only use up pages.
        var (reads, since, expires) = (queue.ReadsSites, now - LiveCheckWaitsAtMost, now + Endpoints.CollectingEndpoints.ResultsLive);
        if (reads)
            await db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Running && c.StartedAt >= since)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, LiveCheckStatus.Queued).SetProperty(c => c.CurrentSource, (string?)null), ct);
        // Without reading sites nobody would ever do the waiting ones.
        await db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Running || (!reads && c.Status == LiveCheckStatus.Queued))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, LiveCheckStatus.Failed).SetProperty(c => c.CurrentSource, (string?)null)
                .SetProperty(c => c.Problem, "failed").SetProperty(c => c.FinishedAt, now)
                .SetProperty(c => c.ExpiresAt, c => c.Keep == KeepMode.Once ? c.ExpiresAt ?? expires : null), ct);
    }

    /// <summary>False when nothing is due, or when the job failed and the worker should pause.</summary>
    public async Task<bool> RunNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await NextAsync(db, ct);
        if (job is null)
            return false;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        queue.Running = job;
        queue.StopWith(stop);
        try
        {
            // One that was queued after the look above could not stop this job yet.
            if (job.GivesWay && await NextLiveCheckAsync(db, ct) is not null)
                await stop.CancelAsync();
            stop.Token.ThrowIfCancellationRequested();
            logger.LogInformation("Job {Job} started", job.Name);
            await RunAsync(job, scope.ServiceProvider, db, stop.Token);
            logger.LogInformation("Job {Job} finished", job.Name);
            return true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            logger.LogInformation("Job {Job} gives way to a live check", job.Name);
            queue.Running = null;
            if (job.Kind != JobKind.Rotation) // it comes back by itself
                queue.Add(job);
            return true;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "Job {Job} failed", job.Name);
            return false;
        }
        finally
        {
            queue.Running = null;
        }
    }

    private static Task<int?> NextLiveCheckAsync(AppDbContext db, CancellationToken ct) =>
        db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Queued).OrderBy(c => c.Id).Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);

    private async Task<Job?> NextAsync(AppDbContext db, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        var plan = await ReadingPlan.LoadAsync(db, now, ct);

        if (!backup.HasDay(today) && !(now < _backupTriedAt + BackupRetry))
        {
            _backupTriedAt = now;
            return new Job(JobKind.Backup);
        }
        var reads = queue.ReadsSites;
        if (reads && plan.Usable(SourceCodes.Nbg) && await RatesDueAsync(db, now, ct))
            return new Job(JobKind.Rates);
        if (reads && await NextLiveCheckAsync(db, ct) is { } check)
            return new Job(JobKind.LiveCheck, check);
        if (reads && await CatalogDueAsync(db, now, today, ct))
        {
            _catalogDay = today;
            return new Job(JobKind.Catalog);
        }
        while (queue.Take() is { } wanted)
        {
            if (reads || !wanted.ReadsSites)
                return wanted;
            queue.Running = null;
        }

        // Without a rate no price can be stored, so every run would fail.
        var canRead = reads && await db.ExchangeRates.AnyAsync(ct);
        if (canRead)
        {
            var targets = await db.FocusTargets.AsNoTracking().Where(t => t.Active).OrderBy(t => t.Id).ToListAsync(ct);
            if (targets.Select(t => (Target: t, At: plan.NextFocusRun(t))).Where(t => t.At <= now)
                    .OrderBy(t => t.Target.LastFocusRunAt?.AddMinutes(t.Target.RefreshMinutes) ?? t.Target.UpdatedAt).FirstOrDefault().Target is { } focus)
                return new Job(JobKind.Focus, focus.Id);
            if (targets.Where(plan.SweepDue).OrderBy(t => t.LastSweepAt is not null).ThenBy(t => t.LastSweepAt).FirstOrDefault() is { } sweep)
                return new Job(JobKind.Sweep, sweep.Id);
            if (_checkDay != today && plan.ChecksDue)
            {
                _checkDay = today;
                return new Job(JobKind.Check);
            }
        }
        if (_valuationDay != today)
        {
            _valuationDay = today;
            return new Job(JobKind.Valuation);
        }
        if (reads && _evidenceDay != today && plan.Usable(SourceCodes.Nhtsa))
        {
            _evidenceDay = today;
            return new Job(JobKind.Evidence);
        }
        if (_rotated.Count > 0 && !(now < _rotationRecomputedAt + RotationRecomputeEvery))
        {
            var category = _rotated.Min!;
            _rotated.Remove(category);
            if (_rotated.Count == 0)
                _rotationRecomputedAt = now;
            return new Job(JobKind.Recompute, Category: category);
        }
        if (canRead && plan.RotationDue)
        {
            _rotationAt ??= await db.CollectionRuns.Where(r => r.Kind == RunKind.Rotation).MaxAsync(r => (DateTimeOffset?)r.StartedAt, ct);
            if (!(now < _rotationAt + RotationEvery))
            {
                _rotationAt = now;
                return new Job(JobKind.Rotation);
            }
        }
        if (!(now < _expiredAt + ExpiredEvery))
        {
            _expiredAt = now;
            return new Job(JobKind.Expired);
        }
        return null;
    }

    private static async Task<bool> RatesDueAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var last = await db.CollectionRuns.AsNoTracking().Where(r => r.Kind == RunKind.Rates).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        return last?.Status switch
        {
            null or RunStatus.Interrupted => true,
            RunStatus.Ok => now >= last.StartedAt + RatesEvery || TbilisiTime.DayOf(last.StartedAt) != TbilisiTime.DayOf(now),
            _ => now >= last.StartedAt + RatesRetry,
        };
    }

    /// <summary>At a start when the last one is older than a day, then every week.</summary>
    private async Task<bool> CatalogDueAsync(AppDbContext db, DateTimeOffset now, DateOnly today, CancellationToken ct)
    {
        if (_catalogDay is null)
        {
            var last = await db.CollectionRuns.Where(r => r.Kind == RunKind.Catalog && r.Status == RunStatus.Ok).MaxAsync(r => (DateTimeOffset?)r.StartedAt, ct);
            if (last > now.AddDays(-1))
                _catalogDay = TbilisiTime.DayOf(last.Value);
        }
        return _catalogDay is null || today >= _catalogDay.Value.AddDays(CatalogEveryDays);
    }

    private async Task RunAsync(Job job, IServiceProvider services, AppDbContext db, CancellationToken ct)
    {
        var collection = services.GetRequiredService<ICollectionService>();
        switch (job.Kind)
        {
            case JobKind.Backup:
                await BackupAsync(db, ct);
                break;
            case JobKind.Rates:
                await services.GetRequiredService<IRateService>().RefreshAsync(ct);
                var lastRun = await db.CollectionRuns.Where(r => r.Kind == RunKind.Rates).OrderByDescending(r => r.Id).Select(r => r.Id).Take(1).ToListAsync(ct);
                await services.GetRequiredService<IAlertService>().CheckHealthAsync(lastRun, ct);
                break;
            case JobKind.LiveCheck:
                await LiveCheckAsync(job.TargetId!.Value, services, db, ct);
                break;
            case JobKind.Catalog:
                if (await collection.RefreshCatalogAsync(ct) is { Count: > 0 } refused)
                    await services.GetRequiredService<IAlertService>().CheckHealthAsync(refused, ct);
                break;
            case JobKind.Focus:
                await AfterCollectingAsync(await collection.RunFocusTargetAsync(job.TargetId!.Value, job.AtOnce, ct), services, db, ct);
                break;
            case JobKind.Sweep:
                await AfterCollectingAsync(await collection.SweepFocusTargetAsync(job.TargetId!.Value, ct), services, db, ct);
                break;
            case JobKind.Check:
                await AfterCollectingAsync(await collection.CheckMissingListingsAsync(ct), services, db, ct);
                break;
            case JobKind.Rotation:
                _rotated.UnionWith(await ChangedAsync(await collection.RotateAsync(ct), services, db, ct));
                break;
            case JobKind.Evidence:
                await ChangedAsync(await services.GetRequiredService<IEvidenceCollector>().RefreshAsync(ct), services, db, ct);
                break;
            case JobKind.Expired:
                await services.GetRequiredService<ILiveCheckService>().DeleteExpiredAsync(ct);
                break;
            case JobKind.Valuation:
                await ValueAsync(job.Category, everything: true, services, db, ct);
                break;
            case JobKind.Recompute:
                await ValueAsync(job.Category, everything: false, services, db, ct);
                break;
            case JobKind.Evaluate:
                await services.GetRequiredService<IRuleService>().EvaluateAsync(job.TargetId!.Value, ct);
                break;
        }
    }

    private async Task LiveCheckAsync(int id, IServiceProvider services, AppDbContext db, CancellationToken ct)
    {
        var evaluated = await AfterCollectingAsync(await services.GetRequiredService<ILiveCheckService>().RunAsync(id, ct), services, db, ct);
        // "Save and follow": what it found is recorded as seen, also when the app knew all of it.
        if (await db.LiveChecks.Where(c => c.Id == id).Select(c => c.FocusTargetId).SingleOrDefaultAsync(ct) is { } target && !evaluated.Contains(target))
            await EvaluateAsync([target], services, ct);
    }

    /// <returns>The targets that were evaluated.</returns>
    private async Task<HashSet<int>> AfterCollectingAsync(CollectionResult result, IServiceProvider services, AppDbContext db, CancellationToken ct)
    {
        var evaluated = new HashSet<int>();
        foreach (var category in await ChangedAsync(result, services, db, ct))
            evaluated.UnionWith(await ValueAsync(category, everything: false, services, db, ct));
        return evaluated;
    }

    /// <summary>Tells about problems of the sites.</summary>
    /// <returns>The kinds of product these runs brought something for.</returns>
    private static async Task<IReadOnlyList<string>> ChangedAsync(CollectionResult result, IServiceProvider services, AppDbContext db, CancellationToken ct)
    {
        if (result.RunIds.Count == 0)
            return [];
        await services.GetRequiredService<IAlertService>().CheckHealthAsync(result.RunIds, ct);
        var runs = await db.CollectionRuns.AsNoTracking().Where(r => result.RunIds.Contains(r.Id))
            .Select(r => new { r.SourceCode, r.StartedAt, r.ItemsSeen, Category = (string?)r.FocusTarget!.Category }).ToListAsync(ct);
        var categories = runs.Where(r => r.ItemsSeen > 0).Select(r => r.Category).OfType<string>().ToHashSet();
        // Whatever was read: a phone case among the phones is stored as goods.
        foreach (var run in runs)
            categories.UnionWith(await db.Listings.Where(l => l.SourceCode == run.SourceCode && (l.LastSeen >= run.StartedAt || l.RemovedAt >= run.StartedAt))
                .Select(l => l.Category).Distinct().ToListAsync(ct));
        return [.. categories.Order(StringComparer.Ordinal)];
    }

    private async Task<IReadOnlyList<int>> ValueAsync(string? category, bool everything, IServiceProvider services, AppDbContext db, CancellationToken ct)
    {
        await services.GetRequiredService<IValuationService>().RecomputeAsync(category, everything, ct);
        // One that a check was started for is evaluated after the check. Before it, everything the check finds would count as new.
        var targets = await db.FocusTargets.Where(t => t.Active && (category == null || t.Category == category)
                && !db.LiveChecks.Any(c => c.FocusTargetId == t.Id && (c.Status == LiveCheckStatus.Queued || c.Status == LiveCheckStatus.Running)))
            .OrderBy(t => t.Id).Select(t => t.Id).ToListAsync(ct);
        await EvaluateAsync(targets, services, ct);
        return targets;
    }

    /// <summary>One target that fails does not keep the others from being told.</summary>
    private async Task EvaluateAsync(IReadOnlyList<int> targets, IServiceProvider services, CancellationToken ct)
    {
        foreach (var id in targets)
        {
            // Its own context: what a failed evaluation left there would fail the next one too.
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IRuleService>().EvaluateAsync(id, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "The rules of target {Target} could not be evaluated", id);
            }
        }
    }

    private async Task BackupAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await backup.DailyAsync(TbilisiTime.Today(clock), ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "The daily backup failed. It is tried again in an hour");
            var now = clock.GetUtcNow();
            var yesterday = now.AddDays(-1);
            if (!await db.Alerts.AnyAsync(a => a.Kind == AlertKind.Health && a.SourceCode == null && a.CreatedAt > yesterday, ct))
            {
                db.Add(new Alert
                {
                    Kind = AlertKind.Health, Code = "failed", Channel = AlertChannel.App, Status = AlertStatus.Sent, CreatedAt = now, SentAt = now,
                    Text = "The daily backup of the database failed. See the log.",
                });
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
