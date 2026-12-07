using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <param name="Used">Requests of today.</param>
/// <param name="LastAsked">The last day before today with a request of the round. "Update now" moves no day of the round.</param>
/// <param name="FailedRuns">So many of the last runs of today have failed, one after the other.</param>
/// <param name="Watched">Keys of the lists with goods that the customer chose or watches, and that have no page of their own.</param>
internal sealed record ShopSite(
    Source Source, IReadOnlyList<ShopList> Lists, IReadOnlyDictionary<string, ShopListState> States, IReadOnlyDictionary<RunKind, int> Used,
    DateOnly? LastAsked, DateTimeOffset? LastRun, int FailedRuns, IReadOnlySet<string> Watched)
{
    /// <summary>Pages of single products. They are no part of a round.</summary>
    public IReadOnlyList<ShopLook> Looks { get; init; } = [];

    /// <summary>The part of <see cref="Watched"/> with single goods of "My list".</summary>
    public IReadOnlySet<string> Tracked { get; init; } = new HashSet<string>();

    /// <summary>The round asked a page today. "Update now" does not count: it moves no day of the round.</summary>
    public bool AskedToday { get; init; }

    public required IShopConnector Connector { get; init; }

    public ShopRow? Row => Connector.Row;

    public bool Usable => Source is { Enabled: true, BlockedAt: null, WaitsForRobots: false };
}

/// <summary>The page of one product: one that the customer tracks, or one whose price has fallen so far that other shops are worth a look.</summary>
/// <param name="Items">What we know of it on this site.</param>
/// <param name="LookedOn">Null: never.</param>
internal sealed record ShopLook(ShopList List, IReadOnlyList<long> Items, DateOnly? LookedOn)
{
    public bool Tracked { get; init; }
    /// <summary>The list that had it the last time. Null: it is in none, or a list says less than the page.</summary>
    public string? InList { get; init; }
    /// <summary>What robots.txt says.</summary>
    public bool Allowed { get; init; } = true;
    /// <summary>The first day on which the page was not there. Null: it is there, or a list had the product later.</summary>
    public DateOnly? GoneSince { get; init; }
    /// <summary>It was not there on two days.</summary>
    public bool Closed { get; init; }
    /// <summary>For ideas: how far it fell, if that is so far that it may be another thing, and if another shop asks clearly more.</summary>
    public decimal Fall { get; init; }
    public bool Doubtful { get; init; }
    public bool AtOtherShop { get; init; }
}

/// <summary>What of the shops is read next (docs/TECHNICAL_SHOPS.md, section 8.3). Decides only, asks nothing.</summary>
internal static class ShopPlan
{
    /// <summary>A price is current for 7 days, so everything must come again a day earlier.</summary>
    public const int LongestRound = 6;

    private const int RunsThatFail = 3;

    /// <summary>Pages of tracked goods in a day: so many, and never more than this part of the limit.</summary>
    private const int MostTracked = 5, PartOfTracked = 5;
    /// <summary>Pages of goods that fell far. The price of an idea must stay current, and shops come and go.</summary>
    private const int MostIdeas = 14, IdeaAgainAfter = 5, FallAgainAfter = 14;

    private static readonly TimeSpan Wait = TimeSpan.FromHours(1);

