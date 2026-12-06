using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>"Check now" (docs/TECHNICAL.md, section 4.13).</summary>
public class LiveCheckTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly (string, string) Furniture = ("50", "ავეჯი"), Chairs = ("51", "სკამები"), Sofas = ("52", "დივნები");

    private static ProductQuery Query(string code, Dictionary<string, FilterValue>? filters = null) => new(code, filters ?? []);

    private static ProductQuery Toyota => Query("cars", new() { ["make"] = new() { In = ["Toyota"] } });

    /// <summary>What the API writes.</summary>
    private static async Task<int> StartAsync(SiteHarness harness, ProductQuery query, KeepMode keep = KeepMode.Once)
    {
        var estimate = await EstimateAsync(harness, query);
        int? target = keep == KeepMode.Follow ? await harness.NodeTargetAsync(query.CategoryCode, new(query.Filters)) : null;
        await using var db = harness.Db();
        var check = new LiveCheck
        {
            Name = "test", CategoryCode = query.CategoryCode, Filters = new(query.Filters), Keep = keep, Status = LiveCheckStatus.Queued,
            SourceCodes = [.. estimate.Sites.Where(s => s.Pages > 0).Select(s => s.SourceCode)], PagesPlanned = estimate.Pages,
            CreatedAt = harness.Clock.GetUtcNow(), FocusTargetId = target,
        };
        db.Add(check);
        await db.SaveChangesAsync();
        return check.Id;
    }

    private static Task<LiveCheckEstimateDto> EstimateAsync(SiteHarness harness, ProductQuery query) =>
        harness.UseAsync<ILiveCheckService, LiveCheckEstimateDto>(s => s.EstimateAsync(query, default));

    private static async Task<LiveCheck> RunAsync(SiteHarness harness, int id)
    {
        await harness.UseAsync<ILiveCheckService, CollectionResult>(s => s.RunAsync(id, default));
        await using var db = harness.Db();
        return await db.LiveChecks.SingleAsync(c => c.Id == id);
    }

    private static Task<int?> KeepAsync(SiteHarness harness, int id) => harness.UseAsync<ILiveCheckService, int?>(s => s.KeepAsync(id, 120, true, default));

    private static Task DeleteExpiredAsync(SiteHarness harness) =>
        harness.UseAsync<ILiveCheckService, bool>(async s => { await s.DeleteExpiredAsync(default); return true; });

    [Fact]
    public async Task The_estimate_names_pages_seconds_and_reasons_and_asks_no_site()
    {
        await using var harness = await CreateAsync(database);
        await harness.LimitAsync(SourceCodes.SsGe, 10);
        var flats = await EstimateAsync(harness, Query("flats"));
        var ss = flats.Sites.Single(s => s.SourceCode == SourceCodes.SsGe);
        var myhome = flats.Sites.Single(s => s.SourceCode == SourceCodes.MyHome);
        Assert.Equal((4, 4, 10, null), (ss.Pages, ss.PagesLeftToday, ss.DailyPageLimit, ss.Reason));
        Assert.Equal((10, null), (myhome.Pages, myhome.Reason)); // liveCheckMaxPages
        Assert.Equal(14, flats.Pages);
        Assert.Equal((int)Math.Ceiling(4 * (60 * 1.25 + 2) + 10 * (3 * 1.25 + 2)), flats.Seconds);

        await using (var db = harness.Db())
        {
            await db.Sources.Where(s => s.Code == SourceCodes.SsGe).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, Start));
            await db.Sources.Where(s => s.Code == SourceCodes.MyHome).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
        }
        flats = await EstimateAsync(harness, Query("flats"));
        Assert.Equal((0, 0), (flats.Pages, flats.Seconds));
        Assert.Equal(["off", "stopped"], flats.Sites.Select(s => s.Reason).Order());
        Assert.Equal([(SourceCodes.MyMarket, "categoryUnknown"), (SourceCodes.Gancxadebebi, "off")], (await EstimateAsync(harness, Query("laptops"))).Sites.Select(s => (s.SourceCode, s.Reason!)));
        await harness.LimitAsync(SourceCodes.MyAuto, 0);
        Assert.Equal([(SourceCodes.MyAuto, "dailyLimit"), (SourceCodes.AutoPapa, "off")], (await EstimateAsync(harness, Toyota)).Sites.Select(s => (s.SourceCode, s.Reason!)));
        Assert.Empty(harness.Sent);
    }

    [Fact]
    public async Task New_listings_stay_in_the_check_and_known_ones_go_on_with_their_history()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        await harness.FocusAsync(await harness.ToyotaAsync());
        harness.Clock.Advance(TimeSpan.FromHours(1));
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1, Price: 9000), new Car(2, Price: 8000)));
        var check = await RunAsync(harness, await StartAsync(harness, Toyota));
        Assert.Equal((LiveCheckStatus.Done, null, 1, 2, 1, null), (check.Status, check.CurrentSource, check.PagesRead, check.ListingsRead, check.NewCount, check.Problem));
        Assert.Equal(check.StartedAt!.Value.AddHours(24), check.ExpiresAt);

        await using var db = harness.Db();
        var known = await db.Listings.Include(l => l.Snapshots).SingleAsync(); // the new one is in no other table
        Assert.Equal(("1", 9000m, 2), (known.ExternalId, known.Price, known.Snapshots.Count));
        Assert.Equal(1, await db.ListingVersions.CountAsync());
        var rows = await db.LiveCheckListings.OrderBy(l => l.ExternalId).ToListAsync();
        Assert.Equal((known.Id, null), (rows[0].ListingId, rows[0].Data));
        Assert.Null(rows[1].ListingId);
        Assert.Equal((8000m, "USD", 20000m, 8000m, new DateOnly(2026, 12, 2), "cars", "Toyota"),
            (rows[1].Data!.Price, rows[1].Data!.Currency, rows[1].Data!.PriceGel, rows[1].Data!.PriceUsd, rows[1].Data!.RateDay, rows[1].Data!.CategoryCode, rows[1].Data!.Attributes.Make));
        var run = (await harness.RunsAsync())[^1];
        Assert.Equal((RunKind.LiveCheck, RunStatus.Ok, "cars"), (run.Kind, run.Status, run.CategoryCode));
    }

    [Fact]
    public async Task It_reads_the_similar_ones_too_and_ends_when_two_pages_bring_none()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => Ok(CarPage(PageOf(r), 50, 500, new Car(PageOf(r), Make: PageOf(r) is 1 or 3 ? "Toyota" : "Honda")));
        var query = Query("cars", new() { ["make"] = new() { In = ["Toyota"] }, ["price"] = new() { Max = 5, Currency = "USD" } });
        var check = await RunAsync(harness, await StartAsync(harness, query));
        Assert.Equal([1, 2, 3, 4, 5], harness.Sent.Select(r => PageOf(r)));
        Assert.DoesNotContain("Price", harness.Sent[0].Url); // the normal price needs the expensive ones as well
        Assert.Equal((LiveCheckStatus.Done, 5), (check.Status, check.PagesRead));
    }

    [Fact]
    public async Task Categories_of_one_site_share_its_pages()
    {
        await using var harness = await CreateAsync(database);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("51", "chairs"), ("52", "sofas"));
        await harness.SettingsAsync(new AppSettings { LiveCheckMaxPages = 3 });
        var id = 0;
        harness.Answer = r => Ok(GoodsPage(9, new Goods(++id, "test", Furniture, CatId(r) == 51 ? Chairs : Sofas)));
        var check = await RunAsync(harness, await StartAsync(harness, Query("furniture")));
        Assert.Equal([51, 51, 52], harness.Sent.Select(CatId));
        Assert.Equal((3, LiveCheckStatus.Done), (check.PagesRead, check.Status));
        Assert.Equal(["chairs", "sofas"], (await harness.RunsAsync()).Select(r => r.CategoryCode));
        await using var db = harness.Db();
        Assert.Equal(["chairs", "chairs", "sofas"], (await db.LiveCheckListings.ToListAsync()).Select(l => l.Data!.CategoryCode).Order());
    }

    [Fact]
    public async Task Laptops_never_read_phones()
    {
        await using var harness = await CreateAsync(database);
        var check = await RunAsync(harness, await StartAsync(harness, Query("laptops")));
        Assert.Equal((LiveCheckStatus.Failed, 0), (check.Status, check.PagesRead));
        Assert.Empty(harness.Sent);
    }

    [Fact]
    public async Task The_customer_can_stop_it_between_two_pages()
    {
        await using var harness = await CreateAsync(database);
        var id = await StartAsync(harness, Toyota);
        harness.Answer = r =>
        {
            using var db = harness.Db();
            var running = db.LiveChecks.Single();
            Assert.Equal((LiveCheckStatus.Running, SourceCodes.MyAuto, PageOf(r) - 1), (running.Status, running.CurrentSource, running.PagesRead)); // progress
            running.StopRequested = PageOf(r) == 2;
            db.SaveChanges();
            return Ok(CarPage(PageOf(r), 50, 500, new Car(PageOf(r))));
        };
        var check = await RunAsync(harness, id);
        Assert.Equal((LiveCheckStatus.Stopped, 2, 2), (check.Status, check.PagesRead, harness.Sent.Count));
        Assert.NotNull(check.FinishedAt);
    }

    [Theory]
    [InlineData("refused", 1, LiveCheckStatus.Done)]
    [InlineData("failed", 1, LiveCheckStatus.Done)]
    [InlineData("refused", 0, LiveCheckStatus.Failed)]
    [InlineData("failed", 0, LiveCheckStatus.Failed)]
    [InlineData("dailyLimit", 1, LiveCheckStatus.Done)]
    public async Task It_says_why_a_site_did_not_give_everything(string problem, int goodPages, LiveCheckStatus status)
    {
        await using var harness = await CreateAsync(database);
        if (problem == "dailyLimit")
            await harness.LimitAsync(SourceCodes.MyAuto, 3); // two pages for live checks
        harness.Answer = r => PageOf(r) <= goodPages || problem == "dailyLimit" ? Ok(CarPage(PageOf(r), 50, 500, new Car(PageOf(r))))
            : new HttpResponseMessage(problem == "refused" ? HttpStatusCode.Forbidden : HttpStatusCode.BadGateway);
        var check = await RunAsync(harness, await StartAsync(harness, Toyota));
        Assert.Equal((status, problem), (check.Status, check.Problem));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task When_the_app_closes_during_a_check_it_says_so(int goodPages)
    {
        await using var harness = await CreateAsync(database);
        var id = await StartAsync(harness, Toyota);
        using var closing = new CancellationTokenSource();
        harness.Answer = r =>
        {
            if (PageOf(r) > goodPages)
                closing.Cancel();
            closing.Token.ThrowIfCancellationRequested();
            return Ok(CarPage(PageOf(r), 50, 500, new Car(PageOf(r))));
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => harness.UseAsync<ILiveCheckService, CollectionResult>(s => s.RunAsync(id, closing.Token)));
        await using var db = harness.Db();
        var check = await db.LiveChecks.SingleAsync(c => c.Id == id);
        Assert.Equal((LiveCheckStatus.Failed, "appClosed", goodPages), (check.Status, check.Problem, check.PagesRead));
    }

    [Fact]
    public async Task A_site_that_asks_to_slow_down_is_named_so()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.SsGe);
        harness.Answer = _ => Ok(SsGePage(1600, [1, 2], rateLimited: true));
        var check = await RunAsync(harness, await StartAsync(harness, Query("flats")));
        Assert.Equal((LiveCheckStatus.Done, "rateLimited", 2), (check.Status, check.Problem, check.ListingsRead));
    }

    [Fact]
    public async Task With_save_and_follow_everything_is_stored_at_once()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)));
        var check = await RunAsync(harness, await StartAsync(harness, Toyota, KeepMode.Follow));
        Assert.Equal((2, null), (check.NewCount, check.ExpiresAt));
        await using var db = harness.Db();
        Assert.Equal(2, await db.Listings.CountAsync());
        Assert.All(await db.LiveCheckListings.ToListAsync(), l => Assert.True(l.ListingId > 0 && l.Data is null));
        Assert.Equal(check.FocusTargetId, (await db.CollectionRuns.SingleAsync()).FocusTargetId);
    }

    [Fact]
    public async Task Keeping_moves_the_listings_into_the_history_once_with_the_time_they_were_seen()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)));
        var id = await StartAsync(harness, Toyota);
        var seenAt = (await RunAsync(harness, id)).FinishedAt;
        harness.Clock.Advance(TimeSpan.FromHours(5));
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(2, Price: 7000)));
        await harness.FocusAsync(await harness.ToyotaAsync()); // the app met one of them itself meanwhile

        var target = await KeepAsync(harness, id);
        Assert.NotNull(target);
        Assert.Equal(target, await KeepAsync(harness, id)); // pressed twice
        await using var db = harness.Db();
        var listings = await db.Listings.Include(l => l.Snapshots).OrderBy(l => l.ExternalId).ToListAsync();
        Assert.Equal(2, listings.Count);
        Assert.True(listings[0].FirstSeen <= seenAt && listings[0].LastSeen == listings[0].FirstSeen);
        var first = Assert.Single(listings[0].Snapshots);
        Assert.Equal((SnapshotReason.First, 25000m, new DateOnly(2026, 12, 2), listings[0].FirstSeen), (first.Reason, first.PriceGel, first.RateDay, first.SeenAt));
        Assert.Equal((7000m, 1), (listings[1].Price, listings[1].Snapshots.Count)); // the newer sighting stays
        Assert.Equal(2, await db.ListingVersions.CountAsync());
        Assert.All(await db.LiveCheckListings.ToListAsync(), l => Assert.True(l.ListingId > 0 && l.Data is null));
        var check = await db.LiveChecks.SingleAsync();
        Assert.Equal((KeepMode.Follow, null, target), (check.Keep, check.ExpiresAt, check.FocusTargetId));
        Assert.Equal((120, true, "cars"), await db.FocusTargets.Where(t => t.Id == target).Select(t => new ValueTuple<int, bool, string?>(t.RefreshMinutes, t.AlertsEnabled, t.CategoryCode)).SingleAsync());
    }

    [Fact]
    public async Task Results_that_are_not_kept_are_gone_after_a_day()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        var once = await StartAsync(harness, Toyota);
        await RunAsync(harness, once);
        var kept = await StartAsync(harness, Toyota);
        await RunAsync(harness, kept);
        await KeepAsync(harness, kept);
        harness.Clock.Advance(TimeSpan.FromHours(23));
        await DeleteExpiredAsync(harness);
        Assert.Equal(2, await CountAsync());
        harness.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Null(await KeepAsync(harness, once)); // too late, also before they are deleted
        await DeleteExpiredAsync(harness);
        await using var db = harness.Db();
        Assert.Equal(kept, (await db.LiveChecks.SingleAsync()).Id);
        Assert.Equal(kept, (await db.LiveCheckListings.SingleAsync()).LiveCheckId);
        Assert.Null(await KeepAsync(harness, once));

        async Task<int> CountAsync()
        {
            await using var count = harness.Db();
            return await count.LiveChecks.CountAsync();
        }
    }

    [Fact]
    public async Task The_same_choice_of_the_last_half_hour_is_offered_again()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        Assert.Null((await EstimateAsync(harness, Toyota)).Recent);
        var id = await StartAsync(harness, Toyota);
        Assert.Null((await EstimateAsync(harness, Toyota)).Recent); // not finished
        await RunAsync(harness, id);
        Assert.Equal(id, (await EstimateAsync(harness, Toyota)).Recent?.Id);
        Assert.Null((await EstimateAsync(harness, Query("cars"))).Recent);
        harness.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Null((await EstimateAsync(harness, Toyota)).Recent);
    }

    [Fact]
    public async Task A_check_runs_only_once()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        var id = await StartAsync(harness, Toyota);
        await RunAsync(harness, id);
        await RunAsync(harness, id);
        Assert.Single(harness.Sent);
    }
}
