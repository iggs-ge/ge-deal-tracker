using System.Net;
using System.Text.Json;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>How complete, fresh and safe the data is (docs/PLAN_0.10.md, section 8.6, tests 1, 2, 4 and 5).</summary>
public class DataHealthTests : IAsyncLifetime
{
    private const string Site = SourceCodes.Nabiji;
    /// <summary>The clock of the app says 2 December, 22:00 in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 2), Old = new(2026, 11, 28);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static ShopDraft Good(int number, ShopStock stock = ShopStock.InStock) =>
        new($"good-{number}", $"რძე \"ატენა\" {number},2% 1000მლ", 3 + number) { ShopCode = Site, Stock = stock, Url = $"https://2nabiji.example.com/{number}" };

    private async Task ReadAsync(DateOnly day, params ShopDraft[] drafts)
    {
        await using var db = _app.Db();
        await ShopData.ReadAsync(db, Site, day, drafts);
    }

    private async Task<SourceDto> SiteAsync() => (await _app.GetAsync<List<SourceDto>>("/sources")).Single(s => s.Code == Site);

    private async Task SiteGoodsAsync(int? goods)
    {
        await using var db = _app.Db();
        await db.Sources.Where(s => s.Code == Site).ExecuteUpdateAsync(s => s.SetProperty(x => x.SiteGoods, goods));
    }

    // ---- 1: shares ----

    /// <summary>A price is current for 7 days and every round ends within 6, so 7 days is fresh (docs/research/reading-check-2026-12-08.md).</summary>
    [Fact]
    public async Task Eight_of_ten_goods_seen_in_seven_days_is_80_percent()
    {
        var week = Today.AddDays(-8);
        await ReadAsync(week, [.. Enumerable.Range(1, 10).Select(i => Good(i, i <= 3 ? ShopStock.Unknown : ShopStock.InStock))]);
        await ReadAsync(Today, [.. Enumerable.Range(1, 8).Select(i => Good(i, i <= 3 ? ShopStock.Unknown : ShopStock.InStock))]);

        var site = await SiteAsync();
        Assert.Equal((10, 80m, 30m), (site.Goods, site.SeenIn7DaysPct, site.UnknownStockPct));
        var health = await _app.GetAsync<DataHealthDto>("/data/health");
        Assert.Equal((10, 1, 80m), (health.ShopPrices, health.Shops, health.SeenIn7DaysPct));
        Assert.Equal((week, week.AddDays(14)), (health.HistorySince, health.UsualFrom));
        // Data today on Home and Dashboards, Data health say the same days: both from the first shop price.
        var board = await _app.GetAsync<DashboardHealthDto>("/dashboards/health");
        Assert.Equal((health.HistorySince, health.UsualFrom), (board.HistorySince, board.UsualFrom));
        Assert.Equal((10, 0), (health.Products, health.InTwoOrMoreShops));
        var sources = await _app.GetAsync<List<SourceDto>>("/sources?market=GE");
        Assert.Equal((sources.Count(s => s.NeedsYou is not null), sources.Count(s => s.Health == SourceHealth.Error)), (health.NeedYou, health.Errors));
    }

    [Fact]
    public async Task Sites_that_need_you_are_those_of_Georgia_as_in_0_10()
    {
        // As seeded: the USA off, eBay and Best Buy off with their rules not read. They have their own line; the number is the one of the Georgia list it opens.
        var usa = await _app.GetAsync<List<SourceDto>>("/sources?market=US");
        Assert.Equal(2, usa.Count(s => s.NeedsYou is not null));
        var georgia = await _app.GetAsync<List<SourceDto>>("/sources?market=GE");
        var health = await _app.GetAsync<DataHealthDto>("/data/health");
        Assert.Equal((georgia.Count(s => s.NeedsYou is not null), georgia.Count(s => s.Health == SourceHealth.Error)), (health.NeedYou, health.Errors));
    }

    [Theory]
    [InlineData(1, false, null)]
    [InlineData(null, false, null)]
    [InlineData(400, true, 25.0)]
    [InlineData(100, true, 100.0)]
    public async Task The_number_of_the_site_counts_only_when_it_is_not_below_ours(int? siteGoods, bool trusted, double? share)
    {
        await ReadAsync(Today, [.. Enumerable.Range(1, 100).Select(i => Good(i))]);
        await SiteGoodsAsync(siteGoods);
        var site = await SiteAsync();
        Assert.Equal((100, trusted, (decimal?)share), (site.Goods, site.SiteGoodsTrusted, site.ShareOfSitePct));
    }

