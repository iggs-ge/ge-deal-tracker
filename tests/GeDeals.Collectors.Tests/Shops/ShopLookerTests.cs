using System.Net;
using System.Net.Sockets;
using GeDeals.Collectors.Http;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>"Add a shop" (docs/PLAN_MARKET.md, section 3.5).</summary>
public class ShopLookerTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Code = "toyhouse.ge", Site = "https://toyhouse.ge";
    private const string Start = "<html><body class=\"woocommerce\"><a href=\"/terms/\">Terms of use</a><a href=\"https://elsewhere.ge/rules\">Rules</a></body></html>";
    private const string Terms = "<p>Pay in GEL.</p><p>You may use it for personal use only. Robots may not copy it.</p>";
    private static readonly string Goods = SiteHarness.Fixture("sites/corners.ge/store-products.cut.json");

    private static HttpResponseMessage Answer(string body, int status = 200) => new((HttpStatusCode)status) { Content = new StringContent(body) };

    private static HttpResponseMessage Moved(string to) => new(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(to) }, Content = new StringContent("") };

    private static HttpResponseMessage Shop(SentRequest r) => new Uri(r.Url).AbsolutePath switch
    {
        "/robots.txt" => Answer("User-agent: *\nDisallow: /cart"),
        "/" => Answer(Start),
        "/terms/" => Answer(Terms),
        "/wp-json/wc/store/v1/products" => List(r.Url.EndsWith("page=1") ? Goods : "[]"),
        _ => throw new InvalidOperationException(r.Url),
    };

    private static HttpResponseMessage List(string body)
    {
        var answer = Answer(body);
        answer.Headers.Add("X-WP-Total", "140");
        answer.Headers.Add("X-WP-TotalPages", "2");
        return answer;
    }

    private async Task<SiteHarness> HarnessAsync()
    {
        var h = await SiteHarness.CreateAsync(database, shops: []);
        h.Answer = Shop;
        return h;
    }

    private static Task<(string? Code, LookProblem? Problem)> BeginAsync(SiteHarness h, string address) => h.UseAsync<IShopLookService, (string?, LookProblem?)>(s => s.BeginAsync(address, default));

    private static Task<bool> AnswerAsync(SiteHarness h, RulesAnswer answer) => h.UseAsync<IShopLookService, bool>(s => s.AnswerAsync(Code, answer, default));

    private static Task<DeleteProblem?> DeleteAsync(SiteHarness h) => h.UseAsync<IShopLookService, DeleteProblem?>(s => s.DeleteAsync(Code, default));

    private static Task<bool> SaveAsync(SiteHarness h, params string[] sells) => h.UseAsync<IShopLookService, bool>(s => s.SaveAsync(Code, new(sells, ShopCodeKind.Maker, ShopRowCondition.New), default));

    /// <summary>What waits, each time with new services as after a restart of the app.</summary>
    private static async Task<SiteLook> LookAsync(SiteHarness h)
    {
        for (var i = 0; await h.UseAsync<IShopLookService, string?>(s => s.NextAsync(default)) is { } code; i++)
        {
            Assert.True(i < 5, "It never ends.");
            await h.UseAsync<IShopLookService, bool>(async s => { await s.ReadAsync(code, default); return true; });
        }
        return (await SourceAsync(h)).Look!;
    }

    private static async Task<Source> SourceAsync(SiteHarness h)
    {
        await using var db = h.Db();
        return await db.Sources.AsNoTracking().SingleAsync(s => s.Code == Code);
    }

    private static List<string> Asked(SiteHarness h) => [.. h.Sent.Select(r => r.Url)];

    [Theory]
    [InlineData("https://localhost", LookProblem.Address)]
    [InlineData("https://192.168.1.1", LookProblem.Address)]
    [InlineData("https://[::1]/", LookProblem.Address)]
    [InlineData("https://router.lan", LookProblem.Address)]
    [InlineData("http://toyhouse.ge", LookProblem.Address)]
    [InlineData("https://toyhouse.ge:8443", LookProblem.Address)]
    [InlineData("toyhouse", LookProblem.Address)]
    [InlineData("https://www.bigdeal.ge/", LookProblem.Forbidden)]
    [InlineData("https://superstore.ge/x", LookProblem.Refused)]
    [InlineData("https://www.mymarket.ge/", LookProblem.SecondHand)]
    [InlineData("https://zoommer.ge", LookProblem.Known)]
    [InlineData("https://www.ee.ge/en", LookProblem.Known)]
    public async Task What_cannot_be_looked_at_is_refused_at_once_and_without_a_request(string address, LookProblem expected)
    {
        await using var h = await HarnessAsync();
        Assert.Equal((null, expected), await BeginAsync(h, address));
        Assert.Empty(h.Sent);
    }

    [Fact]
    public async Task The_rules_come_first_and_no_goods_before_the_answer()
    {
        await using var h = await HarnessAsync();
        Assert.Equal((Code, null), await BeginAsync(h, "https://toyhouse.ge/some/page?x=1"));
        var look = await LookAsync(h);
        Assert.Equal([$"{Site}/robots.txt", $"{Site}/", $"{Site}/terms/"], Asked(h));
        Assert.Equal((LookStep.Rules, 3, $"{Site}/terms/", "woo"), (look.Step, look.Asked, look.RulesUrl, look.System));
        Assert.Equal([$"{Site}/terms/", "https://elsewhere.ge/rules"], look.Links); // another host is only a link
        Assert.Equal(["You may use it for personal use only", "Robots may not copy it"], look.Sentences);
        Assert.All(h.Sent.Zip(h.Sent.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(5)));

        // It waits, also after a restart, and no lane takes it.
        Assert.False(await SaveAsync(h));
        Assert.Null(await h.UseAsync<IShopReader, string?>(s => s.NextAsync([], default)));
        Assert.True(await AnswerAsync(h, RulesAnswer.NotSure));
        Assert.Equal(LookStep.Rules, (await LookAsync(h)).Step);
        Assert.Equal(3, h.Sent.Count);

        Assert.True(await AnswerAsync(h, RulesAnswer.Read));
        look = await LookAsync(h);
        Assert.Equal((LookStep.Ready, 5, 140, 2, 10), (look.Step, look.Asked, look.Goods!.Value, look.Pages!.Value, look.Preview.Length));
        Assert.Equal(("Yu-Gi-Oh! TCG – Genesis Impact Booster Pack", 15m, 30m, "4012927844151"), look.Preview[0] is var p ? (p.Title, p.Price, p.OldPrice!.Value, p.Code) : default);
        await using (var db = h.Db())
            Assert.Equal(0, await db.ShopItems.CountAsync());

        Assert.True(await SaveAsync(h, "kids"));
        var source = await SourceAsync(h);
        Assert.Equal(("woo", null, $"{Site}/terms/", 3, 140, true), (source.Reader, source.Look, source.TermsUrl, source.TermsWords!.Value, source.SiteGoods!.Value, source.Enabled));
        Assert.Equal(Code, await h.UseAsync<IShopReader, string?>(s => s.NextAsync([], default)));
        await h.UseAsync<IShopReader, int?>(s => s.ReadAsync(Code, new HashSet<long>(), default));
        await using (var db = h.Db())
            Assert.Equal((10, Code), (await db.ShopItems.CountAsync(), await db.ShopItems.Select(i => i.ShopCode).Distinct().SingleAsync()));
        Assert.Equal((null, LookProblem.Known), await BeginAsync(h, "https://www.toyhouse.ge"));

        // With something of it in "My list" it stays.
        await using (var db = h.Db())
        {
            db.Add(new ShopTarget { ProductId = await db.ShopItems.MinAsync(i => i.ProductId), AnyFall = true, CreatedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        Assert.Equal(DeleteProblem.InUse, await DeleteAsync(h));
        await using (var db = h.Db())
            await db.ShopTargets.ExecuteDeleteAsync();
        Assert.Null(await DeleteAsync(h));
        await using (var db = h.Db())
            Assert.Equal((0, 0, false, false), (await db.ShopItems.CountAsync(), await db.ShopProducts.CountAsync(), await db.Shops.AnyAsync(s => s.Code == Code), await db.Sources.AnyAsync(s => s.Code == Code)));
    }

    [Fact]
    public async Task The_seeder_leaves_a_shop_of_the_customer_as_it_is()
    {
        await using var h = await HarnessAsync();
        await BeginAsync(h, Site);
        await LookAsync(h);
        await AnswerAsync(h, RulesAnswer.Read);
        await LookAsync(h);
        await SaveAsync(h);
        await using (var db = h.Db())
            await Core.Data.DatabaseSeeder.EnsureAsync(db, h.Clock);
        Assert.Equal((true, "woo", Site), (await SourceAsync(h)) is var s ? (s.Enabled, s.Reader, s.BaseUrl) : default);
    }

    [Fact]
    public async Task Rules_that_forbid_it_end_it_for_ever()
    {
        await using var h = await HarnessAsync();
        await BeginAsync(h, Site);
        await LookAsync(h);
        Assert.True(await AnswerAsync(h, RulesAnswer.Forbidden));
        Assert.False(await AnswerAsync(h, RulesAnswer.Read));
        h.Clock.Advance(TimeSpan.FromDays(60));
        await BeginAsync(h, Site);
        await LookAsync(h);
        Assert.Equal(3, h.Sent.Count);
        Assert.Equal(DeleteProblem.Kept, await DeleteAsync(h));
    }

    [Fact]
    public async Task The_same_name_with_www_is_followed_once_and_every_request_counts()
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url.StartsWith(Site + "/") && !r.Url.EndsWith("robots.txt") ? Moved(r.Url.Replace(Site, "https://www.toyhouse.ge")) : Shop(r);
        await BeginAsync(h, Site);
        // robots.txt, the start page, robots.txt of the other name, its start page, the rules.
        var look = await LookAsync(h);
        Assert.Equal((LookStep.Rules, 5, "https://www.toyhouse.ge"), (look.Step, look.Asked, (await SourceAsync(h)).BaseUrl));
        Assert.Equal(2, h.Sent.Count(r => r.Url.EndsWith("/robots.txt")));
        await AnswerAsync(h, RulesAnswer.Read);
        look = await LookAsync(h);
        Assert.Equal((LookStep.Failed, 6, 6), (look.Step, look.Asked, h.Sent.Count)); // the second page would be the seventh
        Assert.Contains("6 requests", look.Problem);

        // A new look has the same requests, until a month is over.
        Assert.Equal((Code, null), await BeginAsync(h, "https://www.toyhouse.ge"));
        await LookAsync(h);
        Assert.Equal(6, h.Sent.Count);
        Assert.Equal(DeleteProblem.Kept, await DeleteAsync(h));
        h.Clock.Advance(TimeSpan.FromDays(31));
        await BeginAsync(h, Site);
        Assert.Equal((LookStep.Ready, 3), (await LookAsync(h)) is var again ? (again.Step, again.Asked) : default);
    }

    [Theory]
    [InlineData("https://elsewhere.ge/")]
    [InlineData("http://toyhouse.ge/")]
    [InlineData("https://127.0.0.1/")]
    public async Task Another_host_is_never_followed(string target)
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url == Site + "/" ? Moved(target) : Shop(r);
        await BeginAsync(h, Site);
        Assert.Equal((LookStep.Failed, 2), (await LookAsync(h)) is var look ? (look.Step, look.Asked) : default);
        Assert.Equal([$"{Site}/robots.txt", $"{Site}/"], Asked(h));
    }

    [Fact]
    public async Task An_error_is_not_asked_a_second_time_and_counts()
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url == Site + "/" ? Answer("", 500) : Shop(r);
        await BeginAsync(h, Site);
        Assert.Equal((LookStep.Failed, 2), (await LookAsync(h)) is var look ? (look.Step, look.Asked) : default);
        Assert.Equal(2, h.Sent.Count);
    }

    [Theory]
    [InlineData(403, "")]
    [InlineData(200, "<div class=\"h-captcha\"></div>")]
    public async Task A_site_that_refuses_is_never_asked_again(int status, string body)
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url == Site + "/" ? Answer(body, status) : Shop(r);
        await BeginAsync(h, Site);
        Assert.Equal(LookStep.Refused, (await LookAsync(h)).Step);
        Assert.Equal((false, StopKind.Refused), (await SourceAsync(h)) is var s ? (s.Enabled, s.BlockedKind!.Value) : default);
        Assert.False(await AnswerAsync(h, RulesAnswer.Read));
        h.Clock.Advance(TimeSpan.FromDays(60));
        await BeginAsync(h, Site);
        await LookAsync(h);
        Assert.Equal(2, h.Sent.Count);
        Assert.Equal(DeleteProblem.Kept, await DeleteAsync(h));
    }

    [Fact]
    public async Task What_robots_txt_forbids_is_not_asked()
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url.EndsWith("robots.txt") ? Answer("User-agent: *\nDisallow: /wp-json/") : Shop(r);
        await BeginAsync(h, Site);
        Assert.Equal(LookStep.Refused, (await LookAsync(h)).Step);
        Assert.Equal(2, h.Sent.Count);
    }

    [Fact]
    public async Task A_site_of_no_known_system_is_only_for_a_person()
    {
        await using var h = await HarnessAsync();
        h.Answer = r => r.Url == Site + "/" ? Answer("<html>Hello</html>") : Shop(r);
        await BeginAsync(h, Site);
        Assert.Equal(LookStep.ByHand, (await LookAsync(h)).Step);
        Assert.Equal(2, h.Sent.Count);
    }

    // ---- addresses ----

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2a00:1450:4001:81b::200e", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("2002:c0a8:0101::1", false)]
    public void Only_addresses_of_the_open_network_are_used(string address, bool expected) => Assert.Equal(expected, SafeAddresses.IsPublic(IPAddress.Parse(address)));

    /// <summary>With the client that all sites use. A name with one private address among others is not used either.</summary>
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("8.8.8.8", "192.168.1.1")]
    [InlineData]
    public async Task A_name_that_points_into_the_home_network_gets_no_connection(params string[] addresses)
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var services = new ServiceCollection();
        services.AddGeDealsCollectors();
        services.AddSingleton(new SafeAddresses((_, _) => Task.FromResult(Array.ConvertAll(addresses, IPAddress.Parse))));
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(SiteClient.HttpClientName);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync($"http://toyhouse.ge:{((IPEndPoint)server.LocalEndpoint).Port}/"));
        Assert.IsType<UnsafeAddressException>(error.InnerException);
        Assert.False(server.Pending());
    }

    [Fact]
    public async Task A_saved_shop_whose_name_becomes_private_later_gets_nothing_more()
    {
        await using var h = await HarnessAsync();
        await BeginAsync(h, Site);
        await LookAsync(h);
        await AnswerAsync(h, RulesAnswer.Read);
        await LookAsync(h);
        await SaveAsync(h);
        h.Sent.Clear();
        h.Answer = _ => throw new HttpRequestException("made up", new UnsafeAddressException(Code));
        var run = await h.UseAsync<IShopReader, int?>(s => s.ReadAsync(Code, new HashSet<long>(), default));
        Assert.NotNull(run);
        Assert.Single(h.Sent);
        Assert.Equal(SiteTrouble.NoAnswer, (await SourceAsync(h)).Trouble);
        Assert.Contains("public address", (await h.RunsAsync())[^1].Error);
    }
}
