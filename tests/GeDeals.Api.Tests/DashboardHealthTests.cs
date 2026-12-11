using System.Net;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>Data health, day by day (docs/PLAN_0.12.md, sections 11 and 15.2, DashboardHealthTests).</summary>
public class DashboardHealthTests : IAsyncLifetime
{
    /// <summary>The clock of the app says 2 December, 22:00 in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 2), Yesterday = Today.AddDays(-1), Old = Today.AddDays(-5);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private Task<DashboardHealthDto> HealthAsync(string query = "") => _app.GetAsync<DashboardHealthDto>("/dashboards/health" + query);

    /// <param name="seen">In 7 days. The 2 days of 0.10 are half of it, and count for nothing.</param>
    private static SourceDay Row(string code, DateOnly day, int goods, int? seen, int failed = 0) =>
        new() { SourceCode = code, Day = day, At = new DateTimeOffset(day.ToDateTime(new TimeOnly(2, 0)), TimeSpan.Zero), Goods = goods, AllGoods = goods, Seen2d = (seen ?? 0) / 2, Seen7d = seen, FailedRuns = failed };

    private async Task<string[]> GeorgiaAsync(int count)
    {
        await using var db = _app.Db();
        return [.. await db.Sources.Where(s => s.Market == MarketCodes.Georgia).OrderBy(s => s.Code).Select(s => s.Code).Take(count).ToListAsync()];
    }

    [Fact]
    public async Task The_share_seen_in_7_days_is_weighted_by_goods_and_a_day_without_a_row_stays_empty()
    {
        var (a, b) = await GeorgiaAsync(2) is [var x, var y] ? (x, y) : throw new InvalidOperationException();
        await _app.SaveAsync(Row(a, Today, 1_000, 1_000), Row(b, Today, 9_000, 0, failed: 2), Row(a, Yesterday, 1_000, 500));

        var health = await HealthAsync("?show=all");

        Assert.Equal((14, Today.AddDays(-13), Yesterday), (health.Period, health.From, health.FirstDay));
        Assert.Equal(Enumerable.Range(0, 14).Select(i => health.From.AddDays(i)), health.Days.Select(d => d.Day));
        var today = health.Days[^1];
        // 1,000 of 10,000 goods, not the middle of 100% and 0%.
        Assert.Equal((2, 10_000, 1_000, 500, 10.0m, 2), (today.Sites, today.Goods, today.Seen7d, today.Seen2d, today.SharePct, today.FailedRuns));
        Assert.Equal(50.0m, health.Days[^2].SharePct);
        Assert.All(health.Days.SkipLast(2), d => Assert.Equal((0, (decimal?)null, (DateTimeOffset?)null), (d.Sites, d.SharePct, d.At)));
        Assert.Equal((10.0m, Today), (health.Now.SharePct, health.Now.Day));

        var all = new List<HealthSiteDto>();
        for (var page = 1; page <= health.Pages; page++)
            all.AddRange((await HealthAsync($"?show=all&page={page}")).Sites);
        var siteB = all.Single(s => s.Code == b);
        Assert.Equal([new HealthCellDto(Today, 9_000, 0m, 2)], siteB.Cells);
        Assert.Equal([new HealthCellDto(Yesterday, 1_000, 50m, 0), new HealthCellDto(Today, 1_000, 100m, 0)], all.Single(s => s.Code == a).Cells);
    }

    /// <summary>A row of before 0.13 that cannot tell its 7 days has no share: the 2 days of then are no part of the 7 days now. A day with such a row has none either, so its share never rests on fewer goods than it shows.</summary>
    [Fact]
    public async Task A_row_that_cannot_tell_its_7_days_has_no_share()
    {
        var (a, b) = await GeorgiaAsync(2) is [var x, var y] ? (x, y) : throw new InvalidOperationException();
        await _app.SaveAsync(Row(a, Yesterday, 1_000, null), Row(a, Today, 1_000, 900), Row(b, Today, 1_000, null));

        var health = await HealthAsync("?show=all");

        Assert.Equal((1, 1_000, (int?)null, (decimal?)null), (health.Days[^2].Sites, health.Days[^2].Goods, health.Days[^2].Seen7d, health.Days[^2].SharePct));
        Assert.Equal((2, 2_000, (int?)null, (decimal?)null), (health.Days[^1].Sites, health.Days[^1].Goods, health.Days[^1].Seen7d, health.Days[^1].SharePct));
        var all = new List<HealthSiteDto>();
        for (var page = 1; page <= health.Pages; page++)
            all.AddRange((await HealthAsync($"?show=all&page={page}")).Sites);
        Assert.Equal([new HealthCellDto(Yesterday, 1_000, null, 0), new HealthCellDto(Today, 1_000, 90m, 0)], all.Single(s => s.Code == a).Cells);
    }

