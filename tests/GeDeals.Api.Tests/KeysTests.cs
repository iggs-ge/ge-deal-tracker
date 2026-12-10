using System.Net;
using System.Text.Json.Nodes;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>The owner's keys: only in the secrets file, never on a copy, never in an answer or a log (docs/PLAN_0.11.md, section 4.6, tests 1 to 3, 6, 7 and 10).</summary>
public class KeysTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    public Task InitializeAsync() => ResetAsync(factory);
    public Task DisposeAsync() => Task.CompletedTask;

    private static Dictionary<string, string> BestBuyKey(string key) => new() { ["ApiKey"] = key };

    // ---- 1: the file ----

    [Fact]
    public async Task A_key_is_written_into_its_part_and_every_other_part_stays()
    {
        var folder = Directory.CreateTempSubdirectory("ge-deals-keys").FullName;
        try
        {
            var path = Path.Combine(folder, "appsettings.Local.json");
            File.WriteAllText(path, ApiFactory.SecretsBefore);
            var keys = new KeyStore(path, false);
            Assert.Null(keys.Get(BestBuy));

            await keys.SetAsync(BestBuy, BestBuyKey("k1"), default);
            var file = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.Equal(["ConnectionStrings", "Telegram", "Keys"], file.Select(p => p.Key));
            Assert.Equal("k1", keys.Get(BestBuy)!["ApiKey"]);
            Assert.Equal([path], Directory.GetFiles(folder)); // replaced, no file beside it is left

            await keys.SetAsync(BestBuy, BestBuyKey("k2"), default);
            file = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.Equal("k2", keys.Get(BestBuy)!["ApiKey"]);
            Assert.Equal("x", (string?)file["ConnectionStrings"]!["Default"]);
            Assert.Equal("t", (string?)file["Telegram"]!["BotToken"]);

            await keys.RemoveAsync(BestBuy, default);
            Assert.Null(keys.Get(BestBuy));
            Assert.Throws<InvalidOperationException>(() => new KeyStore(path, true).SetAsync(BestBuy, BestBuyKey("k3"), default).GetAwaiter().GetResult());
            Assert.Null(new KeyStore(path, true).Get(BestBuy));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---- 2: a copy ----

    [Fact]
    public async Task A_copy_sets_no_key()
    {
        await AnswerRulesAsync(factory, BestBuy);
        var before = Hash(factory.SecretsFile);
        await using var copy = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = "5081" })));
        var response = await copy.CreateClient().PutAsJsonAsync("/api/keys/bestbuy", new KeyInputDto(BestBuyKey("COPY-KEY")), JsonDefaults.Api);
        Assert.Equal("copy", await ConflictAsync(response));
        Assert.Equal(before, Hash(factory.SecretsFile));
        Assert.Empty(factory.Sites.Requests);
    }

    // ---- 3: never shown, never logged ----

    [Fact]
    public async Task No_answer_and_no_log_line_holds_the_key()
    {
        await AnswerRulesAsync(factory, BestBuy);
        factory.Sites.Answer = Answer(HttpStatusCode.Forbidden);
        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("SECRET-123")));
        Assert.Equal(KeyTestOutcome.Refused, tested.Outcome);
        Assert.Equal("HTTP 403", tested.Key.LastError);
        Assert.Single(factory.Calls());

        var client = factory.CreateClient();
        foreach (var path in new[] { "/api/keys", "/api/sources?market=US", "/api/sources", "/api/markets" })
            Assert.DoesNotContain("SECRET-123", await client.GetStringAsync(path));
        Assert.DoesNotContain(factory.Logs, l => l.Contains("SECRET-123", StringComparison.Ordinal));
        Assert.Contains(factory.Logs, l => l.Contains("bestbuy", StringComparison.Ordinal));
        var source = await SourceAsync(factory, BestBuy);
        Assert.Equal(SiteTrouble.KeyRefused, source.Trouble);
        Assert.DoesNotContain("SECRET-123", source.BlockedReason + source.KeyError);
    }

    [Fact]
    public async Task A_forbidden_address_stops_without_the_key_in_its_reason()
    {
        await AnswerRulesAsync(factory, BestBuy);
        factory.Sites.Answer = Answer(HttpStatusCode.OK, robots: "User-agent: *\nDisallow: /v1/\n");
        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("SECRET-123")));
        Assert.Equal(KeyTestOutcome.NotTried, tested.Outcome);
        Assert.Empty(factory.Calls());
        var source = await SourceAsync(factory, BestBuy);
        Assert.DoesNotContain("apiKey=", source.BlockedReason ?? "");
        Assert.DoesNotContain("SECRET-123", (source.BlockedReason ?? "") + tested.Message);
        Assert.DoesNotContain(factory.Logs, l => l.Contains("SECRET-123", StringComparison.Ordinal));
    }

    // ---- 6: the key test ----

    [Fact]
    public async Task Saving_a_key_makes_one_counted_call_and_leaves_the_source_off()
    {
        await AnswerRulesAsync(factory, BestBuy);
        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-works")));
        Assert.Equal(KeyTestOutcome.Works, tested.Outcome);
        Assert.True(tested.Key.Set);
        Assert.NotNull(tested.Key.WorkedAt);
        var call = Assert.Single(factory.Calls());
        Assert.Contains("/v1/products(search=lego)", call);
        await using (var db = factory.Db())
            Assert.Equal(1, db.SourceUsage.Where(u => u.SourceCode == BestBuy && u.Kind == RunKind.Api).Sum(u => u.Pages));
        Assert.False((await SourceAsync(factory, BestBuy)).Enabled);

        await SearchAsync(factory);
        Assert.False(await NextAsync(factory));
        Assert.Single(factory.Calls());
    }

    [Fact]
    public async Task Without_the_rules_answered_no_key_is_saved()
    {
        var before = Hash(factory.SecretsFile);
        Assert.Equal("rulesFirst", await ConflictAsync(await factory.SendAsync(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k")))));
        Assert.Empty(factory.Sites.Requests);
        Assert.Equal(before, Hash(factory.SecretsFile));
    }

    [Fact]
    public async Task eBay_takes_a_key_only_after_its_approval()
    {
        await AnswerRulesAsync(factory, Ebay, ApprovalState.Waiting);
        var before = Hash(factory.SecretsFile);
        var key = new KeyInputDto(new Dictionary<string, string> { ["AppId"] = "app-approved", ["CertId"] = "cert-approved" });
        Assert.Equal("approvalFirst", await ConflictAsync(await factory.SendAsync(HttpMethod.Put, "/keys/ebay-us", key)));
        Assert.Empty(factory.Sites.Requests);
        Assert.Equal(before, Hash(factory.SecretsFile));

        await AnswerRulesAsync(factory, Ebay, ApprovalState.Approved);
        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/ebay-us", key);
        Assert.Equal(KeyTestOutcome.Works, tested.Outcome);
        Assert.Equal(1, factory.Tokens());
        Assert.Contains("/buy/browse/v1/item_summary/search?q=lego&limit=1", Assert.Single(factory.Calls()));
    }

    [Fact]
    public async Task A_key_is_asked_for_in_its_own_fields()
    {
        await AnswerRulesAsync(factory, Ebay);
        Assert.Equal(["CertId"], await factory.RefusedAsync(HttpMethod.Put, "/keys/ebay-us", new KeyInputDto(new Dictionary<string, string> { ["AppId"] = "a" })));
        Assert.Equal(["ApiKey"], await factory.RefusedAsync(HttpMethod.Put, "/keys/ebay-us",
            new KeyInputDto(new Dictionary<string, string> { ["AppId"] = "a", ["CertId"] = "c", ["ApiKey"] = "x" })));
        await AnswerRulesAsync(factory, BestBuy);
        Assert.Equal(["ApiKey"], await factory.RefusedAsync(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("with space"))));
        Assert.Empty(factory.Sites.Requests);
    }

    // ---- 7: a new key after a stop ----

    [Fact]
    public async Task A_new_key_clears_only_a_stop_because_of_the_key()
    {
        await AnswerRulesAsync(factory, BestBuy);
        factory.Sites.Answer = Answer(HttpStatusCode.Forbidden);
        await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-old")));
        Assert.Equal(SiteTrouble.KeyRefused, (await SourceAsync(factory, BestBuy)).Trouble);

        factory.Sites.Answer = Answer(HttpStatusCode.OK);
        factory.Sites.Requests.Clear();
        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-new")));
        Assert.Equal(KeyTestOutcome.Works, tested.Outcome);
        var source = await SourceAsync(factory, BestBuy);
        Assert.Equal((null, null, null), (source.BlockedAt, source.BlockedReason, source.Trouble));
        Assert.Single(factory.Calls());

        await using (var db = factory.Db())
            await db.Sources.Where(s => s.Code == BestBuy).ExecuteUpdateAsync(x => x.SetProperty(s => s.BlockedAt, factory.Clock.GetUtcNow())
                .SetProperty(s => s.BlockedReason, "HTTP 429").SetProperty(s => s.BlockedKind, StopKind.Refused).SetProperty(s => s.Trouble, SiteTrouble.Stopped));
        factory.Sites.Requests.Clear();
        Assert.Equal("stopped", await ConflictAsync(await factory.SendAsync(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-third")))));
        Assert.Equal("stopped", await ConflictAsync(await factory.SendAsync(HttpMethod.Post, "/keys/bestbuy/test")));
        Assert.Empty(factory.Sites.Requests);
        Assert.NotNull((await SourceAsync(factory, BestBuy)).BlockedAt);
    }

    // ---- docs/PLAN_0.11.md, section 6.6, test 9: a robots.txt closed to programs without a key ----

    [Fact]
    public async Task A_robots_txt_closed_to_programs_without_a_key_is_asked_about_and_stops_nothing()
    {
        await AnswerRulesAsync(factory, BestBuy);
        var open = Answer(HttpStatusCode.OK);
        factory.Sites.Answer = url => url.EndsWith("/robots.txt", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"errorCode":403,"errorMessage":"made-up"}""", System.Text.Encoding.UTF8, "application/json") }
            : open(url);

        var tested = await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-robots")));
        Assert.Equal((KeyTestOutcome.NotTried, true, KeyWait.Robots), (tested.Outcome, tested.Key.Set, tested.Key.Waits));
        var source = await SourceAsync(factory, BestBuy);
        Assert.Equal((SiteTrouble.NoRobots, (DateTimeOffset?)null, (string?)null), (source.Trouble, source.BlockedAt, source.BlockedReason));
        Assert.Empty(factory.Calls());
        var robots = Assert.Single(factory.Sites.Requests);
        Assert.Equal("https://api.bestbuy.com/robots.txt", robots); // never with the key
        await using (var db = factory.Db())
            Assert.Equal(0, db.SourceUsage.Where(u => u.SourceCode == BestBuy && u.Kind == RunKind.Api).Sum(u => u.Pages));

        // [Try the key] before the answer: not tried, nothing sent.
        var waiting = await factory.SendAsync<KeyTestDto>(HttpMethod.Post, "/keys/bestbuy/test", new { });
        Assert.Equal(KeyTestOutcome.NotTried, waiting.Outcome);
        Assert.Contains("robots.txt first", waiting.Message);
        Assert.Single(factory.Sites.Requests);

        // "Yes, read it": the next try goes out, with robots.txt asked again without the key.
        await factory.SendAsync<SourceDto>(HttpMethod.Post, "/sources/bestbuy/no-robots", new NoRobotsDto(true));
        var works = await factory.SendAsync<KeyTestDto>(HttpMethod.Post, "/keys/bestbuy/test", new { });
        Assert.Equal(KeyTestOutcome.Works, works.Outcome);
        Assert.Single(factory.Calls());
        Assert.All(factory.Sites.Requests.Where(u => u.EndsWith("/robots.txt", StringComparison.Ordinal)), u => Assert.DoesNotContain("apiKey", u));
        source = await SourceAsync(factory, BestBuy);
        Assert.Equal((null, null, "", false), (source.Trouble, source.BlockedReason, source.RobotsText, source.Enabled));
    }

    [Fact]
    public async Task Removing_a_key_switches_the_source_off()
    {
        await ReadyAsync(factory, BestBuy, "k-gone");
        Assert.Equal(HttpStatusCode.NoContent, (await factory.SendAsync(HttpMethod.Delete, "/keys/bestbuy")).StatusCode);
        Assert.False(factory.Keys().IsSet(BestBuy));
        Assert.False((await SourceAsync(factory, BestBuy)).Enabled);
        Assert.Equal("noKey", await ConflictAsync(await factory.SendAsync(HttpMethod.Post, "/keys/bestbuy/test")));
    }

    // ---- 10: the real secrets file ----

    [Fact]
    public async Task The_real_secrets_file_is_never_written()
    {
        Assert.NotEqual(Path.GetFullPath(ProjectPaths.SecretsFile), Path.GetFullPath(factory.Keys().Path));
        var real = File.Exists(ProjectPaths.SecretsFile) ? Hash(ProjectPaths.SecretsFile) : null;
        await AnswerRulesAsync(factory, BestBuy);
        await factory.SendAsync<KeyTestDto>(HttpMethod.Put, "/keys/bestbuy", new KeyInputDto(BestBuyKey("k-real")));
        await factory.SendAsync<KeyTestDto>(HttpMethod.Post, "/keys/bestbuy/test", new { });
        Assert.Equal(HttpStatusCode.NoContent, (await factory.SendAsync(HttpMethod.Delete, "/keys/bestbuy")).StatusCode);
        Assert.Equal(real, File.Exists(ProjectPaths.SecretsFile) ? Hash(ProjectPaths.SecretsFile) : null);
        var folder = Path.GetDirectoryName(ProjectPaths.SecretsFile)!;
        Assert.Empty(Directory.Exists(folder) ? Directory.GetFiles(folder, "*.tmp") : []);
    }
}
