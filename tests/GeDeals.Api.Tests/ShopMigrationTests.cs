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
        Version010Now = "20261206214401_Version010Now", Version010Health = "20261207002153_Version010Health";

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
        Assert.Equal((13, 1, 1, 1), (old["sources"].Rows, old["alerts"].Rows, old["collection_runs"].Rows, old["source_usage"].Rows)); // of second-hand, nothing of shops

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
        Assert.Equal((23, 2, 2), (old["sources"].Rows, old["shop_items"].Rows, old["shop_prices"].Rows));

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
