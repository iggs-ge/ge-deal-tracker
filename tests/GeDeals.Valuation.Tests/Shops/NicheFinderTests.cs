using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Niches from stored goods (docs/PLAN_MARKET.md, section 8): the calculation, the choices, the marks and the messages.</summary>
public class NicheFinderTests(TestDatabase database) : ShopTest(database)
{
    private const string Vacuums = "vacuum-cleaners", Iphones = "phones|brand=apple|memory=128|model=15|used";

    /// <summary>As pricechek.ge shows it: one product with its price at several shops.</summary>
    private static ShopDraft At(string shop, string product, decimal price, string title, string kind, string brand) => new($"{product}|{shop}", title, price)
    {
        ShopName = shop, Place = ShopPlace.SeenOnPricechek, Url = $"https://pricechek.ge/en/p/{product}", KindCode = kind, Brand = brand,
    };

    /// <summary>With 40 GEL of costs and a fee of 5%, as in the examples of the plan.</summary>
    private Task CostsAsync() => SaveAsync(new CostProfile
    {
        Category = Categories.Electronics, CostsSet = true,
        Costs = [new() { Name = "Transport", Type = CostType.Fixed, Value = 40 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }],
    });

    /// <summary>9 vacuum cleaners at two shops. For 5 of them the second shop asks clearly more: 150, 100, 60, 100 and 60 GEL.</summary>
    private Task VacuumsAsync(string kind = Vacuums, ShopCondition cheap = ShopCondition.New)
    {
        (decimal Cheap, decimal Next)[] prices = [(1049, 1199), (500, 600), (300, 360), (800, 900), (200, 260), (400, 410), (700, 705), (150, 152), (900, 910)];
        return ReadAsync(SourceCodes.Pricechek, [.. prices.SelectMany((p, i) => new[]
        {
            At("iPlus", $"v{i}", p.Cheap, $"Dreame V{i + 1}0", kind, "Dreame") with { Condition = cheap }, At("MiStore", $"v{i}", p.Next, $"Dreame V{i + 1}0", kind, "Dreame"),
        })]);
    }

    private async Task<int> CalculateAsync()
    {
        await using var db = NewContext();
        return await Niches(db).CalculateAsync(default);
    }

    private NicheService Niches(Core.Data.AppDbContext db) => new(db, new AlertDispatcher(db, Telegram, Time), Time);

    private async Task<T> NichesAsync<T>(Func<INicheService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(Niches(db));
    }

    private Task<NichesDto> ShownAsync(NicheRisk risk = NicheRisk.Careful, decimal money = 2000) => NichesAsync(s => s.GetAsync(new NicheChoices { Risk = risk, Money = money }, default));

    [Fact]
    public async Task Nothing_to_show_is_an_answer()
    {
        Assert.Equal(0, await CalculateAsync());
        var none = await ShownAsync();
        Assert.Equal((0, 0, 0, null, (DateOnly?)null), (none.Begin.Count, none.Watch.Count, none.Early.Count, none.EarlyFrom, none.CalculatedOn));
        Assert.Equal(new NicheMoreDto(0, 0, null, 0), none.More);
    }

    [Fact]
    public async Task Other_shops_ask_more_and_you_can_begin()
    {
        await CostsAsync();
        await VacuumsAsync();
        Assert.Equal(2, await CalculateAsync()); // with and without the brand

        // Titles join nothing for "Careful", so it shows nothing and says what "Normal" would show.
        var careful = await ShownAsync();
        Assert.Equal((0, 0, new NicheMoreDto(1, 1, null, 0)), (careful.Begin.Count, careful.Watch.Count, careful.More));

        var niche = Assert.Single((await ShownAsync(NicheRisk.Normal)).Begin); // the narrower one is no better, so the wider one stands once
        Assert.Equal((Vacuums, "Vacuum cleaners", 9, 2), (niche.Key, niche.Name, niche.Goods, niche.Sellers));
        var sign = Assert.Single(niche.Signs);
        Assert.Equal((NicheSignCode.OtherShops, true, false, 5, 9, 100m), (sign.Code, sign.Met, sign.MetCareful, sign.Count, sign.Of, sign.Amount));
        Assert.Equal(NicheDoubt.BuyerCanToo, niche.Against[0]);
        // The cheapest three that leave something: 200 + 300 + 500.
        Assert.Equal((1000m, 3, 3), (niche.Begin, niche.BeginCount, niche.Ideas.Count));

        // The example of section 8.1: bought for 1,049 and sold for what the other shop asks.
        var all = (await NichesAsync(s => s.GetOneAsync(Vacuums, default)))!;
        var dreame = all.Ideas.Single(i => i.Price == 1049);
        Assert.Equal((1199m, ResellReason.OtherShop, "MiStore", 50.05m, 1146.32m), (dreame.Reference, dreame.Reason, dreame.ReferenceShop, dreame.LeftOver, dreame.LeavesNothing));
        // The days of the reason go with it, so that an old price of the same shop is never said as a price of today.
        Assert.Equal(((DateOnly?)Dec4, (DateOnly?)null), (dreame.Day, dreame.Until));
        Assert.Equal(5, all.Ideas.Count);
        // Sellers that we do not read, to search by hand.
        Assert.NotEmpty(all.Links);
        Assert.All(all.Links, l => Assert.NotEqual(CensusVerdict.CanBeRead, ShopCensus.Find(l.Host)!.Verdict));

        // With 50 GEL nothing can begin, and the answer says from how much something can.
        var poor = await ShownAsync(NicheRisk.Normal, 50);
        Assert.Equal((0, 200m, 1), (poor.Begin.Count, poor.More.Money, poor.More.WithMoney));
        // The ideas of the niche are the ideas of "Buy to resell" with its filter.
        Assert.Equal(5, (await ResellAsync(r => r.GetIdeasAsync(new(Niche: Vacuums), default))).Total);
    }