    [Fact]
    public async Task Sites_come_25_a_page_and_each_market_lists_only_its_own()
    {
        await using (var db = _app.Db())
            Assert.True(await db.Sources.CountAsync(s => s.Market == MarketCodes.Georgia) > 30);
        var first = await HealthAsync();
        var second = await HealthAsync("?page=2");
        Assert.Equal((25, 25, (first.Total + 24) / 25), (first.Sites.Count, second.Sites.Count, first.Pages));
        Assert.Empty(first.Sites.Select(s => s.Code).Intersect(second.Sites.Select(s => s.Code)));
        Assert.Equal(first.Total, first.Counts.All);

        var usa = await HealthAsync("?market=US");
        await using var check = _app.Db();
        var codes = await check.Sources.Where(s => s.Market == MarketCodes.Usa && s.Reader != UsShops.Reader).Select(s => s.Code).ToListAsync();
        Assert.NotEmpty(usa.Sites);
        Assert.Equal(codes.Order(), usa.Sites.Select(s => s.Code).Order());
        Assert.Equal("US", usa.Market);
    }

    /// <summary>The mix of 8 December (DashboardTodayTests): a tile's number is the number of rows its link opens.</summary>
    [Fact]
    public async Task With_the_real_mix_needs_a_fix_lists_33_sites_to_decide_26_and_the_old_needs_you_59()
    {
        await using (var db = _app.Db())
        {
            var georgia = db.Sources.Where(s => s.Market == MarketCodes.Georgia);
            await georgia.ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.TroubleSince, (DateOnly?)null)
                .SetProperty(x => x.BlockedAt, (DateTimeOffset?)null).SetProperty(x => x.Enabled, true).SetProperty(x => x.RulesAnswer, RulesAnswer.Read));
            var rules = ShopSites.All.Where(r => r.Off == "rules").Select(r => r.SourceCode).Take(23).ToList();
            await georgia.Where(s => rules.Contains(s.Code)).ExecuteUpdateAsync(s => s.SetProperty(x => x.RulesAnswer, (RulesAnswer?)null));
            var others = await georgia.Where(s => !rules.Contains(s.Code)).OrderBy(s => s.Code).Take(36).ToListAsync();
            var next = others.GetEnumerator();
            void Set(int count, Action<Source> change)
            {
                for (var i = 0; i < count && next.MoveNext(); i++)
                    change(next.Current);
            }
            Set(3, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.NoRobots, Old));
            Set(2, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.PageChanged, Today));
            Set(11, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.PageChanged, Old));
            Set(1, s => (s.BlockedAt, s.BlockedKind) = (new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero), StopKind.RateLimited));
            Set(11, s => (s.BlockedAt, s.BlockedKind) = (new DateTimeOffset(2026, 11, 27, 6, 0, 0, TimeSpan.Zero), StopKind.Refused));
            Set(1, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.SoldOut, Today));
            Set(6, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.SoldOut, Old));
            Set(1, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.NoPrices, Yesterday));
            await db.SaveChangesAsync();
        }

        var fix = await HealthAsync("?show=needsFix");
        Assert.Equal((33, 5, 26), (fix.Now.NeedFix, fix.Now.NewSinceYesterday, fix.Now.ToDecide));
        Assert.Equal((33, 26, 59, 12), (fix.Counts.NeedsFix, fix.Counts.ToDecide, fix.Counts.NeedsYou, fix.Counts.Stopped));
        Assert.Equal((33, 2), (fix.Total, fix.Pages));
        // The row of the map says what the health table says: changed pages need a fix of the reader, sold out is not compared, only the rest waits.
        var reads = fix.Sites.Concat((await HealthAsync("?show=needsFix&page=2")).Sites)
            .Where(s => s.Trouble is SiteTrouble.PageChanged or SiteTrouble.SoldOut or SiteTrouble.NoPrices).ToList();
        Assert.Equal(21, reads.Count);
        Assert.All(reads, s => Assert.Equal(
            s.Trouble switch { SiteTrouble.PageChanged => HealthAction.PageChanged, SiteTrouble.SoldOut => HealthAction.SoldOut, _ => HealthAction.Wait }, s.Action));
        var decide = await HealthAsync("?show=toDecide");
        Assert.Equal(26, decide.Total);
        Assert.All(decide.Sites, s => Assert.Contains(s.Action, new[] { HealthAction.ReadRules, HealthAction.NoRobots }));
        Assert.Equal(59, (await HealthAsync("?show=needsYou")).Total);
        // The same numbers as the tile of Home and the Needs you of the page Sites.
        var tile = (await _app.GetAsync<DashboardTodayDto>("/dashboards/today")).Data;
        Assert.Equal((tile.NeedFix, tile.ToDecide), (fix.Total, decide.Total));
        var sites = await _app.GetAsync<List<SourceDto>>("/sources?market=GE");
        Assert.Equal(sites.Count(s => s.NeedsYou is not null), fix.Counts.NeedsFix + decide.Total);

        var stopped = await HealthAsync("?show=stopped");
        Assert.Equal(12, stopped.Total);
        Assert.All(stopped.Sites, s => Assert.Contains(s.Action, new[] { HealthAction.Resume, HealthAction.SavePage }));
        Assert.Equal(1, stopped.Sites.Count(s => s.Action == HealthAction.Resume));
        // The worst first: sites that need a fix, then those to decide.
        var all = await HealthAsync();
        Assert.All(all.Sites.Take(25), s => Assert.True(s.Trouble is not null and not SiteTrouble.ReadRules and not SiteTrouble.NoRobots));
    }

    /// <summary>
    /// The worst first inside a group: the lowest share of the newest row, then the most goods, sites without goods last. A list that moved to another
    /// site has the action "Leave out" also beside a trouble of its pages; a site off for another reason than its rules has "Switch on".
    /// </summary>
    [Fact]
    public async Task Inside_a_group_the_lowest_share_comes_first_then_the_most_goods_and_the_actions_are_leave_out_and_switch_on()
    {
        string off;
        string[] fix;
        await using (var db = _app.Db())
        {
            var georgia = db.Sources.Where(s => s.Market == MarketCodes.Georgia);
            await georgia.ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.TroubleSince, (DateOnly?)null)
                .SetProperty(x => x.BlockedAt, (DateTimeOffset?)null).SetProperty(x => x.Enabled, true).SetProperty(x => x.RulesAnswer, RulesAnswer.Read));
            var offCodes = ShopSites.All.Where(r => r.Off is not null).Select(r => r.SourceCode).ToList();
            off = ShopSites.All.First(r => r.Off is not null and not "rules").SourceCode;
            fix = [.. await georgia.Where(s => !offCodes.Contains(s.Code)).OrderBy(s => s.Code).Select(s => s.Code).Take(4).ToListAsync()];
            await georgia.Where(s => fix.Contains(s.Code)).ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.PageChanged).SetProperty(x => x.TroubleSince, Old));
            await georgia.Where(s => s.Code == off).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
        }
        var (half, low, lowMany, none) = (fix[0], fix[1], fix[2], fix[3]);
        await _app.SaveAsync(
            Row(half, Today, 100, 50), Row(low, Today, 100, 10), Row(lowMany, Today, 5_000, 500),
            // An older row of more share does not count: the newest row with goods does.
            Row(none, Yesterday, 0, 0), Row(low, Yesterday, 100, 90),
            new ShopListState { SourceCode = half, Key = "away", MovedTo = "https://other-site.example/away", MovedAt = ApiFactory.Start });

        var sites = (await HealthAsync("?show=needsFix")).Sites;
        Assert.Equal([lowMany, low, half, none], sites.Select(s => s.Code).Where(fix.Contains));
        var byCode = sites.ToDictionary(s => s.Code);
        Assert.Equal((HealthAction.LeaveOut, SiteTrouble.PageChanged), (byCode[half].Action, byCode[half].Trouble));
        Assert.All(new[] { low, lowMany, none }, c => Assert.Equal(HealthAction.PageChanged, byCode[c].Action));

        var all = new List<HealthSiteDto>();
        var first = await HealthAsync();
        for (var page = 1; page <= first.Pages; page++)
            all.AddRange((await HealthAsync($"?page={page}")).Sites);
        Assert.Equal((HealthAction.SwitchOn, (SiteTrouble?)null), (all.Single(s => s.Code == off).Action, all.Single(s => s.Code == off).Trouble));
    }

    [Theory]
    [InlineData("?days=7", "days")]
    [InlineData("?market=FR", "market")]
    [InlineData("?show=broken", "show")]
    [InlineData("?page=0", "page")]
    public async Task Wrong_input_is_refused_with_its_field(string query, string field)
    {
        var response = await _app.CreateClient().GetAsync("/api/dashboards/health" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_empty_history_gives_empty_days_not_an_error()
    {
        var health = await HealthAsync("?days=30");
        Assert.Equal((30, (DateOnly?)null, (decimal?)null), (health.Days.Count, health.FirstDay, health.Now.SharePct));
        Assert.All(health.Days, d => Assert.Null(d.SharePct));
    }
}
