namespace GeDeals.Core.Config;

/// <summary>Timestamps are stored in UTC; calendar days (rates, sweeps, market prices) are Tbilisi days (UTC+4, no DST).</summary>
public static class TbilisiTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(4);

    public static DateOnly DayOf(DateTimeOffset time) => DateOnly.FromDateTime(time.ToOffset(Offset).DateTime);

    public static DateOnly Today(TimeProvider clock) => DayOf(clock.GetUtcNow());

    public static DateTimeOffset StartOfDayUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();
}
