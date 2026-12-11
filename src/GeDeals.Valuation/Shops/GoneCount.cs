using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>A shop item that may be a case: first seen in the period, or with a disappearance.</summary>
public sealed record GoneItem(long Id, long ProductId, string Kind, string Shop, string Source, string? ListKey, DateOnly FirstSeen);

/// <summary>One kept disappearance of an item. Relisted: the same shop offered the same product under another card within 14 days of it.</summary>
public sealed record GoneEvent(long ItemId, DateOnly FirstSeen, DateOnly LastSeen, DateOnly GoneOn, DateOnly? BackOn, string? Why, bool Relisted = false);

/// <summary>What the rules need besides the item: rounds of lists, the start of each site, and its trouble.</summary>
public sealed class GoneFacts
{
    /// <summary>Days of finished rounds, by site and list, sorted.</summary>
    public Dictionary<(string Source, string List), List<ListRound>> Rounds { get; } = [];
    /// <summary>Rule 1: the first round of each list; goods first seen after it can count.</summary>
    public Dictionary<(string Source, string List), DateOnly> ListStart { get; } = [];
    /// <summary>Rule 3: days with failed or refused runs.</summary>
    public Dictionary<string, HashSet<DateOnly>> FailedDays { get; } = [];
    /// <summary>Rule 3: the site is stopped or has a trouble since this day.</summary>
    public Dictionary<string, DateOnly> TroubleSince { get; } = [];
    /// <summary>Rule 3: the list was closed or moved on this day.</summary>
    public Dictionary<(string Source, string List), DateOnly> ListTroubleSince { get; } = [];
    /// <summary>
    /// Sites that cannot tell what is gone: a list of their round is cut, or has never been read whole, so the reader marks none of their goods gone
    /// (ShopReader.GoneAsync) and every one would look still on sale. Known from the lists as they are now.
    /// </summary>
    public HashSet<string> CannotTell { get; } = [];

    // Many goods of a list share their days, so rules 2 and 5 are worked out once per list and days, not once per good.
    private readonly Dictionary<(string, string, DateOnly), bool> _flagged = [];
    private readonly Dictionary<(string, string, DateOnly, DateOnly), bool> _often = [];

    /// <summary>Rule 5 for a list on a day, kept.</summary>
    public bool Flagged(string source, string list, DateOnly day)
    {
        if (!_flagged.TryGetValue((source, list, day), out var flagged))
            _flagged[(source, list, day)] = flagged = Rounds.TryGetValue((source, list), out var rounds) && Disappearances.IsFlagged(rounds, day);
        return flagged;
    }

    /// <summary>Rule 2 for a list between two days, kept.</summary>
    public bool Often(string source, string list, DateOnly first, DateOnly end)
    {
        if (!_often.TryGetValue((source, list, first, end), out var often))
            _often[(source, list, first, end)] = often = GoneCount.ReadOften(Rounds.GetValueOrDefault((source, list)), first, end);
        return often;
    }
}

/// <summary>How one item stands in one window.</summary>
/// <param name="LeftOut">Null: it counts, or it is too young.</param>
/// <param name="InCohort">Clean and old enough: the window can be judged.</param>
/// <param name="Within">It disappeared within the window.</param>
/// <param name="Days">Of a clean disappearance in the window.</param>
/// <param name="CameBack">Its disappearances that came back within 14 days.</param>
public readonly record struct GoneJudged(GoneReason? LeftOut, bool InCohort, bool Within, int? Days, int CameBack);

/// <summary>
/// The rules of docs/PLAN_0.13.md, section 5.2, as pure functions: which items and disappearances can be trusted, the cohort of a window, and the
/// verdict of a kind or a product. Never says "sold".
/// </summary>
public static class GoneCount
{
    public const int KindCases = 20, KindShops = 3, ProductCases = 5, ProductShops = 2;
    /// <summary>The longest wait of a good that goes on the window's last day: noticed within 3 days, then 14 days to see if it comes back.</summary>
    public const int Wait = Disappearances.NoticeDays + Disappearances.BackDays;

    public static bool CameBack(GoneEvent e) => e.BackOn is { } back && back.DayNumber - e.GoneOn.DayNumber <= Disappearances.BackDays;

    /// <summary>The first day an item first seen on <paramref name="firstSeen"/> can be judged for <paramref name="window"/>.</summary>
    public static DateOnly JudgedFrom(DateOnly firstSeen, int window) => firstSeen.AddDays(window + Wait);

    /// <param name="events">Of this item, any order.</param>
    public static GoneJudged Judge(GoneItem item, IReadOnlyList<GoneEvent> events, GoneFacts facts, int window, DateOnly today)
    {
        var cameBack = events.Count(CameBack);
        if (Disappearances.Aggregators.Contains(item.Source))
            return new(GoneReason.Aggregator, false, false, null, cameBack);
        // No list shows it any more (it came back through its own page), or its site cannot mark anything gone.
        if (item.ListKey is null || facts.CannotTell.Contains(item.Source))
            return new(GoneReason.CannotTell, false, false, null, cameBack);
        if (!facts.ListStart.TryGetValue((item.Source, item.ListKey), out var start) || item.FirstSeen <= start)
            return new(GoneReason.StartedBefore, false, false, null, cameBack);
        // The cohort day: by then a good that went on the window's last day has been noticed.
        var spanEnd = Min(item.FirstSeen.AddDays(window + Disappearances.NoticeDays), today);
        var gone = events.Where(e => !CameBack(e)).OrderBy(e => e.GoneOn).FirstOrDefault();
        var inSpan = gone is not null && gone.GoneOn <= spanEnd;
        var end = inSpan ? gone!.GoneOn : spanEnd;
        GoneReason? why = null;
        int? days = null;
        if (inSpan)
        {
            if (today.DayNumber < gone!.GoneOn.DayNumber + Disappearances.BackDays)
                return new(GoneReason.Waiting, false, false, null, cameBack);
            why = Stored(gone.Why) ?? (gone.Relisted ? GoneReason.Relisted : null);
            days = gone.LastSeen.DayNumber - item.FirstSeen.DayNumber + 1;
        }
        why ??= Trouble(item, facts, end) ? GoneReason.SiteTrouble
            : !facts.Often(item.Source, item.ListKey, item.FirstSeen, end) ? GoneReason.RareReads
            : facts.Flagged(item.Source, item.ListKey, end) ? GoneReason.RotatingList
            : null;
        if (why is not null)
            return new(why, false, false, null, cameBack);
        var old = JudgedFrom(item.FirstSeen, window) <= today;
        var within = inSpan && days <= window;
        return new(null, old, old && within, within ? days : null, cameBack);
    }

