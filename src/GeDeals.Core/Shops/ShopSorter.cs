using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// Works out kinds, facts and keys of stored goods again, from what was read before and without asking a site (docs/PLAN_MARKET.md, section 5):
/// after another version of the data files, and after the customer said where something belongs. It joins nothing and takes nothing apart: products of
/// two shops with the same key come together when one of them is read the next time.
/// </summary>
public sealed class ShopSorter(AppDbContext db)
{
    private const int AtOnce = 1000;
    private static readonly ShopCondition[] Single = [ShopCondition.New];

    public async Task<bool> IsDueAsync(CancellationToken ct) => await db.Settings.AnyAsync(s => s.FactsVersion != ShopFacts.Version || s.FactsVersion == null, ct) && await db.ShopItems.AnyAsync(ct);

    /// <summary>Everything, in blocks, so that the app stays usable.</summary>
    /// <returns>How many products got another kind.</returns>
    public async Task<int> SortAllAsync(CancellationToken ct)
    {
        var moved = 0;
        for (var last = 0L; ;)
        {
            var ids = await db.ShopProducts.Where(p => p.Id > last).OrderBy(p => p.Id).Select(p => p.Id).Take(AtOnce).ToListAsync(ct);
            if (ids.Count == 0)
                break;
            last = ids[^1];
            moved += await SortAsync(ids, ct);
            db.ChangeTracker.Clear();
        }
        // Of two numbers of one shop only the first one has the key, as after a new reading.
        await db.Database.ExecuteSqlRawAsync("""
            update shop_products set fact_key = null where id in (
                select id from (select p.id, rank() over (partition by p.fact_key, i.read_on, i.shop_code order by p.id) r
                    from shop_products p join shop_items i on i.product_id = p.id where p.fact_key is not null) k where r > 1)
            """, ct);
        await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.FactsVersion, ShopFacts.Version), ct);
        return moved;
    }

    /// <summary>The customer says what it is. Null: what the title and its shops say counts again.</summary>
    public async Task<bool> ChooseAsync(long id, string? kind, CancellationToken ct)
    {
        if (await db.ShopProducts.SingleOrDefaultAsync(p => p.Id == id, ct) is not { } product)
            return false;
        (product.KindCode, product.KindChosen) = (kind ?? product.KindCode, kind is not null);
        await db.SaveChangesAsync(ct);
        await SortAsync([id], ct, undone: kind is null);
        return true;
    }

    /// <summary>Two products with the same facts and very different prices.</summary>
    /// <returns>The product that has all of it now, or <paramref name="id"/>. Null: these two were never a question.</returns>
    public async Task<long?> AnswerAsync(long id, long other, bool same, CancellationToken ct)
    {
        await using (var transaction = await ShopIngestor.BeginAsync(db, ct))
        {
            var two = await db.ShopProducts.Include(p => p.Items).Where(p => (p.Id == id || p.Id == other) && p.FactKey != null).OrderBy(p => p.Id).ToListAsync(ct);
            if (two is not [var older, var newer] || older.FactKey != newer.FactKey)
                return null;
            if (same)
            {
                older.Apart = [.. older.Apart.Union(newer.Apart).Where(a => a != older.Id && a != newer.Id)];
                await new ShopRepair(db).JoinAsync(older, newer, [.. newer.Items], ct);
                id = older.Id;
            }
            else
                (older.Apart, newer.Apart) = ([.. older.Apart.Append(newer.Id).Distinct()], [.. newer.Apart.Append(older.Id).Distinct()]);
            await db.SaveChangesAsync(ct);
            if (transaction is not null)
                await transaction.CommitAsync(ct);
        }
        db.ChangeTracker.Clear();
        if (same)
            await SortAsync([id], ct);
        return id;
    }

    /// <param name="undone">The kind that they have was chosen and does not count any more.</param>
    /// <returns>How many products got another kind.</returns>
    public async Task<int> SortAsync(IReadOnlyCollection<long> productIds, CancellationToken ct, bool undone = false)
    {
        var kinds = 0;
        await using var transaction = await ShopIngestor.BeginAsync(db, ct);
        var shops = await ShopFinder.LoadAsync(db, ct);
        var sells = (await db.Sources.AsNoTracking().ToListAsync(ct)).ToDictionary(s => s.Code, s => (s.ReaderRow ?? ShopSites.Find(s.Code))?.Sells);
        var chosen = await db.SiteKinds.AsNoTracking().ToDictionaryAsync(k => (k.SourceCode, k.SiteKind), k => k.KindCode, ct);
        var lists = (await db.ShopLists.AsNoTracking().ToListAsync(ct)).ToDictionary(l => (l.SourceCode, l.Key), l => l.KindCode);
        foreach (var product in await db.ShopProducts.Include(p => p.Items).Where(p => productIds.Contains(p.Id)).ToListAsync(ct))
        {
            var items = product.Items.OrderBy(i => i.Id).ToList();
            var moved = false;
            foreach (var item in items.Where(i => product.KindChosen || i.ReadOn is not (ShopItem.Typed or ShopItem.Saved)))
            {
                var list = item.ListKey is null ? null : lists.GetValueOrDefault((item.ReadOn, item.ListKey));
                var kind = product.KindChosen ? ShopKinds.Get(product.KindCode)
                    : undone && item.SiteKind is null ? ShopKinds.Of(item.ReadOn, null, item.Title, list, sells.GetValueOrDefault(item.ReadOn))
                    : KindOf(item, list, sells.GetValueOrDefault(item.ReadOn), item.SiteKind is { } site ? chosen.GetValueOrDefault((item.ReadOn, site)) : null);
                if (kind.Code != item.KindCode)
                {
                    (item.KindCode, moved) = (kind.Code, true);
                    if (item.SizeAmount is null && ShopSize.Of(item.Title, null, null, kind) is { } size)
                        (item.SizeAmount, item.SizeUnit) = (size.Amount, size.Unit);
                    ShopIngestor.SetUnitPrice(item);
                }
                item.Brand ??= ShopBrands.Of(null, item.Title, kind);
            }
            var before = product.KindCode;
            ShopIngestor.Describe(product, items, shops);
            if (product.KindCode != before)
                kinds++;
            var read = items.Where(i => i.ReadOn is not (SourceCodes.Pricechek or ShopItem.Typed)).ToList();
            if (moved)
                product.NameKey = read.Select(ShopRepair.NameKey).FirstOrDefault(k => k is not null);
            product.FactKey = read.Where(i => i.Compares && Single.Contains(i.Condition))
                .Select(i => ShopIdentity.FactKey(ShopKinds.Get(product.KindCode), i.Brand, ShopFacts.Read(i, product.KindCode), i.PriceFor, i.Title)).FirstOrDefault(k => k is not null);
        }
        await db.SaveChangesAsync(ct);
        if (transaction is not null)
            await transaction.CommitAsync(ct);
        return kinds;
    }

    /// <summary>
    /// With the category of the site as for a new reading. What was stored before version 0.8 has no category, and its kind came from one that was not
    /// kept: then a title only says something finer than that, or that the kind does not fit at all.
    /// </summary>
    private static ShopKind KindOf(ShopItem item, string? list, string[]? sells, string? chosen)
    {
        if (item.SiteKind is not null)
            return ShopKinds.Of(item.ReadOn, item.SiteKind, item.Title, list, sells, chosen);
        var now = ShopKinds.Get(item.KindCode);
        if (ShopKinds.IsNot(now, ShopText.Originals(item.Title)))
            now = ShopKinds.Get(ShopKinds.Other);
        var finer = ShopKinds.Of(item.ReadOn, null, item.Title, now.Code == ShopKinds.Other ? list : now.Code, sells);
        return now.Code == ShopKinds.Other || ShopKinds.WithDescendants(now.Code).Contains(finer.Code) ? finer : now;
    }
}
