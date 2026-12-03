using System.Collections.Concurrent;

namespace GeDeals.Collectors.Http;

/// <summary>
/// One request at a time per source, with a pause between the end of one request and the start of the next.
/// Registered as a singleton, so every caller shares it.
/// </summary>
internal sealed class SiteLimiter(TimeProvider clock)
{
    public const double MinSeconds = 3;

    private sealed class Lane
    {
        public readonly SemaphoreSlim Gate = new(1);
        public DateTimeOffset? LastEnd;
    }

    private readonly ConcurrentDictionary<string, Lane> _lanes = new();

    public async Task<T> RunAsync<T>(string sourceCode, decimal secondsBetween, Func<Task<T>> request, CancellationToken ct)
    {
        var lane = _lanes.GetOrAdd(sourceCode, _ => new Lane());
        await lane.Gate.WaitAsync(ct);
        try
        {
            if (lane.LastEnd is { } last)
            {
                var seconds = Math.Max(MinSeconds, (double)secondsBetween) * (1 + Random.Shared.NextDouble() / 2);
                var wait = last + TimeSpan.FromSeconds(seconds) - clock.GetUtcNow();
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, clock, ct);
            }
            try
            {
                return await request();
            }
            finally
            {
                lane.LastEnd = clock.GetUtcNow();
            }
        }
        finally
        {
            lane.Gate.Release();
        }
    }
}
