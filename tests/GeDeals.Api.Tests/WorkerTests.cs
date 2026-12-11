using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeDeals.Api.Tests;

/// <summary>What the worker does and when, with recorded instead of real services.</summary>
public class WorkerTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = ApiFactory.Start;
    private readonly ApiFactory _app = new();
    private readonly Recorder _recorder = new();
    private ServiceProvider _services = null!;
    private JobRunner _runner = null!;

    private JumpClock Clock => _app.Clock;
    private JobQueue Queue { get; } = new() { ReadsSites = true };

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        (_recorder.Db, _recorder.Clock) = (_app.Db, Clock);
        _services = new ServiceCollection().AddScoped(_ => _app.Db())
            .AddSingleton<ICollectionService>(_recorder).AddSingleton<IRateService>(_recorder).AddSingleton<IValuationService>(_recorder)
            .AddSingleton<IRuleService>(_recorder).AddSingleton<IAlertService>(_recorder)
            .AddSingleton<ILiveCheckService>(_recorder).AddSingleton<IEvidenceCollector>(_recorder)
            .AddSingleton<IShopPriceService>(_recorder).AddSingleton<IShopTargetService>(_recorder).AddSingleton<INicheService>(_recorder).AddSingleton<IFlipService>(_recorder).AddSingleton<IChanceService>(_recorder)
            .AddSingleton<IBriefService>(_recorder).AddSingleton<GeDeals.Valuation.Shops.IIdeaMarkService>(_recorder).BuildServiceProvider();
        _runner = NewRunner();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await ((IAsyncLifetime)_app).DisposeAsync();
    }

    private JobRunner NewRunner(Backup? backup = null) => new(
        _services.GetRequiredService<IServiceScopeFactory>(), Queue, new ShopBoard(), backup ?? _app.Services.GetRequiredService<Backup>(),
        _app.Services.GetRequiredService<BackupChecker>(), _app.Services.GetRequiredService<GeDeals.Api.Books.ReceiptStore>(), Clock, NullLogger<JobRunner>.Instance);

    /// <summary>Runs everything that is due and returns the calls.</summary>
    private async Task<string> RunAllAsync()
    {
        _recorder.Calls.Clear();
        for (var i = 0; await _runner.RunNextAsync(default); i++)
            Assert.True(i < 50, "The worker does not come to rest: " + string.Join(", ", _recorder.Calls));
        return string.Join(" ", _recorder.Calls);
    }

    private async Task ResumeAllAsync()
    {
        await using var db = _app.Db();
        await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, (DateTimeOffset?)null));
    }

    [Fact]
    public async Task First_start_follows_the_order_and_then_waits()
    {
        await ResumeAllAsync();
        Assert.Equal(
            "rates health catalog " +
            "focus:1 health value:cars rules:1 focus:2 health value:real_estate rules:2 focus:3 health value:electronics rules:3 focus:4 health value:parts rules:4 " +
            "sweep:1 health value:cars rules:1 sweep:2 health value:real_estate rules:2 sweep:3 health value:electronics rules:3 sweep:4 health value:parts rules:4 " +
            "check value:all rules:1 rules:2 rules:3 rules:4 evidence rotation expired", await RunAllAsync());
        Assert.Equal("", await RunAllAsync());

        // One target every 15 minutes, the others every hour. The whole market every 15 minutes, after the watched products.
        await using (var db = _app.Db())
            await db.FocusTargets.Where(t => t.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(t => t.RefreshMinutes, 15));
        Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal("", await RunAllAsync());
        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal("focus:2 health value:real_estate rules:2 rotation", await RunAllAsync());

        // The next Tbilisi day: rates first, then focus runs, sweeps, checks and the daily calculation.
        Clock.Advance(TimeSpan.FromHours(2));
        var nextDay = await RunAllAsync();
        Assert.StartsWith("rates health focus:", nextDay);
        foreach (var call in new[] { "sweep:1", "sweep:2", "sweep:3", "sweep:4", "check", "value:all", "evidence" })
            Assert.Single(nextDay.Split(' '), call);
    }

    [Fact]
    public async Task Blocked_switched_off_and_paused_are_not_collected()
    {
        // As after the first start: only ss.ge and gancxadebebi.ge may be called, and no target watches the last one.
        Assert.Equal("rates health catalog focus:2 health value:real_estate rules:2 "
            + "sweep:2 health value:real_estate rules:2 "
            + "value:all rules:1 rules:2 rules:3 rules:4 evidence rotation expired", // these sites have no direct checks
            await RunAllAsync());

        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = _app.Db())
            await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, x => x.BlockedAt != null));
        Assert.Equal("expired", await RunAllAsync());

        await ResumeAllAsync();
        await using (var db = _app.Db())
            await db.FocusTargets.Where(t => t.Id != 4).ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
        Assert.Equal("focus:4 health value:parts rules:4 sweep:4 health value:parts rules:4 check rotation", await RunAllAsync());
    }

    [Fact]
    public async Task Work_from_the_user_comes_before_the_schedule_and_also_for_paused_targets()
    {
        await ResumeAllAsync();
        await RunAllAsync();
        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = _app.Db())
            await db.FocusTargets.Where(t => t.Id == 4).ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
        Assert.True(Queue.Add(new Job(JobKind.Sweep, 4)));
        Assert.True(Queue.Add(new Job(JobKind.Valuation, Category: Categories.Cars)));
        Assert.True(Queue.Add(new Job(JobKind.Evaluate, 3)));
        Assert.False(Queue.Add(new Job(JobKind.Evaluate, 3)));
        Assert.StartsWith("sweep:4 health value:parts value:cars rules:1 rules:3 focus:1 ", await RunAllAsync());
        Assert.Equal((0, null), (Queue.WaitingCount, Queue.Running));
    }

    /// <summary>New costs change the numbers of every listing, also of those that no site has shown since.</summary>
    [Fact]
    public async Task Costs_settings_and_the_new_day_recompute_everything_and_a_reading_only_what_it_touched()
    {
        await RunAllAsync();
        Assert.Equal(["all"], _recorder.Everything); // the daily one, not those after the focus run and the sweep
        Queue.Add(new Job(JobKind.Valuation, Category: Categories.Cars)); // what PUT /cost-profiles/cars adds
        Queue.Add(new Job(JobKind.Valuation)); // what PUT /settings adds
        await RunAllAsync();
        Assert.Equal(["all", "cars", "all"], _recorder.Everything);
    }

    [Fact]
    public async Task A_calculation_that_is_running_is_queued_again_but_a_collection_is_not()
    {
        Queue.Running = new Job(JobKind.Valuation);
        Assert.True(Queue.Add(new Job(JobKind.Valuation)));
        Queue.Running = new Job(JobKind.Focus, 1);
        Assert.False(Queue.Add(new Job(JobKind.Focus, 1)));
        Assert.True(Queue.Add(new Job(JobKind.Sweep, 1)));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Without_exchange_rates_no_site_is_called_and_the_bank_is_asked_again_later()
    {
        await ResumeAllAsync();
        _recorder.RatesStatus = RunStatus.Failed;
        Assert.Equal("rates health catalog value:all rules:1 rules:2 rules:3 rules:4 evidence expired", await RunAllAsync());
        Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal("", await RunAllAsync());
        Clock.Advance(TimeSpan.FromMinutes(1));
        _recorder.RatesStatus = RunStatus.Ok;
        Assert.StartsWith("rates health focus:1", await RunAllAsync());
    }

    [Theory]
    [InlineData(SourceCodes.Nhtsa, true)]
    [InlineData(SourceCodes.Geostat, true)]
    [InlineData(null, false)]
    public async Task Official_facts_are_read_while_one_of_their_sources_can_be_asked(string? left, bool read)
    {
        await using (var db = _app.Db())
            await db.Sources.Where(s => (s.Code == SourceCodes.Nhtsa || s.Code == SourceCodes.Geostat) && s.Code != left).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
        Assert.Equal(read, (await RunAllAsync()).Split(' ').Contains("evidence"));
    }

    /// <summary>start.ps1 -NoCollect.</summary>
    [Fact]
    public async Task Without_reading_sites_everything_else_is_still_done()
    {
        await ResumeAllAsync();
        await AddCheckAsync(); // from before the restart
        await AddCheckAsync(LiveCheckStatus.Running, Start.AddMinutes(-1));
        Queue.ReadsSites = false;
        await _runner.MarkInterruptedRunsAsync(default);
        await using (var db = _app.Db()) // nobody waits for what cannot happen
            Assert.All(await db.LiveChecks.ToListAsync(), c => Assert.Equal((LiveCheckStatus.Failed, "readingOff", Start, Start.AddDays(1)), (c.Status, c.Problem, c.FinishedAt!.Value, c.ExpiresAt!.Value)));
        Assert.Equal("value:all rules:1 rules:2 rules:3 rules:4 expired", await RunAllAsync());
        Queue.Add(new Job(JobKind.Catalog)); // what continuing mymarket.ge adds
        Queue.Add(new Job(JobKind.Valuation, Category: Categories.Cars)); // what PUT /cost-profiles/cars adds
        Assert.Equal("value:cars rules:1", await RunAllAsync());
        Queue.Add(new Job(JobKind.Catalog));
        Assert.Equal("", await RunAllAsync());
        Assert.Equal((0, null), (Queue.WaitingCount, Queue.Running)); // the status does not say that it runs
        Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal("value:all rules:1 rules:2 rules:3 rules:4 expired", await RunAllAsync());
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-03.dump"], Directory.GetFiles(_app.Backups, "*.dump").Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task Rates_are_not_asked_for_when_the_bank_is_switched_off()
    {
        await using (var db = _app.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Nbg).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
        Assert.DoesNotContain("rates", await RunAllAsync());
    }

    /// <summary>Georgia off (docs/PLAN_0.11.md, section 4.2): no Georgian site, but the rate and the official facts are no market.</summary>
    [Fact]
    public async Task With_Georgia_off_the_rate_and_the_facts_are_still_read_and_no_live_check_starts()
    {
        await ResumeAllAsync();
        var check = await AddCheckAsync();
        await using (var db = _app.Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { Markets = [MarketCodes.Usa] };
            await db.SaveChangesAsync();
        }
        var calls = (await RunAllAsync()).Split(' ');
        Assert.Contains("rates", calls);
        Assert.Contains("evidence", calls);
        Assert.DoesNotContain(calls, c => c.StartsWith("livecheck", StringComparison.Ordinal) || c == "catalog" || c.StartsWith("focus", StringComparison.Ordinal) || c.StartsWith("sweep", StringComparison.Ordinal));
        await using (var db = _app.Db())
            Assert.Equal(LiveCheckStatus.Queued, (await db.LiveChecks.SingleAsync(c => c.Id == check)).Status);
    }

    [Fact]
    public async Task A_failing_job_does_not_stop_the_others()
    {
        await ResumeAllAsync();
        _recorder.FailOn = "value:cars";
        _recorder.Calls.Clear();
        Assert.True(await _runner.RunNextAsync(default)); // backup
        Assert.True(await _runner.RunNextAsync(default)); // the day of each site
        Assert.True(await _runner.RunNextAsync(default)); // rates
        Assert.True(await _runner.RunNextAsync(default)); // catalog
        Assert.True(await _runner.RunNextAsync(default)); // the changes of shop prices, at once after a start
        Assert.False(await _runner.RunNextAsync(default)); // focus:1 fails while calculating: the worker pauses
        Assert.Null(Queue.Running);
        Assert.StartsWith("focus:2 health value:real_estate", await RunAllAsync());
    }

    /// <summary>The job Changes (docs/PLAN_0.12.md, section 9.1): at once after a start, then every 30 minutes; a failure never holds back the reading.</summary>
    [Fact]
    public async Task A_failing_Changes_job_does_not_hold_back_Focus_and_is_due_again_an_hour_later()
    {
        await ResumeAllAsync();
        for (var i = 0; i < 4; i++)
            Assert.True(await _runner.RunNextAsync(default)); // backup, the day of each site, rates, catalog
        await using (var db = _app.Db())
            await db.Database.ExecuteSqlRawAsync("alter table price_changes rename to price_changes_away");
        _recorder.Calls.Clear();
        Assert.False(await _runner.RunNextAsync(default)); // Changes fails: the worker pauses
        Assert.Null(Queue.ChangesAsOf);
        Assert.True(await _runner.RunNextAsync(default));
        Assert.StartsWith("focus:1", string.Join(" ", _recorder.Calls)); // within the hour the reading goes on
        await RunAllAsync();
        await using (var db = _app.Db())
            await db.Database.ExecuteSqlRawAsync("alter table price_changes_away rename to price_changes");

        Clock.Advance(TimeSpan.FromMinutes(59));
        await RunAllAsync();
        Assert.Null(Queue.ChangesAsOf);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await RunAllAsync();
        Assert.Equal(Clock.GetUtcNow(), Queue.ChangesAsOf);

        // After a finished run, not for 30 minutes; a run that found nothing moves the time too.
        Clock.Advance(TimeSpan.FromMinutes(29));
        await RunAllAsync();
        Assert.Equal(Clock.GetUtcNow().AddMinutes(-29), Queue.ChangesAsOf);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await RunAllAsync();
        Assert.Equal(Clock.GetUtcNow(), Queue.ChangesAsOf);
    }

    /// <summary>With Worker:Enabled false the jobs that read no site still run: Changes and KindIndex too (docs/PLAN_0.12.md, section 16, part 5).</summary>
    [Fact]
    public async Task Without_reading_sites_the_changes_and_the_price_index_of_kinds_are_still_written()
    {
        Queue.ReadsSites = false;
        var seed = new MarketSeed(_app.Db);
        var shops = await seed.ShopsAsync();
        // From Monday 16 Nov: the weeks of 16 and 23 Nov have ended by 2 Dec.
        var (monday, week2) = (new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 23));
        for (var i = 0; i < 21; i++)
            await seed.ItemAsync("phones", shops[i % 3], [new(100, monday, monday.AddDays(6)), new(95, week2, week2.AddDays(9))]);
        await RunAllAsync();
        Assert.NotNull(Queue.ChangesAsOf);
        await using var db = _app.Db();
        Assert.Equal(21, await db.PriceChanges.CountAsync());
        Assert.Equal([100m, 95m], await db.KindIndexWeeks.Where(w => w.KindCode == "phones").OrderBy(w => w.Week).Select(w => w.IndexValue!.Value).ToListAsync());
        await RunAllAsync(); // written once
        Assert.Equal(2, await db.KindIndexWeeks.CountAsync());
    }

    [Fact]
    public async Task A_restart_continues_the_schedule()
    {
        await ResumeAllAsync();
        await RunAllAsync();
        await _app.SaveAsync(new CollectionRun { SourceCode = SourceCodes.SsGe, StartedAt = Start, Status = RunStatus.Running });

        _runner = NewRunner();
        await _runner.MarkInterruptedRunsAsync(default);
        await using (var db = _app.Db())
            Assert.Equal((StopReason.Interrupted, 1), ((await db.CollectionRuns.SingleAsync(r => r.Status == RunStatus.Interrupted)).StopReason,
                await db.CollectionRuns.CountAsync(r => r.Status == RunStatus.Interrupted)));
        // No focus run, sweep, list of categories or rotation again: they ran today. The others have their own daily limit.
        Assert.Equal("check value:all rules:1 rules:2 rules:3 rules:4 evidence expired", await RunAllAsync());
    }

    /// <summary>"Update now" whose sites were read when the app stopped would else say "Reading…" for good, and count among the 5 open ones.</summary>
    [Fact]
    public async Task A_restart_reads_again_what_an_update_had_not_read_and_ends_the_rest()
    {
        static UpdateSitePlan Site(string code, int read) => new() { Source = code, Name = code, State = UpdateState.Reading, Read = read, Steps = [new("a", 1, false, []), new("a", 2, false, [])] };
        var open = new ShopUpdate { AskedAt = Start, Scope = UpdateScope.Search, State = UpdateState.Reading, Plan = new() { Sites = [Site("a", 0), Site("b", 1)] } };
        var one = new ShopUpdate { AskedAt = Start, Scope = UpdateScope.Site, SourceCode = "c", State = UpdateState.Reading, Plan = new() { Sites = [Site("c", 2)] } };
        var stopped = new ShopUpdate { AskedAt = Start, Scope = UpdateScope.Site, SourceCode = "d", State = UpdateState.Nothing, FinishedAt = Start, Plan = new() { Sites = [Site("d", 0)] } };
        await _app.SaveAsync(open, one, stopped);

        await NewRunner().MarkInterruptedRunsAsync(default);
        await using var db = _app.Db();
        var rows = await db.ShopUpdates.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        Assert.Equal((UpdateState.Reading, UpdateState.Waiting, null), (rows[0].State, rows[0].Plan.Sites[0].State, rows[0].Plan.Sites[0].Reason));
        Assert.Equal((UpdateState.Partly, UpdateReason.Interrupted), (rows[0].Plan.Sites[1].State, rows[0].Plan.Sites[1].Reason!.Value));
        Assert.Equal((UpdateState.Partly, UpdateState.Partly, Start), (rows[1].State, rows[1].Plan.Sites[0].State, rows[1].FinishedAt!.Value));
        Assert.Equal((UpdateState.Nothing, UpdateState.Nothing, UpdateReason.Stopped), (rows[2].State, rows[2].Plan.Sites[0].State, rows[2].Plan.Sites[0].Reason!.Value));
    }

    // ---- pages of the day ----

    private Task UsedAsync(string source, RunKind kind, int pages) => _app.SaveAsync(new SourceUsage { SourceCode = source, Day = new(2026, 12, 2), Kind = kind, Pages = pages });

    [Fact]
    public async Task A_target_without_a_free_page_waits_and_keeps_its_time()
    {
        await using (var db = _app.Db())
            await db.FocusTargets.Where(t => t.Id != 2).ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
        await UsedAsync(SourceCodes.SsGe, RunKind.Focus, 3); // all for watched products
        await UsedAsync(SourceCodes.SsGe, RunKind.Sweep, 1);
        Assert.DoesNotContain("focus:2", await RunAllAsync());
        await using (var db = _app.Db())
            Assert.Equal((null, null), await db.FocusTargets.Where(t => t.Id == 2).Select(t => new ValueTuple<DateTimeOffset?, DateTimeOffset?>(t.LastFocusRunAt, t.LastSweepAt)).SingleAsync());
        Clock.Advance(TimeSpan.FromHours(2)); // midnight
        var calls = await RunAllAsync();
        Assert.Contains("focus:2", calls);
        Assert.Contains("sweep:2", calls);
    }

    [Fact]
    public async Task A_target_whose_category_no_site_knows_is_not_due()
    {
        await ResumeAllAsync();
        await using (var db = _app.Db())
        {
            await db.FocusTargets.ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
            await db.SourceCategories.Where(c => c.SourceCode == SourceCodes.MyMarket).ExecuteDeleteAsync();
        }
        await _app.SaveAsync(new FocusTarget { Name = "Chairs", Category = Categories.General, CategoryCode = "chairs", SourceCodes = [SourceCodes.MyMarket], UpdatedAt = Start, CreatedAt = Start });
        Assert.DoesNotContain("focus", await RunAllAsync());
        await _app.SaveAsync(new SourceCategory { SourceCode = SourceCodes.MyMarket, ExternalId = "77", Name = "სკამები", CategoryCode = "chairs" });
        Assert.Contains("focus:5 health value:general rules:5 sweep:5", await RunAllAsync());
    }

    [Fact]
    public async Task Run_now_says_that_the_customer_started_it()
    {
        await ResumeAllAsync();
        await using (var db = _app.Db())
            await db.FocusTargets.Where(t => t.Id > 2).ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
        await RunAllAsync();
        Assert.Equal([false, false], _recorder.AtOnce); // cars and flats
        Queue.Add(new Job(JobKind.Focus, 2, AtOnce: true));
        await RunAllAsync();
        Assert.Equal([false, false, true], _recorder.AtOnce);
    }

    // ---- the whole market ----

    [Fact]
    public async Task What_the_slow_reading_brought_is_calculated_once_an_hour()
    {
        await RunAllAsync();
        _recorder.RotationReads = SourceCodes.SsGe;
        async Task<string> AfterAsync(int minutes)
        {
            Clock.Advance(TimeSpan.FromMinutes(minutes));
            await _app.SaveAsync(new Listing
            {
                SourceCode = SourceCodes.SsGe, ExternalId = $"{Clock.GetUtcNow().Ticks}", Url = "https://example.test/1", Title = "x", Category = Categories.RealEstate, CategoryCode = "flats",
                FirstSeen = Clock.GetUtcNow(), LastSeen = Clock.GetUtcNow(),
            });
            return await RunAllAsync();
        }
        Assert.Equal("rotation health value:real_estate rules:2", await AfterAsync(15));
        Assert.Equal("rotation health", await AfterAsync(15));
        Assert.DoesNotContain("value:real_estate", (await AfterAsync(15)).Split("rotation")[1]);
        Assert.Contains("value:real_estate", await AfterAsync(31));
        Assert.Equal([], _recorder.Everything[1..]);
    }

    // ---- live check ----

    private async Task<int> AddCheckAsync(LiveCheckStatus status = LiveCheckStatus.Queued, DateTimeOffset? startedAt = null, int? target = null)
    {
        var check = new LiveCheck { Name = "x", CategoryCode = "cars", SourceCodes = [SourceCodes.MyAuto], Status = status, CreatedAt = Start, StartedAt = startedAt, FocusTargetId = target };
        await _app.SaveAsync(check);
        return check.Id;
    }

    [Fact]
    public async Task A_live_check_comes_before_everything_else_that_reads()
    {
        await ResumeAllAsync();
        var (first, second) = (await AddCheckAsync(target: 1), await AddCheckAsync());
        Queue.Add(new Job(JobKind.Evaluate, 3));
        Assert.StartsWith($"rates health livecheck:{first} rules:1 livecheck:{second} catalog rules:3 focus:1", await RunAllAsync());
    }

    [Theory]
    [InlineData("focus:2", "livecheck:1 focus:2 ")]
    [InlineData("sweep:2", "livecheck:1 sweep:2 ")]
    [InlineData("rotation", "livecheck:1 expired")] // it comes back by itself
    public async Task Reading_for_nobody_stops_when_the_customer_wants_to_know_now(string running, string next)
    {
        _recorder.During = async call =>
        {
            if (call != running)
                return;
            _recorder.During = null;
            await AddCheckAsync();
            Queue.GiveWay();
        };
        var calls = await RunAllAsync();
        Assert.Contains($"{running} {next}", calls);
        Assert.Equal((0, null), (Queue.WaitingCount, Queue.Running));
    }

    [Fact]
    public async Task A_calculation_is_finished_before_a_live_check()
    {
        _recorder.During = async call =>
        {
            if (call != "value:all")
                return;
            _recorder.During = null;
            await AddCheckAsync();
            Queue.GiveWay();
        };
        Assert.Contains("value:all rules:1 rules:2 rules:3 rules:4 livecheck:1", await RunAllAsync());
    }

    /// <summary>"Save and follow" while something is calculated: what the check finds would be new, and told, although the customer looks at it.</summary>
    [Fact]
    public async Task What_is_followed_by_a_check_is_not_evaluated_before_the_check()
    {
        _recorder.During = async call =>
        {
            if (call != "value:all")
                return;
            _recorder.During = null;
            await _app.SaveAsync(new FocusTarget { Name = "Audi", Category = Categories.Cars, CategoryCode = "cars", SourceCodes = [SourceCodes.MyAuto], UpdatedAt = Start, CreatedAt = Start });
            await AddCheckAsync(target: 5);
        };
        Assert.Contains("value:all rules:1 rules:2 rules:3 rules:4 livecheck:1 rules:5", await RunAllAsync());
        Queue.Add(new Job(JobKind.Valuation));
        Assert.StartsWith("value:all rules:1 rules:2 rules:3 rules:4 rules:5", await RunAllAsync());
    }

    [Fact]
    public async Task A_check_that_was_cut_off_is_done_again_when_somebody_may_still_wait()
    {
        var recent = await AddCheckAsync(LiveCheckStatus.Running, Start.AddMinutes(-59));
        var old = await AddCheckAsync(LiveCheckStatus.Running, Start.AddMinutes(-61));
        await _runner.MarkInterruptedRunsAsync(default);
        await using var db = _app.Db();
        var checks = await db.LiveChecks.ToDictionaryAsync(c => c.Id);
        Assert.Equal((LiveCheckStatus.Queued, null), (checks[recent].Status, checks[recent].FinishedAt));
        Assert.Equal((LiveCheckStatus.Failed, "appClosed", Start), (checks[old].Status, checks[old].Problem, checks[old].FinishedAt!.Value));
    }

    // ---- failures ----

    [Fact]
    public async Task One_target_that_cannot_be_evaluated_does_not_silence_the_others()
    {
        _recorder.FailOn = "rules:2";
        Assert.Contains("value:all rules:1 rules:2 rules:3 rules:4 evidence", await RunAllAsync());
    }

    [Fact]
    public async Task A_failed_backup_is_told_once_and_tried_again_after_an_hour()
    {
        _runner = NewRunner(new Backup(_app.Backups, "no-such-program.exe", _app.Database.ConnectionString));
        Assert.StartsWith("rates", await RunAllAsync()); // everything else goes on
        Clock.Advance(TimeSpan.FromHours(1));
        await RunAllAsync();
        await using (var db = _app.Db())
            Assert.Equal((AlertKind.Health, "failed", null), await db.Alerts.Select(a => new ValueTuple<AlertKind, string?, string?>(a.Kind, a.Code, a.SourceCode)).SingleAsync());
        Assert.Null((await _app.GetAsync<Core.Dtos.StatusDto>("/status")).LastBackupAt);

        _runner = NewRunner();
        await RunAllAsync();
        Assert.Equal(["ge_deals-2026-12-02.dump"], Directory.GetFiles(_app.Backups, "*.dump").Select(Path.GetFileName));
        Assert.NotNull((await _app.GetAsync<Core.Dtos.StatusDto>("/status")).LastBackupAt);
    }

    [Fact]
    public async Task A_daily_job_that_failed_is_tried_again_after_an_hour_and_three_times_a_day()
    {
        Queue.ReadsSites = false;
        await using (var db = _app.Db())
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 2), ShopData.Milk("2nabiji", 3));
        _recorder.FailOn = "value:all";
        async Task<int> TriesAsync()
        {
            _recorder.Calls.Clear();
            for (var i = 0; i < 20; i++)
                await _runner.RunNextAsync(default); // a failure is a pause of the worker and no end
            return _recorder.Calls.Count(c => c == "value:all");
        }
        Assert.Equal(1, await TriesAsync());
        Assert.Contains("shops:day", _recorder.Calls); // the others go on
        Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(0, await TriesAsync());
        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, await TriesAsync());
        Clock.Advance(TimeSpan.FromHours(14)); // the next day
        for (var i = 0; i < 5; i++, Clock.Advance(TimeSpan.FromHours(1)))
            Assert.Equal((i, i < 3 ? 1 : 0), (i, await TriesAsync()));
        Clock.Advance(TimeSpan.FromHours(10));
        _recorder.FailOn = null;
        Assert.Equal(1, await TriesAsync());
        Clock.Advance(TimeSpan.FromMinutes(61));
        Assert.Equal(0, await TriesAsync()); // done for today
    }

    [Fact]
    public async Task Prices_of_shops_are_judged_once_a_day_also_without_reading_any_site()
    {
        Queue.ReadsSites = false;
        Assert.DoesNotContain("shops", await RunAllAsync()); // there is nothing to judge
        await using (var db = _app.Db())
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 2), ShopData.Milk("2nabiji", 3));
        Assert.Equal("shops:all myList tell chances shops:day myList tell chances brief marks", await RunAllAsync()); // first the facts, because another version of the data files is there
        Assert.Equal("", await RunAllAsync());
        await using (var db = _app.Db())
            Assert.Equal(ShopFacts.Version, (await db.Settings.SingleAsync()).FactsVersion);
        _recorder.FindsAreOld = true;
        Assert.Equal("shops:all myList tell chances", await RunAllAsync());
        _recorder.FindsAreOld = false;
        Clock.Advance(TimeSpan.FromHours(3)); // after midnight in Tbilisi
        Assert.Contains("shops:day myList tell chances", await RunAllAsync());
        Queue.Add(new Job(JobKind.ShopVerdicts)); // another limit for a good price
        Assert.Equal("shops:all myList tell chances", await RunAllAsync());
    }

    /// <summary>How ideas turned out (docs/PLAN_0.13.md, section 6.4): the ideas are written down once a day from 07:00 in Tbilisi, also without reading.</summary>
    [Fact]
    public async Task Ideas_are_written_down_once_a_day_from_7_also_without_reading_any_site()
    {
        Queue.ReadsSites = false;
        Assert.DoesNotContain("marks", await RunAllAsync()); // nothing to write down or judge
        await using (var db = _app.Db())
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 2), ShopData.Milk("2nabiji", 3));
        Assert.Contains("marks", await RunAllAsync()); // 22:00 in Tbilisi
        Assert.DoesNotContain("marks", await RunAllAsync());
        Clock.Advance(TimeSpan.FromHours(9) - TimeSpan.FromMinutes(1)); // 06:59 the next day
        Assert.DoesNotContain("marks", await RunAllAsync());
        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Contains("marks", await RunAllAsync());
    }

    [Fact]
    public async Task Niches_come_soon_after_the_first_readings_and_then_every_four_hours()
    {
        Queue.ReadsSites = false;
        await RunAllAsync();
        // Goods that were read just now.
        async Task SeeAsync(int price)
        {
            await using var db = _app.Db();
            if (!await db.Finds.AnyAsync())
            {
                await ShopData.ReadAsync(db, SourceCodes.Nabiji, TbilisiTime.Today(Clock), ShopData.Milk("2nabiji", price));
                db.Add(new Find { ProductId = (await db.ShopProducts.FirstAsync()).Id, KindCode = "milk", SeenOn = TbilisiTime.Today(Clock), Words = NpgsqlTypes.NpgsqlTsVector.Empty });
                await db.SaveChangesAsync();
            }
            var now = Clock.GetUtcNow();
            await db.ShopItems.ExecuteUpdateAsync(x => x.SetProperty(i => i.SeenAt, now));
        }
        await SeeAsync(3);
        Assert.Contains("niches tell", await RunAllAsync()); // the messages of his purchases, also on a day without judging
        // Nothing was found. New goods 15 minutes later are worked out at once, not in four hours.
        Clock.Advance(TimeSpan.FromMinutes(15));
        await SeeAsync(4);
        _recorder.Niches = 2;
        Assert.Contains("niches", await RunAllAsync());
        Clock.Advance(TimeSpan.FromMinutes(15));
        await SeeAsync(5);
        Assert.DoesNotContain("niches", await RunAllAsync());
        Clock.Advance(TimeSpan.FromHours(4));
        await SeeAsync(6);
        Assert.Contains("niches", await RunAllAsync());
    }

    /// <summary>Writes down the calls and leaves the same marks in the database as the real services.</summary>
    private sealed class Recorder : ICollectionService, IRateService, IValuationService, IRuleService, IAlertService, ILiveCheckService, IEvidenceCollector, IShopPriceService, IShopTargetService,
        INicheService, IFlipService, IChanceService, IBriefService, GeDeals.Valuation.Shops.IIdeaMarkService
    {
        public Func<Core.Data.AppDbContext> Db = null!;
        public TimeProvider Clock = null!;
        public List<string> Calls { get; } = [];
        /// <summary>The calculations that included listings without any news.</summary>
        public List<string> Everything { get; } = [];
        public RunStatus RatesStatus { get; set; } = RunStatus.Ok;
        public string? FailOn { get; set; }
        public bool TelegramConnected => false;
        /// <summary>What every focus run was told.</summary>
        public List<bool> AtOnce { get; } = [];
        /// <summary>Happens in the middle of a job that reads a site or calculates.</summary>
        public Func<string, Task>? During { get; set; }
        /// <summary>The site the slow reading has a run for. Null: nothing was due.</summary>
        public string? RotationReads { get; set; }

        private void Call(string name)
        {
            Calls.Add(name);
            if (name == FailOn)
                throw new InvalidOperationException("Test failure");
        }

        private async Task MiddleAsync(string name, CancellationToken ct)
        {
            if (During is { } during)
                await during(name);
            ct.ThrowIfCancellationRequested();
        }

        private async Task<CollectionResult> CollectAsync(RunKind kind, int target, CancellationToken ct)
        {
            Call($"{kind.ToString().ToLowerInvariant()}:{target}");
            await using var db = Db();
            var now = Clock.GetUtcNow();
            var row = await db.FocusTargets.SingleAsync(t => t.Id == target, ct);
            if (kind == RunKind.Focus)
                row.LastFocusRunAt = now;
            else
                row.LastSweepAt = now;
            var run = new CollectionRun { Kind = kind, SourceCode = row.SourceCodes[0], FocusTargetId = target, StartedAt = now, Status = RunStatus.Ok, ItemsSeen = 5 };
            db.Add(run);
            await db.SaveChangesAsync(ct);
            await MiddleAsync(Calls[^1], ct);
            return new CollectionResult([run.Id], 5, 0, 0);
        }

        public Task<CollectionResult> RunFocusTargetAsync(int focusTargetId, bool atOnce, CancellationToken ct)
        {
            AtOnce.Add(atOnce);
            return CollectAsync(RunKind.Focus, focusTargetId, ct);
        }

        public Task<CollectionResult> SweepFocusTargetAsync(int focusTargetId, CancellationToken ct) => CollectAsync(RunKind.Sweep, focusTargetId, ct);

        public async Task<CollectionResult> RotateAsync(CancellationToken ct)
        {
            Call("rotation");
            await MiddleAsync("rotation", ct);
            await using var db = Db();
            var run = new CollectionRun { Kind = RunKind.Rotation, SourceCode = RotationReads ?? SourceCodes.SsGe, StartedAt = Clock.GetUtcNow(), Status = RunStatus.Ok, ItemsSeen = 5 };
            db.Add(run);
            await db.SaveChangesAsync(ct);
            return new CollectionResult(RotationReads is null ? [] : [run.Id], 0, 0, 0);
        }

        public async Task<CollectionResult> RunAsync(int liveCheckId, CancellationToken ct)
        {
            Call($"livecheck:{liveCheckId}");
            await using var db = Db();
            await db.LiveChecks.Where(c => c.Id == liveCheckId).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, LiveCheckStatus.Done), ct);
            return new CollectionResult([], 0, 0, 0);
        }

        public Task DeleteExpiredAsync(CancellationToken ct)
        {
            Call("expired");
            return Task.CompletedTask;
        }

        Task<CollectionResult> IEvidenceCollector.RefreshAsync(CancellationToken ct)
        {
            Call("evidence");
            return Task.FromResult(new CollectionResult([], 0, 0, 0));
        }

        Task IShopPriceService.RecalculateAsync(IReadOnlyCollection<long>? productIds, CancellationToken ct)
        {
            Call(productIds is null ? "shops:all" : "shops");
            return Task.CompletedTask;
        }

        /// <summary>Written by another version.</summary>
        public bool FindsAreOld { get; set; }
        Task<bool> IShopPriceService.FindsAreOldAsync(CancellationToken ct) => Task.FromResult(FindsAreOld);
        Task IShopPriceService.WriteListingsAsync(bool everything, CancellationToken ct) => Task.CompletedTask;

        Task IShopPriceService.RecalculateDueAsync(CancellationToken ct)
        {
            Call("shops:day");
            return Task.CompletedTask;
        }

        /// <summary>What the next calculation of niches finds.</summary>
        public int Niches { get; set; }

        Task<int> INicheService.CalculateAsync(CancellationToken ct)
        {
            Call("niches");
            return Task.FromResult(Niches);
        }

        Task<Core.Dtos.NichesDto> INicheService.GetAsync(NicheChoices? choices, bool hidden, CancellationToken ct) => throw new NotSupportedException();
        Task<Core.Dtos.NicheDto?> INicheService.GetOneAsync(string key, CancellationToken ct) => throw new NotSupportedException();
        Task<NicheChoices> INicheService.SaveChoicesAsync(NicheChoices choices, CancellationToken ct) => throw new NotSupportedException();
        Task<bool> INicheService.MarkAsync(string key, NicheAction action, CancellationToken ct) => throw new NotSupportedException();

        Task<int> GeDeals.Valuation.Shops.IIdeaMarkService.WriteAsync(CancellationToken ct)
        {
            Call("marks");
            return Task.FromResult(0);
        }

        Task<int> GeDeals.Valuation.Shops.IIdeaMarkService.JudgeAsync(CancellationToken ct) => Task.FromResult(0);

        Task IBriefService.SendAsync(CancellationToken ct)
        {
            Call("brief");
            return Task.CompletedTask;
        }

        Task<BriefDto> IBriefService.GetAsync(BriefPeriod period, CancellationToken ct) => throw new NotSupportedException();
        Task<IdeasResultsDto> GeDeals.Valuation.Shops.IIdeaMarkService.ResultsAsync(int after, string? kind, CancellationToken ct) => throw new NotSupportedException();
        Task<IdeaRowsDto> GeDeals.Valuation.Shops.IIdeaMarkService.RowsAsync(string? kind, int page, CancellationToken ct) => throw new NotSupportedException();

        Task IShopTargetService.EvaluateAsync(CancellationToken ct)
        {
            Call("myList");
            return Task.CompletedTask;
        }

        Task IFlipService.TellAsync(CancellationToken ct)
        {
            Call("tell");
            return Task.CompletedTask;
        }

        Task IChanceService.TellAsync(CancellationToken ct)
        {
            Call("chances");
            return Task.CompletedTask;
        }

        Task<Core.Dtos.FlipsDto> IFlipService.ListAsync(CancellationToken ct) => throw new NotSupportedException();
        Task<Core.Dtos.FlipDto?> IFlipService.OneAsync(int id, CancellationToken ct) => throw new NotSupportedException();

        public Task StartAsync(ShopTarget target, CancellationToken ct) => throw new NotSupportedException();

        public Task<Core.Dtos.LiveCheckEstimateDto> EstimateAsync(ProductQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<int?> KeepAsync(int liveCheckId, int refreshMinutes, bool alerts, CancellationToken ct) => throw new NotSupportedException();

        public Task<CollectionResult> CheckMissingListingsAsync(CancellationToken ct)
        {
            Call("check");
            return Task.FromResult(new CollectionResult([], 0, 0, 0));
        }

        public async Task<IReadOnlyList<int>> RefreshCatalogAsync(CancellationToken ct)
        {
            Call("catalog");
            await using var db = Db();
            db.Add(new CollectionRun { Kind = RunKind.Catalog, SourceCode = SourceCodes.MyMarket, StartedAt = Clock.GetUtcNow(), Status = RunStatus.Ok });
            await db.SaveChangesAsync(ct);
            return [];
        }

        public async Task RefreshAsync(CancellationToken ct)
        {
            Call("rates");
            await using var db = Db();
            var now = Clock.GetUtcNow();
            db.Add(new CollectionRun { Kind = RunKind.Rates, SourceCode = SourceCodes.Nbg, StartedAt = now, Status = RatesStatus });
            if (RatesStatus == RunStatus.Ok && !await db.ExchangeRates.AnyAsync(ct))
                db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 2), GelPerUnit = 2.5m });
            await db.SaveChangesAsync(ct);
        }

        public async Task RecomputeAsync(string? category, bool everything, CancellationToken ct)
        {
            if (everything)
                Everything.Add(category ?? "all");
            Call("value:" + (category ?? "all"));
            await MiddleAsync(Calls[^1], ct);
        }

        public Task<int> EvaluateAsync(int focusTargetId, CancellationToken ct)
        {
            Call($"rules:{focusTargetId}");
            return Task.FromResult(0);
        }

        public Task TellSitesAsync(IReadOnlyList<string> newProblemSites, CancellationToken ct) => Task.CompletedTask;

        public Task CheckHealthAsync(IReadOnlyList<int> runIds, CancellationToken ct)
        {
            Assert.Single(runIds);
            Call("health");
            return Task.CompletedTask;
        }
    }
}
