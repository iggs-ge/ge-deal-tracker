using System.Net;
using System.Text;
using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Reading of shops with the real services, a real database and a made-up network (docs/TECHNICAL_SHOPS.md, section 8).</summary>
public class ShopReaderTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    /// <summary>A page is "name price [old price [later]], name price|next|of 3", so that each test writes what a site answers.</summary>
    private sealed class MadeUp(string code, params ShopList[] lists) : IShopConnector
    {
        public string SourceCode => code;
        public IReadOnlyList<ShopList> Lists => lists;
        public bool Learns { get; init; }
        public ShopRow? Row { get; init; }
        /// <summary>The first goods up to this number.</summary>
        public int? SoldOut { get; set; }
        public ShopList? ListOf(string url) => url.Contains("/p/") ? new("p/" + url.Split("/p/")[1], null, 50, OfProduct: true) : null;
        public string PathOf(ShopList list, int page) => $"/{list.Key}?page={page}";

        public ShopPage Read(ShopList list, int page, string body)
        {
            if (body.StartsWith("other"))
                throw new FormatException("Made up.");
            if (body.StartsWith("bug"))
                throw new InvalidOperationException("Made up.");
            var parts = body.Split('|');
            var cards = parts[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(c => c.Split(' ')).ToList();
            return new([.. cards.Where(c => c.Length > 1).Select(c => new ShopDraft(c[0], $"თოჯინა {c[0]}", decimal.Parse(c[1]))
                {
                    ShopCode = code, OldPrice = c.Length > 2 ? decimal.Parse(c[2]) : null, OfferFrom = c.Length > 3 ? new(2099, 1, 1) : null, Url = $"https://shop.ge/p/{c[0]}", ShopName = code,
                    Stock = SoldOut is null ? ShopStock.Unknown : int.Parse(c[0]) <= SoldOut ? ShopStock.SoldOut : ShopStock.InStock,
                })], parts.Contains("next"), parts.Contains("pages") ? page : Array.Find(parts, p => p.StartsWith("of ")) is { } all ? int.Parse(all[3..]) : null, cards.Count(c => c.Length == 1))
            {
                NoFilter = parts.Contains("nofilter"), Cut = parts.Contains("cut"), Empty = parts.Contains("empty"),
                NewLists = [.. parts.Where(p => p.StartsWith("learn:")).Select(p => new ShopList(p[6..], "milk", 0))],
            };
        }
    }

    private static Task<SiteHarness> HarnessAsync(TestDatabase database, params IShopConnector[] shops) => HarnessAsync(database, 100, shops);

    private static async Task<SiteHarness> HarnessAsync(TestDatabase database, int pages, params IShopConnector[] shops)
    {
        var harness = await SiteHarness.CreateAsync(database, withRates: false, shops);
        await harness.OnlyAsync([.. shops.Select(s => s.SourceCode)]);
        foreach (var shop in shops)
            await harness.LimitAsync(shop.SourceCode, pages);
        return harness;
    }

    private static HttpResponseMessage Html(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    private static HttpResponseMessage Status(int status) => new((HttpStatusCode)status) { Content = new StringContent("") };
    private static bool IsRobots(SentRequest r) => r.Url.EndsWith("/robots.txt");

    /// <summary>No rules, and this for every page.</summary>
    private static Func<SentRequest, HttpResponseMessage> Pages(Func<SentRequest, string> page) => r => IsRobots(r) ? Status(404) : Html(page(r));

    private static async Task<bool> IsDueAsync(SiteHarness h) => await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)) is not null;

    /// <summary>As one lane does it.</summary>
    private static Task<(int? RunId, HashSet<long> ProductIds)> ReadAsync(SiteHarness h) => h.UseAsync<IShopReader, (int?, HashSet<long>)>(async r =>
    {
        var products = new HashSet<long>();
        return (await r.NextAsync([], default) is { } site ? await r.ReadAsync(site, products, default) : null, products);
    });

    /// <summary>As the worker does it, until nothing is due.</summary>
    private static async Task<int> ReadAllAsync(SiteHarness h)
    {
        var runs = 0;
        for (; await IsDueAsync(h); runs++)
        {
            Assert.True(runs < 200, "It never ends.");
            Assert.NotNull((await ReadAsync(h)).RunId);
        }
        return runs;
    }

    private static List<string> Paths(SiteHarness h) => [.. h.Sent.Where(r => !IsRobots(r)).Select(r => new Uri(r.Url).PathAndQuery)];

    private static async Task<Source> SourceAsync(SiteHarness h, string code)
    {
        await using var db = h.Db();
        return await db.Sources.AsNoTracking().SingleAsync(s => s.Code == code);
    }

    // ---- what a round proves ----

    /// <summary>Each text is a day. Pages of a list are parted by "/", lists by ";".</summary>
    private static async Task DaysAsync(SiteHarness h, params string[] days)
    {
        foreach (var day in days)
        {
            var lists = day.Split(';').Select(l => l.Split('/')).ToArray();
            h.Answer = r => IsRobots(r) ? Status(404)
                : lists[r.Url.Contains("/b?") ? 1 : 0][int.Parse(r.Url.Split("page=")[1]) - 1] is var page && page == "404" ? Status(404) : Html(page);
            await ReadAllAsync(h);
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
    }

    private static async Task<string> GoneAsync(SiteHarness h)
    {
        await using var db = h.Db();
        return string.Join(' ', (await db.ShopItems.AsNoTracking().Where(i => i.GoneOn != null).OrderBy(i => i.ExternalId).ToListAsync()).Select(i => i.ExternalId));
    }

    private static MadeUp Shop(int pages = 3, params string[] more) =>
        new(SourceCodes.Domino, [new("a", null, 1, pages, Daily: true), .. more.Select(m => new ShopList(m, null, 2, pages, Daily: true))]);

    [Fact]
    public async Task What_a_whole_round_of_one_day_does_not_have_is_gone_and_can_come_back()
    {
        await using var h = await HarnessAsync(database, Shop());
        await DaysAsync(h, "1 5, 2 6|next/3 7", "1 5|next/3 7");
        Assert.Equal("2", await GoneAsync(h));
        await using (var db = h.Db())
        {
            var gone = await db.ShopItems.AsNoTracking().Include(i => i.Prices).SingleAsync(i => i.ExternalId == "2");
            Assert.Equal((ShopState.Gone, 6m, 1), (gone.StateOf(gone.GoneOn!.Value), Assert.Single(gone.Prices).Price, gone.Prices[0].LookDays));
        }
        await DaysAsync(h, "1 5, 2 6|next/3 7");
        Assert.Equal("", await GoneAsync(h));
        await using (var db = h.Db())
            Assert.Equal((6m, 2), (await db.ShopPrices.AsNoTracking().Where(p => p.Item!.ExternalId == "2").ToListAsync()) is [var only] ? (only.Price, only.LookDays) : default);
    }

    /// <summary>Goods that disappear (docs/PLAN_0.13.md, section 5.5): the reader keeps the case with its round, and the look that brings it back its return.</summary>
    [Fact]
    public async Task A_good_that_is_gone_is_kept_as_a_case_of_its_round_with_its_return()
    {
        await using var h = await HarnessAsync(database, Shop());
        var first = GeDeals.Core.Config.TbilisiTime.Today(h.Clock);
        await DaysAsync(h, "1 5, 2 6|next/3 7", "1 5|next/3 7", "1 5, 2 6|next/3 7");
        await using var db = h.Db();
        var gone = Assert.Single(await db.ItemDisappearances.AsNoTracking().ToListAsync());
        // First seen in the first round of its list: it was on sale before our first whole look, so it is kept but left out (GoneCountTests).
        Assert.Equal((first, first, first.AddDays(1), (DateOnly?)first.AddDays(2), (DateOnly?)first.AddDays(1), (string?)GoneWhy.StartedBefore, false),
            (gone.FirstSeenOn, gone.LastSeenOn, gone.GoneOn, gone.BackOn, gone.RoundOn, gone.WhyLeftOut, gone.Backfilled));
        var rounds = await db.ListRounds.AsNoTracking().Where(r => r.ListKey == "a").OrderBy(r => r.RoundDoneOn).ToListAsync();
        Assert.Equal([first, first.AddDays(1), first.AddDays(2)], rounds.Select(r => r.RoundDoneOn));
        // The round of the second day had 3 goods and lost one; the third saw it again. 3 goods are too few to rotate.
        Assert.Equal((3, 1, (int?)1, (bool?)false), (rounds[1].LiveItems, rounds[1].GoneItems, rounds[1].BackNextRound, rounds[1].Rotating));
        Assert.Equal((0, (int?)null, (bool?)null), (rounds[2].GoneItems, rounds[2].BackNextRound, rounds[2].Rotating));
    }

    [Theory]
    [InlineData("1 5|next/404")] // a page that is closed
    [InlineData("1 5|next/3 7|cut")] // more than the site shows
    [InlineData("1 5, x|next/3 7")] // a card that cannot be read can be the missing one
    [InlineData("1 5|next/3 7|next/4 8|next")] // more than we read
    [InlineData("1 5|next/")] // an empty page where there were goods
    [InlineData("/")] // nothing at all is rather a change of the site
    public async Task A_round_with_a_gap_proves_nothing(string second)
    {
        await using var h = await HarnessAsync(database, Shop());
        await DaysAsync(h, "1 5, 2 6|next/3 7", second);
        Assert.Equal("", await GoneAsync(h));
    }

    [Fact]
    public async Task An_empty_page_in_the_middle_proves_nothing_however_often_it_comes()
    {
        await using var h = await HarnessAsync(database, Shop(5));
        await DaysAsync(h, "1 5|next|of 3/2 6|next|of 3/3 7|of 3", "1 5|next|of 3/", "1 5|next|of 3/");
        Assert.Equal("", await GoneAsync(h));
        await DaysAsync(h, "1 5|next|of 2/3 7|of 2");
        Assert.Equal("2", await GoneAsync(h));
    }

    [Fact]
    public async Task What_is_in_the_list_with_a_later_offer_is_not_gone()
    {
        await using var h = await HarnessAsync(database, Shop());
        await DaysAsync(h, "1 5, 2 6", "1 5, 2 4 6 later");
        Assert.Equal("", await GoneAsync(h));
        await using var db = h.Db();
        Assert.Equal((6m, 1), await db.ShopItems.AsNoTracking().Include(i => i.Prices).SingleAsync(i => i.ExternalId == "2") is var waits ? (waits.Price, Assert.Single(waits.Prices).LookDays) : default);
        Assert.Equal(1, await db.ShopItems.CountAsync(i => i.SeenOn == db.ShopItems.Max(x => x.SeenOn))); // nobody saw its price on the second day
    }

    [Fact]
    public async Task A_round_of_several_days_needs_a_second_one()
    {
        await using var h = await HarnessAsync(database, 1, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3)));
        const string All = "1 5, 2 6|next/3 7|next/4 8", Without = "1 5|next/3 7|next/4 8";
        await DaysAsync(h, All, All, All, Without, Without, Without);
        Assert.Equal("", await GoneAsync(h));
        await DaysAsync(h, [.. Enumerable.Repeat(Without, 8)]);
        Assert.Equal("2", await GoneAsync(h));
    }

    [Fact]
    public async Task What_left_one_of_two_lists_is_not_gone()
    {
        await using var h = await HarnessAsync(database, Shop(2, "b"));
        await DaysAsync(h, "1 5, 2 6;2 6, 3 7", "1 5;2 6, 3 7", "1 5, 2 6;3 7");
        Assert.Equal("", await GoneAsync(h));
        await DaysAsync(h, "1 5;3 7, x"); // one list without a proof
        await DaysAsync(h, "1 5;404");
        Assert.DoesNotContain("3", await GoneAsync(h));
        await DaysAsync(h, "1 5;3 7");
        Assert.Equal("2", await GoneAsync(h));
    }

    [Fact]
    public async Task A_page_that_cannot_be_read_says_how_many_cards_could()
    {
        await using var h = await HarnessAsync(database, Shop());
        h.Answer = Pages(_ => "1 5, x, y, z");
        Assert.True(await IsDueAsync(h));
        await ReadAsync(h);
        Assert.Contains("a, page 1: only 1 of 4 cards could be read.", Assert.Single(await h.RunsAsync()).Error);
    }

    /// <summary>A category that says itself that it has no goods is read completely, so the other lists of the site still prove what is gone.</summary>
    [Fact]
    public async Task A_list_that_says_it_is_empty_does_not_stop_the_proof_of_the_others()
    {
        await using var h = await HarnessAsync(database, Shop(2, "b"));
        await DaysAsync(h, "1 5, 2 6;|empty", "1 5;|empty");
        Assert.Equal("2", await GoneAsync(h));
    }

    /// <summary>A list that had goods and says once that it is empty proves nothing yet: it can be a fault of the site. The second time it does.</summary>
    [Fact]
    public async Task A_list_that_had_goods_and_says_it_is_empty_proves_it_the_second_time()
    {
        await using var h = await HarnessAsync(database, Shop(2, "b"));
        await DaysAsync(h, "1 5;3 7", "1 5;|empty");
        Assert.Equal("", await GoneAsync(h));
        await DaysAsync(h, "1 5;|empty");
        Assert.Equal("3", await GoneAsync(h));
    }

    [Fact]
    public async Task A_list_that_shows_only_a_part_proves_nothing()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3, Daily: true, Partial: true)));
        await DaysAsync(h, "1 5, 2 6", "1 5", "1 5");
        Assert.Equal("", await GoneAsync(h));
    }

    [Fact]
    public async Task A_kind_page_knows_the_lists_that_are_longer_than_we_read()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", "christmas-trees", 1, 2), new ShopList("b", "toys", 2, 2)));
        h.Answer = Pages(r => r.Url.Contains("/b?") ? "3 7" : "1 5|next");
        await ReadAllAsync(h);
        Assert.Equal([new("Domino", 2, null)], await h.UseAsync<IShopReader, IReadOnlyList<Core.Dtos.ShopCutDto>>(r => r.CutAsync("christmas-trees", default)));
        Assert.Empty(await h.UseAsync<IShopReader, IReadOnlyList<Core.Dtos.ShopCutDto>>(r => r.CutAsync("toys", default)));
        await using var db = h.Db();
        Assert.Equal([("a", true), ("b", false)], (await db.ShopLists.OrderBy(l => l.Key).ToListAsync()).Select(l => (l.Key, l.Cut)));
    }

    // ---- rules of the sites ----

    [Fact]
    public async Task The_rules_are_read_first_and_once_a_day_and_our_name_is_the_right_one()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 2, Daily: true)));
        h.Answer = r => IsRobots(r) ? Html("User-agent: *\nDisallow: /cart") : Html(r.Url.Contains("page=1") ? "1 5|next" : "2 6");

        Assert.Equal(1, await ReadAllAsync(h));

        Assert.Equal(["https://www.domino.com.ge/robots.txt", "https://www.domino.com.ge/a?page=1", "https://www.domino.com.ge/a?page=2"], h.Sent.Select(r => r.Url));
        Assert.All(h.Sent, r => Assert.Equal(("GET", "PersonalPriceReader/1.0"), (r.Message.Method.Method, r.Message.Headers.UserAgent.ToString())));
        Assert.All(h.Sent.Zip(h.Sent.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(5)));
        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal((RunKind.Shop, RunStatus.Ok, 2, 2, 2), (run.Kind, run.Status, run.PagesFetched, run.ItemsSeen, run.NewCount));

        h.Clock.Advance(TimeSpan.FromHours(25));
        await ReadAllAsync(h);
        Assert.Equal(2, h.Sent.Count(IsRobots));
        Assert.Equal(6, h.Sent.Count);
    }

    /// <summary>An answer in UTF-8 that names its character set "utf8", which .NET does not know: read as UTF-8, never an internal error (handcraft.ge).</summary>
    [Fact]
    public async Task An_unknown_character_set_is_read_as_utf8()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 1, Daily: true)));
        static HttpResponseMessage Utf8(string body, string type)
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
            content.Headers.TryAddWithoutValidation("Content-Type", $"{type}; charset=utf8");
            return new(HttpStatusCode.OK) { Content = content };
        }
        h.Answer = r => IsRobots(r) ? Utf8("User-agent: *\n# წესები\nDisallow: /cart", "text/plain") : Utf8("1 5", "text/html");

        Assert.Equal(1, await ReadAllAsync(h));

        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal((RunStatus.Ok, 1, null), (run.Status, run.ItemsSeen, run.Error));
        Assert.Equal("User-agent: *\n# წესები\nDisallow: /cart", (await SourceAsync(h, SourceCodes.Domino)).RobotsText);
    }

    /// <summary>RFC 9309, section 2.5: a parser must read at least 500 KiB. ebuy.ge sends 116,605 bytes. More than 500 KiB is still no list of rules.</summary>
    [Theory]
    [InlineData(116_605, RunStatus.Ok)]
    [InlineData(500 * 1024, RunStatus.Ok)]
    [InlineData(500 * 1024 + 1, RunStatus.Failed)]
    public async Task A_robots_txt_of_up_to_500_KiB_is_read(int bytes, RunStatus status)
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 1, Daily: true)));
        var rules = "User-agent: *\nDisallow: /cart\n";
        rules += new string('#', bytes - rules.Length - 1) + "\n";
        Assert.Equal(bytes, Encoding.UTF8.GetByteCount(rules));
        h.Answer = r => IsRobots(r) ? Html(rules) : Html("1 5");

        await ReadAsync(h);

        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal(status, run.Status);
        if (status == RunStatus.Failed)
            Assert.Equal("robots.txt: It is no list of rules.", run.Error);
    }

    /// <summary>An error of our own is named in the run by its type, and the log has the whole exception for whoever fixes it.</summary>
    [Fact]
    public async Task An_internal_error_is_logged_with_its_exception()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 1, Daily: true)));
        h.Answer = r => IsRobots(r) ? Status(404) : Html("bug");

        await ReadAsync(h);

        Assert.Equal("a, page 1: Internal error (InvalidOperationException).", Assert.Single(await h.RunsAsync()).Error);
        var line = Assert.Single(h.Logs, l => l.Error is not null);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, line.Level);
        Assert.IsType<InvalidOperationException>(line.Error);
    }

    [Fact]
    public async Task A_forbidden_address_is_never_sent_and_stops_the_site()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = r => Html("User-agent: *\nDisallow: /*?");

        Assert.Equal(1, await ReadAllAsync(h));

        Assert.True(IsRobots(Assert.Single(h.Sent)));
        var source = await SourceAsync(h, SourceCodes.Domino);
        Assert.Equal((StopKind.Forbidden, "robots.txt does not allow /a?page=1"), (source.BlockedKind, source.BlockedReason));
        Assert.Equal(RunStatus.Blocked, Assert.Single(await h.RunsAsync()).Status);
    }

    [Fact]
    public async Task The_pause_that_a_site_asks_for_is_kept()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3)));
        h.Answer = r => IsRobots(r) ? Html("User-agent: *\nCrawl-delay: 20") : Html("1 5|next");
        await ReadAllAsync(h);
        Assert.Equal(4, h.Sent.Count);
        Assert.All(h.Sent.Skip(1).Zip(h.Sent.Skip(2)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(20)));
        Assert.Equal(20, (await SourceAsync(h, SourceCodes.Domino)).MinSecondsBetweenRequests);
    }

    [Fact]
    public async Task A_pause_of_hours_means_no()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = _ => Html("User-agent: *\nCrawl-delay: 3600");
        await ReadAllAsync(h);
        Assert.Single(h.Sent);
        Assert.Equal(StopKind.Forbidden, (await SourceAsync(h, SourceCodes.Domino)).BlockedKind);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(429)]
    public async Task A_refusal_stops_this_site_at_once_and_no_other(int status)
    {
        await using var h = await HarnessAsync(database,
            new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3)), new MadeUp(SourceCodes.Gorgia, new ShopList("b", null, 2)));
        h.Answer = r => IsRobots(r) ? Status(404) : r.Url.Contains("domino") ? Status(status) : Html("1 5");
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
        Assert.NotNull((await SourceAsync(h, SourceCodes.Domino)).BlockedAt);
        Assert.Null((await SourceAsync(h, SourceCodes.Gorgia)).BlockedAt);
    }

    /// <summary>Captcha and challenge pages of the usual makers. Each comes in place of the page, with many kinds of answers.</summary>
    [Theory]
    [InlineData(200, "other <div class=\"g-recaptcha\">", null, null)]
    [InlineData(200, "other <div class=\"h-captcha\">", null, null)]
    [InlineData(200, "other <title>Attention Required! | Cloudflare</title>", null, null)]
    [InlineData(200, "other <div class=\"cf-turnstile\">", null, null)]
    [InlineData(200, "other <iframe src=\"/_Incapsula_Resource?x\">", null, null)]
    [InlineData(202, "", null, null)]
    [InlineData(202, "", "sg-captcha", "challenge")]
    [InlineData(202, "", "x-amzn-waf-action", "challenge")]
    [InlineData(405, "", "x-amzn-waf-action", "captcha")]
    [InlineData(302, "", "Location", "/captcha?back=/a")]
    [InlineData(307, "", "Location", "https://check.example/cdn/challenge")]
    [InlineData(503, "<title>DDoS-Guard</title>", null, null)]
    public async Task A_challenge_in_place_of_a_page_stops_the_site_at_once(int status, string body, string? header, string? value)
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3)));
        h.Answer = r =>
        {
            var answer = IsRobots(r) ? Status(404) : new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
            if (!IsRobots(r) && header is not null)
                answer.Headers.TryAddWithoutValidation(header, value);
            return answer;
        };
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1"], Paths(h));
        Assert.Equal(StopKind.Refused, (await SourceAsync(h, SourceCodes.Domino)).BlockedKind);
        Assert.Equal(RunStatus.Blocked, Assert.Single(await h.RunsAsync()).Status);
    }

    [Fact]
    public async Task A_page_that_can_be_read_is_no_challenge()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 2), new ShopList("b", null, 1)));
        // A form at the end of each page, also of the one that says that there is nothing, and of an empty last one.
        h.Answer = r => IsRobots(r) ? Status(404) : r.Url.Contains("/b?") ? new(HttpStatusCode.NotFound) { Content = new StringContent("g-recaptcha") }
            : Html(r.Url.EndsWith("page=1") ? "1 5|next|g-recaptcha" : "|pages|g-recaptcha");
        await ReadAllAsync(h);
        Assert.Equal(3, Paths(h).Count);
        Assert.Null((await SourceAsync(h, SourceCodes.Domino)).BlockedAt);
    }

    /// <summary>With the real readers: for them a later page without goods is also the end of a list.</summary>
    [Theory]
    [InlineData(SourceCodes.Dressup, "dressup-coats")]
    [InlineData(SourceCodes.Europroduct, "europroduct-offers")]
    [InlineData(SourceCodes.Zgapari, "zgapari-offers")]
    [InlineData(SourceCodes.Domino, "domino-new-year")]
    [InlineData(SourceCodes.Gorgia, "gorgia-sale")]
    [InlineData(SourceCodes.Biblusi, "biblusi")]
    public async Task A_challenge_in_place_of_a_later_page_stops_the_site_too(string code, string firstPage)
    {
        await using var h = await HarnessAsync(database, ShopReader.Sites.Single(s => s.SourceCode == code));
        var pages = 0;
        h.Answer = r => IsRobots(r) ? Status(404) : Html(++pages == 1 ? SiteHarness.Fixture($"shops/{firstPage}.html") : "<html><div class=\"g-recaptcha\"></div></html>");
        await ReadAllAsync(h);
        Assert.Equal(2, pages);
        Assert.Equal(StopKind.Refused, (await SourceAsync(h, code)).BlockedKind);
        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal(RunStatus.Blocked, run.Status);
        Assert.True(run.ItemsSeen > 0);
        await using var db = h.Db();
        Assert.All(await db.ShopLists.ToListAsync(), l => Assert.Null(l.RoundDoneOn));
    }

    [Fact]
    public async Task A_challenge_in_place_of_the_rules_stops_the_site_too()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = _ => Html("<html><div class=\"g-recaptcha\"></div></html>");
        await ReadAllAsync(h);
        Assert.Single(h.Sent);
        Assert.Equal(StopKind.Refused, (await SourceAsync(h, SourceCodes.Domino)).BlockedKind);
    }

    [Fact]
    public async Task A_refused_list_of_rules_stops_the_site_too()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = _ => Status(403);
        await ReadAllAsync(h);
        Assert.Single(h.Sent);
        Assert.Equal(StopKind.Refused, (await SourceAsync(h, SourceCodes.Domino)).BlockedKind);
    }

    /// <summary>Without its own rule the site would stay due, and the job would come again and again before everything else.</summary>
    [Fact]
    public async Task Without_an_answer_about_the_rules_nothing_is_read_and_nothing_else_waits()
    {
        await using var h = await HarnessAsync(database,
            new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)), new MadeUp(SourceCodes.Gorgia, new ShopList("b", null, 2)));
        h.Answer = r => r.Url.Contains("gorgia") ? IsRobots(r) ? Status(404) : Html("1 5") : Status(500);

        Assert.Equal(2, await ReadAllAsync(h));
        Assert.Equal((2, 1), (h.Sent.Count(r => r.Url.Contains("domino")), Paths(h).Count));
        Assert.Equal("robots.txt: HTTP 500.", (await h.RunsAsync())[0].Error);

        h.Clock.Advance(TimeSpan.FromMinutes(61));
        Assert.Equal(1, await ReadAllAsync(h));
        h.Clock.Advance(TimeSpan.FromHours(3)); // the four requests of the day are used
        Assert.False(await IsDueAsync(h));
        Assert.Equal((4, 3), (h.Sent.Count(r => r.Url.Contains("domino")), (await h.RunsAsync()).Count));
        Assert.Null((await SourceAsync(h, SourceCodes.Domino)).BlockedAt);

        // The next day, and the list itself was never at fault.
        h.Clock.Advance(TimeSpan.FromHours(24));
        h.Answer = Pages(_ => "1 5");
        await ReadAllAsync(h);
        Assert.Contains("/a?page=1", Paths(h));
    }

    /// <summary>Since 0.10 the customer decides, and it is no error (docs/PLAN_0.10.md, section 4.2; more in ShopMoveTests).</summary>
    [Fact]
    public async Task A_web_page_is_no_list_of_rules()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = _ => Html("<!doctype html><title>Shop</title>");
        await ReadAllAsync(h);
        Assert.Single(h.Sent);
        Assert.Equal((SiteTrouble.NoRobots, null), (await SourceAsync(h, SourceCodes.Domino)) is var s ? (s.Trouble, s.RobotsFailedAt) : default);
    }

    [Fact]
    public async Task The_pages_of_the_day_are_kept_and_the_rules_have_their_own()
    {
        await using var h = await HarnessAsync(database, pages: 3, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 50)));
        h.Answer = Pages(_ => "1 5|next");
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/a?page=2", "/a?page=3"], Paths(h));
        h.Clock.Advance(TimeSpan.FromHours(24));
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=4", "/a?page=5", "/a?page=6"], Paths(h).Skip(3)); // it goes on where it was
    }

    // ---- rounds ----

    [Fact]
    public async Task Twenty_pages_of_one_site_then_the_next_and_the_first_by_its_rank()
    {
        await using var h = await HarnessAsync(database,
            new MadeUp(SourceCodes.Gorgia, new ShopList("second", null, 2, 7)), new MadeUp(SourceCodes.Domino, new ShopList("later", null, 9, 2), new ShopList("first", null, 1, 19)));
        h.Answer = Pages(_ => "1 5|next");
        Assert.Equal(3, await ReadAllAsync(h));
        Assert.Equal([.. Enumerable.Repeat("first", 19), "later", .. Enumerable.Repeat("second", 7), "later"], Paths(h).Select(p => p[1..].Split('?')[0]));
        await using var db = h.Db();
        Assert.All(await db.ShopLists.ToListAsync(), l => Assert.Equal((new DateOnly(2026, 12, 2), 1), (l.RoundDoneOn, l.NextPage)));
    }

    [Fact]
    public async Task A_list_ends_with_its_last_link_and_the_real_number_is_known_then()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 50)));
        h.Answer = Pages(r => r.Url.EndsWith("page=3") ? "3 5|cut" : "1 5|next");
        await ReadAllAsync(h);
        Assert.Equal(3, Paths(h).Count);
        await using var db = h.Db();
        Assert.Equal((3, true), (await db.ShopLists.Select(l => new { l.TotalPages, l.Cut }).ToListAsync()).Select(l => (l.TotalPages!.Value, l.Cut)).Single());
        var round = (await h.UseAsync<IShopReader, IReadOnlyDictionary<string, ShopRound>>(r => r.RoundsAsync(default)))[SourceCodes.Domino];
        Assert.Equal((1, new DateOnly(2026, 12, 2), 1), (round.Days, round.DoneOn, round.CutLists));
    }

    [Fact]
    public async Task A_page_that_has_changed_waits_an_hour_and_the_other_lists_go_on()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1), new ShopList("b", null, 2)));
        h.Answer = Pages(r => r.Url.Contains("/a?") ? "other" : "1 5");
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
        Assert.Equal((RunStatus.Failed, "a, page 1: The answer had an unexpected format."), (await h.RunsAsync()).Select(r => (r.Status, r.Error)).First());
        // Twice more, then not again today.
        for (var i = 0; i < 5; i++)
        {
            h.Clock.Advance(TimeSpan.FromMinutes(61));
            await ReadAllAsync(h);
        }
        Assert.Equal(4, Paths(h).Count(p => p.StartsWith("/a?")));
    }

    /// <summary>The normal state of most shops: more lists are due than the day has pages.</summary>
    [Fact]
    public async Task A_list_that_failed_has_its_place_again_the_next_day()
    {
        ShopList[] lists = [new("bread", null, 0, Daily: true), .. Enumerable.Range(0, 20).Select(i => new ShopList($"l{i}", null, 1))];
        await using var h = await HarnessAsync(database, pages: 5, new MadeUp(SourceCodes.Nabiji, lists));
        h.Answer = r => IsRobots(r) ? Status(404) : r.Url.Contains("/bread?") ? Status(500) : Html("1 5");
        await ReadAllAsync(h);
        Assert.Equal(["/bread?page=1", "/bread?page=1", "/l0?page=1", "/l1?page=1", "/l2?page=1"], Paths(h)); // asked twice, then the others go on
        h.Answer = Pages(_ => "1 5");
        for (var day = 1; day < 4; day++)
        {
            h.Clock.Advance(TimeSpan.FromDays(1));
            h.Sent.Clear();
            await ReadAllAsync(h);
            Assert.Equal("/bread?page=1", Paths(h)[0]);
        }
    }

    /// <summary>Three failed runs one after the other end the day, so the lists that do not work may not all stand in front.</summary>
    [Fact]
    public async Task Lists_that_never_work_do_not_end_the_day_of_the_others()
    {
        ShopList[] lists = [.. Enumerable.Range(0, 4).Select(i => new ShopList($"bad{i}", null, 0, Daily: true)), .. Enumerable.Range(0, 3).Select(i => new ShopList($"good{i}", null, 1))];
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Nabiji, lists));
        h.Answer = Pages(r => r.Url.Contains("/bad") ? "other" : "1 5");
        for (var day = 0; day < 4; day++)
        {
            await ReadAllAsync(h);
            h.Clock.Advance(TimeSpan.FromDays(1));
            if (day == 0) // the first day: nobody knows yet which ones do not work
                h.Sent.Clear();
        }
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(3, Paths(h).Count(p => p.StartsWith($"/good{i}?"))));
        Assert.All(Enumerable.Range(0, 4), i => Assert.InRange(Paths(h).Count(p => p.StartsWith($"/bad{i}?")), 3, 30));
    }

    /// <summary>A list of many pages, one of which never works. It costs this page and nothing else.</summary>
    [Fact]
    public async Task A_page_that_never_works_is_left_out_and_the_list_goes_on()
    {
        ShopList[] lists = [new("a", null, 1, 8), new("b", null, 2, 8), new("c", null, 3, 8)];
        await using var h = await HarnessAsync(database, pages: 6, new MadeUp(SourceCodes.Dressup, lists));
        h.Answer = Pages(r => r.Url.EndsWith("/a?page=3") ? "other" : "1 5|next");
        var days = new List<List<string>>();
        for (var day = 0; day < 24; day++)
        {
            h.Sent.Clear();
            await ReadAllAsync(h);
            days.Add(Paths(h));
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal("/a?page=3", days[1][0]); // once is no reason to leave it out
        Assert.Contains((await h.RunsAsync()), r => r.Error == "a, page 3, left out in this round: The answer had an unexpected format.");
        Assert.All(new[] { 1, 2, 4, 5, 6, 7, 8 }, page =>
        {
            var read = Enumerable.Range(0, 24).Where(day => days[day].Contains($"/a?page={page}")).ToList();
            Assert.All([.. read.Zip(read.Skip(1)), (read[^1], 23)], x => Assert.InRange(x.Item2 - x.Item1, 0, 7));
        });
    }

    [Fact]
    public async Task After_three_pages_that_do_not_work_the_list_begins_again()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Dressup, new ShopList("a", null, 1, 50)));
        h.Answer = Pages(r => r.Url.EndsWith("page=1") || r.Url.EndsWith("page=2") ? "1 5|next" : "other");
        var days = new List<string>();
        for (var day = 0; day < 9; day++)
        {
            h.Sent.Clear();
            await ReadAllAsync(h);
            days.Add(string.Join(' ', Paths(h).Select(p => p.Split('=')[1])));
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal(["1 2 3", "3", "4", "5", "1 2 3", "3", "4", "5", "1 2 3"], days);
    }

    [Fact]
    public async Task The_last_page_that_never_works_ends_the_round()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Dressup, new ShopList("a", null, 1, 3)));
        h.Answer = Pages(r => r.Url.EndsWith("page=3") ? "other" : "1 5|next");
        for (var day = 0; day < 3; day++)
        {
            await ReadAllAsync(h);
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal(["1", "2", "3", "3", "1", "2", "3"], Paths(h).Select(p => p.Split('=')[1]));
    }

    /// <summary>With the limit of the seeder. 734 prices stand on this one page.</summary>
    [Fact]
    public async Task One_error_at_ekalata_does_not_cost_the_day()
    {
        await using var h = await HarnessAsync(database, pages: 2, ShopReader.Sites.Single(s => s.SourceCode == SourceCodes.Ekalata));
        var asked = 0;
        h.Answer = r => IsRobots(r) ? Status(404) : ++asked == 1 ? Status(502) : Html(SiteHarness.Fixture("shops/ekalata.html").Replace("\\\"totalDeals\\\":734", "\\\"totalDeals\\\":9"));
        await ReadAllAsync(h);
        await using var db = h.Db();
        Assert.Equal((2, 7), (Paths(h).Count, await db.ShopItems.CountAsync())); // two of the nine offers begin the next day
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);
        Assert.Equal(3, Paths(h).Count); // without an error the second page of the day is not used
    }

    [Fact]
    public async Task A_page_where_most_cards_cannot_be_read_is_not_stored()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1)));
        h.Answer = Pages(_ => "1 5,2,3");
        await ReadAllAsync(h);
        await using var db = h.Db();
        Assert.False(await db.ShopItems.AnyAsync());
        h.Clock.Advance(TimeSpan.FromMinutes(61));
        h.Answer = Pages(_ => "1 5,2 5,3");
        await ReadAllAsync(h);
        Assert.Equal(2, await db.ShopItems.CountAsync());
        Assert.Equal("a, page 1: 1 cards could not be read.", (await h.RunsAsync())[^1].Error);
    }

    [Fact]
    public async Task A_category_that_is_gone_ends_its_round()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1), new ShopList("b", null, 2)));
        h.Answer = r => IsRobots(r) || r.Url.Contains("/a?") ? Status(404) : Html("1 5");
        Assert.Equal(1, await ReadAllAsync(h));
        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
        Assert.Equal((RunStatus.Ok, "a, page 1: HTTP 404."), (await h.RunsAsync()).Select(r => (r.Status, r.Error)).Single());
    }

    [Fact]
    public async Task What_a_page_teaches_is_read_later_and_stays_after_a_restart()
    {
        var shop = new MadeUp(SourceCodes.Nabiji, new ShopList("home", "cola", 1, Daily: true)) { Learns = true };
        await using var h = await HarnessAsync(database, pages: 2, shop);
        h.Answer = Pages(_ => "1 5|learn:x|learn:home|learn:y");
        await ReadAllAsync(h);
        Assert.Equal(["/home?page=1", "/x?page=1"], Paths(h));
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);
        Assert.Equal(["/home?page=1", "/y?page=1"], Paths(h).Skip(2));
    }

    [Fact]
    public async Task Without_the_filter_the_next_pages_are_asked_without_it_for_ever()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Dressup, new ShopList("shoes", "shoes", 1, 3)));
        h.Answer = Pages(r => r.Url.Contains(":all") ? r.Url.Contains("page=3") ? "3 5" : "2 5|next" : "1 5|next|nofilter");
        await ReadAllAsync(h);
        Assert.Equal(["/shoes?page=1", "/shoes:all?page=2", "/shoes:all?page=3"], Paths(h));
        Assert.Contains("no filter", Assert.Single(await h.RunsAsync()).Error);
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);
        Assert.Equal("/shoes:all?page=1", Paths(h)[3]);
    }

    [Fact]
    public async Task Every_second_day_means_a_day_between()
    {
        await using var h = await HarnessAsync(database, pages: 1, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1, 3)));
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Domino).ExecuteUpdateAsync(s => s.SetProperty(x => x.ReadEveryDays, 2));
        h.Answer = Pages(_ => "1 5|next");
        var days = new List<int>();
        for (var day = 0; day < 5; day++)
        {
            days.Add(await ReadAllAsync(h));
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal([1, 0, 1, 0, 1], days);
    }

    // ---- wishes of the customer ----

    [Fact]
    public async Task A_chosen_kind_opens_its_lists_and_comes_first()
    {
        ShopList[] lists = [new("toys", "toys", 1, 2), new("dresses", "clothes", 2, 4, OnlyWhenChosen: true), new("bags", "bags", 3, 4, OnlyWhenChosen: true)];
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Dressup, lists));
        h.Answer = Pages(_ => "1 5|next");
        await ReadAllAsync(h);
        Assert.Equal(["/toys?page=1", "/toys?page=2"], Paths(h));

        await using (var db = h.Db())
        {
            (await db.Settings.SingleAsync()).Shops = new() { Kinds = ["fashion"] };
            await db.SaveChangesAsync();
        }
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);
        // The two share the four pages.
        Assert.Equal(["/dresses?page=1", "/dresses?page=2", "/bags?page=1", "/bags?page=2", "/toys?page=1", "/toys?page=2"], Paths(h).Skip(2));
    }

    [Fact]
    public async Task A_watched_product_with_a_page_of_its_own_comes_first_and_its_list_needs_no_hurry()
    {
        await using var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new ShopList("a", null, 1), new ShopList("b", null, 2)));
        h.Answer = Pages(r => r.Url.Contains("/b?") ? "thing 5" : "1 5");
        await ReadAllAsync(h);
        await using (var db = h.Db())
        {
            var item = await db.ShopItems.SingleAsync(i => i.ExternalId == "thing");
            db.Add(new ShopTarget { ProductId = item.ProductId, Amount = 4, CreatedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        h.Clock.Advance(TimeSpan.FromDays(1));
        h.Sent.Clear();
        await ReadAllAsync(h);
        Assert.Equal(["/p/thing?page=1", "/a?page=1", "/b?page=1"], Paths(h));
    }

    // ---- the page of one product ----

    private const string Trousers = "/ka/product/adidas-mamakatsis-sharvali-m-sl-sj-to-pt-1";

    /// <summary>Topsport with one product in its list, which is tracked since yesterday and is not in the list any more.</summary>
    private static async Task<SiteHarness> TrackedAsync(TestDatabase database)
    {
        var h = await HarnessAsync(database, ShopReader.Sites.Single(s => s.SourceCode == SourceCodes.Topsport));
        h.Answer = Pages(r => r.Url.EndsWith("/sale") ? Card("7", "ადიდას შარვალი", Trousers, 60) : Card("8", "სხვა", "/ka/product/other", 10));
        await ReadAllAsync(h);
        await using var db = h.Db();
        var item = await db.ShopItems.SingleAsync(i => i.ExternalId == "7");
        db.AddRange(new ShopTarget { ProductId = item.ProductId, AnyFall = true, CreatedAt = h.Clock.GetUtcNow() }, new ShopTarget { ProductId = item.ProductId, ShopCode = "topsport", Amount = 5, CreatedAt = h.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        NextDay(h);
        return h;
    }

    private static string Card(string id, string title, string path, decimal price) =>
        $"""<div wire:key="prd-{id}"><h2><a href="https://topsport.ge{path}">{title}</a></h2><div class="product-price"><span>{price} ₾</span></div></div>""";

    private static void NextDay(SiteHarness h)
    {
        h.Clock.Advance(TimeSpan.FromDays(1));
        h.Sent.Clear();
    }

    /// <summary>The lists have only another thing, and this is the page.</summary>
    private static void Page(SiteHarness h, Func<HttpResponseMessage> page, string robots = "") =>
        h.Answer = r => IsRobots(r) ? Html(robots) : r.Url.EndsWith(Trousers) ? page() : Html(Card("8", "სხვა", "/ka/product/other", 10));

    private static async Task<(ShopItem Item, ShopNextLook Look)> TrousersAsync(SiteHarness h)
    {
        await using var db = h.Db();
        var item = await db.ShopItems.AsNoTracking().Include(i => i.Prices.OrderBy(p => p.Id)).SingleAsync(i => i.ExternalId == "7");
        return (item, (await h.UseAsync<IShopReader, IReadOnlyDictionary<string, ShopRound>>(r => r.RoundsAsync(default)))[SourceCodes.Topsport].Looks[item.Id]);
    }

    [Fact]
    public async Task The_page_of_a_tracked_product_changes_its_price_and_nothing_else()
    {
        await using var h = await TrackedAsync(database);
        var before = (await TrousersAsync(h)).Item;
        Page(h, () => Html(SiteHarness.Fixture("shops/product-topsport.html")));
        await ReadAllAsync(h);
        Assert.Equal(1, Paths(h).Count(p => p == Trousers)); // two lines of My list, one page
        var (item, look) = await TrousersAsync(h);
        Assert.Equal((50m, ShopStock.InStock, new DateOnly(2026, 12, 3)), (item.Price, item.Stock, item.SeenOn));
        Assert.Equal((before.Title, before.Brand, before.MakerCode, before.KindCode, before.ListKey, before.ProductId, before.Url), (item.Title, item.Brand, item.MakerCode, item.KindCode, item.ListKey, item.ProductId, item.Url));
        Assert.Equal([60m, 50m], item.Prices.Select(p => p.Price));
        Assert.Equal(new ShopNextLook(new DateOnly(2026, 12, 4)), look);
        // The page is no list: it is in no round, and no list is learned from it.
        await using var db = h.Db();
        Assert.Equal("p" + Trousers, (await db.ShopLists.SingleAsync(l => l.Key.StartsWith("p/"))).Key);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(1, Paths(h).Count(p => p == Trousers));
    }

    [Fact]
    public async Task A_page_that_is_about_another_product_stores_nothing_and_the_lists_go_on()
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => Html(SiteHarness.Fixture("shops/product-topsport.html").Replace("pt-1", "pt-2") + """<form><div class="g-recaptcha"></div></form>"""));
        await ReadAllAsync(h);
        Assert.Equal(1, Paths(h).Count(p => p == Trousers)); // again tomorrow
        Assert.Equal(60, (await TrousersAsync(h)).Item.Price);
        Assert.Contains(await h.RunsAsync(), r => r.Status == RunStatus.Ok && r.Error?.Contains("another product") == true);
        Assert.Contains("/ka/products/proteini", Paths(h));
    }

    [Fact]
    public async Task A_forbidden_page_of_a_product_is_never_sent_and_stops_nothing()
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => Html(""), "User-agent: *\nDisallow: /ka/product/");
        await ReadAllAsync(h);
        Assert.DoesNotContain(Trousers, Paths(h));
        Assert.Contains("/ka/products/proteini", Paths(h));
        Assert.Null((await SourceAsync(h, SourceCodes.Topsport)).BlockedAt);
        Assert.Equal(new ShopNextLook(null, NotAllowed: true), (await TrousersAsync(h)).Look);
    }

    /// <summary>The site sends the page where robots.txt forbids: that address is not asked, the page counts as not there, and the site goes on.</summary>
    [Fact]
    public async Task A_page_of_a_product_sent_where_robots_txt_forbids_stops_nothing()
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("/search?q=adidas", UriKind.Relative) }, Content = new StringContent("") }, "User-agent: *\nDisallow: /search");
        await ReadAllAsync(h);
        Assert.Contains(Trousers, Paths(h));
        Assert.DoesNotContain(Paths(h), p => p.StartsWith("/search"));
        Assert.Contains("/ka/products/proteini", Paths(h));
        Assert.Null((await SourceAsync(h, SourceCodes.Topsport)).BlockedAt);
        Assert.Equal(new DateOnly(2026, 12, 3), (await TrousersAsync(h)).Look.GoneSince);
    }

    [Fact]
    public async Task A_page_that_is_not_there_on_two_days_is_gone()
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => Status(404));
        await ReadAllAsync(h);
        var (item, look) = await TrousersAsync(h);
        Assert.Equal((null, new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4)), (item.GoneOn, look.GoneSince, look.On));
        NextDay(h);
        await ReadAllAsync(h);
        (item, look) = await TrousersAsync(h);
        Assert.Equal((new DateOnly(2026, 12, 4), new ShopNextLook(null, GoneSince: new DateOnly(2026, 12, 3))), (item.GoneOn, look));
        Assert.Equal(60, Assert.Single(item.Prices).Price);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.DoesNotContain(Trousers, Paths(h));
    }

    [Fact]
    public async Task A_page_that_is_there_again_is_not_gone()
    {
        await using var h = await TrackedAsync(database);
        var answers = new Queue<Func<HttpResponseMessage>>([() => Status(410), () => Html(SiteHarness.Fixture("shops/product-topsport.html")), () => Status(404)]);
        Page(h, () => answers.Dequeue()());
        for (var day = 0; day < 3; day++)
        {
            await ReadAllAsync(h);
            NextDay(h);
        }
        Assert.Null((await TrousersAsync(h)).Item.GoneOn);
    }

    [Fact]
    public async Task A_page_that_was_not_there_is_not_gone_when_the_list_has_the_product_again()
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => Status(404));
        await ReadAllAsync(h);
        Assert.Equal(new DateOnly(2026, 12, 3), (await TrousersAsync(h)).Look.GoneSince);
        NextDay(h);
        h.Answer = r => IsRobots(r) ? Html("") : r.Url.EndsWith(Trousers) ? Status(404) : Html(Card("7", "ადიდას შარვალი", Trousers, 60));
        await ReadAllAsync(h);
        NextDay(h);
        await ReadAllAsync(h);
        var (item, look) = await TrousersAsync(h);
        Assert.Equal((null, new DateOnly(2026, 12, 5), null), (item.GoneOn, item.SeenOn, look.GoneSince));
    }

    /// <summary>List a had these goods, and now it has only another thing. They are tracked.</summary>
    private static async Task<SiteHarness> LeftTheListAsync(TestDatabase database, int count)
    {
        var h = await HarnessAsync(database, new MadeUp(SourceCodes.Domino, new("a", null, 1, Daily: true), new("b", null, 2)));
        var goods = string.Join(", ", Enumerable.Range(1, count).Select(i => $"{i} 5"));
        h.Answer = Pages(r => r.Url.Contains("/a?") ? goods : "99 5");
        await ReadAllAsync(h);
        await using var db = h.Db();
        foreach (var item in await db.ShopItems.Where(i => i.ExternalId != "99").OrderBy(i => i.Id).ToListAsync())
            db.Add(new ShopTarget { ProductId = item.ProductId, AnyFall = true, CreatedAt = h.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        NextDay(h);
        return h;
    }

    [Fact]
    public async Task Pages_of_products_that_never_work_do_not_end_the_day_of_the_lists()
    {
        await using var h = await LeftTheListAsync(database, 3);
        h.Answer = r => IsRobots(r) ? Status(404) : r.Url.Contains("/p/") ? Status(500) : Html("99 5");
        for (var day = 0; day < 4; day++)
        {
            await ReadAllAsync(h);
            Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h).Where(p => !p.StartsWith("/p/")).Order());
            NextDay(h);
        }
    }

    [Fact]
    public async Task Pages_of_products_that_moved_do_not_keep_the_places_of_the_others()
    {
        await using var h = await LeftTheListAsync(database, 7);
        h.Answer = r => IsRobots(r) ? Status(404) : r.Url.Contains("/p/6?") ? Html("6 4") : r.Url.Contains("/p/7?") ? Html("7 4") : r.Url.Contains("/p/") ? Status(301) : Html("99 5");
        await ReadAllAsync(h);
        Assert.Equal(["/p/1?page=1", "/p/2?page=1", "/p/3?page=1", "/p/4?page=1", "/p/5?page=1"], Paths(h).Where(p => p.StartsWith("/p/")));
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(["/p/6?page=1", "/p/7?page=1"], Paths(h).Where(p => p.StartsWith("/p/")).Take(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_refused_page_of_a_product_stops_the_site(bool captcha)
    {
        await using var h = await TrackedAsync(database);
        Page(h, () => captcha ? Html("""<html><div class="g-recaptcha"></div></html>""") : Status(403));
        await ReadAllAsync(h);
        Assert.Equal(["/ka/products/sale", Trousers], Paths(h)[^2..]); // the list could have brought it, so it comes first
        Assert.NotNull((await SourceAsync(h, SourceCodes.Topsport)).BlockedAt);
    }

    /// <summary>pricechek.ge names the address at Alta, so both prices are of one thing in one shop.</summary>
    [Fact]
    public async Task What_pricechek_names_at_alta_is_one_product_with_it()
    {
        IShopConnector[] sites = [.. ShopReader.Sites.Where(s => s.SourceCode is SourceCodes.Pricechek or SourceCodes.Alta)];
        await using var h = await HarnessAsync(database, sites);
        h.Answer = Pages(r => r.Url.Contains("alta.ge")
            ? SiteHarness.Fixture("shops/alta-tvs.html").Replace("\"id\":46666", "\"id\":49161")
            : r.Url.EndsWith("/discounts")
            ? """<section><h2>Beauty &amp; health: discounts</h2><a class="card" href="/en/p/tmis-sakhvevi-dreame-airstyle-pro-hi-rose-pink-ams01a-v2b74031aecfa"><span class="store-name">iPlus</span><h3 class="card-title">Dreame Styler</h3><span class="price">1,049 ₾</span><span class="card-was">was 1,999 ₾</span></a></section>"""
            : SiteHarness.Fixture("shops/pricechek-product.html"));
        await ReadAllAsync(h); // the page of the idea is read by itself
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);
        await using var db = h.Db();
        var items = await db.ShopItems.AsNoTracking().Where(i => i.ShopCode == "alta" && (i.ReadOn == SourceCodes.Pricechek || i.ExternalId == "49161")).ToListAsync();
        Assert.Equal(2, items.Count);
        Assert.Single(items.Select(i => i.ProductId).Distinct());
        Assert.Equal((1999m, true), await db.ShopItems.Include(i => i.Prices).SingleAsync(i => i.ShopCode == "iplus") is var iplus ? (iplus.OldPrice!.Value, iplus.Prices.Single().Reduced) : default);
    }

    // ---- what the app says of it ----

    [Fact]
    public async Task A_kind_without_prices_says_when_it_is_read()
    {
        await using var h = await HarnessAsync(database, pages: 2, new MadeUp(SourceCodes.Nabiji, new ShopList("a", "cola", 1, 3), new ShopList("b", "milk", 2, 2), new ShopList("c", "toys", 3, 1)));
        Task<Core.Dtos.ShopPlannedDto?> Planned(string kind) => h.UseAsync<IShopReader, Core.Dtos.ShopPlannedDto?>(r => r.PlannedAsync(kind, default));
        Assert.Equal(new("2 Nabiji", new DateOnly(2026, 12, 4)), await Planned("milk")); // the fifth page at 2 a day
        Assert.Equal(new("2 Nabiji", new DateOnly(2026, 12, 3)), await Planned("food")); // cola is one of them
        Assert.Null(await Planned("tires"));
        h.Answer = Pages(_ => "1 5|next");
        await ReadAllAsync(h);
        Assert.Null(await Planned("toys")); // the made-up goods are toys
        await h.OnlyAsync();
        Assert.Null(await Planned("milk"));
    }

    // ---- what is stored ----

    [Fact]
    public async Task A_shop_with_a_site_of_its_own_is_known_from_pricechek_and_another_seller_is_not()
    {
        var connector = ShopReader.Sites.Single(s => s.SourceCode == SourceCodes.Pricechek);
        await using var h = await HarnessAsync(database, connector);
        var list = "https://pricechek.ge/en/p/tmis-sakhvevi-dreame-airstyle-pro-hi-rose-pink-ams01a-v2b74031aecfa";
        h.Answer = Pages(r => r.Url.EndsWith("/discounts") ? $"""<section><h2>Beauty &amp; health: discounts</h2><a class="card" href="{new Uri(list).AbsolutePath}"><span class="store-name">iPlus</span><h3 class="card-title">Dreame Styler</h3><span class="price">1,049 ₾</span></a></section>"""
            : SiteHarness.Fixture("shops/pricechek-product.html").Replace("https://itechnics.ge/maghazia/self-care/hair-styler/dreame-airstyle-pro-hi-rose-pink-ams01a/\",\"price", "\",\"price"));
        await ReadAllAsync(h);
        await using var db = h.Db();
        db.Add(new ShopTarget { ProductId = (await db.ShopItems.SingleAsync()).ProductId, Amount = 900, CreatedAt = h.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        h.Clock.Advance(TimeSpan.FromDays(1));
        await ReadAllAsync(h);

        Assert.Contains(h.Sent, r => r.Url == list);
        var items = await db.ShopItems.AsNoTracking().OrderBy(i => i.ShopCode).Select(i => new { i.ShopCode, i.Price, i.ProductId }).ToListAsync();
        // iTechnics has no page of its own here, so nobody knows what it is.
        Assert.Equal([("alta", 1199m), ("ee.ge", 1199.99m), ("iplus", 1049m), ("kontakt-home", 1199.99m), ("mstore.ge", 1199m)], items.Select(i => (i.ShopCode, i.Price)));
        Assert.Single(items.Select(i => i.ProductId).Distinct());
        Assert.Equal("https://iplus.com.ge", (await db.Shops.AsNoTracking().SingleAsync(s => s.Code == "iplus")).Url);
    }

    /// <summary>The list of discounts names an earlier price, the page of the product never does. Both are read every day.</summary>
    [Fact]
    public async Task A_watched_product_of_pricechek_has_one_history_from_two_pages()
    {
        await using var h = await HarnessAsync(database, ShopReader.Sites.Single(s => s.SourceCode == SourceCodes.Pricechek));
        const string Path = "/en/p/tmis-sakhvevi-dreame-airstyle-pro-hi-rose-pink-ams01a-v2b74031aecfa";
        void Answer(string price, string card, string was) => h.Answer = Pages(r => r.Url.EndsWith("/discounts")
            ? $"""<section><h2>Beauty &amp; health: discounts</h2><a class="card" href="{Path}"><span class="store-name">Alta</span><h3 class="card-title">Dreame Styler</h3><span class="price">{card} ₾</span><span class="card-was">was {was} ₾</span></a></section>"""
            : SiteHarness.Fixture("shops/pricechek-product.html").Replace("\"1199.00\"", $"\"{price}\""));
        await using var db = h.Db();
        Task<ShopItem> ItemAsync() => db.ShopItems.AsNoTracking().Include(i => i.Prices.OrderBy(p => p.Id)).SingleAsync(i => i.ShopCode == "alta");

        Answer("1199.00", "1,199", "2,399");
        await ReadAllAsync(h);
        db.Add(new ShopTarget { ProductId = (await ItemAsync()).ProductId, Amount = 900, CreatedAt = h.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        for (var day = 0; day < 6; day++)
        {
            h.Clock.Advance(TimeSpan.FromDays(1));
            await ReadAllAsync(h);
        }
        Assert.Equal(7, Paths(h).Count(p => p == Path)); // on the first day because it fell so far
        var item = await ItemAsync();
        Assert.Equal(2399, item.OldPrice);
        Assert.Equal((1199m, true, 2399m, 7), Assert.Single(item.Prices) is var only ? (only.Price, only.Reduced, only.OldPrice!.Value, only.LookDays) : default);

        // It falls, and the page of the product says it first.
        h.Clock.Advance(TimeSpan.FromDays(1));
        h.Sent.Clear();
        Answer("999.00", "999", "1,199");
        await ReadAllAsync(h);
        Assert.Equal([Path, "/en/c/discounts"], Paths(h));
        item = await ItemAsync();
        Assert.Equal((999m, 1199m), (item.Price, item.OldPrice));
        Assert.Equal([(1199m, true, 7), (999m, true, 1)], item.Prices.Select(p => (p.Price, p.Reduced, p.LookDays)));
    }

    [Fact]
    public async Task The_real_shops_are_asked_in_the_order_of_the_plan()
    {
        await using var h = await HarnessAsync(database, ShopReader.Sites);
        var asked = new List<string>();
        h.Answer = r =>
        {
            if (!IsRobots(r) && !asked.Contains(new Uri(r.Url).Host))
                asked.Add(new Uri(r.Url).Host);
            return IsRobots(r) ? Status(404) : Html("<html>changed</html>");
        };
        for (var i = 0; i < ShopReader.Sites.Length; i++)
            await ReadAsync(h);
        Assert.Equal(["ekalata.gov.ge", "2nabiji.ge", "dressup.ge", "topsport.ge", "www.domino.com.ge", "gorgia.ge", "biblusi.ge", "pricechek.ge", "online.zgapari.ge", "europroduct.ge", "alta.ge", "babyhouse.ge", "breezy.ge"], asked);
        // All of them have changed here, so nothing is stored and each is a problem in the log.
        Assert.All(await h.RunsAsync(), r => Assert.Equal(RunStatus.Failed, r.Status));
    }

    // ---- shops that need no code (docs/PLAN_MARKET.md, sections 4.2 to 4.6) ----

    private static MadeUp ByRow(string code, params ShopList[] lists) => new(code, lists) { Row = new ShopRow { Host = code + ".ge", Name = code, System = "woo", Lists = [] } };

    private static async Task DayAsync(SiteHarness h, Func<SentRequest, string> page)
    {
        h.Sent.Clear();
        h.Answer = Pages(page);
        await ReadAllAsync(h);
        h.Clock.Advance(TimeSpan.FromDays(1));
    }

    private static string Cards(int from, int count, string price = "5") => string.Join(", ", Enumerable.Range(from, count).Select(i => $"{i} {price}"));

    [Fact]
    public async Task The_rules_of_a_shop_are_read_once_a_month_and_more_words_stop_it()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, Daily: true)));
        var site = (await SourceAsync(h, SourceCodes.Domino)).BaseUrl;
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Domino).ExecuteUpdateAsync(s => s.SetProperty(x => x.TermsUrl, site + "/terms").SetProperty(x => x.TermsReadOn, new DateOnly(2026, 11, 20)).SetProperty(x => x.TermsWords, 1));
        Func<SentRequest, string> With(string rules) => r => r.Url.EndsWith("/terms") ? rules : "1 5";

        await DayAsync(h, With("<p>personal use</p>"));
        Assert.DoesNotContain("/terms", Paths(h));
        h.Clock.Advance(TimeSpan.FromDays(20));
        await DayAsync(h, With("<p>personal use</p><p>Pay in GEL.</p>"));
        Assert.Equal(["/terms", "/a?page=1"], Paths(h));
        await DayAsync(h, With("<p>personal use</p>"));
        Assert.Equal(["/a?page=1"], Paths(h));
        h.Clock.Advance(TimeSpan.FromDays(31));
        await DayAsync(h, With("<p>personal use</p><p>No robots.</p>"));
        Assert.Equal(["/terms"], Paths(h));
        Assert.Equal((StopKind.Forbidden, 2), (await SourceAsync(h, SourceCodes.Domino)) is var s ? (s.BlockedKind!.Value, s.TermsWords!.Value) : default);
    }

    [Fact]
    public async Task Rules_on_another_host_are_never_asked()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1)));
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Domino).ExecuteUpdateAsync(s => s.SetProperty(x => x.TermsUrl, "https://elsewhere.ge/terms"));
        await DayAsync(h, _ => "1 5");
        Assert.DoesNotContain(h.Sent, r => r.Url.Contains("elsewhere"));
        Assert.Equal(["/a?page=1"], Paths(h));
    }

    [Fact]
    public async Task Half_of_the_goods_missing_proves_nothing_until_the_second_round_says_the_same()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, Daily: true)));
        await DayAsync(h, _ => Cards(1, 12));
        await DayAsync(h, _ => Cards(1, 5));
        Assert.Equal(SiteTrouble.FewCards, (await SourceAsync(h, SourceCodes.Domino)).Trouble);
        Assert.Equal("", await GoneAsync(h));
        await DayAsync(h, _ => Cards(1, 5));
        Assert.Null((await SourceAsync(h, SourceCodes.Domino)).Trouble);
        Assert.Equal("10 11 12 6 7 8 9", await GoneAsync(h));
    }

    [Fact]
    public async Task Cards_without_a_price_are_no_error_and_a_round_with_them_proves_what_is_gone()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, Daily: true)));
        var withoutPrice = Cards(100, 60, "0");
        await DayAsync(h, _ => $"{Cards(1, 40)}, {withoutPrice}");
        await DayAsync(h, _ => $"{Cards(1, 39)}, {withoutPrice}");
        Assert.Equal("40", await GoneAsync(h));
        Assert.All(await h.RunsAsync(), r => Assert.Equal((RunStatus.Ok, null), (r.Status, r.Error)));
        await using var db = h.Db();
        Assert.Equal(40, await db.ShopItems.CountAsync());
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(10, true)]
    public async Task Nothing_is_concluded_from_a_shop_where_hardly_anything_is_in_stock(int soldOut, bool evidence)
    {
        var shop = ByRow(SourceCodes.Domino, new ShopList("a", null, 1, Daily: true));
        shop.SoldOut = soldOut;
        await using var h = await HarnessAsync(database, shop);
        await DayAsync(h, _ => Cards(1, 20));
        Assert.Equal(evidence ? null : SiteTrouble.SoldOut, (await SourceAsync(h, SourceCodes.Domino)).Trouble);
        await using (var db = h.Db())
        {
            Assert.Equal(evidence, (await db.Shops.SingleAsync(s => s.OwnSourceCode == SourceCodes.Domino)).Evidence);
            // The customer has looked and decides otherwise. Only the first round asks.
            await db.Shops.ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, true));
        }
        await DayAsync(h, _ => Cards(1, 20));
        await using (var db = h.Db())
            Assert.True((await db.Shops.SingleAsync(s => s.OwnSourceCode == SourceCodes.Domino)).Evidence);
    }

    [Fact]
    public async Task A_site_that_repeats_its_last_page_ends_there()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, 50, Daily: true)));
        await DayAsync(h, r => r.Url.EndsWith("page=1") ? Cards(1, 5) + "|next" : Cards(6, 3) + "|next");
        Assert.Equal(["/a?page=1", "/a?page=2", "/a?page=3"], Paths(h));
        await using (var db = h.Db())
            Assert.Equal((2, 8), (await db.ShopLists.SingleAsync()) is var l ? (l.TotalPages!.Value, l.WholeCards!.Value) : default);
        await DayAsync(h, r => r.Url.EndsWith("page=1") ? Cards(1, 5) + "|next" : Cards(6, 2) + "|next");
        Assert.Equal("8", await GoneAsync(h));
    }

    [Fact]
    public async Task A_site_without_an_answer_for_two_weeks_is_asked_once_a_week_and_one_that_answers_again_is_open()
    {
        await using var h = await HarnessAsync(database, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, Daily: true)));
        var asked = new List<int>();
        for (var day = 0; day < 30; day++)
        {
            h.Sent.Clear();
            h.Answer = r => IsRobots(r) ? Status(404) : Status(503);
            await ReadAllAsync(h);
            if (Paths(h).Count > 0)
                asked.Add(day);
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal([.. Enumerable.Range(0, 14), 20, 27], asked);
        h.Clock.Advance(TimeSpan.FromDays(7));
        await DayAsync(h, _ => "1 5");
        Assert.Null((await SourceAsync(h, SourceCodes.Domino)).Trouble);
        await DayAsync(h, _ => "1 5");
        Assert.Single(Paths(h));
    }

    [Fact]
    public async Task Side_by_side_each_site_keeps_its_own_pause()
    {
        string[] sites = [SourceCodes.Domino, SourceCodes.Gorgia, SourceCodes.Biblusi];
        await using var h = await HarnessAsync(database, [.. sites.Select(s => ByRow(s, new ShopList("a", null, 1, 15)))]);
        h.Answer = Pages(_ => "1 5|next|pages");
        await Task.WhenAll(sites.Select(s => h.UseAsync<IShopReader, int?>(r => r.ReadAsync(s, new HashSet<long>(), default))));
        foreach (var site in h.Sent.GroupBy(r => new Uri(r.Url).Host))
        {
            Assert.Equal(16, site.Count()); // with robots.txt
            Assert.All(site.Zip(site.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(5), $"{site.Key} {p.Second.At - p.First.At}"));
        }
        Assert.All(await h.RunsAsync(), r => Assert.Equal((RunStatus.Ok, 15), (r.Status, r.PagesFetched)));
    }

    private static string WooThing(int id) =>
        $$$"""{"id":{{{id}}},"name":"Toy {{{id}}}","permalink":"https://kidlykids.ge/product/{{{id}}}/","prices":{"price":"500","regular_price":"500","currency_code":"GEL","currency_minor_unit":2},"is_in_stock":true}""";

    [Fact]
    public async Task A_list_that_begins_at_page_5_ends_at_the_last_page_of_the_shop()
    {
        var shop = ShopSites.Find("kidlykids.ge")!;
        await using var h = await HarnessAsync(database, new ShopSystemConnector(shop));
        async Task RoundAsync(int goodsOnLastPage)
        {
            h.Sent.Clear();
            h.Answer = r =>
            {
                if (!r.Url.Contains("/wp-json/"))
                    return Status(404);
                var page = int.Parse(System.Text.RegularExpressions.Regex.Match(r.Url, @"[?&]page=(\d+)").Groups[1].Value);
                var answer = Html($"[{string.Join(',', Enumerable.Range(1, page > 11 ? 0 : page == 11 ? goodsOnLastPage : 3).Select(i => WooThing(page * 100 + i)))}]");
                answer.Headers.Add("X-WP-Total", "1087");
                answer.Headers.Add("X-WP-TotalPages", "11");
                return answer;
            };
            await ReadAllAsync(h);
            h.Clock.Advance(TimeSpan.FromDays(shop.EveryDays));
        }
        await RoundAsync(3);
        Assert.Equal([5, 6, 7, 8, 9, 10, 11], Paths(h).Where(p => p.Contains("/wp-json/")).Select(p => int.Parse(System.Text.RegularExpressions.Regex.Match(p, @"[?&]page=(\d+)").Groups[1].Value)));
        await RoundAsync(2);
        Assert.Equal("1103", await GoneAsync(h));
        // The shop counts its English copies, which are dropped.
        Assert.Equal(shop.SiteGoods, (await SourceAsync(h, shop.SourceCode)).SiteGoods);
    }

    [Fact]
    public async Task A_shop_that_has_grown_past_its_one_page_proves_nothing_and_says_so()
    {
        var shop = ShopSites.Find("esox.ge")!;
        await using var h = await HarnessAsync(database, new ShopSystemConnector(shop));
        async Task<bool> CutAsync(int from, int to, int total)
        {
            h.Answer = r => IsRobots(r) ? Status(404) : Html($$"""{"list":[{{string.Join(',', Enumerable.Range(from, to - from + 1).Select(i => $$"""{"id":"{{i}}","name":"Rod {{i}}","price":50,"comparePrice":0,"currency":"GEL","urlPart":"rod-{{i}}"}"""))}}],"totalCount":{{total}}}""");
            await ReadAllAsync(h);
            h.Clock.Advance(TimeSpan.FromDays(shop.EveryDays));
            await using var db = h.Db();
            return (await db.ShopLists.SingleAsync(l => l.SourceCode == shop.SourceCode)).Cut;
        }
        Assert.False(await CutAsync(6, 35, 30));
        Assert.True(await CutAsync(1, 30, 35)); // five new ones stand in front
        Assert.Equal("", await GoneAsync(h));
        Assert.False(await CutAsync(1, 30, 30));
        Assert.Equal("31 32 33 34 35", await GoneAsync(h));
    }

    [Fact]
    public async Task A_day_with_the_app_off_loses_nothing()
    {
        await using var h = await HarnessAsync(database, pages: 3, ByRow(SourceCodes.Domino, new ShopList("a", null, 1, 5)));
        Func<SentRequest, string> page = r => int.Parse(r.Url.Split("page=")[1]) is var n && n < 5 ? $"{n} 5|next" : $"{n} 5";
        await DayAsync(h, page);
        h.Clock.Advance(TimeSpan.FromDays(2));
        await DayAsync(h, page);
        Assert.Equal(["/a?page=4", "/a?page=5"], Paths(h));
        Assert.Equal("", await GoneAsync(h));
    }
}
