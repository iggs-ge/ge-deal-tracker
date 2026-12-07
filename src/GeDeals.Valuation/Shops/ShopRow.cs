using System.Linq.Expressions;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>A product with all its prices.</summary>
/// <param name="Main">One for each shop, current ones only, the cheapest first.</param>
internal sealed record ShopRow(ShopProduct Product, List<ShopItem> Items, List<ShopItem> Main, DateOnly Today)
{
    public ShopKind Kind { get; } = ShopKinds.Get(Product.KindCode);

    public static async Task<List<ShopRow>> LoadAsync(AppDbContext db, Expression<Func<ShopProduct, bool>> where, DateOnly today, CancellationToken ct) =>
        // A thing whose variants stand beside it is not shown.
        [.. (await db.ShopProducts.AsNoTracking().Include(p => p.Items.Where(i => i.VariantOf != i.ExternalId && (!i.LeftOut || i.CheckedPrice != null))).ThenInclude(i => i.Shop).Where(where).Where(p => p.Items.Any(i => i.VariantOf != i.ExternalId && (!i.LeftOut || i.CheckedPrice != null))).OrderBy(p => p.Id).ToListAsync(ct))
            .Select(p => new ShopRow(p, p.Items, ShopVerdicts.OnePerShop(p.Items, i => i, IsOwnSite, today), today))];

    /// <param name="items">All of some products, with product and shop.</param>
    public static IEnumerable<ShopRow> Of(IEnumerable<ShopItem> items, DateOnly today) =>
        items.Where(i => i.VariantOf != i.ExternalId && !i.IsTwin).OrderBy(i => i.Id).GroupBy(i => i.Product!).Select(g => new ShopRow(g.Key, [.. g], ShopVerdicts.OnePerShop([.. g], i => i, IsOwnSite, today), today));

    public static bool IsOwnSite(ShopItem item) => item.Shop!.OwnSourceCode == item.ReadOn;

    /// <summary>
    /// The item has the barcode or the code of the maker of its product itself, so it was joined by it and not by its title or facts. The number of a
    /// product on pricechek.ge says only that this site put them together. Niches and "Spend my budget" use this one rule.
    /// </summary>
    public static bool Sure(ShopProduct product, ShopItem item) =>
        (product.Barcode is not null && item.Barcode == product.Barcode)
        || (product.CodeKey is { } code && !code.StartsWith(SourceCodes.Pricechek + ":", StringComparison.Ordinal) && ShopIdentity.CodeKey(item.Brand, item.MakerCode) == code);

    /// <summary>The one to show: a price that counts before others, then what the customer typed, then the newest of those that are not current.</summary>
    public ShopItem? Best(Func<ShopItem, bool> fits) => Items.Where(fits).OrderBy(Tier).ThenByDescending(i => Tier(i) < 4 ? default : i.SeenOn).ThenBy(i => i.Price).ThenBy(i => i.Id).FirstOrDefault();

    /// <summary>The title was typed by name. A price typed on the page of a product has the title of a site.</summary>
    public bool IsOwnWords(ShopItem item) => item.ReadOn == ShopItem.Typed && !Items.Exists(i => i.ReadOn != ShopItem.Typed && i.Title == item.Title);

    private int Tier(ShopItem item) =>
        item.StateOf(Today) != ShopState.Current ? 4
            : Main.Contains(item) ? item.Verdict == ShopVerdict.CheckFirst ? 1 : 0
            : item.ReadOn == ShopItem.Typed ? 2 : 3;

    /// <summary>From the cheapest shop to the next one, for somebody who wants to sell it on. Not computed from a doubt, or from a shop that allows private use only.</summary>
    public (ShopItem Cheapest, ShopItem Next)? Resell() => ResellState() == ShopResellState.Ok ? (Sellable[0], Sellable[1]) : null;

    /// <summary>A buyer can perhaps go to the cheaper shop with the question, so the others say nothing until it is clear.</summary>
    public ShopResellState ResellState() =>
        Main.Exists(i => i.Verdict == ShopVerdict.CheckFirst && !i.IsFarFromKind && (Sellable.Count < 2 || (i.PriceFor == Sellable[0].PriceFor && i.Price < Sellable[0].Price))) ? ShopResellState.Question
            : Sellable.Count >= 2 ? ShopResellState.Ok
            : Main.Count >= 2 && Main.Exists(i => i.Shop!.PrivateUse) ? ShopResellState.PrivateUse
            : ShopResellState.OneShop;

    /// <summary>In the unit that most shops use: a box is not sold against one square metre.</summary>
    internal List<ShopItem> Sellable => field ??= Main.Where(i => i.Verdict != ShopVerdict.CheckFirst && i.Compares && i.Shop is { PrivateUse: false, Evidence: true })
        .GroupBy(i => i.PriceFor).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault()?.ToList() ?? [];
}
