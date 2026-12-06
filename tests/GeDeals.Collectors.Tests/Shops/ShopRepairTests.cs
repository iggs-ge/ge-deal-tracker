using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>What the new rules change in goods that were stored before version 0.8 (docs/PLAN_0.8.md, section 3.1).</summary>
public class ShopRepairTests(TestDatabase database) : ShopDatabaseTest(database)
{
    /// <summary>As version 0.7 stored it, each in its own product unless a number is given.</summary>
    private static async Task<ShopItem> OldAsync(
        Core.Data.AppDbContext db, string readOn, string id, string title, string kind, decimal price = 10, string? shop = null, string? list = null,
        string? brand = null, decimal? amount = null, string? unit = null, string? barcode = null, string? maker = null, string? nameKey = null)
    {
        var item = new ShopItem
        {
            Product = new() { KindCode = kind, Brand = brand, SizeAmount = amount, SizeUnit = unit, Barcode = barcode, NameKey = nameKey },
            ShopCode = shop ?? readOn, ReadOn = readOn, ExternalId = id, ListKey = list, Title = title, KindCode = kind, Brand = brand, SizeAmount = amount, SizeUnit = unit,
            Barcode = barcode, MakerCode = maker, Price = price, FirstSeenAt = ShopData.At(Day), SeenAt = ShopData.At(Day), SeenOn = Day, Stock = ShopStock.InStock,
            Prices = [new() { Price = price, FirstSeenAt = ShopData.At(Day), LastSeenAt = ShopData.At(Day), LookDays = 1 }],
        };
        db.Add(item);
        await db.SaveChangesAsync();
        return item;
    }

    private async Task<ShopRepaired?> RepairAsync()
    {
        await using var db = Db();
        return await new ShopRepair(db).RunAsync(default);
    }

