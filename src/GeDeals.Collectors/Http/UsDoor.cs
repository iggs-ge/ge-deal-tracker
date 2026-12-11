using System.Net;
using System.Text;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Http;

/// <summary>The US lane may not send now: it waits, it is paused, the hour or the day is used up, or US shops are off. No fault of the shop.</summary>
internal sealed class UsWaitsException(string why) : Exception(why);

/// <summary>robots.txt of the shop forbids the path for our name or for everybody. The shop is marked, and asked again only at the monthly refresh.</summary>
internal sealed class UsRobotsForbidException(string reason) : SiteBlockedException(reason);

/// <summary>robots.txt sends us to another host (often "www." or the bare name). Never followed; for the check the host has moved. Elsewhere it is a robots.txt error, as before.</summary>
internal sealed class UsMovedException(Uri to) : RobotsErrorException($"moved to {to.IdnHost}.")
{
    public Uri To { get; } = to;
}

/// <summary>
/// The one door of every request to a US host (docs/PLAN_0.14.md, sections 5.4.1 to 5.4.4): reading, the check and the refresh all come through here, from the
/// US lane only. It takes a host of us_shops, also one without a source yet, and runs the rules of <see cref="SiteClient"/> with the US numbers: the
/// never-read list, robots.txt for our own name, the refusals with 430 and the password page, the day and hour limits, the back-off of the lane, and the
/// one gate <see cref="UsShops.Gate"/>. A refusal is never tried again with another name, address or header.
/// </summary>
internal sealed class UsDoor(IHttpClientFactory factory, SiteLimiter limiter, AppDbContext db, TimeProvider clock)
{
    /// <summary>RFC 9309, section 2.5: at least 500 KiB must be read.</summary>
    private const int LongestRobots = 500 * 1024;
    /// <summary>Seconds. A shop that wants more between two requests does not want this reading.</summary>
    private const decimal SlowestPause = 600;

    /// <summary>One GET of a path of this host. robots.txt is read first when what we know of it is older than a day.</summary>
    /// <param name="kind">How the request is counted in source_usage, when the host has a source: Shop for pages, Check for the check and the refresh.</param>
    /// <exception cref="SiteBlockedException">The host is refused, never read, or its robots.txt forbids the path. It is marked so.</exception>
    /// <exception cref="UsWaitsException">The lane may not send now.</exception>
    /// <exception cref="DailyLimitException">The shop has had its pages of the day.</exception>
    /// <exception cref="SourceOffException">US shops are off, or the owner stopped this one, or the host is not in us_shops.</exception>
    public async Task<SiteAnswer> SendAsync(string host, string pathAndQuery, RunKind kind, CancellationToken ct)
    {
        var shop = await UsableAsync(host, ct);
        await CheckFreeAsync(shop, kind, ct);
        var robots = await RobotsAsync(shop, ct);
        if (robots.CrawlDelay > SlowestPause)
            await RefuseAsync(shop, UsShopState.RobotsForbids, $"robots.txt asks for {robots.CrawlDelay:0} seconds between two requests", null, ct);
        if (!robots.Allows(pathAndQuery))
            await RefuseAsync(shop, UsShopState.RobotsForbids, "robots.txt forbids it", null, ct);
        return await SendOnceAsync(shop, pathAndQuery, kind, Math.Max(UsShops.Pause, robots.CrawlDelay ?? 0), ct);
    }

    /// <summary>
    /// Step 1 of the check (docs/PLAN_0.14.md, section 6.3): robots.txt allows every one of these paths for our name or for everybody. It reads robots.txt
    /// when what we know of it is older than a day, and asks nothing else.
    /// </summary>
    /// <exception cref="UsRobotsForbidException">A path is forbidden. The host is marked so.</exception>
    public async Task AllowsAsync(string host, IReadOnlyList<string> paths, CancellationToken ct)
    {
        var shop = await UsableAsync(host, ct);
        await CheckFreeAsync(shop, RunKind.Check, ct);
        var robots = await RobotsAsync(shop, ct);
        if (robots.CrawlDelay > SlowestPause)
            await RefuseAsync(shop, UsShopState.RobotsForbids, $"robots.txt asks for {robots.CrawlDelay:0} seconds between two requests", null, ct);
        if (!paths.All(robots.Allows))
            await RefuseAsync(shop, UsShopState.RobotsForbids, "robots.txt forbids it", null, ct);
    }

