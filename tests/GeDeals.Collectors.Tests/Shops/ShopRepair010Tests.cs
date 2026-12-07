using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Used goods stored as new, and twins of two ways of reading, put right once (docs/PLAN_0.10.md, sections 5.1 and 5.5).</summary>
public class ShopRepair010Tests(TestDatabase database) : ShopDatabaseTest(database)
{
    private const string Gadget = "gadget.ge";
    private static readonly DateTimeOffset Now = ShopData.At(Day.AddDays(2));

    /// <param name="periods">Conditions of its periods, the oldest first, one day each.</param>
    private static async Task<ShopItem> StoredAsync(
        Core.Data.AppDbContext db, string readOn, string id, string title, ShopCondition condition = ShopCondition.New, decimal price = 500, string? shop = null,
        DateOnly? seenOn = null, params ShopCondition[] periods)
    {
        var seen = seenOn ?? Day;
        periods = periods.Length == 0 ? [condition] : periods;
        var item = new ShopItem
        {
            Product = new() { KindCode = "phones", Condition = condition }, ShopCode = shop ?? readOn, ReadOn = readOn, ExternalId = id, Title = title, KindCode = "phones",
            Condition = condition, Price = price, FirstSeenAt = ShopData.At(seen), SeenAt = ShopData.At(seen), SeenOn = seen, Stock = ShopStock.InStock,
            Prices = [.. periods.Select((c, i) => new ShopPrice { Price = price - i, Condition = c, FirstSeenAt = ShopData.At(seen.AddDays(i - periods.Length + 1)), LastSeenAt = ShopData.At(seen.AddDays(i - periods.Length + 1)), LookDays = 1 })],
        };
        db.Add(item);
        await db.SaveChangesAsync();
        return item;
    }

    private async Task StartAsync()
    {
        await using var db = Db();
        if (await db.Settings.SingleOrDefaultAsync() is { } row)
            row.Repaired010 = false;
        else
            db.Add(new SettingsRow());
        if (!await db.Shops.AnyAsync(s => s.Code == Gadget))
            db.Add(new Shop { Code = Gadget, Name = "Gadget" });
        await db.SaveChangesAsync();
    }

    private async Task<ShopRepaired010?> RepairAsync()
    {
        await using var db = Db();
        return await new ShopRepair010(db).RunAsync(Now, default);
    }

