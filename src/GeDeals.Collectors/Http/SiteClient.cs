using System.Net;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Http;

/// <summary>The site refused us. The source stays stopped until the user resumes it.</summary>
internal sealed class SiteBlockedException(string reason) : Exception(reason);

/// <summary>The user switched the source off.</summary>
internal sealed class SourceOffException() : Exception("The source is switched off.");

/// <summary>This kind of reading has no request left on this site today.</summary>
/// <param name="pageMissing">A page that was already asked for could not be tried again.</param>
internal sealed class DailyLimitException(bool pageMissing) : Exception("The requests of the day are used up.")
{
    public bool PageMissing => pageMissing;
}

/// <summary>No usable answer. The message never contains response text.</summary>
internal class SiteErrorException(string message) : Exception(message);

/// <summary>Without the rules of a shop nothing is read there. It says nothing about the page that was wanted.</summary>
internal sealed class RobotsErrorException(string message) : SiteErrorException("robots.txt: " + message);

/// <param name="File">Only for a spreadsheet: its bytes.</param>
internal sealed record SiteAnswer(HttpStatusCode Status, string Body, byte[]? File = null)
{
    /// <summary>WooCommerce says in the head how many goods and pages a list has.</summary>
    public int? Goods { get; init; }
    public int? Pages { get; init; }
    /// <summary>The site sends us to another address.</summary>
    public Uri? MovedTo { get; init; }

    /// <summary>The body of a normal answer.</summary>
    public string Page => Status == HttpStatusCode.OK ? Body : throw new SiteErrorException($"HTTP {(int)Status}.");

    /// <summary>The file of a normal answer.</summary>
    public byte[] Spreadsheet => Page is not null && File is not null ? File : throw new FormatException("The answer is no spreadsheet.");
}

/// <summary>
/// The only way to call a site: plain anonymous requests through the limiter.
/// A refusal (401, 403, 429, a challenge or captcha, a login redirect) is never retried and stops the source.
/// </summary>
internal sealed class SiteClient(IHttpClientFactory factory, SiteLimiter limiter, AppDbContext db, TimeProvider clock)
{
    public const string HttpClientName = "sites";

