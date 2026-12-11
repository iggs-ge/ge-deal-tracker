using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>
/// The back-off of the one US lane (docs/PLAN_0.14.md, section 5.4.3). A 429 or 430 stops that shop for good and makes the lane wait; three from different
/// shops within an hour pause it until the next Tbilisi day; three paused days in a row switch "Read US shops" off.
/// </summary>
public static class UsLane
{
    /// <summary>The least wait after a 429 or 430, whatever Retry-After says.</summary>
    public static readonly TimeSpan LeastWait = TimeSpan.FromMinutes(10);

    /// <summary>So many 429 or 430 answers from different shops within <see cref="Window"/> pause the lane until tomorrow.</summary>
    public const int HitsToPause = 3;

    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    /// <summary>So many paused days in a row switch "Read US shops" off.</summary>
    public const int PausedDaysToStop = 3;

    /// <summary>What the lane does after a 429 or 430 of this host.</summary>
    /// <param name="retryAfter">What the shop asked for. Null: nothing.</param>
    /// <returns>The new state, and whether "Read US shops" must be switched off.</returns>
    public static (UsLaneState State, bool SwitchOff) AfterLimit(UsLaneState state, string host, TimeSpan? retryAfter, DateTimeOffset now)
    {
        var wait = retryAfter is { } asked && asked > LeastWait ? asked : LeastWait;
        var hits = state.Hits.Where(h => h.At > now - Window).Append(new UsLaneHit(now, host)).ToList();
        var next = state with { WaitUntil = Later(state.WaitUntil, now + wait), Hits = hits };
        if (hits.Select(h => h.Host).Distinct().Count() < HitsToPause)
            return (next, false);
        var today = TbilisiTime.DayOf(now);
        var days = state.PausedOn.Where(d => d > today.AddDays(-7) && d != today).Append(today).Order().ToList();
        next = next with { PausedUntil = TbilisiTime.StartOfDayUtc(today.AddDays(1)), PausedOn = days, Hits = [] };
        var inARow = Enumerable.Range(0, PausedDaysToStop).All(i => days.Contains(today.AddDays(-i)));
        return inARow ? (next with { StoppedOn = today }, true) : (next, false);
    }

    /// <summary>Null: the lane may send now. Else until when it waits, and why.</summary>
    public static (DateTimeOffset Until, string Why)? Waits(UsLaneState state, DateTimeOffset now) =>
        state.PausedUntil > now ? (state.PausedUntil.Value, "Shopify limits this PC: US reading paused until tomorrow")
        : state.WaitUntil > now ? (state.WaitUntil.Value, "Shopify asked us to wait: the next US request comes later")
        : null;

    private static DateTimeOffset Later(DateTimeOffset? a, DateTimeOffset b) => a is { } x && x > b ? x : b;
}
