using System.Globalization;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// "New chances" (docs/PLAN_0.9.md, section 7.4): a message when a new idea fits the saved budget choices, at most 3 a day. Choices 2,000 GEL, Normal, no large
/// things, smallest left-over 30 GEL, costs 10 GEL a piece and a fee of 5%. Each good in two shops, as pricechek.ge shows them.
/// </summary>
public class ChanceAlertTests : IAsyncLifetime
{
    private static readonly HttpMethod Put = HttpMethod.Put;
    private readonly ApiFactory _app = new();

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Clock.Advance(TimeSpan.FromHours(12)); // 10:00 in Tbilisi: the whole test stays on one day
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static ShopDraft At(int product, string title, string kind, string shop, decimal price, ShopCondition condition = ShopCondition.New) =>
        new($"{product}|{shop.ToLowerInvariant()}", title, price)
        {
            ShopName = shop, KindCode = kind, Place = ShopPlace.SeenOnPricechek, Condition = condition, Barcode = ShopData.RealBarcode(486200000000 + product),
        };

    private static ShopDraft[] Pair(int product, string title, string kind, decimal price, string shop, decimal other, string otherShop = "Othertest") =>
        [At(product, title, kind, shop, price), At(product, title, kind, otherShop, other)];

    private static ShopDraft[] Monitor(decimal price = 500) => Pair(4, "Dell monitor S2721", "monitors", price, "Megatest", 640);

    private Task ReadAsync(params ShopDraft[] drafts) => ReadAtAsync(_app.Clock.GetUtcNow(), drafts);

