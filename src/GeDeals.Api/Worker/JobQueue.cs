namespace GeDeals.Api.Worker;

internal enum JobKind { Rates, LiveCheck, Catalog, Focus, Sweep, Check, Valuation, Recompute, Evaluate, Evidence, Rotation, Expired, Backup, ShopVerdicts, ShopDay, Facts, Niches, Brief, SourceDays, Changes, KindIndex, Marks, PhoneSites }

/// <summary>
/// ShopVerdicts judges all prices of shops and writes the table behind all lists again, after a change of the settings. ShopDay only those that change by time alone.
/// Facts works out kinds and facts of all goods again, after an update of the data files. Niches works out the niches of "Buy to resell" again.
/// SourceDays writes the data health of the day for every site (docs/PLAN_0.10.md, section 8.5). Changes finds the changes of shop prices every 30 minutes,
/// KindIndex writes the price index of each kind for every full week (docs/PLAN_0.12.md, sections 9.1 and 9.2). Marks writes down the ideas of the day and
/// judges those of 7, 30 and 90 days before (docs/PLAN_0.13.md, section 6.4). PhoneSites makes the daily line of sites that stopped, from 09:00 (section 7.2).
/// None of them reads a site.
/// </summary>
/// <param name="TargetId">For Focus, Sweep and Evaluate the focus target, for LiveCheck the check.</param>
/// <param name="Category">For Valuation (everything) and Recompute (what was read since). Null = all.</param>
/// <param name="AtOnce">Focus: the customer pressed "Run now", so the pages of the day are not spread.</param>
internal sealed record Job(JobKind Kind, int? TargetId = null, string? Category = null, bool AtOnce = false)
{
    /// <summary>Shown by the status endpoint, for example "focus:3".</summary>
    public string Name => Kind.ToString().ToLowerInvariant() + (TargetId is null && Category is null ? "" : $":{TargetId}{Category}");

    /// <summary>Reads sites for nobody who is waiting, so it stops when a customer wants to check something now.</summary>
    public bool GivesWay => Kind is JobKind.Focus or JobKind.Sweep or JobKind.Check or JobKind.Rotation or JobKind.Evidence;

    public bool ReadsSites => GivesWay || Kind is JobKind.Rates or JobKind.LiveCheck or JobKind.Catalog;
}

/// <summary>Work the user asked for, and what is running now. Scheduled work comes from the database instead.</summary>
internal sealed class JobQueue
{
    private readonly Lock _lock = new();
    private readonly List<Job> _waiting = [];
    private readonly SemaphoreSlim _wake = new(0);
    private Job? _running;
    private DateTimeOffset? _changesAsOf;
    private CancellationTokenSource? _stop;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>False when the app was started without reading any site (Worker:Enabled). Everything else is done as always.</summary>
    public bool ReadsSites { get; set; }

    public Job? Running
    {
        get { lock (_lock) return _running; }
        set { lock (_lock) (_running, _stop) = (value, null); }
    }

    /// <summary>When the job Changes last finished, also when it found nothing: the "as of" of the changes (docs/PLAN_0.12.md, section 9.1). Null until its first run.</summary>
    public DateTimeOffset? ChangesAsOf
    {
        get { lock (_lock) return _changesAsOf; }
        set { lock (_lock) _changesAsOf = value; }
    }

    public int WaitingCount
    {
        get { lock (_lock) return _waiting.Count; }
    }

    /// <summary>
    /// False when the same job is already waiting, or when the same collection is running. A calculation that is running
    /// may have read the data before the change, so it is queued again.
    /// </summary>
    public bool Add(Job job)
    {
        lock (_lock)
        {
            if (_waiting.Any(j => j.Name == job.Name) || (job.Kind is JobKind.Focus or JobKind.Sweep && _running?.Name == job.Name))
                return false;
            _waiting.Add(job);
        }
        Wake();
        return true;
    }

    public Job? Take()
    {
        lock (_lock)
        {
            if (_waiting.Count == 0)
                return null;
            _running = _waiting[0];
            _waiting.RemoveAt(0);
            return _running;
        }
    }

    /// <summary>The job that is running can be stopped with this from now on.</summary>
    public void StopWith(CancellationTokenSource stop)
    {
        lock (_lock)
            _stop = stop;
    }

    /// <summary>A live check waits: whatever reads for nobody who is waiting stops now.</summary>
    public void GiveWay()
    {
        lock (_lock)
            if (_running?.GivesWay == true)
                _stop?.Cancel();
        Wake();
    }

    /// <summary>Makes the worker look for due work now, after a change in the database.</summary>
    public void Wake()
    {
        _wake.Release();
        Interlocked.Exchange(ref _changed, new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
    }

    /// <summary>Done at the next <see cref="Wake"/>. For all who wait, and not only for one.</summary>
    public Task Changed => Volatile.Read(ref _changed).Task;

    public async Task WaitAsync(TimeSpan time, CancellationToken ct)
    {
        await _wake.WaitAsync(time, ct);
        while (_wake.Wait(0, ct)) { } // several changes need one look only
    }
}
