using System.Net;
using System.Text;
using GeDeals.Collectors.Abroad;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Http;

/// <summary>The site refused us. The source stays stopped until the user resumes it.</summary>
internal class SiteBlockedException(string reason) : Exception(reason);

/// <summary>The API of a source abroad refused the owner's key. Stopped until he saves a key or continues (docs/PLAN_0.11.md, section 6.4).</summary>
internal sealed class KeyRefusedException(string reason) : SiteBlockedException(reason);

/// <summary>The user switched the source off, or its market.</summary>
internal sealed class SourceOffException(string message = "The source is switched off.") : Exception(message);

/// <summary>This kind of reading has no request left on this site today.</summary>
/// <param name="pageMissing">A page that was already asked for could not be tried again.</param>
internal sealed class DailyLimitException(bool pageMissing) : Exception("The requests of the day are used up.")
{
    public bool PageMissing => pageMissing;
}

/// <summary>No usable answer. The message never contains response text.</summary>
internal class SiteErrorException(string message) : Exception(message);

/// <summary>Without the rules of a shop nothing is read there. It says nothing about the page that was wanted.</summary>
internal class RobotsErrorException(string message) : SiteErrorException("robots.txt: " + message);

/// <summary>Nothing is read until the customer has answered a question about the site. No error: the site did nothing wrong.</summary>
internal sealed class SiteWaitsException(string message) : Exception(message);

/// <param name="File">Only for a spreadsheet: its bytes.</param>
internal sealed record SiteAnswer(HttpStatusCode Status, string Body, byte[]? File = null)
{
    /// <summary>WooCommerce says in the head how many goods and pages a list has.</summary>
    public int? Goods { get; init; }
    public int? Pages { get; init; }
    /// <summary>The site sends us to another address.</summary>
    public Uri? MovedTo { get; init; }
    /// <summary>The address of this answer, when the site sent us there. Null: the one that was asked.</summary>
    public Uri? ReadAt { get; init; }
    /// <summary>Every redirect on the way said 301 or 308.</summary>
    public bool ForGood { get; init; }
    /// <summary>The site sent us to <see cref="ReadAt"/>, which robots.txt forbids. It was not asked: the body is that of the redirect.</summary>
    public bool NotAllowed { get; init; }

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

    /// <summary>RFC 9309, section 2.5: at least 500 KiB must be read.</summary>
    private const int LongestRobots = 500 * 1024;
    /// <summary>Seconds. A site that wants more between two requests does not want this reading.</summary>
    private const decimal SlowestPause = 600;

