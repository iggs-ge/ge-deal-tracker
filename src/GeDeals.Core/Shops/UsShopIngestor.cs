using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>What one page of a US shop changed.</summary>
public sealed record UsStored(int Seen, int New, int Changed, int LeftOut);

/// <summary>
/// Keeps the products of a US shop page in us_items and us_prices, in dollars (docs/PLAN_0.14.md, sections 5.2 and 5.3). It never touches a Georgian table:
/// no shop, shop item, price, product, find, list, verdict or disappearance comes from here.
/// </summary>
public sealed partial class UsShopIngestor(AppDbContext db)
{
    /// <summary>One page, as one batch: an upsert by (source, id), and a price period only when the price, the old price or "from" changes.</summary>
    /// <param name="usdRate">GEL for a dollar, only to judge the kind (a device costs at least so much). Never stored.</param>
    /// <param name="leftOutKinds">Kinds the owner left out: their items are not stored.</param>
    public async Task<UsStored> ApplyAsync(
        string sourceCode, string baseUrl, bool shopSellsUsed, IReadOnlyList<UsDraft> drafts, decimal? usdRate, IReadOnlyCollection<string> leftOutKinds,
        DateTimeOffset now, CancellationToken ct)
    {
        var today = TbilisiTime.DayOf(now);
        var unique = drafts.DistinctBy(d => d.ExternalId).ToList();
        var ids = unique.ConvertAll(d => d.ExternalId);
        var items = await db.UsItems.Where(i => i.SourceCode == sourceCode && ids.Contains(i.ExternalId)).ToDictionaryAsync(i => i.ExternalId, ct);
        var itemIds = items.Values.Select(i => i.Id).ToList();
        var lastPrices = (await db.UsPrices.Where(p => itemIds.Contains(p.UsItemId)).ToListAsync(ct))
            .GroupBy(p => p.UsItemId).ToDictionary(g => g.Key, g => g.MaxBy(p => p.Id)!);
        var (added, changed, leftOut) = (new List<(UsItem Item, UsDraft Draft)>(), 0, 0);
        foreach (var draft in unique)
        {
            var read = Read(draft, shopSellsUsed, usdRate);
            if (leftOutKinds.Count > 0 && ShopKinds.WithDescendants(read.Kind.Code) is var below && leftOutKinds.Any(below.Contains))
            {
                leftOut++;
                continue;
            }
            if (!items.TryGetValue(draft.ExternalId, out var item))
            {
                item = new UsItem
                {
                    SourceCode = sourceCode, ExternalId = draft.ExternalId, Url = baseUrl + "/products/" + Uri.EscapeDataString(draft.Handle), Title = draft.Title,
                    KindCode = read.Kind.Code, FirstSeenAt = now,
                };
                db.UsItems.Add(item);
                added.Add((item, draft));
            }
            else if (item.PriceUsd != draft.Price || item.OldUsd != draft.Old || item.PriceFrom != draft.From)
            {
                changed++;
                db.UsPrices.Add(Period(item.Id, draft, now));
            }
            else if (lastPrices.GetValueOrDefault(item.Id) is { } last && last.LastDay < today)
                last.LastDay = today;
            (item.Title, item.Url, item.Brand, item.SiteKind, item.KindCode, item.Sku) =
                (draft.Title, baseUrl + "/products/" + Uri.EscapeDataString(draft.Handle), read.Brand, draft.ProductType, read.Kind.Code, draft.Sku);
            (item.DeviceKey, item.MakerKey, item.LegoSet, item.Condition, item.Grams) = (read.DeviceKey, read.MakerKey, read.LegoSet, read.Condition, draft.Grams);
            (item.PriceUsd, item.OldUsd, item.PriceFrom, item.InStock) = (draft.Price, draft.Old, draft.From, draft.InStock);
            (item.SeenAt, item.SeenOn, item.GoneOn) = (now, today, null);
        }
        await db.SaveChangesAsync(ct);
        foreach (var (item, draft) in added)
            db.UsPrices.Add(Period(item.Id, draft, now));
        await db.SaveChangesAsync(ct);
        return new(unique.Count - leftOut, added.Count, changed, leftOut);
    }

    private static UsPrice Period(long item, UsDraft draft, DateTimeOffset now) => new()
    {
        UsItemId = item, PriceUsd = draft.Price, OldUsd = draft.Old, PriceFrom = draft.From, FirstSeenAt = now, FirstDay = TbilisiTime.DayOf(now), LastDay = TbilisiTime.DayOf(now),
    };

    /// <summary>What the words of one product say, without a question to the database.</summary>
    public sealed record Facts(ShopKind Kind, string? Brand, AbroadCondition Condition, string? DeviceKey, string? MakerKey, string? LegoSet);

    public static Facts Read(UsDraft draft, bool shopSellsUsed, decimal? usdRate)
    {
        // The price in lari only helps to judge the kind: a phone case is no phone. A "from" price says nothing about one piece.
        decimal? gel = usdRate is > 0 && !draft.From ? draft.Price * usdRate : null;
        var kind = ShopKinds.Judge(null, draft.ProductType, draft.Title, price: gel).Kind;
        var brand = ShopBrands.Of(draft.Vendor, draft.Title, kind);
        var condition = UsConditions.Of(draft.Title, draft.ProductType, draft.Tags, shopSellsUsed);
        var isNew = condition == AbroadCondition.New;
        // A maker code counts only where the shop's vendor is the brand itself (docs/PLAN_0.14.md, section 7.1).
        var vendorIsBrand = brand is not null && draft.Vendor is not null && ShopIdentity.Plain(draft.Vendor) == ShopIdentity.Plain(brand);
        return new(kind, brand, condition, isNew ? ShopModels.Of(kind.Code, brand, draft.Title)?.Key : null,
            isNew && vendorIsBrand ? ShopIdentity.CodeKey(brand, draft.Sku) : null, isNew ? LegoSet(draft) : null);
    }

    /// <summary>
    /// A set number of 4 to 7 digits where the title or the vendor names LEGO: in the title, else the whole sku.
    /// A year (1990 to 2035) is passed over when the title has another number: "Advent Calendar 2024 75395" is 75395.
    /// </summary>
    public static string? LegoSet(UsDraft draft)
    {
        var lego = Lego().IsMatch(draft.Title) || (draft.Vendor is { } vendor && Lego().IsMatch(vendor));
        if (!lego)
            return null;
        var numbers = SetNumber().Matches(draft.Title).Select(m => m.Value).ToList();
        return numbers.FirstOrDefault(n => n.Length != 4 || int.Parse(n) is < 1990 or > 2035) ?? numbers.FirstOrDefault()
            ?? (draft.Sku is { } sku && WholeSet().IsMatch(sku.Trim()) ? sku.Trim() : null);
    }

    /// <summary>Items not seen for <see cref="UsShops.KeptDays"/> days go with their prices, so that the disk stays bounded. Only US rows.</summary>
    public static Task<int> DeleteOldAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var before = today.AddDays(-UsShops.KeptDays);
        return db.UsItems.Where(i => i.SeenOn < before).ExecuteDeleteAsync(ct);
    }

    [GeneratedRegex(@"\blego\b", RegexOptions.IgnoreCase)]
    private static partial Regex Lego();

    [GeneratedRegex(@"(?<![\d.,])\d{4,7}(?![\d.,]|\s*(?:pcs|pieces|pc)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex SetNumber();

    [GeneratedRegex(@"^\d{4,7}$")]
    private static partial Regex WholeSet();
}
