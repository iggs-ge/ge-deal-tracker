using System.IO.Compression;
using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Broken sites back (docs/PLAN_0.10.md, section 4.6): redirects, a robots.txt that is a web page, failed answers that are kept. No live site.</summary>
public class ShopMoveTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Base = "https://www.domino.com.ge";

    /// <summary>A page is "id price, id price|next". One that begins with "&lt;" is a page that this reader does not know.</summary>
    private sealed class Site(string code, params ShopList[] lists) : IShopConnector
    {
        public string SourceCode => code;
        public IReadOnlyList<ShopList> Lists => lists;
        public ShopRow? Row { get; init; }
        public string PathOf(ShopList list, int page) => $"/{list.Key}?page={page}";

        public ShopPage Read(ShopList list, int page, string body)
        {
            if (body.StartsWith('<'))
                throw new FormatException("Made up.");
            var parts = body.Split('|');
            var cards = parts[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(c => c.Split(' ')).ToList();
            return new([.. cards.Select(c => new ShopDraft(c[0], $"თოჯინა {c[0]}", decimal.Parse(c[1])) { ShopCode = code, ShopName = code, Url = $"{Base}/p/{c[0]}" })], parts.Contains("next"));
        }
    }

    private static Site Shop(int pages = 1, params string[] lists) =>
        new(SourceCodes.Domino, [.. (lists.Length == 0 ? ["a"] : lists).Select((l, i) => new ShopList(l, null, i + 1, pages, Daily: true))]);

    private async Task<SiteHarness> HarnessAsync(params IShopConnector[] shops)
    {
        var h = await SiteHarness.CreateAsync(database, withRates: false, shops);
        await h.OnlyAsync([.. shops.Select(s => s.SourceCode)]);
        foreach (var shop in shops)
            await h.LimitAsync(shop.SourceCode, 100);
        return h;
    }

    private static HttpResponseMessage Html(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    private static HttpResponseMessage Status(int status) => new((HttpStatusCode)status) { Content = new StringContent("") };
    private static HttpResponseMessage Moved(int status, string to) => new((HttpStatusCode)status) { Headers = { Location = new Uri(to, UriKind.RelativeOrAbsolute) }, Content = new StringContent("") };
    private static bool IsRobots(SentRequest r) => r.Url.EndsWith("/robots.txt");
    private static string PathOf(SentRequest r) => new Uri(r.Url).AbsolutePath;
    private static int PageOf(SentRequest r) => int.Parse(r.Url.Split("page=")[1]);
    private static string Cards(int from, int count) => string.Join(", ", Enumerable.Range(from, count).Select(i => $"{i} 5"));
    private static List<string> Paths(SiteHarness h) => [.. h.Sent.Where(r => !IsRobots(r)).Select(r => new Uri(r.Url).PathAndQuery)];

    private static async Task ReadAllAsync(SiteHarness h)
    {
        for (var runs = 0; await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)) is { } code; runs++)
        {
            Assert.True(runs < 50, "It never ends.");
            await h.UseAsync<IShopReader, int?>(r => r.ReadAsync(code, new HashSet<long>(), default));
        }
    }

    private static void NextDay(SiteHarness h)
    {
        h.Clock.Advance(TimeSpan.FromDays(1));
        h.Sent.Clear();
    }

    private static async Task<ShopListState> ListAsync(SiteHarness h, string key)
    {
        await using var db = h.Db();
        return await db.ShopLists.AsNoTracking().SingleAsync(l => l.SourceCode == SourceCodes.Domino && l.Key == key);
    }

    private static async Task<Source> SourceAsync(SiteHarness h)
    {
        await using var db = h.Db();
        return await db.Sources.AsNoTracking().SingleAsync(s => s.Code == SourceCodes.Domino);
    }

    private static async Task<int> UsedAsync(SiteHarness h, RunKind kind)
    {
        await using var db = h.Db();
        return await db.SourceUsage.Where(u => u.SourceCode == SourceCodes.Domino && u.Kind == kind).SumAsync(u => u.Pages);
    }

    private static async Task<string> GoneAsync(SiteHarness h)
    {
        await using var db = h.Db();
        return string.Join(' ', (await db.ShopItems.AsNoTracking().Where(i => i.GoneOn != null).OrderBy(i => i.ExternalId).ToListAsync()).Select(i => i.ExternalId));
    }

    // ---- redirects (4.1) ----

    [Fact]
    public async Task A_list_that_moved_for_good_on_its_site_is_read_there_and_asked_there_from_then_on()
    {
        await using var h = await HarnessAsync(Shop(2));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) switch
        {
            "/a" => Moved(301, "/ka/mobiluri-telefonebi-c855" + new Uri(r.Url).Query),
            "/ka/mobiluri-telefonebi-c855" => Html(PageOf(r) == 1 ? Cards(1, 24) + "|next" : Cards(25, 3)),
            _ => throw new InvalidOperationException(r.Url),
        };
        await ReadAllAsync(h);

        Assert.Equal(["/a?page=1", "/ka/mobiluri-telefonebi-c855?page=1", "/ka/mobiluri-telefonebi-c855?page=2"], Paths(h));
        Assert.Equal(3, await UsedAsync(h, RunKind.Shop));
        var list = await ListAsync(h, "a");
        Assert.Equal(($"{Base}/ka/mobiluri-telefonebi-c855?page=1", h.Clock.GetUtcNow().Date, null), (list.MovedTo, list.MovedAt!.Value.UtcDateTime.Date, list.ClosedOn));
        await using (var db = h.Db())
            Assert.Equal(27, await db.ShopItems.CountAsync());
        Assert.Equal(RunStatus.Ok, Assert.Single(await h.RunsAsync()).Status);

        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(["/ka/mobiluri-telefonebi-c855?page=1", "/ka/mobiluri-telefonebi-c855?page=2"], Paths(h)); // one request a page
    }

    [Theory]
    [InlineData(302)]
    [InlineData(307)]
    public async Task A_redirect_for_a_while_is_followed_and_not_kept(int status)
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(status, "/ka/a?page=1") : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/ka/a?page=1"], Paths(h));
        Assert.Null((await ListAsync(h, "a")).MovedTo);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal("/a?page=1", Paths(h)[0]);
    }

    [Fact]
    public async Task With_or_without_www_is_the_same_site()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(308, "https://domino.com.ge/ka/a?page=1") : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal("https://domino.com.ge/ka/a?page=1", (await ListAsync(h, "a")).MovedTo);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(["https://domino.com.ge/ka/a?page=1"], h.Sent.Where(r => !IsRobots(r)).Select(r => r.Url));
    }

    [Theory]
    [InlineData("https://other.ge/x")]
    [InlineData("http://www.domino.com.ge/a?page=1")]
    public async Task A_list_sent_to_another_site_is_not_followed_and_left_out_while_the_others_go_on(string target)
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b"));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(301, target) : Html(Cards(1, 2));
        await ReadAllAsync(h);

        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
        Assert.DoesNotContain(h.Sent, r => !r.Url.StartsWith(Base));
        var list = await ListAsync(h, "a");
        Assert.Equal((target, null), (list.MovedTo, list.ClosedOn));
        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal(RunStatus.Ok, run.Status);
        Assert.Contains("a sends us to", run.Error);
        Assert.Null((await SourceAsync(h)).Trouble); // a state of the list, no trouble of the site

        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(["/b?page=1"], Paths(h));
    }

    /// <summary>A maintenance page for a while is no move: the list is read as empty, nothing is kept, and it is asked again.</summary>
    [Theory]
    [InlineData(302)]
    [InlineData(307)]
    public async Task A_list_sent_to_another_site_for_a_while_is_asked_again(int status)
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b"));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(status, "https://maintenance.example/x") : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
        await using (var db = h.Db())
            Assert.False(await db.ShopLists.AnyAsync(l => l.MovedTo != null || l.ClosedOn != null));
        Assert.All(await h.RunsAsync(), r => Assert.Equal(RunStatus.Ok, r.Status));

        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/b?page=1"], Paths(h));
    }

    /// <summary>Only a list that we chose stops the site when the site sends it where robots.txt forbids. A later page is no change of the site.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_page_sent_where_robots_txt_forbids_is_not_asked_and_only_a_first_page_stops_the_site(int page)
    {
        await using var h = await HarnessAsync(Shop(2));
        h.Answer = r => IsRobots(r) ? Html("User-agent: *\nDisallow: /search") : PageOf(r) == page ? Moved(302, $"/search?q=1&page={page}") : Html(Cards(1, 2) + "|next");
        await ReadAllAsync(h);
        Assert.DoesNotContain(Paths(h), p => p.StartsWith("/search"));
        var source = await SourceAsync(h);
        if (page == 1)
            Assert.Equal((StopKind.Forbidden, "robots.txt does not allow /search?q=1&page=1"), (source.BlockedKind, source.BlockedReason));
        else
        {
            Assert.Null(source.BlockedAt);
            Assert.Equal(RunStatus.Ok, Assert.Single(await h.RunsAsync()).Status);
            await using var db = h.Db();
            Assert.Equal(2, await db.ShopItems.CountAsync());
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/ka/")]
    [InlineData("https://domino.com.ge/en")]
    public async Task A_list_sent_to_the_home_page_on_two_days_is_closed_without_an_error(string home)
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b"));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(301, home) : PathOf(r) == "/b" ? Html(Cards(1, 2)) : Html("<html>home</html>");
        await ReadAllAsync(h);

        // One day of it can be a site in maintenance: read as empty, and asked again.
        var list = await ListAsync(h, "a");
        Assert.Equal((null, null), (list.ClosedOn, list.MovedTo));
        Assert.NotNull(list.MovedAt);
        Assert.All(await h.RunsAsync(), r => Assert.Equal(RunStatus.Ok, r.Status));
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Contains("/a?page=1", Paths(h));
        Assert.Equal(new DateOnly(2026, 12, 3), (await ListAsync(h, "a")).ClosedOn);
        Assert.All(await h.RunsAsync(), r => Assert.Equal(RunStatus.Ok, r.Status));
        Assert.Null((await SourceAsync(h)).Trouble);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(["/b?page=1"], Paths(h));
    }

    [Fact]
    public async Task A_list_sent_home_for_one_day_and_read_again_the_next_is_not_closed_by_a_later_day_sent_home()
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b"));
        Func<SentRequest, HttpResponseMessage> home = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(301, "/") : PathOf(r) == "/" ? Html("<html>home</html>") : Html(Cards(1, 2));
        h.Answer = home;
        await ReadAllAsync(h);
        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : Html(PathOf(r) == "/a" ? Cards(3, 2) : Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal((null, null, null), (await ListAsync(h, "a")) is var back ? (back.MovedTo, back.MovedAt, back.ClosedOn) : default);
        NextDay(h);
        h.Answer = home;
        await ReadAllAsync(h);
        Assert.Null((await ListAsync(h, "a")).ClosedOn);
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Contains("/a?page=1", Paths(h)); // closed only now, on the second day in a row
        Assert.Equal(new DateOnly(2026, 12, 5), (await ListAsync(h, "a")).ClosedOn);
    }

    [Fact]
    public async Task A_list_sent_to_another_list_is_closed_and_its_goods_keep_their_prices()
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b"));
        h.Answer = r => IsRobots(r) ? Status(404) : Html(PathOf(r) == "/a" ? Cards(1, 2) : Cards(3, 2));
        await ReadAllAsync(h);
        long prices;
        await using (var db = h.Db())
            prices = await db.ShopPrices.LongCountAsync();

        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/a" ? Moved(301, "/b") : Html(Cards(3, 2));
        await ReadAllAsync(h);
        Assert.Null((await ListAsync(h, "a")).ClosedOn); // the first day of it: read as empty
        NextDay(h);
        await ReadAllAsync(h);
        Assert.Equal(new DateOnly(2026, 12, 4), (await ListAsync(h, "a")).ClosedOn);
        await using (var db = h.Db())
            Assert.Equal(prices, await db.ShopPrices.LongCountAsync());
        Assert.Equal(["/a?page=1", "/b", "/b?page=1"], Paths(h)); // the other list is read as itself
        Assert.Equal("", await GoneAsync(h));
    }

    /// <summary>A later page that goes to the home page is the end of nothing that we know: it proves nothing, and the list stays.</summary>
    [Fact]
    public async Task A_later_page_sent_home_proves_nothing_and_closes_nothing()
    {
        await using var h = await HarnessAsync(Shop(3));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) == "/" ? Html("<html>home with goods</html>") : PageOf(r) == 2 ? Moved(301, "/") : Html(Cards(1, 2) + "|next");
        await ReadAllAsync(h);
        var list = await ListAsync(h, "a");
        Assert.Equal((null, null, (DateTimeOffset?)null), (list.ClosedOn, list.MovedTo, list.ProofBeganAt));
        Assert.Equal(RunStatus.Ok, Assert.Single(await h.RunsAsync()).Status);
    }

    [Theory]
    [InlineData("home")]
    [InlineData("other")]
    [InlineData("leftOut")]
    [InlineData("404")]
    public async Task What_is_gone_is_found_beside_a_list_that_is_out_of_the_round(string third)
    {
        await using var h = await HarnessAsync(Shop(1, "a", "b", "c"));
        h.Answer = r => IsRobots(r) ? Status(404) : Html(PathOf(r) switch { "/a" => "1 5, 2 6", "/b" => "3 7", _ => "4 8" });
        await ReadAllAsync(h);
        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) switch
        {
            "/a" => Html("1 5, 2 6"),
            "/b" => Html("3 7"),
            "/" => Html("<html>home</html>"),
            _ => third switch { "home" => Moved(301, "/"), "404" => Status(404), _ => Moved(301, "https://other.ge/c") },
        };
        await ReadAllAsync(h);
        if (third == "leftOut")
        {
            await using var db = h.Db();
            await db.ShopLists.Where(l => l.Key == "c").ExecuteUpdateAsync(s => s.SetProperty(l => l.ClosedOn, new DateOnly(2026, 12, 3)));
        }

        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) switch
        {
            "/a" => Html("1 5"),
            "/b" => Html("3 7"),
            "/" when third == "home" => Html("<html>home</html>"),
            _ => third switch { "404" => Status(404), "home" => Moved(301, "/"), _ => throw new InvalidOperationException(r.Url) },
        };
        await ReadAllAsync(h);
        // A 404 still holds it back, as before (section 15). So does a list sent home: on its second day it is asked once more, and closed after "a" ended.
        Assert.Equal(third is "404" or "home" ? "" : "2", await GoneAsync(h));
        Assert.Equal(third is "404" or "home" ? 1 : 0, Paths(h).Count(p => p.StartsWith("/c")));
        if (third == "home")
        {
            NextDay(h);
            await ReadAllAsync(h);
            Assert.Equal("2", await GoneAsync(h));
            Assert.DoesNotContain(Paths(h), p => p.StartsWith("/c"));
        }
    }

    [Fact]
    public async Task Four_redirects_in_a_row_are_too_many()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : Moved(301, PathOf(r) + "x");
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/ax", "/axx", "/axxx"], Paths(h));
        Assert.Equal(4, await UsedAsync(h, RunKind.Shop));
        Assert.Contains("Too many redirects.", (await h.RunsAsync())[0].Error);
        await using var db = h.Db();
        Assert.Equal((0, null), (await db.ShopItems.CountAsync(), (await db.ShopLists.SingleAsync()).MovedTo));
    }

    [Fact]
    public async Task A_redirect_to_a_login_page_stops_the_site_as_before()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : Moved(302, "/login?next=/a");
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1"], Paths(h));
        Assert.Equal(StopKind.Refused, (await SourceAsync(h)).BlockedKind);
    }

    /// <summary>The rules page sent to the home page, or elsewhere only for a while, is no new rules: the known count stays, as in 0.9.</summary>
    [Theory]
    [InlineData(302, "/", false)]
    [InlineData(301, "/", false)]
    [InlineData(302, "/ka/terms", false)]
    [InlineData(301, "/ka/terms", true)]
    public async Task Rules_sent_home_or_elsewhere_for_a_while_keep_the_known_count(int status, string to, bool read)
    {
        await using var h = await HarnessAsync(Shop());
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Domino).ExecuteUpdateAsync(s => s.SetProperty(x => x.TermsUrl, Base + "/terms")
                .SetProperty(x => x.TermsReadOn, new DateOnly(2026, 10, 1)).SetProperty(x => x.TermsWords, 1));
        h.Answer = r => IsRobots(r) ? Status(404) : PathOf(r) switch
        {
            "/terms" => Moved(status, to),
            "/a" => Html(Cards(1, 2)),
            _ => Html("<p>Copy paper A4.</p><p>Copier Canon.</p><p>Copying machines.</p>"),
        };
        await ReadAllAsync(h);

        Assert.Equal(["/terms", to], Paths(h).Take(2));
        var source = await SourceAsync(h);
        Assert.Equal(read ? ((StopKind?)StopKind.Forbidden, (int?)2) : (null, 1), (source.BlockedKind, source.TermsWords));
        Assert.Equal(new DateOnly(2026, 12, 2), source.TermsReadOn);
    }

    // ---- robots.txt (4.1, 4.2) ----

    [Fact]
    public async Task A_robots_txt_that_is_a_web_page_waits_for_the_customer_without_an_error()
    {
        await using var h = await HarnessAsync(Shop(2));
        h.Answer = r => IsRobots(r) ? Html("<!DOCTYPE html><html><body>Shop</body></html>") : Html(PageOf(r) == 1 ? "1 5|next" : "2 6");
        await ReadAllAsync(h);

        Assert.Empty(Paths(h));
        var source = await SourceAsync(h);
        Assert.Equal((SiteTrouble.NoRobots, (DateOnly?)new DateOnly(2026, 12, 2), null, (DateTimeOffset?)null), (source.Trouble, source.TroubleSince, source.BlockedAt, source.RobotsFailedAt));
        var run = Assert.Single(await h.RunsAsync());
        Assert.Equal((RunStatus.Ok, StopReason.Blocked), (run.Status, run.StopReason));
        h.Clock.Advance(TimeSpan.FromHours(3));
        await ReadAllAsync(h);
        Assert.Single(h.Sent); // it waits

        // Yes, as POST /sources/{code}/no-robots does it: read as without rules, with the pause of the site.
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Domino).ExecuteUpdateAsync(s => s.SetProperty(x => x.NoRobotsAnswer, NoRobotsAnswer.Yes)
                .SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.RobotsText, (string?)null));
        await ReadAllAsync(h);
        Assert.Equal(["/a?page=1", "/a?page=2"], Paths(h));
        var sent = h.Sent.Skip(1).ToList();
        Assert.All(sent.Zip(sent.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(5)));
        Assert.Equal(NoRobotsAnswer.Yes, (await SourceAsync(h)).NoRobotsAnswer);

        // A real list of rules counts from then on, and the answer is forgotten.
        NextDay(h);
        h.Answer = r => IsRobots(r) ? Html("User-agent: *\nDisallow: /cart") : Html(PageOf(r) == 1 ? "1 5|next" : "2 6");
        await ReadAllAsync(h);
        Assert.Equal((null, null), ((await SourceAsync(h)).NoRobotsAnswer, (await SourceAsync(h)).Trouble));
        Assert.Equal(2, Paths(h).Count);
    }

    [Fact]
    public async Task A_challenge_in_place_of_the_rules_stays_a_refusal()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = _ => Html("<html><div class=\"cf-turnstile\"></div></html>");
        await ReadAllAsync(h);
        var source = await SourceAsync(h);
        Assert.Equal((StopKind.Refused, null), (source.BlockedKind, source.Trouble));
    }

    [Fact]
    public async Task A_robots_txt_that_moved_on_its_site_is_followed_and_obeyed()
    {
        await using var h = await HarnessAsync(Shop(1, "ka/a"));
        h.Answer = r => r.Url == $"{Base}/robots.txt" ? Moved(301, "https://domino.com.ge/robots.txt")
            : IsRobots(r) ? Html("User-agent: *\nDisallow: /ka/") : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Equal(2, h.Sent.Count(IsRobots));
        Assert.Empty(Paths(h));
        Assert.Equal(StopKind.Forbidden, (await SourceAsync(h)).BlockedKind);
    }

    // ---- answers that failed (4.3) ----

    private static string[] Failed(SiteHarness h) =>
        Directory.Exists(Path.Combine(h.RawFolder, SourceCodes.Domino, "failed")) ? [.. Directory.GetFiles(Path.Combine(h.RawFolder, SourceCodes.Domino, "failed")).Select(f => Path.GetFileName(f)).Order()] : [];

    private static string Text(string file)
    {
        using var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
        return new StreamReader(zip).ReadToEnd();
    }

    [Fact]
    public async Task A_page_that_changed_is_kept_without_phones_and_mails_three_at_most_for_seven_days()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : Html("<html><p>Call +995 599 12 34 56 or write to shop.owner@example.ge</p><div class=\"new-card\">Doll 5 ₾</div></html>");
        await ReadAllAsync(h);
        Assert.Equal(SiteTrouble.PageChanged, (await SourceAsync(h)).Trouble);
        var kept = Assert.Single(Failed(h));
        Assert.StartsWith("2026-12-02-12", kept);
        Assert.EndsWith(".html.gz", kept);
        var text = Text(Path.Combine(h.RawFolder, SourceCodes.Domino, "failed", kept));
        Assert.Contains("Doll 5 ₾", text);
        Assert.DoesNotContain("599", text);
        Assert.DoesNotContain("example.ge", text);

        for (var day = 0; day < 3; day++)
        {
            NextDay(h);
            await ReadAllAsync(h);
        }
        Assert.Equal(["2026-12-03", "2026-12-04", "2026-12-05"], Failed(h).Select(f => f[..10])); // the fourth replaced the oldest

        h.Clock.Advance(TimeSpan.FromDays(7.5));
        await ReadAllAsync(h);
        Assert.Equal(["2026-12-13"], Failed(h).Select(f => f[..10])); // older than seven days
    }

    [Fact]
    public async Task A_kept_page_goes_after_seven_days_also_when_the_site_does_not_fail_again()
    {
        await using var h = await HarnessAsync(Shop());
        h.Answer = r => IsRobots(r) ? Status(404) : Html("<html>changed</html>");
        await ReadAllAsync(h);
        Assert.Single(Failed(h));

        NextDay(h);
        h.Answer = r => IsRobots(r) ? Status(404) : Html(Cards(1, 2));
        await ReadAllAsync(h);
        Assert.Single(Failed(h)); // the reader is fixed, the page is still there to compare
        h.Clock.Advance(TimeSpan.FromDays(6.5));
        await ReadAllAsync(h);
        Assert.Empty(Failed(h));
    }

    [Fact]
    public async Task A_board_of_private_ads_keeps_nothing()
    {
        await using var h = await HarnessAsync(new Site(SourceCodes.Domino, new ShopList("a", null, 1)) { Row = new ShopRow { Host = "domino.com.ge", Name = "Domino", System = "html", Lists = [], Condition = ShopRowCondition.Ad } });
        h.Answer = r => IsRobots(r) ? Status(404) : Html("<html>changed</html>");
        await ReadAllAsync(h);
        Assert.Equal(SiteTrouble.PageChanged, (await SourceAsync(h)).Trouble);
        Assert.Empty(Failed(h));
    }

    // ---- the rules themselves, without a site ----

    [Theory]
    [InlineData("/a?page=1", "/a?page=3", "https://www.x.ge/ka/b?page=1", "https://www.x.ge/ka/b?page=3")]
    [InlineData("/a/", "/a/page/2/", "https://x.ge/ka/b/", "https://x.ge/ka/b/page/2/")]
    [InlineData("/a", "/a/page-2", "https://x.ge/b", "https://x.ge/b/page-2")]
    [InlineData("/a?page=1", "/other?page=2", "https://x.ge/b", null)]
    [InlineData("/a", "/ab", "https://x.ge/b", null)]
    public void A_later_page_of_a_moved_list_is_asked_at_its_new_place(string first, string path, string movedTo, string? expected) =>
        Assert.Equal(expected, ShopMoves.Direct(first, path, movedTo));

    [Theory]
    [InlineData("https://x.ge/", true)]
    [InlineData("https://x.ge/ka", true)]
    [InlineData("https://x.ge/ru/", true)]
    [InlineData("https://x.ge/?utm=1", false)]
    [InlineData("https://x.ge/ka/shop", false)]
    public void The_home_page(string address, bool home) => Assert.Equal(home, ShopMoves.IsHome(new Uri(address)));

    [Theory]
    [InlineData("https://x.ge/b", new[] { "/b?page=1" }, true)]
    [InlineData("https://x.ge/b/", new[] { "/b?page=1" }, true)]
    [InlineData("https://x.ge/%E1%83%90", new[] { "/ა?page=1" }, true)]
    [InlineData("https://x.ge/shop", new[] { "/shop?cat=1", "/shop?cat=2" }, false)]
    [InlineData("https://x.ge/shop?cat=2", new[] { "/shop?cat=1", "/shop?cat=2" }, true)]
    [InlineData("https://x.ge/c", new[] { "/b?page=1" }, false)]
    public void Another_list(string address, string[] others, bool other) => Assert.Equal(other, ShopMoves.IsOther(new Uri(address), others));

    [Theory]
    [InlineData("https://www.x.ge", "https://x.ge/a", true)]
    [InlineData("https://x.ge", "https://WWW.X.GE/a", true)]
    [InlineData("https://x.ge", "http://x.ge/a", false)]
    [InlineData("https://x.ge", "https://x.ge:8443/a", false)]
    [InlineData("https://x.ge", "https://shop.x.ge/a", false)]
    public void The_same_site(string site, string target, bool same) => Assert.Equal(same, ShopMoves.OnSameSite(site, new Uri(target)));
}
