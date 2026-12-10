using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>The four tiles of Home and the data line of the menu (docs/PLAN_0.12.md, sections 5.1, 5.2 and 15.2, DashboardTodayTests).</summary>
public class DashboardTodayTests : IAsyncLifetime
{
    /// <summary>The clock of the app says 2 December, 22:00 in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 2), Yesterday = Today.AddDays(-1), Old = Today.AddDays(-5);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private Task<DashboardTodayDto> TodayAsync() => _app.GetAsync<DashboardTodayDto>("/dashboards/today");

    [Fact]
    public async Task An_empty_database_gives_zeros_not_an_error()
    {
        var today = await TodayAsync();
        Assert.Equal(new TodayChangesDto(0, 0, 0, Yesterday, null), today.Changes);
        Assert.Equal(new TodayListDto(0, 0, 0), today.MyList);
        Assert.Equal(new TodayMoneyDto(0, 0, 0, 0), today.Money);
        Assert.Equal((Today, _app.Clock.GetUtcNow()), (today.Data.Day, today.At));
    }

    /// <summary>
    /// The mix of 8 December (GET /api/sources, Georgia): rules not read 23, no robots page 3, page changed 13 (2 since today), stopped 12 (1 blocked
    /// yesterday), sold out 7 (1 since today), no prices 1 (since yesterday). New sites that wait for a decision are never problems.
    /// </summary>
    [Fact]
    public async Task The_real_mix_of_sites_needs_33_fixes_5_of_them_new_and_26_decisions()
    {
        await using (var db = _app.Db())
        {
            var georgia = db.Sources.Where(s => s.Market == MarketCodes.Georgia);
            await georgia.ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.TroubleSince, (DateOnly?)null)
                .SetProperty(x => x.BlockedAt, (DateTimeOffset?)null).SetProperty(x => x.Enabled, true).SetProperty(x => x.RulesAnswer, RulesAnswer.Read));
            var rules = ShopSites.All.Where(r => r.Off == "rules").Select(r => r.SourceCode).Take(23).ToList();
            Assert.Equal(23, await georgia.CountAsync(s => rules.Contains(s.Code)));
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
            Set(1, s => s.BlockedAt = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero)); // 10:00 yesterday in Tbilisi
            Set(11, s => s.BlockedAt = new DateTimeOffset(2026, 11, 27, 6, 0, 0, TimeSpan.Zero));
            Set(1, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.SoldOut, Today));
            Set(6, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.SoldOut, Old));
            Set(1, s => (s.Trouble, s.TroubleSince) = (SiteTrouble.NoPrices, Yesterday));
            await db.SaveChangesAsync();
        }

        var data = (await TodayAsync()).Data;
        Assert.Equal(new TodayDataDto(33, 5, 26, Today), data);
        // The same rule as the list of sites that the tile opens.
        var sites = await _app.GetAsync<List<SourceDto>>("/sources?market=GE");
        Assert.Equal((33, 26), (sites.Count(s => s.NeedsYou is { } x && !IsToDecide(x)), sites.Count(s => s.NeedsYou is { } x && IsToDecide(x))));
    }

    private static bool IsToDecide(SiteTrouble trouble) => trouble is SiteTrouble.ReadRules or SiteTrouble.NoRobots;

    /// <summary>The numbers of My purchases: plans are in none of them.</summary>
    [Fact]
    public async Task Money_is_what_is_tied_up_and_what_was_sold_without_plans()
    {
        await _app.SaveAsync(
            new Flip { Title = "Kettle", Category = Categories.General, BuyPriceGel = 358, Pieces = 2, BoughtAt = Today.AddDays(-3), Sales = [new(Today, 1, 283, null)] },
            new Flip { Title = "Lamp", Category = Categories.General, BuyPriceGel = 50, SellPriceGel = 80, SoldAt = Today, BoughtAt = Today.AddDays(-9) },
            new Flip { Title = "Drone", Category = Categories.General, BuyPriceGel = 500, Planned = true, BoughtAt = Today });

        var money = (await TodayAsync()).Money;
        var summary = (await _app.GetAsync<FlipsDto>("/flips")).Summary;
        Assert.Equal(new TodayMoneyDto(1, 1, 179, summary.RealProfitGel), money);
        Assert.Equal((summary.OpenCount, summary.SoldCount, summary.InvestedOpenGel), (money.Open, money.Sold, money.TiedUp));
        Assert.Equal(283 - 179 + 80 - 50, money.Result);
    }

    /// <summary>As Biggest changes of 1 day counts them at first: a tile's number is the number of rows its link opens (docs/PLAN_0.12.md, section 5.2).</summary>
    [Fact]
    public async Task Changes_found_since_yesterday_without_shop_offers_which_are_counted_apart()
    {
        var seed = new MarketSeed(_app.Db);
        var shop = (await seed.ShopsAsync())[0];
        var before = Yesterday.AddDays(-1);
        await seed.ItemAsync("phones", shop, [new(100, Old, before), new(90, Yesterday, Today)]);
        await seed.ItemAsync("phones", shop, [new(100, Old, before), new(110, Today, Today)]);
        await seed.ItemAsync("phones", shop, [new(100, Old, Old), new(80, before, Today)]); // the day before yesterday: not in it
        await seed.ItemAsync("phones", shop, [new(100, Old, before), new(90, Yesterday, Today, Reduced: true, Old: 100)]);
        await using (var db = _app.Db())
            await PriceChanges.FindAsync(db, null, _app.Clock.GetUtcNow(), default);

        var changes = (await TodayAsync()).Changes;
        Assert.Equal((1, 1, 1, Yesterday, _app.Clock.GetUtcNow()), (changes.Down, changes.Up, changes.Offers, changes.Since, changes.AsOf!.Value));
        var list = await _app.GetAsync<DashboardChangesDto>("/dashboards/changes?days=1");
        Assert.Equal((2, 1), (list.Rows.Count, list.Totals.Offers));
    }

    [Fact]
    public async Task My_list_counts_the_lines_that_are_on()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Nabiji, null, [ShopData.Milk(SourceCodes.Nabiji, 4)], _app.Clock.GetUtcNow(), default);
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        }
        await _app.SaveAsync(
            new ShopTarget { KindCode = "milk", StartPrice = 10, Amount = 5, CreatedAt = _app.Clock.GetUtcNow().AddDays(-3) },
            new ShopTarget { KindCode = "milk", StartPrice = 3, CreatedAt = _app.Clock.GetUtcNow().AddDays(-3) },
            new ShopTarget { KindCode = "milk", StartPrice = 10, Active = false, CreatedAt = _app.Clock.GetUtcNow().AddDays(-3) });

        var list = (await TodayAsync()).MyList;
        var targets = (await _app.GetAsync<ShopTargetDto[]>("/shops/targets")).Where(t => t.Active).ToList();
        Assert.Equal(new TodayListDto(2, 1, 1), list);
        Assert.Equal((targets.Count, targets.Count(t => t.Reached)), (list.Tracked, list.Reached));
    }
}
