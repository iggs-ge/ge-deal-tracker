namespace GeDeals.Api.Worker;

/// <summary>Runs due jobs one after another for as long as the app is open.</summary>
internal sealed class CollectionWorker(
    JobRunner runner, JobQueue queue, ShopBoard shops, IConfiguration configuration, IHostApplicationLifetime lifetime, ILogger<CollectionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // Only after the port is open: a second copy of the app stops there and must not call any site.
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (lifetime.ApplicationStarted.Register(started.SetResult))
            await started.Task.WaitAsync(ct);

        queue.ReadsSites = configuration.GetValue("Worker:Enabled", true);
        if (!queue.ReadsSites)
            logger.LogWarning("Reading is switched off (Worker:Enabled): no site is called");
        var cleaned = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!cleaned)
                    await runner.MarkInterruptedRunsAsync(ct);
                cleaned = true;
                shops.SetReady();
                if (await runner.RunNextAsync(ct))
                    continue;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "The worker could not look for work");
            }
            await queue.WaitAsync(Pause, ct);
        }
    }
}
