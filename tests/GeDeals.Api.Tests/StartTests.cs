using System.Net;
using System.Net.Http.Json;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.FakeSites;

namespace GeDeals.Api.Tests;

/// <summary>Backups, and what the app does before and after it opens.</summary>
public class StartTests : IAsyncLifetime
{
    private const string LastVersion = "20261202185939_AddLastMissedOn";
    private static readonly DateTimeOffset Now = ApiFactory.Start;
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.Database.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private string[] Files() => Directory.Exists(_app.Backups) ? [.. Directory.GetFiles(_app.Backups).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)] : [];

    // ---- backup ----

    [Fact]
    public async Task A_backup_is_a_whole_file_or_none()
    {
        await new Backup(_app.Backups, Backup.PgDump, _app.Database.ConnectionString).DailyAsync(new(2026, 12, 2), default);
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
        await using (var file = File.OpenRead(Path.Combine(_app.Backups, "ge_deals-2026-12-02.dump")))
        {
            var start = new byte[5];
            await file.ReadExactlyAsync(start);
            Assert.Equal("PGDMP"u8.ToArray(), start);
        }

        var broken = new Backup(_app.Backups, Backup.PgDump, _app.Database.ConnectionString.Replace(_app.Database.Name, "ge_deals_test_none"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => broken.DailyAsync(new(2026, 12, 2), default)); // the good file of that day stays
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => broken.DailyAsync(new(2026, 12, 3), default));
        Assert.Contains("ge_deals_test_none", error.Message);
        Assert.DoesNotContain(new Npgsql.NpgsqlConnectionStringBuilder(_app.Database.ConnectionString).Password!, error.ToString());
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
    }

    [Fact]
    public async Task A_daily_dump_has_its_counts_as_soon_as_it_has_its_name()
    {
        var backup = new Backup(_app.Backups, Backup.PgDump, _app.Database.ConnectionString);
        var dump = backup.FileOf(new(2026, 12, 2));
        var withoutCounts = false;
        using var done = new CancellationTokenSource();
        // A check of the newest backup that starts in between would find no counts.
        var watch = Task.Run(async () =>
        {
            while (!done.IsCancellationRequested)
            {
                withoutCounts |= File.Exists(dump) && !File.Exists(Backup.CountsOf(dump));
                await Task.Yield();
            }
        });
        await backup.DailyAsync(new(2026, 12, 2), default);
        await done.CancelAsync();
        await watch;
        Assert.False(withoutCounts);
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
    }

    [Fact]
    public async Task The_last_fourteen_backups_and_the_first_of_every_month_stay()
    {
        Directory.CreateDirectory(_app.Backups);
        void Add(string name) => File.WriteAllText(Path.Combine(_app.Backups, name), "");
        for (var day = new DateOnly(2026, 10, 20); day <= new DateOnly(2026, 12, 1); day = day.AddDays(1))
            Add($"ge_deals-{day:yyyy-MM-dd}.dump");
        string[] others = ["before-update-2026-01-01-000000.dump", "ge_deals-2026-01-01.dump.txt", "ge_deals.dump", "notes.txt"];
        Array.ForEach(others, Add);

        await new Backup(_app.Backups, Backup.PgDump, _app.Database.ConnectionString).DailyAsync(new(2026, 12, 2), default);
        var last = Enumerable.Range(0, 14).Select(i => $"ge_deals-{new DateOnly(2026, 12, 2).AddDays(-i):yyyy-MM-dd}.dump"); // 19 November to 2 December
        Assert.Equal([.. others.Concat(last).Append("ge_deals-2026-10-20.dump").Append("ge_deals-2026-11-01.dump").Append("ge_deals-2026-12-02.dump.counts.json").Order(StringComparer.Ordinal)], Files());
    }

    /// <summary>
    /// The licences ask that copies of offers abroad are deleted (docs/PLAN_0.11.md, section 6.3): the daily dump and the dump before an update keep the table
    /// abroad_offers, never its rows. Everything else is whole.
    /// </summary>
    [Fact]
    public async Task Backups_keep_no_offer_abroad()
    {
        int sources;
        await using (var db = _app.Db())
        {
            await GeDeals.Core.Data.DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            sources = await db.Sources.CountAsync();
            var now = DateTimeOffset.UtcNow;
            db.AddRange(Enumerable.Range(1, 3).Select(i => new AbroadOffer
            {
                SourceCode = "ebay-us", ExternalId = $"v1|{i}|0", Market = MarketCodes.Usa, Title = "LEGO 43240", Price = 49.99m, Currency = "USD",
                Url = $"https://www.ebay.com/itm/{i}", UsKey = $"ebay-us:{i}", ReadAt = now, ShowUntil = now.AddHours(6), DeleteAt = now.AddHours(24),
            }));
            await db.SaveChangesAsync();
        }
        var backup = new Backup(_app.Backups, Backup.PgDump, _app.Database.ConnectionString);
        await backup.DailyAsync(new(2026, 12, 2), default);
        await backup.BeforeUpdateAsync(Now, default);

        var scratch = _app.Database.Name + "_offers";
        foreach (var dump in Directory.GetFiles(_app.Backups, "*.dump"))
        {
            await backup.CreateScratchAsync(scratch, default);
            try
            {
                await backup.RestoreAsync(dump, scratch, default);
                var builder = new Npgsql.NpgsqlConnectionStringBuilder(_app.Database.ConnectionString) { Database = scratch, Pooling = false };
                await using var connection = new Npgsql.NpgsqlConnection(builder.ConnectionString);
                await connection.OpenAsync();
                async Task<long> RowsAsync(string table)
                {
                    await using var command = new Npgsql.NpgsqlCommand($"select count(*) from {table}", connection);
                    return (long)(await command.ExecuteScalarAsync())!;
                }
                Assert.Equal((0L, (long)sources), (await RowsAsync("abroad_offers"), await RowsAsync("sources")));
            }
            finally
            {
                await backup.DropScratchAsync(scratch, default);
            }
        }
        Assert.Equal(2, Directory.GetFiles(_app.Backups, "*.dump").Length);
        await using (var db = _app.Db())
            Assert.Equal(3, await db.AbroadOffers.CountAsync()); // the database itself keeps them until their time
    }

    // ---- start ----

    [Fact]
    public async Task The_database_is_saved_before_it_is_updated()
    {
        await using (var db = _app.Db())
            await db.GetService<IMigrator>().MigrateAsync(LastVersion);
        Assert.Equal(HttpStatusCode.OK, (await _app.CreateClient().GetAsync("/api/health")).StatusCode);
        Assert.Equal(["before-update-2026-12-02-220000.dump"], Files());
        await using (var db = _app.Db())
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.NotNull((await _app.GetAsync<StatusDto>("/status")).LastBackupAt);
    }

    [Fact]
    public async Task Without_a_backup_nothing_is_updated_and_the_app_does_not_open()
    {
        await using (var db = _app.Db())
            await db.GetService<IMigrator>().MigrateAsync(LastVersion);
        _app.PgDump = "no-such-program.exe";
        Assert.ThrowsAny<Exception>(() => _app.Services);
        await using (var db = _app.Db())
            Assert.Equal(LastVersion, (await db.Database.GetAppliedMigrationsAsync()).Last());
    }

    private async Task SaveCarsAsync() => await _app.SaveAsync([.. Enumerable.Range(0, 13).Select(i => new Listing
    {
        SourceCode = SourceCodes.MyAuto, ExternalId = $"{i}", Url = "https://example.test/1", Title = "Toyota Prius", Category = Categories.Cars, CategoryCode = null,
        City = "თბილისი", DealType = DealType.Sale, Attributes = new() { Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", CustomsCleared = true, RightHandDrive = false, Mileage = 100_000 },
        Price = 20_000 + i, Currency = "GEL", PriceGel = 20_000 + i, PriceUsd = 8_000, FirstSeen = Now.AddDays(-20), LastSeen = Now, MarketSeenAt = Now,
    })]);

    [Fact]
    public async Task Listings_have_advice_at_the_first_request_also_without_the_worker()
    {
        await SaveCarsAsync();
        var first = (await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings")).Items[0];
        Assert.Equal((Verdict.Skip, 12), (first.Valuation!.Verdict, first.Valuation.Comparables)); // the 12 others
        Assert.Empty(Files()); // the tables were up to date
    }

    [Fact]
    public async Task A_start_with_advice_calculates_nothing()
    {
        await SaveCarsAsync();
        await using (var db = _app.Db())
        {
            db.Add(new ListingValuation { ListingId = await db.Listings.MinAsync(l => l.Id), Verdict = Verdict.Skip, ComputedAt = Now });
            await db.SaveChangesAsync();
        }
        Assert.Equal(1, (await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings")).Items.Count(l => l.Valuation is not null));
    }

    [Fact]
    public async Task A_failed_first_calculation_does_not_stop_the_start()
    {
        await SaveCarsAsync();
        await using (var db = _app.Db())
            await db.Database.ExecuteSqlRawAsync("alter table product_groups rename to product_groups_gone");
        Assert.Equal(HttpStatusCode.OK, (await _app.CreateClient().GetAsync("/api/health")).StatusCode);
        await using (var db = _app.Db())
            await db.Database.ExecuteSqlRawAsync("alter table product_groups_gone rename to product_groups");
    }

    // ---- the worker in the app ----

    [Fact]
    public async Task The_worker_starts_with_the_app_and_works()
    {
        _app.Sites.Answer = url => url.Contains("nbg.gov.ge") ? Ok(Fixture("nbg.json")) : new HttpResponseMessage(HttpStatusCode.Forbidden);
        _app.WithWorker = true;
        using var client = _app.CreateClient();
        await using var db = _app.Db();
        for (var i = 0; i < 300 && !await db.CollectionRuns.AnyAsync(r => r.Kind == RunKind.Rates && r.Status == RunStatus.Ok); i++)
            await Task.Delay(100);
        Assert.True(await db.ExchangeRates.AnyAsync(r => r.Currency == "USD"));
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files()); // the first thing it does
    }

    [Fact]
    public async Task Without_reading_sites_new_costs_still_change_the_advice()
    {
        await SaveCarsAsync();
        _app.WithWorker = true;
        await using var working = _app.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["Worker:Enabled"] = "false" })));
        using var client = working.CreateClient();
        var saved = await client.PutAsJsonAsync("/api/cost-profiles/cars", new { costs = Array.Empty<object>(), costsSet = true, negotiationPct = 5, minProfitGel = (decimal?)null });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        await using var db = _app.Db();
        for (var i = 0; i < 300 && await db.ListingValuations.AnyAsync(v => !v.CostsSet); i++)
            await Task.Delay(100);
        Assert.Equal(13, await db.ListingValuations.CountAsync(v => v.CostsSet));
        for (var i = 0; i < 300 && !Files().Contains("ge_deals-2026-12-02.dump"); i++)
            await Task.Delay(100);
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
        Assert.Empty(_app.Sites.Requests);
    }

    [Fact]
    public async Task A_copy_on_another_port_reads_no_site_unless_it_is_told_to()
    {
        _app.WithWorker = true;
        await using var copy = _app.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = "5081" })));
        using var client = copy.CreateClient();
        for (var i = 0; i < 300 && !Files().Contains("ge_deals-2026-12-02.dump"); i++) // the backup comes after the worker has decided; its counts come before the dump has its name
            await Task.Delay(100);
        Assert.Equal(["ge_deals-2026-12-02.dump", "ge_deals-2026-12-02.dump.counts.json"], Files());
        Assert.False(copy.Services.GetRequiredService<JobQueue>().ReadsSites);
        Assert.Empty(_app.Sites.Requests);
    }

    [Fact]
    public void A_copy_of_the_app_with_another_database_keeps_its_backups_apart()
    {
        Assert.Equal(ProjectPaths.DailyBackups, Backup.FolderOf("Host=127.0.0.1;Database=ge_deals"));
        Assert.Equal(Path.Combine(ProjectPaths.DailyBackups, "ge_deals_test_x"), Backup.FolderOf(_app.Database.ConnectionString.Replace(_app.Database.Name, "ge_deals_test_x")));
    }
}
