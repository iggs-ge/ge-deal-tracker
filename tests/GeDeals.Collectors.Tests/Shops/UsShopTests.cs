using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>
/// US Shopify shops read by the branch of the shop reader (docs/PLAN_0.14.md, section 5.6): their own market, tables, name, gate and limits, and every
/// refusal kept. Real services on a test database; the network is made up, nothing goes out.
/// </summary>
[Collection(UsRowsCollection.Name)]
public class UsShopTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Ua = "GeDealTracker/0.14 (personal price reader; obeys robots.txt)";
    private const string Open = "User-agent: *\nAllow: /\n";

    // ---- what needs no database ----

    [Fact]
    public void A_row_without_market_is_Georgian_and_a_US_row_is_in_dollars_in_its_own_lane()
    {
        Assert.All(ShopSites.All, r => Assert.Equal(MarketCodes.Georgia, r.Market));
        var row = UsShops.RowOf("www.fangamer.com", "Fangamer");
        Assert.Equal((MarketCodes.Usa, "USD", "shopify-us", "fangamer.com"), (row.Market, row.Currency, row.Lane, row.SourceCode));
        Assert.Equal(("variants.0.grams", 7, 20, 15), (row.Weight, row.Days, row.Daily, row.Pause));
        Assert.Equal("/products.json?limit=250&page={n}", row.Lists![0].Path);
        var (rows, broken) = ShopSites.Read(new JsonArray(JsonNode.Parse("""{ "host": "shop-a.com", "name": "A", "system": "shopify", "market": "US" }""")));
        Assert.Empty(rows);
        Assert.Contains("us_shops", broken["shop-a.com"]);
    }

    [Fact]
    public void Find_knows_a_US_row_only_after_it_is_set_and_never_in_place_of_a_Georgian_one()
    {
        ShopSites.SetUs([UsShops.RowOf("find-test-shop.com", "T"), ShopSites.All[0] with { Market = MarketCodes.Usa }]);
        Assert.Equal(MarketCodes.Usa, ShopSites.Find("find-test-shop.com")!.Market);
        Assert.Equal(MarketCodes.Georgia, ShopSites.Find(ShopSites.All[0].SourceCode)!.Market);
        ShopSites.SetUs([]);
        Assert.Null(ShopSites.Find("find-test-shop.com"));
    }

    [Theory]
    [InlineData("www.amazon.com", true)]
    [InlineData("shop.target.com", true)]
    [InlineData("bestbuy.ca", true)]
    [InlineData("ebay.co.uk", true)]
    [InlineData("amzn.to", true)]
    [InlineData("www.walmart.com", true)]
    [InlineData("targetsports.com", false)]
    [InlineData("www.fangamer.com", false)]
    public void The_never_read_list_goes_by_label(string host, bool never)
    {
        Assert.Equal(never, UsShops.IsNeverRead(host));
        if (never)
            Assert.Throws<ArgumentException>(() => UsShops.RowOf(host, "x"));
    }

    [Fact]
    public void Grams_are_of_the_cheapest_variant_and_a_from_price_says_others_cost_more()
    {
        var two = Assert.Single(UsProducts.Read(Products(Product(1, "Lamp", Variant(10, grams: 0), Variant(12, grams: 500)))));
        Assert.Equal((10m, true, (int?)null), (two.Price, two.From, two.Grams));
        var one = Assert.Single(UsProducts.Read(Products(Product(2, "Lamp", Variant(10, grams: 450)))));
        Assert.Equal((10m, false, (int?)450), (one.Price, one.From, one.Grams));
    }

    [Theory]
    [InlineData("0.00", null)]
    [InlineData("9.00", null)]
    [InlineData("10.00", null)]
    [InlineData("12.50", 12.5)]
    public void An_old_price_counts_only_above_the_price(string compareAt, double? old)
    {
        var draft = Assert.Single(UsProducts.Read(Products(Product(1, "Lamp", Variant(10, compareAt: compareAt)))));
        Assert.Equal(old is null ? null : (decimal)old, draft.Old);
    }

    [Fact]
    public void The_recorded_page_gives_what_is_kept_and_nothing_of_a_description()
    {
        var drafts = UsProducts.Read(SiteHarness.Fixture("us/products.json"));
        Assert.Equal(["7001001", "7001002", "7001003"], drafts.Select(d => d.ExternalId)); // the gift card has no price
        var lego = drafts[0];
        Assert.Equal((649.99m, (decimal?)699.99m, 11340, "75367", "LEGO", "Building Sets"), (lego.Price, lego.Old, lego.Grams!.Value, lego.Sku, lego.Vendor, lego.ProductType));
        var camera = drafts[1];
        Assert.Equal((1498m, (decimal?)null, true, (int?)null, true), (camera.Price, camera.Old, camera.From, camera.Grams, camera.InStock));
        Assert.DoesNotContain(typeof(UsDraft).GetProperties(), p => p.Name.Contains("Html") || p.Name.Contains("Image") || p.Name.Contains("Body"));
        Assert.Throws<FormatException>(() => UsProducts.Read("<html><form action=\"/password\"></form></html>"));
    }

    [Theory]
    [InlineData("Apple iPhone 13 128GB Refurbished", null, false, AbroadCondition.Refurbished)]
    [InlineData("Sony A7 III body, pre-owned", null, false, AbroadCondition.Used)]
    [InlineData("Sony A7 III body", "open-box", false, AbroadCondition.Opened)]
    [InlineData("Sony A7 III body", null, false, AbroadCondition.New)]
    [InlineData("Nikon Z6", null, true, AbroadCondition.Used)]
    [InlineData("Nikon Z6 new in box", null, true, AbroadCondition.New)]
    [InlineData("Certified Refurbished Bose QC45", null, false, AbroadCondition.Refurbished)]
    [InlineData("Unused gift box", null, false, AbroadCondition.New)]
    public void The_condition_comes_from_the_shops_words(string title, string? tag, bool shopSellsUsed, AbroadCondition expected) =>
        Assert.Equal(expected, UsConditions.Of(title, null, tag is null ? [] : [tag], shopSellsUsed));

    [Fact]
    public void Only_new_items_get_the_keys_that_propose_a_pair()
    {
        var lego = new UsDraft("1", "LEGO Star Wars 75367 Venator", "v", 649.99m, null, false, true, null, "75367", "LEGO", "Building Sets", []);
        Assert.Equal("75367", UsShopIngestor.Read(lego, false, 2.5m).LegoSet);
        var used = lego with { Title = "LEGO Star Wars 75367 Venator, used" };
        Assert.Equal((AbroadCondition.Used, (string?)null, (string?)null, (string?)null), UsShopIngestor.Read(used, false, 2.5m) is var f ? (f.Condition, f.LegoSet, f.DeviceKey, f.MakerKey) : default);
        Assert.Null(UsShopIngestor.Read(lego with { Vendor = "Shop" }, true, 2.5m).LegoSet); // a shop of used goods: "Venator" says no "new"
        Assert.Null(UsShopIngestor.LegoSet(lego with { Title = "Star Wars Venator 75367", Vendor = "Bricks Inc" }));
        Assert.Equal("10497", UsShopIngestor.LegoSet(lego with { Title = "Galaxy Explorer", Vendor = "LEGO", Sku = "10497" }));
    }

    [Theory]
    [InlineData("LEGO Star Wars Advent Calendar 2024 75395", "75395")] // a year before the set number
    [InlineData("LEGO 2023 Creator 31139 Cozy House", "31139")]
    [InlineData("LEGO 10497 Galaxy Explorer 2022", "10497")]
    [InlineData("LEGO Advent Calendar 2024", "2024")] // only a year: kept as before, it is a proposal only
    public void The_LEGO_set_number_is_not_a_year_when_the_title_has_another_number(string title, string expected) =>
        Assert.Equal(expected, UsShopIngestor.LegoSet(new UsDraft("1", title, "v", 49.99m, null, false, true, null, null, "LEGO", null, [])));

    [Fact]
    public void Robots_rules_for_our_name_count_before_those_for_everybody()
    {
        Assert.False(Robots.Parse("User-agent: GeDealTracker\nDisallow: /products.json\n\nUser-agent: *\nAllow: /", UsShops.RobotsName).Allows("/products.json?limit=250&page=1"));
        Assert.True(Robots.Parse(Open, UsShops.RobotsName).Allows("/products.json?limit=250&page=1"));
        Assert.True(Robots.Parse("User-agent: PersonalPriceReader\nDisallow: /", UsShops.RobotsName).Allows("/products.json"));
    }

    [Fact]
    public void A_429_makes_the_lane_wait_ten_minutes_or_what_the_shop_asks_if_longer()
    {
        var now = SiteHarness.Start;
        Assert.Equal(now.AddMinutes(10), UsLane.AfterLimit(new(), "a.com", TimeSpan.FromSeconds(120), now).State.WaitUntil);
        Assert.Equal(now.AddMinutes(30), UsLane.AfterLimit(new(), "a.com", TimeSpan.FromSeconds(1800), now).State.WaitUntil);
        Assert.Equal(now.AddMinutes(10), UsLane.AfterLimit(new(), "a.com", null, now).State.WaitUntil);
    }

    [Fact]
    public void Three_limits_of_different_shops_in_an_hour_pause_the_lane_until_tomorrow_and_three_such_days_switch_it_off()
    {
        var day = new DateOnly(2026, 12, 2);
        var at = TbilisiTime.StartOfDayUtc(day).AddHours(10); // 10:00 Tbilisi
        var (state, off) = UsLane.AfterLimit(new(), "a.com", null, at);
        (state, off) = UsLane.AfterLimit(state, "b.com", null, at.AddMinutes(20));
        Assert.Null(state.PausedUntil);
        Assert.Equal(at.AddMinutes(30), state.WaitUntil); // goes on after the wait
        (state, off) = UsLane.AfterLimit(state, "b.com", null, at.AddMinutes(45)); // the same shop again is no third shop
        Assert.Null(state.PausedUntil);
        (state, off) = UsLane.AfterLimit(state, "c.com", null, at.AddMinutes(50));
        Assert.Equal(TbilisiTime.StartOfDayUtc(day.AddDays(1)), state.PausedUntil);
        Assert.NotNull(UsLane.Waits(state, at.AddHours(13).AddMinutes(59)));
        Assert.Null(UsLane.Waits(state, TbilisiTime.StartOfDayUtc(day.AddDays(1))));
        Assert.False(off);
        // An hour apart is no pause.
        var (spread, _) = UsLane.AfterLimit(new(), "a.com", null, at);
        (spread, _) = UsLane.AfterLimit(spread, "b.com", null, at.AddMinutes(40));
        (spread, _) = UsLane.AfterLimit(spread, "c.com", null, at.AddMinutes(70));
        Assert.Null(spread.PausedUntil);
        for (var i = 1; i < 3; i++)
        {
            var next = TbilisiTime.StartOfDayUtc(day.AddDays(i)).AddHours(10);
            foreach (var host in new[] { "a.com", "b.com", "c.com" })
                (state, off) = UsLane.AfterLimit(state, host, null, next);
        }
        Assert.True(off);
        Assert.Equal(day.AddDays(2), state.StoppedOn);
    }

    [Fact]
    public void The_day_and_the_hour_have_their_limits_and_the_check_gets_only_what_reading_leaves()
    {
        Assert.Equal((6000, 250), (DailyPages.UsADay, DailyPages.UsAnHour));
        Assert.Equal(1, DailyPages.UsFree(5999, 0));
        Assert.Equal(0, DailyPages.UsFree(6000, 0));
        Assert.Equal(0, DailyPages.UsFree(100, 250));
        Assert.Equal(250, DailyPages.UsFree(0, 0));
        var noon = TbilisiTime.StartOfDayUtc(new(2026, 12, 2)).AddHours(12);
        // The one gate of the US lane waits 15 to 22.5 s after a request ends (SiteLimiter), about 19.75 s with the request: never more than 4,374 a day
        // and 182 an hour, whatever the limits allow. The check is counted against that.
        Assert.Equal((4374, 182), (DailyPages.UsReachableADay, DailyPages.UsReachableAnHour));
        Assert.Equal(3000, DailyPages.UsCheckShare(0, 0, 0, 0, noon));
        Assert.Equal(2374, DailyPages.UsCheckShare(2000, 0, 2000, 0, noon));
        Assert.Equal(0, DailyPages.UsCheckShare(4300, 270, 2000, 0, noon));
        // From 20:00 the check gets what it sent already and what is left of the day: at 21:00, 500 read and 1,500 checked, it may go on to 3,874.
        Assert.Equal(0, DailyPages.UsCheckShare(4300, 270, 5000, 0, noon.AddHours(9)));
        Assert.Equal(3874, DailyPages.UsCheckShare(500, 0, 2000, 1500, noon.AddHours(9)));
        // The share of a whole day, for the days left, does not change in the evening.
        Assert.Equal(104, DailyPages.UsCheckDaily(4000, 270));
        Assert.Equal(0, DailyPages.UsCheckDaily(4300, 270));
        Assert.Equal(3000, DailyPages.UsCheckDaily(0, 0));
    }

    /// <summary>
    /// A week of 8,000 kept shops with their due days spread, at the pace the gate really allows: reading first, the check only with what is left, never
    /// over 6,000 a day or 250 an hour, nor over what the pauses allow. 8,000 shops of about 3 pages and robots.txt need more than the gate gives: reading
    /// falls behind (the round grows past 7 days, and the screens say so), and the check gets nothing.
    /// </summary>
    [Fact]
    public void A_simulated_week_of_8000_shops_never_passes_the_limits_nor_the_pace_of_the_gate()
    {
        const int shops = 8000, pagesEach = 3; // about 2.5 pages and robots.txt
        var dueEachDay = shops / 7 * (pagesEach + 1);
        var start = TbilisiTime.StartOfDayUtc(new(2026, 12, 2));
        var (read, backlog, checks) = (0, 0, 0);
        for (var day = 0; day < 7; day++)
        {
            var (sentToday, readingLeft, checkSent) = (0, dueEachDay + backlog, 0);
            for (var hour = 0; hour < 24; hour++)
            {
                var now = start.AddDays(day).AddHours(hour);
                var free = Math.Min(DailyPages.UsReachableAnHour, DailyPages.UsFree(sentToday, 0));
                // Reading takes the hour first, spread over the hours that are left of the day.
                var reading = Math.Min(free, Math.Min(readingLeft, (readingLeft + 23 - hour) / (24 - hour)));
                (readingLeft, sentToday, read) = (readingLeft - reading, sentToday + reading, read + reading);
                var share = DailyPages.UsCheckShare(dueEachDay + backlog, 0, sentToday, checkSent, now) - checkSent;
                var check = Math.Max(0, Math.Min(share, free - reading));
                (checkSent, sentToday) = (checkSent + check, sentToday + check);
                Assert.InRange(reading + check, 0, Math.Min(DailyPages.UsAnHour, DailyPages.UsReachableAnHour));
            }
            Assert.InRange(sentToday, 0, Math.Min(DailyPages.UsADay, DailyPages.UsReachableADay));
            (backlog, checks) = (readingLeft, checks + checkSent);
        }
        Assert.True(dueEachDay > DailyPages.UsReachableADay);
        Assert.True(backlog > 0);
        Assert.Equal(0, checks);
        Assert.Equal(DailyPages.UsReachableAnHour * 24 * 7, read);
    }

    // ---- with a database ----

    [Fact]
    public async Task A_US_row_makes_a_source_of_market_US_and_never_a_shop()
    {
        await using var h = await HarnessAsync();
        await using var db = h.Db();
        await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf("shop-a.com", "Shop A")], default);
        await db.SaveChangesAsync();
        var source = await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com");
        Assert.Equal((MarketCodes.Usa, UsShops.Reader, "https://shop-a.com", 20, 15m), (source.Market, source.Reader, source.BaseUrl, source.DailyPageLimit, source.MinSecondsBetweenRequests));
        Assert.False(await db.Shops.AnyAsync(s => s.OwnSourceCode == "shop-a.com" || s.Code == "shop-a.com"));
        // A second start changes nothing, and does not switch it off as a row that is gone.
        await DatabaseSeeder.EnsureAsync(db, h.Clock);
        Assert.True((await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com")).Enabled);
    }

    [Fact]
    public async Task The_research_shops_are_seeded_as_kept_shops_with_US_sources()
    {
        await using var h = await SiteHarness.CreateAsync(database);
        await using var db = h.Db();
        var shops = await db.UsShops.AsNoTracking().Where(s => s.FromList == "research").OrderBy(s => s.Host).ToListAsync();
        Assert.Equal(["focuscamera.com", "jeffreestarcosmetics.com", "www.fangamer.com", "www.juviasplace.com", "www.socialstatuspgh.com"], shops.Select(s => s.Host));
        Assert.All(shops, s => Assert.Equal((UsShopState.Ok, "US", "USD"), (s.State, s.Country, s.Currency)));
        var codes = shops.Select(s => s.SourceCode).ToList();
        Assert.Equal(5, await db.Sources.CountAsync(s => codes.Contains(s.Code) && s.Market == MarketCodes.Usa && s.Reader == UsShops.Reader));
        Assert.NotNull(ShopSites.Find("fangamer.com"));
    }

    [Fact]
    public async Task Reading_a_shop_keeps_dollars_in_us_items_and_us_prices()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => Json(SiteHarness.Fixture("us/products.json")));
        Assert.NotNull(await ReadOnceAsync(h));

        await using var db = h.Db();
        var items = await db.UsItems.AsNoTracking().OrderBy(i => i.ExternalId).ToListAsync();
        Assert.Equal(3, items.Count);
        var lego = items[0];
        Assert.Equal(("shop-a.com", 649.99m, (decimal?)699.99m, (int?)11340, "75367", AbroadCondition.New, "https://shop-a.com/products/lego-75367-venator"),
            (lego.SourceCode, lego.PriceUsd, lego.OldUsd, lego.Grams, lego.LegoSet, lego.Condition, lego.Url));
        Assert.Equal(AbroadCondition.Used, items[2].Condition);
        Assert.Equal(3, await db.UsPrices.CountAsync());
        var run = await db.CollectionRuns.AsNoTracking().SingleAsync(r => r.SourceCode == "shop-a.com");
        Assert.Equal((RunStatus.Ok, 1, 3, 3), (run.Status, run.PagesFetched, run.ItemsSeen, run.NewCount));
        var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "shop-a.com");
        Assert.Equal((1, h.Clock.Today()), (shop.NextPage, shop.RoundDoneOn!.Value));
    }

    [Fact]
    public async Task No_Georgian_table_changes_after_reading_1000_US_items()
    {
        await using var h = await HarnessAsync();
        await using (var db = h.Db())
        {
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 1), ShopData.Milk("2nabiji", 3), ShopData.Milk("2nabiji", 4, number: 2));
        }
        var before = await HashesAsync(h, GeorgianTables);
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(r => Json(Page(r) is var page && page <= 4 ? Products(Enumerable.Range((page - 1) * 250 + 1, 250).Select(i => Product(i, $"Phone case {i}", Variant(10 + i % 7))).ToArray()) : Products()));
        await ReadOnceAsync(h);

        Assert.Equal(before, await HashesAsync(h, GeorgianTables));
        await using var check = h.Db();
        Assert.Equal(1000, await check.UsItems.CountAsync());
        Assert.Equal(1000, await check.UsPrices.CountAsync());
    }

    [Fact]
    public async Task US_shops_are_read_by_their_own_switches_and_never_picked_as_Georgian_shops()
    {
        await using var h = await HarnessAsync(georgia: false);
        await AddShopAsync(h, "shop-a.com");
        Assert.Equal("shop-a.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));

        await SettingsAsync(h, georgia: true, usa: false, on: true);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await SettingsAsync(h, georgia: true, usa: true, on: false);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));

        await SettingsAsync(h, georgia: true, usa: true, on: true);
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Market == MarketCodes.Georgia && s.Reader != null).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true));
        var georgian = await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default));
        Assert.NotNull(georgian);
        Assert.NotEqual("shop-a.com", georgian);
        Assert.DoesNotContain("shop-a.com", (await h.UseAsync<IShopReader, IReadOnlyDictionary<string, ShopRound>>(r => r.RoundsAsync(default))).Keys);
        // The Georgian door never sends to a US shop.
        await Assert.ThrowsAsync<SourceOffException>(() => h.UseAsync<SiteClient, SiteAnswer>(c => c.SendAsync("shop-a.com", RunKind.Shop, () => SiteValues.GetAsReader("https://shop-a.com/"), default)));
        Assert.Empty(h.Sent);
    }

    [Fact]
    public async Task A_group_or_a_shop_switched_off_is_not_read()
    {
        await using var h = await HarnessAsync();
        var shop = await AddShopAsync(h, "shop-a.com", group: "cosmetics");
        await using (var db = h.Db())
        {
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { UsShops = row.Data.UsShops with { Groups = new Dictionary<string, UsGroupSetting> { ["cosmetics"] = new(false, 800) } } };
            await db.SaveChangesAsync();
        }
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await SettingsAsync(h, true, true, true);
        await using (var db = h.Db())
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(x => x.SetProperty(s => s.OffByOwner, true));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await Assert.ThrowsAsync<SourceOffException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", "/products.json", RunKind.Shop, default)));
        Assert.Empty(h.Sent);
    }

    [Fact]
    public async Task A_never_read_host_is_refused_before_any_request()
    {
        await using var h = await HarnessAsync();
        await using (var db = h.Db())
        {
            db.UsShops.Add(new UsShop { Host = "www.amazon.com", AddedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        h.Answer = Shopify(_ => Json(Products()));
        var e = await Assert.ThrowsAsync<SiteBlockedException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("www.amazon.com", "/meta.json", RunKind.Check, default)));
        Assert.Equal(UsShops.NeverReadText, e.Message);
        Assert.Empty(h.Sent);
        await using var check = h.Db();
        Assert.Equal(UsShopState.NeverRead, (await check.UsShops.SingleAsync(s => s.Host == "www.amazon.com")).State);
    }

    [Theory]
    [InlineData("430", UsShopState.Refused, "Refused: HTTP 430 (too many requests)")]
    [InlineData("403", UsShopState.Refused, "Refused: HTTP 403")]
    [InlineData("401", UsShopState.Refused, "Refused: HTTP 401")]
    [InlineData("password", UsShopState.PasswordPage, "Password page: the shop is closed")]
    [InlineData("password-form", UsShopState.PasswordPage, "Password page: the shop is closed")]
    [InlineData("login", UsShopState.Refused, "Refused: login page")]
    [InlineData("challenge", UsShopState.Refused, "Refused: challenge page")]
    public async Task A_refusal_stops_the_shop_for_good_and_shows_why(string answer, UsShopState state, string reason)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => answer switch
        {
            "password" => Redirect("/password"),
            "password-form" => new(HttpStatusCode.OK) { Content = new StringContent("<html><body><form method=\"post\" action=\"/password\"><input type=\"password\"></form></body></html>", Encoding.UTF8, "text/html") },
            "login" => Redirect("/account/login"),
            "challenge" => Challenge(),
            _ => new((HttpStatusCode)int.Parse(answer)) { Content = new StringContent("") },
        });
        await ReadOnceAsync(h);
        await using (var db = h.Db())
        {
            var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "shop-a.com");
            Assert.Equal((state, reason), (shop.State, shop.Reason));
            Assert.NotNull((await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com")).BlockedAt);
            Assert.Equal(RunStatus.Blocked, (await db.CollectionRuns.AsNoTracking().SingleAsync(r => r.SourceCode == "shop-a.com")).Status);
        }
        var sent = h.Sent.Count;
        for (var day = 0; day < 3; day++)
        {
            h.Clock.Advance(TimeSpan.FromDays(1));
            await SettingsAsync(h, true, true, true); // also when a 430 paused the lane, the shop stays stopped
            Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
            await Assert.ThrowsAsync<SiteBlockedException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", "/products.json", RunKind.Shop, default)));
        }
        Assert.Equal(sent, h.Sent.Count);
    }

    [Fact]
    public async Task A_429_makes_the_whole_lane_wait_and_three_shops_in_an_hour_pause_it_until_tomorrow()
    {
        await using var h = await HarnessAsync();
        foreach (var host in new[] { "shop-a.com", "shop-b.com", "shop-c.com", "shop-d.com" })
            await AddShopAsync(h, host);
        h.Answer = Shopify(r => r.Url.Contains("shop-d.com") ? Json(Products()) : Limited(120));

        await ReadOnceAsync(h); // a: 429
        var waited = h.Clock.GetUtcNow();
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        h.Clock.Advance(TimeSpan.FromMinutes(10));
        await ReadOnceAsync(h); // b: 429
        h.Clock.Advance(TimeSpan.FromMinutes(10));
        await ReadOnceAsync(h); // c: 429, the third shop within the hour
        await using (var db = h.Db())
        {
            var lane = (await db.Settings.AsNoTracking().SingleAsync()).UsLane;
            Assert.Equal(TbilisiTime.StartOfDayUtc(h.Clock.Today().AddDays(1)), lane.PausedUntil);
            Assert.Equal(3, await db.UsShops.CountAsync(s => s.State == UsShopState.Refused && s.Reason == "Refused: HTTP 429 (too many requests)"));
        }
        var sent = h.Sent.Count;
        h.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await Assert.ThrowsAsync<UsWaitsException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-d.com", "/products.json?limit=250&page=1", RunKind.Shop, default)));
        Assert.Equal(sent, h.Sent.Count);
        h.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal("shop-d.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        Assert.True(waited < h.Clock.GetUtcNow());
    }

    [Fact]
    public async Task The_hour_and_the_day_are_counted_over_all_US_shops_with_robots_txt_and_never_with_Georgian_requests()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => Json(Products(Product(1, "Lamp", Variant(10)))));
        await ReadOnceAsync(h);
        Assert.Equal((2, 2), await SentAsync(h)); // robots.txt and one page

        // An hour that has had 250: nothing more is sent this hour, robots.txt neither.
        h.Clock.Advance(TimeSpan.FromDays(7));
        var sent = h.Sent.Count;
        await using (var db = h.Db())
        {
            db.UsHours.Add(new UsHour { Hour = UsDoor.HourOf(h.Clock.GetUtcNow()), Requests = 250 });
            await db.SaveChangesAsync();
        }
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await Assert.ThrowsAsync<UsWaitsException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", "/robots.txt", RunKind.Robots, default)));
        Assert.Equal(sent, h.Sent.Count);

        // A day of 6,000, in earlier hours: nothing more today, also in a fresh hour.
        h.Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = h.Db())
        {
            var start = TbilisiTime.StartOfDayUtc(h.Clock.Today());
            await db.UsHours.Where(u => u.Hour >= start).ExecuteDeleteAsync();
            db.UsHours.AddRange(Enumerable.Range(0, 24).Select(i => new UsHour { Hour = start.AddHours(i), Requests = 0 }));
            await db.SaveChangesAsync();
            await db.UsHours.Where(u => u.Hour == start).ExecuteUpdateAsync(x => x.SetProperty(u => u.Requests, 6000));
        }
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await Assert.ThrowsAsync<UsWaitsException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", "/products.json", RunKind.Shop, default)));
        Assert.Equal(sent, h.Sent.Count);

        // A Georgian request is never counted.
        var before = await SentAsync(h);
        h.Answer = r => r.Url.Contains("nbg") ? SiteHarness.Ok(SiteHarness.Fixture("nbg.json")) : throw new InvalidOperationException(r.Url);
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == SourceCodes.Nbg).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true));
        await h.RefreshRatesAsync();
        Assert.True(h.Sent.Count > sent);
        Assert.Equal(before, await SentAsync(h));
    }

    [Fact]
    public async Task A_shop_gets_at_most_20_pages_a_day()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(r => Json(Products(Enumerable.Range((Page(r) - 1) * 250 + 1, 250).Select(i => Product(i, $"Lamp {i}", Variant(10))).ToArray())));
        await ReadOnceAsync(h);
        Assert.Equal(20, h.Sent.Count(r => r.Url.Contains("products.json")));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await Assert.ThrowsAsync<DailyLimitException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", "/products.json?limit=250&page=21", RunKind.Shop, default)));
        await using var db = h.Db();
        Assert.Equal(21, (await db.UsShops.AsNoTracking().SingleAsync()).NextPage);
        h.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal("shop-a.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Fact]
    public async Task US_requests_are_at_least_15_seconds_apart_over_all_shops_and_keep_the_crawl_delay_of_a_shop()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        await AddShopAsync(h, "shop-b.com");
        await AddShopAsync(h, "shop-c.com");
        h.Answer = r => r.Url.EndsWith("/robots.txt")
            ? Text(r.Url.Contains("shop-b.com") ? "User-agent: *\nCrawl-delay: 20\nAllow: /" : r.Url.Contains("shop-c.com") ? "User-agent: *\nCrawl-delay: 700\n" : Open)
            : Json(Products(Product(1, "Lamp", Variant(10))));
        await ReadOnceAsync(h);
        await ReadOnceAsync(h);
        await ReadOnceAsync(h);
        var times = h.Sent.Select(r => (r.Url, r.At)).ToList();
        for (var i = 1; i < times.Count; i++)
            Assert.True((times[i].At - times[i - 1].At).TotalSeconds >= 15, $"{times[i - 1].Url} then {times[i].Url}");
        var b = times.FindIndex(t => t.Url.StartsWith("https://shop-b.com/products.json"));
        Assert.True((times[b].At - times[b - 1].At).TotalSeconds >= 20);
        Assert.DoesNotContain(times, t => t.Url.StartsWith("https://shop-c.com/products.json"));
        await using var db = h.Db();
        Assert.Equal((UsShopState.RobotsForbids, "robots.txt asks for 700 seconds between two requests"),
            (await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "shop-c.com")) is var c ? (c.State, c.Reason) : default);
    }

    [Fact]
    public async Task Every_US_request_carries_our_honest_name_and_nothing_of_a_browser()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => Json(Products(Product(1, "Lamp", Variant(10)))));
        await ReadOnceAsync(h);
        Assert.Equal(2, h.Sent.Count);
        foreach (var request in h.Sent.Select(r => r.Message))
        {
            Assert.Equal(Ua, string.Join(' ', request.Headers.GetValues("User-Agent")));
            Assert.Equal("en", string.Join(' ', request.Headers.GetValues("Accept-Language")));
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.Null(request.Headers.Referrer);
            Assert.DoesNotContain(request.Headers, x => x.Key.StartsWith("sec-", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(Environment.UserName, request.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal("application/json", string.Join(' ', h.Sent[1].Message.Headers.GetValues("Accept")));
        // A Georgian request keeps its own name.
        using var georgian = SiteValues.GetAsReader("https://2nabiji.ge/");
        Assert.Equal(SiteValues.ReaderName, georgian.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData("User-agent: GeDealTracker\nDisallow: /products.json\n\nUser-agent: *\nAllow: /\n", false)]
    [InlineData("User-agent: *\nDisallow: /products.json\n", false)]
    [InlineData(Open, true)]
    [InlineData("", true)]
    public async Task robots_txt_for_our_name_decides_whether_products_json_is_asked(string robots, bool asked)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? (robots == "" ? new(HttpStatusCode.NotFound) { Content = new StringContent("") } : Text(robots)) : Json(Products());
        await ReadOnceAsync(h);
        Assert.Equal(asked, h.Sent.Exists(r => r.Url.Contains("products.json")));
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal(asked ? UsShopState.Ok : UsShopState.RobotsForbids, shop.State);
        if (!asked)
            Assert.Equal("robots.txt forbids it", shop.Reason);
    }

    [Fact]
    public async Task An_unchanged_price_writes_no_new_period_and_a_change_writes_one()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        var price = 10m;
        h.Answer = Shopify(_ => Json(Products(Product(1, "Lamp", Variant(price)))));
        await ReadOnceAsync(h);
        h.Clock.Advance(TimeSpan.FromDays(7));
        Assert.Equal("shop-a.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default))); // a round of 7 days
        await ReadOnceAsync(h);
        await using (var db = h.Db())
        {
            var period = await db.UsPrices.AsNoTracking().SingleAsync();
            Assert.Equal(h.Clock.Today(), period.LastDay);
        }
        price = 12;
        h.Clock.Advance(TimeSpan.FromDays(7));
        await ReadOnceAsync(h);
        await using var check = h.Db();
        Assert.Equal([10m, 12m], await check.UsPrices.AsNoTracking().OrderBy(p => p.Id).Select(p => p.PriceUsd).ToListAsync());
        Assert.Equal(12m, (await check.UsItems.AsNoTracking().SingleAsync()).PriceUsd);
    }

    [Fact]
    public async Task A_US_item_unseen_for_90_days_goes_with_its_prices_and_a_Georgian_one_stays()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        await using var db = h.Db();
        var today = h.Clock.Today();
        await ShopData.ReadAsync(db, SourceCodes.Nabiji, today.AddDays(-200), ShopData.Milk("2nabiji", 3));
        var old = new UsItem { SourceCode = "shop-a.com", ExternalId = "1", Url = "https://shop-a.com/products/a", Title = "A", KindCode = "other", PriceUsd = 5, SeenOn = today.AddDays(-91) };
        var kept = new UsItem { SourceCode = "shop-a.com", ExternalId = "2", Url = "https://shop-a.com/products/b", Title = "B", KindCode = "other", PriceUsd = 5, SeenOn = today.AddDays(-90) };
        db.UsItems.AddRange(old, kept);
        await db.SaveChangesAsync();
        db.UsPrices.Add(new UsPrice { UsItemId = old.Id, PriceUsd = 5, FirstDay = today.AddDays(-91), LastDay = today.AddDays(-91) });
        await db.SaveChangesAsync();

        Assert.Equal(1, await UsShopIngestor.DeleteOldAsync(db, today, default));
        Assert.Equal(["2"], await db.UsItems.Select(i => i.ExternalId).ToListAsync());
        Assert.Equal(0, await db.UsPrices.CountAsync());
        Assert.Equal(1, await db.ShopItems.CountAsync());
    }

    [Fact]
    public async Task A_round_goes_on_the_next_day_from_its_page_and_ends_with_a_page_of_fewer_than_250()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        int[] sizes = [250, 250, 100];
        h.Answer = Shopify(r => Json(Products(Enumerable.Range((Page(r) - 1) * 250 + 1, sizes[Page(r) - 1]).Select(i => Product(i, $"Lamp {i}", Variant(10))).ToArray())));
        // The hour allows robots.txt and page 1 only.
        await using (var db = h.Db())
        {
            db.UsHours.Add(new UsHour { Hour = UsDoor.HourOf(h.Clock.GetUtcNow()), Requests = DailyPages.UsAnHour - 2 });
            await db.SaveChangesAsync();
        }
        await ReadOnceAsync(h);
        UsShop shop;
        await using (var db = h.Db())
            shop = await db.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal((2, (DateOnly?)null, h.Clock.Today()), (shop.NextPage, shop.RoundDoneOn, shop.RoundStartedOn!.Value));

        h.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal("shop-a.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await ReadOnceAsync(h);
        await using var check = h.Db();
        shop = await check.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal((1, h.Clock.Today()), (shop.NextPage, shop.RoundDoneOn!.Value));
        Assert.Equal([1, 2, 3], h.Sent.Where(r => r.Url.Contains("products.json")).Select(Page));
        Assert.Equal(600, await check.UsItems.CountAsync());
        Assert.Equal(0, await check.ShopLists.CountAsync());
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Fact]
    public async Task A_page_2_that_repeats_page_1_means_only_the_first_250_can_be_read()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => Json(Products(Enumerable.Range(1, 250).Select(i => Product(i, $"Lamp {i}", Variant(10))).ToArray())));
        await ReadOnceAsync(h);
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal((true, 1, h.Clock.Today()), (shop.OnlyFirstPage, shop.NextPage, shop.RoundDoneOn!.Value));
        Assert.Equal(2, h.Sent.Count(r => r.Url.Contains("products.json")));
        Assert.Equal(250, await db.UsItems.CountAsync());
    }

    [Theory]
    [InlineData(404, null)]
    [InlineData(410, null)]
    public async Task A_shop_whose_products_json_is_gone_is_no_Shopify_shop_any_more(int status, string? location)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ =>
        {
            var answer = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("") };
            if (location is not null)
                answer.Headers.Location = new Uri(location);
            return answer;
        });
        await ReadOnceAsync(h);
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal(UsShopState.NotShopify, shop.State);
        Assert.StartsWith("Not a Shopify shop any more", shop.Reason);
        Assert.False((await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com")).Enabled);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Theory]
    [InlineData("https://www.shop-a.com/products.json?limit=250&page=1", "www.shop-a.com")]
    [InlineData("https://new-shop-a.com/products.json?limit=250&page=1", "new-shop-a.com")]
    public async Task A_shop_that_sends_us_to_another_host_has_moved_and_the_new_host_waits_for_the_check(string location, string to)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ =>
        {
            var answer = new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Content = new StringContent("") };
            answer.Headers.Location = new Uri(location);
            return answer;
        });
        await ReadOnceAsync(h);
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "shop-a.com");
        Assert.Equal((UsShopState.Moved, $"Moved to {to}"), (shop.State, shop.Reason));
        Assert.False((await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com")).Enabled);
        var next = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == to);
        Assert.Equal((UsShopState.Waiting, "electronics", (string?)null), (next.State, next.GroupCode, next.SourceCode));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Fact]
    public async Task An_empty_shop_ends_its_round_and_writes_nothing()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        h.Answer = Shopify(_ => Json(Products()));
        await ReadOnceAsync(h);
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync();
        Assert.Equal((1, h.Clock.Today()), (shop.NextPage, shop.RoundDoneOn!.Value));
        Assert.Equal(1, h.Sent.Count(r => r.Url.Contains("products.json")));
        Assert.Equal(0, await db.UsItems.CountAsync());
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Theory]
    [InlineData("robots.txt", 503)]
    [InlineData("robots.txt", 301)]
    [InlineData("robots.txt", 200)] // a web page in place of the rules
    [InlineData("products.json", 503)]
    public async Task A_shop_in_trouble_in_the_middle_of_its_round_is_asked_once_that_day(string where, int status)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        await using (var db = h.Db())
        {
            DateTimeOffset? at = h.Clock.GetUtcNow();
            DateOnly? started = h.Clock.Today();
            await db.UsShops.ExecuteUpdateAsync(s => s.SetProperty(x => x.NextPage, 2).SetProperty(x => x.LastReadAt, at).SetProperty(x => x.RoundStartedOn, started));
        }
        HttpResponseMessage Trouble()
        {
            var answer = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(status == 200 ? "<html><body>Hello</body></html>" : "", Encoding.UTF8, "text/html") };
            if (status == 301)
                answer.Headers.Location = new Uri("https://www.shop-a.com/robots.txt");
            return answer;
        }
        h.Answer = r => r.Url.Contains(where) ? Trouble() : r.Url.EndsWith("/robots.txt") ? Text(Open)
            : Json(Products(Enumerable.Range(1, 250).Select(i => Product(i, $"Lamp {i}", Variant(10))).ToArray()));
        for (var i = 0; i < 5; i++)
        {
            await ReadOnceAsync(h);
            h.Clock.Advance(TimeSpan.FromMinutes(1));
        }
        Assert.Equal(1, h.Sent.Count(r => r.Url.EndsWith("/robots.txt")));
        Assert.True(h.Sent.Count(r => r.Url.Contains("products.json")) <= 1);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await using (var db = h.Db())
            Assert.Equal((UsShopState.Ok, 2), await db.UsShops.AsNoTracking().SingleAsync() is var shop ? (shop.State, shop.NextPage) : default);
        h.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal("shop-a.com", await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
    }

    [Theory]
    [InlineData("CAD")]
    [InlineData("GBP")]
    [InlineData(null)]
    public async Task A_shop_not_in_dollars_is_never_read(string? currency)
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        await using (var db = h.Db())
            await db.UsShops.ExecuteUpdateAsync(s => s.SetProperty(x => x.Currency, currency));
        h.Answer = Shopify(_ => Json(Products(Product(1, "Lamp", Variant(10)))));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
        await h.UseAsync<IShopReader, int?>(r => r.ReadAsync("shop-a.com", new HashSet<long>(), default));
        Assert.Empty(h.Sent);
        await using var check = h.Db();
        Assert.Equal((0, 0), (await check.UsItems.CountAsync(), await check.UsPrices.CountAsync()));
    }

    [Fact]
    public async Task One_gate_for_all_US_requests_also_for_a_host_without_a_source()
    {
        await using var h = await HarnessAsync();
        await AddShopAsync(h, "shop-a.com");
        await AddShopAsync(h, "candidate.com", withSource: false);
        h.Answer = Shopify(_ => Json(Products()));
        await Task.WhenAll(
            Task.Run(async () => { for (var i = 1; i <= 3; i++) await h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("shop-a.com", $"/products.json?limit=250&page={i}", RunKind.Shop, default)); }),
            Task.Run(async () => { for (var i = 0; i < 3; i++) await h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("candidate.com", "/meta.json", RunKind.Check, default)); }));
        var times = h.Sent.OrderBy(r => r.At).Select(r => r.At).ToList();
        Assert.Equal(8, times.Count); // two robots.txt, six pages
        for (var i = 1; i < times.Count; i++)
            Assert.True((times[i] - times[i - 1]).TotalSeconds >= 6);
        // A host that is not in us_shops is refused; the rules hold for a candidate as for a kept shop.
        await Assert.ThrowsAsync<SourceOffException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("unknown-shop.com", "/meta.json", RunKind.Check, default)));
        h.Answer = Shopify(_ => new(HttpStatusCode.Forbidden) { Content = new StringContent("") });
        await Assert.ThrowsAsync<SiteBlockedException>(() => h.UseAsync<UsDoor, SiteAnswer>(d => d.SendAsync("candidate.com", "/products.json", RunKind.Check, default)));
        await using var db = h.Db();
        Assert.Equal(UsShopState.Refused, (await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "candidate.com")).State);
        Assert.Equal(9, await db.UsHours.SumAsync(u => u.Requests));
    }

    [Fact]
    public async Task A_pick_stays_fast_with_8000_US_shops()
    {
        await using var h = await HarnessAsync();
        await using (var db = h.Db())
        {
            // Made up: 8,000 kept shops, their rounds done on the 7 days before.
            for (var i = 1; i <= 8000; i++)
            {
                var host = $"made-up-{i}.com";
                db.Sources.Add(new Source { Code = host, Name = host, BaseUrl = "https://" + host, ConnectorLevel = 1, Reader = UsShops.Reader, Market = MarketCodes.Usa, DailyPageLimit = 20, MinSecondsBetweenRequests = 6 });
                db.UsShops.Add(new UsShop { Host = host, Name = host, State = UsShopState.Ok, GroupCode = "home", Currency = "USD", SourceCode = host, AddedAt = h.Clock.GetUtcNow(), RoundDoneOn = h.Clock.Today().AddDays(-7 + i % 7) });
            }
            await db.SaveChangesAsync();
            await db.Sources.Where(s => s.Market == MarketCodes.Georgia && s.Reader != null).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true));
        }
        var (georgian, us) = (new List<double>(), new List<double>());
        for (var i = 0; i < 5; i++)
        {
            var watch = Stopwatch.StartNew();
            var picked = await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default));
            georgian.Add(watch.Elapsed.TotalMilliseconds);
            Assert.False(picked?.StartsWith("made-up-") ?? false);
            watch.Restart();
            Assert.NotNull(await h.UseAsync<IShopReader, string?>(r => r.NextUsAsync(default)));
            us.Add(watch.Elapsed.TotalMilliseconds);
        }
        Assert.True(Median(georgian) < 200, $"Georgian pick {Median(georgian):0} ms");
        Assert.True(Median(us) < 200, $"US pick {Median(us):0} ms");
    }

    // ---- helpers ----

    private static readonly string[] GeorgianTables =
        ["shops", "shop_items", "shop_prices", "shop_products", "finds", "shop_lists", "item_disappearances", "list_rounds", "price_changes", "shop_stock"];

    private static double Median(List<double> values) => values.Order().ElementAt(values.Count / 2);

    private async Task<SiteHarness> HarnessAsync(bool georgia = true)
    {
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("truncate us_shops, us_hours restart identity");
        var h = await SiteHarness.CreateAsync(database);
        await using (var db = h.Db())
        {
            await db.Database.ExecuteSqlRawAsync("delete from us_shops; delete from sources where reader = 'shopify-us'; truncate us_hours");
        }
        await SettingsAsync(h, georgia, usa: true, on: true);
        return h;
    }

    private static async Task SettingsAsync(SiteHarness h, bool georgia, bool usa, bool on)
    {
        await using var db = h.Db();
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with
        {
            Markets = [.. new[] { georgia ? MarketCodes.Georgia : null, usa ? MarketCodes.Usa : null }.OfType<string>()],
            UsShops = row.Data.UsShops with { On = on, Groups = new Dictionary<string, UsGroupSetting>() },
        };
        row.UsLane = new UsLaneState();
        await db.SaveChangesAsync();
    }

    private static async Task<UsShop> AddShopAsync(SiteHarness h, string host, string? group = "electronics", bool withSource = true)
    {
        await using var db = h.Db();
        var shop = new UsShop
        {
            Host = host, Name = host, State = UsShopState.Ok, GroupCode = group, Country = "US", Currency = "USD", SourceCode = withSource ? UsShops.CodeOf(host) : null,
            AddedAt = h.Clock.GetUtcNow(),
        };
        db.UsShops.Add(shop);
        if (withSource)
            await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf(host, host)], default);
        await db.SaveChangesAsync();
        return shop;
    }

    private static Task<int?> ReadOnceAsync(SiteHarness h) => h.UseAsync<IShopReader, int?>(async r =>
        await r.NextUsAsync(default) is { } code ? await r.ReadAsync(code, new HashSet<long>(), default) : null);

    private static async Task<(int Today, int Hour)> SentAsync(SiteHarness h) => await h.UseAsync<UsDoor, (int, int)>(d => d.SentAsync(h.Clock.GetUtcNow(), default));

    private static async Task<SortedDictionary<string, string>> HashesAsync(SiteHarness h, string[] tables)
    {
        await using var db = h.Db();
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
            result[table] = await db.Database.SqlQueryRaw<string>($"select coalesce(md5(string_agg(md5(t::text), '' order by md5(t::text))), '') || ':' || count(*) as \"Value\" from \"{table}\" t").SingleAsync();
        return result;
    }

    private static Func<SentRequest, HttpResponseMessage> Shopify(Func<SentRequest, HttpResponseMessage> pages) => r => r.Url.EndsWith("/robots.txt") ? Text(Open) : pages(r);

    private static int Page(SentRequest r) => int.Parse(r.Url.Split("page=")[1]);

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpResponseMessage Text(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };

    private static HttpResponseMessage Redirect(string to)
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Found) { Content = new StringContent("") };
        answer.Headers.Location = new Uri(to, UriKind.Relative);
        return answer;
    }

    private static HttpResponseMessage Challenge()
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("<title>Just a moment...</title>") };
        answer.Headers.TryAddWithoutValidation("cf-mitigated", "challenge");
        return answer;
    }

    private static HttpResponseMessage Limited(int seconds)
    {
        var answer = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("") };
        answer.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        return answer;
    }

    private static string Products(params JsonObject[] products) => new JsonObject { ["products"] = new JsonArray([.. products]) }.ToJsonString();

    private static JsonObject Product(int id, string title, params JsonObject[] variants) => new()
    {
        ["id"] = id, ["title"] = title, ["handle"] = $"thing-{id}", ["body_html"] = "<p>Text.</p>", ["vendor"] = "Maker", ["product_type"] = "Lamps", ["tags"] = new JsonArray(),
        ["variants"] = new JsonArray([.. variants]),
    };

    private static JsonObject Variant(decimal price, int grams = 0, string? compareAt = null, bool available = true) => new()
    {
        ["id"] = 1, ["sku"] = "S-1", ["price"] = price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), ["grams"] = grams,
        ["compare_at_price"] = compareAt, ["available"] = available,
    };
}

internal static class ClockDays
{
    public static DateOnly Today(this TimeProvider clock) => TbilisiTime.DayOf(clock.GetUtcNow());
}
