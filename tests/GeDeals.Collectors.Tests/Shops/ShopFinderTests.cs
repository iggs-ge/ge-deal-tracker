using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

public class ShopFinderTests(TestDatabase database) : ShopDatabaseTest(database)
{
    [Theory]
    [InlineData("2nabiji", null, null, "2nabiji")]
    [InlineData("ori-nabiji", null, null, "2nabiji")] // as ekalata.gov.ge calls it
    [InlineData(null, "2 Nabiji", null, "2nabiji")]
    [InlineData(null, "ორი ნაბიჯი", null, "2nabiji")]
    [InlineData(null, null, "https://www.2nabiji.ge/ge/product/milk", "2nabiji")]
    [InlineData(null, "2nabiji.ge", null, "2nabiji")]
    [InlineData(null, null, "https://zgapari.ge/p/1", "zgapari")]
    [InlineData(null, null, "https://online.zgapari.ge/p/1", "zgapari")]
    [InlineData(null, "Alta", null, "alta")]
    [InlineData(null, null, "https://alta.ge/p/1", "alta")]
    [InlineData("cleanhouse", null, null, "cleanhouse")]
    [InlineData(null, "კარფური", null, "carrefour")]
    public async Task Finds_the_shop(string? code, string? name, string? page, string shop)
    {
        await using var db = Db();
        var finder = await ShopFinder.LoadAsync(db, default);
        Assert.Equal(shop, finder.Find(code, name, page is null ? null : new Uri(page)).Code);
        Assert.False(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task A_shop_that_nobody_knew_is_new_once()
    {
        await using (var db = Db())
        {
            var finder = await ShopFinder.LoadAsync(db, default);
            Assert.Equal(("ispace-apple", "iSpace Apple", null), Parts(finder.Find(null, "iSpace Apple", null)));
            Assert.Equal(("icrshop.ge", "icrshop.ge", "https://www.icrshop.ge"), Parts(finder.Find(null, null, new Uri("https://www.icrshop.ge/p/1"))));
            Assert.Same(finder.Find(null, "ISPACE apple", null), finder.Find("ispace-apple", null, null));
            await db.SaveChangesAsync();
        }
        await using var again = Db();
        Assert.Equal("icrshop.ge", (await ShopFinder.LoadAsync(again, default)).Find(null, "icrshop.ge", null).Code);
        Assert.Equal(2, await again.Shops.CountAsync(s => s.Code == "icrshop.ge" || s.Code == "ispace-apple"));
    }

    private static (string, string, string?) Parts(GeDeals.Core.Entities.Shop s) => (s.Code, s.Name, s.Url);
}
