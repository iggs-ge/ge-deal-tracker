using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>The real lists with the limits of the seeder.</summary>
public class ShopPlanTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static ShopSite Site(string code, int pages, params string[] chosen)
    {
        var connector = ShopReader.Sites.Single(s => s.SourceCode == code);
        bool Wanted(ShopList l) => l.Kind is { } kind && chosen.Any(c => ShopKinds.WithDescendants(c).Contains(kind) || ShopKinds.WithDescendants(kind).Contains(c));
        var shared = connector.Lists.Count(l => l.OnlyWhenChosen && Wanted(l));
        var lists = connector.Lists.Where(l => !l.OnlyWhenChosen || Wanted(l)).Select(l => l.OnlyWhenChosen ? l with { LastPage = l.LastPage / shared } : l).ToList();
        if (code == SourceCodes.Nabiji) // 191 in the answer of 4 December, 9 of them daily, 4 of tobacco
            lists.AddRange(Enumerable.Range(0, 178).Select(i => new ShopList($"learned-{i}", null, 2)));
        if (code == SourceCodes.Topsport)
            lists.AddRange(Enumerable.Range(0, 80).Select(i => new ShopList($"learned-{i}", null, 14)));
        return new(new Source { Code = code, Name = code, BaseUrl = "https://" + code, DailyPageLimit = pages, ReadEveryDays = 1 }, lists, new Dictionary<string, ShopListState>(),
            new Dictionary<RunKind, int>(), null, null, 0, lists.Where(Wanted).Select(l => l.Key).ToHashSet()) { Connector = connector };
    }

    /// <summary>A price is current for 7 days, so every page must come again in 6, also with everything that the customer can choose.</summary>
    [Theory]
    [InlineData(SourceCodes.Ekalata, 2)]
    [InlineData(SourceCodes.Nabiji, 40)]
    [InlineData(SourceCodes.Dressup, 30)]
    [InlineData(SourceCodes.Europroduct, 30)]
    [InlineData(SourceCodes.Zgapari, 20)]
    [InlineData(SourceCodes.Domino, 20)]
    [InlineData(SourceCodes.Gorgia, 20)]
    [InlineData(SourceCodes.Pricechek, 20)]
    [InlineData(SourceCodes.Topsport, 30)]
    [InlineData(SourceCodes.Biblusi, 25)]
    [InlineData(SourceCodes.Alta, 30)]
    [InlineData(SourceCodes.Babyhouse, 25)]
    [InlineData(SourceCodes.Breezy, 15)]
    public void A_full_round_takes_at_most_six_days(string code, int pages)
    {
        Assert.InRange(ShopPlan.RoundOf(Site(code, pages)).Days!.Value, 1, ShopPlan.LongestRound);
        Assert.InRange(ShopPlan.RoundOf(Site(code, pages, "food", "household", "fashion", "home-garden", "kids", "new-year")).Days!.Value, 1, ShopPlan.LongestRound);
    }

    // ---- pages of single products ----

    private static ShopLook Look(int id, int? daysAgo, string? inList = null) =>
        new(new ShopList($"p/{id}", null, 0, OfProduct: true, OnlyPrice: true), [id], daysAgo is { } days ? Today.AddDays(-days) : null) { Tracked = true, InList = inList };

    private static ShopSite Tracked(ShopSite site, int count) => site with { Looks = [.. Enumerable.Range(1, count).Select(i => Look(i, 1 + count - i))] };

    /// <summary>What the plan reads today, as the reader does it.</summary>
    private static List<string> Day(ShopSite site)
    {
        var (states, used, keys) = (new Dictionary<string, ShopListState>(site.States), 0, new List<string>());
        while (ShopPlan.NextOf(site with { States = states, Used = new Dictionary<RunKind, int> { [RunKind.Shop] = used } }, Now) is var (list, page))
        {
            var done = page >= list.LastPage;
            var before = states.GetValueOrDefault(list.Key);
            states[list.Key] = new ShopListState { SourceCode = site.Source.Code, Key = list.Key, NextPage = done ? list.FirstPage : page + 1, RoundDoneOn = done ? Today : before?.RoundDoneOn, TotalPages = before?.TotalPages };
            keys.Add(list.Key);
            used++;
        }
        return keys;
    }

    [Fact]
    public void Twelve_tracked_goods_at_five_a_day_come_on_the_third_day()
    {
        var site = Tracked(Site(SourceCodes.Gorgia, 30), 12);
        Assert.Equal(["p/1", "p/2", "p/3", "p/4", "p/5"], Day(site).Where(k => k.StartsWith("p/"))); // the longest one waiting first
        Assert.Equal([0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 2, 2], Enumerable.Range(1, 12).Select(i => ShopPlan.NextLooks(site, Now)[i].On!.Value.DayNumber - Today.DayNumber));
        // Two of today are done.
        var later = site with { States = new[] { "p/1", "p/2" }.ToDictionary(k => k, k => new ShopListState { SourceCode = "gorgia", Key = k, RoundDoneOn = Today }) };
        var next = ShopPlan.NextLooks(later, Now);
        Assert.Equal((0, 1, 2), (next[5].On!.Value.DayNumber - Today.DayNumber, next[6].On!.Value.DayNumber - Today.DayNumber, next[1].On!.Value.DayNumber - Today.DayNumber));
    }

    [Theory]
    [InlineData(SourceCodes.Dressup, 30)]
    [InlineData(SourceCodes.Topsport, 30)]
    [InlineData(SourceCodes.Gorgia, 20)]
    [InlineData(SourceCodes.Domino, 20)]
    [InlineData(SourceCodes.Europroduct, 35)]
    [InlineData(SourceCodes.Pricechek, 20)]
    [InlineData(SourceCodes.Dressup, 12)]
    public void Tracked_goods_never_take_more_than_a_fifth_and_a_round_is_at_most_one_day_longer(string code, int pages)
    {
        foreach (var chosen in new string[][] { [], ["fashion", "home-garden", "food", "household", "kids"] })
        {
            var site = Site(code, pages, chosen);
            var tracked = Tracked(site, 40);
            var looks = Day(tracked).Count(k => k.StartsWith("p/"));
            Assert.InRange(looks, 1, Math.Min(5, pages / 5));
            Assert.InRange(ShopPlan.RoundOf(tracked).Days!.Value, 1, ShopPlan.RoundOf(site).Days!.Value + (pages < 20 ? 2 : 1)); // a customer who lowers the limit still has one page
            Assert.InRange(Day(tracked).Count, 1, pages);
        }
    }

    [Fact]
    public void What_a_list_of_today_brings_needs_no_page()
    {
        var site = Site(SourceCodes.Gorgia, 20) with { Lists = [new("small", null, 1, 2), new("large", null, 2, 60)] };
        ShopSite With(string? inList, int seen, ShopListState? state = null) => site with { Looks = [Look(1, seen, inList)], States = state is null ? site.States : new Dictionary<string, ShopListState> { [state.Key] = state } };
        Assert.Equal("small", Day(With("small", 1))[0]);
        Assert.Equal("p/1", Day(With("large", 1))[0]); // it has more pages than the day
        Assert.Equal("p/1", Day(With(null, 1))[0]);
        // It was not in the last round of its list, so the list will not bring it.
        Assert.Equal("p/1", Day(With("small", 3, new() { SourceCode = "gorgia", Key = "small", RoundDoneOn = Today.AddDays(-1) }))[0]);
        Assert.Equal("small", Day(With("small", 1, new() { SourceCode = "gorgia", Key = "small", RoundDoneOn = Today.AddDays(-1) }) with { Lists = [new("small", null, 1, 2)] })[0]);
        Assert.DoesNotContain("p/1", Day(With(null, 0))); // seen today
        Assert.Equal(Today, ShopPlan.NextLooks(With("small", 1), Now)[1].On);
    }

    [Fact]
    public void A_page_that_is_not_allowed_or_closed_or_failed_today_is_not_asked()
    {
        var site = Site(SourceCodes.Gorgia, 20);
        Assert.Contains("p/1", Day(site with { Looks = [Look(1, 1)] }));
        var forbidden = site with { Looks = [Look(1, 1) with { Allowed = false }] };
        Assert.DoesNotContain("p/1", Day(forbidden));
        Assert.Equal(new ShopNextLook(null, NotAllowed: true), ShopPlan.NextLooks(forbidden, Now)[1]);
        var closed = site with { Looks = [Look(1, 1) with { GoneSince = Today.AddDays(-2), Closed = true }] };
        Assert.DoesNotContain("p/1", Day(closed));
        Assert.Equal(new ShopNextLook(null, GoneSince: Today.AddDays(-2)), ShopPlan.NextLooks(closed, Now)[1]);
        Assert.DoesNotContain("p/1", Day(site with { Looks = [Look(1, 1)], States = new Dictionary<string, ShopListState> { ["p/1"] = new() { SourceCode = "gorgia", Key = "p/1", FailedAt = Now.AddHours(-2) } } }));
    }

    private static ShopLook Idea(int id, int? daysAgo, decimal fall, bool atOtherShop = false, bool doubtful = false) =>
        new(new ShopList($"p/i{id}", null, 8, OfProduct: true), [1000 + id], daysAgo is { } days ? Today.AddDays(-days) : null) { Fall = fall, AtOtherShop = atOtherShop, Doubtful = doubtful };

    [Fact]
    public void Pricechek_reads_one_list_four_tracked_goods_and_fourteen_ideas()
    {
        var site = Tracked(Site(SourceCodes.Pricechek, 20), 6);
        site = site with { Looks = [.. site.Looks, .. Enumerable.Range(1, 30).Select(i => Idea(i, null, 100 + i))] };
        var day = Day(site);
        Assert.Equal(["p/1", "p/2", "p/3", "p/4", "c/discounts", .. Enumerable.Range(0, 14).Select(i => $"p/i{30 - i}")], day); // the largest fall first, and one of 20 stays free
        Assert.Equal(Today.AddDays(2), ShopPlan.IdeasDoneOn(site, Today)); // 14, 14, 2
        Assert.Equal(14, Day(site with { Looks = [.. site.Looks.Where(l => !l.Tracked)] }).Count(k => k.StartsWith("p/")));
    }

    [Fact]
    public void Ideas_come_in_the_order_of_what_must_stay_current()
    {
        var site = Site(SourceCodes.Pricechek, 20) with
        {
            Looks =
            [
                Idea(1, 14, 900), Idea(2, 13, 900), Idea(3, null, 50), Idea(4, null, 500), Idea(5, null, 800, doubtful: true),
                Idea(6, 5, 30, atOtherShop: true), Idea(7, 4, 30, atOtherShop: true), Idea(8, 20, 10),
            ],
        };
        Assert.Equal(["c/discounts", "p/i6", "p/i4", "p/i3", "p/i5", "p/i8", "p/i1"], Day(site));
        Assert.Equal(Today, ShopPlan.IdeasDoneOn(site, Today));
        Assert.Null(ShopPlan.IdeasDoneOn(site with { Looks = [Idea(1, 3, 900)] }, Today));
    }

    [Fact]
    public void A_page_that_failed_before_goes_behind_the_others()
    {
        static ShopListState Failed(string key, int daysAgo) => new() { SourceCode = "pricechek", Key = key, FailedAt = Now.AddDays(-daysAgo) };
        var site = Site(SourceCodes.Pricechek, 20) with
        {
            Looks = [Look(1, 9), Look(2, 8), Look(3, 2), Idea(1, null, 900), Idea(2, 6, 800, atOtherShop: true), Idea(3, null, 50), Idea(4, 20, 10)],
            States = new[] { Failed("p/1", 1), Failed("p/i1", 2), Failed("p/i2", 1) }.ToDictionary(s => s.Key),
        };
        Assert.Equal(["p/2", "p/3", "p/1", "c/discounts", "p/i3", "p/i4", "p/i1", "p/i2"], Day(site));
        Assert.Null(ShopPlan.IdeasDoneOn(site with { Looks = [Idea(1, null, 900)] }, Today)); // it was tried, and nobody knows when it works
    }

    [Fact]
    public void After_a_failed_run_a_list_comes_first_then_ideas_then_tracked_goods()
    {
        var site = Site(SourceCodes.Pricechek, 20) with { Looks = [Look(1, 1), Idea(1, null, 900)], FailedRuns = 1 };
        Assert.Equal(["c/discounts", "p/i1", "p/1"], Day(site));
    }

    // ---- lists ----

    [Fact]
    public void Dressup_never_reads_more_than_180_pages()
    {
        Assert.Equal(145, Site(SourceCodes.Dressup, 30).Lists.Sum(l => l.LastPage));
        Assert.InRange(Site(SourceCodes.Dressup, 30, "fashion", "home-garden").Lists.Sum(l => l.LastPage), 170, 180);
    }

    [Fact]
    public void Watched_lists_are_daily_only_as_far_as_the_round_allows()
    {
        // 14 pages of two daily lists, and 6 are left.
        var gorgia = Site(SourceCodes.Gorgia, 20);
        ShopSite With(params int[] pages) => gorgia with
        {
            Lists = [.. gorgia.Lists, .. pages.Select((p, i) => new ShopList($"w{i}", "toys", 8 + i, p))], Watched = pages.Select((_, i) => $"w{i}").ToHashSet(),
        };
        Assert.Equal(["w0", "w1"], ShopPlan.Ordered(With(2, 2), Today).Take(2).Select(l => l.Key));
        Assert.Equal("w1", ShopPlan.Ordered(With(6, 3), Today).First().Key); // the first one would leave too little
        Assert.Equal(2, ShopPlan.Ordered(With(9, 9), Today).ToList().FindIndex(l => l.Key == "w0")); // none fits: first in the round
    }

    [Fact]
    public void The_limit_0_means_never_and_every_second_day_doubles_the_round()
    {
        Assert.Null(ShopPlan.RoundOf(Site(SourceCodes.Domino, 0)).Days);
        Assert.Null(ShopPlan.NextOf(Site(SourceCodes.Domino, 0), Now));
        var domino = Site(SourceCodes.Domino, 20);
        Assert.Equal(2, ShopPlan.RoundOf(domino).Days);
        domino.Source.ReadEveryDays = 2;
        Assert.Equal(4, ShopPlan.RoundOf(domino).Days);
    }

    [Fact]
    public void The_home_page_of_topsport_comes_once_a_week()
    {
        var site = Site(SourceCodes.Topsport, 30) with { Lists = [new("/", null, 1, EveryDays: 7)] };
        ShopSite Done(int daysAgo) => site with
        {
            States = new Dictionary<string, ShopListState> { ["/"] = new() { SourceCode = site.Source.Code, Key = "/", RoundDoneOn = new DateOnly(2026, 12, 4).AddDays(-daysAgo) } },
        };
        Assert.NotNull(ShopPlan.NextOf(site, Now));
        Assert.Null(ShopPlan.NextOf(Done(6), Now));
        Assert.NotNull(ShopPlan.NextOf(Done(7), Now));
    }

    // ---- the order of the many ----

    private static List<ShopSite> Market(IShopConnector? own = null) =>
        [.. ShopSites.All.Where(r => r.Off is null).Select(r => new ShopSystemConnector(r)).Append<IShopConnector?>(own).OfType<IShopConnector>().Select(c =>
            new ShopSite(new Source { Code = c.SourceCode, Name = c.SourceCode, BaseUrl = "https://" + c.SourceCode, DailyPageLimit = 40, ReadEveryDays = 1 }, c.Lists, new Dictionary<string, ShopListState>(),
                new Dictionary<RunKind, int>(), null, null, 0, new HashSet<string>()) { Connector = c })];

    /// <summary>The first sites, as so many lanes take them.</summary>
    private static List<ShopSite> First(List<ShopSite> sites, int count, int lanes, params string[] groups)
    {
        var (busy, result) = (new Queue<string>(), new List<ShopSite>());
        for (var i = 0; i < count; i++)
        {
            if (busy.Count == lanes && busy.Dequeue() is var done)
                sites[sites.FindIndex(s => s.Source.Code == done)] = sites.Find(s => s.Source.Code == done)! with { LastRun = Now.AddSeconds(i) };
            result.Add(ShopPlan.Next(sites, busy, groups, Now)!);
            busy.Enqueue(result[^1].Source.Code);
        }
        return result;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void The_first_14_shops_come_from_14_groups(int lanes) => Assert.Equal(14, First(Market(), 14, lanes).Select(s => s.Row!.Group).Distinct().Count());

    [Fact]
    public void A_chosen_group_has_two_turns_for_one_of_the_others()
    {
        var first = First(Market(), 30, 8, "toys").GroupBy(s => s.Row!.Group!).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(first["books"] * 2, first["toys"]);
        Assert.Equal(14, first.Count);
    }

    [Fact]
    public void What_the_customer_wants_first_comes_first()
    {
        var sites = Market(new BreezyConnector());
        Assert.Equal(SourceCodes.Breezy, ShopPlan.Next(sites, [], [], Now)!.Source.Code); // with a reader of its own
        sites.Find(s => s.Source.Code == "kubiki.ge")!.Source.FirstForMe = true;
        Assert.Equal("kubiki.ge", ShopPlan.Next(sites, [], [], Now)!.Source.Code);
    }

    [Fact]
    public void Two_sites_with_the_same_word_for_their_lane_are_never_read_together()
    {
        ShopSite Shopify(string code) => Market()[0] with
        {
            Source = new Source { Code = code, Name = code, BaseUrl = "https://" + code, DailyPageLimit = 40, ReadEveryDays = 1 },
            Connector = new ShopSystemConnector(ShopSites.Find("kubiki.ge")! with { Host = code, Lane = "shopify" }),
        };
        ShopSite[] sites = [Shopify("a.ge"), Shopify("b.ge")];
        Assert.Equal("a.ge", ShopPlan.Next(sites, [], [], Now)!.Source.Code);
        Assert.Null(ShopPlan.Next(sites, ["a.ge"], [], Now));
    }
}
