using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>Decides what is due and runs it, one job at a time (docs/TECHNICAL.md, section 5).</summary>
internal sealed class JobRunner(
    IServiceScopeFactory scopes, JobQueue queue, ShopBoard shops, Backup backup, BackupChecker checker, Books.ReceiptStore receipts, TimeProvider clock, ILogger<JobRunner> logger)
{
    private static readonly TimeSpan RatesEvery = TimeSpan.FromHours(6), RatesRetry = TimeSpan.FromMinutes(15),
        RotationEvery = TimeSpan.FromMinutes(15), RotationRecomputeEvery = TimeSpan.FromHours(1), ExpiredEvery = TimeSpan.FromHours(1),
        // Niches are worked out again after so long, when something was read since, or on a new day. While none was found, sooner: the first readings bring them.
        NichesEvery = TimeSpan.FromHours(4), NichesWhileNone = TimeSpan.FromMinutes(15),
        BackupRetry = TimeSpan.FromHours(1), LiveCheckWaitsAtMost = TimeSpan.FromHours(1),
        // The changes of shop prices: every 30 minutes and at once after a start; after a failure not for an hour, so it never holds back the reading.
        ChangesEvery = TimeSpan.FromMinutes(30), ChangesRetry = TimeSpan.FromHours(1);
    private const int CatalogEveryDays = 7, TriesADay = 3;
    /// <summary>The checked restore of every Sunday, after the daily backup of midnight (docs/PLAN_0.10.md, section 8.3).</summary>
    private const int RestoreCheckHour = 5;
    /// <summary>The ideas of the day are written down and the old ones judged from this hour in Tbilisi (docs/PLAN_0.13.md, section 6.4).</summary>
    private const int MarksHour = 7;
    /// <summary>The daily line of sites that stopped, on the phone (docs/PLAN_0.13.md, section 7.2).</summary>
    internal const int PhoneSitesHour = 9;
    private static readonly TimeSpan DailyRetry = TimeSpan.FromHours(1);

    // Doing these again after a restart is harmless: the limits for requests are counted in the database.
    private DateOnly? _catalogDay, _restoreCheckedOn;
    /// <summary>The last day on which a daily job was finished. One that failed is tried again, see <see cref="DueToday"/>.</summary>
    private readonly Dictionary<JobKind, DateOnly> _doneOn = [];
    private readonly Dictionary<JobKind, (DateOnly Day, int Times, DateTimeOffset At)> _failed = [];
    private DateTimeOffset? _rotationAt, _rotationRecomputedAt, _expiredAt, _backupTriedAt, _nichesAt;
    private bool _noNiches;
    /// <summary>The highest id of shop_prices the job Changes has read. Null after a start: it begins at the highest one in its table.</summary>
    private long? _changesMark;
    /// <summary>The last week of the price index that is written, or that has nothing to write.</summary>
    private DateOnly? _indexWrittenTo;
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
        // "Update now": a site that was read is read again when it read nothing, else it keeps what it read.
        foreach (var update in (await db.ShopUpdates.ToListAsync(ct)).Where(u => u.Plan.Sites.Exists(s => s.State == UpdateState.Reading)))
        {
            update.Plan.Sites.ForEach(update.CutOff);
            update.Settle(now.Value);
        }
        await db.SaveChangesAsync(ct);
        // Somebody may still wait for a check from a moment ago. An older one would only use up pages.
        var (reads, since, expires) = (queue.ReadsSites, now - LiveCheckWaitsAtMost, now + Endpoints.CollectingEndpoints.ResultsLive);
        if (reads)
            await db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Running && c.StartedAt >= since)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, LiveCheckStatus.Queued).SetProperty(c => c.CurrentSource, (string?)null), ct);
        // Without reading sites nobody would ever do the waiting ones.
        await db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Running || (!reads && c.Status == LiveCheckStatus.Queued))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, LiveCheckStatus.Failed).SetProperty(c => c.CurrentSource, (string?)null)
                .SetProperty(c => c.Problem, reads ? "appClosed" : "readingOff").SetProperty(c => c.FinishedAt, now)
                .SetProperty(c => c.ExpiresAt, c => c.Keep == KeepMode.Once ? c.ExpiresAt ?? expires : null), ct);
    }

    /// <summary>False when nothing is due, or when the job failed and the worker should pause.</summary>
    public async Task<bool> RunNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await NextAsync(db, scope.ServiceProvider, ct);
        if (job is null)
            return false;
        var day = TbilisiTime.Today(clock);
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
            if (job.Category is null)
                _doneOn[job.Kind] = day;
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
            _failed[job.Kind] = (day, _failed.TryGetValue(job.Kind, out var before) && before.Day == day ? before.Times + 1 : 1, clock.GetUtcNow());
            return false;
        }
        finally
        {
            queue.Running = null;
        }
    }

    /// <summary>Once a day. After a failure it waits an hour, and after the third one until tomorrow.</summary>
    private bool DueToday(JobKind kind, DateOnly today, DateTimeOffset now) =>
        !(_doneOn.TryGetValue(kind, out var done) && done == today)
        && !(_failed.TryGetValue(kind, out var failed) && failed.Day == today && (failed.Times >= TriesADay || now < failed.At + DailyRetry));

    /// <summary>With Georgia off none is started, so none may stop other work either: it would be stopped and taken again for ever.</summary>
    private static async Task<int?> NextLiveCheckAsync(AppDbContext db, CancellationToken ct) =>
        ((await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings()).Markets.Contains(MarketCodes.Georgia)
            ? await db.LiveChecks.Where(c => c.Status == LiveCheckStatus.Queued).OrderBy(c => c.Id).Select(c => (int?)c.Id).FirstOrDefaultAsync(ct)
            : null;

    private async Task<Job?> NextAsync(AppDbContext db, IServiceProvider services, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        var plan = await ReadingPlan.LoadAsync(db, now, ct);

        if (!backup.HasDay(today) && !(now < _backupTriedAt + BackupRetry))
        {
            _backupTriedAt = now;
            return new Job(JobKind.Backup);
        }
        // Data health: one row a day for every site, after the night round.
        if (DueToday(JobKind.SourceDays, today, now) && SourceDays.IsTime(now))
        {
            if (!await db.SourceDays.AnyAsync(d => d.Day == today, ct))
                return new Job(JobKind.SourceDays);
            _doneOn[JobKind.SourceDays] = today;
        }
        // The price index of the kinds: every full week, from Monday 06:00; a week missed is written later, chained on the one before.
        if (await KindIndexDueAsync(db, now, today, ct))
            return new Job(JobKind.KindIndex);
        // Beside the other work, so that the reading goes on. A check of today, for example by the button, is enough.
        if (_restoreCheckedOn != today && now.ToOffset(TbilisiTime.Offset) is { DayOfWeek: DayOfWeek.Sunday, Hour: >= RestoreCheckHour } && backup.HasDay(today) && !checker.Running)
        {
            _restoreCheckedOn = today;
            var midnight = TbilisiTime.StartOfDayUtc(today);
            if (!await db.BackupChecks.AnyAsync(c => c.Kind == BackupCheckKind.Restore && c.At >= midnight, ct))
                checker.TryStart(ct);
        }
        var reads = queue.ReadsSites;
        if (reads && plan.Usable(SourceCodes.Nbg) && await RatesDueAsync(db, now, ct))
            return new Job(JobKind.Rates);
        if (reads && plan.GeorgiaOn && await NextLiveCheckAsync(db, ct) is { } check)
            return new Job(JobKind.LiveCheck, check);
        if (reads && plan.GeorgiaOn && DueToday(JobKind.Catalog, today, now) && await CatalogDueAsync(db, now, today, ct))
            return new Job(JobKind.Catalog);
        while (queue.Take() is { } wanted)
        {
            if (reads || !wanted.ReadsSites)
                return wanted;
            queue.Running = null;
        }
        // It reads no site, so also without reading; before the reading, which it never holds back (docs/PLAN_0.12.md, section 9.1).
        if (!(now < queue.ChangesAsOf + ChangesEvery) && !(_failed.TryGetValue(JobKind.Changes, out var failedChanges) && now < failedChanges.At + ChangesRetry))
            return new Job(JobKind.Changes);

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
            if (DueToday(JobKind.Check, today, now) && plan.ChecksDue)
                return new Job(JobKind.Check);
        }
        if (DueToday(JobKind.Valuation, today, now))
            return new Job(JobKind.Valuation);
        if (DueToday(JobKind.Facts, today, now) && await new ShopSorter(db).IsDueAsync(ct))
            return new Job(JobKind.Facts);
        if (DueToday(JobKind.ShopVerdicts, today, now) && await services.GetRequiredService<IShopPriceService>().FindsAreOldAsync(ct))
            return new Job(JobKind.ShopVerdicts);
        // Offers end and prices get old, also when nothing is read.
        if (DueToday(JobKind.ShopDay, today, now) && await db.ShopItems.AnyAsync(ct))
            return new Job(JobKind.ShopDay);
        if (!(now < _nichesAt + (_noNiches ? NichesWhileNone : NichesEvery)) && (_nichesAt is not { } last || TbilisiTime.DayOf(last) != today || await db.ShopItems.AnyAsync(i => i.SeenAt > last, ct))
            && await db.Finds.AnyAsync(f => f.ProductId != null, ct))
        {
            _nichesAt = now;
            return new Job(JobKind.Niches);
        }
        // The money brief: the first run from 08:00 in Tbilisi, after the niches of the day. Without goods and purchases it would be empty.
        if (DueToday(JobKind.Brief, today, now) && now.ToOffset(TbilisiTime.Offset).Hour >= IBriefService.MorningHour
            && (await db.ShopItems.AnyAsync(ct) || await db.Flips.AnyAsync(ct)))
            return new Job(JobKind.Brief);
        // How ideas turned out (docs/PLAN_0.13.md, section 6.4): from 07:00, on its own (it uses nothing of the 08:00 brief, so it usually runs before it);
        // reads no site, so also without reading.
        if (DueToday(JobKind.Marks, today, now) && now.ToOffset(TbilisiTime.Offset).Hour >= MarksHour
            && (await db.ShopItems.AnyAsync(ct) || await db.Flips.AnyAsync(ct) || await db.IdeaMarks.AnyAsync(ct)))
            return new Job(JobKind.Marks);
        // Reads no site, so also without reading. Only while the owner chose this message (Settings, Messages on your phone).
        if (DueToday(JobKind.PhoneSites, today, now) && now.ToOffset(TbilisiTime.Offset).Hour >= PhoneSitesHour
            && ((await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data.Phone.Kinds.Contains(PhoneKind.Sites) ?? false))
            return new Job(JobKind.PhoneSites);
        if (reads && DueToday(JobKind.Evidence, today, now) && (plan.Usable(SourceCodes.Nhtsa) || plan.Usable(SourceCodes.Geostat)))
            return new Job(JobKind.Evidence);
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

    /// <summary>When a full week is not written yet. After a failure it waits an hour, and after the third one until tomorrow, as a daily job.</summary>
    private async Task<bool> KindIndexDueAsync(AppDbContext db, DateTimeOffset now, DateOnly today, CancellationToken ct)
    {
        if (_failed.TryGetValue(JobKind.KindIndex, out var failed) && failed.Day == today && (failed.Times >= TriesADay || now < failed.At + DailyRetry))
            return false;
        var last = KindIndex.Writable(now);
        if (_indexWrittenTo == last)
            return false;
        if (await KindIndex.MissingFromAsync(db, now, ct) is not null)
            return true;
        _indexWrittenTo = last;
        return false;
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
        if (_doneOn.TryGetValue(JobKind.Catalog, out var done))
            _catalogDay = done;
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
                var day = TbilisiTime.Today(clock);
                await shops.WhileClosedAsync(() => BackupAsync(db, day, ct), ct);
                await MirrorReceiptsAsync(db, ct);
                // After the lanes opened again: a USB stick can be slow.
                if (backup.HasDay(day))
                    await checker.CopyAsync(day, ct);
                break;
            case JobKind.SourceDays:
                logger.LogInformation("Data health of the day written for {Sites} sites", await SourceDays.WriteAsync(db, clock.GetUtcNow(), ct));
                break;
            case JobKind.Changes:
                var lastChange = await db.PriceChanges.MaxAsync(c => (long?)c.Id, ct) ?? 0;
                var (added, mark) = await PriceChanges.FindAsync(db, _changesMark, clock.GetUtcNow(), ct);
                _changesMark = mark;
                queue.ChangesAsOf = clock.GetUtcNow();
                logger.LogInformation("Changes of shop prices: {Added} found, read up to {Mark}", added, mark);
                if (added > 0)
                    await services.GetRequiredService<ISavedSearchDrops>().TellAsync(lastChange, ct); // price drops of saved searches, when chosen
                break;
            case JobKind.KindIndex:
                var weeks = await KindIndex.WriteAsync(db, clock.GetUtcNow(), ct);
                _indexWrittenTo = KindIndex.Writable(clock.GetUtcNow());
                logger.LogInformation("Price index of the kinds written for {Weeks} weeks", weeks);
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
            case JobKind.Facts:
                logger.LogInformation("Goods of shops sorted by new rules: {Moved} products got another kind", await new ShopSorter(db).SortAllAsync(ct));
                await JudgeShopsAsync(everything: true, services, ct);
                break;
            case JobKind.ShopVerdicts or JobKind.ShopDay:
                await JudgeShopsAsync(everything: job.Kind == JobKind.ShopVerdicts, services, ct);
                break;
            case JobKind.Niches:
                _noNiches = await services.GetRequiredService<INicheService>().CalculateAsync(ct) == 0;
                await shops.Judging.WaitAsync(ct); // not side by side with the lanes: a message is sent once
                try
                {
                    await services.GetRequiredService<IFlipService>().TellAsync(ct); // also on a day without reading: the day he gave
                }
                finally
                {
                    shops.Judging.Release();
                }
                break;
            case JobKind.Marks:
                var marks = services.GetRequiredService<GeDeals.Valuation.Shops.IIdeaMarkService>();
                var written = await marks.WriteAsync(ct);
                logger.LogInformation("Ideas written down: {Written}; looks after 7, 30 and 90 days added: {Judged}", written, await marks.JudgeAsync(ct));
                break;
            case JobKind.Evaluate:
                await services.GetRequiredService<IRuleService>().EvaluateAsync(job.TargetId!.Value, ct);
                break;
            case JobKind.Brief:
                await services.GetRequiredService<IBriefService>().SendAsync(ct);
                break;
            case JobKind.PhoneSites:
                var troubles = await Endpoints.SourceEndpoints.TroublesAsync(db, MarketCodes.Georgia, TbilisiTime.Today(clock), ct);
                var fresh = troubles.Where(t => !Endpoints.SourceEndpoints.IsToDecide(t.Trouble) && t.Since >= TbilisiTime.Today(clock).AddDays(-1)).Select(t => t.Code).ToList();
                var names = await db.Sources.AsNoTracking().Where(s => fresh.Contains(s.Code)).OrderBy(s => s.Name).Select(s => s.Name).ToListAsync(ct);
                await services.GetRequiredService<IAlertService>().TellSitesAsync(names, ct);
                break;
        }
    }

    private async Task JudgeShopsAsync(bool everything, IServiceProvider services, CancellationToken ct)
    {
        await shops.Judging.WaitAsync(ct);
        try
        {
            var prices = services.GetRequiredService<IShopPriceService>();
            await (everything ? prices.RecalculateAsync(null, ct) : prices.RecalculateDueAsync(ct));
            await services.GetRequiredService<IShopTargetService>().EvaluateAsync(ct);
            await services.GetRequiredService<IFlipService>().TellAsync(ct);
            await services.GetRequiredService<IChanceService>().TellAsync(ct); // new chances, at most once an hour
        }
        finally
        {
            shops.Judging.Release();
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
        await services.GetRequiredService<IShopPriceService>().WriteListingsAsync(everything, ct);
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

    /// <summary>pg_dump holds the rows of receipts, not their files: each new file goes into the backups by its SHA-256 (docs/PLAN_0.13.md, section 8.2).</summary>
    private async Task MirrorReceiptsAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            var copied = await receipts.MirrorAsync(await db.Receipts.AsNoTracking().ToListAsync(ct), ct);
            if (copied > 0)
                logger.LogInformation("{Count} receipt files copied into the backups", copied);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Receipt files could not be copied into the backups. They are tried again with the next daily backup");
        }
    }

    private async Task BackupAsync(AppDbContext db, DateOnly day, CancellationToken ct)
    {
        try
        {
            await backup.DailyAsync(day, ct);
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
                    Text = "The daily copy of the database could not be saved. See the log.",
                });
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
