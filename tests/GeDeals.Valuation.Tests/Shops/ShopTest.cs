using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Reads made-up prices day by day, judges them and looks at my list, as the worker does after each page.</summary>
public abstract class ShopTest(TestDatabase database) : DatabaseTest(database), IAsyncLifetime
{
    /// <summary>The day of the first price in the examples of docs/PRODUCT_SHOPS.md.</summary>
    protected static readonly DateOnly Dec4 = new(2026, 12, 4);

    protected FakeTimeProvider Time { get; } = new(ShopData.At(Dec4));

    async Task IAsyncLifetime.InitializeAsync()
    {
        await InitializeAsync();
        await using var db = NewContext();
        await ShopData.AddShopsAsync(db);
    }

    protected void GoTo(DateOnly day, int hour = 12) => Time.SetUtcNow(ShopData.At(day, hour));

    /// <summary>On the day of the clock.</summary>
    protected async Task ReadAsync(string readOn, params ShopDraft[] drafts)
    {
        await using var db = NewContext();
        var stored = await new ShopIngestor(db).ApplyAsync(readOn, null, drafts, Time.GetUtcNow(), default);
        await new ShopPriceService(db, Time).RecalculateAsync(stored.ProductIds, default);
        await EvaluateTargetsAsync();
    }

    /// <summary>One shop on its own site, so that its price wins over what others say.</summary>
    protected Task SellAsync(string shop, decimal price, decimal? old = null, DateOnly? until = null) =>
        ReadAsync(shop, ShopData.Milk(shop, price, old) with { OfferUntil = until });

    protected async Task JudgeAllAsync()
    {
        await using var db = NewContext();
        await new ShopPriceService(db, Time).RecalculateAsync(null, default);
    }

    protected async Task EvaluateTargetsAsync()
    {
        await using var db = NewContext();
        await new ShopTargetService(db, new AlertDispatcher(db, Telegram, Time), Time).EvaluateAsync(default);
    }

    protected async Task<T> ViewAsync<T>(Func<IShopViewService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new ShopViewService(db, new ShopWords(), Time));
    }

    protected async Task<T> ResellAsync<T>(Func<IResellService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new ResellService(db, Time));
    }

    protected Task<ShopPricesDto> PricesAsync(ShopPriceQuery query) => ViewAsync(v => v.GetPricesAsync(query, default));

    protected Task<ShopItem> ItemAsync(string externalId) => ReadAsync(db => db.ShopItems.AsNoTracking().Include(i => i.Shop).SingleAsync(i => i.ExternalId == externalId));

    protected async Task ShopSettingsAsync(ShopSettings settings)
    {
        await using var db = NewContext();
        (await db.Settings.SingleAsync()).Shops = settings;
        await db.SaveChangesAsync();
    }

    protected DateOnly Today => TbilisiTime.Today(Time);
}
