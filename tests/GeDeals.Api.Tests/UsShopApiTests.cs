using System.Net;
using System.Net.Http.Json;
using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>
/// US shops in the API (docs/PLAN_0.14.md, sections 5.6 test 23, 7.6 and 9): Data health, Sites and the daily rows of sources do not grow with thousands of US
/// shops; the summary, the paged table, the owner's stop and the settings.
/// </summary>
public class UsShopApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await AbroadSetup.ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate us_shops, us_hours, us_items, us_prices restart identity cascade");
        await db.Database.ExecuteSqlRawAsync("delete from source_days where source_code like 'made-up-%'; delete from sources where code like 'made-up-%'");
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with { UsShops = row.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting>() } };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private DateOnly Today => TbilisiTime.DayOf(factory.Clock.GetUtcNow());

    private async Task MadeUpAsync(int count)
    {
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync($"""
            insert into sources (code, name, base_url, connector_level, enabled, min_seconds_between_requests, daily_page_limit, read_every_days, reader, market, offers_deleted)
            select 'made-up-' || i || '.com', 'Made up ' || i, 'https://made-up-' || i || '.com', 1, true, 6, 20, 1, 'shopify-us', 'US', 0 from generate_series(1, {count}) i;
            insert into us_shops (host, name, state, group_code, source_code, sells_used, off_by_owner, added_at, next_page, only_first_page)
            select 'made-up-' || i || '.com', 'Made up ' || i, 'Ok', 'home', 'made-up-' || i || '.com', false, false, now(), 1, false from generate_series(1, {count}) i;
            """);
    }

    [Fact]
    public async Task Thousands_of_US_shops_change_nothing_of_Data_health_Sites_and_the_daily_rows()
    {
        var usa = await factory.GetAsync<DataHealthDto>("/data/health");
        var dashboard = await factory.GetAsync<DashboardHealthDto>("/dashboards/health?market=US");
        var georgia = await factory.GetAsync<DashboardHealthDto>("/dashboards/health?market=GE");
        var sites = await factory.GetAsync<List<SourceDto>>("/sources?market=US");

        await MadeUpAsync(8000);

        Assert.Equal(Codes(usa), Codes(await factory.GetAsync<DataHealthDto>("/data/health")));
        Assert.Equal(dashboard.Counts, (await factory.GetAsync<DashboardHealthDto>("/dashboards/health?market=US")).Counts);
        Assert.Equal(georgia.Counts, (await factory.GetAsync<DashboardHealthDto>("/dashboards/health?market=GE")).Counts);
        Assert.Equal(sites.Select(s => s.Code), (await factory.GetAsync<List<SourceDto>>("/sources?market=US")).Select(s => s.Code));
        Assert.Equal(AbroadCatalog.Sources.Where(s => s.Market == MarketCodes.Usa).Select(s => s.Code).Order(), sites.Select(s => s.Code).Order());
        await using var db = factory.Db();
        await SourceDays.WriteAsync(db, factory.Clock.GetUtcNow(), default);
        Assert.False(await db.SourceDays.AnyAsync(d => d.SourceCode.StartsWith("made-up-")));
    }

    private static List<string> Codes(DataHealthDto health) =>
        [.. health.Markets.Where(m => m.Code == MarketCodes.Usa).SelectMany(m => m.Sources).Select(s => s.Code)];

    [Fact]
    public async Task The_summary_counts_the_shops_and_the_requests_against_6000_a_day_and_250_an_hour()
    {
        await MadeUpAsync(3);
        await using (var db = factory.Db())
        {
            await db.UsShops.Where(s => s.Host == "made-up-2.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.State, UsShopState.Refused).SetProperty(s => s.Reason, "Refused: HTTP 403"));
            await db.UsShops.Where(s => s.Host == "made-up-1.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.LastReadAt, factory.Clock.GetUtcNow()));
            db.UsShops.Add(new UsShop { Host = "waiting-shop.com", AddedAt = factory.Clock.GetUtcNow() });
            db.UsHours.Add(new UsHour { Hour = TbilisiTime.StartOfDayUtc(Today), Requests = 40, Bytes = 2_000_000 });
            db.UsItems.Add(new UsItem
            {
                SourceCode = "made-up-1.com", ExternalId = "1", Url = "https://made-up-1.com/products/a", Title = "Lamp", KindCode = "other", PriceUsd = 20,
                SeenAt = factory.Clock.GetUtcNow(), SeenOn = Today,
            });
            db.UsItems.Add(new UsItem
            {
                SourceCode = "made-up-1.com", ExternalId = "2", Url = "https://made-up-1.com/products/b", Title = "Chair", KindCode = "other", PriceUsd = 40,
                SeenAt = factory.Clock.GetUtcNow().AddDays(-5), SeenOn = Today.AddDays(-5),
            });
            await db.SaveChangesAsync();
        }
        var summary = await factory.GetAsync<UsShopsSummaryDto>("/us-shops/summary");
        Assert.Equal((4, 2, 1, 1), (summary.Shops, summary.Kept, summary.Refused, summary.Waiting));
        Assert.Equal((40, 6000, 250, 2_000_000L), (summary.SentToday, summary.DayLimit, summary.HourLimit, summary.BytesToday));
        // What the pauses between requests really allow in a day, below the limit.
        Assert.Equal(DailyPages.UsReachableADay, summary.ReachADay);
        Assert.Equal((7, 20, 15), (summary.RoundDays, summary.PagesAShop, summary.GapSeconds));
        // Not from a count over every item: shops read at least once, the newest page read, and the day of the oldest price.
        Assert.Equal((2, 1, false), (summary.Items, summary.ItemShops, summary.ItemsAbout));
        Assert.Equal((factory.Clock.GetUtcNow(), TbilisiTime.StartOfDayUtc(Today.AddDays(-5))), (summary.NewestAt!.Value, summary.OldestAt!.Value));
        // Read now: kept, not stopped, of a type switched on, and read at least once (made-up-3 never was).
        Assert.Equal(1, summary.ReadNow);
        Assert.Equal(UsShops.UserAgent, summary.UserAgent);
        Assert.Equal("Never read: Amazon, Walmart, Target, eBay, Best Buy", summary.NeverRead);
        Assert.Equal(12, summary.Groups.Count);
    }

    [Fact]
    public async Task The_round_counts_kept_shops_not_read_yet_and_leaves_out_types_switched_off()
    {
        await MadeUpAsync(3);
        await using (var db = factory.Db())
        {
            // Read 2 days ago: in its round. Kept 5 days ago and never read: 5 days late. A type switched off, read a month ago: not counted.
            await db.UsShops.Where(s => s.Host == "made-up-1.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.RoundDoneOn, Today.AddDays(-2)));
            await db.UsShops.Where(s => s.Host == "made-up-2.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.CheckedOn, Today.AddDays(-5)));
            await db.UsShops.Where(s => s.Host == "made-up-3.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.RoundDoneOn, Today.AddDays(-30)).SetProperty(s => s.GroupCode, "toys"));
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { UsShops = row.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting> { ["toys"] = new(false, 600) } } };
            await db.SaveChangesAsync();
        }
        Assert.Equal(12, (await factory.GetAsync<UsShopsSummaryDto>("/us-shops/summary")).RoundDays);
    }

    [Fact]
    public async Task The_table_is_paged_and_filtered_and_a_refused_shop_cannot_be_read_again()
    {
        await MadeUpAsync(60);
        await using (var db = factory.Db())
            await db.UsShops.Where(s => s.Host == "made-up-7.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.State, UsShopState.PasswordPage).SetProperty(s => s.Reason, GeDeals.Collectors.Http.SiteClient.PasswordPage));
        var first = await factory.GetAsync<UsShopsPageDto>("/us-shops");
        Assert.Equal((60, 20, 1), (first.Total, first.Rows.Count, first.Page));
        Assert.Equal(20, (await factory.GetAsync<UsShopsPageDto>("/us-shops?page=3")).Rows.Count);
        Assert.Empty((await factory.GetAsync<UsShopsPageDto>("/us-shops?page=4")).Rows);
        var password = Assert.Single((await factory.GetAsync<UsShopsPageDto>("/us-shops?state=passwordPage")).Rows);
        Assert.Equal(("made-up-7.com", false), (password.Host, password.CanReadAgain));
        Assert.Single((await factory.GetAsync<UsShopsPageDto>("/us-shops?q=made-up-13.")).Rows);

        var shop = first.Rows.First(r => r.Host == "made-up-1.com");
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(HttpMethod.Post, $"/us-shops/{shop.Id}/off")).StatusCode);
        var off = Assert.Single((await factory.GetAsync<UsShopsPageDto>("/us-shops?state=off")).Rows);
        Assert.True(off.CanReadAgain);
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(HttpMethod.Post, $"/us-shops/{shop.Id}/on")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await factory.SendAsync(HttpMethod.Post, $"/us-shops/{password.Id}/on")).StatusCode);
    }

    [Fact]
    public async Task Reading_US_shops_is_off_until_the_owner_switches_it_on_and_only_known_groups_and_numbers_are_taken()
    {
        await using (var db = factory.Db())
        {
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { UsShops = new UsShopSettings() };
            row.UsLane = new UsLaneState { PausedOn = [Today.AddDays(-1)] };
            await db.SaveChangesAsync();
        }
        Assert.False((await factory.GetAsync<UsShopSettings>("/settings/us-shops")).On);
        Assert.Equal(["groups"], await factory.RefusedAsync(HttpMethod.Put, "/settings/us-shops", new UsShopsInputDto(true, new Dictionary<string, UsGroupSetting> { ["boats"] = new(true, 100) }, null)));
        Assert.Equal(["groups"], await factory.RefusedAsync(HttpMethod.Put, "/settings/us-shops", new UsShopsInputDto(true, new Dictionary<string, UsGroupSetting> { ["toys"] = new(true, 123) }, null)));
        Assert.Equal(["leftOutKinds"], await factory.RefusedAsync(HttpMethod.Put, "/settings/us-shops", new UsShopsInputDto(true, null, ["no-such-kind"])));

        Assert.Equal(["groups"], await factory.RefusedAsync(HttpMethod.Put, "/settings/us-shops", new UsShopsInputDto(true, new Dictionary<string, UsGroupSetting> { ["toys"] = new(true, 1900) }, null)));
        // The usual number of a group stays allowed: fashion keeps 1,900.
        var saved = await factory.SendAsync<UsShopSettings>(HttpMethod.Put, "/settings/us-shops", new UsShopsInputDto(true, new Dictionary<string, UsGroupSetting> { ["toys"] = new(false, 300), ["fashion"] = new(true, 1900) }, null));
        Assert.True(saved.On);
        Assert.Equal(factory.Clock.GetUtcNow(), saved.OnSince);
        Assert.False(saved.Groups["toys"].On);
        await using var check = factory.Db();
        Assert.Empty((await check.Settings.AsNoTracking().SingleAsync()).UsLane.PausedOn);
        // Saving the other settings keeps these.
        var all = await factory.GetAsync<AppSettings>("/settings");
        Assert.True((await factory.SendAsync(HttpMethod.Put, "/settings", all with { UsShops = new UsShopSettings() })).IsSuccessStatusCode);
        Assert.True((await factory.GetAsync<UsShopSettings>("/settings/us-shops")).On);
    }

    [Fact]
    public async Task A_file_of_hosts_adds_candidates_and_says_what_it_dropped_and_the_summary_shows_the_check()
    {
        var csv = "domain,email,phone\nshop-a.com,owner@shop-a.com,+1 555 0100\nshop.example.co.uk,a@b.com,1\nwww.walmart.com,,\nshop-a.com,,\nshop-b.com,,\n";
        var result = await PostFileAsync(csv, "hosts.csv", "true");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var added = (await result.Content.ReadFromJsonAsync<UsImportResultDto>(JsonDefaults.Api))!;
        Assert.Equal((2, 1, 1, 1, 1, true), (added.Kept, added.NoHost, added.Duplicate, added.NeverRead, added.NotUs, added.DnsCheck));
        // The same file again: every host is known.
        var again = (await (await PostFileAsync(csv, "hosts.csv", "false")).Content.ReadFromJsonAsync<UsImportResultDto>(JsonDefaults.Api))!;
        Assert.Equal((0, 2), (again.Kept, again.Known));
        await using (var db = factory.Db())
            await db.UsShops.Where(s => s.Host == "shop-a.com").ExecuteUpdateAsync(x => x.SetProperty(s => s.State, UsShopState.NotShopify));
        var summary = await factory.GetAsync<UsShopsSummaryDto>("/us-shops/summary");
        // Nothing is read or due: the check may have 3,000, or from 20:00 Tbilisi what is left of the day.
        var share = DailyPages.UsCheckShare(0, 0, 0, 0, factory.Clock.GetUtcNow());
        Assert.Equal((2, 1, 0, share), (summary.ListHosts, summary.Checked, summary.ChecksToday, summary.CheckShare));
        Assert.Equal(1, summary.CheckDaysLeft); // one host waits: about 2.2 requests
        Assert.Equal(1, summary.Other);
    }

    [Fact]
    public async Task A_file_must_be_a_form_of_at_most_10_MB()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.SendAsync(HttpMethod.Post, "/us-shops/import", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostFileAsync("", "empty.txt", "false")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostFileAsync(new string('a', 10 * 1024 * 1024 + 1), "big.txt", "false")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostFileAsync("shop-a.com", "a.txt", "perhaps")).StatusCode);
    }

    private Task<HttpResponseMessage> PostFileAsync(string text, string name, string shopifyOnly)
    {
        var form = new MultipartFormDataContent { { new StringContent(shopifyOnly), "shopifyOnly" } };
        var file = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/csv");
        form.Add(file, "file", name);
        return factory.CreateClient().PostAsync("/api/us-shops/import", form);
    }
}