    private const int LongestRobots = 100 * 1024;
    /// <summary>Seconds. A site that wants more between two requests does not want this reading.</summary>
    private const decimal SlowestPause = 600;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);
    /// <summary>So long what a robots.txt said is taken as true.</summary>
    public static readonly TimeSpan RobotsLast = TimeSpan.FromHours(24);

    /// <param name="atOnce">The customer pressed "Run now", see <see cref="DailyPages.Free"/>.</param>
    public async Task<SiteAnswer> SendAsync(
        string sourceCode, RunKind kind, Func<HttpRequestMessage> newRequest, CancellationToken ct, bool atOnce = false)
    {
        if (kind == RunKind.Shop)
            await CheckRobotsAsync(sourceCode, newRequest, ct);
        var moved = false;
        for (var attempt = 1; ; attempt++)
        {
            var now = await CheckUsableAsync(sourceCode, ct);
            var seconds = now.MinSecondsBetweenRequests;
            var (answer, error) = await limiter.RunAsync(sourceCode, seconds, async () =>
            {
                var source = await CheckUsableAsync(sourceCode, ct); // again: the wait can be long
                if (await FreeAsync(source, kind, atOnce, ct) == 0)
                    throw new DailyLimitException(pageMissing: attempt > 1);
                await CountAsync(sourceCode, kind, ct);
                if (source.Look is not null)
                    await CountLookAsync(sourceCode, ct);
                return await SendOnceAsync(sourceCode, newRequest, ct);
            }, ct);
            // Only while the customer looks at a new shop: many have their pages only with or only without "www".
            if (now.Look is not null && !moved && answer?.MovedTo is { } target && IsSameShop(new Uri(now.BaseUrl), target))
            {
                moved = true;
                newRequest = () => SiteValues.GetAsReader(target.AbsoluteUri);
                await MoveAsync(now, target, kind, ct);
                if (kind == RunKind.Shop)
                    await CheckRobotsAsync(sourceCode, newRequest, ct);
                continue;
            }
            if (answer is not null)
                return answer;
            if (attempt == 2 || now.Look is not null)
                throw new SiteErrorException(error!);
            await Task.Delay(RetryDelay, clock, ct);
        }
    }

    private static bool IsSameShop(Uri site, Uri target) => target is { Scheme: "https", IsDefaultPort: true, UserInfo: "" } && RulesPage.SameHost(site.IdnHost, target.IdnHost);

    /// <summary>What robots.txt says is true for one name only.</summary>
    private async Task MoveAsync(Source source, Uri target, RunKind kind, CancellationToken ct)
    {
        if (target.IdnHost == new Uri(source.BaseUrl).IdnHost)
            return;
        var url = "https://" + target.IdnHost;
        await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(s => s.SetProperty(x => x.BaseUrl, url), ct);
        if (kind != RunKind.Robots)
            await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(s => s.SetProperty(x => x.RobotsText, (string?)null), ct);
    }

    /// <summary>Before the request, also for robots.txt, a redirect and an error, and over midnight and a restart.</summary>
    private async Task CountLookAsync(string sourceCode, CancellationToken ct)
    {
        if (await db.Database.ExecuteSqlAsync($"""
            update sources set look = look || jsonb_build_object('asked', (look->>'asked')::int + 1) where code = {sourceCode} and (look->>'asked')::int < {SiteLook.MostRequests}
            """, ct) == 0)
            throw new SiteErrorException($"The {SiteLook.MostRequests} requests of this look are used up.");
    }

    /// <summary>Stops the source until the user resumes it, and ends the run.</summary>
    public async Task BlockAsync(string sourceCode, StopKind kind, string reason, CancellationToken ct)
    {
        DateTimeOffset? now = clock.GetUtcNow();
        var retryAfter = kind == StopKind.RateLimited ? now?.AddDays(1) : null; // only shown, nothing goes on by itself
        await db.Sources.Where(s => s.Code == sourceCode).ExecuteUpdateAsync(
            s => s.SetProperty(x => x.BlockedAt, now).SetProperty(x => x.BlockedReason, reason)
                .SetProperty(x => x.BlockedKind, kind).SetProperty(x => x.RetryAfter, retryAfter), ct);
        throw new SiteBlockedException(reason);
    }

    /// <summary>
    /// What robots.txt forbids is never sent, and one such address stops the source: a person should look at what has changed there.
    /// Without a usable answer nothing is read.
    /// </summary>
    private async Task CheckRobotsAsync(string sourceCode, Func<HttpRequestMessage> newRequest, CancellationToken ct)
    {
        var source = await CheckUsableAsync(sourceCode, ct);
        var robots = await RobotsAsync(source, ct);
        if (robots.CrawlDelay > SlowestPause)
            await BlockAsync(sourceCode, StopKind.Forbidden, $"robots.txt asks for {robots.CrawlDelay:0} seconds between two requests.", ct);
        if (robots.CrawlDelay is { } pause && pause > source.MinSecondsBetweenRequests)
            await db.Sources.Where(s => s.Code == sourceCode).ExecuteUpdateAsync(s => s.SetProperty(x => x.MinSecondsBetweenRequests, pause), ct);
        using var request = newRequest();
        if (!robots.Allows(request.RequestUri!.PathAndQuery))
            await BlockAsync(sourceCode, StopKind.Forbidden, $"robots.txt does not allow {Uri.UnescapeDataString(request.RequestUri.PathAndQuery)}", ct);
    }

    private async Task<Robots> RobotsAsync(Source source, CancellationToken ct)
    {
        if (source.RobotsText is null || !(clock.GetUtcNow() < source.RobotsReadAt + RobotsLast))
            source.RobotsText = await ReadRobotsAsync(source, ct);
        return Robots.Parse(source.RobotsText, SiteValues.ReaderName.Split('/')[0]);
    }

    /// <summary>For an address that came from a page and not from a list that we chose: a forbidden one is no change of the site, and stops nothing.</summary>
    public async Task<bool> AllowsAsync(string sourceCode, string pathAndQuery, CancellationToken ct) =>
        (await RobotsAsync(await CheckUsableAsync(sourceCode, ct), ct)).Allows(pathAndQuery);

    private async Task<string> ReadRobotsAsync(Source source, CancellationToken ct)
    {
        DateTimeOffset? now;
        try
        {
            var answer = await SendAsync(source.Code, RunKind.Robots, () => SiteValues.GetAsReader(source.BaseUrl + "/robots.txt"), ct);
            if (answer.Status == HttpStatusCode.OK && answer.Body.TrimStart().StartsWith('<') && IsChallenge(answer.Body))
                await BlockAsync(source.Code, StopKind.Refused, "robots.txt: challenge page (HTTP 200).", ct);
            var text = answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone ? "" // no rules
                : answer.Page is { Length: <= LongestRobots } page && !page.TrimStart().StartsWith('<') ? page.Replace("\0", "")
                : throw new SiteErrorException("It is no list of rules.");
            now = clock.GetUtcNow();
            await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(
                s => s.SetProperty(x => x.RobotsText, text).SetProperty(x => x.RobotsReadAt, now).SetProperty(x => x.RobotsFailedAt, (DateTimeOffset?)null), ct);
            return text;
        }
        catch (SiteErrorException e)
        {
            now = clock.GetUtcNow();
            await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(s => s.SetProperty(x => x.RobotsFailedAt, now), ct);
            throw new RobotsErrorException(e.Message);
        }
    }

    /// <summary>How many requests of this kind the source may get now.</summary>
    public async Task<int> FreeAsync(Source source, RunKind kind, bool atOnce, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var day = TbilisiTime.DayOf(now);
        var used = await db.SourceUsage.AsNoTracking().Where(u => u.SourceCode == source.Code && u.Day == day)
            .ToDictionaryAsync(u => u.Kind, u => u.Pages, ct);
        return DailyPages.Free(source.Code, source.DailyPageLimit, used, kind, now, atOnce);
    }

    /// <summary>Before the request, so that one without an answer counts too.</summary>
    private Task CountAsync(string sourceCode, RunKind kind, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            insert into source_usage (source_code, day, kind, pages) values ({sourceCode}, {TbilisiTime.Today(clock)}, {kind.ToString()}, 1)
            on conflict (source_code, day, kind) do update set pages = source_usage.pages + 1
            """, ct);

    private async Task<Source> CheckUsableAsync(string sourceCode, CancellationToken ct)
    {
        var source = await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == sourceCode, ct);
        if (source is not { Enabled: true })
            throw new SourceOffException();
        if (source.BlockedAt is not null)
            throw new SiteBlockedException(source.BlockedReason ?? "The source is blocked.");
        return source;
    }

    /// <summary>Returns the answer, or an error that allows one more try.</summary>
    private async Task<(SiteAnswer? Answer, string? Error)> SendOnceAsync(
        string sourceCode, Func<HttpRequestMessage> newRequest, CancellationToken ct)
    {
        try
        {
            using var request = newRequest();
            using var response = await factory.CreateClient(HttpClientName).SendAsync(request, ct);
            var status = (int)response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(ct);

            if (RefusalReason(response, body) is { } reason)
                await BlockAsync(sourceCode, StopKind.Refused, reason, ct);
            var isFile = response.Content.Headers.ContentType?.MediaType == PriceIndex.FileType;
            return status >= 500 ? (null, $"HTTP {status}.")
                : (new SiteAnswer(response.StatusCode, body, isFile ? await response.Content.ReadAsByteArrayAsync(ct) : null) { Goods = Count(response, "X-WP-Total"), Pages = Count(response, "X-WP-TotalPages"),
                    MovedTo = status is >= 300 and < 400 && response.Headers.Location is { } target ? new Uri(request.RequestUri!, target) : null }, null);
        }
        catch (HttpRequestException e) when (e.InnerException is UnsafeAddressException unsafeAddress)
        {
            throw new SiteErrorException(unsafeAddress.Message); // no second try: the name says where it points
        }
        catch (HttpRequestException)
        {
            return (null, "Network error.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (null, "Timeout.");
        }
    }

    private static int? Count(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) && int.TryParse(values.First(), out var count) && count >= 0 ? count : null;

    private static string? RefusalReason(HttpResponseMessage response, string body)
    {
        var status = (int)response.StatusCode;
        if ((response.Headers.TryGetValues("cf-mitigated", out var values) && values.Contains("challenge"))
            || response.Headers.Contains("x-amzn-waf-action") || response.Headers.Contains("sg-captcha"))
            return $"Challenge page (HTTP {status}).";
        // 202: "come back when your browser has done a task".
        if (status is 202 or 401 or 403 or 429)
            return $"HTTP {status}.";
        if (status is >= 300 and < 400 && response.Headers.Location?.ToString() is { } target)
        {
            if (HasAny(target, "//auth.", "//account", "login", "signin"))
                return $"Redirect to a login page (HTTP {status}).";
            if (HasAny(target, "captcha", "challenge"))
                return $"Redirect to a challenge page (HTTP {status}).";
        }
        if (body.Contains("<title>Just a moment", StringComparison.OrdinalIgnoreCase) && !body.Contains("__NEXT_DATA__"))
            return $"Challenge page (HTTP {status}).";
        // A normal page can have a form with a captcha, also the one that says that something is gone.
        return status is not (200 or 404 or 410) && IsChallenge(body) ? $"Challenge page (HTTP {status})." : null;
    }

    /// <summary>Only for an answer that is no page of the site: a normal page can have these words for a form.</summary>
    public static bool IsChallenge(string body) =>
        HasAny(body, "g-recaptcha", "h-captcha", "cf-turnstile", "_Incapsula_Resource", "DDoS-Guard", "Attention Required! | Cloudflare");

    private static bool HasAny(string text, params string[] parts) => Array.Exists(parts, p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
}
