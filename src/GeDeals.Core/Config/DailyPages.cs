using GeDeals.Core.Model;

namespace GeDeals.Core.Config;

/// <summary>
/// Divides the requests a site gets on one Tbilisi day between the ways of reading it, so that none of them uses up the day
/// (docs/TECHNICAL.md, section 4.1). The collectors, the worker and the coverage on screen all take their numbers from here.
/// </summary>
public static class DailyPages
{
    /// <summary>From this hour on the whole-market reading may also use what the other ways have left.</summary>
    public const int LeftoversFromHour = 23;

    /// <summary>Most pages the whole-market reading takes at once.</summary>
    public const int RotationSlice = 5;

    /// <summary>robots.txt of a shop has its own few requests: the limit of the customer must not keep us from looking at it.</summary>
    public const int RobotsADay = 4;

    /// <summary>Token requests of an API on one day: one in 2 hours, and a few more after a restart, which forgets the token kept in memory.</summary>
    public const int TokensADay = 20;

    /// <summary>Until this hour the round of the shops leaves the last pages of the day for "Update now" (docs/PLAN_0.10.md, section 7.2).</summary>
    public const int ReservedUntilHour = 20;

    /// <summary>
    /// Pages of a shop that the round leaves free for "Update now" until 20:00 Tbilisi: a twentieth of the day, 2 of 40. A site with fewer than 20 pages a day
    /// keeps none: one page would be too large a part of its day, and its round is long already.
    /// </summary>
    public static int Reserved(int dailyLimit, DateTimeOffset now) => now.ToOffset(TbilisiTime.Offset).Hour >= ReservedUntilHour ? 0 : Math.Max(0, dailyLimit) / 20;

    /// <summary>Most requests of one kind on one day.</summary>
    public static int Quota(string source, int dailyLimit, RunKind kind)
    {
        var (focus, sweep, rotation) = (dailyLimit * 3 / 10, dailyLimit / 10, dailyLimit / 5);
        var check = SourceCodes.WithDirectChecks.Contains(source) ? dailyLimit / 10 : 0;
        return kind switch
        {
            RunKind.Focus => focus,
            RunKind.Sweep => sweep,
            RunKind.Check => check,
            RunKind.Rotation or RunKind.Catalog => rotation, // one quota for both
            RunKind.LiveCheck => dailyLimit - focus - sweep - check - rotation,
            _ => dailyLimit, // exchange rates and evidence: their sources are asked for nothing else
        };
    }

    /// <summary>How many requests of this kind may be sent now.</summary>
    /// <param name="used">Requests already sent today, from source_usage.</param>
    /// <param name="atOnce">The customer pressed "run now": the pages of watched products are not spread over the day. For a shop: "Update now", which may use the
    /// pages that the round leaves free (<see cref="Reserved"/>).</param>
    public static int Free(
        string source, int dailyLimit, IReadOnlyDictionary<RunKind, int> used, RunKind kind, DateTimeOffset now, bool atOnce = false)
    {
        if (kind == RunKind.Robots)
            return Math.Max(0, RobotsADay - used.GetValueOrDefault(kind));
        // The token of eBay lasts 2 hours. Not in the calls of the day, which are the searches (docs/PLAN_0.11.md, section 4.2).
        if (kind == RunKind.ApiToken)
            return Math.Max(0, TokensADay - used.GetValueOrDefault(kind));
        var left = Math.Max(0, dailyLimit - used.Where(u => u.Key is not (RunKind.Robots or RunKind.ApiToken)).Sum(u => u.Value));
        var time = now.ToOffset(TbilisiTime.Offset).TimeOfDay;
        if (kind == RunKind.Rotation && time.Hours >= LeftoversFromHour)
            return left;
        var quota = Quota(source, dailyLimit, kind);
        if (kind == RunKind.Focus && !atOnce)
            quota = Math.Min(quota, (int)(quota * time.Ticks / TimeSpan.TicksPerDay) + 1);
        var sent = kind is RunKind.Rotation or RunKind.Catalog
            ? used.GetValueOrDefault(RunKind.Rotation) + used.GetValueOrDefault(RunKind.Catalog)
            : used.GetValueOrDefault(kind);
        if (kind == RunKind.Shop && !atOnce)
            left = Math.Max(0, left - Reserved(dailyLimit, now));
        return Math.Clamp(quota - sent, 0, left);
    }

    /// <summary>When watched products get their next page on this site: now, later today, or tomorrow. Null when their quota is 0.</summary>
    public static DateTimeOffset? NextFocusPage(string source, int dailyLimit, IReadOnlyDictionary<RunKind, int> used, DateTimeOffset now)
    {
        var quota = Quota(source, dailyLimit, RunKind.Focus);
        if (quota == 0)
            return null;
        if (Free(source, dailyLimit, used, RunKind.Focus, now) > 0)
            return now;
        var day = TbilisiTime.DayOf(now);
        var sent = used.GetValueOrDefault(RunKind.Focus);
        return sent < quota && used.Values.Sum() < dailyLimit
            ? TbilisiTime.StartOfDayUtc(day) + TimeSpan.FromDays(1) * sent / quota
            : TbilisiTime.StartOfDayUtc(day.AddDays(1));
    }

    /// <summary>
    /// Days the whole-market reading needs for one category of a site. Every slice begins with the newest page, which brings the
    /// pass nothing forward. Null when the limit leaves it no pages.
    /// </summary>
    /// <param name="categories">How many categories of the site it reads in turn.</param>
    public static int? DaysForFullPass(string source, int dailyLimit, int totalPages, int categories)
    {
        var quota = Quota(source, dailyLimit, RunKind.Rotation);
        if (quota == 0)
            return null;
        var slices = (quota + RotationSlice - 1) / RotationSlice;
        return (int)Math.Ceiling((decimal)totalPages * categories / Math.Max(1, quota - slices));
    }
}
