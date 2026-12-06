using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Nothing of a shop goes into the second-hand market (docs/PRODUCT_SHOPS.md, section 5).</summary>
public class ShopIsolationTests(TestDatabase database) : DatabaseTest(database)
{
    [Fact]
    public async Task Second_hand_is_the_same_with_and_without_200_prices_of_shops()
    {
        await SaveAsync([.. Enumerable.Range(0, 20).Select(i => Phone(1500 + i * 10)), Phone(900), .. Enumerable.Range(0, 12).Select(i => Goods("furniture", "Sofa bed", 300 + i))]);
        await RecomputeAsync();
        var before = await EverythingAsync();

        await using (var db = NewContext())
        {
            await ShopData.AddShopsAsync(db);
            await ShopData.ReadAsync(db, SourceCodes.Pricechek, TbilisiTime.DayOf(Samples.Now), [.. Enumerable.Range(0, 200).Select(i =>
                new ShopDraft($"v{i}|alta", i % 2 == 0 ? "Apple iPhone 13 128GB" : "Sofa bed", 300 + i) { ShopName = "Alta", Brand = "Apple", Place = ShopPlace.SeenOnPricechek })]);
            await new Valuation.Shops.ShopPriceService(db, Clock).RecalculateAsync(null, default);
        }
        await RecomputeAsync();
        Assert.Equal(200, await ReadAsync(db => db.ShopItems.CountAsync()));
        Assert.Equal(before, await EverythingAsync());
        // There was something that could have changed.
        Assert.True(await ReadAsync(db => db.ListingValuations.CountAsync(v => v.MarketPriceGel != null)) > 20);
    }

    private async Task<string> EverythingAsync() => JsonSerializer.Serialize(new object?[]
    {
        await ReadAsync(db => db.ListingValuations.AsNoTracking().OrderBy(v => v.ListingId).ToListAsync()),
        await ReadAsync(db => db.MarketPrices.AsNoTracking().OrderBy(m => m.GroupId).ToListAsync()),
        await ReadAsync(db => db.ProductGroups.AsNoTracking().OrderBy(g => g.Id).ToListAsync()),
        await ReadAsync(db => db.CategoryNodes.AsNoTracking().OrderBy(n => n.Code).Select(n => n.Code).ToListAsync()),
        await ProductsAsync(p => p.SearchAsync("iphone 13", default)), await ProductsAsync(p => p.SearchAsync("sofa", default)),
        await ProductsAsync(p => p.DiscoverAsync(new(null, null, null, null), default)),
    }, JsonDefaults.Api);
}