    private static GoneReason? Stored(string? why) => why switch
    {
        GoneWhy.StartedBefore => GoneReason.StartedBefore,
        GoneWhy.RareReads => GoneReason.RareReads,
        GoneWhy.SiteTrouble => GoneReason.SiteTrouble,
        GoneWhy.Aggregator => GoneReason.Aggregator,
        GoneWhy.RotatingList => GoneReason.RotatingList,
        _ => null,
    };

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    /// <summary>Rule 3, between the first look and <paramref name="end"/>.</summary>
    private static bool Trouble(GoneItem item, GoneFacts facts, DateOnly end) =>
        (facts.FailedDays.TryGetValue(item.Source, out var failed) && failed.Any(d => d >= item.FirstSeen && d <= end))
        || (facts.TroubleSince.TryGetValue(item.Source, out var since) && since <= end)
        || (facts.ListTroubleSince.TryGetValue((item.Source, item.ListKey!), out var list) && list <= end);

    /// <summary>
    /// Rule 2 for the list: from the first look to <paramref name="end"/>, no more than 3 days pass without a finished round of its list, so a good that
    /// went would have been noticed within 3 days.
    /// </summary>
    public static bool ReadOften(IReadOnlyList<ListRound>? rounds, DateOnly first, DateOnly end)
    {
        var last = first;
        foreach (var round in rounds ?? [])
        {
            if (round.RoundDoneOn <= first)
                continue;
            if (round.RoundDoneOn >= end)
                break;
            if (round.RoundDoneOn.DayNumber - last.DayNumber > Disappearances.NoticeDays)
                return false;
            last = round.RoundDoneOn;
        }
        return end.DayNumber - last.DayNumber <= Disappearances.NoticeDays;
    }

    /// <summary>The numbers of a group (a kind, a product) for one window.</summary>
    public sealed record Group(int Cohort, int Within, int Shops, IReadOnlyList<int> Days, DateOnly? FirstDay, DateOnly? LastDay, DateOnly? Earliest)
    {
        public GoneShareDto? Share => Cohort == 0 ? null : new(Within, Cohort);
    }

    /// <param name="judged">Items of the group with how they stand in the window.</param>
    public static Group Sum(IEnumerable<(GoneItem Item, GoneJudged Judged)> judged)
    {
        var all = judged.ToList();
        var cohort = all.Where(x => x.Judged.InCohort).ToList();
        var counted = all.Where(x => x.Judged.LeftOut is null).ToList();
        return new(cohort.Count, cohort.Count(x => x.Judged.Within), cohort.Select(x => x.Item.Shop).Distinct().Count(),
            [.. cohort.Where(x => x.Judged.Within).Select(x => x.Judged.Days!.Value)],
            cohort.Count == 0 ? null : cohort.Min(x => x.Item.FirstSeen), cohort.Count == 0 ? null : cohort.Max(x => x.Item.FirstSeen),
            counted.Count == 0 ? null : counted.Min(x => x.Item.FirstSeen));
    }

    /// <summary>
    /// The verdict (docs/PLAN_0.13.md, section 5.2). Fast needs the 14-day cohort, Slow the 30-day one; a 14-day share above 10% already rules Slow out.
    /// </summary>
    /// <returns>The verdict, and with Too early the day it can first say something.</returns>
    public static (GoneVerdict Verdict, DateOnly? From) Verdict(Group in14, Group in30, int fewest, int fewestShops)
    {
        if (in14.Cohort == 0)
            return in14.Earliest is { } first ? (GoneVerdict.TooEarly, JudgedFrom(first, 14)) : (GoneVerdict.NotEnough, null);
        if (in14.Cohort < fewest || in14.Shops < fewestShops)
            return (GoneVerdict.NotEnough, null);
        if (in14.Within * 2 >= in14.Cohort)
            return (GoneVerdict.Fast, null);
        if (in30.Cohort >= fewest && in30.Shops >= fewestShops)
            return (in30.Within * 10 <= in30.Cohort ? GoneVerdict.Slow : GoneVerdict.Between, null);
        if (in14.Within * 10 > in14.Cohort)
            return (GoneVerdict.Between, null);
        // No 30-day case yet: every counted good is still too young, so its day is to come. Some, but too few: their day has passed.
        return in30.Cohort == 0 && in30.Earliest is { } early ? (GoneVerdict.TooEarly, JudgedFrom(early, 30)) : (GoneVerdict.NotEnough, null);
    }

    public static decimal? Median(IReadOnlyList<int> values)
    {
        if (values.Count == 0)
            return null;
        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
    }
}
