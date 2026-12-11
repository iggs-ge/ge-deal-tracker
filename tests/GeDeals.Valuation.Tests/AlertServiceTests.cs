using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class AlertServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private Task<List<Alert>> Alerts() => ReadAsync(db => db.Alerts.OrderBy(a => a.Id).ToListAsync());

    private async Task<CollectionRun> Run(RunStatus status, int items = 0, string source = "myauto", RunKind kind = RunKind.Focus, string? error = null)
    {
        var run = new CollectionRun { SourceCode = source, Kind = kind, Status = status, ItemsSeen = items, PagesFetched = 1, StartedAt = Clock.GetUtcNow(), Error = error };
        await SaveAsync(run);
        return run;
    }

    [Fact]
    public async Task A_site_that_asks_to_slow_down_is_not_a_refusal()
    {
        await SaveAsync(new Source { Code = "ssge", Name = "ss.ge", BaseUrl = "https://example.test", BlockedAt = Now, BlockedKind = StopKind.RateLimited });
        await CheckHealthAsync(await Run(RunStatus.Blocked, source: "ssge"), await Run(RunStatus.Partial, source: "mymarket")); // partial: the limit of the day
        var alert = Assert.Single(await Alerts());
        Assert.Equal(("rateLimited", "ss.ge said that we read too much. We stopped reading it. To go on, press \"Continue reading\" in Settings, Sites."), (alert.Code, alert.Text));
    }

    [Fact]
    public async Task Failed_and_blocked_runs_are_reported_once_a_day_per_source_and_cause()
    {
        await CheckHealthAsync(await Run(RunStatus.Ok, 30), await Run(RunStatus.Failed, error: "HTTP 500 on page 1"), await Run(RunStatus.Failed, error: "HTTP 502 on page 2"),
            await Run(RunStatus.Blocked), await Run(RunStatus.Failed, source: "nbg", kind: RunKind.Rates));
        var alerts = await Alerts();
        Assert.Equal(["myauto could not be read several times. HTTP 500 on page 1", "myauto refused to answer. We stopped reading it. To go on, press \"Continue reading\" in Settings, Sites.", "nbg could not be read several times."],
            alerts.Select(a => a.Text));
        Assert.Equal(["failed", "refused", "failed"], alerts.Select(a => a.Code));
        Assert.All(alerts, a => Assert.Equal((AlertKind.Health, AlertStatus.NotSent, "telegram_not_connected"), (a.Kind, a.Status, a.StatusDetail)));

        Clock.Advance(TimeSpan.FromHours(23));
        await CheckHealthAsync(await Run(RunStatus.Failed, error: "timeout"));
        Assert.Equal(3, (await Alerts()).Count);
        Clock.Advance(TimeSpan.FromHours(2));
        await CheckHealthAsync(await Run(RunStatus.Failed, error: "timeout"));
        Assert.Equal(4, (await Alerts()).Count);
    }

    [Fact]
    public async Task An_empty_run_is_a_problem_only_when_there_were_listings_before()
    {
        await CheckHealthAsync(await Run(RunStatus.Ok), await Run(RunStatus.Ok, kind: RunKind.Sweep));
        Assert.Empty(await Alerts());
        await Run(RunStatus.Ok, 30);
        await CheckHealthAsync(await Run(RunStatus.Ok, kind: RunKind.Sweep), await Run(RunStatus.Ok, source: "mymarket"));
        Assert.Empty(await Alerts());
        await PhoneOnAsync();
        await CheckHealthAsync(await Run(RunStatus.Ok));
        // Never one by one on the phone: only the daily line (docs/PLAN_0.13.md, section 7.2).
        var alert = Assert.Single(await Alerts());
        Assert.Equal((AlertStatus.NotSent, "daily_line"), (alert.Status, alert.StatusDetail));
        Assert.Contains("gave no listings", alert.Text);
        Assert.Empty(Telegram.Sent);
    }

    [Fact]
    public void The_message_names_the_doubt()
    {
        string Text(Listing x, WarningCode doubt, decimal? max = null)
        {
            x.Valuation = new() { Verdict = Verdict.CheckFirst, Warnings = [doubt], MaxBuyGel = max };
            return AlertTexts.Deal("List", x, []);
        }
        Assert.StartsWith("Cheap, check it first: the listing does not say a detail that decides the price", Text(Phone(1000, x => x.Attributes = x.Attributes with { StorageGb = null }), WarningCode.DetailNotSaid));
        var car = Text(Car(15000), WarningCode.WheelNotSaid, 14000);
        Assert.StartsWith("Cheap, check it first: we do not know on which side the wheel is", car);
        Assert.Contains("\nOnly if the wheel is on the left: do not pay more than 14,000", car);
        Assert.StartsWith("Cheap, check it first: similar ones were found only by their titles", Text(Goods("tires", "Michelin 205/55 R16", 300), WarningCode.AlikeByTitle));
    }

    [Fact]
    public void The_message_is_English_and_keeps_the_Georgian_title_to_find_the_ad()
    {
        Assert.Equal("""
            2-room flat, 61.5 m², Vake
            Price: 200,000 GEL · Tbilisi
            Watch list: List
            Title on the site: იყიდება 2 ოთახიანი ბინა ვაკეში
            x
            """.ReplaceLineEndings("\n"), AlertTexts.Deal("List", Flat(200_000, 61.5m, x => (x.Title, x.Url) = ("იყიდება 2 ოთახიანი ბინა ვაკეში", "x")), []));
        Assert.DoesNotContain("Title on the site", AlertTexts.Deal("List", Car(15000), []));
    }

    private const string Token = "123:not-a-real-token";

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Url, string Body)> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.RequestUri!.ToString(), await request.Content!.ReadAsStringAsync(ct)));
            return answer(request);
        }
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        public List<string> Lines { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull { Lines.Add(state.ToString()!); return null; }
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format) => Lines.Add(format(state, e) + e);
    }

    /// <summary>The real registration with a fake network.</summary>
    private static (ITelegramSender Sender, LogCollector Log) Sender(HttpMessageHandler handler, string? port = null)
    {
        var log = new LogCollector();
        var services = new ServiceCollection()
            .AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(log))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Telegram:BotToken"] = Token, ["Telegram:ChatId"] = "42", ["App:Port"] = port }).Build());
        services.AddGeDealsValuation();
        services.AddHttpClient(nameof(ITelegramSender)).ConfigurePrimaryHttpMessageHandler(() => handler);
        return (services.BuildServiceProvider().GetRequiredService<ITelegramSender>(), log);
    }

    [Fact]
    public async Task Telegram_request_has_the_documented_form_and_is_not_logged()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var (sender, log) = Sender(handler);
        Assert.True(sender.Configured);
        Assert.Null(await sender.SendAsync(new string('a', 5000), false, default));
        var (url, body) = Assert.Single(handler.Requests);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", url);
        Assert.Equal($$"""{"chat_id":"42","text":"{{new string('a', 4096)}}"}""", body);
        Assert.DoesNotContain(log.Lines, l => l.Contains(Token));
    }

    [Fact]
    public async Task Telegram_errors_never_contain_the_token()
    {
        Assert.Equal("Telegram refused: the bot was blocked or the token is wrong", await Sender(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))).Sender.SendAsync("x", false, default));
        Assert.Equal("Telegram could not be reached", await Sender(new FakeHandler(r => throw new HttpRequestException("no route to " + r.RequestUri))).Sender.SendAsync("x", false, default));
        Assert.Equal("Telegram did not answer in time", await Sender(new FakeHandler(_ => throw new TaskCanceledException())).Sender.SendAsync("x", false, default));
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Sender(new FakeHandler(_ => throw new TaskCanceledException())).Sender.SendAsync("x", false, stopped.Token));
    }

    /// <summary>A copy of the app beside the real one writes its messages to the log (docs/PLAN_0.10.md, section 8.6, test 9).</summary>
    [Fact]
    public async Task A_copy_on_another_port_sends_nothing_to_Telegram()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var (sender, log) = Sender(handler, port: "5081");
        Assert.Equal("Not sent: this is a copy of the app on port 5081", await sender.SendAsync("Milk is cheaper at 2nabiji", false, default));
        Assert.Empty(handler.Requests);
        Assert.Contains(log.Lines, l => l.Contains("Milk is cheaper at 2nabiji") && l.Contains("5081"));
        Assert.DoesNotContain(log.Lines, l => l.Contains(Token));

        var (real, _) = Sender(handler, port: "5080");
        Assert.Null(await real.SendAsync("x", false, default));
        Assert.Single(handler.Requests);
    }
}
