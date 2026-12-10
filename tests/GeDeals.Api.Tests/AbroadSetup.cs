using System.Net;
using System.Text.Json;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>The sources abroad as a test wants them (docs/PLAN_0.11.md, section 4.6). The made-up APIs answer with the saved answers.</summary>
internal static class AbroadSetup
{
    public const string Ebay = "ebay-us", BestBuy = "bestbuy";

    public static KeyStore Keys(this ApiFactory factory) => factory.Services.GetRequiredService<KeyStore>();

    /// <summary>As seeded: both off, nothing answered, no key, no search, no call; the markets as given.</summary>
    public static async Task ResetAsync(ApiFactory factory, params string[] markets)
    {
        File.WriteAllText(factory.SecretsFile, ApiFactory.SecretsBefore);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate abroad_offers, abroad_searches, source_usage, collection_runs restart identity cascade");
        var codes = AbroadCatalog.Sources.Select(s => s.Code).ToList();
        await db.Sources.Where(s => codes.Contains(s.Code)).ExecuteUpdateAsync(x => x
            .SetProperty(s => s.Enabled, false).SetProperty(s => s.BlockedAt, (DateTimeOffset?)null).SetProperty(s => s.BlockedReason, (string?)null)
            .SetProperty(s => s.BlockedKind, (StopKind?)null).SetProperty(s => s.RetryAfter, (DateTimeOffset?)null)
            .SetProperty(s => s.Trouble, (SiteTrouble?)null).SetProperty(s => s.TroubleSince, (DateOnly?)null)
            .SetProperty(s => s.RulesAnswer, (RulesAnswer?)null).SetProperty(s => s.RulesAnsweredOn, (DateOnly?)null)
            .SetProperty(s => s.NoRobotsAnswer, (NoRobotsAnswer?)null).SetProperty(s => s.RobotsText, (string?)null).SetProperty(s => s.RobotsReadAt, (DateTimeOffset?)null)
            .SetProperty(s => s.KeyWorkedAt, (DateTimeOffset?)null).SetProperty(s => s.KeyError, (string?)null));
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Markets = markets.Length == 0 ? [MarketCodes.Georgia, MarketCodes.Usa] : markets, Approvals = new Dictionary<string, SourceApproval>() };
        await db.SaveChangesAsync();
        factory.Sites.Requests.Clear();
        factory.Sites.Sent.Clear();
        factory.Sites.Answer = Answer(HttpStatusCode.OK);
    }

    /// <summary>robots.txt: none. The token and the searches: the saved answers. <paramref name="api"/>: the status of the searches.</summary>
    public static Func<string, HttpResponseMessage> Answer(HttpStatusCode api, string? robots = null) => url =>
        url.EndsWith("/robots.txt", StringComparison.Ordinal)
            ? robots is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : FakeSites.Ok(robots)
            : url.Contains(EbayTokenPath, StringComparison.Ordinal) ? FakeSites.Ok(FakeSites.Fixture("ebay-us-token.json"))
            : api != HttpStatusCode.OK ? new HttpResponseMessage(api) { Content = new StringContent("""{"errorCode":403,"errorMessage":"made-up"}""") }
            : url.Contains("api.ebay.com", StringComparison.Ordinal) ? FakeSites.Ok(FakeSites.Fixture("ebay-us-search.json"))
            : url.Contains("api.bestbuy.com", StringComparison.Ordinal) ? FakeSites.Ok(FakeSites.Fixture("bestbuy-products.json"))
            : throw new InvalidOperationException("Unexpected request to " + url.Split('?')[0]);

    public const string EbayTokenPath = "/identity/v1/oauth2/token";

    /// <summary>The calls of the day: searches and key tests, not robots.txt and not tokens.</summary>
    public static List<string> Calls(this ApiFactory factory) =>
        [.. factory.Sites.Requests.Where(u => !u.EndsWith("/robots.txt", StringComparison.Ordinal) && !u.Contains(EbayTokenPath, StringComparison.Ordinal))];

    public static int Tokens(this ApiFactory factory) => factory.Sites.Requests.Count(u => u.Contains(EbayTokenPath, StringComparison.Ordinal));

    /// <summary>Rules answered "They allow it", and eBay approved on a day.</summary>
    public static async Task AnswerRulesAsync(ApiFactory factory, string code, ApprovalState? ebay = ApprovalState.Approved)
    {
        await using var db = factory.Db();
        await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(x => x.SetProperty(s => s.RulesAnswer, RulesAnswer.Read).SetProperty(s => s.RulesAnsweredOn, new DateOnly(2026, 12, 1)));
        if (ebay is { } state)
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with
            {
                Approvals = new Dictionary<string, SourceApproval>(settings.Data.Approvals)
                {
                    [Ebay] = new(state, state == ApprovalState.Approved ? new DateOnly(2026, 12, 20) : null),
                },
            };
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Everything that reading needs: rules, approval, key, switched on.</summary>
    public static async Task ReadyAsync(ApiFactory factory, string code, string key)
    {
        await AnswerRulesAsync(factory, code);
        await factory.Keys().SetAsync(code, code == Ebay ? new Dictionary<string, string> { ["AppId"] = key, ["CertId"] = key + "-cert" } : new() { ["ApiKey"] = key }, default);
        await using var db = factory.Db();
        await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true));
    }

    public static async Task<AbroadSearch> SearchAsync(ApiFactory factory, string words = "lego dragon")
    {
        var search = new AbroadSearch { Market = MarketCodes.Usa, Words = words, MadeBy = SearchMadeBy.Words, CreatedAt = factory.Clock.GetUtcNow() };
        await factory.SaveAsync(search);
        return search;
    }

    /// <summary>One turn of the lane of the sources abroad.</summary>
    public static async Task<bool> NextAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAbroadReader>().NextAsync(default);
    }

    public static async Task<Source> SourceAsync(ApiFactory factory, string code)
    {
        await using var db = factory.Db();
        return await db.Sources.AsNoTracking().SingleAsync(s => s.Code == code);
    }

    /// <summary>The code of a 409.</summary>
    public static async Task<string?> ConflictAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"{(int)response.StatusCode} {text}");
        using var json = JsonDocument.Parse(text);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static string Hash(string path) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
}
