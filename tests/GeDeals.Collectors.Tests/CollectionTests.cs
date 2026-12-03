using System.Net;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Focus runs, snapshots, sweeps and removal with the real services on PostgreSQL.</summary>
public class CollectionTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static Car[] Cars(int firstId, int count, bool promoted = false) =>
        Enumerable.Range(firstId, count).Select(id => new Car(id, Promoted: promoted)).ToArray();

    private static async Task<Listing> ListingAsync(SiteHarness harness, int id)
    {
        await using var db = harness.Db();
        return await db.Listings.Include(l => l.Snapshots.OrderBy(s => s.SeenAt)).SingleAsync(l => l.ExternalId == id.ToString());
    }

    private static string Reasons(Listing listing) => string.Join(",", listing.Snapshots.Select(s => s.Reason));

    // ---- snapshots ----

    [Fact]
    public async Task Snapshot_only_on_change_and_as_heartbeat()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        async Task SeeAsync(Car car)
        {
            harness.Answer = _ => Ok(CarPage(1, 1, 1, car));
            await harness.FocusAsync(target);
            harness.Clock.Advance(TimeSpan.FromHours(1));
        }

        await SeeAsync(new Car(1));
        var first = await ListingAsync(harness, 1);
        Assert.Equal("First", Reasons(first));
        var snapshot = first.Snapshots[0];
        Assert.Equal((10000m, "USD", 25000m, 10000m, new DateOnly(2026, 12, 2)),
            (snapshot.Price, snapshot.Currency, snapshot.PriceGel, snapshot.PriceUsd, snapshot.RateDay));

        await SeeAsync(new Car(1, Views: 99, Bumped: "2026-12-02 11:00:00")); // only views and bump date
        var bumped = await ListingAsync(harness, 1);
        Assert.Equal("First", Reasons(bumped));
        Assert.Equal((99, first.FirstSeen), (bumped.Views, bumped.FirstSeen));
        Assert.True(bumped.LastSeen > first.LastSeen);

        await SeeAsync(new Car(1, Price: 9500));
        await SeeAsync(new Car(1, Price: 9500, Promoted: true));
        await SeeAsync(new Car(1, Price: 1, Promoted: true)); // "no price"
        var changed = await ListingAsync(harness, 1);
        Assert.Equal("First,Change,Change,Change", Reasons(changed));
        Assert.Equal([10000m, 9500m, 9500m, null], changed.Snapshots.Select(s => s.Price));
        Assert.Equal((null, null, null, null), (changed.Currency, changed.PriceGel, changed.PriceUsd, changed.Snapshots[3].RateDay));

        harness.Clock.Advance(TimeSpan.FromHours(24));
        await SeeAsync(new Car(1, Price: 1, Promoted: true));
        await SeeAsync(new Car(1, Price: 1, Promoted: true));
        Assert.Equal("First,Change,Change,Change,Heartbeat", Reasons(await ListingAsync(harness, 1)));
    }

    [Fact]
    public async Task An_exchange_rate_move_is_not_a_price_change()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        await harness.FocusAsync(target);

        harness.Clock.Advance(TimeSpan.FromHours(20)); // the next Tbilisi day
        await using (var db = harness.Db())
        {
            db.ExchangeRates.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 3), GelPerUnit = 2.7m });
            db.ExchangeRates.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 4), GelPerUnit = 9m }); // tomorrow: not used yet
            await db.SaveChangesAsync();
        }
        var run = await harness.FocusAsync(target);
        var listing = await ListingAsync(harness, 1);
        Assert.Equal(0, run.ChangedCount);
        Assert.Equal("First", Reasons(listing));
        Assert.Equal((27000m, 25000m), (listing.PriceGel, listing.Snapshots[0].PriceGel)); // the old snapshot keeps its rate
    }

    [Fact]
    public async Task Without_an_exchange_rate_nothing_is_requested()
    {
        await using var harness = await CreateAsync(database, withRates: false);
        var run = await harness.FocusAsync(await harness.ToyotaAsync());
        Assert.Equal((RunStatus.Failed, 0), (run.Status, harness.Sent.Count));
        Assert.Contains("no exchange rate", run.Error);
    }

    // ---- focus runs ----

    [Fact]
    public async Task Focus_run_skips_the_vip_block_and_stops_after_15_unchanged()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        var vip = Cars(1, 20, promoted: true);
        var ordinary = Cars(100, 40);
        HttpResponseMessage Pages(SentRequest r, Car[] all) =>
            Ok(CarPage(PageOf(r), 3, all.Length, all.Skip((PageOf(r) - 1) * 20).Take(20).ToArray()));

        harness.Answer = r => Pages(r, [.. vip, .. ordinary]);
        var first = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Ok, StopReason.EndOfResults, 3, 60, 60), (first.Status, first.StopReason, first.PagesFetched, first.ItemsSeen, first.NewCount));
        Assert.False(first.Complete);

        // Everything is known. The VIP page alone (20 unchanged) must not stop the run, the second page does.
        var second = await harness.FocusAsync(target);
        Assert.Equal((StopReason.UnchangedRun, 2, 0), (second.StopReason, second.PagesFetched, second.NewCount));

        // A bumped listing in the middle starts the count again: 10 unchanged, 1 bumped, 9 unchanged, then the third page.
        ordinary[10] = ordinary[10] with { Bumped = "2026-12-02 12:00:00" };
        var third = await harness.FocusAsync(target);
        Assert.Equal((3, 0), (third.PagesFetched, third.ChangedCount));
    }

    [Fact]
    public async Task Focus_run_stops_at_the_page_cap_and_never_removes()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(999)));
        await harness.FocusAsync(target);

        harness.Answer = r => Ok(CarPage(PageOf(r), 50, 1500, Cars(PageOf(r) * 1000, 30)));
        for (var i = 0; i < 3; i++)
        {
            var run = await harness.FocusAsync(target);
            Assert.Equal((RunStatus.Ok, 0), (run.Status, run.RemovedCount));
        }
        Assert.Equal(1 + 5 + 1 + 1, harness.Sent.Count); // new listings: 5 pages. Then 30 unchanged on page 1
        var missing = await ListingAsync(harness, 999);
        Assert.Equal((ListingStatus.Active, 0), (missing.Status, missing.MissedSweeps));
        await using var db = harness.Db();
        Assert.NotNull((await db.FocusTargets.SingleAsync(t => t.Id == target)).LastFocusRunAt);
    }

    [Fact]
    public async Task Listings_outside_the_filters_are_stored_too()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2, Make: "Lexus")));
        Assert.Equal(2, (await harness.FocusAsync(await harness.ToyotaAsync())).NewCount);
        await using var db = harness.Db();
        Assert.Equal(["Lexus", "Toyota"], (await db.CatalogOptions.Where(o => o.Field == "make").Select(o => o.Value).ToListAsync()).Order());
        Assert.Equal("41", (await db.CatalogOptions.SingleAsync(o => o.Value == "Toyota")).SourceValue);
    }

    [Fact]
    public async Task Items_that_cannot_be_read_are_skipped_and_counted()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)).Replace("\"car_id\":2,", ""));
        var run = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Ok, 1, "1 items could not be read."), (run.Status, run.NewCount, run.Error));

        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)).Replace("\"price\"", "\"cost\""));
        var failed = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Failed, StopReason.Error, "The answer had an unexpected format. Page 1."), (failed.Status, failed.StopReason, failed.Error));
    }

    // ---- sweeps ----

    /// <summary>Pages of 10 cars; changed by the tests between sweeps.</summary>
    private static Func<SentRequest, HttpResponseMessage> Site(List<Car> cars, int? total = null) => r =>
        Ok(CarPage(PageOf(r), (cars.Count + 9) / 10, total ?? cars.Count, cars.Skip((PageOf(r) - 1) * 10).Take(10).ToArray()));

    [Fact]
    public async Task Capped_sweep_rolls_over_several_days_and_never_marks_anything_removed()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 2 });
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(999)));
        await harness.FocusAsync(target);
        harness.Sent.Clear();

        harness.Answer = Site([.. Cars(1, 50)]);
        for (var day = 0; day < 6; day++) // two passes of 3 days: pages 1-2, 3-4, 5
        {
            var run = await harness.SweepAsync(target);
            Assert.Equal((RunStatus.Ok, false, 0), (run.Status, run.Complete, run.RemovedCount));
            Assert.Equal(day % 3 == 2 ? StopReason.EndOfResults : StopReason.PageCap, run.StopReason);
            Assert.Equal((day % 3 * 2 + 1, 5), (run.FirstPage, run.TotalPages));

            var again = await harness.CallAsync(s => s.SweepFocusTargetAsync(target, default)); // today's pages are used, or the pass is done
            Assert.Empty(again.RunIds);
            harness.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal([1, 2, 3, 4, 5, 1, 2, 3, 4, 5], harness.Sent.Select(r => PageOf(r)));

        var missing = await ListingAsync(harness, 999);
        Assert.Equal((ListingStatus.Active, 0), (missing.Status, missing.MissedSweeps));
        await using var db = harness.Db();
        var state = await db.SweepStates.SingleAsync();
        Assert.Equal((1, 5, 50), (state.NextPage, state.TotalPages, state.TotalCount));
        Assert.NotNull(state.LastFullPassAt);
    }

    [Fact]
    public async Task Removed_after_two_complete_sweeps_in_a_row_and_active_again_when_seen()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        var cars = Cars(1, 25).ToList();
        harness.Answer = Site(cars);
        Assert.True((await harness.SweepAsync(target)).Complete);

        async Task<Listing> NextDayAsync()
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            await harness.SweepAsync(target);
            return await ListingAsync(harness, 7);
        }

        var gone = cars[6];
        cars.Remove(gone);
        Assert.Equal((ListingStatus.Active, 1), ((await NextDayAsync()) is var l1 ? (l1.Status, l1.MissedSweeps) : default));
        cars.Add(gone);
        Assert.Equal(0, (await NextDayAsync()).MissedSweeps); // seen again: the count starts at 0
        cars.Remove(gone);
        Assert.Equal(1, (await NextDayAsync()).MissedSweeps);
        var removed = await NextDayAsync();
        Assert.Equal((ListingStatus.Removed, ListingStatus.Removed), (removed.Status, removed.Snapshots[^1].Status));
        Assert.Equal(SnapshotReason.Change, removed.Snapshots[^1].Reason);
        Assert.NotNull(removed.RemovedAt);
        Assert.Equal(ListingStatus.Active, (await ListingAsync(harness, 8)).Status);

        cars.Add(gone);
        var back = await NextDayAsync();
        Assert.Equal((ListingStatus.Active, null, SnapshotReason.Change), (back.Status, back.RemovedAt, back.Snapshots[^1].Reason));
    }

    [Fact]
    public async Task A_sweep_that_saw_too_few_listings_or_failed_is_not_complete()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = Site([.. Cars(1, 20)], total: 30);
        var tooFew = await harness.SweepAsync(target);
        Assert.Equal((StopReason.EndOfResults, false), (tooFew.StopReason, tooFew.Complete));

        harness.Clock.Advance(TimeSpan.FromDays(1));
        harness.Answer = r => PageOf(r) == 1 ? Ok(CarPage(1, 2, 20, Cars(1, 10))) : new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var failed = await harness.SweepAsync(target);
        Assert.Equal((RunStatus.Partial, StopReason.Error, false, "HTTP 500. Page 2."), (failed.Status, failed.StopReason, failed.Complete, failed.Error));
        Assert.Equal(0, (await ListingAsync(harness, 15)).MissedSweeps);

        harness.Clock.Advance(TimeSpan.FromDays(1));
        harness.Answer = Site([.. Cars(1, 20)]);
        Assert.Equal(2, (await harness.SweepAsync(target)).FirstPage); // continues after the last saved page
    }

    [Fact]
    public async Task A_complete_sweep_touches_only_its_own_segment()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2, Make: "Lexus")));
        await harness.FocusAsync(await harness.TargetAsync(Categories.Cars, [SourceCodes.MyAuto]));
        harness.Clock.Advance(TimeSpan.FromMinutes(5));

        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(3)));
        Assert.True((await harness.SweepAsync(await harness.ToyotaAsync())).Complete);
        Assert.Equal((1, 0), ((await ListingAsync(harness, 1)).MissedSweeps, (await ListingAsync(harness, 2)).MissedSweeps));
    }

    [Fact]
    public async Task Sweep_ignores_price_and_year_and_restarts_when_the_segment_changes()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 1 });
        var target = await harness.TargetAsync(Categories.Cars, [SourceCodes.MyAuto], new()
        {
            ["make"] = new() { In = ["Toyota"] }, ["year"] = new() { Min = 2018 }, ["price"] = new() { Max = 9000, Currency = "USD" },
        });
        harness.Answer = Site([.. Cars(1, 30)]);
        await harness.SweepAsync(target);
        Assert.EndsWith("?SortOrder=1&Mans=41&Page=1", harness.Sent[0].Url);

        async Task ChangeAsync(string key, FilterValue value)
        {
            await using var db = harness.Db();
            (await db.FocusTargets.SingleAsync(t => t.Id == target)).Filters[key] = value;
            await db.SaveChangesAsync();
            harness.Clock.Advance(TimeSpan.FromDays(1));
        }
        await ChangeAsync("year", new() { Min = 2020 });
        Assert.Equal(2, (await harness.SweepAsync(target)).FirstPage);
        await ChangeAsync("make", new() { In = ["Lexus"] });
        Assert.Equal(1, (await harness.SweepAsync(target)).FirstPage);
        Assert.Contains("Mans=23", harness.Sent[^1].Url);
    }

    [Fact]
    public async Task Two_sources_share_the_daily_pages()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 4 });
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome, SourceCodes.SsGe]);
        var id = 1000;
        harness.Answer = r => Ok(r.Url.Contains("ss.ge")
            ? Renumber(Fixture("ssge-list.html").Replace("\"initialTotalApplicationCount\": 5", "\"initialTotalApplicationCount\": 1600"), "\"applicationId\": ", ref id)
            : Renumber(Fixture("myhome-list.html"), "\"id\": ", ref id));
        var result = await harness.CallAsync(s => s.SweepFocusTargetAsync(target, default));

        await using var db = harness.Db();
        var runs = await db.CollectionRuns.OrderBy(r => r.SourceCode).ToListAsync();
        Assert.Equal(2, result.RunIds.Count);
        Assert.Equal([(SourceCodes.MyHome, 2, null), (SourceCodes.SsGe, 2, 100)], runs.Select(r => (r.SourceCode, r.PagesFetched, r.TotalPages)));
        Assert.All(runs, r => Assert.Equal(StopReason.PageCap, r.StopReason));
    }

    private static string Renumber(string body, string marker, ref int id)
    {
        var parts = body.Split(marker);
        for (var i = 1; i < parts.Length; i++)
            parts[i] = ++id + parts[i].TrimStart("0123456789".ToCharArray());
        return string.Join(marker, parts);
    }

    [Fact]
    public async Task Without_a_total_the_sweep_ends_at_a_page_without_new_listings()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome]);
        harness.Answer = _ => Ok(Fixture("myhome-list.html"));
        var run = await harness.SweepAsync(target);
        Assert.Equal((StopReason.EndOfResults, 2, null), (run.StopReason, run.PagesFetched, run.TotalPages));
    }

    [Fact]
    public async Task The_last_part_of_a_capped_sweep_is_not_complete_when_the_site_gives_no_total()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 2 });
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome]);
        harness.Answer = r =>
        {
            var id = Math.Min(PageOf(r, "page="), 3) * 1000; // page 4 repeats page 3: the end
            return Ok(Renumber(Fixture("myhome-list.html"), "\"id\": ", ref id));
        };
        for (var day = 0; day < 6; day++)
        {
            var run = await harness.SweepAsync(target);
            Assert.Equal((day % 2 == 0 ? StopReason.PageCap : StopReason.EndOfResults, false, 0), (run.StopReason, run.Complete, run.RemovedCount));
            harness.Clock.Advance(TimeSpan.FromDays(1));
        }
        await using var db = harness.Db();
        Assert.Equal(12, await db.Listings.CountAsync(l => l.Status == ListingStatus.Active && l.MissedSweeps == 0));
    }

    [Fact]
    public async Task Two_targets_with_the_same_segment_count_one_miss_a_day()
    {
        await using var harness = await CreateAsync(database);
        var first = await harness.ToyotaAsync();
        var second = await harness.ToyotaAsync();
        async Task SweepBothAsync(params Car[] cars)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            harness.Answer = Site([.. cars]);
            Assert.True((await harness.SweepAsync(first)).Complete);
            Assert.True((await harness.SweepAsync(second)).Complete);
        }
        await SweepBothAsync(Cars(1, 5));
        await SweepBothAsync(Cars(1, 4)); // 5 is not in the results on one day only
        var missing = await ListingAsync(harness, 5);
        Assert.Equal((ListingStatus.Active, 1), (missing.Status, missing.MissedSweeps));
        await SweepBothAsync(Cars(1, 4));
        Assert.Equal(ListingStatus.Removed, (await ListingAsync(harness, 5)).Status);
    }

    private const string NothingNew = "The site returned nothing new although more results should follow.";

    [Fact]
    public async Task Without_a_total_a_full_page_followed_by_nothing_is_not_the_end()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome]);
        var flats = Enumerable.Range(1, 60).ToList(); // two full pages of 24, and 12
        var broken = false;
        harness.Answer = r => Ok(MyHomePage(broken && PageOf(r, "page=") > 1 ? [] : flats.Skip((PageOf(r, "page=") - 1) * 24).Take(24)));
        var first = await harness.SweepAsync(target);
        Assert.Equal((RunStatus.Ok, true, 60), (first.Status, first.Complete, first.NewCount)); // a short page and then nothing is the end

        broken = true;
        for (var day = 0; day < 4; day++)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            var run = await harness.SweepAsync(target);
            Assert.Equal((false, 0), (run.Complete, run.RemovedCount));
            if (day == 0)
                Assert.Equal((RunStatus.Partial, NothingNew + " Page 2."), (run.Status, run.Error));
        }
        await using var db = harness.Db();
        Assert.Equal(60, await db.Listings.CountAsync(l => l.Status == ListingStatus.Active && l.MissedSweeps == 0));
    }

    [Fact]
    public async Task An_empty_page_before_the_announced_end_is_an_error_and_no_full_pass()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]);
        harness.Answer = r => Ok(SsGePage(1600, PageOf(r, "page=") == 3 ? [] : Enumerable.Range(PageOf(r, "page=") * 100, 16)));
        async Task<SweepState> NextDayAsync(RunStatus status)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            var run = await harness.SweepAsync(target);
            Assert.Equal((status, NothingNew + " Page 3."), (run.Status, run.Error));
            await using var db = harness.Db();
            return await db.SweepStates.SingleAsync();
        }

        var state = await NextDayAsync(RunStatus.Partial);
        Assert.Equal((3, null), (state.NextPage, state.LastFullPassAt)); // the same page is tried again
        var started = state.PassStartedAt;
        state = await NextDayAsync(RunStatus.Failed);
        Assert.Equal((1, null), (state.NextPage, state.LastFullPassAt)); // still nothing: from the start, instead of staying here for ever
        Assert.True(state.PassStartedAt > started);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_rate_limited_page_without_listings_stops_the_site_and_keeps_the_position(bool withList)
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 2 });
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]);
        harness.Answer = r => Ok(SsGePage(1600, Enumerable.Range(PageOf(r, "page=") * 100, 16)));
        await harness.SweepAsync(target);
        harness.Clock.Advance(TimeSpan.FromDays(1));

        harness.Answer = _ => Ok(SsGePage(null, withList ? [] : null, rateLimited: true));
        Assert.Equal(RunStatus.Blocked, (await harness.SweepAsync(target)).Status);
        await using var db = harness.Db();
        Assert.NotNull((await db.Sources.SingleAsync(s => s.Code == SourceCodes.SsGe)).BlockedAt);
        var state = await db.SweepStates.SingleAsync();
        Assert.Equal((3, null), (state.NextPage, state.LastFullPassAt));
    }

    [Fact]
    public async Task Electronics_without_a_subcategory_means_phones()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(Fixture("mymarket-list.json"));
        await harness.SweepAsync(await harness.TargetAsync(Categories.Electronics, [SourceCodes.MyMarket]));
        Assert.Contains("\"CatID\":69", Assert.Single(harness.Sent).Body);
        await using var db = harness.Db();
        Assert.Contains(MyMarketConnector.Phones, System.Text.RegularExpressions.Regex.Unescape((await db.SweepStates.SingleAsync()).ScopeKey));
    }

    // ---- direct checks ----

    [Fact]
    public async Task Direct_checks_remove_only_on_404_and_respect_the_daily_limit()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { DirectChecksPerSourcePerDay = 3 });
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 5, Cars(900001, 5)));
        await harness.FocusAsync(target);
        await using (var db = harness.Db())
        {
            var fifth = await db.Listings.SingleAsync(l => l.ExternalId == "900005");
            db.Flips.Add(new Flip { Title = "test", Category = Categories.Cars, ListingId = fifth.Id });
            await db.SaveChangesAsync();
        }

        harness.Clock.Advance(TimeSpan.FromDays(2));
        Assert.Empty((await harness.CallAsync(s => s.CheckMissingListingsAsync(default))).RunIds); // seen less than 3 days ago
        harness.Clock.Advance(TimeSpan.FromDays(2));
        harness.Sent.Clear();
        harness.Answer = r => r.Url.EndsWith("/900005") ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : r.Url.EndsWith("/900001") ? Ok(Fixture("myauto-detail.json"))
            : Ok("""{"data":{"info":{"car_id":900002,"status_id":1}}}"""); // alive, but with other fields than the list
        var run = await harness.CheckAsync();
        Assert.Equal((RunKind.Check, RunStatus.Ok, 3, 1), (run.Kind, run.Status, run.PagesFetched, run.RemovedCount));
        Assert.Equal("https://api2.myauto.ge/ka/products/900005", harness.Sent[0].Url); // the one with a flip first

        Assert.Equal(ListingStatus.Removed, (await ListingAsync(harness, 900005)).Status);
        var alive = await ListingAsync(harness, 900001);
        Assert.Equal((ListingStatus.Active, 132000m, harness.Sent[1].At), (alive.Status, alive.Price, alive.LastSeen));
        var alsoAlive = await ListingAsync(harness, 900002);
        Assert.Equal((ListingStatus.Active, 10000m, harness.Sent[2].At), (alsoAlive.Status, alsoAlive.Price, alsoAlive.LastSeen));
        Assert.Empty((await harness.CallAsync(s => s.CheckMissingListingsAsync(default))).RunIds); // limit used up
    }

    [Fact]
    public async Task A_failing_direct_check_says_nothing_about_the_listing()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        await harness.FocusAsync(await harness.ToyotaAsync());
        harness.Clock.Advance(TimeSpan.FromDays(4));
        harness.Answer = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        Assert.Equal(RunStatus.Failed, (await harness.CheckAsync()).Status);
        Assert.Equal(ListingStatus.Active, (await ListingAsync(harness, 1)).Status);
    }

    [Fact]
    public async Task One_listing_that_always_fails_does_not_block_the_other_checks()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)));
        await harness.FocusAsync(await harness.ToyotaAsync());
        harness.Answer = r => new HttpResponseMessage(r.Url.EndsWith("/1") ? HttpStatusCode.InternalServerError : HttpStatusCode.NotFound);
        for (var day = 0; day < 2; day++)
        {
            harness.Clock.Advance(TimeSpan.FromDays(4));
            await harness.CheckAsync();
        }
        Assert.Equal(ListingStatus.Active, (await ListingAsync(harness, 1)).Status);
        Assert.Equal(ListingStatus.Removed, (await ListingAsync(harness, 2)).Status);
    }

    // ---- catalog ----

    [Fact]
    public async Task One_text_with_two_ids_on_the_same_page_is_stored_without_an_id()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok("""{"data":[{"loc_id":5,"title":"Same"},{"loc_id":6,"title":"Same"}]}""");
        await harness.CallAsync(s => s.RefreshCatalogAsync(default));
        await using var db = harness.Db();
        Assert.All(await db.CatalogOptions.Where(o => o.Value == "Same").ToListAsync(), o => Assert.Equal("", o.SourceValue));
    }

    [Fact]
    public async Task Catalog_refresh_is_repeatable()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok("""{"data":[{"loc_id":320,"title":"Testville"}]}""");
        for (var i = 0; i < 2; i++)
            await harness.CallAsync(s => s.RefreshCatalogAsync(default));
        await using var db = harness.Db();
        Assert.Equal("41", (await db.CatalogOptions.SingleAsync(o => o.SourceCode == SourceCodes.MyAuto && o.Value == "Toyota")).SourceValue);
        Assert.Equal(2, await db.CatalogOptions.CountAsync(o => o.Value == "Testville"));
        Assert.Equal("47", (await db.CatalogOptions.SingleAsync(o => o.SourceCode == SourceCodes.SsGe && o.Value == "ვაკე" && o.ParentValue == "თბილისი")).SourceValue);

        await harness.FocusAsync(await harness.TargetAsync(Categories.Electronics, [SourceCodes.MyMarket]));
    }
}