    /// <summary>
    /// What is needed every day. Then sites that were never read: those with a reader of their own in the order of their first list, and the others by group in
    /// turn, the one with the most goods for a request first. Then the site that waits longest (docs/PLAN_MARKET.md, section 4.3).
    /// </summary>
    /// <param name="busy">They are read at this moment, and so no other site with the same word for its lane.</param>
    /// <param name="firstGroups">They have two turns for one of the others.</param>
    public static ShopSite? Next(IReadOnlyCollection<ShopSite> sites, IReadOnlyCollection<string> busy, IReadOnlyCollection<string> firstGroups, DateTimeOffset now)
    {
        var lanes = sites.Where(s => busy.Contains(s.Source.Code)).Select(s => s.Row?.Lane).OfType<string>().ToHashSet();
        // Sites that have begun and not goods: several are read at the same time, and a large one says nothing until its end.
        var begun = sites.Where(s => s.Row?.Group is not null && (s.LastRun is not null || busy.Contains(s.Source.Code))).GroupBy(s => s.Row!.Group!).ToDictionary(g => g.Key, g => g.Count());
        return sites.Where(s => !busy.Contains(s.Source.Code) && (s.Row?.Lane is not { } lane || !lanes.Contains(lane)))
            .Select(s => (Site: s, Next: NextOf(s, now)?.List)).Where(x => x.Next is not null)
            .OrderBy(x => x.Site.LastRun is null ? 1 : x.Site.FailedRuns == 0 && (x.Next!.Daily || x.Next.OfProduct || x.Site.Tracked.Contains(x.Next.Key)) ? 0 : 2)
            .ThenBy(x => !x.Site.Source.FirstForMe).ThenBy(x => x.Site.LastRun).ThenBy(x => x.Site.Row is null ? 0 : 1).ThenBy(x => x.Site.Row is null ? x.Next!.Rank : 0)
            .ThenBy(x => x.Site.Row?.Group is { } group ? begun.GetValueOrDefault(group) * (firstGroups.Contains(group) ? 1 : 2) : 0)
            .ThenBy(x => x.Site.Row?.Group is { } group ? Groups.IndexOf(group) : -1)
            .ThenByDescending(x => (x.Site.Row?.SiteGoods ?? 0) / (double)Math.Max(1, x.Site.Row?.Pages ?? 1)).ThenBy(x => x.Site.Source.Code, StringComparer.Ordinal)
            .Select(x => x.Site).FirstOrDefault();
    }

    private static readonly List<string> Groups = [.. ShopSites.Groups.Select(g => g.Code)];

    public static (ShopList List, int Page)? NextOf(ShopSite site, DateTimeOffset now)
    {
        var (source, today) = (site.Source, TbilisiTime.DayOf(now));
        if (!site.Usable || site.FailedRuns >= RunsThatFail || DailyPages.Free(source.Code, source.DailyPageLimit, site.Used, RunKind.Shop, now) == 0)
            return null;
        if (source is { Trouble: SiteTrouble.NoAnswer, TroubleSince: { } since } && since <= today.AddDays(-Source.ClosedAfterDays) && site.LastRun is { } last && TbilisiTime.DayOf(last) > today.AddDays(-7))
            return null; // probably closed
        // Without this the site would stay due and each run would end at once: the job would come again and again, and nothing else would.
        if ((source.RobotsText is null || !(now < source.RobotsReadAt + SiteClient.RobotsLast))
            && (now < source.RobotsFailedAt + Wait || DailyPages.Free(source.Code, source.DailyPageLimit, site.Used, RunKind.Robots, now) == 0))
            return null;
        if (!site.AskedToday && site.LastAsked > today.AddDays(-source.ReadEveryDays))
            return null;
        var list = Ordered(site, today).FirstOrDefault(l => IsDue(site, l, now, today));
        var tracked = Tracked(site, now).Take(TrackedADay(site) - Touched(site, today, tracked: true)).FirstOrDefault()?.List;
        var idea = Ideas(site, today).Take(IdeasADay(site) - Touched(site, today, tracked: false)).FirstOrDefault()?.List;
        // After a failed run the other way round: pages of products that never work must not end the day of the lists.
        var next = site.FailedRuns > 0 ? list ?? idea ?? tracked : tracked ?? (list is { Daily: true } ? list : idea ?? list);
        return next is null ? null : (next, next.OfProduct ? next.FirstPage : site.States.GetValueOrDefault(next.Key)?.NextPage ?? next.FirstPage);
    }

    // ---- pages of single products ----

    private static bool IsTouched(ShopSite site, ShopLook look, DateOnly today) =>
        site.States.GetValueOrDefault(look.List.Key) is { } state && (state.RoundDoneOn == today || (state.FailedAt is { } failed && TbilisiTime.DayOf(failed) == today));

