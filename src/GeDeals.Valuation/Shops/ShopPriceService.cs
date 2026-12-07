using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

internal sealed class ShopPriceService(AppDbContext db, TimeProvider clock) : IShopPriceService
{
    private const int AtOnce = 500;
    /// <summary>The app can have been closed for so many days. What ended or got old before was judged then.</summary>
    private const int LongestPause = 30;
    private static readonly TimeSpan StockKept = TimeSpan.FromDays(2 * 365);

    public async Task RecalculateDueAsync(CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var (old, pause, stock) = (today.AddDays(-ShopQueries.CurrentDays), today.AddDays(-LongestPause), today.AddDays(-StockKept.Days));
        var cutOff = clock.GetUtcNow().AddDays(-LongestPause);
        var ids = await db.ShopItems.Where(i => (i.OfferUntil < today && i.OfferUntil >= pause) || (i.SeenOn < old && i.SeenOn >= pause)).Select(i => i.ProductId).Distinct().ToListAsync(ct);
        // The app was closed in the middle of a site: these were stored and not judged. One question for each, because together they were too slow for 500,000 goods.
        foreach (var run in await db.CollectionRuns.Where(r => r.Kind == RunKind.Shop && r.Status == RunStatus.Interrupted && r.StartedAt >= cutOff).Select(r => new { r.SourceCode, r.StartedAt, r.FinishedAt }).ToListAsync(ct))
            ids.AddRange(await db.ShopItems.Where(i => i.ReadOn == run.SourceCode && i.SeenAt >= run.StartedAt && i.SeenAt <= run.FinishedAt).Select(i => i.ProductId).Distinct().ToListAsync(ct));
        await RecalculateAsync(ids, ct);
        await new FindWriter(db, today).ForgetOldAsync(ct);
        await db.ShopStock.Where(s => s.Day < stock).ExecuteDeleteAsync(ct);
    }

