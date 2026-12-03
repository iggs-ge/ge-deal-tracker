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
    public async Task A_site_that_asks_to_slow_down_is_not_a_refusal_and_georgian_is_the_default()
    {
        await SaveAsync(new Source { Code = "ssge", Name = "ss.ge", BaseUrl = "https://example.test", BlockedAt = Now, BlockedKind = StopKind.RateLimited });
        await CheckHealthAsync(await Run(RunStatus.Blocked, source: "ssge"), await Run(RunStatus.Partial, source: "mymarket")); // partial: the limit of the day
        var alert = Assert.Single(await Alerts());
        Assert.Equal(("rateLimited", "ssge: საიტმა გვთხოვა, ნელა წავიკითხოთ. სანამ არ განაახლებ, აღარაფერს ვკითხავთ."), (alert.Code, alert.Text));
    }

    [Fact]
    public async Task Failed_and_blocked_runs_are_reported_once_a_day_per_source_and_cause()
    {
        await SettingsAsync(Settings with { MessageLanguage = "en" });
        await CheckHealthAsync(await Run(RunStatus.Ok, 30), await Run(RunStatus.Failed, error: "HTTP 500 on page 1"), await Run(RunStatus.Failed, error: "HTTP 502 on page 2"),
            await Run(RunStatus.Blocked), await Run(RunStatus.Failed, source: "nbg", kind: RunKind.Rates));
        var alerts = await Alerts();
        Assert.Equal(["myauto: collecting failed. HTTP 500 on page 1", "myauto: the site refused access. Nothing more is requested from it until you continue it.", "nbg: collecting failed."],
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
        Telegram.Configured = true;
        await SettingsAsync(Settings with { MessageLanguage = "en" });
        await CheckHealthAsync(await Run(RunStatus.Ok));
        Assert.Equal(AlertStatus.Sent, Assert.Single(await Alerts()).Status);
        Assert.Contains("suddenly returned no listings", Assert.Single(Telegram.Sent));
    }

    [Fact]
    public void The_message_names_the_doubt()
    {
        string Text(Listing x, WarningCode doubt)
        {
            x.Valuation = new() { Verdict = Verdict.CheckFirst, Warnings = [doubt] };
            return AlertTexts.Deal("List", x, [], "en");
        }
        Assert.StartsWith("Cheap, check it first: the ad does not say a detail that decides the price", Text(Phone(1000, x => x.Attributes = x.Attributes with { StorageGb = null }), WarningCode.DetailNotSaid));
        Assert.StartsWith("Cheap, check it first: similar ones were found only by their titles", Text(Goods("tires", "Michelin 205/55 R16", 300), WarningCode.AlikeByTitle));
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
    private static (ITelegramSender Sender, LogCollector Log) Sender(HttpMessageHandler handler)
    {
        var log = new LogCollector();
        var services = new ServiceCollection()
            .AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(log))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Telegram:BotToken"] = Token, ["Telegram:ChatId"] = "42" }).Build());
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
        Assert.Null(await sender.SendAsync(new string('a', 5000), default));
        var (url, body) = Assert.Single(handler.Requests);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", url);
        Assert.Equal($$"""{"chat_id":"42","text":"{{new string('a', 4096)}}"}""", body);
        Assert.DoesNotContain(log.Lines, l => l.Contains(Token));
    }

    [Fact]
    public async Task Telegram_errors_never_contain_the_token()
    {
        Assert.Equal("Telegram answered HTTP 401", await Sender(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))).Sender.SendAsync("x", default));
        Assert.Equal("Telegram could not be reached", await Sender(new FakeHandler(r => throw new HttpRequestException("no route to " + r.RequestUri))).Sender.SendAsync("x", default));
        Assert.Equal("Telegram did not answer in time", await Sender(new FakeHandler(_ => throw new TaskCanceledException())).Sender.SendAsync("x", default));
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Sender(new FakeHandler(_ => throw new TaskCanceledException())).Sender.SendAsync("x", stopped.Token));
    }
}
