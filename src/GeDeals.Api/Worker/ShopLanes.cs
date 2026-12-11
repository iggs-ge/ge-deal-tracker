using GeDeals.Core.Contracts;
using GeDeals.Core.Data;

namespace GeDeals.Api.Worker;

/// <summary>What the lanes and the worker must know of each other.</summary>
internal sealed class ShopBoard
{
    private readonly Lock _lock = new();
    private readonly HashSet<string> _busy = [];
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource _open = new();
    private TaskCompletionSource? _closed, _idle;
    private int _working;

    /// <summary>Only one lane looks for its next site at a time.</summary>
    public SemaphoreSlim Choosing { get; } = new(1);

    /// <summary>Prices are judged by one at a time. Two would wait for the same rows.</summary>
    public SemaphoreSlim Judging { get; } = new(1);

    public IReadOnlyCollection<string> Busy
    {
        get { lock (_lock) return [.. _busy]; }
    }

    /// <summary>After a start: what was cut off the last time is marked, so a run from now on is a new one.</summary>
    public void SetReady() => _ready.TrySetResult();

    public Task WaitReadyAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);

    public void Take(string site)
    {
        lock (_lock)
            _busy.Add(site);
    }

    public void Leave(string site)
    {
        lock (_lock)
            _busy.Remove(site);
    }

    /// <summary>Waits as long as the lanes are closed.</summary>
    /// <returns>Cancelled when they close.</returns>
    public async Task<CancellationToken> EnterAsync(CancellationToken ct)
    {
        while (true)
        {
            Task closed;
            lock (_lock)
            {
                if (_closed is null)
                {
                    _working++;
                    return _open.Token;
                }
                closed = _closed.Task;
            }
            await closed.WaitAsync(ct);
        }
    }

    public void Exit()
    {
        lock (_lock)
            if (--_working == 0)
                _idle?.TrySetResult();
    }

    /// <summary>Stops all lanes until the work is done. The next page of each site stands in shop_lists, so nothing is lost.</summary>
    public async Task WhileClosedAsync(Func<Task> work, CancellationToken ct)
    {
        lock (_lock)
        {
            (_closed, _idle) = (new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously));
            if (_working == 0)
                _idle.SetResult();
        }
        try
        {
            await _open.CancelAsync();
            await _idle.Task.WaitAsync(ct);
            await work();
        }
        finally
        {
            lock (_lock)
            {
                var closed = _closed;
                (_open, _closed, _idle) = (new(), null, null);
                closed.SetResult();
            }
        }
    }
}

