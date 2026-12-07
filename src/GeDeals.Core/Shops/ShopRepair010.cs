using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <param name="UsedByShop">Items that became used, by the shop.</param>
/// <param name="ProductIds">Their prices must be judged again.</param>
public sealed record ShopRepaired010(int UsedItems, int UsedPeriods, int Twins, IReadOnlyDictionary<string, int> UsedByShop, IReadOnlyList<long> ProductIds)
{
    /// <summary>"Repair of 0.10: 99 used items (breezy 82, gadget.ge 17), 99 used periods, 26 twins left out."</summary>
    public string Text => $"Repair of 0.10: {UsedItems} used items{(UsedByShop.Count == 0 ? "" : $" ({string.Join(", ", UsedByShop.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key} {s.Value}"))})")}, {UsedPeriods} used periods, {Twins} twins left out.";
}

/// <summary>
/// Wrong data of shops put right once (docs/PLAN_0.10.md, section 5.1): used goods that were stored as new, and twins that a second way of reading made.
/// It changes only named rows, never a price or a day. What is read later is right by itself.
/// </summary>
public sealed class ShopRepair010(AppDbContext db)
{
    /// <summary>The twin with a real number must have a price of so many days at most.</summary>
    public const int TwinSeenDays = 7;
    private const int AtOnce = 5000;

    /// <returns>Null: it was done before.</returns>
    public async Task<ShopRepaired010?> RunAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(ShopIngestor.OneAtATime, ct);
        var settings = await db.Settings.SingleAsync(ct);
        if (settings.Repaired010)
            return null;
        settings.Repaired010 = true;
        await db.SaveChangesAsync(ct);

        var (used, byShop) = await UsedAsync(ct);
        var usedIds = used.ConvertAll(u => u.Id);
        var (items, periods) = (0, 0);
        foreach (var part in usedIds.Chunk(AtOnce))
        {
            items += await db.ShopItems.Where(i => part.Contains(i.Id) && i.Condition == ShopCondition.New).ExecuteUpdateAsync(s => s.SetProperty(i => i.Condition, ShopCondition.Used), ct);
            periods += await db.ShopPrices.Where(p => part.Contains(p.ItemId) && p.Condition == ShopCondition.New).ExecuteUpdateAsync(s => s.SetProperty(p => p.Condition, ShopCondition.Used), ct);
        }

        var since = TbilisiTime.DayOf(now).AddDays(-TwinSeenDays);
        var twins = await db.ShopItems.Where(m => m.ExternalId.Contains("|") && !m.LeftOut && m.ReadOn != ShopItem.Typed && m.ReadOn != ShopItem.Saved
                && db.ShopItems.Any(t => t.Id != m.Id && t.ShopCode == m.ShopCode && t.Title == m.Title && !t.ExternalId.Contains("|")
                    && t.ReadOn != ShopItem.Typed && t.ReadOn != ShopItem.Saved && t.SeenOn >= since))
            .Select(m => new { m.Id, m.ProductId }).ToListAsync(ct);
        var twinIds = twins.ConvertAll(t => t.Id);
        await db.ShopItems.Where(i => twinIds.Contains(i.Id)).ExecuteUpdateAsync(s => s.SetProperty(i => i.LeftOut, true), ct);

        // Described again, so that a used one leaves the new goods, as after a reading.
        var productIds = used.Select(u => u.ProductId).Concat(twins.Select(t => t.ProductId)).Distinct().Order().ToList();
        var shops = await ShopFinder.LoadAsync(db, ct);
        foreach (var part in used.Select(u => u.ProductId).Distinct().Chunk(AtOnce))
        {
            foreach (var product in await db.ShopProducts.Include(p => p.Items.OrderBy(i => i.Id)).Where(p => part.Contains(p.Id)).ToListAsync(ct))
                ShopIngestor.Describe(product, product.Items, shops);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(items, periods, twins.Count, byShop, productIds);
    }

    private sealed record Stored(long Id, long ProductId, ShopCondition Condition, string ShopCode, string ReadOn, string Title, Dictionary<string, string> Attributes, string? SiteKind, string? MakerCode);

    /// <summary>
    /// New items, and used ones with a new period, that the rule of conditions with what the item keeps reads as used. Only a used answer counts: the
    /// label beside a thing was not kept, so no other answer can be trusted here.
    /// </summary>
    private async Task<(List<Stored> Used, Dictionary<string, int> ByShop)> UsedAsync(CancellationToken ct)
    {
        var copies = await db.Sources.AsNoTracking().Where(s => s.ReaderRow != null).Select(s => new { s.Code, s.ReaderRow }).ToDictionaryAsync(s => s.Code, s => s.ReaderRow!.Copy, ct);
        var (used, byShop, after) = (new List<Stored>(), new Dictionary<string, int>(StringComparer.Ordinal), 0L);
        while (true)
        {
            var part = await db.ShopItems.AsNoTracking()
                .Where(i => i.Id > after && (i.Condition == ShopCondition.New || (i.Condition == ShopCondition.Used && db.ShopPrices.Any(p => p.ItemId == i.Id && p.Condition == ShopCondition.New))))
                .OrderBy(i => i.Id).Take(AtOnce)
                .Select(i => new Stored(i.Id, i.ProductId, i.Condition, i.ShopCode, i.ReadOn, i.Title, i.Attributes, i.SiteKind, i.MakerCode)).ToListAsync(ct);
            if (part.Count == 0)
                return (used, byShop);
            after = part[^1].Id;
            foreach (var item in part)
            {
                var copy = ShopSites.Find(item.ReadOn)?.Copy ?? copies.GetValueOrDefault(item.ReadOn);
                if (ShopConditions.Of(item.Attributes, item.Title, item.SiteKind, null, item.MakerCode, null, copy) != ShopCondition.Used)
                    continue;
                used.Add(item);
                if (item.Condition == ShopCondition.New)
                    byShop[item.ShopCode] = byShop.GetValueOrDefault(item.ShopCode) + 1;
            }
        }
    }
}