    private static int Touched(ShopSite site, DateOnly today, bool tracked) => site.Looks.Count(l => l.Tracked == tracked && IsTouched(site, l, today));

    /// <summary>The last day with a price, or with a try that failed. So pages that never work do not keep the places of the others.</summary>
    private static DateOnly? TriedOn(ShopSite site, ShopLook look) =>
        site.States.GetValueOrDefault(look.List.Key)?.FailedAt is { } failed && TbilisiTime.DayOf(failed) is var day && !(look.LookedOn > day) ? day : look.LookedOn;

    /// <summary>The longest one waiting first. What a list of today brings needs no page of its own. One that failed waits for tomorrow, behind the others.</summary>
    private static List<ShopLook> Tracked(ShopSite site, DateTimeOffset now)
    {
        var today = TbilisiTime.DayOf(now);
        var waiting = site.Looks.Where(l => l is { Tracked: true, Allowed: true, Closed: false } && !(l.LookedOn >= today) && !IsTouched(site, l, today)).ToList();
        var lists = waiting.Exists(l => l.InList is not null) ? OfToday(site, now) : [];
        return [.. waiting.Where(l => !lists.Contains(l.InList!) || IsMissing(site, l)).OrderBy(l => TriedOn(site, l)).ThenBy(l => l.Items[0])];
    }

    /// <summary>Its list was read again, and it was not there.</summary>
    private static bool IsMissing(ShopSite site, ShopLook look) =>
        site.States.GetValueOrDefault(look.InList!) is { } state && look.LookedOn < (state.WholeBeganAt is { } began ? TbilisiTime.DayOf(began) : state.RoundDoneOn);

    /// <summary>Lists that are due and that still fit into the day.</summary>
    private static HashSet<string> OfToday(ShopSite site, DateTimeOffset now)
    {
        var (today, left) = (TbilisiTime.DayOf(now), site.Source.DailyPageLimit - site.Used.GetValueOrDefault(RunKind.Shop));
        var result = new HashSet<string>();
        foreach (var list in Ordered(site, today).Where(l => IsDue(site, l, now, today)))
        {
            left -= PagesOf(site, list) - ((site.States.GetValueOrDefault(list.Key)?.NextPage ?? list.FirstPage) - list.FirstPage);
            if (left < 0)
                break;
            result.Add(list.Key);
        }
        return result;
    }

    /// <summary>A full round may become longer by at most one day. One page is always there from a limit of 5: with a small limit the round is long anyway.</summary>
    private static int TrackedADay(ShopSite site)
    {
        var (rest, left) = (PagesOf(site, l => !l.Daily), site.Source.DailyPageLimit - PagesOf(site, l => l.Daily));
        var pages = Math.Min(Math.Min(MostTracked, site.Source.DailyPageLimit / PartOfTracked), site.Looks.Count(l => l is { Tracked: true, Allowed: true, Closed: false }));
        if (left <= (rest > 0 ? 1 : 0))
            return 0;
        while (pages > 1 && (left <= pages || (rest > 0 && Days(rest, left - pages) > Days(rest, left) + 1)))
            pages--;
        return pages;
    }

    /// <summary>Prices at which another shop asks clearly more, so that they stay current. Then what was never looked at, the largest fall first. Then the others again, also those that failed.</summary>
    private static IEnumerable<ShopLook> Ideas(ShopSite site, DateOnly today) =>
        site.Looks.Where(l => l is { Tracked: false, Allowed: true, Closed: false } && !IsTouched(site, l, today)
                && !(l.LookedOn > today.AddDays(l.AtOtherShop ? -IdeaAgainAfter : -FallAgainAfter)))
            .OrderBy(l => TriedOn(site, l) is null ? 1 : l.AtOtherShop && TriedOn(site, l) == l.LookedOn ? 0 : 2).ThenBy(l => l.Doubtful).ThenBy(l => TriedOn(site, l)).ThenByDescending(l => l.Fall).ThenBy(l => l.Items[0]);

