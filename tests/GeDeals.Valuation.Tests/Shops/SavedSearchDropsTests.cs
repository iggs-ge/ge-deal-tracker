using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Price drops of saved searches on the phone (docs/PLAN_0.13.md, section 7.4, test 12a).</summary>
public class SavedSearchDropsTests(TestDatabase database) : ShopTest(database)
{
    private static ShopDraft Phone(string shop, string id, string title, string brand, decimal price, long barcode) => new($"{shop}-{id}", title, price)
    {
        ShopCode = shop, KindCode = "phones", Brand = brand, Barcode = ShopData.RealBarcode(barcode), Stock = ShopStock.InStock, Url = $"https://{shop}.example.com/{id}",
    };

    private static ShopDraft[] Gorgia(decimal a, decimal c, decimal d, decimal s1, decimal s2) =>
    [
        Phone("gorgia", "a", "Apple iPhone 15 128GB", "Apple", a, 194253000001), Phone("gorgia", "c", "Apple iPhone 15 Pro 256GB", "Apple", c, 194253000003),
        Phone("gorgia", "d", "Apple iPhone 14 128GB", "Apple", d, 194253000004), Phone("gorgia", "s1", "Samsung Galaxy S24 256GB", "Samsung", s1, 880609000001),
        Phone("gorgia", "s2", "Samsung Galaxy A15 128GB", "Samsung", s2, 880609000002),
    ];

    private static ShopDraft Alta(decimal b) => Phone("alta", "b", "Apple iPhone 13 128GB", "Apple", b, 194253000002);

    private async Task<int> TellAsync(long after)
    {
        await using var db = NewContext();
        return await new SavedSearchDrops(db, new ShopViewService(db, new ShopWords(), Time), new AlertDispatcher(db, Telegram, Time), Time).TellAsync(after, default);
    }

    private async Task<long> ChangesAsync()
    {
        await using var db = NewContext();
        var before = await db.PriceChanges.MaxAsync(c => (long?)c.Id) ?? 0;
        await PriceChanges.FindAsync(db, null, Time.GetUtcNow(), default);
        return before;
    }

    [Fact]
    public async Task Each_matching_saved_search_gets_one_message_of_its_new_drops_cheapest_first()
    {
        await ReadAsync("gorgia", Gorgia(1_000, 2_000, 1_200, 800, 500));
        await ReadAsync("alta", Alta(1_100));
        await ChangesAsync();
        await ShopSettingsAsync(new ShopSettings
        {
            SavedSearches =
            [
                new("Iphones", "/shops/find?q=iphone&size=any"), new("Samsung phones", "/shops/kind/phones?brand=Samsung"), new("Used phones", "/second-hand?category=phones"),
                new("Resell", "/resell?kind=phones"),
            ],
        });
        await PhoneOnAsync(PhoneKind.Drops);

        GoTo(Dec4.AddDays(1));
        await ReadAsync("gorgia", Gorgia(900, 1_000, 1_150, 700, 600)); // the Pro by half: check first; the A15 rises
        await ReadAsync("alta", Alta(950));
        // A line of My list told the iPhone 13 today already.
        var iphone13 = await ItemAsync("alta-b");
        var target = new ShopTarget { ProductId = iphone13.ProductId, CreatedAt = Time.GetUtcNow() };
        await SaveAsync(target);
        await SaveAsync(new Alert { Kind = AlertKind.ShopPrice, ShopTargetId = target.Id, ShopItemId = iphone13.Id, CreatedAt = Time.GetUtcNow(), Text = "my list", Status = AlertStatus.Sent, SentAt = Time.GetUtcNow() });
        var after = await ChangesAsync();

        Assert.Equal(2, await TellAsync(after));
        var alerts = await ReadAsync(db => db.Alerts.AsNoTracking().Where(a => a.Code == "savedSearch").OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(2, alerts.Count);
        Assert.Equal(
            "Saved search 'Iphones':\nApple iPhone 15, 128 GB 900 ₾ at Gorgia (was 1,000 ₾), seen just now. https://gorgia.example.com/a\n"
            + "Apple iPhone 14, 128 GB 1,150 ₾ at Gorgia (was 1,200 ₾), seen just now. https://gorgia.example.com/d",
            alerts[0].Text);
        Assert.StartsWith("Saved search 'Samsung phones':\nSamsung Galaxy S24, 256 GB 700 ₾", alerts[1].Text);
        Assert.DoesNotContain("A15", alerts[1].Text); // a rise
        Assert.All(alerts, a => Assert.DoesNotContain("Pro", a.Text)); // check first
        Assert.Equal(2, Telegram.Sent.Count);

        // Drops written before the switch was on are never sent.
        await PhoneOnAsync(PhoneKind.Drops);
        await using (var db = NewContext())
        {
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { Phone = row.Data.Phone with { OnSince = Time.GetUtcNow().AddMinutes(1) } };
            await db.SaveChangesAsync();
        }
        Assert.Equal(0, await TellAsync(0));
    }

    [Theory]
    [InlineData("/shops/find?q=nike&size=42", null, "nike", "42")]
    [InlineData("/shops/kind/phones?brand=x", "phones", null, null)]
    [InlineData("/shops/find?q=nike+air&size=any", null, "nike air", null)]
    public void A_list_of_shop_goods_becomes_the_query_of_its_page(string path, string? kind, string? q, string? size)
    {
        var query = SavedSearchDrops.QueryOf(path)!;
        Assert.Equal((kind, q, size), (query.Kind, query.Q, query.Size));
    }

    [Theory]
    [InlineData("/second-hand?category=phones")]
    [InlineData("/resell?kind=phones")]
    [InlineData("/shops/kind/nothing-like-this")]
    // The Find page also filters by condition and by facts, which the query of /shops/prices does not know: no drops outside the search.
    [InlineData("/shops/find?kind=phones&condition=used&f.storage=256")]
    [InlineData("/shops/find?q=iphone&condition=used")]
    [InlineData("/shops/kind/phones?f.storage=256")]
    [InlineData("/shops/offers?offers=1")]
    public void Other_lists_cannot_send_drops(string path) => Assert.Null(SavedSearchDrops.QueryOf(path));
}
