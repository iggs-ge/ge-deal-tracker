using System.Globalization;
using System.Text.Json;
using GeDeals.Core.Config;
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

/// <summary>
/// The money brief (docs/PLAN_0.9.md, section 8.4). Each part has exactly its line, built once a day, a message only with something in it, every morning or on
/// Monday, and never when off. The clock starts on 2 December at 22:00 in Tbilisi.
/// </summary>
public class BriefTests : IAsyncLifetime
{
    private static readonly HttpMethod Put = HttpMethod.Put;
    private const string Lego = "construction-sets|brand=lego";
    /// <summary>Man's winter shoes of Geostat, one month later: highest in December.</summary>
    private const string Shoes = "97.2 95.8 93.7 96.0 99.7 99.8 99.7 99.0 99.4 100.7 116.5 101.5";
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private DateOnly Today => TbilisiTime.Today(_app.Clock);

    /// <summary>To that hour of that day in Tbilisi.</summary>
    private void GoTo(DateOnly day, int hour = 10) => _app.Clock.Advance(TbilisiTime.StartOfDayUtc(day).AddHours(hour) - _app.Clock.GetUtcNow());

    private static ShopDraft At(int product, string title, string kind, string shop, decimal price, ShopCondition condition = ShopCondition.New) =>
        new($"{product}|{shop.ToLowerInvariant()}", title, price)
        {
            ShopName = shop, KindCode = kind, Place = ShopPlace.SeenOnPricechek, Condition = condition, Barcode = ShopData.RealBarcode(486200000000 + product),
        };

    private static ShopDraft[] Pair(int product, string title, string kind, decimal price, string shop, decimal other, string otherShop = "Othertest") =>
        [At(product, title, kind, shop, price), At(product, title, kind, otherShop, other)];