    /// <summary>What the daily lists and the tracked goods leave, and one page stays free for an error.</summary>
    private static int IdeasADay(ShopSite site) =>
        Math.Clamp(site.Source.DailyPageLimit - PagesOf(site, l => l.Daily) - site.Source.DailyPageLimit / PartOfTracked - 1, 0, MostIdeas);

    /// <summary>What is known of the tracked goods of this site, by the number of the item.</summary>
    public static IReadOnlyDictionary<long, ShopNextLook> NextLooks(ShopSite site, DateTimeOffset now)
    {
        var (today, each) = (TbilisiTime.DayOf(now), TrackedADay(site));
        var row = Tracked(site, now);
        var result = new Dictionary<long, ShopNextLook>();
        var free = Math.Max(0, each - Touched(site, today, tracked: true));
        foreach (var look in site.Looks.Where(l => l.Tracked))
        {
            var done = look.LookedOn >= today || IsTouched(site, look, today);
            var place = done ? row.Count + 1 : row.IndexOf(look) + 1; // 0: a list of today brings it
            DateOnly? next = !look.Allowed || look.Closed || each == 0 ? null
                : !done && place <= free ? today : today.AddDays(Math.Max(1, Days(place - free, each)) * site.Source.ReadEveryDays);
            foreach (var item in look.Items)
                result[item] = new(next, !look.Allowed, look.GoneSince);
        }
        return result;
    }

    /// <summary>When the pages of all goods that fell far were tried once. Null: they were, or nobody reads them.</summary>
    public static DateOnly? IdeasDoneOn(ShopSite site, DateOnly today)
    {
        var (waiting, each) = (Ideas(site, today).Count(l => TriedOn(site, l) is null), IdeasADay(site));
        return waiting == 0 || each == 0 || !site.Usable ? null : today.AddDays(Days(Math.Max(0, waiting - (each - Touched(site, today, tracked: false))), each) * site.Source.ReadEveryDays);
    }

    // ---- lists ----

    private static bool IsDue(ShopSite site, ShopList list, DateTimeOffset now, DateOnly today) => site.States.GetValueOrDefault(list.Key) is var state
        && !(state?.RoundDoneOn > today.AddDays(-EveryDays(site, list))) && !(now < state?.FailedAt + Wait);

    /// <summary>What the customer tracks is looked at every day, when its list needs no more than half of the requests.</summary>
    private static int EveryDays(ShopSite site, ShopList list) =>
        list.EveryDays > 1 && site.Tracked.Contains(list.Key) && PagesOf(site, list) * 2 <= site.Source.DailyPageLimit ? 1 : list.EveryDays;

    /// <summary>
    /// Watched goods that can be read every day, the daily lists, the one that is in the middle, those that were never read, the oldest.
    /// One that failed today goes behind the others, and has its place again tomorrow. After a failed run one that failed before today waits too:
    /// the next run begins with a list that works, so that those which never work do not end the day of the site.
    /// </summary>
    public static IEnumerable<ShopList> Ordered(ShopSite site, DateOnly today)
    {
        var daily = WatchedDaily(site);
        // Where everything together takes weeks, half of a day is for what the customer chose, so that it comes in time.
        var slow = site.Used.GetValueOrDefault(RunKind.Shop) * 2 < site.Source.DailyPageLimit && PagesOf(site, l => !l.Daily) > LongestRound * site.Source.DailyPageLimit;
        bool Waits(ShopList l) => slow && site.Watched.Contains(l.Key) && !(State(l)?.RoundDoneOn > today.AddDays(-LongestRound));
        ShopListState? State(ShopList l) => site.States.GetValueOrDefault(l.Key);
        return site.Lists
            .OrderBy(l => State(l)?.FailedAt is { } failed && (site.FailedRuns > 0 || TbilisiTime.DayOf(failed) == today))
            .ThenBy(l => daily.Contains(l.Key) ? 0 : l.Daily ? 1 : Waits(l) ? 2 : State(l)?.NextPage > l.FirstPage ? 3 : 4)
            .ThenBy(l => State(l)?.RoundDoneOn)
            .ThenBy(l => !site.Watched.Contains(l.Key))
            .ThenBy(l => l.Rank);
    }