    [Fact]
    public async Task A_site_without_goods_has_no_shares()
    {
        var site = await SiteAsync();
        Assert.Equal((null, null, null, null, null), (site.SeenIn7DaysPct, site.UnknownStockPct, site.NotRecognisedPct, site.NewSinceYesterday, site.GoneSinceYesterday));
        var health = await _app.GetAsync<DataHealthDto>("/data/health");
        Assert.Equal((0, null, null, null), (health.ShopPrices, health.SeenIn7DaysPct, health.HistorySince, health.LastRestoreCheck));
        Assert.Equal(new SecondCopyDto(null, null, null, null), health.SecondCopy);
    }

    // ---- 2: one row a day ----

    [Fact]
    public async Task Source_days_are_written_once_a_day_and_give_new_and_gone_since_yesterday()
    {
        await ReadAsync(Old, [.. Enumerable.Range(1, 100).Select(i => Good(i))]);
        await using (var db = _app.Db())
        {
            var morning = ShopData.At(Today.AddDays(-1), SourceDays.Hour);
            Assert.True(await SourceDays.WriteAsync(db, morning, default) > 1);
            Assert.Equal(0, await SourceDays.WriteAsync(db, morning.AddHours(3), default)); // a second run on the same day changes nothing
            var row = await db.SourceDays.SingleAsync(d => d.SourceCode == Site);
            Assert.Equal((100, 100, 0, 100, morning), (row.Goods, row.AllGoods, row.Seen2d, row.Seen7d, row.At)); // read 4 days before
        }
        await ReadAsync(Today, [.. Enumerable.Range(101, 12).Select(i => Good(i))]);
        await using (var db = _app.Db())
        {
            await db.ShopItems.Where(i => i.ExternalId == "good-1" || i.ExternalId == "good-2" || i.ExternalId == "good-3")
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, Today));
            Assert.True(await SourceDays.WriteAsync(db, ShopData.At(Today, SourceDays.Hour + 2), default) > 1);
            var row = await db.SourceDays.SingleAsync(d => d.SourceCode == Site && d.Day == Today);
            Assert.Equal((109, 112, 12, 109), (row.Goods, row.AllGoods, row.Seen2d, row.Seen7d));
        }
        var site = await SiteAsync();
        Assert.Equal((12, 3), (site.NewSinceYesterday, site.GoneSinceYesterday));
    }

    [Fact]
    public async Task Since_yesterday_needs_two_days_one_after_the_other()
    {
        await using var db = _app.Db();
        db.AddRange(new SourceDay { SourceCode = Site, Day = Today.AddDays(-3), Goods = 5, AllGoods = 5 }, new SourceDay { SourceCode = Site, Day = Today, Goods = 9, AllGoods = 9 });
        await db.SaveChangesAsync();
        Assert.Empty(await SourceDays.SinceYesterdayAsync(db, Today, default));
        Assert.Null((await SiteAsync()).NewSinceYesterday);
    }

    [Fact]
    public async Task Since_yesterday_waits_for_the_row_of_today()
    {
        await using var db = _app.Db();
        db.AddRange(new SourceDay { SourceCode = Site, Day = Today.AddDays(-2), Goods = 5, AllGoods = 5 }, new SourceDay { SourceCode = Site, Day = Today.AddDays(-1), Goods = 9, AllGoods = 9 });
        await db.SaveChangesAsync();
        Assert.Empty(await SourceDays.SinceYesterdayAsync(db, Today, default)); // before 06:00 the change of the day before is not "since yesterday"
        Assert.Equal((4, 0), (await SourceDays.SinceYesterdayAsync(db, Today.AddDays(-1), default))[Site]);
    }

    [Fact]
    public async Task The_worker_writes_the_day_after_six_and_not_before()
    {
        _app.Clock.Advance(TimeSpan.FromHours(7)); // 05:00 of 3 December
        while (await _app.Runner.RunNextAsync(default)) { }
        await using (var db = _app.Db())
            Assert.False(await db.SourceDays.AnyAsync());
        _app.Clock.Advance(TimeSpan.FromHours(1));
        while (await _app.Runner.RunNextAsync(default)) { }
        await using (var db = _app.Db())
            Assert.Equal(await db.Sources.CountAsync(s => s.Reader != UsShops.Reader), await db.SourceDays.CountAsync(d => d.Day == Today.AddDays(1)));
    }

    // ---- 4: checked restore ----

    private BackupChecker Checker => _app.Services.GetRequiredService<BackupChecker>();
    private Backup Backup => _app.Services.GetRequiredService<Backup>();
    private string Scratch => _app.Database.Name + "_restorecheck";

    [Fact]
    public async Task A_restore_with_every_row_passes_and_leaves_no_database()
    {
        await ReadAsync(Today, Good(1), Good(2));
        await Backup.DailyAsync(Today, default);
        var counts = await Backup.ReadCountsAsync(Backup.FileOf(Today), default);
        Assert.Equal(2, counts!.Before["shop_items"]);
        Assert.Equal(counts.Before, counts.After);

        var check = await Checker.CheckAsync(default);
        Assert.True(check.Ok, check.Problem);
        Assert.Equal(("ge_deals-2026-12-02.dump", 2L, 2L), (check.File, check.Counts["shop_items"], check.Counts["shop_prices"]));
        Assert.False(await Backup.ScratchExistsAsync(Scratch, default));

        var health = await _app.GetAsync<DataHealthDto>("/data/health");
        Assert.Equal((true, null, false), (health.LastRestoreCheck!.Ok, health.LastRestoreCheck.Problem, health.RestoreCheckRunning));
        var status = await _app.GetAsync<StatusDto>("/status");
        Assert.Equal((check.At, (bool?)true), (status.LastRestoreCheckAt!.Value, status.LastRestoreCheckOk));
    }

    [Fact]
    public async Task A_restore_with_a_row_missing_fails_and_names_the_table()
    {
        await ReadAsync(Today, Good(1), Good(2));
        await Backup.DailyAsync(Today, default);
        // As if a row of shop_prices had been counted but was not in the dump.
        var file = Backup.CountsOf(Backup.FileOf(Today));
        var counts = JsonSerializer.Deserialize<BackupCounts>(await File.ReadAllTextAsync(file), JsonDefaults.Storage)!;
        counts.Before["shop_prices"]++;
        counts.After["shop_prices"]++;
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(counts, JsonDefaults.Storage));

        var check = await Checker.CheckAsync(default);
        Assert.False(check.Ok);
        Assert.Contains("shop_prices: 2 rows in the copy, 3 in the database", check.Problem);
        Assert.DoesNotContain("shop_items", check.Problem);
        Assert.False(await Backup.ScratchExistsAsync(Scratch, default));
    }

    [Fact]
    public async Task A_backup_without_counts_is_restored_but_not_compared()
    {
        await ReadAsync(Today, Good(1), Good(2));
        await Backup.DailyAsync(Today, default);
        File.Delete(Backup.CountsOf(Backup.FileOf(Today))); // as a dump made before version 0.10

        var check = await Checker.CheckAsync(default);
        Assert.Equal((false, BackupChecker.NotCompared, 2L), (check.Ok, check.Problem, check.Counts["shop_items"]));
        Assert.StartsWith("Restored, but not compared", check.Problem); // the web tells it apart from a failure by these words
        Assert.False(await Backup.ScratchExistsAsync(Scratch, default));
        Assert.Equal(BackupChecker.NotCompared, (await _app.GetAsync<DataHealthDto>("/data/health")).LastRestoreCheck!.Problem);
    }

    [Fact]
    public async Task Without_enough_free_disk_nothing_is_restored()
    {
        await Backup.DailyAsync(Today, default);
        _app.Disks.Free = 1000;
        var check = await Checker.CheckAsync(default);
        Assert.False(check.Ok);
        Assert.Matches(@"^Not checked: not enough free disk space \(needs [0-9]+\.[0-9] GB\)\.$", check.Problem);
        Assert.False(await Backup.ScratchExistsAsync(Scratch, default));
        Assert.Empty(check.Counts);
    }

    [Fact]
    public async Task Without_a_backup_there_is_nothing_to_check()
    {
        var check = await Checker.CheckAsync(default);
        Assert.Equal((false, "There is no daily backup yet."), (check.Ok, check.Problem));
    }

    [Fact]
    public async Task The_button_starts_one_check_at_a_time()
    {
        await Backup.DailyAsync(Today, default);
        Assert.Equal(HttpStatusCode.Accepted, (await _app.SendAsync(HttpMethod.Post, "/data/restore-check")).StatusCode);
        var second = await _app.SendAsync(HttpMethod.Post, "/data/restore-check");
        // The first one may be over already on a quick machine; then the second one starts.
        Assert.True(second.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Accepted, second.StatusCode.ToString());
        for (var i = 0; i < 600 && Checker.Running; i++)
            await Task.Delay(100);
        await using var db = _app.Db();
        Assert.True(await db.BackupChecks.AnyAsync(c => c.Kind == BackupCheckKind.Restore && c.Ok));
    }

    // ---- 5: second copy ----

    private string Drive => Path.Combine(_app.Backups, "..", "drive-e") + Path.DirectorySeparatorChar;

    private async Task ChooseDriveAsync()
    {
        Directory.CreateDirectory(Drive);
        _app.Disks.List.Add(new(Drive, "USB", 1 << 30, true));
        var settings = await _app.GetAsync<AppSettings>("/settings");
        await _app.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = Drive });
    }

    [Fact]
    public async Task Only_a_drive_of_the_list_can_be_chosen()
    {
        var settings = await _app.GetAsync<AppSettings>("/settings");
        Assert.Equal(["backupCopyFolder"], await _app.RefusedAsync(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = @"Z:\" }));
        await ChooseDriveAsync();
        Assert.Equal(Drive, Assert.Single(await _app.GetAsync<List<DriveDto>>("/data/drives")).Root);
        Assert.Equal(Drive, (await _app.GetAsync<AppSettings>("/settings")).BackupCopyFolder);
        Assert.Equal(0, _app.Queue.WaitingCount); // a drive alone changes no advice
        // The chosen one stays possible while it is not connected.
        _app.Disks.List.Clear();
        await _app.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = Drive, MinComparables = 13 });
        Assert.Equal(1, _app.Queue.WaitingCount);
    }

    [Fact]
    public async Task The_daily_backup_is_copied_and_the_copy_keeps_fourteen_and_the_first_of_the_month()
    {
        await ChooseDriveAsync();
        var target = Backup.CopyFolder(Drive);
        Assert.Equal(Path.Combine(Drive, Backup.CopyFolderName, _app.Database.Name), target); // a test database is no ge_deals
        Directory.CreateDirectory(target);
        for (var day = new DateOnly(2026, 11, 16); day < Today; day = day.AddDays(1)) // 16 files
            await File.WriteAllTextAsync(Path.Combine(target, $"ge_deals-{day:yyyy-MM-dd}.dump"), "");

        await Backup.DailyAsync(Today, default);
        await Checker.CopyAsync(Today, default);
        var files = Directory.GetFiles(target).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Contains("ge_deals-2026-12-02.dump.counts.json", files);
        Assert.Equal([.. Enumerable.Range(0, 14).Select(i => $"ge_deals-{Today.AddDays(-i):yyyy-MM-dd}.dump").Append("ge_deals-2026-11-16.dump").Order(StringComparer.Ordinal)],
            files.Where(f => f!.EndsWith(".dump", StringComparison.Ordinal)));
        Assert.Equal(new FileInfo(Backup.FileOf(Today)).Length, new FileInfo(Path.Combine(target, "ge_deals-2026-12-02.dump")).Length);

        var copy = (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy;
        Assert.Equal((Drive, null), (copy.Folder, copy.MissingSince));
        Assert.NotNull(copy.At);
        Assert.Equal(copy.At, (await _app.GetAsync<StatusDto>("/status")).SecondCopyAt);
    }

    [Fact]
    public async Task A_missing_drive_is_told_and_tried_again_at_the_next_backup()
    {
        await ChooseDriveAsync();
        Directory.Delete(Drive, true);
        await Backup.DailyAsync(Today, default);
        await Checker.CopyAsync(Today, default); // no exception
        _app.Clock.Advance(TimeSpan.FromDays(1));
        await Checker.CopyAsync(Today, default);
        var copy = (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy;
        Assert.Equal((null, ApiFactory.Start, $"Drive {Drive.TrimEnd('\\', '/')} is not connected."), (copy.At, copy.MissingSince, copy.Problem));

        Directory.CreateDirectory(Drive);
        await Checker.CopyAsync(Today, default);
        copy = (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy;
        Assert.Equal((ApiFactory.Start.AddDays(1), null, null), (copy.At, copy.MissingSince, copy.Problem));
    }

    [Fact]
    public async Task The_state_of_the_second_copy_is_that_of_the_drive_chosen_now()
    {
        await ChooseDriveAsync();
        await Backup.DailyAsync(Today, default);
        await Checker.CopyAsync(Today, default);
        var copied = (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy.At;
        Assert.NotNull(copied);

        var other = Path.Combine(_app.Backups, "..", "drive-f") + Path.DirectorySeparatorChar;
        _app.Disks.List.Add(new(other, "Disk", 1 << 30, false));
        var settings = await _app.GetAsync<AppSettings>("/settings");
        await _app.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = other });
        Assert.Equal(new SecondCopyDto(other, null, null, null), (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy); // nothing on it yet
        Assert.Null((await _app.GetAsync<StatusDto>("/status")).SecondCopyAt);

        _app.Clock.Advance(TimeSpan.FromDays(1));
        await Checker.CopyAsync(Today, default); // drive-f is not there
        var missing = (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy;
        Assert.Equal((null, ApiFactory.Start.AddDays(1)), (missing.At, missing.MissingSince));

        await _app.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = Drive });
        Assert.Equal(new SecondCopyDto(Drive, copied, null, null), (await _app.GetAsync<DataHealthDto>("/data/health")).SecondCopy); // that failure was on the other drive
    }
}
