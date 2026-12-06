using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.TestSupport;

/// <summary>Made-up prices of shops on given days, stored the way a reader does it.</summary>
public static class ShopData
{
    /// <summary>Sites and shops of an empty test database. A seeded one has them already.</summary>
    public static async Task AddShopsAsync(AppDbContext db)
    {
        var known = await db.Sources.Select(s => s.Code).ToListAsync();
        db.Sources.AddRange(SourceCodes.Shops.Except(known).Select(c => new Source { Code = c, Name = c, BaseUrl = "https://" + c + ".test", ConnectorLevel = 2 }));
        var shops = await db.Shops.Select(s => s.Code).ToListAsync();
        db.Shops.AddRange(ShopFinder.Seeds().Where(s => !shops.Contains(s.Code)));
        await db.SaveChangesAsync();
    }

    /// <summary>Noon in Tbilisi.</summary>
    public static DateTimeOffset At(DateOnly day, int hour = 12) => TbilisiTime.StartOfDayUtc(day).AddHours(hour);

    public static async Task<ShopStored> ReadAsync(AppDbContext db, string readOn, DateOnly day, params ShopDraft[] drafts) =>
        await new ShopIngestor(db).ApplyAsync(readOn, "test-list", drafts, At(day), default);

    /// <summary>The same on each of these days.</summary>
    public static async Task ReadDaysAsync(AppDbContext db, string readOn, DateOnly first, DateOnly last, params ShopDraft[] drafts)
    {
        for (var day = first; day <= last; day = day.AddDays(1))
            await ReadAsync(db, readOn, day, drafts);
    }

    /// <summary>A milk of a known brand with a barcode, so that it is the same product in every shop.</summary>
    /// <param name="number">1 to 9: another one is another product.</param>
    public static ShopDraft Milk(string shop, decimal price, decimal? old = null, int number = 1) => new($"{shop}-milk-{number}", $"რძე \"ატენა\" {number},2% 1000მლ", price)
    {
        ShopCode = shop, Barcode = RealBarcode(486000000000 + number), OldPrice = old, SiteKind = null, Stock = ShopStock.InStock, Url = $"https://{shop}.example.com/milk-{number}",
    };

    /// <summary>Adds the check digit.</summary>
    public static string RealBarcode(long twelveDigits)
    {
        var digits = twelveDigits.ToString("D12");
        var sum = digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return digits + (10 - sum % 10) % 10;
    }
}
