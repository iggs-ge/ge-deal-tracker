using System.Net;
using GeDeals.Api.Worker;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>Every change the user can make, and the answers with data. Each test has its own app and database.</summary>
public class EndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put, Patch = HttpMethod.Patch, Delete = HttpMethod.Delete;
    private readonly ApiFactory _app = new();
    private int _nextId;

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private Listing Car(decimal? priceGel, ListingValuation? valuation = null, DateTimeOffset? firstSeen = null, string? item = null) => new()
    {
        SourceCode = SourceCodes.MyAuto, ExternalId = $"{++_nextId}", Url = "https://example.test/1", Title = $"Toyota Prius {_nextId}",
        Category = Categories.Cars, CategoryCode = "cars", City = "თბილისი", DealType = DealType.Sale, SellerType = SellerType.Private,
        SearchText = $"toyota prius {_nextId} tbilisi", DuplicateKey = item,
        Attributes = new() { Make = "Toyota", Model = "Prius", Year = 2018 },
        Price = priceGel, Currency = priceGel is null ? null : "GEL", PriceGel = priceGel, PriceUsd = priceGel / 2.5m,
        FirstSeen = firstSeen ?? ApiFactory.Start, LastSeen = ApiFactory.Start, MarketSeenAt = ApiFactory.Start, Valuation = valuation,
    };

    private static ListingValuation Value(decimal net, decimal? score, params WarningCode[] warnings) => new()
    {
        Verdict = score is null ? Verdict.Skip : Verdict.Buy, NetProfitGel = net, Score = score, RoiFactor = score is null ? null : 0.5m,
        SpeedFactor = score is null ? null : 0.75m, ConfidenceFactor = score is null ? null : 0.6m, Warnings = [.. warnings],
        MarketPriceGel = 20000, ExpectedResaleGel = 19000, ComputedAt = ApiFactory.Start,
    };

    // ---- focus targets ----

    private static FocusTargetInputDto Target(
        string name = "Hybrids", string category = Categories.Cars, string[]? sources = null, Dictionary<string, FilterValue>? filters = null,
        int refresh = 60, int[]? rules = null, bool active = true) =>
        new(name, category, null, sources ?? [SourceCodes.MyAuto], filters ?? new() { ["make"] = new() { In = ["Lexus"] } }, refresh, rules ?? [], true, active);

    [Fact]
    public async Task Focus_target_is_created_changed_paused_and_deleted()
    {
        var rule = (await _app.GetAsync<RuleDto[]>("/rules"))[0].Id;
        var created = await _app.SendAsync<FocusTargetDto>(Post, "/focus-targets",
            Target(" Hybrids ", filters: new() { ["make"] = new() { In = ["Lexus"] }, ["year"] = new() }, rules: [rule]), HttpStatusCode.Created);
        Assert.Equal("Hybrids", created.Name);
        Assert.Equal(["make"], created.Filters.Keys); // empty filters are not stored
        Assert.Equal([rule], created.RuleIds);
        Assert.Null(created.NextFocusRunAt); // its only site is blocked
        await _app.SendAsync<SourceDto>(Post, "/sources/myauto/resume", new { });
        Assert.NotNull((await _app.GetAsync<FocusTargetDto>($"/focus-targets/{created.Id}")).NextFocusRunAt);

        // A new name keeps the schedule, new filters are collected at once.
        async Task RanAsync()
        {
            await using var db = _app.Db();
            await db.FocusTargets.Where(t => t.Id == created.Id).ExecuteUpdateAsync(s => s
                .SetProperty(t => t.LastFocusRunAt, ApiFactory.Start).SetProperty(t => t.LastSweepAt, ApiFactory.Start));
        }
        await RanAsync();
        var path = $"/focus-targets/{created.Id}";
        Assert.Equal(ApiFactory.Start, (await _app.SendAsync<FocusTargetDto>(Put, path, Target("Lexus", rules: [rule]))).LastFocusRunAt);
        var changed = await _app.SendAsync<FocusTargetDto>(Put, path, Target("Lexus", filters: new() { ["make"] = new() { In = ["BMW"] } }, active: false));
        Assert.Equal((null, false, 0), (changed.LastFocusRunAt, changed.Active, changed.RuleIds.Count));
        Assert.Null(changed.NextFocusRunAt);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, path, Target())).StatusCode);
    }

    [Fact]
    public async Task A_target_that_is_being_collected_is_not_deleted()
    {
        _app.Queue.Running = new Job(JobKind.Sweep, 1);
        var refused = await _app.SendAsync(Delete, "/focus-targets/1");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("\"code\":\"targetRunning\"", await refused.Content.ReadAsStringAsync());
        _app.Queue.Running = null;
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, "/focus-targets/1")).StatusCode);
    }

    [Fact]
    public async Task Wrong_focus_targets_are_refused_with_the_field()
    {
        async Task RefusedAsync(FocusTargetInputDto input, string field) =>
            Assert.Equal([field], await _app.RefusedAsync(Post, "/focus-targets", input));
        Dictionary<string, FilterValue> Filter(string key, FilterValue value) => new() { [key] = value };

        await RefusedAsync(Target(name: " "), "name");
        await RefusedAsync(Target(name: new string('x', 201)), "name");
        await RefusedAsync(Target(category: "boats"), "category");
        await RefusedAsync(Target(sources: []), "sourceCodes");
        await RefusedAsync(Target(sources: [SourceCodes.SsGe]), "sourceCodes");
        await RefusedAsync(Target(refresh: 14), "refreshMinutes");
        await RefusedAsync(Target(refresh: 10_081), "refreshMinutes");
        await RefusedAsync(Target(rules: [999]), "ruleIds");
        await RefusedAsync(Target(filters: Filter("rooms", new() { Min = 2 })), "filters.rooms");
        await RefusedAsync(Target(filters: Filter("year", new() { Min = 2020, Max = 2018 })), "filters.year");
        await RefusedAsync(Target(filters: Filter("year", new() { In = ["2020"] })), "filters.year");
        await RefusedAsync(Target(filters: Filter("fuel", new() { In = ["steam"] })), "filters.fuel");
        await RefusedAsync(Target(filters: Filter("price", new() { Max = 5000 })), "filters.price");
        await RefusedAsync(Target(filters: Filter("price", new() { Max = 5000, Currency = "EUR" })), "filters.price");
        Assert.Equal(4, (await _app.GetAsync<FocusTargetDto[]>("/focus-targets")).Length);
    }

    [Fact]
    public async Task Run_now_is_queued_once_and_says_why_not()
    {
        async Task<string?> RunAsync(int id, RunKind kind)
        {
            var answer = await _app.SendAsync<RunQueuedDto>(Post, $"/focus-targets/{id}/run", new RunRequestDto(kind), HttpStatusCode.Accepted);
            Assert.Equal(answer.Reason is null, answer.Queued);
            return answer.Reason;
        }
        const int flats = 2, phones = 3;
        Assert.Equal("workerOff", await RunAsync(flats, RunKind.Focus));
        Assert.False((await _app.GetAsync<StatusDto>("/status")).ReadsSites);
        _app.Queue.ReadsSites = true;
        Assert.True((await _app.GetAsync<StatusDto>("/status")).ReadsSites);
        Assert.Equal("noSite", await RunAsync(phones, RunKind.Focus)); // mymarket starts blocked
        Assert.Null(await RunAsync(flats, RunKind.Focus));
        Assert.Equal("alreadyQueued", await RunAsync(flats, RunKind.Focus));
        Assert.Null(await RunAsync(flats, RunKind.Sweep));

        Assert.Equal(new Job(JobKind.Focus, flats, AtOnce: true), _app.Queue.Take());
        Assert.Equal("focus:2", (await _app.GetAsync<StatusDto>("/status")).RunningJob);
        Assert.Equal("alreadyQueued", await RunAsync(flats, RunKind.Focus)); // running now

        // The target has its own pages, and all targets together have the pages of the site.
        async Task UsedAsync(RunKind kind, int pages) => await _app.SaveAsync(new SourceUsage { SourceCode = SourceCodes.SsGe, Day = new(2026, 12, 2), Kind = kind, Pages = pages });
        await UsedAsync(RunKind.Sweep, 1);
        Assert.Equal("dailyLimit", await RunAsync(flats, RunKind.Sweep));
        await _app.SaveAsync(new CollectionRun { Kind = RunKind.Sweep, SourceCode = SourceCodes.SsGe, FocusTargetId = flats, StartedAt = ApiFactory.Start, PagesFetched = 20 });
        Assert.Equal("sweepDone", await RunAsync(flats, RunKind.Sweep));
        await UsedAsync(RunKind.Focus, 3);
        _app.Queue.Running = null;
        Assert.Equal("dailyLimit", await RunAsync(flats, RunKind.Focus));
        _app.Clock.Advance(TimeSpan.FromHours(3)); // after midnight in Tbilisi
        Assert.Equal("alreadyQueued", await RunAsync(flats, RunKind.Sweep));
        Assert.Null(await RunAsync(flats, RunKind.Focus));

        Assert.Equal(["kind"], await _app.RefusedAsync(Post, "/focus-targets/2/run", new RunRequestDto(RunKind.Rates)));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/focus-targets/99/run", new RunRequestDto(RunKind.Focus))).StatusCode);
    }

    private async Task ResumeAllAsync(int dailyPages = 30)
    {
        await using var db = _app.Db();
        await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, (DateTimeOffset?)null).SetProperty(x => x.DailyPageLimit, dailyPages));
    }

    [Fact]
    public async Task Coverage_shows_the_rolling_sweep()
    {
        SweepState State(int target, string source, int next, int? total, DateTimeOffset? full) => new()
        {
            FocusTargetId = target, SourceCode = source, ScopeKey = "", NextPage = next, TotalPages = total, TotalCount = total * 30,
            LastFullPassAt = full, PassStartedAt = ApiFactory.Start, UpdatedAt = ApiFactory.Start,
        };
        await _app.SaveAsync(
            State(1, SourceCodes.MyAuto, 21, 178, null), State(2, SourceCodes.SsGe, 1, 64, ApiFactory.Start),
            State(2, SourceCodes.MyHome, 8, null, null), State(3, SourceCodes.MyMarket, 1, null, null)); // 3: nothing read yet
        var targets = await _app.GetAsync<FocusTargetDto[]>("/focus-targets");
        Assert.Equal((3, null), (Assert.Single(targets[0].Coverage).PageCapPerDay, targets[0].Coverage[0].DaysForFullPass)); // the site is stopped

        await ResumeAllAsync();
        await _app.SaveAsync(new FocusTarget // takes turns with the other flats on both sites
        {
            Name = "Houses", Category = Categories.RealEstate, CategoryCode = "houses", SourceCodes = [SourceCodes.SsGe, SourceCodes.MyHome], CreatedAt = ApiFactory.Start, UpdatedAt = ApiFactory.Start,
        });
        targets = await _app.GetAsync<FocusTargetDto[]>("/focus-targets");
        var cars = Assert.Single(targets[0].Coverage);
        // 178 pages, 3 a day: a tenth of 30.
        Assert.Equal((20, 178, 11.2m, 3, 60), (cars.PagesCovered, cars.TotalPages, cars.Percent, cars.PageCapPerDay, cars.DaysForFullPass));
        var flats = targets[1].Coverage.ToDictionary(c => c.SourceCode);
        Assert.Equal((64, 100m, 3, 43), (flats[SourceCodes.SsGe].PagesCovered, flats[SourceCodes.SsGe].Percent, flats[SourceCodes.SsGe].PageCapPerDay, flats[SourceCodes.SsGe].DaysForFullPass)); // 2 x 64 pages, 3 a day
        Assert.Equal((7, null, null), (flats[SourceCodes.MyHome].PagesCovered, flats[SourceCodes.MyHome].Percent, flats[SourceCodes.MyHome].DaysForFullPass));
        Assert.Empty(targets[2].Coverage);
        // myauto.ge can be asked for one listing. The others need a sweep that fits in one day.
        Assert.Equal((true, false, false), (cars.RemovalsDetected, flats[SourceCodes.SsGe].RemovalsDetected, flats[SourceCodes.MyHome].RemovalsDetected));
    }

    [Fact]
    public async Task Coverage_says_when_removed_listings_cannot_be_noticed()
    {
        var start = ApiFactory.Start;
        SweepState State(string source, int next, int? total, DateTimeOffset? full) => new()
        {
            FocusTargetId = 2, SourceCode = source, ScopeKey = "", NextPage = next, TotalPages = total, LastFullPassAt = full, PassStartedAt = start, UpdatedAt = start,
        };
        CollectionRun End(int firstPage, int day) => new()
        {
            SourceCode = SourceCodes.MyHome, FocusTargetId = 2, Kind = RunKind.Sweep, Status = RunStatus.Ok, StopReason = StopReason.EndOfResults,
            FirstPage = firstPage, StartedAt = start.AddDays(day), FinishedAt = start.AddDays(day),
        };
        async Task<Dictionary<string, CoverageDto>> CoverageAsync() => (await _app.GetAsync<FocusTargetDto>("/focus-targets/2")).Coverage.ToDictionary(c => c.SourceCode);

        await ResumeAllAsync(dailyPages: 100);
        await _app.SaveAsync(State(SourceCodes.SsGe, 1, 10, start), State(SourceCodes.MyHome, 1, null, start), End(11, 0));
        var both = await CoverageAsync(); // the cap is 10 for each site
        Assert.Equal((true, false), (both[SourceCodes.SsGe].RemovalsDetected, both[SourceCodes.MyHome].RemovalsDetected));
        await _app.SaveAsync(End(1, 1));
        Assert.True((await CoverageAsync())[SourceCodes.MyHome].RemovalsDetected);
    }

    [Fact]
    public async Task A_sweep_that_started_again_without_reaching_the_end_is_not_full()
    {
        await _app.SaveAsync(new SweepState
        {
            FocusTargetId = 2, SourceCode = SourceCodes.SsGe, ScopeKey = "", NextPage = 1, TotalPages = 64, TotalCount = 1000,
            LastFullPassAt = ApiFactory.Start, PassStartedAt = ApiFactory.Start.AddDays(5), UpdatedAt = ApiFactory.Start.AddDays(5),
        });
        var coverage = Assert.Single((await _app.GetAsync<FocusTargetDto>("/focus-targets/2")).Coverage);
        Assert.Equal((0, 0m), (coverage.PagesCovered, coverage.Percent));
    }

    // ---- sources, settings, catalog ----

    [Fact]
    public async Task Source_is_changed_and_resumed()
    {
        var changed = await _app.SendAsync<SourceDto>(Put, "/sources/ssge", new SourceUpdateDto(false, 5.5m, 120));
        Assert.Equal((false, 5.5m, SourceHealth.Off), (changed.Enabled, changed.MinSecondsBetweenRequests, changed.Health));
        Assert.Equal(120, changed.DailyPageLimit);
        Assert.Equal(["dailyPageLimit"], await _app.RefusedAsync(Put, "/sources/ssge", new SourceUpdateDto(true, 3, -1)));
        Assert.Equal(["minSecondsBetweenRequests"], await _app.RefusedAsync(Put, "/sources/ssge", new SourceUpdateDto(true, 2.9m, 300)));
        Assert.Equal(["minSecondsBetweenRequests"], await _app.RefusedAsync(Put, "/sources/ssge", new SourceUpdateDto(true, 601, 300)));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/sources/ebay", new SourceUpdateDto(true, 3, 300))).StatusCode);

        // Saving the speed does not resume a blocked site, only the button does.
        Assert.Equal(SourceHealth.Blocked, (await _app.SendAsync<SourceDto>(Put, "/sources/myauto", new SourceUpdateDto(true, 10, 300))).Health);
        var resumed = await _app.SendAsync<SourceDto>(Post, "/sources/myauto/resume", new { });
        Assert.Equal((null, null, SourceHealth.NeverRun), (resumed.BlockedAt, resumed.BlockedReason, resumed.Health));
        Assert.DoesNotContain(SourceCodes.MyAuto, (await _app.GetAsync<StatusDto>("/status")).BlockedSources);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/sources/ebay/resume", new { })).StatusCode);
    }

    [Theory]
    [InlineData(StopKind.RateLimited, 3, 60)]
    [InlineData(StopKind.RateLimited, 60, 120)]
    [InlineData(StopKind.RateLimited, 400, 600)]
    [InlineData(StopKind.Refused, 60, 60)]
    public async Task A_site_that_asked_for_less_is_asked_at_half_the_speed(StopKind kind, int before, int after)
    {
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.SsGe).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, ApiFactory.Start)
                .SetProperty(x => x.BlockedKind, kind).SetProperty(x => x.RetryAfter, ApiFactory.Start.AddDays(1)).SetProperty(x => x.MinSecondsBetweenRequests, before));
        var resumed = await _app.SendAsync<SourceDto>(Post, "/sources/ssge/resume", new { });
        Assert.Equal((after, null, null), ((int)resumed.MinSecondsBetweenRequests, resumed.BlockedKind, resumed.RetryAfter));
        Assert.Equal(after, (int)(await _app.SendAsync<SourceDto>(Post, "/sources/ssge/resume", new { })).MinSecondsBetweenRequests); // pressed twice
    }

    [Fact]
    public async Task The_list_of_categories_is_read_as_soon_as_its_site_can_be_asked()
    {
        await _app.SendAsync<SourceDto>(Post, "/sources/myauto/resume", new { });
        Assert.Null(_app.Queue.Take());
        await _app.SendAsync<SourceDto>(Post, "/sources/mymarket/resume", new { });
        Assert.Equal(new Job(JobKind.Catalog), _app.Queue.Take());
        await _app.SendAsync<SourceDto>(Put, "/sources/mymarket", new SourceUpdateDto(true, 10, 30));
        Assert.Null(_app.Queue.Take()); // it was on already
    }

    [Fact]
    public async Task Source_health_comes_from_its_last_finished_run()
    {
        async Task<SourceDto> AfterAsync(RunStatus status, int items, double hours)
        {
            _app.Clock.Advance(TimeSpan.FromHours(hours));
            var now = _app.Clock.GetUtcNow();
            await _app.SaveAsync(new CollectionRun { SourceCode = SourceCodes.SsGe, FocusTargetId = 2, StartedAt = now, FinishedAt = now, Status = status, ItemsSeen = items });
            return (await _app.GetAsync<SourceDto[]>("/sources")).Single(s => s.Code == SourceCodes.SsGe);
        }
        Assert.Equal(SourceHealth.Ok, (await AfterAsync(RunStatus.Ok, 16, 0)).Health);
        Assert.Equal(SourceHealth.Warning, (await AfterAsync(RunStatus.Ok, 0, 1)).Health);
        Assert.Equal(SourceHealth.Error, (await AfterAsync(RunStatus.Failed, 0, 1)).Health);
        var again = await AfterAsync(RunStatus.Ok, 16, 1);
        Assert.Equal((SourceHealth.Warning, 1), (again.Health, again.ErrorsLast24h)); // the error is still recent
        var later = await AfterAsync(RunStatus.Ok, 16, 25);
        Assert.Equal((SourceHealth.Ok, 0), (later.Health, later.ErrorsLast24h));
        var running = await AfterAsync(RunStatus.Running, 0, 1);
        Assert.Equal((SourceHealth.Ok, RunStatus.Running, "2-room flats in Vake"), (running.Health, running.LastRun!.Status, running.LastRun.FocusTargetName));
        Assert.Equal(2, (await _app.GetAsync<CollectionRunDto[]>("/runs?source=ssge&focusTargetId=2&limit=2")).Length);
        Assert.Empty(await _app.GetAsync<CollectionRunDto[]>("/runs?source=myauto"));
    }

    [Fact]
    public async Task Settings_of_an_older_version_still_work()
    {
        await using (var db = _app.Db())
            await db.Database.ExecuteSqlRawAsync("update settings set data = data || '{{\"messageLanguage\": \"ka\"}}'");
        var settings = await _app.GetAsync<AppSettings>("/settings");
        Assert.Equal(settings, await _app.SendAsync<AppSettings>(Put, "/settings", settings));
    }

    [Fact]
    public async Task Settings_are_saved_within_limits()
    {
        var input = new AppSettings { SweepPagesPerDay = 40, MinComparables = 12 };
        Assert.Equal(input, await _app.SendAsync<AppSettings>(Put, "/settings", input));
        Assert.Equal(input, await _app.GetAsync<AppSettings>("/settings"));
        Assert.Equal(new Job(JobKind.Valuation), _app.Queue.Take());
        Assert.Equal(["sweepPagesPerDay", "minComparables"], await _app.RefusedAsync(Put, "/settings", new AppSettings { SweepPagesPerDay = 201, MinComparables = 4 }));
        Assert.Equal(input, await _app.GetAsync<AppSettings>("/settings"));
    }

    [Fact]
    public async Task Catalog_joins_the_values_of_all_sites()
    {
        CatalogOption Option(string source, string field, string value, string parent = "") =>
            new() { SourceCode = source, Category = Categories.RealEstate, Field = field, Value = value, SourceValue = "1", ParentValue = parent };
        await _app.SaveAsync(
            Option(SourceCodes.SsGe, "city", "თბილისი"), Option(SourceCodes.MyHome, "city", "თბილისი"), Option(SourceCodes.SsGe, "city", "ბათუმი"),
            Option(SourceCodes.SsGe, "district", "ვაკე", "თბილისი"));
        var fields = (await _app.GetAsync<CatalogDto>("/catalog")).Categories.Single(c => c.Code == Categories.RealEstate).Fields;
        Assert.Equal(["ბათუმი", "თბილისი"], fields.Single(f => f.Key == "city").Options.Select(o => o.Value));
        Assert.Equal(new OptionDto("ვაკე", "Vake", "თბილისი"), Assert.Single(fields.Single(f => f.Key == "district").Options));
    }

    /// <summary>The car sites also offer Germany and "on the way": whoever looks for a chair gets only places where something is for sale.</summary>
    [Fact]
    public async Task Catalog_names_the_cities_where_something_is_for_sale()
    {
        Listing In(string? city, Action<Listing>? change = null)
        {
            var car = Car(10000);
            car.City = city;
            change?.Invoke(car);
            return car;
        }
        await _app.SaveAsync(
            new CatalogOption { SourceCode = SourceCodes.MyAuto, Category = Categories.Cars, Field = "city", Value = "გერმანია", SourceValue = "1" },
            In("ზუგდიდი"), In("თბილისი"), In("თბილისი"), In("ბათუმი"), In("ქუთაისი"), In(null), In("ფოთი", x => x.Status = ListingStatus.Removed), In("გორი", x => x.DealType = DealType.Rent));
        // Batumi, Kutaisi, Tbilisi, Zugdidi: the order of the names that the customer sees.
        var catalog = await _app.GetAsync<CatalogDto>("/catalog");
        Assert.Equal(["ბათუმი", "ქუთაისი", "თბილისი", "ზუგდიდი"], catalog.Cities);
        // No site offers a list of cities for goods, so they get these.
        IEnumerable<string> Offered(string category) => catalog.Categories.Single(c => c.Code == category).Fields.Single(f => f.Key == "city").Options.Select(o => o.Label);
        Assert.Equal(["Batumi", "Kutaisi", "Tbilisi", "Zugdidi"], Offered(Categories.General));
        Assert.Equal(["Germany"], Offered(Categories.Cars));
    }

    // ---- listings ----

    [Fact]
    public async Task Listings_are_filtered_sorted_and_paged()
    {
        var now = ApiFactory.Start;
        var cheap = Car(10000, Value(3000, 40), now.AddDays(-1));
        var suspicious = Car(2000, Value(15000, null, WarningCode.SuspiciousPrice), now.AddDays(-2));
        var dear = Car(20000, Value(-500, 0), now.AddDays(-3));
        var noPrice = Car(null, firstSeen: now);
        var rent = Car(50, firstSeen: now);
        rent.DealType = DealType.Rent;
        var removed = Car(15000, firstSeen: now);
        (removed.Status, removed.RemovedAt, removed.City, removed.SellerType) = (ListingStatus.Removed, now, "ბათუმი", SellerType.Dealer);
        await _app.SaveAsync(cheap, suspicious, dear, noPrice, rent, removed, new FocusMatch { FocusTargetId = 1, Listing = dear, MatchedAt = now });

        async Task<long[]> IdsAsync(string query) => [.. (await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?" + query)).Items.Select(l => l.Id)];
        Assert.Equal([noPrice.Id, cheap.Id, suspicious.Id, dear.Id], await IdsAsync(""));
        Assert.Equal([suspicious.Id, cheap.Id, dear.Id, noPrice.Id], await IdsAsync("sort=priceAsc"));
        Assert.Equal([dear.Id, cheap.Id, suspicious.Id, noPrice.Id], await IdsAsync("sort=priceDesc"));
        Assert.Equal([cheap.Id, dear.Id], (await IdsAsync("sort=score"))[..2]);
        Assert.Equal([cheap.Id, dear.Id, suspicious.Id, noPrice.Id], await IdsAsync("sort=profit")); // the suspicious one does not lead
        Assert.Equal([cheap.Id, dear.Id], await IdsAsync("priceMin=10000&priceMax=20000"));
        Assert.Equal([removed.Id], await IdsAsync("status=removed"));
        Assert.Equal(5, (await IdsAsync("status=all")).Length);
        Assert.Equal([rent.Id], await IdsAsync("dealType=rent"));
        Assert.Equal([dear.Id], await IdsAsync("focusTargetId=1"));
        Assert.Equal([removed.Id], await IdsAsync("status=all&city=" + Uri.EscapeDataString("ბათუმი") + "&sellerType=dealer&source=myauto&category=cars"));
        Assert.Equal([cheap.Id], await IdsAsync("q=PRIUS%201"));
        Assert.Equal([dear.Id], await IdsAsync("q=" + Uri.EscapeDataString("თბილისი 3"))); // every word, in Georgian or Latin letters
        Assert.Empty(await IdsAsync("q=%25")); // not a wildcard
        Assert.Empty(await IdsAsync("category=parts"));
        Assert.Equal(4, (await IdsAsync("categoryCode=vehicles")).Length); // also a place with different kinds below it
        Assert.Empty(await IdsAsync("categoryCode=boats"));

        var page = await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?page=2&pageSize=3");
        Assert.Equal((4, 2, 3, dear.Id), (page.Total, page.Page, page.PageSize, Assert.Single(page.Items).Id));
        var all = await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?sort=score");
        Assert.Equal(40, all.Items[0].Valuation!.Score!.Value);
    }

    /// <summary>An ad of a site that stopped us, not seen for more than 3 days (docs/PLAN_0.10.md, section 5.3). Its status stays.</summary>
    [Fact]
    public async Task An_ad_of_a_stopped_site_is_stale_after_3_days_and_not_counted_as_seen_now()
    {
        var (old, recent, removed) = (Car(10000), Car(11000), Car(12000));
        (old.LastSeen, recent.LastSeen, removed.LastSeen) = (ApiFactory.Start.AddDays(-4), ApiFactory.Start.AddDays(-3), ApiFactory.Start.AddDays(-4));
        (removed.Status, removed.RemovedAt) = (ListingStatus.Removed, ApiFactory.Start.AddDays(-4));
        await _app.SaveAsync(old, recent, removed);
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.MyAuto).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, ApiFactory.Start.AddDays(-5)));

        var shown = (await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings")).Items.ToDictionary(l => l.Id, l => l.StaleSince);
        Assert.Equal((new DateOnly(2026, 11, 28), null), (shown[old.Id], shown[recent.Id]));
        Assert.Null((await _app.GetAsync<ListingDetailDto>($"/listings/{removed.Id}")).Listing.StaleSince); // it is gone, not stale
        Assert.Equal(new DateOnly(2026, 11, 28), (await _app.GetAsync<ListingDetailDto>($"/listings/{old.Id}")).Listing.StaleSince);
        Assert.Equal(1, (await _app.GetAsync<StatusDto>("/status")).ActiveListingCount);

        await _app.SendAsync<SourceDto>(Post, "/sources/myauto/resume", new { });
        Assert.Null((await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings")).Items.Single(l => l.Id == old.Id).StaleSince);
        Assert.Equal(2, (await _app.GetAsync<StatusDto>("/status")).ActiveListingCount);
    }

    [Fact]
    public async Task An_item_that_is_listed_several_times_is_one_row()
    {
        var removed = Car(9000, item: "vin:1");
        (removed.Status, removed.RemovedAt) = (ListingStatus.Removed, ApiFactory.Start);
        var (dear, cheap, same, noPrice, other) = (Car(12000, item: "vin:1"), Car(10000, item: "vin:1"), Car(10000, item: "vin:1"), Car(null, item: "vin:1"), Car(11000));
        await _app.SaveAsync(removed, dear, cheap, same, noPrice, other);
        async Task<(long, int)[]> RowsAsync(string query)
        {
            var page = await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?sort=priceAsc&" + query);
            Assert.Equal(page.Items.Count, page.Total);
            return [.. page.Items.Select(l => (l.Id, l.Copies))];
        }
        Assert.Equal([(cheap.Id, 4), (other.Id, 1)], await RowsAsync(""));
        Assert.Equal([(cheap.Id, 5), (other.Id, 1)], await RowsAsync("status=all")); // the removed one cannot be bought
        Assert.Equal([(other.Id, 1), (dear.Id, 1)], await RowsAsync("priceMin=10001")); // of those that fit
    }

    [Fact]
    public async Task Listing_detail_shows_history_estimate_and_duplicates()
    {
        var (car, repost) = (Car(18000), Car(17000));
        (car.Vin, car.DuplicateKey, repost.DuplicateKey) = ("JTDKBRFU0G3000000", "vin:1", "vin:1");
        (car.SiteEstimateMinGel, car.SiteEstimateMaxGel) = (17500, 20000);
        ListingSnapshot Snapshot(int days, decimal price) => new()
        {
            SeenAt = ApiFactory.Start.AddDays(-days), Reason = SnapshotReason.Change, Price = price, Currency = "GEL", PriceGel = price, PriceUsd = price / 2.5m,
        };
        car.Snapshots = [Snapshot(1, 18000), Snapshot(5, 19000)];
        await _app.SaveAsync(car, repost);

        var detail = await _app.GetAsync<ListingDetailDto>($"/listings/{car.Id}");
        Assert.Equal([19000m, 18000m], detail.Snapshots.Select(s => s.PriceGel));
        Assert.Equal(new SiteEstimateDto(null, 17500, 20000), detail.SiteEstimate);
        Assert.Equal(repost.Id, Assert.Single(detail.Duplicates).Id);
        Assert.Equal(("JTDKBRFU0G3000000", null, Verdict.NotValued), (detail.Vin, detail.Market, detail.BuyPlan.Verdict));
        Assert.Null((await _app.GetAsync<ListingDetailDto>($"/listings/{repost.Id}")).SiteEstimate);
    }

    // ---- deals, rules, alerts ----

    [Fact]
    public async Task Deals_are_one_item_per_listing_and_can_be_dismissed()
    {
        var now = ApiFactory.Start;
        Deal Deal(Listing listing, int rule, DateTimeOffset at) => new()
        {
            Listing = listing, FocusTargetId = 1, RuleId = rule, FiredAt = at, Price = 10000, Currency = "GEL", PriceGel = 10000,
            Reasons = [new() { Signal = RuleSignal.BelowMarketPct, Value = 17.5m, Text = "17.5% below" }],
        };
        var best = Car(10000, Value(3000, 40));
        var other = Car(12000, Value(1000, 20));
        var suspicious = Car(2000, Value(15000, null, WarningCode.SuspiciousPrice));
        var (old, oldNew) = (Car(11000, Value(2000, 30)), Car(11500, Value(1500, 25)));
        var oldDeal = Deal(old, 1, now.AddHours(-23));
        oldDeal.Status = DealStatus.Seen;
        await _app.SaveAsync(Deal(best, 1, now), Deal(best, 2, now.AddHours(-1)), Deal(other, 1, now), Deal(suspicious, 1, now), oldDeal, Deal(oldNew, 1, now.AddDays(-40)));

        async Task<DealDto[]> DealsAsync(string query = "") => await _app.GetAsync<DealDto[]>("/deals" + query);
        var today = await DealsAsync();
        // 23 hours ago was yesterday in Tbilisi. What the customer has not seen yet is there whatever its age. The suspicious one is last.
        Assert.Equal([best.Id, oldNew.Id, other.Id, suspicious.Id], today.Select(d => d.Listing.Id));
        Assert.Equal([1, 2], today[0].Hits.Select(h => h.RuleId));
        Assert.Equal((now, "Toyota hybrids 2018-2022", 17.5m), (today[0].FiredAt, today[0].Hits[0].FocusTargetName, today[0].Hits[0].Reasons[0].Value));
        Assert.Equal([best.Id, oldNew.Id, other.Id, old.Id, suspicious.Id], (await DealsAsync("?days=7")).Select(d => d.Listing.Id)); // new ones first
        Assert.Empty(await DealsAsync("?category=parts"));
        Assert.Empty(await DealsAsync("?focusTargetId=2"));
        Assert.Equal(4, (await _app.GetAsync<FocusTargetDto>("/focus-targets/1")).NewDealCount); // listings, not rules

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Patch, $"/deals/{best.Id}", new DealStatusInputDto(DealStatus.Dismissed))).StatusCode);
        Assert.DoesNotContain(best.Id, (await DealsAsync()).Select(d => d.Listing.Id));
        Assert.Equal(2, Assert.Single(await DealsAsync("?status=dismissed")).Hits.Count);
        Assert.Equal(3, (await DealsAsync("?status=new")).Length);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Patch, "/deals/999", new DealStatusInputDto(DealStatus.Seen))).StatusCode);

        // The price fell again after it was dismissed: it is back, with the new reason only.
        await _app.SaveAsync(new Deal { ListingId = best.Id, FocusTargetId = 1, RuleId = 1, FiredAt = now.AddMinutes(5), Price = 9000, Currency = "GEL", PriceGel = 9000 });
        var back = (await DealsAsync())[0];
        Assert.Equal((best.Id, DealStatus.New, 9000m), (back.Listing.Id, back.Status, Assert.Single(back.Hits).PriceGel));
    }

    [Fact]
    public async Task The_number_in_the_menu_is_what_the_list_shows()
    {
        Deal Deal(Listing listing, int rule, int target = 1) => new() { Listing = listing, FocusTargetId = target, RuleId = rule, FiredAt = ApiFactory.Start.AddDays(-3), Price = 1, Currency = "GEL", PriceGel = 1 };
        var (a, sameA, gone, ofRule, ofTarget, b) = (Car(10000, item: "vin:1"), Car(9000, item: "vin:1"), Car(1), Car(2), Car(3), Car(4));
        (gone.Status, gone.RemovedAt) = (ListingStatus.Removed, ApiFactory.Start);
        await _app.SaveAsync(Deal(a, 1), Deal(a, 2), Deal(sameA, 1), Deal(a, 1, 2), Deal(gone, 1), Deal(ofRule, 4), Deal(ofTarget, 1, 3), Deal(b, 1));
        await _app.SendAsync(Delete, "/rules/4");
        await _app.SendAsync(Delete, "/focus-targets/3");
        async Task<int> CountAsync() => (await _app.GetAsync<StatusDto>("/status")).NewDealCount;

        var list = await _app.GetAsync<DealDto[]>("/deals");
        Assert.Equal((2, 2), (await CountAsync(), list.Length));
        var item = list.Single(d => d.Listing.Id == sameA.Id); // the cheapest post of it
        Assert.Equal((2, 4), (item.Listing.Copies, item.Hits.Count));
        Assert.Equal([2, 1], (await _app.GetAsync<FocusTargetDto[]>("/focus-targets")).Take(2).Select(t => t.NewDealCount));

        // Seeing or dismissing the one that is shown counts for all posts of the item.
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Post, "/deals/seen", new DealsSeenDto([.. list.Select(d => d.Listing.Id)]))).StatusCode);
        Assert.Equal(0, await CountAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Patch, $"/deals/{sameA.Id}", new DealStatusInputDto(DealStatus.Dismissed))).StatusCode);
        Assert.Equal([b.Id], (await _app.GetAsync<DealDto[]>("/deals?days=7")).Select(d => d.Listing.Id));
    }

    [Fact]
    public async Task Rules_are_created_changed_and_deleted_with_their_deals()
    {
        var input = new RuleInputDto("Cheap and dropping", MatchMode.All,
            [new() { Signal = RuleSignal.BelowMarketPct, Value = 12 }, new() { Signal = RuleSignal.PriceDropCount, Value = 2, Days = 14 }], AlertChannel.Telegram, true);
        var rule = await _app.SendAsync<RuleDto>(Post, "/rules", input, HttpStatusCode.Created);
        Assert.Equal((0, 0, 14), (rule.DealCount, rule.FocusTargetIds.Count, rule.Conditions[1].Days));
        Assert.Equal(AlertChannel.App, (await _app.SendAsync<RuleDto>(Put, $"/rules/{rule.Id}", input with { Channel = AlertChannel.App })).Channel);
        Assert.Null(_app.Queue.Take()); // no target uses it
        await _app.SendAsync<RuleDto>(Put, "/rules/3", input);
        Assert.Equal(new Job(JobKind.Evaluate, 1), _app.Queue.Take());

        await _app.SaveAsync(new Deal { Listing = Car(1000), FocusTargetId = 1, RuleId = rule.Id, FiredAt = ApiFactory.Start, Price = 1, Currency = "GEL", PriceGel = 1 });
        Assert.Equal(1, (await _app.GetAsync<RuleDto[]>("/rules")).Single(r => r.Id == rule.Id).DealCount);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/rules/{rule.Id}")).StatusCode);
        Assert.Empty(await _app.GetAsync<DealDto[]>("/deals"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, $"/rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, $"/rules/{rule.Id}", input)).StatusCode);
    }

    public static TheoryData<RuleCondition> IncompleteConditions => new()
    {
        new RuleCondition { Signal = RuleSignal.BelowMarketPct },
        new RuleCondition { Signal = RuleSignal.BelowMarketPct, Value = 0 },
        new RuleCondition { Signal = RuleSignal.BelowM2MedianPct, Value = 100 },
        new RuleCondition { Signal = RuleSignal.PriceDropCount, Value = 2 },
        new RuleCondition { Signal = RuleSignal.PriceDropPct, Days = 14 },
        new RuleCondition { Signal = RuleSignal.SellerType },
        new RuleCondition { Signal = RuleSignal.SellerType, Seller = SellerType.Unknown },
        new RuleCondition { Signal = RuleSignal.MinNetProfitGel },
    };

    [Theory]
    [MemberData(nameof(IncompleteConditions))]
    public async Task Incomplete_conditions_are_refused(RuleCondition condition) =>
        Assert.Equal(["conditions"], await _app.RefusedAsync(Post, "/rules", new RuleInputDto("x", MatchMode.All, [condition], AlertChannel.App, true)));

    [Fact]
    public async Task A_rule_needs_a_name_and_a_condition() =>
        Assert.Equal(["name", "conditions"], await _app.RefusedAsync(Post, "/rules", new RuleInputDto("", MatchMode.All, [], AlertChannel.App, true)));

    [Fact]
    public async Task Alerts_are_listed_newest_first()
    {
        Alert Alert(string text, params Reason[] reasons) => new() { Text = text, Reasons = [.. reasons], CreatedAt = ApiFactory.Start, Channel = AlertChannel.Telegram, Status = AlertStatus.NotSent, StatusDetail = "telegram_not_connected" };
        var reason = new Reason { Signal = RuleSignal.BelowMarketPct, Value = 15 };
        await _app.SaveAsync(Alert("first", reason));
        var health = Alert("second");
        health.Kind = AlertKind.Health;
        await _app.SaveAsync(health);
        await _app.SaveAsync(Alert("Profit 748,694 GEL")); // from the old rules: its text must not be shown any more
        var listing = new Listing
        {
            SourceCode = "ssge", ExternalId = "alert-1", Url = "x", Title = "იყიდება 2 ოთახიანი ბინა ვაკეში", Category = Categories.RealEstate, CategoryCode = "flats", City = "თბილისი", AreaM2 = 61,
            Attributes = new() { PropertyType = "flat", Rooms = 2, District = "ვაკე" }, FirstSeen = ApiFactory.Start, LastSeen = ApiFactory.Start,
        };
        var flat = Alert("flat", reason);
        flat.Listing = listing;
        await _app.SaveAsync(flat);
        Assert.Equal("2-room flat, 61 m², Vake", (await _app.GetAsync<AlertDto[]>("/alerts?limit=1"))[0].ListingName);
        Assert.Equal(["flat", "second", "first"], (await _app.GetAsync<AlertDto[]>("/alerts")).Select(a => a.Text));
        Assert.Equal("telegram_not_connected", Assert.Single(await _app.GetAsync<AlertDto[]>("/alerts?limit=1")).StatusDetail);
    }

    // ---- cost profiles, flips ----

    [Fact]
    public async Task Cost_profile_is_saved_and_recalculates_the_category()
    {
        CostItem Cost(CostType type, decimal value, string? site = null) => new() { Name = "Transport", Type = type, Value = value, SellSourceCode = site };
        var saved = await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/cars",
            new CostProfileInputDto([Cost(CostType.Fixed, 300), Cost(CostType.PercentOfSell, 1, SourceCodes.MyAuto)], 4, 1000));
        Assert.Equal((true, 4, 1000, 2), (saved.CostsSet, saved.NegotiationPct, saved.MinProfitGel, saved.Costs.Count));
        Assert.Equal(new Job(JobKind.Valuation, Category: Categories.Cars), _app.Queue.Take());
        // 250 GEL for the repair of each m² is an amount, not a percentage.
        Assert.Equal(250, Assert.Single((await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/real_estate", new CostProfileInputDto([Cost(CostType.PerM2, 250)], 5, null))).Costs).Value);
        _app.Queue.Take();
        Assert.True((await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/parts", new CostProfileInputDto([], 5, null))).CostsSet); // "I have no costs"

        Assert.Equal(["costs"], await _app.RefusedAsync(Put, "/cost-profiles/cars", new CostProfileInputDto([Cost(CostType.PercentOfBuy, 101)], 5, null)));
        Assert.Equal(["costs"], await _app.RefusedAsync(Put, "/cost-profiles/cars", new CostProfileInputDto([Cost(CostType.Fixed, -1)], 5, null)));
        Assert.Equal(["costs"], await _app.RefusedAsync(Put, "/cost-profiles/cars", new CostProfileInputDto([Cost(CostType.Fixed, 1, SourceCodes.SsGe)], 5, null)));
        Assert.Equal(["negotiationPct", "minProfitGel"], await _app.RefusedAsync(Put, "/cost-profiles/cars", new CostProfileInputDto([], 91, -1)));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, "/cost-profiles/boats", new CostProfileInputDto([], 5, null))).StatusCode);
    }

    [Fact]
    public async Task Flip_from_a_listing_keeps_the_estimate_and_shows_the_real_profit()
    {
        var car = Car(15000, Value(3000, 40));
        await _app.SaveAsync(car);
        var input = new FlipInputDto(car.Id, "Prius", Categories.Cars, 15000, new DateOnly(2026, 11, 22), "myauto", [new() { Name = "Transport", AmountGel = 300 }], null, null, null, null);
        var flip = await _app.SendAsync<FlipDto>(Post, "/flips", input, HttpStatusCode.Created);
        Assert.Equal((car.Id, 20000, 19000, 3000), (flip.ListingId, flip.MarketPriceAtBuyGel, flip.ExpectedResaleGel, flip.ExpectedProfitGel));
        Assert.Equal((300, null, 10), (flip.TotalCostsGel, flip.RealProfitGel, flip.DaysHeld));

        var sold = await _app.SendAsync<FlipDto>(Put, $"/flips/{flip.Id}", input with { ListingId = null, SellPriceGel = 18000, SoldAt = new DateOnly(2026, 12, 1) });
        Assert.Equal((car.Id, 3000, 2700, 9), (sold.ListingId, sold.ExpectedProfitGel, sold.RealProfitGel, sold.DaysHeld));
        var all = await _app.GetAsync<FlipsDto>("/flips");
        Assert.Equal((0, 1, 2700), (all.Summary.OpenCount, all.Summary.SoldCount, all.Summary.RealProfitGel));
        Assert.Equal(3000, Assert.Single(all.Summary.Accuracy).ExpectedProfitGel);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, $"/flips/{flip.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, $"/flips/{flip.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Put, $"/flips/{flip.Id}", input)).StatusCode);
    }

    [Fact]
    public async Task Wrong_flips_are_refused_with_the_field()
    {
        var input = new FlipInputDto(null, "Prius", Categories.Cars, 15000, new DateOnly(2026, 11, 22), null, [], null, null, null, null);
        async Task RefusedAsync(FlipInputDto wrong, string field) => Assert.Equal([field], await _app.RefusedAsync(Post, "/flips", wrong));
        await RefusedAsync(input with { Title = "" }, "title");
        await RefusedAsync(input with { Category = "boats" }, "category");
        await RefusedAsync(input with { BuyPriceGel = -1 }, "buyPriceGel");
        await RefusedAsync(input with { BuyPriceGel = 1e20m }, "buyPriceGel");
        await RefusedAsync(input with { ListingId = 999 }, "listingId");
        await RefusedAsync(input with { SellPriceGel = 100 }, "soldAt");
        await RefusedAsync(input with { SellPriceGel = 100, SoldAt = new DateOnly(2026, 11, 21) }, "soldAt");
        await RefusedAsync(input with { ActualCosts = [new() { Name = "", AmountGel = 5 }] }, "actualCosts");
        await RefusedAsync(input with { BoughtAt = new DateOnly(2026, 12, 3) }, "boughtAt"); // tomorrow in Tbilisi
        await RefusedAsync(input with { BoughtAt = default }, "boughtAt");
        await RefusedAsync(input with { SellPriceGel = 100, SoldAt = new DateOnly(2026, 12, 3) }, "soldAt");
        await _app.SendAsync<FlipDto>(Post, "/flips", input with { BoughtAt = new DateOnly(2026, 12, 2) }, HttpStatusCode.Created);
    }
}