/// <summary>
/// Reads shops side by side, each site by one lane at a time (docs/PLAN_MARKET.md, section 4.2). Second-hand sites have the <see cref="CollectionWorker"/>,
/// and neither waits for the other.
/// </summary>
internal sealed class ShopLanes(IServiceScopeFactory scopes, ShopBoard board, JobQueue queue, AbroadIdeas ideas, TimeProvider clock, ILogger<ShopLanes> logger) : BackgroundService
{
    /// <summary>How many of them work is a setting.</summary>
    public const int Most = 8;

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await board.WaitReadyAsync(ct);
        if (queue.ReadsSites)
            await Task.WhenAll(Enumerable.Range(0, Most).Select(_ => RepeatAsync(ReadNextAsync, ct)).Append(RepeatAsync(LookNextAsync, ct)).Append(RepeatAsync(AbroadNextAsync, ct))
                .Append(RepeatAsync(UsNextAsync, ct)));
    }

    private async Task RepeatAsync(Func<CancellationToken, Task<bool>> next, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var changed = queue.Changed;
            try
            {
                if (await next(ct))
                    continue;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "A lane for shops failed");
            }
            await Task.WhenAny(changed, Task.Delay(Pause, clock, ct));
        }
    }

    /// <summary>Reads the next pages of the site whose turn it is.</summary>
    /// <returns>False: there is nothing to do.</returns>
    internal async Task<bool> ReadNextAsync(CancellationToken ct)
    {
        var closing = await board.EnterAsync(ct);
        string? site = null;
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, closing);
            await using var scope = scopes.CreateAsyncScope();
            var reader = scope.ServiceProvider.GetRequiredService<IShopReader>();
            await board.Choosing.WaitAsync(stop.Token);
            try
            {
                site = await reader.NextAsync(board.Busy, stop.Token);
                if (site is null)
                    return false;
                board.Take(site);
            }
            finally
            {
                board.Choosing.Release();
            }
            var products = new HashSet<long>();
            int? run = null;
            try
            {
                run = await reader.ReadAsync(site, products, stop.Token);
            }
            finally
            {
                // Also when the lanes close: the prices are stored, and nobody comes back to them today.
                if (!ct.IsCancellationRequested)
                    await JudgeAsync(run, products, ct);
            }
            return run is not null;
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return true;
        }
        finally
        {
            if (site is not null)
                board.Leave(site);
            board.Exit();
        }
    }

    private async Task JudgeAsync(int? run, IReadOnlyCollection<long> products, CancellationToken ct)
    {
        // Its own scope: what a failed reading left in the context would fail this too.
        await using var scope = scopes.CreateAsyncScope();
        await board.Judging.WaitAsync(ct);
        try
        {
            try
            {
                if (run is { } id)
                    await scope.ServiceProvider.GetRequiredService<IAlertService>().CheckHealthAsync([id], ct);
                if (products.Count == 0)
                    return;
                await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(products, ct);
                await scope.ServiceProvider.GetRequiredService<IShopTargetService>().EvaluateAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "The prices of shops could not be judged");
                queue.Add(new Job(JobKind.ShopVerdicts));
                return;
            }
            // The prices are judged. A message that fails is only logged: judging every price again would not help it.
            await TellAsync(() => scope.ServiceProvider.GetRequiredService<IFlipService>().TellAsync(ct), "purchases", ct);
            await TellAsync(() => scope.ServiceProvider.GetRequiredService<IChanceService>().TellAsync(ct), "new chances", ct); // at most once an hour
        }
        finally
        {
            board.Judging.Release();
        }
    }

    private async Task TellAsync(Func<Task> tell, string what, CancellationToken ct)
    {
        try
        {
            await tell();
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "The messages of {What} could not be made", what);
        }
    }

    /// <summary>
    /// The one US lane (docs/PLAN_0.14.md, section 5.4.2): one US shop at a time, beside the Georgian lanes and never in their place. It waits for the backup as
    /// they do. Nothing it reads is judged with Georgian prices, so it has no step after the pages.
    /// </summary>
    internal async Task<bool> UsNextAsync(CancellationToken ct)
    {
        var closing = await board.EnterAsync(ct);
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, closing);
            await using var scope = scopes.CreateAsyncScope();
            var reader = scope.ServiceProvider.GetRequiredService<IShopReader>();
            // Reading the shops due today comes first; the monthly refresh and the check of candidates only get what it leaves (docs/PLAN_0.14.md, 5.4.2).
            if (await reader.NextUsAsync(stop.Token) is not { } site)
                return await scope.ServiceProvider.GetRequiredService<IUsListService>().NextAsync(stop.Token);
            board.Take(site);
            try
            {
                return await reader.ReadAsync(site, new HashSet<long>(), stop.Token) is not null;
            }
            finally
            {
                board.Leave(site);
            }
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return true;
        }
        finally
        {
            board.Exit();
        }
    }

    /// <summary>A shop that the customer wants to add, also one from before a restart.</summary>
    internal async Task<bool> LookNextAsync(CancellationToken ct)
    {
        var closing = await board.EnterAsync(ct);
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, closing);
            await using var scope = scopes.CreateAsyncScope();
            var looks = scope.ServiceProvider.GetRequiredService<IShopLookService>();
            if (await looks.NextAsync(stop.Token) is not { } code)
                return false;
            await looks.ReadAsync(code, stop.Token);
            return true;
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return true;
        }
        finally
        {
            board.Exit();
        }
    }

    /// <summary>
    /// The lane of the sources abroad (docs/PLAN_0.11.md, section 6.2). It waits for the backup as the shops do. First the offers that their licence does not
    /// allow to keep any more go, whatever the switches say; then the lines of the ideas are kept up to date, and the line that waits longest is read.
    /// </summary>
    internal async Task<bool> AbroadNextAsync(CancellationToken ct)
    {
        var closing = await board.EnterAsync(ct);
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, closing);
            await using var scope = scopes.CreateAsyncScope();
            var reader = scope.ServiceProvider.GetRequiredService<IAbroadReader>();
            await reader.CleanAsync(stop.Token);
            await ideas.SyncIfDueAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<IResellService>(), stop.Token);
            return await reader.NextAsync(stop.Token);
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return true;
        }
        finally
        {
            board.Exit();
        }
    }
}