    private async Task<List<string>> PricesAsync()
    {
        await using var db = Db();
        return [.. (await db.ShopPrices.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Select(p => $"{p.Id} {p.ItemId} {p.Price} {p.FirstSeenAt} {p.LastSeenAt} {p.LookDays}")];
    }

    [Fact]
    public async Task Used_goods_stored_as_new_become_used_with_their_periods_and_nothing_else_changes()
    {
        await StartAsync();
        await using (var db = Db())
        {
            await StoredAsync(db, SourceCodes.Breezy, "b1", "Xiaomi 14 Pro 512 GB, used, grade C");
            await StoredAsync(db, SourceCodes.Breezy, "b2", "Samsung Galaxy S24 256 GB, used, grade B");
            await StoredAsync(db, SourceCodes.Breezy, "b3", "Samsung Galaxy S25 Ultra 256 GB, used, grade C");
            await StoredAsync(db, SourceCodes.Breezy, "new", "Apple iPhone 15 128 GB");
            // Version 0.9 has read it again: the item is used, its old period is not.
            await StoredAsync(db, SourceCodes.Breezy, "b4", "Apple iPhone 13 128 GB, used, grade A", ShopCondition.Used, periods: [ShopCondition.New, ShopCondition.Used]);
        }
        var before = await PricesAsync();

        var done = await RepairAsync();

        Assert.NotNull(done);
        Assert.Equal((3, 4, 0), (done.UsedItems, done.UsedPeriods, done.Twins));
        Assert.Equal("Repair of 0.10: 3 used items (breezy 3), 4 used periods, 0 twins left out.", done.Text);
        var items = (await ItemsAsync()).ToDictionary(i => i.ExternalId);
        foreach (var id in new[] { "b1", "b2", "b3", "b4" })
        {
            Assert.Equal(ShopCondition.Used, items[id].Condition);
            Assert.All(items[id].Prices, p => Assert.Equal(ShopCondition.Used, p.Condition));
            Assert.Equal(ShopCondition.Used, items[id].Product!.Condition); // described again, so it leaves the new goods
        }
        Assert.Equal((ShopCondition.New, ShopCondition.New, ShopCondition.New), (items["new"].Condition, items["new"].Prices.Single().Condition, items["new"].Product!.Condition));
        Assert.Equal(before, await PricesAsync());
        Assert.Contains(items["b1"].ProductId, done.ProductIds);

        Assert.Null(await RepairAsync());
    }

    [Fact]
    public async Task A_battery_share_with_cycles_is_used_and_without_cycles_it_stays()
    {
        await StartAsync();
        await using (var db = Db())
        {
            await StoredAsync(db, Gadget, "15", "iPhone 15 Black 128GB Battery:92% Cycle:339", price: 1500);
            await StoredAsync(db, Gadget, "zero", "iPhone 15 128GB ESIM Blue Battery:100% Cycle:0", price: 1700);
            await StoredAsync(db, SourceCodes.Alta, "bank", "Power bank 20000mAh, 500 charge cycles", price: 60);
        }

        var done = await RepairAsync();

        Assert.Equal("Repair of 0.10: 1 used items (gadget.ge 1), 1 used periods, 0 twins left out.", done!.Text);
        var items = (await ItemsAsync()).ToDictionary(i => i.ExternalId);
        Assert.Equal((ShopCondition.Used, ShopCondition.Used, 1500m), (items["15"].Condition, items["15"].Prices.Single().Condition, items["15"].Price));
        Assert.Equal((ShopCondition.New, ShopCondition.New), (items["zero"].Condition, items["bank"].Condition));
    }

    /// <summary>Only a used answer changes a row: an ad or a copy stays what it is.</summary>
    [Fact]
    public async Task Other_conditions_stay()
    {
        await StartAsync();
        await using (var db = Db())
        {
            await StoredAsync(db, SourceCodes.Breezy, "ad", "iPhone 13, used", ShopCondition.Ad, periods: [ShopCondition.New]);
            await StoredAsync(db, SourceCodes.Breezy, "copy", "iPhone 13 (copy), used", ShopCondition.New);
        }

        var done = await RepairAsync();

        Assert.Equal((0, 0), (done!.UsedItems, done.UsedPeriods));
        Assert.Equal(["Ad", "New"], (await ItemsAsync()).Select(i => i.Condition.ToString()));
    }

    [Fact]
    public async Task A_twin_with_a_made_up_number_is_left_out_when_the_real_one_is_seen_in_7_days()
    {
        const string title = "არაჟანი \"სოფლის ნობათი\" 15% 350გრ";
        await StartAsync();
        await using (var db = Db())
        {
            await StoredAsync(db, SourceCodes.Ekalata, "ori nabiji|soplis nobati|arazhani soplis nobati 15 350gr|350|", title, price: 3.49m, shop: "2nabiji", seenOn: Day.AddDays(1));
            await StoredAsync(db, SourceCodes.Nabiji, "69c62ca15b1e35859b26b220", title, price: 3.49m, seenOn: Day.AddDays(2));
            // Its twin was last seen 8 days ago.
            await StoredAsync(db, SourceCodes.Ekalata, "ori nabiji|soplis nobati|khacho|170|", "ხაჭო \"სოფლის ნობათი\" 5% 170გრ", price: 3.57m, shop: "2nabiji", seenOn: Day.AddDays(1));
            await StoredAsync(db, SourceCodes.Nabiji, "699e1f79ffc2eade388d3375", "ხაჭო \"სოფლის ნობათი\" 5% 170გრ", price: 3.57m, seenOn: Day.AddDays(-6));
            // A typed price is no twin.
            await StoredAsync(db, SourceCodes.Ekalata, "ori nabiji|bread|", "პური", price: 1.3m, shop: "2nabiji", seenOn: Day.AddDays(2));
            await StoredAsync(db, ShopItem.Typed, "0f8fad5bd9cb469fa16570867728950e", "პური", price: 1.3m, shop: "2nabiji", seenOn: Day.AddDays(2));
        }

        var done = await RepairAsync();

        Assert.Equal(1, done!.Twins);
        var items = (await ItemsAsync()).ToDictionary(i => i.ExternalId);
        Assert.True(items["ori nabiji|soplis nobati|arazhani soplis nobati 15 350gr|350|"].IsTwin);
        Assert.Contains(items["ori nabiji|soplis nobati|arazhani soplis nobati 15 350gr|350|"].ProductId, done.ProductIds);
        Assert.Single(items.Values, i => i.LeftOut);
        Assert.Single(items["ori nabiji|soplis nobati|arazhani soplis nobati 15 350gr|350|"].Prices); // its history stays
    }
}