    private async Task ReadAsync(params ShopDraft[] drafts)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, drafts, _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
    }

    /// <summary>Costs 10 GEL a piece and a fee of 5%, choices Normal, as the tests of new chances.</summary>
    private async Task StartAsync()
    {
        CostItem[] costs = [new() { Name = "Transport", Type = CostType.Fixed, Value = 10 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }];
        foreach (var category in new[] { Categories.General, Categories.Electronics })
            await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/" + category, new CostProfileInputDto(costs, 5, null));
        await _app.SendAsync<NicheChoices>(Put, "/resell/niches/choices", new NicheChoices { Risk = NicheRisk.Normal });
    }

    private async Task WhenAsync(BriefWhen when)
    {
        var now = await _app.GetAsync<ShopSettings>("/shops/settings");
        await _app.SendAsync<ShopSettings>(Put, "/shops/settings", now with { Brief = when });
    }

    private Task<BriefDto> BriefAsync(string period = "day") => _app.GetAsync<BriefDto>("/brief?period=" + period);

    private async Task SendAsync()
    {
        using var scope = _app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IBriefService>().SendAsync(default);
    }

    private async Task<List<string>> SentAsync()
    {
        await using var db = _app.Db();
        return await db.Alerts.Where(a => a.Code == "brief").OrderBy(a => a.Id).Select(a => a.Text).ToListAsync();
    }

    private static Niche Niche(DateOnly today, params NicheSign[] signs) => new()
    {
        Key = Lego, KindCode = "construction-sets", Facts = new() { ["brand"] = "LEGO" }, Goods = 9, Sellers = 3, State = NicheState.Watch, CalculatedOn = today, FirstShownOn = today,
        EarlyUntil = signs.Select(s => s.From).Min(), Signs = JsonSerializer.SerializeToElement(signs, JsonDefaults.Storage),
        Against = JsonSerializer.SerializeToElement(Array.Empty<NicheDoubt>(), JsonDefaults.Storage), Ideas = JsonSerializer.SerializeToElement(Array.Empty<NicheIdea>(), JsonDefaults.Storage),
    };

    private static NicheSign Few() => new(NicheSignCode.FewSellers, true, true, 3, 9, null, null, null, null, ["Kubiki"], []);
    private static NicheSign Others() => new(NicheSignCode.OtherShops, true, true, 5, 9, 60, null, null, null, ["Brickline"], [1]);

    /// <summary>A purchase without a product of shops whose day has passed: "What you hold".</summary>
    private Task PastDayAsync() => _app.SaveAsync(new Flip
    {
        Title = "Dreame Styler", Category = Categories.General, BuyPriceGel = 2_098, Pieces = 2, BoughtAt = Today.AddDays(-44), SellBy = Today.AddDays(-1), SellingFeePct = 5,
    });

    [Fact]
    public async Task Each_part_has_exactly_its_line()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await ReadAsync(At(31, "Apple iPhone 15 128GB", "phones", "Phonetest", 1_049)); // the first price that we read: own usual price from 17 December
        long phone;
        await using (var db = _app.Db())
            phone = (await db.ShopItems.SingleAsync()).ProductId;
        await _app.SaveAsync(new Flip
        {
            Title = "iPhone 15 128GB", Category = Categories.Electronics, BuyPriceGel = 1_049, Pieces = 1, ActualCosts = [new() { Name = "Transport", AmountGel = 40 }],
            SellingFeePct = 5, BoughtAt = Today, SellBy = Today.AddDays(60), ShopProductId = phone,
        });

        // The brief of 16 December: the memory of the next one.
        GoTo(new(2026, 12, 16));
        await _app.SaveAsync(Niche(Today, Few()));
        var first = await BriefAsync();
        Assert.Equal((new DateOnly(2026, 12, 15), 0, 0), (first.Since, first.Holdings.Count, first.Niches.Count));

        string stoppedName;
        await using (var db = _app.Db())
        {
            var sources = await db.Sources.OrderBy(s => s.Code).Take(2).ToListAsync();
            (sources[0].Trouble, sources[0].TroubleSince, sources[1].Trouble, sources[1].TroubleSince) = (SiteTrouble.NoAnswer, Today, SiteTrouble.NoAnswer, Today.AddDays(-6));
            stoppedName = sources[0].Name;
            await db.SaveChangesAsync();
        }

        GoTo(new(2026, 12, 17), 9);
        await ReadAsync([
            At(31, "Apple iPhone 15 128GB", "phones", "Phonetest", 999), // below the line of the purchase
            .. Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640), // 98 left over
            .. Pair(11, "LG monitor 27GP850", "monitors", 640, "Onetest", 1_000), // 300
        ]);
        await using (var db = _app.Db())
        {
            var stored = await db.Niches.SingleAsync();
            stored.Signs = JsonSerializer.SerializeToElement(new[] { Others(), Few() }, JsonDefaults.Storage);
            var target = new ShopTarget { KindCode = "milk", AnyFall = true, CreatedAt = _app.Clock.GetUtcNow().AddDays(-3) };
            db.AddRange(target, new Alert { Kind = AlertKind.ShopPrice, Code = "fall", ShopTarget = target, CreatedAt = _app.Clock.GetUtcNow(), Text = "Coca-Cola 2 l\n3.20 GEL at 2 Nabiji" },
                new Alert { Kind = AlertKind.ShopPrice, Code = "fall", ShopTarget = target, CreatedAt = _app.Clock.GetUtcNow().AddDays(-2), Text = "Old\n3.50 GEL" });
            db.Add(new ExternalFact
            {
                SourceCode = SourceCodes.Geostat, Key = ExternalFact.PriceChanges + "Man's winter shoes", Period = "2026-11", Url = "https://www.geostat.ge", FetchedAt = _app.Clock.GetUtcNow(),
                Values = Enumerable.Range(2011, 16).SelectMany(year => Shoes.Split(' ').Select((change, month) => ($"{year}-{month + 1:00}", change))).ToDictionary(x => x.Item1, x => x.change),
            });
            await db.SaveChangesAsync();
        }

        GoTo(new(2026, 12, 17));
        var brief = await BriefAsync();
        Assert.Equal((new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 16), BriefPeriod.Day, false), (brief.Day, brief.Since, brief.Period, brief.Empty));
        Assert.Equal([("LG monitor 27GP850", 640m, 300m, true), ("Dell monitor S2721", 500m, 98m, true)], brief.Chances.Select(c => (c.Title, c.Price, c.LeftOver, c.CostsSet)));
        Assert.Equal(0, brief.MoreChances);
        var held = Assert.Single(brief.Holdings);
        Assert.Equal(("iPhone 15 128GB", true, 999m, 1_049m), (held.Title, held.Hold.BelowLine, held.ShopNow!.Price, held.Hold.Line));
        var niche = Assert.Single(brief.Niches);
        Assert.Equal(("Construction sets, LEGO", (NicheState?)null, (NicheState?)NicheState.Watch, NicheSignCode.OtherShops), (niche.Name, niche.Was, niche.Now, Assert.Single(niche.Gained)));
        Assert.Empty(niche.Lost);
        Assert.Equal("Coca-Cola 2 l\n3.20 GEL at 2 Nabiji", Assert.Single(brief.List).Text);
        Assert.Equal((BriefJudged.OwnUsual, new DateOnly(2026, 12, 17)), Assert.Single(brief.JudgedToday, x => x.What == BriefJudged.OwnUsual) is var own ? (own.What, own.Day) : default);
        Assert.DoesNotContain(brief.JudgedToday, j => j.What == BriefJudged.NicheSign);
        Assert.Equal((1, stoppedName), (brief.Stopped, Assert.Single(brief.StoppedNames)));
        Assert.Equal(("boots", false, 12), (brief.Season!.Season.KindCode, brief.Season.BuyNow, brief.Season.Season.Highest));

        // The message: the first line of each part.
        await SendAsync();
        var text = Assert.Single(await SentAsync()).Split('\n');
        Assert.Equal([
            $"Money brief, {new DateOnly(2026, 12, 17).ToString("dddd d MMMM", CultureInfo.InvariantCulture)}",
            "Since 16 December. We see prices and stock, not sales.",
            "New chances within 2,000 GEL (2): LG monitor 27GP850, 640 GEL at Onetest, 300 GEL left over after your costs and fee if it sells for 1,000 GEL.",
            "What you hold (1): iPhone 15 128GB: shops now 999 GEL, below your break-even 1,146.32 GEL and the 1,049 GEL of the day you bought.",
            "Niches (1): Construction sets, LEGO: from \"Not shown\" to \"Worth watching\"; \"Other shops ask more\" is met now, not on 16 December.",
            "Your list (1): Coca-Cola 2 l, 3.20 GEL at 2 Nabiji",
        ], text[..6]);
        Assert.Contains("Can be judged from today: own usual price for goods read since 3 December.", text);
        Assert.Contains($"Sites that stopped (1): {stoppedName}.", text);
        Assert.Equal("Season: Boots: the country average is highest in December, lowest in September, 19.9% apart in 16 years.", text[^1]);
    }

    [Fact]
    public async Task A_sign_that_waited_is_named_on_its_day()
    {
        GoTo(new(2026, 12, 4));
        var stock = new NicheSign(NicheSignCode.StockFalls, false, false, 0, 6, null, null, 14, new(2026, 12, 5), [], []);
        await _app.SaveAsync(Niche(Today, Few(), stock));
        Assert.DoesNotContain((await BriefAsync()).JudgedToday, j => j.What == BriefJudged.NicheSign);

        GoTo(new(2026, 12, 5));
        var judged = Assert.Single((await BriefAsync()).JudgedToday, j => j.What == BriefJudged.NicheSign);
        Assert.Equal((new DateOnly(2026, 12, 5), NicheSignCode.StockFalls, 1), (judged.Day, judged.Sign, judged.Niches));
    }

    [Fact]
    public async Task It_is_built_once_a_day()
    {
        GoTo(new(2026, 12, 3));
        await PastDayAsync();
        var first = await BriefAsync();
        Assert.Single(first.Holdings);
        _app.Clock.Advance(TimeSpan.FromHours(2));
        await _app.SaveAsync(new Flip { Title = "Chair", Category = Categories.General, BuyPriceGel = 10, BoughtAt = Today.AddDays(-3), SellBy = Today.AddDays(-1) });
        var second = await BriefAsync();
        Assert.Equal((first.MadeAt, 1), (second.MadeAt, second.Holdings.Count));
        Assert.Equal(["period"], await _app.RefusedAsync(HttpMethod.Get, "/brief?period=month", new { }));
    }

    [Fact]
    public async Task A_day_with_nothing_sends_nothing_and_names_the_last_brief()
    {
        GoTo(new(2026, 12, 3));
        await BriefAsync();
        GoTo(new(2026, 12, 4));
        await SendAsync();
        Assert.Empty(await SentAsync());
        var brief = await BriefAsync();
        Assert.Equal((true, new DateOnly(2026, 12, 3)), (brief.Empty, brief.Since));
    }

    [Fact]
    public async Task Every_morning_from_eight_and_once()
    {
        GoTo(new(2026, 12, 3), 7);
        await PastDayAsync();
        await SendAsync();
        Assert.Empty(await SentAsync()); // before 08:00
        GoTo(new(2026, 12, 3), 8);
        await SendAsync();
        await SendAsync();
        Assert.Contains("What you hold (1): Dreame Styler: past the day you gave", Assert.Single(await SentAsync()));
    }

    [Fact]
    public async Task A_week_covers_7_days_and_comes_on_Monday_only()
    {
        GoTo(new(2026, 12, 3));
        await PastDayAsync();
        await WhenAsync(BriefWhen.Week);
        var monday = Today.AddDays(((int)DayOfWeek.Monday - (int)Today.DayOfWeek + 7) % 7);
        GoTo(monday.AddDays(-1));
        await SendAsync();
        Assert.Empty(await SentAsync());
        GoTo(monday);
        await SendAsync();
        Assert.Single(await SentAsync());
        var week = await BriefAsync("week");
        Assert.Equal((BriefPeriod.Week, monday.AddDays(-7), false), (week.Period, week.Since, week.Empty));
    }

    [Fact]
    public async Task A_week_seen_every_day_still_names_on_Monday_what_came_in_the_week()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await WhenAsync(BriefWhen.Week);
        await BriefAsync("week"); // Home asks for the week every day
        GoTo(new(2026, 12, 4), 9);
        await ReadAsync(Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640));
        GoTo(new(2026, 12, 4));
        Assert.Single((await BriefAsync("week")).Chances);
        GoTo(new(2026, 12, 7)); // Monday
        await SendAsync();
        var week = await BriefAsync("week");
        Assert.Equal((new DateOnly(2026, 11, 30), "Dell monitor S2721"), (week.Since, Assert.Single(week.Chances).Title));
        Assert.Contains("New chances within 2,000 GEL (1): Dell monitor S2721", Assert.Single(await SentAsync()));
    }

    [Fact]
    public async Task A_week_names_a_niche_change_against_the_day_it_started()
    {
        GoTo(new(2026, 12, 7)); // Monday
        await StartAsync();
        await WhenAsync(BriefWhen.Week);
        await _app.SaveAsync(Niche(Today, Few()));
        await BriefAsync("week");
        GoTo(new(2026, 12, 14));
        await using (var db = _app.Db())
        {
            (await db.Niches.SingleAsync()).Signs = JsonSerializer.SerializeToElement(new[] { Others(), Few() }, JsonDefaults.Storage);
            await db.SaveChangesAsync();
        }
        await SendAsync();
        Assert.Contains("Niches (1): Construction sets, LEGO: from \"Not shown\" to \"Worth watching\"; \"Other shops ask more\" is met now, not on 7 December.",
            Assert.Single(await SentAsync()).Split('\n'));
    }

    [Fact]
    public async Task A_day_brief_after_a_long_gap_compares_with_nothing_older_than_a_week()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await _app.SaveAsync(Niche(Today, Few()));
        await BriefAsync();
        GoTo(new(2026, 12, 20));
        await using (var db = _app.Db())
        {
            (await db.Niches.SingleAsync()).Signs = JsonSerializer.SerializeToElement(new[] { Others(), Few() }, JsonDefaults.Storage);
            await db.SaveChangesAsync();
        }
        var brief = await BriefAsync();
        Assert.Equal((new DateOnly(2026, 12, 19), 0), (brief.Since, brief.Niches.Count));
    }

    [Fact]
    public async Task A_look_before_eight_does_not_fix_the_brief_of_the_day()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await BriefAsync();
        GoTo(new(2026, 12, 4), 7);
        Assert.Empty((await BriefAsync()).Chances);
        _app.Clock.Advance(TimeSpan.FromMinutes(30));
        await ReadAsync(Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640));
        GoTo(new(2026, 12, 4), 9);
        var brief = await BriefAsync();
        Assert.Equal((new DateOnly(2026, 12, 3), "Dell monitor S2721"), (brief.Since, Assert.Single(brief.Chances).Title));
    }

    [Fact]
    public async Task A_budget_below_every_price_names_no_chance()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await _app.SendAsync<NicheChoices>(Put, "/resell/niches/choices", new NicheChoices { Risk = NicheRisk.Normal, Money = 50 });
        await BriefAsync();
        GoTo(new(2026, 12, 4), 9);
        await ReadAsync(Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640));
        GoTo(new(2026, 12, 4));
        var brief = await BriefAsync();
        Assert.Equal((0, 0, true), (brief.Chances.Count, brief.MoreChances, brief.Empty));
        await SendAsync();
        Assert.Empty(await SentAsync());
    }

    [Fact]
    public async Task Off_sends_nothing_and_the_page_still_works()
    {
        GoTo(new(2026, 12, 3));
        await PastDayAsync();
        await WhenAsync(BriefWhen.Off);
        Assert.Equal(BriefWhen.Off, (await _app.GetAsync<ShopSettings>("/shops/settings")).Brief);
        await SendAsync();
        Assert.Empty(await SentAsync());
        Assert.Single((await BriefAsync()).Holdings);
    }

    [Fact]
    public async Task Seven_chances_show_five_and_two_more_and_never_what_is_left_out()
    {
        GoTo(new(2026, 12, 3));
        await StartAsync();
        await BriefAsync(); // the chances of before are not new
        GoTo(new(2026, 12, 4), 9);
        await ReadAsync([
            .. Enumerable.Range(0, 7).SelectMany(i => Pair(21 + i, $"Monitor M{i}", "monitors", 300 + 10 * i, $"Shop{i}test", 500, $"Other{i}test")),
            .. Pair(8, "Silver ring 925", "jewellery", 100, "Bricktest", 300),
            At(9, "Copy watch Rolex", "smart-watches", "Bricktest", 100, ShopCondition.Copy), At(9, "Copy watch Rolex", "smart-watches", "Othertest", 300, ShopCondition.Copy),
        ]);
        GoTo(new(2026, 12, 4));
        var brief = await BriefAsync();
        Assert.Equal((5, 2), (brief.Chances.Count, brief.MoreChances));
        Assert.Equal(["Monitor M0", "Monitor M1", "Monitor M2", "Monitor M3", "Monitor M4"], brief.Chances.Select(c => c.Title));
        Assert.Equal(new DateOnly(2026, 12, 3), brief.Since);
    }

    [Fact]
    public async Task The_home_block_is_there_and_shown_at_first()
    {
        // "Look at these" of 0.12 is made from the brief, second after the tiles (docs/PLAN_0.12.md, section 5.2).
        var settings = await _app.GetAsync<ShopSettings>("/shops/settings");
        Assert.Equal((BriefWhen.Day, new ShopBlock("brief", true, 3)), (settings.Brief, settings.Blocks.Single(b => b.Code == "brief")));
        Assert.Equal([ShopSettings.Glance, "brief"], settings.Blocks.Take(2).Select(b => b.Code));
    }
}