    private async Task<List<string>> PricesAsync()
    {
        await using var db = Db();
        return [.. (await db.ShopPrices.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Select(p => $"{p.Id} {p.ItemId} {p.Price} {p.PriceFor} {p.OldPrice} {p.Reduced} {p.FirstSeenAt} {p.LastSeenAt} {p.LookDays}")];
    }

    private static string Facts(ShopItem i) => $"{i.KindCode} {i.Brand} {i.SizeAmount:0.###}{i.SizeUnit} {i.Barcode}".Trim();

    private async Task StartAsync(Core.Data.AppDbContext db)
    {
        if (await db.Settings.SingleOrDefaultAsync() is { } row)
            row.ShopsRepaired = false;
        else
            db.Add(new SettingsRow());
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Only_what_a_rule_names_is_changed_and_no_price()
    {
        await using (var db = Db())
        {
            await StartAsync(db);
            db.AddRange(new ShopListState { SourceCode = SourceCodes.Dressup, Key = "22", KindCode = "jackets" }, new ShopListState { SourceCode = SourceCodes.Dressup, Key = "30328", KindCode = "christmas-decoration" },
                new ShopListState { SourceCode = SourceCodes.Biblusi, Key = "rest", KindCode = "presents" });
            // Changed.
            await OldAsync(db, SourceCodes.Dressup, "other", "REGENT 2", "other", list: "22");
            await OldAsync(db, SourceCodes.Biblusi, "plague", "შავი ჭირი", "sweets", list: "rest");
            await OldAsync(db, SourceCodes.Europroduct, "wine", "ღვინო 'თელიანი ველი' ტვიში 750ლ", "wine", amount: 750, unit: "l");
            await OldAsync(db, SourceCodes.Europroduct, "cheese", "ყველი ფრესკო 1კგ", "cheese", 2.6m, amount: 1, unit: "kg");
            await OldAsync(db, SourceCodes.Ekalata, "word", "რძე 1ლ", "milk", shop: "nikora", brand: "Rdze", amount: 1, unit: "l");
            await OldAsync(db, SourceCodes.Pricechek, "case", "Magnetic case for Samsung Galaxy", "phone-accessories", shop: "alta", brand: "Samsung");
            await OldAsync(db, SourceCodes.Dressup, "maker", "Puma shoes", "shoes", brand: "Puma", barcode: "68838782", maker: "68838782");
            // As they were: the kind, the brand and the size came from fields of the site, or the shop sells such things.
            await OldAsync(db, SourceCodes.Ekalata, "bread", "შოთი", "bread", shop: "nikora", brand: "Ipkli", amount: 0.4m, unit: "kg");
            await OldAsync(db, SourceCodes.Ekalata, "powder", "ტიდი ავტომატი", "washing-powder", shop: "nikora", brand: "Tide", amount: 3, unit: "kg");
            await OldAsync(db, SourceCodes.Dressup, "lights", "LED garland", "christmas-lights", list: "30328");
            await OldAsync(db, SourceCodes.Dressup, "decor", "სანთელი oak", "decor", list: "30328");
            await OldAsync(db, SourceCodes.Topsport, "towel", "Puma პირსახოცი", "textiles", brand: "Puma");
            await OldAsync(db, SourceCodes.Topsport, "hat", "Nike cap", "hats", brand: "Nike");
            await OldAsync(db, ShopItem.Saved, "saved", "Some thing", "other", shop: "libre"); // chosen by the customer
        }
        var before = await PricesAsync();
        var done = await RepairAsync();
        var items = (await ItemsAsync()).ToDictionary(i => i.ExternalId, Facts);
        foreach (var (id, facts) in new[]
                 {
                     ("other", "jackets"), ("plague", "presents"), ("wine", "wine  0.75l"), ("cheese", "cheese  1kg"), ("word", "milk  1l"), ("case", "phone-accessories"), ("maker", "shoes Puma"),
                     ("bread", "bread Ipkli 0.4kg"), ("powder", "washing-powder Tide 3kg"), ("lights", "christmas-lights"), ("decor", "decor"), ("towel", "textiles Puma"), ("hat", "hats Nike"), ("saved", "other"),
                 })
            Assert.Equal((id, facts), (id, items[id]));
        Assert.Equal((2, 1, 2, 1, 0), (done!.Kinds, done.Sizes, done.Brands, done.Barcodes, done.Joined));
        Assert.Null((await ItemAsync("cheese")).UnitPrice);
        Assert.Equal(("jackets", "jackets"), await ItemAsync("other") is var moved ? (moved.KindCode, moved.Product!.KindCode) : default);
        Assert.Equal(before, await PricesAsync());

        Assert.Null(await RepairAsync()); // once
        Assert.Equal(items.Values, (await ItemsAsync()).Select(Facts));
    }

    [Fact]
    public async Task What_is_one_now_is_joined_with_its_targets_and_purchases()
    {
        long older, newer;
        await using (var db = Db())
        {
            await StartAsync(db);
            await db.Database.ExecuteSqlRawAsync("truncate flips cascade");
            older = (await OldAsync(db, SourceCodes.Zgapari, "a", "რძე უცნობი 2.5% 1ლ", "milk", 4.95m, amount: 1, unit: "l", barcode: "4860008432342")).ProductId;
            newer = (await OldAsync(db, SourceCodes.Ekalata, "1", "რძე უცნობი 2.5% 1ლ", "milk", 4.95m, shop: "zgapari", brand: "Ucnobi", amount: 1, unit: "l")).ProductId;
            db.AddRange(new ShopTarget { ProductId = newer, Amount = 4, CreatedAt = ShopData.At(Day) }, new ShopTarget { ProductId = older, Amount = 3, CreatedAt = ShopData.At(Day) },
                new ShopTarget { ProductId = newer, ShopCode = "zgapari", Amount = 2, CreatedAt = ShopData.At(Day) },
                new Flip { Title = "Milk", Category = Categories.General, BoughtAt = Day, ShopProductId = newer });
            await db.SaveChangesAsync();
        }
        var before = await PricesAsync();
        Assert.Equal(1, (await RepairAsync())!.Joined);
        Assert.Equal([older, older], (await ItemsAsync()).Select(i => i.ProductId));
        Assert.Equal(before, await PricesAsync());
        await using var after = Db();
        Assert.Equal(older, (await after.ShopProducts.SingleAsync()).Id);
        Assert.Equal([(4m, older), (2m, older)], (await after.ShopTargets.OrderBy(t => t.Id).ToListAsync()).Select(t => (t.Amount!.Value, t.ProductId!.Value)));
        Assert.Equal(older, (await after.Flips.SingleAsync()).ShopProductId);
        Assert.Null(await RepairAsync());
    }

    /// <summary>Version 0.7 allowed two lines for one product: one with an amount and one for a good price.</summary>
    [Fact]
    public async Task Two_lines_of_the_older_product_do_not_stop_the_start()
    {
        long older;
        await using (var db = Db())
        {
            await StartAsync(db);
            older = (await OldAsync(db, SourceCodes.Zgapari, "a", "რძე უცნობი 2.5% 1ლ", "milk", 4.95m, amount: 1, unit: "l")).ProductId;
            var newer = (await OldAsync(db, SourceCodes.Ekalata, "1", "რძე უცნობი 2.5% 1ლ", "milk", 4.95m, shop: "zgapari", amount: 1, unit: "l")).ProductId;
            foreach (var (product, amount) in new[] { (older, 4m), (older, 3m), (newer, 2m) })
            {
                db.Add(new ShopTarget { ProductId = product, Amount = amount, CreatedAt = ShopData.At(Day) });
                await db.SaveChangesAsync();
            }
        }
        Assert.Equal(1, (await RepairAsync())!.Joined);
        await using var after = Db();
        Assert.Equal([(4m, older), (3m, older)], (await after.ShopTargets.OrderBy(t => t.Id).ToListAsync()).Select(t => (t.Amount!.Value, t.ProductId!.Value)));
    }

    [Fact]
    public async Task Two_numbers_of_one_shop_are_not_joined_with_ekalata()
    {
        await using (var db = Db())
        {
            await StartAsync(db);
            foreach (var (id, site) in new[] { ("a", SourceCodes.Zgapari), ("b", SourceCodes.Zgapari), ("1", SourceCodes.Ekalata) })
                await OldAsync(db, site, id, "ლუდი უცნობი - პეტის ბოთლი 2.5 ლ", "beer", shop: "zgapari", amount: 2.5m, unit: "l");
        }
        Assert.Equal(0, (await RepairAsync())!.Joined);
    }

    [Fact]
    public async Task A_shop_that_was_known_from_pricechek_gets_its_own_site()
    {
        await using var db = Db();
        await Core.Data.DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        await db.Shops.Where(s => s.OwnSourceCode == SourceCodes.Alta).ExecuteUpdateAsync(s => s.SetProperty(x => x.OwnSourceCode, (string?)null));
        await db.Sources.Where(s => s.Code == SourceCodes.Alta).ExecuteDeleteAsync(); // as version 0.7 left it
        db.ChangeTracker.Clear();
        await Core.Data.DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        Assert.Equal(SourceCodes.Alta, await db.Shops.Where(s => s.Code == SourceCodes.Alta).Select(s => s.OwnSourceCode).SingleAsync());
    }

    [Fact]
    public async Task Europroduct_gets_its_pages_once_and_the_limit_of_the_customer_stays()
    {
        async Task<int> AfterStartAsync(int? chosen)
        {
            await using var db = Db();
            if (chosen is { } pages)
                await db.Sources.Where(s => s.Code == SourceCodes.Europroduct).ExecuteUpdateAsync(s => s.SetProperty(x => x.DailyPageLimit, pages));
            await Core.Data.DatabaseSeeder.EnsureAsync(db, TimeProvider.System); // as DatabaseStart does it
            await new ShopRepair(db).RunAsync(default);
            return await db.Sources.Where(s => s.Code == SourceCodes.Europroduct).Select(s => s.DailyPageLimit).SingleAsync();
        }
        await using (var db = Db())
            await StartAsync(db);
        Assert.Equal(35, await AfterStartAsync(30));
        Assert.Equal(30, await AfterStartAsync(30));
        await using (var db = Db())
            await StartAsync(db);
        Assert.Equal(12, await AfterStartAsync(12)); // chosen before the upgrade
        await using (var db = Db())
        {
            async Task<decimal> PauseAsync() => await db.Sources.Where(s => s.Code == SourceCodes.Geostat).Select(s => s.MinSecondsBetweenRequests).SingleAsync();
            Assert.Equal(5, await PauseAsync());
            await StartAsync(db);
            await Core.Data.DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.MinSecondsBetweenRequests, 3)); // as version 0.7 had it
            await new ShopRepair(db).RunAsync(default);
            Assert.Equal(5, await PauseAsync());
        }
    }
}