    /// <param name="at">When the page was fetched: the time that the prices get, taken before they are stored.</param>
    private async Task ReadAtAsync(DateTimeOffset at, params ShopDraft[] drafts)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, drafts, at, default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
    }

    private async Task CostsAsync()
    {
        CostItem[] costs = [new() { Name = "Transport", Type = CostType.Fixed, Value = 10 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }];
        foreach (var category in new[] { Categories.General, Categories.Electronics })
            await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/" + category, new CostProfileInputDto(costs, 5, null));
    }

    private Task<NicheChoices> ChoicesAsync(int kindPct = 40, int shopPct = 50) =>
        _app.SendAsync<NicheChoices>(Put, "/resell/niches/choices", new NicheChoices { Risk = NicheRisk.Normal, MostKindPct = kindPct, MostShopPct = shopPct });

    private async Task<ShopSettings> SwitchAsync(bool on, int mostADay = 3, decimal smallest = 30)
    {
        var now = await _app.GetAsync<ShopSettings>("/shops/settings");
        return await _app.SendAsync<ShopSettings>(Put, "/shops/settings", now with { Chances = new ShopChances { On = on, MostADay = mostADay, SmallestLeftGel = smallest } });
    }

    private async Task TellAsync()
    {
        using var scope = _app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IChanceService>().TellAsync(default);
    }

    private async Task<List<string>> ToldAsync()
    {
        await using var db = _app.Db();
        return await db.Alerts.Where(a => a.Code == "chance").OrderBy(a => a.Id).Select(a => a.Text).ToListAsync();
    }

    private async Task StartAsync(bool costs = true)
    {
        if (costs)
            await CostsAsync();
        await ChoicesAsync();
        await SwitchAsync(true);
        _app.Clock.Advance(TimeSpan.FromMinutes(61));
    }

    [Fact]
    public async Task A_new_price_is_told_once_in_14_days()
    {
        await StartAsync();
        await ReadAsync(Monitor());
        await TellAsync();
        var text = Assert.Single(await ToldAsync()).Split('\n');
        Assert.Contains("S2721", text[0]);
        Assert.Equal([
            "New within 2,000 GEL: 500 GEL at Megatest.",
            "Othertest asks 640 GEL now. Left over 98 GEL after your costs and fee if it sells for 640 GEL.",
            $"Own price history: too early to say, judge on {TbilisiTime.Today(_app.Clock).AddDays(14).ToString("d MMMM", CultureInfo.InvariantCulture)}.",
            "A buyer can buy at Megatest too.",
            "We see prices and stock, not sales.",
        ], text[1..]);
        await using (var db = _app.Db())
        {
            var alert = await db.Alerts.Include(a => a.ShopItem).ThenInclude(i => i!.Shop).SingleAsync(a => a.Code == "chance");
            Assert.Equal((AlertKind.ShopPrice, "Megatest"), (alert.Kind, alert.ShopItem!.Shop!.Name));
        }

        // The same check again, and later without anything new: nothing.
        await TellAsync();
        _app.Clock.Advance(TimeSpan.FromHours(2));
        await TellAsync();
        Assert.Single(await ToldAsync());

        // 13 days later a new price of the same item: still within 14 days of the message.
        _app.Clock.Advance(TimeSpan.FromDays(13));
        await ReadAsync(Monitor(490));
        await TellAsync();
        Assert.Single(await ToldAsync());

        // 15 days after the message: told again.
        _app.Clock.Advance(TimeSpan.FromDays(2));
        await ReadAsync(Monitor(500));
        await TellAsync();
        Assert.Equal(2, (await ToldAsync()).Count);
    }

    [Fact]
    public async Task A_price_read_before_a_check_and_stored_after_it_is_still_told()
    {
        await StartAsync();
        await TellAsync(); // nothing yet
        // A lane fetched the page 5 minutes before that check; its prices were stored and judged after it.
        await ReadAtAsync(_app.Clock.GetUtcNow().AddMinutes(-5), Monitor());
        _app.Clock.Advance(TimeSpan.FromMinutes(61));
        await TellAsync();
        Assert.Contains("S2721", Assert.Single(await ToldAsync()));
    }

    [Fact]
    public async Task Without_costs_it_says_before_costs()
    {
        await StartAsync(costs: false);
        await ReadAsync(Monitor());
        await TellAsync();
        Assert.Equal("Othertest asks 640 GEL now. Left over 140 GEL before costs (no costs set) if it sells for 640 GEL.", Assert.Single(await ToldAsync()).Split('\n')[2]);
    }

    [Fact]
    public async Task At_most_three_a_day_the_largest_left_over_first()
    {
        await StartAsync();
        await ReadAsync([
            .. Monitor(), // 98 left over
            .. Pair(11, "LG monitor 27GP850", "monitors", 640, "Onetest", 1_000), // 300
            .. Pair(12, "Asus monitor VG27", "monitors", 740, "Twotest", 1_000), // 200
            .. Pair(13, "BenQ monitor EW27", "monitors", 790, "Threetest", 1_000), // 150: 800 tied up, just 40% of the money
            .. Pair(14, "AOC monitor 24G2", "monitors", 330, "Fourtest", 400), // 40
        ]);
        await TellAsync();
        var told = await ToldAsync();
        Assert.Equal(["Left over 300 GEL", "Left over 200 GEL", "Left over 150 GEL"], told.Select(t => t.Split('\n')[2].Split(" after")[0].Split("now. ")[1]));

        // A new one later that day: the three of the day are told.
        _app.Clock.Advance(TimeSpan.FromHours(2));
        await ReadAsync(Pair(15, "Philips monitor 27E1N", "monitors", 500, "Fivetest", 700));
        await TellAsync();
        Assert.Equal(3, (await ToldAsync()).Count);
    }

    [Fact]
    public async Task What_does_not_fit_the_choices_is_never_told()
    {
        await StartAsync();
        await ReadAsync([
            .. Monitor(), // the only one that fits
            .. Pair(16, "Tefal kettle KI880", "kettles", 155, "Kettletest", 200), // 25 left over
            .. Pair(17, "Samsung monitor G9", "monitors", 2_100, "Megatest", 2_600), // more than the money
            .. Pair(6, "Samsung fridge RB38", "fridges", 1_439, "Megatest", 2_299), // large
            .. Pair(8, "Silver ring 925", "jewellery", 100, "Bricktest", 200),
            At(9, "Copy watch Rolex", "smart-watches", "Bricktest", 100, ShopCondition.Copy), At(9, "Copy watch Rolex", "smart-watches", "Othertest", 300, ShopCondition.Copy),
            .. Pair(18, "HP monitor M27", "monitors", 500, "Proofless", 640),
        ]);
        await using (var db = _app.Db())
            await db.Shops.Where(s => s.Name == "Proofless").ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
        using (var scope = _app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(null, default);

        await TellAsync();
        Assert.Contains("S2721", Assert.Single(await ToldAsync()));
    }

    [Fact]
    public async Task Switching_on_tells_nothing_that_was_there_before()
    {
        await CostsAsync();
        await ChoicesAsync();
        await ReadAsync(Monitor());
        _app.Clock.Advance(TimeSpan.FromMinutes(10));
        await SwitchAsync(true);
        _app.Clock.Advance(TimeSpan.FromHours(2));
        await TellAsync();
        Assert.Empty(await ToldAsync());
    }

    [Fact]
    public async Task The_limits_per_kind_and_shop_hold_for_one_piece()
    {
        await StartAsync();
        await ReadAsync(Pair(21, "Dell monitor U3223", "monitors", 1_200, "Megatest", 1_450)); // 1,210 tied up, 167.50 left over
        await TellAsync();
        Assert.Empty(await ToldAsync());

        await ChoicesAsync(kindPct: 100, shopPct: 100);
        _app.Clock.Advance(TimeSpan.FromHours(2));
        await ReadAsync(Pair(21, "Dell monitor U3223", "monitors", 1_199, "Megatest", 1_450));
        await TellAsync();
        Assert.Contains("Left over 168.50 GEL", Assert.Single(await ToldAsync()));
    }

    [Fact]
    public async Task Off_tells_nothing_and_a_check_is_at_most_once_an_hour()
    {
        await StartAsync();
        await SwitchAsync(false);
        await ReadAsync(Monitor());
        await TellAsync();
        Assert.Empty(await ToldAsync());

        await SwitchAsync(true);
        _app.Clock.Advance(TimeSpan.FromMinutes(61));
        await TellAsync(); // nothing new: checked now
        _app.Clock.Advance(TimeSpan.FromMinutes(10));
        await ReadAsync(Pair(11, "LG monitor 27GP850", "monitors", 640, "Onetest", 1_000));
        await TellAsync();
        Assert.Empty(await ToldAsync()); // within the hour
        _app.Clock.Advance(TimeSpan.FromHours(1));
        await TellAsync();
        Assert.Contains("27GP850", Assert.Single(await ToldAsync()));
    }

    [Fact]
    public async Task The_choices_come_from_lists_and_the_server_keeps_the_time_of_the_check()
    {
        var now = await _app.GetAsync<ShopSettings>("/shops/settings");
        Assert.Equal((false, 3, 30m, (DateTimeOffset?)null), (now.Chances.On, now.Chances.MostADay, now.Chances.SmallestLeftGel, now.Chances.CheckedAt));
        Assert.Equal(["chances"], await _app.RefusedAsync(Put, "/shops/settings", now with { Chances = new ShopChances { MostADay = 2 } }));
        Assert.Equal(["chances"], await _app.RefusedAsync(Put, "/shops/settings", now with { Chances = new ShopChances { SmallestLeftGel = 20 } }));

        var on = await _app.SendAsync<ShopSettings>(Put, "/shops/settings", now with { Chances = new ShopChances { On = true, MostADay = 5, CheckedAt = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero) } });
        Assert.Equal((true, 5, _app.Clock.GetUtcNow()), (on.Chances.On, on.Chances.MostADay, on.Chances.CheckedAt!.Value));
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        var again = await _app.SendAsync<ShopSettings>(Put, "/shops/settings", on with { Chances = on.Chances with { CheckedAt = null, SmallestLeftGel = 100 } });
        Assert.Equal((100m, on.Chances.CheckedAt), (again.Chances.SmallestLeftGel, again.Chances.CheckedAt));
    }
}