    /// <summary>As many of the watched lists as fit, so that everything else still comes again in time.</summary>
    private static HashSet<string> WatchedDaily(ShopSite site)
    {
        var left = site.Source.DailyPageLimit - TrackedADay(site) - PagesOf(site, l => l.Daily) - Days(PagesOf(site, l => !l.Daily), LongestRound);
        var result = new HashSet<string>();
        foreach (var list in site.Lists.Where(l => !l.Daily && site.Watched.Contains(l.Key)).OrderBy(l => l.Rank))
            if (PagesOf(site, list) is var pages && pages <= left)
            {
                left -= pages;
                result.Add(list.Key);
            }
        return result;
    }

    /// <summary>The real number after the first round, until then the most it can be.</summary>
    private static int PagesOf(ShopSite site, ShopList list) =>
        Math.Max(1, Math.Min(site.States.GetValueOrDefault(list.Key)?.TotalPages ?? list.LastPage, list.LastPage) - list.FirstPage + 1);

    private static int PagesOf(ShopSite site, Func<ShopList, bool> which) => site.Lists.Where(which).Sum(l => PagesOf(site, l));

    private static int Days(int pages, int each) => (pages + each - 1) / each;

    public static ShopRound RoundOf(ShopSite site)
    {
        var daily = WatchedDaily(site);
        bool Daily(ShopList l) => l.Daily || daily.Contains(l.Key);
        var (rest, left) = (PagesOf(site, l => !Daily(l)), site.Source.DailyPageLimit - TrackedADay(site) - PagesOf(site, Daily));
        int? days = left < 0 || (rest > 0 && left == 0) ? null : rest == 0 ? 1 : Days(rest, left);
        var done = site.Lists.Select(l => site.States.GetValueOrDefault(l.Key)?.RoundDoneOn).ToList();
        if (days is not null && site.Row is not null && site.Lists.Count > 0) // all of its lists can be closed
            days = Math.Max(days.Value, site.Lists.Min(l => EveryDays(site, l))); // the next round does not begin earlier
        return new(days * site.Source.ReadEveryDays, done.Contains(null) ? null : done.Min(), site.States.Values.Count(s => s.Cut));
    }

    public static DateOnly? NextOn(ShopSite site, DateTimeOffset now)
    {
        var today = TbilisiTime.DayOf(now);
        if (!site.Usable || site.Source.DailyPageLimit == 0 || site.Lists.Count == 0)
            return null;
        if (NextOf(site, now) is not null)
            return today;
        var due = site.Lists.Min(l => site.States.GetValueOrDefault(l.Key)?.RoundDoneOn?.AddDays(EveryDays(site, l)) ?? today);
        var asked = site.AskedToday ? today : site.LastAsked;
        return new[] { due, today.AddDays(1), asked?.AddDays(site.Source.ReadEveryDays) ?? due }.Max();
    }

    /// <summary>When the round reads this list again, roughly: when it is due, and not before the next day with a request. Null: never.</summary>
    public static DateOnly? ListDueOn(ShopSite site, ShopList list, DateTimeOffset now)
    {
        if (NextOn(site, now) is not { } next)
            return null;
        var due = site.States.GetValueOrDefault(list.Key)?.RoundDoneOn?.AddDays(EveryDays(site, list) * site.Source.ReadEveryDays);
        return due > next ? due : next;
    }

    /// <summary>The first day on which a list of these is finished, roughly: the place in the order by the pages of a day.</summary>
    public static DateOnly? DayOf(ShopSite site, Func<ShopList, bool> wanted, DateOnly today)
    {
        if (!site.Usable || site.Source.DailyPageLimit == 0)
            return null;
        var pages = 0;
        foreach (var list in Ordered(site, today).Where(l => site.States.GetValueOrDefault(l.Key)?.RoundDoneOn is null))
        {
            pages += PagesOf(site, list);
            if (wanted(list))
                return today.AddDays((pages - 1) / site.Source.DailyPageLimit * site.Source.ReadEveryDays);
        }
        return null;
    }
}
