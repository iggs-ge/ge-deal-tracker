using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Abroad;

/// <summary>What every answer about offers abroad needs: the settings, the markets abroad that are on, the time and the dollar rate.</summary>
public sealed record AbroadNow(AppSettings Settings, List<string> Markets, DateTimeOffset At, DateOnly Day, UsdRate? Rate);

/// <summary>An offer that may be shown, with its landed price, as the rules see it.</summary>
public sealed record HeldOffer(AbroadOffer Row, AbroadOfferDto Dto, PairOffer Pair, AbroadSourceInfo Info);

/// <summary>
/// Which offer abroad points to which Georgian product (docs/PLAN_0.11.md, section 7.1), for the pages of pairs and for the ideas from the USA (section 8).
/// Nothing joins an offer into a product, and nothing here writes.
/// </summary>
public static class AbroadPairing
{
    public static async Task<AbroadNow> NowAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;
        var at = clock.GetUtcNow();
        var day = TbilisiTime.DayOf(at);
        return new(settings, [.. AbroadCatalog.Markets.Where(m => !m.Home && settings.Markets.Contains(m.Code)).Select(m => m.Code)], at, day,
            await AbroadShown.RateAsync(db, day, ct));
    }

    public static IQueryable<AbroadOffer> Shown(AppDbContext db, AbroadNow now)
    {
        var (markets, at) = (now.Markets, now.At);
        return db.AbroadOffers.AsNoTracking().Where(o => markets.Contains(o.Market) && o.ShowUntil > at && (o.EndsAt == null || o.EndsAt > at));
    }

    /// <summary>One copy of each offer (two lines can find one item), the first in the source's order, each with its landed price.</summary>
    public static async Task<List<HeldOffer>> HeldAsync(AppDbContext db, AbroadNow now, IQueryable<AbroadOffer> offers, CancellationToken ct, Func<AbroadOffer, int>? first = null)
    {
        var rows = (await offers.ToListAsync(ct)).Where(o => AbroadShown.MayShow(o, now.At) && AbroadCatalog.Find(o.SourceCode) is not null)
            .OrderBy(o => first?.Invoke(o) ?? 0).ThenBy(o => o.SearchId ?? 0).ThenBy(o => o.SourceRank ?? int.MaxValue).ThenBy(o => o.Id)
            .DistinctBy(o => (o.SourceCode, o.ExternalId)).ToList();
        var searches = await AbroadShown.SearchesAsync(db, rows, ct);
        return rows.ConvertAll(o =>
        {
            var dto = AbroadShown.Line(o, searches.GetValueOrDefault(o.SearchId ?? 0), now.Settings.Import, now.Rate, now.Day);
            var info = AbroadCatalog.Find(o.SourceCode)!;
            return new HeldOffer(o, dto, new PairOffer(info.Name, info.PairsByCodes, o.Title, o.Condition, o.KindCode, AbroadMatch.BrandOf(o.Title, o.KindCode), o.DeviceKey, o.Gtin13,
                o.MakerKey, o.UsKey, AbroadMatch.OwnKeyOf(o.UsKey, o.SourceCode, o.ExternalId), dto.LandedResellGel), info);
        });
    }

    /// <summary>
    /// How this offer belongs to the product, or null: by codes of a shop (Careful), by the owner's "Same" (Normal), or proposed. "Not the same" and a skip
    /// that has not run out end a proposal; "Not the same" also ends what a "Same" of the whole model would pair.
    /// </summary>
    public static AbroadLineDto? Match(HeldOffer offer, PairSide product, IReadOnlyCollection<MarketPair> answers, DateOnly day)
    {
        if (AbroadMatch.Never(offer.Pair, product) is not null)
            return null;
        if (offer.Info.PairsByCodes)
            return AbroadMatch.ByCode(offer.Pair, product) is { } way
                ? new(offer.Dto, way, null, way == PairWay.Barcode ? $"By {offer.Info.Name}'s barcode {offer.Row.Gtin13}" : $"By {offer.Info.Name}'s maker and model number ({offer.Row.MakerKey})",
                    offer.Row.UsKey, null)
                : null;
        if (answers.Any(a => a.Answer == PairAnswer.NotSame && a.SkipUntil is null && AbroadMatch.Applies(a.UsKey, offer.Pair)))
            return null;
        if (answers.Where(a => a.Answer == PairAnswer.Same && AbroadMatch.Applies(a.UsKey, offer.Pair)).OrderBy(a => a.SaidAt).FirstOrDefault() is { } same)
            return new(offer.Dto, PairWay.Said, Enum.TryParse<PairReason>(same.Reason, out var why) ? why : null, "You said it is the same", same.UsKey, same.SaidAt);
        if (AbroadMatch.Propose(offer.Pair, product) is not { } proposal || Skipped(answers, proposal.AnswerKey, day))
            return null;
        return new(offer.Dto, PairWay.Proposed, proposal.Reason, proposal.Why, proposal.AnswerKey, null);
    }

    private static bool Skipped(IEnumerable<MarketPair> answers, string key, DateOnly day) =>
        answers.Any(a => a.UsKey == key && a.Answer == PairAnswer.NotSame && (a.SkipUntil is null || a.SkipUntil > day));

    /// <summary>The offers that an answer of one of these keys can be about: by their US identity, their own identity, their barcode or their model.</summary>
    public static IQueryable<AbroadOffer> WithKeys(IQueryable<AbroadOffer> offers, List<string> keys) =>
        offers.Where(o => keys.Contains(o.UsKey) || keys.Contains(o.SourceCode + ":" + o.ExternalId)
            || (o.Gtin13 != null && keys.Contains(AbroadMatch.GtinKey + o.Gtin13)) || (o.DeviceKey != null && keys.Contains(AbroadMatch.DeviceKeyPrefix + o.DeviceKey)));

    /// <summary>
    /// Per source whose offers may be used beyond display (eBay, not Best Buy: docs/PLAN_0.11.md, section 6.3): its offers that may be shown now and that the
    /// owner said are the same as a Georgian product, each counted once (docs/PLAN_0.11.md, section 9). "Not the same" ends it, as on the product page.
    /// </summary>
    public static async Task<Dictionary<string, int>> PairedAsync(AppDbContext db, AbroadNow now, CancellationToken ct)
    {
        var sources = ImportIdeas.Sources(now);
        var same = await db.MarketPairs.AsNoTracking().Where(p => p.Answer == PairAnswer.Same).Select(p => new { p.ProductId, p.UsKey }).ToListAsync(ct);
        if (sources.Count == 0 || same.Count == 0)
            return [];
        var held = await HeldAsync(db, now, WithKeys(Shown(db, now).Where(o => sources.Contains(o.SourceCode)), [.. same.Select(p => p.UsKey).Distinct()]), ct);
        var ids = same.Select(p => p.ProductId).Distinct().ToList();
        var answers = (await db.MarketPairs.AsNoTracking().Where(p => ids.Contains(p.ProductId)).ToListAsync(ct)).ToLookup(p => p.ProductId);
        var sides = await SidesAsync(db, ids, now.Day, ct);
        return held.Where(h => sides.Any(s => Match(h, s.Value.Side, [.. answers[s.Key]], now.Day) is { Way: PairWay.Said }))
            .GroupBy(h => h.Row.SourceCode).ToDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>"apple|phones|15|memory=128" → "apple|phones|15|": the whole model.</summary>
    public static string ModelOf(string key) => key[..(key.LastIndexOf('|') + 1)];

    /// <summary>
    /// Products as the rules see them, with their current new prices in shops: each shop's own title, the cheapest first. Barcodes of the product and of all
    /// its current items. A product without a current price keeps the titles of its items, and has no price.
    /// </summary>
    public static async Task<Dictionary<long, (PairSide Side, PairProductDto Product)>> SidesAsync(AppDbContext db, List<long> ids, DateOnly day, CancellationToken ct)
    {
        var products = await db.ShopProducts.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.KindCode, p.Brand, p.Condition, p.ModelKey, p.DeviceKey, p.Barcode }).ToListAsync(ct);
        var items = await db.ShopItems.AsNoTracking().Where(ShopQueries.Current(day))
            .Where(i => ids.Contains(i.ProductId) && !i.LeftOut && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && i.Condition == ShopCondition.New && i.Price > 0
                && !i.PriceFrom && i.AskedIn == null && i.PriceFor != PriceFor.NotSaid)
            .Select(i => new { i.Id, i.ProductId, i.ShopCode, ShopName = i.Shop!.Name, i.Title, i.Price, i.SeenAt, i.Barcode }).ToListAsync(ct);
        var current = items.ToLookup(i => i.ProductId);
        var without = products.Where(p => !current.Contains(p.Id)).Select(p => p.Id).ToList();
        var titles = (await db.ShopItems.AsNoTracking().Where(i => without.Contains(i.ProductId) && !i.LeftOut).Select(i => new { i.ProductId, i.Title, i.Barcode }).ToListAsync(ct))
            .ToLookup(i => i.ProductId);
        return products.ToDictionary(p => p.Id, p =>
        {
            var prices = current[p.Id].OrderBy(i => i.Price).ThenBy(i => i.Id).ToList();
            var cheapest = prices.DistinctBy(i => i.ShopCode).ToList();
            var barcodes = prices.Select(i => i.Barcode).Concat(titles[p.Id].Select(i => i.Barcode)).Append(p.Barcode).OfType<string>().ToHashSet();
            var side = new PairSide(p.Id, p.KindCode, p.Brand, p.Condition, p.ModelKey, p.DeviceKey, barcodes,
                prices.Count > 0 ? [.. prices.Select(i => i.Title).Distinct()] : [.. titles[p.Id].Select(i => i.Title).Distinct()], prices.FirstOrDefault()?.Price);
            return (side, new PairProductDto(p.Id, p.KindCode, ShopKinds.Get(p.KindCode).Name,
                [.. cheapest.Take(3).Select(i => new PairShopDto(i.ShopName, i.Title, i.Price, i.SeenAt))], cheapest.Count));
        });
    }
}
