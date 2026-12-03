using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Request spacing, refusals, errors and exchange rates.</summary>
public class SiteAccessTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static HttpResponseMessage Status(HttpStatusCode code, string body = "") => new(code) { Content = new StringContent(body) };

    private static async Task<Source> SourceAsync(SiteHarness harness, string code = SourceCodes.MyAuto)
    {
        await using var db = harness.Db();
        return await db.Sources.SingleAsync(s => s.Code == code);
    }

    // ---- limiter ----

    [Theory]
    [InlineData(1, 3, 4.5)] // never below 3 seconds
    [InlineData(10, 10, 15)]
    public async Task Requests_to_one_site_are_spaced_from_end_to_start(int setting, double min, double max)
    {
        var clock = new JumpClock(Start);
        var limiter = new SiteLimiter(clock);
        DateTimeOffset? lastEnd = null;
        for (var i = 0; i < 20; i++)
            await limiter.RunAsync("a", setting, () =>
            {
                if (lastEnd is { } end)
                    Assert.InRange((clock.GetUtcNow() - end).TotalSeconds, min, max + 0.001);
                clock.Advance(TimeSpan.FromSeconds(2)); // the request itself takes time
                lastEnd = clock.GetUtcNow();
                return Task.FromResult(0);
            }, default);
    }

    [Fact]
    public async Task One_request_at_a_time_per_site_but_sites_do_not_wait_for_each_other()
    {
        var clock = new JumpClock(Start);
        var limiter = new SiteLimiter(clock);
        var first = new TaskCompletionSource<int>();
        var running = limiter.RunAsync("a", 3, () => first.Task, default);
        var started = false;
        var second = limiter.RunAsync("a", 3, () => { started = true; return Task.FromResult(0); }, default);
        await limiter.RunAsync("b", 3, () => Task.FromResult(0), default);
        Assert.False(started);
        Assert.Equal(Start, clock.GetUtcNow());
        first.SetResult(0);
        await running;
        await second;
        Assert.True(started);
        Assert.True(clock.GetUtcNow() >= Start.AddSeconds(3));
    }

    [Fact]
    public async Task Pages_of_a_run_are_requested_slowly_without_cookies_or_authorization()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => Ok(CarPage(PageOf(r), 9, 99, new Car(PageOf(r))));
        await harness.FocusAsync(await harness.ToyotaAsync());
        Assert.Equal(5, harness.Sent.Count);
        for (var i = 1; i < harness.Sent.Count; i++)
            Assert.InRange((harness.Sent[i].At - harness.Sent[i - 1].At).TotalSeconds, 3, 4.6);
        Assert.All(harness.Sent, r =>
        {
            Assert.Null(r.Message.Headers.Authorization);
            Assert.False(r.Message.Headers.Contains("Cookie"));
        });
    }

    // ---- refusals ----

    public static TheoryData<int, string?, string?, string> Refusals => new()
    {
        { 401, null, null, "HTTP 401." },
        { 403, null, null, "HTTP 403." },
        { 429, null, null, "HTTP 429." },
        { 403, "challenge", null, "Challenge page (HTTP 403)." },
        { 200, null, "<html><title>Just a moment...</title></html>", "Challenge page (HTTP 200)." },
        { 302, null, null, "Redirect to a login page (HTTP 302)." },
    };

    [Theory, MemberData(nameof(Refusals))]
    public async Task A_refusal_stops_the_source_until_the_user_resumes_it(int status, string? mitigated, string? body, string reason)
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ =>
        {
            var response = Status((HttpStatusCode)status, body ?? "");
            if (mitigated is not null)
                response.Headers.Add("cf-mitigated", mitigated);
            if (status == 302)
                response.Headers.Location = new Uri("https://auth.tnet.ge/ka/user/login/");
            return response;
        };
        var run = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Blocked, StopReason.Blocked, reason), (run.Status, run.StopReason, run.Error));
        Assert.Single(harness.Sent); // no retry
        var source = await SourceAsync(harness);
        Assert.Equal(reason, source.BlockedReason);
        Assert.NotNull(source.BlockedAt);

        // Nothing calls the source any more.
        harness.Clock.Advance(TimeSpan.FromDays(5));
        Assert.Empty((await harness.CallAsync(s => s.RunFocusTargetAsync(target, false, default))).RunIds);
        Assert.Empty((await harness.CallAsync(s => s.SweepFocusTargetAsync(target, default))).RunIds);
        Assert.Empty((await harness.CallAsync(s => s.CheckMissingListingsAsync(default))).RunIds);
        Assert.Single(harness.Sent);
        Assert.Null((await SourceAsync(harness, SourceCodes.MyMarket)).BlockedAt);

        await using (var db = harness.Db())
            await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, (DateTimeOffset?)null).SetProperty(x => x.BlockedReason, (string?)null));
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        Assert.Equal(RunStatus.Ok, (await harness.FocusAsync(target)).Status);
    }

    [Fact]
    public async Task A_block_in_the_middle_keeps_the_saved_pages()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => PageOf(r) < 3 ? Ok(CarPage(PageOf(r), 9, 99, new Car(PageOf(r)))) : Status(HttpStatusCode.TooManyRequests);
        var run = await harness.FocusAsync(await harness.ToyotaAsync());
        Assert.Equal((RunStatus.Blocked, 2, 2), (run.Status, run.PagesFetched, run.NewCount));
        Assert.Equal(3, harness.Sent.Count);
    }

    [Fact]
    public async Task A_page_that_says_it_is_rate_limited_is_used_and_then_the_source_stops()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(Fixture("ssge-list.html").Replace("\"session\": null", "\"rateLimited\": true"));
        var run = await harness.FocusAsync(await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]));
        Assert.Equal((RunStatus.Blocked, 5), (run.Status, run.NewCount));
        Assert.Single(harness.Sent);
        Assert.NotNull((await SourceAsync(harness, SourceCodes.SsGe)).BlockedAt);
    }

    /// <summary>Another job can find out that the site refuses, or the user can switch it off, while a request waits for its turn.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_source_that_stops_while_a_request_waits_does_not_get_it(bool blocked)
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok("{}");
        var clock = new ClockThatStops(() =>
        {
            using var other = harness.Db();
            var source = other.Sources.Where(s => s.Code == SourceCodes.MyAuto);
            if (blocked)
                source.ExecuteUpdate(s => s.SetProperty(x => x.BlockedAt, Start));
            else
                source.ExecuteUpdate(s => s.SetProperty(x => x.Enabled, false));
        });
        await using var db = harness.Db();
        var client = new SiteClient(new Network(harness), new SiteLimiter(clock), db, clock);
        Task<SiteAnswer> SendAsync() => client.SendAsync(SourceCodes.MyAuto, RunKind.Focus, () => new(HttpMethod.Get, "https://example.test/"), default);
        await SendAsync();
        Assert.Equal(blocked ? typeof(SiteBlockedException) : typeof(SourceOffException), (await Assert.ThrowsAnyAsync<Exception>(SendAsync)).GetType());
        Assert.Single(harness.Sent);
    }

    private sealed class ClockThatStops(Action whileWaiting) : TimeProvider
    {
        private readonly JumpClock _clock = new(Start);

        public override DateTimeOffset GetUtcNow() => _clock.GetUtcNow();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            whileWaiting();
            return _clock.CreateTimer(callback, state, dueTime, period);
        }
    }

    private sealed class Network(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    [Fact]
    public async Task A_source_switched_off_during_a_run_gets_no_more_requests()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r =>
        {
            using var db = harness.Db();
            db.Sources.Where(s => s.Code == SourceCodes.MyAuto).ExecuteUpdate(s => s.SetProperty(x => x.Enabled, false));
            return Ok(CarPage(PageOf(r), 9, 99, new Car(1)));
        };
        Assert.Equal(RunStatus.Interrupted, (await harness.FocusAsync(await harness.ToyotaAsync())).Status);
        Assert.Single(harness.Sent);
    }

    // ---- errors ----

    [Fact]
    public async Task A_server_error_is_tried_once_more_after_10_seconds()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => harness.Sent.Count == 1 ? Status(HttpStatusCode.BadGateway) : Ok(CarPage(1, 1, 1, new Car(1)));
        Assert.Equal(RunStatus.Ok, (await harness.FocusAsync(target)).Status);
        Assert.True(harness.Sent[1].At - harness.Sent[0].At >= TimeSpan.FromSeconds(10));

        harness.Sent.Clear();
        harness.Answer = _ => throw new HttpRequestException("secret.example/599001122");
        var run = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Failed, "Network error. Page 1.", 2), (run.Status, run.Error, harness.Sent.Count));
        Assert.Null((await SourceAsync(harness)).BlockedAt);
    }

    [Fact]
    public async Task A_cancelled_run_is_recorded_as_interrupted()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        using var stop = new CancellationTokenSource();
        harness.Answer = r =>
        {
            if (PageOf(r) == 2)
                stop.Cancel();
            return Ok(CarPage(PageOf(r), 9, 99, new Car(PageOf(r))));
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => harness.CallAsync(s => s.RunFocusTargetAsync(target, false, stop.Token)));
        await using var db = harness.Db();
        var run = await db.CollectionRuns.SingleAsync();
        Assert.Equal((RunStatus.Interrupted, StopReason.Interrupted, 1), (run.Status, run.StopReason, run.NewCount));
        Assert.NotNull(run.FinishedAt);
    }

    // ---- rates ----

    [Fact]
    public void Rates_are_for_one_unit()
    {
        var rates = RateService.Parse(Fixture("nbg.json")).ToDictionary(r => r.Currency);
        Assert.Equal(0.016212m, rates["JPY"].GelPerUnit); // 1.6212 GEL for 100 JPY
        Assert.Equal((2.5904m, new DateOnly(2026, 12, 2)), (rates["USD"].GelPerUnit, rates["USD"].ValidFrom));
    }

    [Fact]
    public async Task Rates_are_asked_for_today_and_stored_once()
    {
        await using var harness = await CreateAsync(database, withRates: false);
        harness.Clock.Advance(TimeSpan.FromHours(13)); // 21:00 UTC is already the next day in Tbilisi
        harness.Answer = _ => Ok(Fixture("nbg.json"));
        await harness.RefreshRatesAsync();
        await harness.RefreshRatesAsync();
        Assert.EndsWith("currencies=USD&currencies=EUR&date=2026-12-03", harness.Sent[0].Url);

        await using var db = harness.Db();
        Assert.Equal(1, await db.ExchangeRates.CountAsync(r => r.Currency == "USD"));
        Assert.Equal([(RunStatus.Ok, 3), (RunStatus.Ok, 0)], (await db.CollectionRuns.OrderBy(r => r.Id).ToListAsync()).Select(r => (r.Status, r.NewCount)));

        // On a weekend the newest earlier rate applies.
        var weekend = await RateTable.LoadAsync(db, new DateOnly(2026, 12, 6), default);
        Assert.Equal((2.5904m, 2.8298m), (weekend.Usd, weekend.Eur));
        Assert.Equal((2829.8m, 1092.42m), weekend.Convert(1000, "EUR"));
        Assert.Equal((259.04m, 100m), weekend.Convert(100, "USD"));
    }

    [Fact]
    public async Task Unreadable_rates_fail_the_run()
    {
        await using var harness = await CreateAsync(database, withRates: false);
        harness.Answer = _ => Ok("""[{"currencies":[]}]""");
        await harness.RefreshRatesAsync();
        await using var db = harness.Db();
        Assert.Equal(RunStatus.Failed, (await db.CollectionRuns.SingleAsync()).Status);
        Assert.Empty(await db.ExchangeRates.ToListAsync());
    }
}