    [Theory]
    [InlineData("jewellery")] // gold and silver follow the metal
    [InlineData("medicines")]
    [InlineData("copy")]
    [InlineData("evidence")]
    public async Task Never_gold_medicines_copies_or_shops_that_are_no_evidence(string what)
    {
        await VacuumsAsync(what is "jewellery" or "medicines" ? what : Vacuums, what == "copy" ? ShopCondition.Copy : ShopCondition.New);
        if (what == "evidence")
        {
            await using (var db = NewContext())
                await db.Shops.ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
            await JudgeAllAsync();
        }
        Assert.Equal(0, await CalculateAsync());
    }

    [Fact]
    public async Task Used_ones_keep_their_price_and_are_only_worth_watching()
    {
        await CostsAsync();
        // Ten phone sellers that we read, so that two are few.
        await ReadAsync(SourceCodes.Pricechek, [.. Enumerable.Range(1, 8).Select(i => At($"Shop{i}", $"s{i}", 500 + i, $"Samsung Galaxy A{i}5 128GB", "phones", "Samsung"))]);
        await ReadAsync(SourceCodes.Pricechek, At("Shop1", "n1", 1999, "Apple iPhone 15 128GB", "phones", "Apple"));
        decimal[] used = [1450, 1460, 1470, 1490, 1510, 1600, 1650, 1700];
        await ReadAsync(SourceCodes.Pricechek, [.. used.Select((p, i) => At(i % 2 == 0 ? "UsedA" : "UsedB", $"u{i}", p, "Apple iPhone 15 128GB", "phones", "Apple") with { Condition = ShopCondition.Used })]);
        await CalculateAsync();

        foreach (var risk in Enum.GetValues<NicheRisk>())
        {
            var shown = await ShownAsync(risk);
            Assert.Empty(shown.Begin); // there is no price to buy at, with any risk
            var niche = Assert.Single(shown.Watch);
            Assert.Equal((Iphones, "Mobile phones, Apple, 15, 128 GB, used"), (niche.Key, niche.Name));
            Assert.Equal([NicheSignCode.FewSellers, NicheSignCode.UsedKeeps], niche.Signs.Select(s => s.Code));
            var keeps = niche.Signs[1];
            Assert.Equal((8, 2, 1500m, 75m), (keeps.Count, keeps.Of, keeps.Amount, keeps.Percent));
            // What one may pay: the cheapest used one, with 5% fee and 40 GEL costs.
            Assert.Equal((1450m, 1337.50m), (niche.Lowest, niche.MostToPay));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Careful_counts_only_goods_that_both_shops_name_by_the_code_of_the_maker(bool bothCoded)
    {
        // The prices of VacuumsAsync. The dear shop comes first, perhaps without the code of the maker. Then the cheap one with the code joins it by the
        // same model and memory, and the product takes over its code.
        (decimal Cheap, decimal Next)[] prices = [(1049, 1199), (500, 600), (300, 360), (800, 900), (200, 260), (400, 410), (700, 705), (150, 152), (900, 910)];
        ShopDraft Phone(string shop, int i, decimal price, bool coded) =>
            new($"p{i}", $"Samsung Galaxy A{i + 1}5 8/128GB Black", price) { ShopCode = shop, KindCode = "phones", Brand = "Samsung", MakerCode = coded ? $"SMA{i + 1}55X" : null };
        await ReadAsync(SourceCodes.Gorgia, [.. prices.Select((p, i) => Phone(SourceCodes.Gorgia, i, p.Next, bothCoded))]);
        await ReadAsync(SourceCodes.Domino, [.. prices.Select((p, i) => Phone(SourceCodes.Domino, i, p.Cheap, true))]);
        await CalculateAsync();
        var niche = (await NichesAsync(s => s.GetOneAsync("phones", default)))!;
        var sign = niche.Signs.Single(s => s.Code == NicheSignCode.OtherShops);
        Assert.Equal((true, bothCoded, 9), (sign.Met, sign.MetCareful, sign.Of));
    }

    [Theory]
    [InlineData("evidence")]
    [InlineData("private use")]
    public async Task Used_ones_of_shops_that_are_no_reference_count_for_nothing(string what)
    {
        await CostsAsync();
        await ReadAsync(SourceCodes.Pricechek, [.. Enumerable.Range(1, 8).Select(i => At($"Shop{i}", $"s{i}", 500 + i, $"Samsung Galaxy A{i}5 128GB", "phones", "Samsung"))]);
        await ReadAsync(SourceCodes.Pricechek, At("Shop1", "n1", 1999, "Apple iPhone 15 128GB", "phones", "Apple"));
        decimal[] used = [1450, 1460, 1470, 1490, 1510, 1600, 1650, 1700];
        await ReadAsync(SourceCodes.Pricechek, [.. used.Select((p, i) => At(i % 2 == 0 ? "UsedA" : "UsedB", $"u{i}", p, "Apple iPhone 15 128GB", "phones", "Apple") with { Condition = ShopCondition.Used })]);
        await using (var db = NewContext())
            await db.Shops.Where(s => s.Name == "UsedA" || s.Name == "UsedB")
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, what != "evidence").SetProperty(x => x.PrivateUse, what == "private use"));
        await JudgeAllAsync();
        await CalculateAsync();
        // Without this the used ones make a niche with 1,337.50 GEL to pay, see Used_ones_keep_their_price_and_are_only_worth_watching.
        Assert.Null(await NichesAsync(s => s.GetOneAsync(Iphones, default)));
        Assert.DoesNotContain(await ReadAsync(db => db.Niches.ToListAsync()), n => n.Key.EndsWith("|used", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sold_out_counts_only_after_it_was_in_stock()
    {
        // LEGO sets with the code of the maker at four shops. Domino is cheaper than Topsport, so other shops ask more.
        ShopDraft Lego(string shop, int i, decimal price, ShopStock stock) =>
            new($"l{i}", $"LEGO City {60300 + i}", price) { ShopCode = shop, KindCode = "construction-sets", Brand = "LEGO", MakerCode = $"{60300 + i}", Stock = stock };
        async Task ReadAllAsync(ShopStock atTwo)
        {
            foreach (var (shop, price, stock) in new[] { (SourceCodes.Domino, 500m, ShopStock.InStock), (SourceCodes.Topsport, 650m, ShopStock.InStock), (SourceCodes.Gorgia, 650m, atTwo), (SourceCodes.Alta, 650m, atTwo) })
                await ReadAsync(shop, [.. Enumerable.Range(1, 10).Select(i => Lego(shop, i, price + 10 * i, stock))]);
        }
        Task<IReadOnlyList<NicheSign>> SignsAsync() => NichesAsync(async s => (await s.GetOneAsync("construction-sets", default))!.Signs);

        // Sold out at two shops from the first look, and in stock two weeks later: nothing went.
        await ReadAllAsync(ShopStock.SoldOut);
        GoTo(Dec4.AddDays(14));
        await ReadAllAsync(ShopStock.InStock);
        await CalculateAsync();
        Assert.DoesNotContain(await SignsAsync(), s => s.Code == NicheSignCode.SoldOut);

        // Now they went from in stock to sold out.
        GoTo(Dec4.AddDays(15));
        await ReadAllAsync(ShopStock.SoldOut);
        await CalculateAsync();
        var sold = (await SignsAsync()).Single(s => s.Code == NicheSignCode.SoldOut);
        Assert.Equal((true, 10, 10), (sold.Met, sold.Count, sold.Of));
    }

    [Fact]
    public async Task A_key_that_no_longer_reads_back_breaks_nothing()
    {
        await ShopSettingsAsync(new ShopSettings { Niches = new() { Risk = NicheRisk.Normal } });
        await VacuumsAsync();
        await CalculateAsync();
        // As after a new data file that has no such fact any more.
        const string Old = "vacuum-cleaners|gone=1";
        await using (var db = NewContext())
        {
            await db.Niches.Where(n => n.Key == Vacuums).ExecuteUpdateAsync(n => n.SetProperty(x => x.Key, Old));
            db.NicheMarks.Add(new() { Key = Old, Followed = true, Told = System.Text.Json.JsonSerializer.SerializeToElement<object?>(null) });
            await db.SaveChangesAsync();
        }
        Assert.Equal("vacuum-cleaners|brand=dreame", Assert.Single((await NichesAsync(s => s.GetAsync(null, default))).Begin).Key);
        Assert.Null(await NichesAsync(s => s.GetOneAsync(Old, default)));
        Assert.Equal(0, (await ResellAsync(r => r.GetIdeasAsync(new(Niche: Old), default))).Total);
        await CalculateAsync(); // the followed mark tells nothing and breaks nothing
        Assert.Empty(await ReadAsync(db => db.Alerts.Where(a => a.Code == NicheFinder.Message).ToListAsync()));
    }

    [Fact]
    public async Task Pieces_fewer_are_too_early_for_two_weeks()
    {
        ShopDraft Lego(int i, string shop, int pieces) => At(shop, $"l{i}", 100 + i, $"LEGO City {60300 + i}", "construction-sets", "LEGO") with { StockCount = pieces };
        await ReadAsync(SourceCodes.Pricechek, [.. Enumerable.Range(1, 10).Select(i => Lego(i, i % 2 == 0 ? "ShopA" : "ShopB", 20))]);
        GoTo(Dec4.AddDays(13));
        await ReadAsync(SourceCodes.Pricechek, [.. Enumerable.Range(1, 10).Select(i => Lego(i, i % 2 == 0 ? "ShopA" : "ShopB", 15))]);
        await CalculateAsync();
        var early = await ShownAsync(NicheRisk.Open);
        var waits = Assert.Single(early.Early);
        Assert.Equal(("construction-sets", Dec4.AddDays(14)), (waits.Key, early.EarlyFrom));
        Assert.Equal((false, (DateOnly?)Dec4.AddDays(14)), Assert.Single(waits.Signs) is var s ? (s.Met, s.From) : default);

        GoTo(Dec4.AddDays(14));
        await CalculateAsync();
        var niche = Assert.Single((await ShownAsync(NicheRisk.Open)).Watch);
        var falls = Assert.Single(niche.Signs);
        Assert.Equal((NicheSignCode.StockFalls, true, 10, 10, 50m, 25m), (falls.Code, falls.Met, falls.Count, falls.Of, falls.Amount, falls.Percent));
    }

    [Fact]
    public async Task A_hidden_niche_stays_hidden_and_a_followed_one_tells_what_changed()
    {
        await ShopSettingsAsync(new ShopSettings { Niches = new() { Risk = NicheRisk.Normal } });
        await VacuumsAsync();
        await CalculateAsync();
        Assert.True(await NichesAsync(s => s.MarkAsync(Vacuums, NicheAction.Hide, default)));
        Assert.False(await NichesAsync(s => s.MarkAsync("tvs", NicheAction.Hide, default)));
        await CalculateAsync();
        var shown = await NichesAsync(s => s.GetAsync(null, default));
        Assert.Equal((1, "vacuum-cleaners|brand=dreame"), (shown.Hidden, Assert.Single(shown.Begin).Key));
        await NichesAsync(s => s.MarkAsync(Vacuums, NicheAction.Show, default));
        Assert.Equal(Vacuums, Assert.Single((await NichesAsync(s => s.GetAsync(null, default))).Begin).Key);

        // Following remembers what is true at the next calculation, and tells only what changes later.
        await PhoneOnAsync(PhoneKind.Chances);
        await NichesAsync(s => s.MarkAsync(Vacuums, NicheAction.Follow, default));
        await CalculateAsync();
        GoTo(Dec4.AddDays(1));
        await ReadAsync(SourceCodes.Pricechek, [.. Enumerable.Range(0, 9).Select(i => At("MiStore", $"v{i}", 100 + i, $"Dreame V{i + 1}0", Vacuums, "Dreame"))]);
        await CalculateAsync();
        await CalculateAsync(); // once a day
        var told = Assert.Single(await ReadAsync(db => db.Alerts.Where(a => a.Code == NicheFinder.Message).ToListAsync()));
        // The large differences are gone, so the niche is gone with them.
        Assert.Equal(["Vacuum cleaners", "No longer met: other shops ask more.", NicheView.NoSales], told.Text.Split('\n'));
        Assert.Equal(told.Text, Assert.Single(Telegram.Sent)); // no price in it, so nothing to date
    }
}
