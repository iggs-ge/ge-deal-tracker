using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.TestSupport;

public abstract class ShopDatabaseTest(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    protected static readonly DateOnly Day = new(2026, 12, 4);

    protected AppDbContext Db() => database.NewContext();

    public async Task InitializeAsync()
    {
        await using var db = Db();
        await db.Database.ExecuteSqlRawAsync("truncate shops, shop_products, sources, alerts cascade");
        await ShopData.AddShopsAsync(db);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<ShopStored> ReadAsync(string readOn, DateOnly day, params ShopDraft[] drafts)
    {
        await using var db = Db();
        return await ShopData.ReadAsync(db, readOn, day, drafts);
    }

    protected async Task<List<ShopItem>> ItemsAsync()
    {
        await using var db = Db();
        return await db.ShopItems.AsNoTracking().Include(i => i.Product).Include(i => i.Prices.OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id)).OrderBy(i => i.Id).ToListAsync();
    }

    protected async Task<ShopItem> ItemAsync(string externalId) => (await ItemsAsync()).Single(i => i.ExternalId == externalId);
}
