using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>"Save this page" for one product of a shop (docs/TECHNICAL_SHOPS.md, section 11.2). Nothing here asks a site.</summary>
internal sealed class ShopPageImporter(AppDbContext db, TimeProvider clock) : IShopPageImportService
{
    /// <summary>Their price can be for a piece, a square metre or a package, and the standard data does not say it.</summary>
    private static readonly IReadOnlySet<string> Building = ShopKinds.WithDescendants("tools-building");

    public async Task<ShopPageResult> ImportAsync(ShopPageInputDto input, CancellationToken ct)
    {
        var page = PublicAddress.Parse(input.Url) ?? throw new ArgumentException("Not the address of a shop.", nameof(input));
        var rule = ShopRules.Of(page);
        if (rule is ShopRule.Forbidden or ShopRule.Refused or ShopRule.SecondHand)
            return ShopPageResult.Not(rule switch { ShopRule.Forbidden => "forbidden", ShopRule.Refused => "refused", _ => "secondHand" });
        var (product, problem) = StandardProduct.Read(page, input.Items, input.Meta, input.Shown);
        if (product is null)
            return ShopPageResult.Not(problem!);

        // As the database stores it.
        var now = clock.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        var kind = ShopKinds.Find(input.KindCode) ?? ShopKinds.Of(null, product.Category, product.Title);
        var priceFor = input.PriceFor ?? (Building.Contains(kind.Code) || MayBeByWeight(kind, product.Title) ? null : PriceFor.Piece);
        var shops = await ShopFinder.LoadAsync(db, ct);
        var isNew = shops.Known(null, null, page) is null;
        if (input.Store && (input.KindCode is null || input.PriceFor is null))
            return ShopPageResult.Not("notAnswered");
        if (input.Store && isNew && !input.RulesSeen)
            return ShopPageResult.Not("rulesNotSeen");

        // The first look is the same work, taken back: what the customer sees is what will be stored.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var shop = shops.Find(null, null, page);
        shop.PrivateUse |= rule == ShopRule.PrivateUse;
        if (input.RulesSeen)
            shop.RulesSeenAt ??= now;
        await db.SaveChangesAsync(ct);
        var address = PublicAddress.WithoutCampaign(PublicAddress.Clean(input.Url)!);
        var stored = await new ShopIngestor(db).ApplyAsync(ShopItem.Saved, null,
        [
            new(address, product.Title, product.Price, priceFor ?? PriceFor.Piece)
            {
                ShopCode = shop.Code, Url = address, KindCode = kind.Code, Brand = product.Brand, Barcode = product.Barcode, MakerCode = product.MakerCode,
                Place = ShopPlace.Saved, Stock = product.Stock,
            },
        ], now, ct);
        if (stored.Skipped > 0)
            return ShopPageResult.Not("notKept");
        var item = await db.ShopItems.Include(i => i.Product).SingleAsync(i => i.ReadOn == ShopItem.Saved && i.ExternalId == address, ct);
        if (input.Store)
            await transaction.CommitAsync(ct);
        else
            await transaction.RollbackAsync(ct);

        var known = input.Store || await db.ShopProducts.AnyAsync(p => p.Id == item.ProductId, ct);
        return new(new ShopPageDto(
            input.Store, shop.Name, isNew, shop.PrivateUse, ShopNames.Display(item.Product!, item.Title), item.Title, item.Brand, item.Barcode, item.MakerCode,
            item.SizeAmount, item.SizeUnit, item.Price, priceFor, kind.Code, kind.Name, known ? item.ProductId : null), null, input.Store ? stored.ProductIds : []);
    }

    /// <summary>Cheese without a size in its name is often sold by the kilo. What was not recognised can be cheese too.</summary>
    private static bool MayBeByWeight(ShopKind kind, string title) =>
        (kind.Unit is ShopSize.Kilo or ShopSize.Litre || kind.Code == ShopKinds.Other) && ShopSize.Parse(title) is null;
}
