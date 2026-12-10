using System.Net;
using System.Text.Json.Nodes;
using System.Text;
using GeDeals.Api.Worker;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Api.Tests.FakeSites;

namespace GeDeals.Api.Tests;

/// <summary>Categories, "check now" and the export through the API.</summary>
public class CollectingTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put;
    private static readonly DateTimeOffset Now = ApiFactory.Start;
    private static readonly ProductQuery Audis = new("cars", new Dictionary<string, FilterValue> { ["make"] = new() { In = ["AUDI"] }, ["model"] = new() });
    private readonly ApiFactory _app = new();

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        await using var db = _app.Db();
        await db.Sources.Where(s => s.Code == SourceCodes.AutoPapa || s.Code == SourceCodes.Gancxadebebi).ExecuteDeleteAsync(); // one site is enough here
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private async Task CanReadCarsAsync()
    {
        _app.Queue.ReadsSites = true;
        await _app.SendAsync<SourceDto>(Post, "/sources/myauto/resume", new { });
    }

    private static LiveCheckInputDto Input(KeepMode keep = KeepMode.Once, int? minutes = null, ProductQuery? query = null) => new(query ?? Audis, " Audi ", keep, minutes, true);

    private Task<LiveCheckDto> StartAsync(LiveCheckInputDto input, HttpStatusCode expected = HttpStatusCode.Created) =>
        _app.SendAsync<LiveCheckDto>(Post, "/live-checks", input, expected);

    private async Task SetAsync(int id, Action<LiveCheck> change)
    {
        await using var db = _app.Db();
        change(await db.LiveChecks.SingleAsync(c => c.Id == id));
        await db.SaveChangesAsync();
    }

    // ---- categories ----

    [Fact]
    public async Task Categories_show_their_sites_and_can_be_left_out_of_the_slow_reading()
    {
        var tree = await _app.GetAsync<CategoryTreeDto>("/categories");
        Assert.True(tree.RotationEnabled);
        var chairs = tree.Nodes.Single(n => n.Code == "chairs");
        Assert.Equal((MarketSight.NotYet, true, "furniture"), (chairs.Sight, chairs.RotationEnabled, chairs.ParentCode));
        Assert.Equal(SourceHealth.Blocked, tree.Nodes.Single(n => n.Code == "cars").Sites.Single(s => s.SourceCode == SourceCodes.MyAuto).Health);

        Assert.False((await _app.SendAsync<CategoryNodeDto>(Put, "/categories/chairs", new CategoryUpdateDto(false))).RotationEnabled);
        Assert.False((await _app.GetAsync<CategoryTreeDto>("/categories")).Nodes.Single(n => n.Code == "chairs").RotationEnabled);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/categories/spaceships", new CategoryUpdateDto(false))).StatusCode);
    }

    // ---- live check ----

    [Fact]
    public async Task A_check_that_no_site_can_answer_is_not_started()
    {
        _app.Queue.ReadsSites = true;
        var estimate = await _app.SendAsync<LiveCheckEstimateDto>(Post, "/live-checks/estimate", Audis);
        Assert.Equal((0, "stopped"), (estimate.Pages, Assert.Single(estimate.Sites).Reason));
        Assert.Equal("noSite", await ConflictAsync("/live-checks", Input(KeepMode.Follow)));

        await CanReadCarsAsync();
        _app.Queue.ReadsSites = false; // the app was started without reading: nobody would ever do it
        Assert.Equal("readingOff", await ConflictAsync("/live-checks", Input(KeepMode.Follow)));
        _app.Queue.ReadsSites = true;
        await using (var db = _app.Db()) // Georgia switched off (docs/PLAN_0.11.md, section 4.2)
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { Markets = [MarketCodes.Usa] };
            await db.SaveChangesAsync();
        }
        Assert.Equal("georgiaOff", await ConflictAsync("/live-checks", Input(KeepMode.Follow)));
        Assert.Empty(await _app.GetAsync<LiveCheckDto[]>("/live-checks"));
        Assert.Equal(4, (await _app.GetAsync<FocusTargetDto[]>("/focus-targets")).Length); // and nothing is followed
    }

    [Fact]
    public async Task The_same_check_runs_once()
    {
        await CanReadCarsAsync();
        Assert.Equal(9, (await _app.SendAsync<LiveCheckEstimateDto>(Post, "/live-checks/estimate", Audis)).Pages);
        var check = await StartAsync(Input());
        Assert.Equal(("Audi", LiveCheckStatus.Queued, 9, "myauto", null), (check.Name, check.Status, check.PagesPlanned, Assert.Single(check.SourceCodes), check.FocusTargetId));
        Assert.Equal(["make"], check.Query.Filters.Keys); // written in one way
        Assert.Equal(check.Id, (await StartAsync(Input(), HttpStatusCode.OK)).Id);
        await SetAsync(check.Id, c => c.Status = LiveCheckStatus.Running);
        Assert.Equal(check.Id, (await StartAsync(Input(), HttpStatusCode.OK)).Id);
        var other = await StartAsync(Input(query: new("cars", new Dictionary<string, FilterValue> { ["make"] = new() { In = ["BMW"] } })));
        Assert.Equal([other.Id, check.Id], (await _app.GetAsync<LiveCheckDto[]>("/live-checks")).Select(c => c.Id));
        await SetAsync(check.Id, c => c.Status = LiveCheckStatus.Done);
        Assert.NotEqual(check.Id, (await StartAsync(Input())).Id);
    }

    [Fact]
    public async Task Save_and_follow_makes_the_target_at_once()
    {
        await CanReadCarsAsync();
        Assert.Equal(["refreshMinutes"], await _app.RefusedAsync(Post, "/live-checks", Input(KeepMode.Follow, 10_081)));
        Assert.Equal(["name"], await _app.RefusedAsync(Post, "/live-checks", Input() with { Name = "" }));
        var check = await StartAsync(Input(KeepMode.Follow, 120));
        var target = await _app.GetAsync<FocusTargetDto>($"/focus-targets/{check.FocusTargetId}");
        Assert.Equal(("Audi", 120, "cars", true), (target.Name, target.RefreshMinutes, target.CategoryCode, target.AlertsEnabled));
        Assert.Null((await StartAsync(Input(query: new("flats", new Dictionary<string, FilterValue>())))).FocusTargetId);
    }

    [Fact]
    public async Task A_check_can_be_stopped()
    {
        await CanReadCarsAsync();
        var check = await StartAsync(Input());
        var stopped = await _app.SendAsync<LiveCheckDto>(Post, $"/live-checks/{check.Id}/stop", new { });
        Assert.Equal((LiveCheckStatus.Stopped, Now, Now.AddHours(24)), (stopped.Status, stopped.FinishedAt!.Value, stopped.ExpiresAt!.Value)); // it had not begun

        var running = await StartAsync(Input());
        Assert.NotEqual(check.Id, running.Id);
        await SetAsync(running.Id, c => c.Status = LiveCheckStatus.Running);
        Assert.Equal(LiveCheckStatus.Running, (await _app.SendAsync<LiveCheckDto>(Post, $"/live-checks/{running.Id}/stop", new { })).Status); // after the page it reads now
        await using (var db = _app.Db())
            Assert.True((await db.LiveChecks.SingleAsync(c => c.Id == running.Id)).StopRequested);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/live-checks/999/stop", new { })).StatusCode);
    }

    [Fact]
    public async Task From_check_now_to_the_history()
    {
        _app.Sites.Answer = url => new Uri(url).Host switch
        {
            "nbg.gov.ge" => Ok(Fixture("nbg.json")),
            "api2.myauto.ge" => Ok(Fixture("myauto-list.json")),
            _ => throw new InvalidOperationException($"Unexpected request to {url}"),
        };
        await _app.SaveAsync(new ExchangeRate { Currency = "USD", ValidFrom = new(2026, 12, 1), GelPerUnit = 2.5m });
        await CanReadCarsAsync();
        await using (var db = _app.Db())
        {
            await db.FocusTargets.ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
            await db.Sources.Where(s => s.Code == SourceCodes.SsGe).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
            await db.Settings.ForEachAsync(s => s.Data = s.Data with { RotationEnabled = false });
            await db.SaveChangesAsync();
        }

        // Just this once: it is shown, and nothing of it is stored.
        var all = new ProductQuery("cars", new Dictionary<string, FilterValue>());
        var check = await StartAsync(Input(query: all));
        Assert.Equal("checkRunning", await ConflictAsync($"/live-checks/{check.Id}/keep", new KeepLiveCheckDto(60, true))); // not read yet
        await RunWorkerAsync();
        var result = await _app.GetAsync<LiveCheckResultDto>($"/live-checks/{check.Id}");
        Assert.Equal((LiveCheckStatus.Done, Now.AddHours(24).Date), (result.Check.Status, result.Check.ExpiresAt!.Value.Date));
        Assert.True(result.MatchCount > 0);
        Assert.Equal(0, (await _app.GetAsync<StatusDto>("/status")).ListingCount);

        // The customer keeps it.
        Assert.Equal(["refreshMinutes"], await _app.RefusedAsync(Post, $"/live-checks/{check.Id}/keep", new KeepLiveCheckDto(5, true)));
        var kept = await _app.SendAsync<LiveCheckDto>(Post, $"/live-checks/{check.Id}/keep", new KeepLiveCheckDto(60, true));
        Assert.Equal((KeepMode.Follow, null), (kept.Keep, kept.ExpiresAt));
        // Advice does not wait for the next reading of the new target, which may have no free page today.
        var calculate = new Job(JobKind.Recompute, Category: Categories.Cars);
        Assert.Equal(calculate, _app.Queue.Take());
        _app.Queue.Add(calculate);
        await RunWorkerAsync();
        var stored = await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?categoryCode=cars");
        Assert.Equal(result.MatchCount, stored.Total);
        Assert.All(stored.Items, l => Assert.NotNull(l.Valuation)); // with advice
        var target = await _app.GetAsync<FocusTargetDto>($"/focus-targets/{kept.FocusTargetId}");
        Assert.Equal((result.MatchCount, 0), (target.MatchCount, target.NewDealCount));

        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/live-checks/999/keep", new KeepLiveCheckDto(60, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/live-checks/999")).StatusCode);
    }

    [Fact]
    public async Task Results_that_have_expired_are_gone_also_before_they_are_deleted()
    {
        await CanReadCarsAsync();
        var check = await StartAsync(Input());
        await SetAsync(check.Id, c => (c.Status, c.ExpiresAt) = (LiveCheckStatus.Done, Now));
        Assert.Empty(await _app.GetAsync<LiveCheckDto[]>("/live-checks"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, $"/live-checks/{check.Id}")).StatusCode);
        Assert.Equal("resultsGone", await ConflictAsync($"/live-checks/{check.Id}/keep", new KeepLiveCheckDto(60, true)));
    }

    /// <summary>The interface has a sentence for each of these codes.</summary>
    private async Task<string?> ConflictAsync(string path, object body)
    {
        var answer = await _app.SendAsync(Post, path, body);
        Assert.Equal(HttpStatusCode.Conflict, answer.StatusCode);
        return (string?)JsonNode.Parse(await answer.Content.ReadAsStringAsync())!["code"];
    }

    private async Task RunWorkerAsync()
    {
        for (var i = 0; await _app.Runner.RunNextAsync(default); i++)
            Assert.True(i < 100, "The worker does not come to rest.");
    }

    // ---- export ----

    private async Task SaveVersionsAsync(params (string Title, DateTimeOffset SeenAt)[] versions) => await _app.SaveAsync([.. versions.Select((v, i) =>
    {
        var listing = new Listing
        {
            SourceCode = SourceCodes.MyMarket, ExternalId = $"{i}", Url = "https://example.test/1", Title = v.Title, Category = i == 0 ? Categories.Cars : Categories.General,
            CategoryCode = i == 0 ? "cars" : "chairs", DealType = DealType.Sale, Status = ListingStatus.Active, FirstSeen = v.SeenAt, LastSeen = v.SeenAt,
        };
        return new ListingVersion { Listing = listing, Title = v.Title, Category = listing.Category, CategoryCode = listing.CategoryCode, SeenAt = v.SeenAt, DealType = DealType.Sale };
    })]);

    private async Task<string[][]> ExportAsync(string path)
    {
        var response = await _app.SendAsync(Get, "/export/" + path);
        Assert.Equal((HttpStatusCode.OK, "text/csv"), (response.StatusCode, response.Content.Headers.ContentType!.MediaType));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        return [.. Encoding.UTF8.GetString(bytes[3..]).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r').Split(','))];
    }

    [Fact]
    public async Task Every_view_can_be_exported()
    {
        foreach (var name in AnalyticsViews.DayColumns.Keys)
            Assert.Contains(AnalyticsViews.DayColumns[name], Assert.Single(await ExportAsync(name + ".csv")));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/export/listings.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/export/price_history;drop.csv")).StatusCode);
        foreach (var wrong in new[] { "from=2026-12-02&to=2026-12-01", "from=yesterday", "category=boats'--" })
            Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(Get, "/export/price_history.csv?" + wrong)).StatusCode);
    }

    [Fact]
    public async Task An_export_holds_whole_tbilisi_days()
    {
        var midnight = new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero); // the second of December begins in Tbilisi
        await SaveVersionsAsync(("first", midnight.AddSeconds(-1)), ("second", midnight), ("third", midnight.AddDays(1).AddSeconds(-1)), ("old", midnight.AddDays(-29).AddSeconds(-1)));
        async Task<string[]> TitlesAsync(string query)
        {
            var rows = await ExportAsync("listing_changes.csv" + query);
            return [.. rows[1..].Select(r => r[Array.IndexOf(rows[0], "title")])];
        }
        Assert.Equal(["first", "second", "third"], await TitlesAsync("")); // the last 30 days with today
        Assert.Equal(["second", "third"], await TitlesAsync("?from=2026-12-02&to=2026-12-02"));
        Assert.Equal(["first"], await TitlesAsync("?category=cars"));
    }

    [Fact]
    public async Task A_title_is_never_run_as_a_formula()
    {
        (string Title, string Cell)[] titles =
            [("=HYPERLINK(1)", "'=HYPERLINK(1)"), ("+995 home", "'+995 home"), ("-50%", "'-50%"), ("@me", "'@me"), ("-50.5", "-50.5"), ("სკამი = კარგი", "სკამი = კარგი")];
        await SaveVersionsAsync([.. titles.Select(t => (t.Title, Now))]);
        var rows = await ExportAsync("listing_changes.csv");
        Assert.Equal(titles.Select(t => t.Cell).Order(), rows[1..].Select(r => r[Array.IndexOf(rows[0], "title")]).Order());
    }
}
