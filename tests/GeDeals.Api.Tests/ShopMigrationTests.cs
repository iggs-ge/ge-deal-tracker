using GeDeals.Core.Dtos;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GeDeals.Api.Tests;

/// <summary>The upgrade to shops changes nothing that was there, and neither does the way back (docs/TECHNICAL_SHOPS.md, section 18).</summary>
public class ShopMigrationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Before = "20261203082144_SavedPagesTakeBack", Shops = "20261203212739_Shops", Version08 = "20261204134536_Version08",
        AllShops = "20261204204734_AllShops", Version09 = "20261205234402_Version09", Version09Brief = "20261206030254_Brief", Version010Sites = "20261206115645_Version010Sites", Version010Right = "20261206183000_Version010Right",
        Version010Now = "20261206214401_Version010Now", Version010Health = "20261207002153_Version010Health", Version010Same = "20261207021700_Version010Same",
        Version011Markets = "20261207095106_Version011Markets", Version011Offers = "20261207181056_Version011Offers", Version011Pairs = "20261207201825_Version011Pairs",
        Version011Barcode = "20261208080231_Version011Barcode", Version012Changes = "20261209022229_Version012Changes", Version013Fresh = "20261210080704_Version013Fresh", Version013Gone = "20261210092427_Version013Gone", Version013Marks = "20261210125705_Version013Marks", Version013MarkSeen = "20261210154539_Version013MarkSeen",
        Version013Money = "20261210193029_Version013Money", Version014UsShops = "20261211153848_Version014UsShops";

    [Fact]
    public async Task Every_old_row_is_the_same_after_the_upgrade_and_after_the_way_back()
    {
        await using (var db = database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Before); // without what the other test stored
            await db.GetService<IMigrator>().MigrateAsync();
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            var now = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
            var listing = new Listing
            {
                SourceCode = SourceCodes.MyMarket, ExternalId = "1", Url = "https://example.test/1", Title = "სავარძელი", Category = Categories.General, CategoryCode = "chairs",
                DealType = DealType.Sale, Status = ListingStatus.Active, FirstSeen = now, LastSeen = now, Price = 80, Currency = "GEL", PriceGel = 80,
            };
            db.AddRange(new ListingSnapshot { Listing = listing, SeenAt = now, Reason = SnapshotReason.First, Status = ListingStatus.Active, Price = 80, Currency = "GEL", PriceGel = 80 },
                new Flip { Listing = listing, Title = "Chair", Category = Categories.General },
                new Alert { Kind = AlertKind.Health, SourceCode = SourceCodes.SsGe, Code = "refused", Text = "ss.ge", CreatedAt = now },
                new CollectionRun { Kind = RunKind.Focus, SourceCode = SourceCodes.SsGe, StartedAt = now, Status = RunStatus.Ok },
                new SourceUsage { SourceCode = SourceCodes.SsGe, Day = new(2026, 12, 3), Kind = RunKind.Focus, Pages = 4 });
            (await db.Settings.SingleAsync()).Data = new() { MinComparables = 9 };
            // What only the new version can write.
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            var target = new ShopTarget { KindCode = "milk", Amount = 4 };
            db.AddRange(target, new Alert { Kind = AlertKind.ShopPrice, ShopTarget = target, ShopItem = await db.ShopItems.SingleAsync(), Text = "milk", CreatedAt = now },
                new Alert { Kind = AlertKind.Health, SourceCode = SourceCodes.Nabiji, Code = "failed", Text = "2nabiji.ge", CreatedAt = now },
                new CollectionRun { Kind = RunKind.Shop, SourceCode = SourceCodes.Nabiji, StartedAt = now, Status = RunStatus.Ok },
                new SourceUsage { SourceCode = SourceCodes.Nabiji, Day = new(2026, 12, 4), Kind = RunKind.Shop, Pages = 4 });
            await db.SaveChangesAsync();
        }

        await MigrateAsync(Before);
        var old = await HashesAsync(null);
        Assert.True(old.Count > 25 && !old.Keys.Any(t => t.StartsWith("shop", StringComparison.Ordinal)), string.Join(' ', old.Keys));
        Assert.Equal((15, 1, 1, 1), (old["sources"].Rows, old["alerts"].Rows, old["collection_runs"].Rows, old["source_usage"].Rows)); // of second-hand and the 2 abroad of 0.11, nothing of shops

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.Equal(1, await db.Sources.Select(s => s.ReadEveryDays).Distinct().SingleAsync());
            Assert.Equal((9, ShopSettings.DefaultGoodPricePct, ShopSettings.AllBlocks.Length), (await db.Settings.SingleAsync()) is var s ? (s.Data.MinComparables, s.Shops.GoodPricePct, s.Shops.Blocks.Length) : default);
            Assert.Equal((0, 0), (await db.Shops.CountAsync(), await db.ShopItems.CountAsync()));
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        }
        await MigrateAsync(Before);
        Assert.Equal(old, await HashesAsync(null));
    }

    /// <summary>Version 0.8 (docs/PLAN_0.8.md, section 10): with prices of shops, a target, its message and purchases.</summary>
    [Fact]
    public async Task Version_0_8_changes_no_row_of_shops_and_no_purchase()
    {
        await MigrateAsync(Before); // without what the other test stored
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3), ShopData.Milk("2nabiji", 5, 6, number: 2));
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 5), ShopData.Milk("2nabiji", 2.5m));
            var target = new ShopTarget { KindCode = "milk", Amount = 4 };
            db.AddRange(target, new Alert { Kind = AlertKind.ShopPrice, ShopTarget = target, ShopItem = await db.ShopItems.OrderBy(i => i.Id).FirstAsync(), Text = "milk" },
                new ShopListState { SourceCode = SourceCodes.Nabiji, Key = "a", KindCode = "milk" }, new Flip { Title = "Chair", Category = Categories.General, BuyPriceGel = 10, SellPriceGel = 20, SoldAt = new(2026, 12, 4) });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Shops);
        var old = await HashesAsync(null);
        Assert.Equal((2, 3, 1, true), (old["shop_items"].Rows, old["shop_prices"].Rows, old["shop_targets"].Rows, old["flips"].Rows > 0));
        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            var flip = await db.Flips.OrderByDescending(f => f.Id).FirstAsync();
            Assert.Equal((1, 0, false, null, 0m), (flip.Pieces, flip.Sales.Count, flip.Planned, flip.ShopProductId, flip.SellingFeePct));
            Assert.False((await db.Settings.SingleAsync()).ShopsRepaired); // the start of the app does it
        }
        await MigrateAsync(Shops);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>All shops (docs/PLAN_MARKET.md, section 10). The way back takes the new sites and their goods away and nothing else.</summary>
    [Fact]
    public async Task All_shops_change_no_old_row_and_the_phones_of_breezy_are_used()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            await ShopData.ReadAsync(db, SourceCodes.Breezy, new(2026, 12, 4), new ShopDraft("i13", "iPhone 13 128GB", 1000) { ShopCode = "breezy", Condition = ShopCondition.Used });
        }
        await MigrateAsync(Version08);
        var old = await HashesAsync(null);
        Assert.Equal((25, 2, 2), (old["sources"].Rows, old["shop_items"].Rows, old["shop_prices"].Rows)); // with the 2 abroad of 0.11

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.Equal([("2nabiji", ShopCondition.New, ShopCondition.New), ("breezy", ShopCondition.Used, ShopCondition.Used)],
                (await db.ShopItems.Include(i => i.Product).OrderBy(i => i.ReadOn).ToListAsync()).Select(i => (i.ReadOn, i.Condition, i.Product!.Condition)));
            Assert.Equal([ShopCondition.New, ShopCondition.Used], await db.ShopPrices.OrderBy(p => p.Item!.ReadOn).Select(p => p.Condition).ToListAsync());
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>("select count(*)::int as \"Value\" from analytics.shop_products").SingleAsync());
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            // A new shop with a thing of its own, and one with a thing that the customer tracks.
            await ShopData.ReadAsync(db, "kubiki.ge", new(2026, 12, 5), new ShopDraft("1", "LEGO 60400", 50) { ShopCode = "kubiki.ge", StockCount = 3 }, ShopData.Milk("kubiki.ge", 2));
            db.Add(new Alert { Kind = AlertKind.Health, SourceCode = "kubiki.ge", Code = "failed", Text = "kubiki.ge" });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version08);
        // The seeder has given Zoommer its site, and the way back takes it away again.
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
    }

    /// <summary>Version 0.9 (docs/PLAN_0.9.md, section 6.5, case 6): old messages tell of no purchase, and the way back takes only that column away.</summary>
    [Fact]
    public async Task Version_0_9_adds_the_purchase_of_a_message_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            db.AddRange(new Flip { Title = "Chair", Category = Categories.General, BuyPriceGel = 10 },
                new Alert { Kind = AlertKind.ShopPrice, ShopItem = await db.ShopItems.SingleAsync(), Text = "milk" }, new Alert { Kind = AlertKind.Health, Code = "failed", Text = "2nabiji.ge" });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(AllShops);
        var old = await HashesAsync(null);
        Assert.True(old["alerts"].Rows >= 2);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.All(await db.Alerts.ToListAsync(), a => Assert.Null(a.FlipId));
            var flip = await db.Flips.OrderByDescending(f => f.Id).FirstAsync();
            db.Add(new Alert { Kind = AlertKind.ShopPrice, Code = "sellBy", Flip = flip, Text = "Chair" });
            await db.SaveChangesAsync();
            await db.Flips.Where(f => f.Id == flip.Id).ExecuteDeleteAsync();
            Assert.Equal((old["alerts"].Rows + 1, 0), ((long)await db.Alerts.CountAsync(), await db.Alerts.CountAsync(a => a.FlipId != null)));
            await db.Alerts.Where(a => a.Code == "sellBy").ExecuteDeleteAsync();
        }
        // The way back: the old messages are as they were. Only the deleted purchase is gone.
        await MigrateAsync(AllShops);
        var back = await HashesAsync(null);
        Assert.Equal(old.Keys, back.Keys);
        Assert.Equal(old["alerts"], back["alerts"]);
        Assert.Equal(old["flips"].Rows - 1, back["flips"].Rows);
        await MigrateAsync(null);
    }

    /// <summary>The money brief (docs/PLAN_0.9.md, section 9): one new table, and the way back takes only that away.</summary>
    [Fact]
    public async Task The_brief_adds_its_table_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            await db.Briefs.ExecuteDeleteAsync();
        }
        await MigrateAsync(Version09);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("briefs", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            db.Add(new Brief { Day = new(2026, 12, 18), Period = BriefPeriod.Day, MadeAt = DateTimeOffset.UtcNow, Content = System.Text.Json.JsonSerializer.SerializeToElement(new { }) });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version09);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>Broken sites back (docs/PLAN_0.10.md, section 10): four columns that may be empty, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_sites_of_0_10_add_four_columns_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            db.Add(new ShopListState { SourceCode = SourceCodes.Nabiji, Key = "test-list", NextPage = 2, RoundDoneOn = new(2026, 12, 4) });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version09Brief);
        var old = await HashesAsync(null);
        Assert.True(old["shop_lists"].Rows >= 1);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.All(await db.ShopLists.ToListAsync(), l => Assert.Equal((null, null, null), (l.MovedTo, l.MovedAt, l.ClosedOn)));
            Assert.All(await db.Sources.ToListAsync(), s => Assert.Null(s.NoRobotsAnswer));
            await db.ShopLists.ExecuteUpdateAsync(s => s.SetProperty(l => l.MovedTo, "https://other.ge/x").SetProperty(l => l.ClosedOn, new DateOnly(2026, 12, 7)));
            await db.Sources.Where(s => s.Code == SourceCodes.Nabiji).ExecuteUpdateAsync(s => s.SetProperty(x => x.NoRobotsAnswer, NoRobotsAnswer.Yes));
        }
        await MigrateAsync(Version09Brief);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>Wrong data put right (docs/PLAN_0.10.md, section 10): one flag that the start sets, and the way back takes only it away.</summary>
    [Fact]
    public async Task The_repair_of_0_10_adds_one_flag_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version010Sites);
        var old = await HashesAsync(null);
        Assert.True(old["settings"].Rows == 1);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.False((await db.Settings.SingleAsync()).Repaired010); // the start of the app does it
            await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.Repaired010, true));
        }
        await MigrateAsync(Version010Sites);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The product before its accessories (docs/PLAN_0.10.md, section 10): two columns with two indexes, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_kinds_of_0_10_add_two_columns_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version010Right);
        var old = await HashesAsync(null);
        Assert.True(old["shop_items"].Rows >= 1);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.All(await db.ShopItems.ToListAsync(), i => Assert.Null(i.OverruledKind));
            Assert.All(await db.Finds.ToListAsync(), f => Assert.False(f.CheapForKind));
            await db.ShopItems.ExecuteUpdateAsync(s => s.SetProperty(i => i.OverruledKind, "laptops"));
            await db.Finds.ExecuteUpdateAsync(s => s.SetProperty(f => f.CheapForKind, true));
        }
        await MigrateAsync(Version010Right);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>Data health (docs/PLAN_0.10.md, section 10): two new tables, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_health_of_0_10_adds_two_tables_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version010Now);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("source_days", old.Keys);
        Assert.DoesNotContain("backup_checks", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            db.AddRange(new SourceDay { SourceCode = SourceCodes.Nabiji, Day = new(2026, 12, 7), At = DateTimeOffset.UtcNow, Goods = 1, AllGoods = 1 },
                new BackupCheck { Kind = BackupCheckKind.Restore, At = DateTimeOffset.UtcNow, File = "ge_deals-2026-12-07.dump", Ok = true, Counts = new() { ["shop_prices"] = 1 } });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version010Now);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The same product in several shops (docs/PLAN_0.10.md, section 9.4): a column and a table, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_same_product_of_0_10_adds_a_column_and_a_table_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3), ShopData.Milk("2nabiji", 4, number: 2));
        }
        await MigrateAsync(Version010Health);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("shop_not_same", old.Keys);
        Assert.DoesNotContain("device_key", old["shop_products"].Columns);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            var ids = await db.ShopProducts.OrderBy(p => p.Id).Select(p => p.Id).ToListAsync();
            db.Add(new ShopNotSame { ProductA = ids[0], ProductB = ids[1], SaidAt = DateTimeOffset.UtcNow });
            await db.ShopProducts.ExecuteUpdateAsync(s => s.SetProperty(p => p.DeviceKey, "apple|phones|15|memory=128"));
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version010Health);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The markets of 0.11 (docs/PLAN_0.11.md, section 4.4): three columns of sources and a table, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_markets_of_0_11_add_three_columns_and_a_table_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version010Same);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("abroad_searches", old.Keys);
        Assert.DoesNotContain("market", old["sources"].Columns);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            // Every source that was there is of Georgia.
            Assert.All(await db.Sources.ToListAsync(), s => Assert.Equal(MarketCodes.Georgia, s.Market));
            db.Add(new AbroadSearch { Market = MarketCodes.Usa, ProductId = await db.ShopProducts.Select(p => p.Id).FirstAsync(), MadeBy = SearchMadeBy.Product, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version010Same);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The offers abroad of 0.11 (docs/PLAN_0.11.md, section 10): one new table, and the way back takes only it away.</summary>
    [Fact]
    public async Task The_offers_of_0_11_add_one_table_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            db.Add(new AbroadSearch { Market = MarketCodes.Usa, Words = "lego", MadeBy = SearchMadeBy.Words, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version011Markets);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("abroad_offers", old.Keys);
        Assert.Contains("abroad_searches", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            var now = DateTimeOffset.UtcNow;
            db.Add(new AbroadOffer
            {
                SourceCode = "bestbuy", ExternalId = "6500001", Market = MarketCodes.Usa, Title = "LEGO 43240", Price = 47.99m, Currency = "USD", Url = "https://api.bestbuy.com/click/-/6500001/pdp",
                UsKey = "gtin:0673419372345", SearchId = await db.AbroadSearches.Select(s => s.Id).FirstAsync(), ReadAt = now, ShowUntil = now.AddHours(24), DeleteAt = now.AddHours(48),
            });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version011Markets);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The answers of "Same in the USA?" (docs/PLAN_0.11.md, section 10): one new table, and the way back takes only it away.</summary>
    [Fact]
    public async Task The_pairs_of_0_11_add_one_table_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        long product;
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            product = await db.ShopProducts.Select(p => p.Id).FirstAsync();
            db.Add(new AbroadSearch { Market = MarketCodes.Usa, ProductId = product, MadeBy = SearchMadeBy.Product, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version011Offers);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("market_pairs", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            db.Add(new MarketPair { ProductId = product, UsKey = "gtin:0194253401234", Answer = PairAnswer.Same, SaidAt = DateTimeOffset.UtcNow, Reason = nameof(PairReason.Gtin) });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version011Offers);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>Data health of the sources abroad (docs/PLAN_0.11.md, section 9): two columns of sources, and the way back takes only them away.</summary>
    [Fact]
    public async Task The_health_of_0_11_adds_two_columns_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version011Pairs);
        var old = await HashesAsync(null);
        Assert.DoesNotContain("offers_deleted", old["sources"].Columns);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            Assert.All(await db.Sources.ToListAsync(), s => Assert.Equal((0, (DateOnly?)null), (s.OffersDeleted, s.OffersDeletedOn)));
            await db.Sources.Where(s => s.Code == "ebay-us").ExecuteUpdateAsync(x => x.SetProperty(s => s.OffersDeleted, 7).SetProperty(s => s.OffersDeletedOn, new DateOnly(2026, 12, 8)));
        }
        await MigrateAsync(Version011Pairs);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }


    /// <summary>
    /// The market of 0.12 (docs/PLAN_0.12.md, section 13): two tables of its own, no index on an old table, keys that cascade, and the way back takes
    /// only them away.
    /// </summary>
    [Fact]
    public async Task The_market_of_0_12_adds_two_tables_with_cascading_keys_and_nothing_else()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 5), ShopData.Milk("2nabiji", 2.5m));
        }
        await MigrateAsync(Version011Barcode);
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();
        Assert.DoesNotContain("price_changes", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        // The tables of later versions (0.13: item_disappearances, list_rounds, idea_marks, idea_outcomes) have their own test.
        Assert.Equal(indexes, (await IndexesAsync()).Where(i => !new[] { "price_changes", "kind_index_weeks", "item_disappearances", "list_rounds", "idea_marks", "idea_outcomes", "money_entries", "receipts" }.Any(t => i.StartsWith(t + ".", StringComparison.Ordinal))));
        await using (var db = database.NewContext())
        {
            var cascades = await db.Database.SqlQueryRaw<string>("""
                select confdeltype::text as "Value" from pg_constraint where conrelid = 'price_changes'::regclass and contype = 'f'
                """).ToListAsync();
            Assert.Equal(["c", "c", "c"], cascades);
            Assert.Equal(1, (await PriceChanges.FindAsync(db, null, DateTimeOffset.UtcNow, default)).Added);
            db.Add(new KindIndexWeek { KindCode = "milk", Week = new(2026, 12, 7), IndexValue = 100, WrittenAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await MigrateAsync(Version011Barcode);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>Every index of the database, by its table.</summary>
    private async Task<List<string>> IndexesAsync()
    {
        await using var db = database.NewContext();
        // The tables of US shops (0.14) are left out: older tests compare what was there before them.
        return await db.Database.SqlQueryRaw<string>("""select tablename || '.' || indexname as "Value" from pg_indexes where schemaname = 'public' and tablename not like 'us\_%' order by 1""").ToListAsync();
    }

    /// <summary>
    /// Freshness of 0.13 (docs/research/reading-check-2026-12-08.md): one column of source_days, told for old rows only where it is sure, and no old value
    /// changes. A site whose goods were all first read at most 7 days before the row had them all seen in 7 days; abroad it is the offers that may be shown.
    /// </summary>
    [Fact]
    public async Task Freshness_of_0_13_adds_one_column_and_tells_old_rows_only_where_it_is_sure()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version012Changes);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("""
                update sources set market = 'US' where code = 'bestbuy'; -- a way back below 0.11 leaves it in GE
                insert into source_days (source_code, day, at, goods, all_goods, seen_2d, unknown_stock, not_recognised, failed_runs, pages) values
                ('2nabiji', '2026-12-07', '2026-12-07 02:00+00', 10, 10, 4, 0, 0, 0, 0),
                ('2nabiji', '2026-12-20', '2026-12-20 02:00+00', 10, 10, 2, 0, 0, 0, 0),
                ('bestbuy', '2026-12-07', '2026-12-07 02:00+00', 3, 3, 2, 0, 0, 0, 0),
                ('ssge', '2026-12-07', '2026-12-07 02:00+00', 0, 0, 0, 0, 0, 0, 0)
                """);
        var old = await HashesAsync(null);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            var rows = await db.SourceDays.AsNoTracking().ToDictionaryAsync(d => $"{d.SourceCode} {d.Day:MM-dd}", d => d.Seen7d);
            Assert.Equal((10, null, 2, null), (rows["2nabiji 12-07"], rows["2nabiji 12-20"], rows["bestbuy 12-07"], rows["ssge 12-07"]));
        }
        await MigrateAsync(Version012Changes);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>
    /// Goods that disappear (docs/PLAN_0.13.md, section 5.5): two new tables with cascading keys; the backfill writes only them: the last round of each
    /// list, and one case for each item gone at the upgrade.
    /// </summary>
    [Fact]
    public async Task Goods_that_disappear_add_two_tables_and_backfill_only_them()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3), ShopData.Milk("2nabiji", 5, number: 2));
        }
        await MigrateAsync(Version013Fresh);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("""
                insert into shop_lists (source_code, key, next_page, round_done_on, left_out, cut, round_cards) values ('2nabiji', 'test-list', 1, '2026-12-06', 0, false, 0);
                update shop_items set gone_on = '2026-12-06' where external_id = '2nabiji-milk-1';
                """);
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();
        Assert.DoesNotContain("item_disappearances", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        Assert.Equal(indexes, (await IndexesAsync()).Where(i => !new[] { "item_disappearances", "list_rounds", "idea_marks", "idea_outcomes", "money_entries", "receipts" }.Any(t => i.StartsWith(t + ".", StringComparison.Ordinal))));
        await using (var db = database.NewContext())
        {
            var gone = await db.ItemDisappearances.AsNoTracking().SingleAsync();
            Assert.Equal((true, new DateOnly(2026, 12, 6), (DateOnly?)new DateOnly(2026, 12, 6)), (gone.Backfilled, gone.GoneOn, gone.RoundOn));
            var round = await db.ListRounds.AsNoTracking().SingleAsync();
            Assert.Equal((1, 1), (round.LiveItems, round.GoneItems));
        }
        await MigrateAsync(Version013Fresh);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>
    /// How ideas turned out (docs/PLAN_0.13.md, section 6.5): two new tables and nothing else. A deleted item, product or purchase leaves its mark with an
    /// empty key (judged unknown); an outcome goes with its mark.
    /// </summary>
    [Fact]
    public async Task Ideas_written_down_add_two_tables_and_keep_their_marks_when_a_thing_is_deleted()
    {
        await MigrateAsync(Before);
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await ShopData.ReadAsync(db, SourceCodes.Nabiji, new(2026, 12, 4), ShopData.Milk("2nabiji", 3));
        }
        await MigrateAsync(Version013Gone);
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();
        Assert.DoesNotContain("idea_marks", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        Assert.Equal(indexes, (await IndexesAsync()).Where(i => !new[] { "idea_marks", "idea_outcomes", "money_entries", "receipts" }.Any(t => i.StartsWith(t + ".", StringComparison.Ordinal))));
        await MigrateAsync(Version013Gone);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            var item = await db.ShopItems.SingleAsync();
            var flip = new Flip { Title = "Milk", Category = "general", BuyPriceGel = 3, BoughtAt = new(2026, 12, 4), CreatedAt = DateTimeOffset.UtcNow };
            db.Flips.Add(flip);
            await db.SaveChangesAsync();
            var (day, at) = (new DateOnly(2026, 12, 12), DateTimeOffset.UtcNow);
            db.IdeaMarks.AddRange(
                new IdeaMark { Kind = IdeaKinds.Good, Day = day, ItemId = item.Id, ProductId = item.ProductId, Price = 3, Reference = 4, WrittenAt = at },
                new IdeaMark { Kind = IdeaKinds.Hold, Day = day, FlipId = flip.Id, ProductId = item.ProductId, Price = 3, Reference = 3, Reason = HoldAdvice.Hold, WrittenAt = at });
            await db.SaveChangesAsync();
            var mark = await db.IdeaMarks.FirstAsync(m => m.Kind == IdeaKinds.Good);
            db.IdeaOutcomes.Add(new IdeaOutcome { MarkId = mark.Id, AfterDays = 7, JudgedOn = day.AddDays(7), Result = IdeaResults.Held, WrittenAt = at });
            await db.SaveChangesAsync();
            // The same kind, day and thing once only: kept by the code that adds marks, not by a unique index (a delete sets the keys of several marks to null alike).
            Assert.Equal(0, await GeDeals.Valuation.Shops.IdeaMarkService.AddAsync(db, [new IdeaMark { Kind = IdeaKinds.Hold, Day = day, FlipId = flip.Id, ProductId = item.ProductId, WrittenAt = at }], default));
        }
        await using (var db = database.NewContext())
        {
            await db.Database.ExecuteSqlRawAsync("delete from flips; delete from shop_prices; delete from shop_items; delete from shop_products");
            var marks = await db.IdeaMarks.AsNoTracking().OrderBy(m => m.Kind).ToListAsync();
            Assert.Equal([(IdeaKinds.Good, null, null, null), (IdeaKinds.Hold, null, null, null)], marks.Select(m => (m.Kind, m.ItemId, m.ProductId, m.FlipId)));
            Assert.Equal(1, await db.IdeaOutcomes.CountAsync());
            await db.Database.ExecuteSqlRawAsync("delete from idea_marks");
            Assert.Equal(0, await db.IdeaOutcomes.CountAsync());
        }
        await MigrateAsync(Version013Gone);
        Assert.DoesNotContain("idea_marks", (await HashesAsync(null)).Keys);
        await MigrateAsync(null);
    }

    /// <summary>The age of the price an idea was compared to (docs/PLAN_0.13.md, section 6.1): one column of idea_marks, empty for old marks, and no old value changes.</summary>
    [Fact]
    public async Task The_seen_day_of_the_compared_to_price_adds_one_column()
    {
        await MigrateAsync(Before);
        await MigrateAsync(Version013Marks);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("insert into idea_marks (day, kind, price, reference, written_at) values ('2026-12-12', 'usa', 100, 150, now())");
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        Assert.Equal(indexes, (await IndexesAsync()).Where(i => !i.StartsWith("money_entries.", StringComparison.Ordinal) && !i.StartsWith("receipts.", StringComparison.Ordinal)));
        await using (var db = database.NewContext())
            Assert.Null((await db.IdeaMarks.AsNoTracking().SingleAsync()).ReferenceSeenAt);
        await MigrateAsync(Version013Marks);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>
    /// The books (docs/PLAN_0.13.md, section 8.5): two new tables and one nullable column of flips, and no old value changes. A purchase or cost with a receipt
    /// cannot be deleted before it (restrict), and a receipt belongs to exactly one of the two.
    /// </summary>
    [Fact]
    public async Task The_books_add_two_tables_and_one_empty_column()
    {
        await MigrateAsync(Before);
        await MigrateAsync(Version013MarkSeen);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("""
                insert into flips (title, category, buy_price_gel, bought_at, actual_costs, sales, created_at, selling_fee_pct, planned)
                values ('Drill', 'general', 400, '2027-01-05', '[{{"name":"Transport","amountGel":20}}]', '[]', now(), 5, false)
                """);
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();
        Assert.DoesNotContain("receipts", old.Keys);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        Assert.Equal(indexes, (await IndexesAsync()).Where(i => !i.StartsWith("money_entries.", StringComparison.Ordinal) && !i.StartsWith("receipts.", StringComparison.Ordinal)));
        await using (var db = database.NewContext())
        {
            var flip = await db.Flips.SingleAsync();
            Assert.Null(flip.SellFacts);
            var entry = new MoneyEntry { Day = new(2027, 2, 3), Kind = MoneyKinds.Transport, AmountGel = 15, CreatedAt = DateTimeOffset.UtcNow };
            db.MoneyEntries.Add(entry);
            await db.SaveChangesAsync();
            db.Receipts.Add(new Receipt { FlipId = flip.Id, FileName = "a.pdf", ContentType = "application/pdf", SizeBytes = 4, Sha256 = new string('a', 64), StoredName = "2027/a.pdf", AddedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("delete from flips"));
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync(
                $"insert into receipts (flip_id, entry_id, file_name, content_type, size_bytes, sha256, stored_name, added_at) values ({flip.Id}, {entry.Id}, 'b', 'image/png', 1, '{new string('b', 64)}', 'b', now())"));
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("insert into money_entries (day, kind, amount_gel, created_at) values ('2027-01-01', 'ads', 0, now())"));
            await db.Database.ExecuteSqlRawAsync("delete from receipts; delete from money_entries");
        }
        await MigrateAsync(Version013MarkSeen);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>
    /// US shops (docs/PLAN_0.14.md, section 5.6, test 3): four new tables, one column of settings and the trigram extension; no old value changes. The way back
    /// takes away the US sources and what is theirs, and nothing of a Georgian shop.
    /// </summary>
    [Fact]
    public async Task US_shops_add_four_tables_and_one_column_and_the_way_back_leaves_Georgia_as_it_was()
    {
        await MigrateAsync(Before);
        await MigrateAsync(Version013Money);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("insert into idea_marks (day, kind, price, reference, written_at) values ('2026-12-12', 'usa', 100, 150, now())");
        var old = await HashesAsync(null);
        var indexes = await IndexesAsync();
        Assert.DoesNotContain("us_shops", old.Keys);
        Assert.True(old["sources"].Rows > 10);

        await MigrateAsync(null);
        await using (var db = database.NewContext())
        {
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("select count(*)::int as \"Value\" from pg_extension where extname = 'pg_trgm'").SingleAsync());
            Assert.Equal("{}", await db.Database.SqlQueryRaw<string>("select us_lane::text as \"Value\" from settings").SingleAsync());
            // A US shop as the seeder makes it: a row of sources (left out of the hashes) and its row of us_shops.
            const string source = "fangamer.com";
            await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf("www.fangamer.com", "Fangamer")], default);
            db.UsShops.Add(new UsShop { Host = "www.fangamer.com", State = UsShopState.Ok, SourceCode = source, AddedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            var item = new UsItem { SourceCode = source, ExternalId = "1", Url = "https://example.com/products/a", Title = "LEGO 75367", KindCode = "other", PriceUsd = 5, SeenOn = new(2026, 12, 11) };
            db.UsItems.Add(item);
            db.CollectionRuns.Add(new CollectionRun { Kind = RunKind.Shop, SourceCode = source, StartedAt = DateTimeOffset.UtcNow, Status = RunStatus.Ok });
            await db.SaveChangesAsync();
            db.UsPrices.Add(new UsPrice { UsItemId = item.Id, PriceUsd = 5, FirstDay = new(2026, 12, 11), LastDay = new(2026, 12, 11) });
            await db.SaveChangesAsync();
        }
        var after = await HashesAsync(old);
        Assert.Equal(old.Where(t => t.Key is not ("sources" or "collection_runs")), after.Where(t => t.Key is not ("sources" or "collection_runs")));
        Assert.Equal(indexes, await IndexesAsync());
        await using (var db = database.NewContext())
            Assert.Equal(16, await db.Database.SqlQueryRaw<int>("""select count(*)::int as "Value" from pg_indexes where schemaname = 'public' and tablename like 'us\_%'""").SingleAsync() - 1); // the index of the check order is Version014UsList's

        await MigrateAsync(Version013Money);
        Assert.Equal(old, await HashesAsync(null));
        await MigrateAsync(null);
    }

    /// <summary>The list of US shops (docs/PLAN_0.14.md, section 8): three columns with their defaults and one index; no old value changes, and the way back is clean.</summary>
    [Fact]
    public async Task The_US_list_adds_three_columns_and_one_index_and_changes_no_old_value()
    {
        await MigrateAsync(Before);
        await MigrateAsync(Version014UsShops);
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("""
                insert into us_shops (host, state, sells_used, off_by_owner, added_at, next_page, only_first_page, rank, from_list) values ('a-shop.com', 'Waiting', false, false, now(), 1, false, 7, 'hosts.csv');
                insert into us_hours (hour, requests, bytes) values ('2026-12-11 10:00+00', 12, 3400);
                """);
        var old = await HashesAsync(null);

        await MigrateAsync(null);
        Assert.Equal(old, await HashesAsync(old));
        await using (var db = database.NewContext())
        {
            var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "a-shop.com");
            Assert.Equal((false, 0, 7), (shop.DnsCheck, shop.CheckTries, shop.Rank!.Value));
            Assert.Equal(0, (await db.UsHours.AsNoTracking().SingleAsync()).Checks);
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""select count(*)::int as "Value" from pg_indexes where indexname = 'ix_us_shops_state_rank'""").SingleAsync());
        }

        await MigrateAsync(Version014UsShops);
        Assert.Equal(old, await HashesAsync(null));
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("truncate us_shops, us_hours restart identity cascade");
        await MigrateAsync(null);
    }

    private async Task MigrateAsync(string? to)
    {
        await using var db = database.NewContext();
        await db.GetService<IMigrator>().MigrateAsync(to);
    }

    private sealed record Content(string Columns, long Rows, string Hash);
    private sealed record Table(string Name, string Columns);
    private sealed record Sum(long Rows, string Hash);

    /// <summary>Of every table, in its old columns.</summary>
    private async Task<SortedDictionary<string, Content>> HashesAsync(SortedDictionary<string, Content>? like)
    {
        await using var db = database.NewContext();
        var tables = await db.Database.SqlQueryRaw<Table>("""
            select c.table_name::text as name, string_agg(quote_ident(c.column_name), ', ' order by c.ordinal_position) as columns
            from information_schema.columns c join information_schema.tables t using (table_schema, table_name)
            where c.table_schema = 'public' and t.table_type = 'BASE TABLE' and c.table_name <> '__EFMigrationsHistory' group by c.table_name
            """).ToListAsync();
        var result = new SortedDictionary<string, Content>(StringComparer.Ordinal);
        foreach (var table in tables.Where(t => like?.ContainsKey(t.Name) != false))
        {
            var columns = like?[table.Name].Columns ?? table.Columns;
            var sql = $"select count(*) as rows, coalesce(md5(string_agg(h, '' order by h)), '') as hash from (select md5(row({columns})::text) as h from \"{table.Name}\") x";
            var sum = await db.Database.SqlQueryRaw<Sum>(sql).SingleAsync();
            result.Add(table.Name, new(columns, sum.Rows, sum.Hash));
        }
        return result;
    }
}