    /// <summary>Redirects one after the other. robots.txt may have more (RFC 9309).</summary>
    private const int MostRedirects = 3, MostRobotsRedirects = 5;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);
    /// <summary>So long what a robots.txt said is taken as true.</summary>
    public static readonly TimeSpan RobotsLast = TimeSpan.FromHours(24);

    /// <param name="atOnce">The customer pressed "Run now", see <see cref="DailyPages.Free"/>.</param>
    /// <param name="keyTest">
    /// The one call that tries the owner's key of a source abroad that is still off (docs/PLAN_0.11.md, section 6.4). The only way to send to a source that is off.
    /// </param>
    public async Task<SiteAnswer> SendAsync(
        string sourceCode, RunKind kind, Func<HttpRequestMessage> newRequest, CancellationToken ct, bool atOnce = false, bool keyTest = false)
    {
        if (kind is RunKind.Shop or RunKind.Api or RunKind.ApiToken)
            await CheckRobotsAsync(sourceCode, newRequest, kind, keyTest, ct);
        var moved = false;
        var (hops, forGood) = (0, true);
        Uri? readAt = null;
        for (var attempt = 1; ; attempt++)
        {
            var now = await CheckUsableAsync(sourceCode, ct, kind, keyTest);
            var seconds = now.MinSecondsBetweenRequests;
            var (answer, error) = await limiter.RunAsync(sourceCode, seconds, async () =>
            {
                var source = await CheckUsableAsync(sourceCode, ct, kind, keyTest); // again: the wait can be long
                if (await FreeAsync(source, kind, atOnce, ct) == 0)
                    throw new DailyLimitException(pageMissing: attempt > 1 || hops > 0);
                // Best Buy gives one answer for a wrong key and for a day that is used up: the first call of a day tells them apart (section 6.4).
                var firstOfDay = kind == RunKind.Api && !await db.SourceUsage.AnyAsync(u => u.SourceCode == sourceCode && u.Day == TbilisiTime.Today(clock) && u.Kind == RunKind.Api && u.Pages > 0, ct);
                await CountAsync(sourceCode, kind, ct);
                if (source.Look is not null)
                    await CountLookAsync(sourceCode, ct);
                return await SendOnceAsync(sourceCode, newRequest, (response, body) => Refusal(source, kind, response, body, keyTest, firstOfDay), ct);
            }, ct);
            if (kind == RunKind.Api && answer?.Status == HttpStatusCode.OK)
            {
                DateTimeOffset? worked = clock.GetUtcNow();
                await db.Sources.Where(s => s.Code == sourceCode).ExecuteUpdateAsync(s => s.SetProperty(x => x.KeyWorkedAt, worked).SetProperty(x => x.KeyError, (string?)null), ct);
            }
            // Only while the customer looks at a new shop: many have their pages only with or only without "www".
            if (now.Look is not null && !moved && answer?.MovedTo is { } target && IsSameShop(new Uri(now.BaseUrl), target))
            {
                moved = true;
                newRequest = () => SiteValues.GetAsReader(target.AbsoluteUri);
                await MoveAsync(now, target, kind, ct);
                if (kind == RunKind.Shop)
                    await CheckRobotsAsync(sourceCode, newRequest, kind, false, ct);
                continue;
            }
            // A shop that moved a page, or its rules, on its own site: the new address is asked as any other, robots.txt first (docs/PLAN_0.10.md, section 4.1).
            if (now.Look is null && kind is RunKind.Shop or RunKind.Robots && answer?.MovedTo is { } next && ShopMoves.OnSameSite(now.BaseUrl, next))
            {
                if (++hops > (kind == RunKind.Robots ? MostRobotsRedirects : MostRedirects))
                    throw new SiteErrorException("Too many redirects.");
                forGood &= answer.Status is HttpStatusCode.MovedPermanently or HttpStatusCode.PermanentRedirect;
                readAt = next;
                // Not asked. Whether that stops the site is for the reader to say: a product page sent there is no change of the site.
                if (kind == RunKind.Shop && !await AllowsAsync(sourceCode, next.PathAndQuery, ct))
                    return answer with { ReadAt = next, ForGood = forGood, NotAllowed = true };
                newRequest = () => SiteValues.GetAsReader(next.AbsoluteUri);
                attempt = 0;
                continue;
            }
            if (answer is not null)
                return readAt is null ? answer : answer with { ReadAt = readAt, ForGood = forGood };
            if (attempt == 2 || now.Look is not null || keyTest) // the key test is exactly one call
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

    /// <summary>The API refused the owner's key: stopped as any refusal, with the trouble KeyRefused and the API's own word, until he saves a key or continues.</summary>
    private async Task RefuseKeyAsync(string sourceCode, string error, string reason, CancellationToken ct)
    {
        DateTimeOffset? now = clock.GetUtcNow();
        DateOnly? today = TbilisiTime.DayOf(now.Value);
        await db.Sources.Where(s => s.Code == sourceCode).ExecuteUpdateAsync(
            s => s.SetProperty(x => x.BlockedAt, now).SetProperty(x => x.BlockedReason, reason).SetProperty(x => x.BlockedKind, StopKind.Refused)
                .SetProperty(x => x.RetryAfter, (DateTimeOffset?)null).SetProperty(x => x.Trouble, SiteTrouble.KeyRefused).SetProperty(x => x.TroubleSince, today)
                .SetProperty(x => x.KeyError, error), ct);
        throw new KeyRefusedException(reason);
    }

    /// <summary>
    /// What robots.txt forbids is never sent, and one such address stops the source: a person should look at what has changed there.
    /// Without a usable answer nothing is read.
    /// </summary>
    private async Task CheckRobotsAsync(string sourceCode, Func<HttpRequestMessage> newRequest, RunKind kind, bool keyTest, CancellationToken ct)
    {
        var source = await CheckUsableAsync(sourceCode, ct, kind, keyTest);
        var robots = await RobotsAsync(source, ct, keyTest);
        if (robots.CrawlDelay > SlowestPause)
            await BlockAsync(sourceCode, StopKind.Forbidden, $"robots.txt asks for {robots.CrawlDelay:0} seconds between two requests.", ct);
        if (robots.CrawlDelay is { } pause && pause > source.MinSecondsBetweenRequests)
            await db.Sources.Where(s => s.Code == sourceCode).ExecuteUpdateAsync(s => s.SetProperty(x => x.MinSecondsBetweenRequests, pause), ct);
        using var request = newRequest();
        // An API address can carry the key in its query: only the path is checked and ever written down (section 6.4).
        var path = kind is RunKind.Api or RunKind.ApiToken ? request.RequestUri!.AbsolutePath : request.RequestUri!.PathAndQuery;
        if (!robots.Allows(path))
            await BlockAsync(sourceCode, StopKind.Forbidden, $"robots.txt does not allow {Uri.UnescapeDataString(path)}", ct);
    }

    private async Task<Robots> RobotsAsync(Source source, CancellationToken ct, bool keyTest = false)
    {
        if (source.RobotsText is null || !(clock.GetUtcNow() < source.RobotsReadAt + RobotsLast))
            source.RobotsText = await ReadRobotsAsync(source, ct, keyTest);
        return Robots.Parse(source.RobotsText, SiteValues.ReaderName.Split('/')[0]);
    }

    /// <summary>For an address that came from a page and not from a list that we chose: a forbidden one is no change of the site, and stops nothing.</summary>
    public async Task<bool> AllowsAsync(string sourceCode, string pathAndQuery, CancellationToken ct) =>
        (await RobotsAsync(await CheckUsableAsync(sourceCode, ct), ct)).Allows(pathAndQuery);

    private async Task<string> ReadRobotsAsync(Source source, CancellationToken ct, bool keyTest)
    {
        DateTimeOffset? now;
        try
        {
            // Never with a key: no header, no query (docs/PLAN_0.11.md, section 6.4).
            var answer = await SendAsync(source.Code, RunKind.Robots, () => SiteValues.GetAsReader(source.BaseUrl + "/robots.txt"), ct, keyTest: keyTest);
            var page = answer.Status == HttpStatusCode.OK && answer.Body.TrimStart().StartsWith('<');
            if (page && IsChallenge(answer.Body))
                await BlockAsync(source.Code, StopKind.Refused, "robots.txt: challenge page (HTTP 200).", ct);
            // An API host that gives its robots.txt only to programs with a key: no refusal, and as with no robots file the owner decides.
            var closed = AbroadCatalog.Find(source.Code) is not null && answer.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
            // A page of the shop in place of the rules: the customer decides (docs/PLAN_0.10.md, section 4.2).
            if ((page || closed) && source.Look is null && source.NoRobotsAnswer != NoRobotsAnswer.Yes)
                await WaitForRobotsAnswerAsync(source.Code, ct, closed ? $"{new Uri(source.BaseUrl).Host} gives its robots.txt only to programs with a key (it answered {(int)answer.Status})." : null);
            page |= closed;
            var text = answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone || (page && source.Look is null) ? "" // no rules
                : answer.Page is { Length: <= LongestRobots } rules && !rules.TrimStart().StartsWith('<') ? rules.Replace("\0", "")
                : throw new SiteErrorException("It is no list of rules.");
            now = clock.GetUtcNow();
            await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(
                s => s.SetProperty(x => x.RobotsText, text).SetProperty(x => x.RobotsReadAt, now).SetProperty(x => x.RobotsFailedAt, (DateTimeOffset?)null), ct);
            if (!page) // its rules count from now on, and the answer about the page is forgotten
                await db.Sources.Where(s => s.Code == source.Code && s.NoRobotsAnswer != null).ExecuteUpdateAsync(s => s.SetProperty(x => x.NoRobotsAnswer, (NoRobotsAnswer?)null), ct);
            return text;
        }
        catch (SiteErrorException e)
        {
            now = clock.GetUtcNow();
            await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(s => s.SetProperty(x => x.RobotsFailedAt, now), ct);
            throw new RobotsErrorException(e.Message);
        }
    }

    /// <summary>Nothing is read until the customer has answered. No error: the run ends, and the plan leaves the site out.</summary>
    private async Task WaitForRobotsAnswerAsync(string sourceCode, CancellationToken ct, string? why = null)
    {
        DateOnly? today = TbilisiTime.Today(clock);
        await db.Sources.Where(s => s.Code == sourceCode && s.Trouble != SiteTrouble.NoRobots)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.NoRobots).SetProperty(x => x.TroubleSince, today).SetProperty(x => x.NoRobotsAnswer, (NoRobotsAnswer?)null), ct);
        throw new SiteWaitsException((why ?? "robots.txt is a page of the shop.") + " Nothing is read until you say if it may be read without one.");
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

    /// <summary>
    /// Off, its market off, or stopped: nothing is sent. A source abroad also needs the owner's answer about its rules and, where it asks for one, his word that
    /// it approved him. The key test passes a source that is off, never one of these (docs/PLAN_0.11.md, sections 4.2 and 6.4).
    /// </summary>
    private async Task<Source> CheckUsableAsync(string sourceCode, CancellationToken ct, RunKind kind = RunKind.Shop, bool keyTest = false)
    {
        var source = await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == sourceCode, ct);
        if (source is null)
            throw new SourceOffException();
        // A US shop has its own name, limits and gate: this way never sends to it (docs/PLAN_0.14.md, section 5.4.2).
        if (source.Reader == UsShops.Reader)
            throw new SourceOffException("A US shop is asked only by the US lane.");
        var abroad = AbroadCatalog.Find(sourceCode);
        if (!source.Enabled && !(keyTest && abroad is not null))
            throw new SourceOffException();
        var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
        if (!AbroadCatalog.MarketOn(source, settings))
            throw new SourceOffException($"Its market ({AbroadCatalog.Market(source.Market)?.Name ?? source.Market}) is switched off.");
        if (source.BlockedAt is not null)
            throw new SiteBlockedException(source.BlockedReason ?? "The source is blocked.");
        if (abroad is not null)
        {
            if (source.RulesAnswer != RulesAnswer.Read)
                throw new SourceOffException("Read its rules first.");
            if (!AbroadCatalog.Approved(sourceCode, settings))
                throw new SourceOffException($"Needs {abroad.Name}'s approval first.");
            if (source.WaitsForRobots && kind != RunKind.Robots)
                throw new SiteWaitsException($"{new Uri(source.BaseUrl).Host} gives its robots.txt only to programs with a key. Nothing is read until you say if it may be read without one.");
        }
        return source;
    }

    /// <summary>Why this answer stops the source, if it does. A source abroad has its own words for a refused key (docs/PLAN_0.11.md, section 6.4).</summary>
    private static ApiRefusal? Refusal(Source source, RunKind kind, HttpResponseMessage response, string body, bool keyTest, bool firstOfDay) =>
        AbroadCatalog.Find(source.Code) is { } abroad ? ApiRefusals.Of(abroad, kind, response, body, keyTest, firstOfDay)
            : RefusalReason(response, body) is { } reason ? new ApiRefusal(StopKind.Refused, reason) : null;

    /// <summary>Returns the answer, or an error that allows one more try.</summary>
    private async Task<(SiteAnswer? Answer, string? Error)> SendOnceAsync(
        string sourceCode, Func<HttpRequestMessage> newRequest, Func<HttpResponseMessage, string, ApiRefusal?> refusal, CancellationToken ct)
    {
        try
        {
            using var request = newRequest();
            using var response = await factory.CreateClient(HttpClientName).SendAsync(request, ct);
            var status = (int)response.StatusCode;
            var body = await TextAsync(response.Content, ct);

            if (refusal(response, body) is { } refused)
            {
                if (refused.KeyError is { } error)
                    await RefuseKeyAsync(sourceCode, error, refused.Reason, ct);
                await BlockAsync(sourceCode, refused.Kind, refused.Reason, ct);
            }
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

    /// <summary>As ReadAsStringAsync, but a character set that .NET does not know, such as "utf8" of handcraft.ge, is read as UTF-8 and is no error.</summary>
    internal static async Task<string> TextAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentType?.CharSet?.Trim('"', ' ') is not { Length: > 0 } charset || Known(charset))
            return await content.ReadAsStringAsync(ct);
        return Encoding.UTF8.GetString(await content.ReadAsByteArrayAsync(ct)).TrimStart('﻿');

        static bool Known(string name)
        {
            try
            {
                Encoding.GetEncoding(name);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    private static int? Count(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) && int.TryParse(values.First(), out var count) && count >= 0 ? count : null;

    internal static string? RefusalReason(HttpResponseMessage response, string body)
    {
        var status = (int)response.StatusCode;
        if ((response.Headers.TryGetValues("cf-mitigated", out var values) && values.Contains("challenge"))
            || response.Headers.Contains("x-amzn-waf-action") || response.Headers.Contains("sg-captcha"))
            return $"Challenge page (HTTP {status}).";
        // 202: "come back when your browser has done a task". 430: Shopify's own "too many requests" (docs/PLAN_0.14.md, section 5.4.3).
        if (status is 202 or 401 or 403 or 429 or 430)
            return $"HTTP {status}.";
        if (status is >= 300 and < 400 && response.Headers.Location?.ToString() is { } target)
        {
            // A Shopify shop that is closed sends every page to /password.
            if (IsPasswordPath(target))
                return $"{PasswordPage} (HTTP {status}).";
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

    /// <summary>The start of the reason of a shop that is closed behind a password.</summary>
    public const string PasswordPage = "Password page: the shop is closed";

    private static bool IsPasswordPath(string target) =>
        Uri.TryCreate(new Uri("https://x.invalid/"), target, out var at) && at.AbsolutePath.TrimEnd('/').EndsWith("/password", StringComparison.OrdinalIgnoreCase);

    /// <summary>Only for an answer that is no page of the site: a normal page can have these words for a form.</summary>
    public static bool IsChallenge(string body) =>
        HasAny(body, "g-recaptcha", "h-captcha", "cf-turnstile", "_Incapsula_Resource", "DDoS-Guard", "Attention Required! | Cloudflare");

    private static bool HasAny(string text, params string[] parts) => Array.Exists(parts, p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
}