    /// <summary>The host is in us_shops, not on the never-read list, not refused, not stopped by the owner, and US shops are on.</summary>
    private async Task<UsShop> UsableAsync(string host, CancellationToken ct)
    {
        var shop = await db.UsShops.AsNoTracking().SingleOrDefaultAsync(s => s.Host == host, ct) ?? throw new SourceOffException("Not a host of the US shop list.");
        if (UsShops.IsNeverRead(host))
        {
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, UsShopState.NeverRead).SetProperty(x => x.Reason, UsShops.NeverReadText), ct);
            throw new SiteBlockedException(UsShops.NeverReadText);
        }
        if (shop.State is UsShopState.Refused or UsShopState.PasswordPage or UsShopState.NeverRead)
            throw new SiteBlockedException(shop.Reason ?? "Refused.");
        if (shop.OffByOwner)
            throw new SourceOffException("Off by you.");
        var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
        if (!UsShops.On(settings))
            throw new SourceOffException("US shops are not read: switch on the USA and \"Read US shops\".");
        return shop;
    }

    /// <summary>The lane, the day, the hour, and the pages of the shop. Asked again behind the gate: the wait there can be long.</summary>
    private async Task CheckFreeAsync(UsShop shop, RunKind kind, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var lane = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.UsLane ?? new UsLaneState();
        if (UsLane.Waits(lane, now) is { } waits)
            throw new UsWaitsException(waits.Why);
        var (today, hour) = await SentAsync(now, ct);
        if (DailyPages.UsFree(today, hour) == 0)
            throw new UsWaitsException(today >= DailyPages.UsADay ? $"The {DailyPages.UsADay:N0} US requests of the day are used up." : $"The {DailyPages.UsAnHour} US requests of this hour are used up.");
        if (kind == RunKind.Shop && shop.SourceCode is { } code && await PagesTodayAsync(code, TbilisiTime.DayOf(now), ct) >= UsShops.PagesADay)
            throw new DailyLimitException(pageMissing: false);
    }

    /// <summary>US requests of this Tbilisi day and of this clock hour.</summary>
    internal async Task<(int Today, int Hour)> SentAsync(DateTimeOffset now, CancellationToken ct)
    {
        var start = TbilisiTime.StartOfDayUtc(TbilisiTime.DayOf(now));
        var hour = HourOf(now);
        var rows = await db.UsHours.AsNoTracking().Where(h => h.Hour >= start && h.Hour < start.AddDays(1)).ToListAsync(ct);
        return (rows.Sum(r => r.Requests), rows.Where(r => r.Hour == hour).Sum(r => r.Requests));
    }

    private Task<int> PagesTodayAsync(string code, DateOnly day, CancellationToken ct) =>
        db.SourceUsage.AsNoTracking().Where(u => u.SourceCode == code && u.Day == day && u.Kind == RunKind.Shop).SumAsync(u => u.Pages, ct);

    internal static DateTimeOffset HourOf(DateTimeOffset at) => new(at.UtcDateTime.Year, at.UtcDateTime.Month, at.UtcDateTime.Day, at.UtcDateTime.Hour, 0, 0, TimeSpan.Zero);

    /// <summary>What we know of its robots.txt, kept a day and read only on a day the host is asked.</summary>
    private async Task<Robots> RobotsAsync(UsShop shop, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (shop.RobotsText is { } known && now < shop.RobotsReadAt + SiteClient.RobotsLast)
            return Robots.Parse(known, UsShops.RobotsName);
        var answer = await SendOnceAsync(shop, "/robots.txt", RunKind.Robots, UsShops.Pause, ct);
        if (answer.MovedTo is { } moved && !string.Equals(moved.IdnHost, shop.Host, StringComparison.OrdinalIgnoreCase))
            throw new UsMovedException(moved);
        var page = answer.Status == HttpStatusCode.OK && answer.Body.TrimStart().StartsWith('<');
        // A page in place of the rules is no list of rules, and nothing is read on a guess. The shop is asked again on its next day.
        var text = answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone ? ""
            : answer.Status == HttpStatusCode.OK && !page && answer.Body.Length <= LongestRobots ? answer.Body.Replace("\0", "")
            : throw new RobotsErrorException(page ? "It is a page, no list of rules." : $"HTTP {(int)answer.Status}.");
        DateTimeOffset? at = now;
        await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.RobotsText, text).SetProperty(x => x.RobotsReadAt, at), ct);
        return Robots.Parse(text, UsShops.RobotsName);
    }

    /// <summary>Through the one gate, counted before it is sent, so that one without an answer counts too.</summary>
    private async Task<SiteAnswer> SendOnceAsync(UsShop shop, string pathAndQuery, RunKind kind, decimal gap, CancellationToken ct) =>
        await limiter.RunAsync(UsShops.Gate, gap, async () =>
        {
            await CheckFreeAsync(shop, kind, ct);
            await CountAsync(shop, kind, ct);
            var url = "https://" + shop.Host + pathAndQuery;
            HttpResponseMessage response;
            try
            {
                using var request = SiteValues.GetAsUsReader(url);
                response = await factory.CreateClient(SiteClient.HttpClientName).SendAsync(request, ct);
            }
            catch (HttpRequestException e) when (e.InnerException is UnsafeAddressException unsafeAddress)
            {
                throw new SiteErrorException(unsafeAddress.Message);
            }
            catch (HttpRequestException)
            {
                throw new SiteErrorException("Network error.");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new SiteErrorException("Timeout.");
            }
            using (response)
            {
                var body = await SiteClient.TextAsync(response.Content, ct);
                await CountBytesAsync(Encoding.UTF8.GetByteCount(body), ct);
                if (Refusal(response, body, pathAndQuery) is { } refused)
                    await RefuseAsync(shop, refused.State, refused.Reason, (int)response.StatusCode is 429 or 430 ? RetryAfter(response) : null, ct);
                var status = (int)response.StatusCode;
                if (status >= 500)
                    throw new SiteErrorException($"HTTP {status}.");
                return new SiteAnswer(response.StatusCode, body)
                {
                    MovedTo = status is >= 300 and < 400 && response.Headers.Location is { } target ? new Uri(new Uri(url), target) : null,
                };
            }
        }, ct);

    /// <summary>The reason shown, and the state of the shop (docs/PLAN_0.14.md, section 5.4.3).</summary>
    internal static (UsShopState State, string Reason)? Refusal(HttpResponseMessage response, string body, string pathAndQuery)
    {
        var status = (int)response.StatusCode;
        // A password form where JSON was asked: the shop is closed, whatever the status says.
        if (status == 200 && new Uri("https://x.invalid" + pathAndQuery).AbsolutePath.EndsWith(".json", StringComparison.Ordinal) && body.TrimStart().StartsWith('<')
            && body.Contains("action=\"/password\"", StringComparison.OrdinalIgnoreCase))
            return (UsShopState.PasswordPage, SiteClient.PasswordPage);
        if (SiteClient.RefusalReason(response, body) is not { } reason)
            return null;
        if (reason.StartsWith(SiteClient.PasswordPage, StringComparison.Ordinal))
            return (UsShopState.PasswordPage, SiteClient.PasswordPage);
        if (reason.StartsWith("Redirect to a login", StringComparison.Ordinal))
            return (UsShopState.Refused, "Refused: login page");
        if (reason.StartsWith("HTTP ", StringComparison.Ordinal))
            return (UsShopState.Refused, status is 429 or 430 ? $"Refused: HTTP {status} (too many requests)" : $"Refused: HTTP {status}");
        return (UsShopState.Refused, "Refused: challenge page");
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter is { } after ? after.Delta ?? (after.Date is { } date ? date - clock.GetUtcNow() : null) : null;

    /// <summary>Marks the host for good, stops its source, and after a 429 or 430 makes the lane wait. Then ends the request.</summary>
    private async Task RefuseAsync(UsShop shop, UsShopState state, string reason, TimeSpan? retryAfter, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        DateTimeOffset? at = now;
        var limited = reason.Contains("(too many requests)", StringComparison.Ordinal);
        await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, state).SetProperty(x => x.Reason, reason)
            .SetProperty(x => x.RefusedAt, state == UsShopState.RobotsForbids ? shop.RefusedAt : at).SetProperty(x => x.NextPage, 1), ct);
        if (shop.SourceCode is { } code)
            await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, at).SetProperty(x => x.BlockedReason, reason)
                .SetProperty(x => x.BlockedKind, state == UsShopState.RobotsForbids ? StopKind.Forbidden : limited ? StopKind.RateLimited : StopKind.Refused), ct);
        if (limited)
            await BackOffAsync(shop.Host, retryAfter, now, ct);
        throw state == UsShopState.RobotsForbids ? new UsRobotsForbidException(reason) : new SiteBlockedException(reason);
    }

    /// <summary>The lane waits; three shops within an hour pause it until tomorrow; three such days switch "Read US shops" off.</summary>
    private async Task BackOffAsync(string host, TimeSpan? retryAfter, DateTimeOffset now, CancellationToken ct)
    {
        var row = await db.Settings.SingleAsync(ct);
        var (lane, switchOff) = UsLane.AfterLimit(row.UsLane, host, retryAfter, now);
        row.UsLane = lane;
        if (switchOff)
            row.Data = row.Data with { UsShops = row.Data.UsShops with { On = false } };
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    /// <summary>A request to a host that is not kept (a candidate, or one looked at again) is one of the check, and counts for its share of the day too.</summary>
    private async Task CountAsync(UsShop shop, RunKind kind, CancellationToken ct)
    {
        var check = shop.State == UsShopState.Ok ? 0 : 1;
        await db.Database.ExecuteSqlAsync($"""
            insert into us_hours (hour, requests, bytes, checks) values ({HourOf(clock.GetUtcNow())}, 1, 0, {check})
            on conflict (hour) do update set requests = us_hours.requests + 1, checks = us_hours.checks + {check}
            """, ct);
        if (shop.SourceCode is { } code)
            await db.Database.ExecuteSqlAsync($"""
                insert into source_usage (source_code, day, kind, pages) select {code}, {TbilisiTime.Today(clock)}, {kind.ToString()}, 1 where exists (select 1 from sources where code = {code})
                on conflict (source_code, day, kind) do update set pages = source_usage.pages + 1
                """, ct);
    }

    private Task CountBytesAsync(long bytes, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            insert into us_hours (hour, requests, bytes, checks) values ({HourOf(clock.GetUtcNow())}, 0, {bytes}, 0)
            on conflict (hour) do update set bytes = us_hours.bytes + {bytes}
            """, ct);
}
