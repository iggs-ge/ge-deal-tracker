using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Abroad;

/// <summary>The rules of Data health for sources abroad (docs/PLAN_0.11.md, section 9). Pure: the endpoint brings the rows.</summary>
public static class AbroadHealthRules
{
    /// <summary>A forwarder's tariff older than this may have changed (section 15.2).</summary>
    public const int TariffOldDays = 90;

    /// <summary>
    /// The one action of a source abroad, in the order of section 4.1: its market, its rules, its approval, the robots.txt question, a stop, the key, the switch,
    /// the calls of the day (section 4.2: the rest waits until 00:00 Tbilisi time). After "No" about its robots.txt it is off, and switching it on asks again.
    /// A refused key wants a new key; any other stop wants Continue reading. After Continue reading the saved key is tried again (its old error stays until an OK answer).
    /// </summary>
    /// <param name="callsToday">Its calls of the Tbilisi day, as <see cref="Dtos.AbroadSourceHealthDto.CallsToday"/> counts them.</param>
    public static AbroadAction Action(Source source, AppSettings settings, bool keySet, int callsToday = 0) =>
        !AbroadCatalog.MarketOn(source, settings) ? AbroadAction.MarketOff
        : source.RulesAnswer == RulesAnswer.Forbidden ? AbroadAction.RulesForbid
        : source.RulesAnswer != RulesAnswer.Read ? AbroadAction.ReadRules
        : !AbroadCatalog.Approved(source.Code, settings) ? AbroadAction.Approval
        : source.WaitsForRobots && source.NoRobotsAnswer is null ? AbroadAction.Robots
        : source.BlockedAt is not null && source.Trouble != SiteTrouble.KeyRefused ? AbroadAction.Resume
        : !keySet || source.Trouble == SiteTrouble.KeyRefused ? AbroadAction.AddKey
        : !source.Enabled ? AbroadAction.SwitchOn
        : callsToday >= source.DailyPageLimit ? AbroadAction.CallsUsed
        : AbroadAction.Nothing;

    /// <summary>
    /// Lines of "What to look for" of this source whose time to be read has come: never read here, or read <see cref="AbroadSourceInfo.ReadEveryHours"/> ago.
    /// Overdue: due for one more whole round (a line never read: one round after it was made). Paused lines and lines of another source are not counted.
    /// </summary>
    public static (int Due, int Overdue) Due(IEnumerable<AbroadSearch> searches, Source source, AbroadSourceInfo info, DateTimeOffset now)
    {
        var round = TimeSpan.FromHours(info.ReadEveryHours);
        var (due, overdue) = (0, 0);
        foreach (var search in searches.Where(s => !s.Paused && s.Market == source.Market && (s.SourceCode is null || s.SourceCode == source.Code)))
        {
            var dueSince = search.ReadAt.TryGetValue(source.Code, out var read) ? read + round : search.CreatedAt;
            if (now < dueSince)
                continue;
            due++;
            if (now >= dueSince + round)
                overdue++;
        }
        return (due, overdue);
    }

    /// <summary>Days from <paramref name="day"/> to <paramref name="today"/>, never below 0.</summary>
    public static int DaysOld(DateOnly day, DateOnly today) => Math.Max(0, today.DayNumber - day.DayNumber);

    /// <summary>A tariff without a day (the forwarder "Other": the owner's own price) is never old.</summary>
    public static bool TariffOld(DateOnly? asOf, DateOnly today) => asOf is { } day && DaysOld(day, today) > TariffOldDays;
}
