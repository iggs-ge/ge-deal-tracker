using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <param name="Joined">Products that are now a part of an older one.</param>
public sealed record ShopRepaired(int Kinds, int Sizes, int Brands, int Barcodes, int Joined);

/// <summary>
/// What the rules of version 0.8 change in goods that were stored before (docs/PLAN_0.8.md, section 3.1). Once, and by named rules only: most kinds
/// and many brands and sizes came from fields of the sites that were not kept, so nothing can be worked out from zero. No price, day or period changes,
/// and no product is taken apart.
/// </summary>
public sealed class ShopRepair(AppDbContext db)
{
    /// <returns>Null: it was done before.</returns>
    public async Task<ShopRepaired?> RunAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(ShopIngestor.OneAtATime, ct);
        var settings = await db.Settings.SingleAsync(ct);
        if (settings.ShopsRepaired)
            return null;
        settings.ShopsRepaired = true;
        // Its round has one day less, so that the pages of followed goods fit in. Only here, so a limit that the customer chooses later stays.
        await db.Sources.Where(s => s.Code == SourceCodes.Europroduct && s.DailyPageLimit == 30).ExecuteUpdateAsync(s => s.SetProperty(x => x.DailyPageLimit, 35), ct);
        // Version 0.7 asked it for three pages in a quarter, now it is up to 30 a day.
        await db.Sources.Where(s => s.Code == SourceCodes.Geostat && s.MinSecondsBetweenRequests < 5).ExecuteUpdateAsync(s => s.SetProperty(x => x.MinSecondsBetweenRequests, 5), ct);

        var shops = await ShopFinder.LoadAsync(db, ct);
        var lists = (await db.ShopLists.AsNoTracking().ToListAsync(ct)).ToDictionary(l => (l.SourceCode, l.Key), l => l.KindCode);
        var items = await db.ShopItems.Include(i => i.Product).OrderBy(i => i.Id).ToListAsync(ct);
        var (kinds, sizes, brands, barcodes) = (0, 0, 0, 0);
        var changed = new HashSet<ShopItem>();
        void Count(ref int number, ShopItem item)
        {
            number++;
            changed.Add(item);
        }

        foreach (var item in items.Where(i => i.ReadOn != ShopItem.Typed))
        {
            var list = item.ListKey is null ? null : lists.GetValueOrDefault((item.ReadOn, item.ListKey));
            if (item.ReadOn != ShopItem.Saved && KindOf(item, list) is var kind && kind != item.KindCode)
            {
                item.KindCode = kind;
                Count(ref kinds, item);
            }
            if (SizeOf(item) is var size && (size?.Amount, size?.Unit) != (item.SizeAmount, item.SizeUnit))
            {
                (item.SizeAmount, item.SizeUnit) = (size?.Amount, size?.Unit);
                Count(ref sizes, item);
            }
            if (item.Barcode is { Length: 8 } && item.Barcode == item.MakerCode)
            {
                item.Barcode = null;
                Count(ref barcodes, item);
            }
            if (ShopBrands.Repaired(item) is var brand && brand != item.Brand)
            {
                item.Brand = brand;
                Count(ref brands, item);
            }
        }
        await db.SaveChangesAsync(ct);
        var others = await ShopBrands.OfOtherSitesAsync(db, ct);
        foreach (var item in items.Where(i => i.Brand is null && ShopBrands.SitesWithMarks.Contains(i.ReadOn)))
            if (ShopBrands.OfMarked(item.Title, ShopKinds.Get(item.KindCode), others) is { } brand)
            {
                item.Brand = brand;
                Count(ref brands, item);
            }
        foreach (var item in items)
            ShopIngestor.SetUnitPrice(item); // also for cheese whose price is for 100 g, where no other fact changes

