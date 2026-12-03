using System.Net;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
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
internal sealed class SiteErrorException(string message) : Exception(message);

internal sealed record SiteAnswer(HttpStatusCode Status, string Body)
{
    /// <summary>The body of a normal answer.</summary>
    public string Page => Status == HttpStatusCode.OK ? Body : throw new SiteErrorException($"HTTP {(int)Status}.");
}

/// <summary>
/// The only way to call a site: plain anonymous requests through the limiter.
/// A refusal (401, 403, 429, challenge, login redirect) is never retried and stops the source.
/// </summary>
internal sealed class SiteClient(IHttpClientFactory factory, SiteLimiter limiter, AppDbContext db, TimeProvider clock)
{
    public const string HttpClientName = "sites";

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    /// <param name="atOnce">The customer pressed "Run now", see <see cref="DailyPages.Free"/>.</param>
    public async Task<SiteAnswer> SendAsync(
        string sourceCode, RunKind kind, Func<HttpRequestMessage> newRequest, CancellationToken ct, bool atOnce = false)
    {
        for (var attempt = 1; ; attempt++)
        {
            var seconds = (await CheckUsableAsync(sourceCode, ct)).MinSecondsBetweenRequests;
            var (answer, error) = await limiter.RunAsync(sourceCode, seconds, async () =>
            {
                var source = await CheckUsableAsync(sourceCode, ct); // again: the wait can be long
                if (await FreeAsync(source, kind, atOnce, ct) == 0)
                    throw new DailyLimitException(pageMissing: attempt > 1);
                await CountAsync(sourceCode, kind, ct);
                return await SendOnceAsync(sourceCode, newRequest, ct);
            }, ct);
            if (answer is not null)
                return answer;
            if (attempt == 2)
                throw new SiteErrorException(error!);
            await Task.Delay(RetryDelay, clock, ct);
        }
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
            return status >= 500 ? (null, $"HTTP {status}.") : (new SiteAnswer(response.StatusCode, body), null);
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

    private static string? RefusalReason(HttpResponseMessage response, string body)
    {
        var status = (int)response.StatusCode;
        if (response.Headers.TryGetValues("cf-mitigated", out var values) && values.Contains("challenge"))
            return $"Challenge page (HTTP {status}).";
        if (status is 401 or 403 or 429)
            return $"HTTP {status}.";
        if (status is >= 300 and < 400 && response.Headers.Location is { } target && IsLogin(target.ToString()))
            return $"Redirect to a login page (HTTP {status}).";
        if (body.Contains("<title>Just a moment", StringComparison.OrdinalIgnoreCase) && !body.Contains("__NEXT_DATA__"))
            return $"Challenge page (HTTP {status}).";
        return null;
    }

    private static bool IsLogin(string url) =>
        new[] { "//auth.", "//account", "login", "signin" }.Any(part => url.Contains(part, StringComparison.OrdinalIgnoreCase));
}