    public async Task RecalculateAsync(IReadOnlyCollection<long>? productIds, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var goodPct = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.GoodPricePct;
        var ids = productIds ?? await db.ShopProducts.Where(p => p.Items.Any()).Select(p => p.Id).ToListAsync(ct);
        var kinds = productIds is null ? null : await db.ShopProducts.Where(p => productIds.Contains(p.Id)).Select(p => p.KindCode).Distinct().ToListAsync(ct);
        var middles = await MiddlesAsync(kinds, today, ct);
        var pieces = await PiecesAsync(kinds, today, ct);
        var shops = await db.Shops.AsNoTracking().ToDictionaryAsync(s => s.Code, ct);
        var finds = new FindWriter(db, today, pieces);

        foreach (var part in ids.Distinct().Order().Chunk(AtOnce))
        {
            // What is being stored at this moment is not judged by its old neighbours, and nobody waits for the other in a circle.
            await using var transaction = await ShopIngestor.BeginAsync(db, ct);
            var items = await db.ShopItems.Include(i => i.Product).Include(i => i.Shop).Where(i => part.Contains(i.ProductId)).ToListAsync(ct);
            var itemIds = items.ConvertAll(i => i.Id);
            var periods = (await db.ShopPrices.AsNoTracking().Where(p => itemIds.Contains(p.ItemId)).ToListAsync(ct)).ToLookup(p => p.ItemId);
            foreach (var product in items.GroupBy(i => i.ProductId))
            {
                // Sold out from the first look on: there was never a price to buy it for.
                var offers = product.Where(i => periods[i.Id].Any() && i.Compares && shops[i.ShopCode].Evidence && !i.IsTwin)
                    .Select(i => new ShopOffer(i, shops[i.ShopCode].OwnSourceCode == i.ReadOn, [.. periods[i.Id].OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id)])).ToList();
                foreach (var (id, judged) in ShopVerdicts.Judge(offers, today, goodPct, middles.GetValueOrDefault(product.First().Product!.KindCode), pieces.GetValueOrDefault(product.First().Product!.KindCode)))
                {
                    var item = offers.Find(o => o.Item.Id == id)!.Item;
                    (item.Verdict, item.Facts, item.CheckSize, item.Rank, item.RankPct) = (judged.Verdict, judged.Facts, judged.CheckSize, judged.Rank, judged.RankPct);
                }
                // Their prices are shown, and nothing is concluded from them.
                foreach (var item in product.Where(i => !i.Compares || !shops[i.ShopCode].Evidence || i.IsTwin))
                    (item.Verdict, item.Facts, item.CheckSize, item.Rank, item.RankPct) = (ShopVerdict.TooEarly, [], false, ShopVerdicts.RestRank, 0);
            }
            await db.SaveChangesAsync(ct);
            await finds.WriteAsync(part, ShopRow.Of(items, today), periods, ct);
            if (transaction is not null)
                await transaction.CommitAsync(ct);
            if (productIds is null)
                db.ChangeTracker.Clear(); // all products of all shops would stay in memory
        }
        if (productIds is null)
            await BuildFindsAsync(ct);
    }

    /// <summary>The rows of the goods of shops were just written, so here is the rest.</summary>
    private async Task BuildFindsAsync(CancellationToken ct)
    {
        await db.Finds.Where(f => f.ProductId != null && !db.ShopItems.Any(i => i.ProductId == f.ProductId && i.VariantOf != i.ExternalId)).ExecuteDeleteAsync(ct);
        await WriteListingsAsync(everything: true, ct);
        await db.Database.ExecuteSqlRawAsync("analyze finds", ct);
        await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.FindsVersion, FindWriter.Version), ct);
    }

    public Task WriteListingsAsync(bool everything, CancellationToken ct) => new FindWriter(db, TbilisiTime.Today(clock)).WriteListingsAsync(everything, ct);

    public async Task<bool> FindsAreOldAsync(CancellationToken ct) =>
        await db.Settings.AnyAsync(s => s.FindsVersion != FindWriter.Version || s.FindsVersion == null, ct) && (await db.ShopItems.AnyAsync(ct) || await db.Listings.AnyAsync(ct));

    /// <summary>
    /// The middle price of one piece in each kind, each thing once with its cheapest price (docs/PLAN_0.10.md, section 5.2). Not of "other" and of a kind with
    /// kinds below it: they hold every kind of thing, so their middle says nothing about one of them.
    /// </summary>
    private async Task<Dictionary<string, KindMiddle>> PiecesAsync(List<string>? kinds, DateOnly today, CancellationToken ct)
    {
        var prices = await db.ShopItems.Where(ShopQueries.Current(today)).Where(ShopQueries.NoTwin)
            .Where(i => i.ReadOn != ShopItem.Typed && i.PriceFor == PriceFor.Piece && !i.PriceFrom && i.AskedIn == null && i.Condition == ShopCondition.New && i.Shop!.Evidence
                && (kinds == null || kinds.Contains(i.Product!.KindCode)))
            .GroupBy(i => new { i.ProductId, i.Product!.KindCode }).Select(g => new { g.Key.KindCode, Price = g.Min(i => i.Price) }).ToListAsync(ct);
        return prices.GroupBy(p => p.KindCode).Where(g => g.Count() >= ShopVerdicts.FewestForFar && !ShopKinds.IsRest(g.Key))
            .ToDictionary(g => g.Key, g => new KindMiddle(MarketMath.Round(MarketMath.Median([.. g.Select(p => p.Price).Order()])), "piece", g.Count()));
    }

    /// <summary>
    /// For each kind whose things can be compared. Each thing counts once, with its cheapest price. The same brand, size and price at one shop is
    /// one thing too: ten tastes of one yogurt would be the middle of all yogurt.
    /// </summary>
    private async Task<Dictionary<string, KindMiddle>> MiddlesAsync(List<string>? kinds, DateOnly today, CancellationToken ct)
    {
        var compared = ShopKinds.All.Where(k => k is { Unit: not null, Mixed: false } && kinds?.Contains(k.Code) != false).ToDictionary(k => k.Code, k => k.Unit);
        var prices = await db.ShopItems.Where(ShopQueries.Current(today)).Where(ShopQueries.NoTwin)
            .Where(i => i.ReadOn != ShopItem.Typed && i.UnitPrice != null && !i.PriceFrom && i.AskedIn == null && i.Condition == ShopCondition.New && i.Shop!.Evidence && compared.Keys.Contains(i.Product!.KindCode))
            .Select(i => new { i.ProductId, i.Product!.KindCode, i.Unit, Price = i.UnitPrice!.Value, i.Brand, i.SizeAmount, i.ShopCode }).ToListAsync(ct);
        return prices.GroupBy(p => (p.ProductId, p.Unit)).Select(g => g.OrderBy(p => p.Price).ThenBy(p => p.ShopCode, StringComparer.Ordinal).First())
            .Where(p => p.Unit == compared[p.KindCode]).DistinctBy(p => p.Brand is null ? (object)p.ProductId : (ShopIdentity.Plain(p.Brand), p.SizeAmount, p.Price, p.ShopCode, p.KindCode))
            .GroupBy(p => p.KindCode).ToDictionary(g => g.Key, g => new KindMiddle(MarketMath.Round(MarketMath.Median([.. g.Select(p => p.Price).Order()])), compared[g.Key]!, g.Count()));
    }
}