        var products = items.GroupBy(i => i.Product!).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var product in changed.Select(i => i.Product!).Distinct())
            SetKeys(product, products[product]);
        await db.SaveChangesAsync(ct);
        var joined = await JoinAsync(products, changed, shops, ct);
        foreach (var product in products.Keys)
            ShopIngestor.Describe(product, await db.ShopItems.Where(i => i.ProductId == product.Id).OrderBy(i => i.Id).ToListAsync(ct), shops);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(kinds, sizes, brands, barcodes, joined);
    }

    /// <summary>A kind stays when a title or a category of this site can say it.</summary>
    private static string KindOf(ShopItem item, string? list) =>
        item.KindCode == ShopKinds.Other ? list ?? ShopKinds.Other
            : ShopKinds.IsSold(item.ReadOn, list, item.KindCode) ? item.KindCode
            : ShopKinds.Of(item.ReadOn, null, item.Title, list).Code;

    /// <summary>A size that the title does not say came from a field of the site, and stays. So does one that the new rules read as before.</summary>
    private static ShopAmount? SizeOf(ShopItem item)
    {
        var known = item is { SizeAmount: { } amount, SizeUnit: { } unit } ? new ShopAmount(amount, unit) : (ShopAmount?)null;
        return known is not null && ShopSize.Parse(item.Title) is not null ? ShopSize.Of(item.Title, null, null, ShopKinds.Get(item.KindCode)) : known;
    }

    /// <summary>They were made of the facts that were wrong.</summary>
    private static void SetKeys(ShopProduct product, List<ShopItem> items)
    {
        if (product.Barcode is not null && !items.Exists(i => i.Barcode == product.Barcode))
            product.Barcode = null;
        var read = items.Where(i => i.ReadOn is not (SourceCodes.Pricechek or ShopItem.Typed)).ToList();
        if (product.CodeKey?.StartsWith(SourceCodes.Pricechek + ":", StringComparison.Ordinal) != true && !read.Exists(i => ShopIdentity.CodeKey(i.Brand, i.MakerCode) == product.CodeKey))
            product.CodeKey = null; // the next reading finds it again
        product.NameKey = read.Select(NameKey).FirstOrDefault(k => k is not null);
    }

    internal static string? NameKey(ShopItem i) =>
        ShopIdentity.NameKey(ShopKinds.Get(i.KindCode), i.Brand, i is { SizeAmount: { } amount, SizeUnit: { } unit } ? new(amount, unit) : null, i.PriceFor, i.Title);

    /// <summary>The same rules as for a new reading: a name that stands for exactly one other product, or the same words on the site of the shop and on ekalata.gov.ge.</summary>
    private async Task<int> JoinAsync(Dictionary<ShopProduct, List<ShopItem>> products, HashSet<ShopItem> changed, ShopFinder shops, CancellationToken ct)
    {
        var joined = 0;
        var byName = products.Keys.Where(p => p.NameKey is not null).GroupBy(p => p.NameKey!).ToDictionary(g => g.Key, g => g.ToList());
        var byShop = products.Values.SelectMany(i => i).Where(i => i.SizeAmount is not null).ToLookup(i => (i.ShopCode, i.KindCode, i.SizeAmount, i.SizeUnit));
        bool BothSites(ShopItem one, ShopItem other) =>
            shops.Get(one.ShopCode).OwnSourceCode is { } own and not SourceCodes.Ekalata
            && ((one.ReadOn == own && other.ReadOn == SourceCodes.Ekalata) || (one.ReadOn == SourceCodes.Ekalata && other.ReadOn == own));
        // Two numbers of one shop with one name are two things, as they are for a new reading.
        bool Fit(ShopProduct one, ShopProduct other) => one != other && (one.Barcode is null || other.Barcode is null)
            && (one.CodeKey is null || other.CodeKey is null) && !products[one].Exists(a => products[other].Exists(b => (a.ReadOn, a.ShopCode) == (b.ReadOn, b.ShopCode)));

        foreach (var item in products.Values.SelectMany(i => i).OrderBy(i => i.Id).ToList())
        {
            var product = item.Product!;
            var sameWords = byShop[(item.ShopCode, item.KindCode, item.SizeAmount, item.SizeUnit)].Where(i => i != item && ShopIngestor.SaysTheSame(i, item)).ToList();
            var same = changed.Contains(item) && product.NameKey is { } name && byName[name].FindAll(p => products.ContainsKey(p) && p != product) is [var named] && Fit(product, named) ? named
                : !sameWords.Exists(i => i.ReadOn == item.ReadOn) && sameWords.Where(i => BothSites(i, item)).Select(i => i.Product!).Distinct().ToList() is [var there] && Fit(product, there) ? there : null;
            if (same is null)
                continue;
            var (older, newer) = product.Id < same.Id ? (product, same) : (same, product);
            await JoinAsync(older, newer, products[newer], ct);
            products[older].AddRange(products[newer]);
            products.Remove(newer);
            joined++;
        }
        return joined;
    }

    internal async Task JoinAsync(ShopProduct older, ShopProduct newer, List<ShopItem> items, CancellationToken ct)
    {
        foreach (var item in items)
            (item.Product, item.ProductId) = (older, older.Id);
        var (barcode, codeKey, nameKey) = (older.Barcode ?? newer.Barcode, older.CodeKey ?? newer.CodeKey, older.NameKey ?? newer.NameKey);
        older.ForWhom ??= newer.ForWhom;
        await db.SaveChangesAsync(ct);
        foreach (var target in await db.ShopTargets.Where(t => t.ProductId == newer.Id).OrderBy(t => t.Id).ToListAsync(ct))
        {
            if (await db.ShopTargets.OrderBy(t => t.Id).FirstOrDefaultAsync(t => t.ProductId == older.Id && t.ShopCode == target.ShopCode && t.SizeName == target.SizeName, ct) is not { } twin)
                target.ProductId = older.Id;
            else
            {
                // The older line stays, whichever product it was made for.
                db.Remove(twin.Id < target.Id ? target : twin);
                if (target.Id < twin.Id)
                    target.ProductId = older.Id;
            }
            await db.SaveChangesAsync(ct);
        }
        await db.Flips.Where(f => f.ShopProductId == newer.Id).ExecuteUpdateAsync(s => s.SetProperty(f => f.ShopProductId, older.Id), ct);
        // What the owner said about the newer one in "Same product?" stays true of the product that has it now: its rows go with it.
        await db.Database.ExecuteSqlAsync($"""
            insert into shop_not_same (product_a, product_b, said_at, skip_until)
            select least(o, {older.Id}), greatest(o, {older.Id}), s.said_at, s.skip_until
            from (select case when product_a = {newer.Id} then product_b else product_a end o, said_at, skip_until from shop_not_same
                where (product_a = {newer.Id} or product_b = {newer.Id})) s
            where s.o <> {older.Id}
            on conflict do nothing
            """, ct);
        // And so do his answers of "Same in the USA?" (docs/PLAN_0.11.md, section 10). An answer of the product that stays wins.
        await db.Database.ExecuteSqlAsync($"""
            insert into market_pairs (product_id, us_key, answer, said_at, skip_until, reason)
            select {older.Id}, us_key, answer, said_at, skip_until, reason from market_pairs where product_id = {newer.Id}
            on conflict do nothing
            """, ct);
        // The owner's "Look in the USA" and the weight and box he chose would go with the product: they move (docs/PLAN_0.11.md, section 10).
        var kept = await db.AbroadSearches.Where(s => s.ProductId == older.Id).ToListAsync(ct);
        foreach (var search in await db.AbroadSearches.Where(s => s.ProductId == newer.Id).OrderBy(s => s.Id).ToListAsync(ct))
        {
            if (kept.Find(k => k.SourceCode == search.SourceCode) is { } twin)
            {
                if (twin.WeightKg is null && twin.BoxCm is null)
                    (twin.WeightKg, twin.BoxCm) = (search.WeightKg, search.BoxCm);
                // A line of the ideas goes when the product is no idea any more: the owner's own line, with what he chose, takes its place.
                if (twin.MadeBy == SearchMadeBy.Ideas && search.MadeBy != SearchMadeBy.Ideas)
                    (twin.MadeBy, twin.Conditions, twin.MaxUsd, twin.Paused) = (search.MadeBy, search.Conditions, search.MaxUsd, search.Paused);
                db.Remove(search);
            }
            else
            {
                search.ProductId = older.Id;
                kept.Add(search);
            }
        }
        await db.SaveChangesAsync(ct);
        db.Remove(newer);
        await db.SaveChangesAsync(ct); // before its keys go to the other one: they are unique
        (older.Barcode, older.CodeKey, older.NameKey) = (barcode, codeKey, nameKey);
        await db.SaveChangesAsync(ct);
    }
}
