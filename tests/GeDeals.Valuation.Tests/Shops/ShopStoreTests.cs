using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>What a shop that is read by a row says, and what is stored of it (docs/PLAN_MARKET.md, sections 3.3, 4.4 and 4.6).</summary>
public class ShopStoreTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private const string Site = SourceCodes.Domino;

    private static ShopDraft Thing(string id, decimal price, string? title = null) => new(id, title ?? $"ნივთი {id}", price) { ShopCode = "domino", Stock = ShopStock.InStock };

    private static ShopDraft[] Things(int count, Func<int, ShopDraft> thing) => [.. Enumerable.Range(1, count).Select(thing)];

    /// <summary>GEL for one euro, from this day on.</summary>
    private async Task RateAsync(int day, decimal rate)
    {
        await using var db = Db();
        db.Add(new ExchangeRate { Currency = "EUR", ValidFrom = Day.AddDays(day), GelPerUnit = rate });
        await db.SaveChangesAsync();
    }

    private async Task ByRowAsync()
    {
        await using var db = Db();
        await db.Database.ExecuteSqlRawAsync("truncate exchange_rates, shop_stock, collection_runs, settings");
        db.Add(new SettingsRow());
        await db.SaveChangesAsync();
        await db.Sources.Where(s => s.Code == Site).ExecuteUpdateAsync(s => s.SetProperty(x => x.Reader, "woo"));
    }

    // ---- currency ----

    [Fact]
    public async Task A_price_in_euro_is_converted_and_another_rate_is_no_other_price()
    {
        await ByRowAsync();
        await RateAsync(0, 3m);
        await RateAsync(1, 3.1m);
        var cup = Thing("cup", 43) with { Currency = "EUR", OldPrice = 50 };
        Assert.Equal(1, (await ReadAsync(Site, Day, cup)).New);
        Assert.Equal((129m, 43m, "EUR", null), (await ItemAsync("cup")) is var first ? (first.Price, first.Asked, first.AskedIn, first.OldPrice) : default);
        Assert.Equal(0, (await ReadAsync(Site, Day.AddDays(1), cup)).Changed);
        var item = await ItemAsync("cup");
        Assert.Equal((133.3m, false), (item.Price, item.Compares));
        Assert.Equal((43m, "EUR", 2), Assert.Single(item.Prices) is var only ? (only.Price, only.Currency, only.LookDays) : default);
        Assert.Equal(1, (await ReadAsync(Site, Day.AddDays(2), cup with { Price = 40 })).Changed);
        // The same number in GEL is another price.
        Assert.Equal(1, (await ReadAsync(Site, Day.AddDays(3), Thing("cup", 40))).Changed);
        Assert.Equal((40m, null, null), (await ItemAsync("cup")) is var now ? (now.Price, now.Asked, now.AskedIn) : default);
    }

    [Fact]
    public async Task Without_a_rate_there_is_no_price()
    {
        await ByRowAsync();
        Assert.Equal(0, (await ReadAsync(Site, Day, Thing("cup", 43) with { Currency = "EUR" })).New);
        Assert.Empty(await ItemsAsync());
    }

    [Fact]
    public async Task A_page_that_changes_to_euro_stores_nothing()
    {
        await ByRowAsync();
        await RateAsync(0, 3m);
        await ReadAsync(Site, Day, Things(12, n => Thing($"{n}", 100 + n)));
        var trouble = await Assert.ThrowsAsync<SiteTroubleException>(() => ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", 30 + n) with { Currency = "EUR" })));
        Assert.Equal(SiteTrouble.NoPrices, trouble.Trouble);
        Assert.All(await ItemsAsync(), i => Assert.Equal((Day, null, 1), (i.SeenOn, i.AskedIn, i.Prices.Count)));
    }

    // ---- a page that cannot be true ----

    [Theory]
    [InlineData(100)]
    [InlineData(0.1)]
    public async Task Prices_that_all_change_by_the_same_factor_store_nothing(double factor)
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Things(12, n => Thing($"{n}", 100 + n)));
        var trouble = await Assert.ThrowsAsync<SiteTroubleException>(() => ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", (100 + n) * (decimal)factor))));
        Assert.Equal(SiteTrouble.WrongPrices, trouble.Trouble);
        Assert.All(await ItemsAsync(), i => Assert.Equal(Day, i.SeenOn));
        Assert.Equal(12, (await ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", (100 + n) * 0.5m)))).Changed); // everything at half price is a sale
    }

    [Fact]
    public async Task A_page_where_all_known_prices_are_missing_is_an_error_and_sold_out_goods_without_a_price_are_none()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Things(12, n => Thing($"{n}", 100 + n)));
        var trouble = await Assert.ThrowsAsync<SiteTroubleException>(() => ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", 0))));
        Assert.Equal(SiteTrouble.NoPrices, trouble.Trouble);
        await ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", 0) with { Stock = ShopStock.SoldOut }));
        // They were seen, and nobody saw a price of this day.
        Assert.All(await ItemsAsync(), i => Assert.Equal((ShopStock.SoldOut, Day, Day.AddDays(1), 1), (i.Stock, i.SeenOn, TbilisiTime.DayOf(i.SeenAt), i.Prices[0].LookDays)));
    }

    [Fact]
    public async Task Numbers_that_mean_other_goods_now_store_nothing()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Things(12, n => Thing($"{n}", 100 + n, $"საღებავი {n}00 მლ")));
        var trouble = await Assert.ThrowsAsync<SiteTroubleException>(() => ReadAsync(Site, Day.AddDays(1), Things(12, n => Thing($"{n}", 100 + n, $"საღებავი {n + 1}00 მლ"))));
        Assert.Equal(SiteTrouble.OtherThings, trouble.Trouble);
    }

    // ---- variants ----

    [Fact]
    public async Task A_variant_with_another_price_is_a_thing_of_its_own_and_its_parent_is_not_beside_it()
    {
        await ByRowAsync();
        var parent = Thing("p", 18.5m, "Rayhaan Aquatica") with { PriceFrom = true, Brand = "Rayhaan", SiteKind = "სუნამო" };
        var same = Thing("same", 50, "Colours");
        ShopDraft[] variants =
        [
            Thing("v1", 229, "100მლ (სრული ფლაკონი)") with { VariantOf = "p", OldPrice = 250 }, Thing("v2", 39.9m, "10 მლ (200 შესხურება)") with { VariantOf = "p" },
            Thing("red", 50, "red") with { VariantOf = "same" }, Thing("lost", 9, "x") with { VariantOf = "nobody" },
        ];
        await ReadAsync(Site, Day, parent, same);
        Assert.False((await ItemAsync("p")).Compares);
        await ReadAsync(Site, Day, variants);
        var items = await ItemsAsync();
        Assert.Equal(["p", "same", "v1", "v2"], items.Select(i => i.ExternalId).Order());
        Assert.Equal(("Rayhaan Aquatica 100მლ (სრული ფლაკონი)", 229m, 250m, false, "Rayhaan", 0.1m), items.Single(i => i.ExternalId == "v1") is var v ? (v.Title, v.Price, v.OldPrice, v.PriceFrom, v.Brand, v.SizeAmount) : default);
        await using var db = Db();
        Assert.Equal(["same", "v1", "v2"], (await Valuation.Shops.ShopRow.LoadAsync(db, _ => true, Day, default)).SelectMany(r => r.Items).Select(i => i.ExternalId).Order());
        await ReadAsync(Site, Day.AddDays(1), parent); // and it stays so on the next day
        await using var later = Db();
        Assert.DoesNotContain("p", (await Valuation.Shops.ShopRow.LoadAsync(later, _ => true, Day, default)).SelectMany(r => r.Items).Select(i => i.ExternalId));
    }

    // ---- new, used, copies ----

    [Fact]
    public async Task A_copy_a_used_one_and_one_that_says_nothing_are_never_the_new_one()
    {
        await ByRowAsync();
        var code = ShopData.RealBarcode(486000000001);
        var pot = new ShopDraft("new", "Bosch MUM 1000", 100) { ShopCode = "gorgia", Brand = "Bosch", MakerCode = "MUM1000", Barcode = code };
        await ReadAsync(SourceCodes.Gorgia, Day, pot);
        await ReadAsync(Site, Day, [.. new[] { ShopCondition.Copy, ShopCondition.Used, ShopCondition.NotSaid, ShopCondition.Opened }.Select(c => pot with { ExternalId = c.ToString(), ShopCode = "domino", Condition = c, Price = 50 })]);
        var items = await ItemsAsync();
        Assert.Equal(5, items.Select(i => i.ProductId).Distinct().Count());
        Assert.All(items.Where(i => i.Condition != ShopCondition.New), i => Assert.Equal((null, null, null, i.Condition), (i.Product!.Barcode, i.Product.CodeKey, i.Product.NameKey, i.Product.Condition)));
        await ReadAsync(Site, Day.AddDays(1), pot with { ExternalId = "two", ShopCode = "domino", Price = 90 });
        Assert.Equal((await ItemAsync("new")).ProductId, (await ItemAsync("two")).ProductId);

        await using var db = Db();
        await new ShopPriceService(db, new FakeTimeProvider(ShopData.At(Day.AddDays(1), 13))).RecalculateAsync(null, default);
        Assert.Equal(ShopVerdict.TooEarly, (await ItemAsync("Copy")).Verdict);
    }

    [Fact]
    public async Task What_is_written_by_a_person_loses_its_phone_numbers()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Thing("ad", 100, "ველოსიპედი 032 2 12 34 56") with { Condition = ShopCondition.Ad, Attributes = new Dictionary<string, string> { ["ფერი"] = "წითელი 599123456", ["long"] = new('x', 300) } });
        var item = await ItemAsync("ad");
        Assert.DoesNotContain("12", item.Title);
        Assert.Equal(["ფერი"], item.Attributes.Keys);
        Assert.DoesNotContain("599", item.Attributes["ფერი"]);
    }

    // ---- what is stored of a look ----

    [Fact]
    public async Task The_same_price_goes_on_over_a_gap_and_proves_no_days()
    {
        await ByRowAsync();
        foreach (var day in new[] { 0, 42, 84 })
            await ReadAsync(Site, Day.AddDays(day), Thing("1", 50));
        Assert.Equal((3, (short)42), Assert.Single((await ItemAsync("1")).Prices) is var only ? (only.LookDays, only.GapDays) : default);
        // Looks that come often again begin a period whose days are known.
        await ReadAsync(Site, Day.AddDays(86), Thing("1", 50));
        Assert.Equal([(short)42, (short)0], (await ItemAsync("1")).Prices.Select(p => p.GapDays));
        // And a period that was looked at often ends before a gap.
        await ReadAsync(Site, Day.AddDays(88), Thing("1", 50));
        await ReadAsync(Site, Day.AddDays(120), Thing("1", 50));
        Assert.Equal([(3, (short)42), (2, (short)2), (1, (short)0)], (await ItemAsync("1")).Prices.Select(p => (p.LookDays, p.GapDays)));
    }

    [Fact]
    public async Task Stock_is_written_only_when_it_changes()
    {
        await ByRowAsync();
        var thing = Thing("1", 50);
        foreach (var (day, count) in new[] { (0, 5), (1, 5), (2, 3), (2, 2), (3, 2) })
            await ReadAsync(Site, Day.AddDays(day), thing with { StockCount = count });
        await ReadAsync(Site, Day.AddDays(4), thing with { Stock = ShopStock.SoldOut, StockCount = 0 });
        await using var db = Db();
        Assert.Equal([(Day, 5), (Day.AddDays(2), 2), (Day.AddDays(4), 0)], (await db.ShopStock.OrderBy(s => s.Day).ToListAsync()).Select(s => (s.Day, s.StockCount!.Value)));
        await new ShopPriceService(db, new FakeTimeProvider(ShopData.At(Day.AddDays(2 * 365 + 3)))).RecalculateDueAsync(default);
        Assert.Equal([Day.AddDays(4)], await db.ShopStock.Select(s => s.Day).ToListAsync());
    }

    [Fact]
    public async Task Sizes_that_a_shop_names_in_its_fields_are_not_sure()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Thing("shoe", 100, "ბათინკი ზამთრის") with { Attributes = new Dictionary<string, string> { ["ზომა"] = "41, 42" } }, Thing("tv", 100, "ტელევიზორი") with { Attributes = new Dictionary<string, string> { ["ზომა"] = "55" } });
        Assert.Equal([new ShopItemSize("41", null), new("42", null)], (await ItemAsync("shoe")).Sizes);
        Assert.Empty((await ItemAsync("tv")).Sizes);
    }

    [Fact]
    public async Task A_kind_that_the_customer_chose_stays()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Thing("1", 50));
        await using (var db = Db())
            await db.ShopProducts.ExecuteUpdateAsync(p => p.SetProperty(x => x.KindCode, "milk").SetProperty(x => x.KindChosen, true));
        await ReadAsync(Site, Day.AddDays(1), Thing("1", 50, "მაგიდა ნივთი 1"));
        Assert.Equal("milk", (await ItemAsync("1")).Product!.KindCode);
    }

    // ---- judging ----

    [Fact]
    public async Task Goods_of_a_shop_without_evidence_count_for_nothing()
    {
        await ByRowAsync();
        await using (var db = Db())
            await db.Shops.Where(s => s.Code == "domino").ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
        await ReadAsync(SourceCodes.Nabiji, Day, ShopData.Milk("2nabiji", 10));
        await ReadAsync(Site, Day, ShopData.Milk("domino", 2, 20));
        await using var after = Db();
        await new ShopPriceService(after, new FakeTimeProvider(ShopData.At(Day, 13))).RecalculateAsync(null, default);
        var items = await ItemsAsync();
        Assert.Single(items.Select(i => i.ProductId).Distinct());
        Assert.Equal((ShopVerdict.TooEarly, 0), items.Single(i => i.ShopCode == "domino") is var d ? (d.Verdict, d.Facts.Count) : default);
    }

    [Theory]
    [InlineData(true, ShopCondition.New)]
    [InlineData(false, ShopCondition.Used)]
    public async Task A_from_price_and_a_price_of_another_condition_are_no_history_of_one_exact_price(bool from, ShopCondition condition)
    {
        await ByRowAsync();
        async Task<ShopItem> JudgedAsync(int day, ShopDraft draft)
        {
            await ReadAsync(Site, Day.AddDays(day), draft);
            await using var db = Db();
            await new ShopPriceService(db, new FakeTimeProvider(ShopData.At(Day.AddDays(day), 13))).RecalculateAsync(null, default);
            return await ItemAsync("1");
        }
        for (var day = 0; day < 16; day++)
            await JudgedAsync(day, Thing("1", 200) with { PriceFrom = from, Condition = condition });

        var now = await JudgedAsync(16, Thing("1", 120));
        Assert.Equal((true, ShopVerdict.TooEarly), (now.Compares, now.Verdict));
        Assert.DoesNotContain(now.Facts, f => f.Code is ShopFactCode.BelowUsual or ShopFactCode.SawFall);

        // The same amount begins a new time too, and from then on the days count.
        await JudgedAsync(17, Thing("1", 120) with { PriceFrom = from, Condition = condition });
        for (var day = 18; day < 32; day++)
            await JudgedAsync(day, Thing("1", 120));
        Assert.Equal([200m, 120m, 120m, 120m], (await ItemAsync("1")).Prices.OrderBy(p => p.Id).Select(p => p.Price));
        Assert.Equal(ShopVerdict.GoodPrice, (await JudgedAsync(32, Thing("1", 90))).Verdict);
    }

    [Fact]
    public async Task Once_a_day_only_what_changes_by_time_is_judged()
    {
        await ByRowAsync();
        await ReadAsync(Site, Day, Thing("offer", 50) with { OldPrice = 80, OfferUntil = Day }, Thing("other", 50));
        await using (var db = Db())
            await db.ShopItems.ExecuteUpdateAsync(i => i.SetProperty(x => x.Rank, (short)99));
        async Task<string> JudgedAsync(int day)
        {
            await using var db = Db();
            await new ShopPriceService(db, new FakeTimeProvider(ShopData.At(Day.AddDays(day)))).RecalculateDueAsync(default);
            var judged = await db.ShopItems.Where(i => i.Rank != 99).OrderBy(i => i.ExternalId).Select(i => i.ExternalId).ToListAsync();
            await db.ShopItems.ExecuteUpdateAsync(i => i.SetProperty(x => x.Rank, (short)99));
            return string.Join(' ', judged);
        }
        Assert.Equal(["", "offer", "offer other", ""], [await JudgedAsync(0), await JudgedAsync(1), await JudgedAsync(8), await JudgedAsync(40)]);

        // The app was closed in the middle of a site.
        await using (var db = Db())
        {
            db.Add(new CollectionRun { Kind = RunKind.Shop, SourceCode = Site, StartedAt = ShopData.At(Day, 11), FinishedAt = ShopData.At(Day, 14), Status = RunStatus.Interrupted });
            await db.SaveChangesAsync();
        }
        Assert.Equal(["offer other", "offer other"], [await JudgedAsync(0), await JudgedAsync(4)]); // also after a long weekend
    }
}
