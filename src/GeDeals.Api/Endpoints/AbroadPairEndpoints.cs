using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// US prices next to Georgian ones (docs/PLAN_0.11.md, section 7): the block "In the USA" of a product page and of a search, and "Same in the USA?". An offer
/// only points to a Georgian product, by codes that a shop prints or by the owner's answer; nothing joins it into the product, and no Georgian line, verdict,
/// count or find changes. Only offers that may be shown now, from the owner's searches.
/// </summary>
internal static class AbroadPairEndpoints
{
    /// <summary>Offers of one source shown in a block.</summary>
    private const int PerSource = 5, LongestQuery = 100, LongestKey = 300, MostWords = 8, MostByWords = 500;

    public static void MapAbroadPairs(this RouteGroupBuilder api)
    {
        api.MapGet("/abroad/products/{id:long}", ProductAsync);
        api.MapGet("/abroad/finds", FindAsync);
        api.MapGet("/abroad/same", SameAsync);
        api.MapPost("/abroad/same/join", (AbroadPairInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) => SayAsync(input, Said.Same, db, clock, ct));
        api.MapPost("/abroad/same/not", (AbroadPairInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) => SayAsync(input, Said.Not, db, clock, ct));
        api.MapPost("/abroad/same/skip", (AbroadPairInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) => SayAsync(input, Said.Skip, db, clock, ct));
    }

    private enum Said { Same, Not, Skip }

    /// <summary>The parts of a block: sources that may be sorted first, their cheapest landed first; then those in their own order (eBay: never sorted by us).</summary>
    private static List<AbroadPartDto> Parts(IEnumerable<(HeldOffer Held, AbroadLineDto Line)> lines) =>
        [.. lines.GroupBy(l => l.Held.Info).OrderBy(g => g.Key.KeepsOrder).ThenBy(g => g.Key.Code, StringComparer.Ordinal).Select(g => new AbroadPartDto(g.Key.Code, g.Key.Name, g.Key.KeepsOrder,
            [.. (g.Key.KeepsOrder ? g.AsEnumerable() : g.OrderBy(l => l.Line.Offer.LandedResellGel ?? decimal.MaxValue).ThenBy(l => l.Line.Offer.Id)).Take(PerSource).Select(l => l.Line)]))];

    // ---- the product page ----

    private static async Task<IResult> ProductAsync(long id, AppDbContext db, KeyStore keys, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.ShopProducts.AnyAsync(p => p.Id == id, ct))
            return Results.NotFound();
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        if (now.Markets.Count == 0)
            return Results.Ok(new AbroadBlockDto(false, AbroadBlockState.NotLookedFor, [], 0, null, false, [], now.Rate?.ValidFrom, 0));
        var (side, _) = (await AbroadPairing.SidesAsync(db, [id], now.Day, ct))[id];
        var searches = await db.AbroadSearches.AsNoTracking().Where(s => s.ProductId == id && now.Markets.Contains(s.Market)).ToListAsync(ct);
        var answers = await db.MarketPairs.AsNoTracking().Where(p => p.ProductId == id).ToListAsync(ct);

        var searchIds = searches.Select(s => (int?)s.Id).ToList();
        var barcodes = side.Barcodes.ToList();
        var said = answers.Where(a => a.Answer == PairAnswer.Same).Select(a => a.UsKey).ToList();
        var devices = said.Where(k => k.StartsWith(AbroadMatch.DeviceKeyPrefix, StringComparison.Ordinal)).Select(k => k[AbroadMatch.DeviceKeyPrefix.Length..])
            .Concat(side.DeviceKey is { } key ? [key, AbroadPairing.ModelOf(key)] : []).Distinct().ToList();
        var gtins = barcodes.Concat(said.Where(k => k.StartsWith(AbroadMatch.GtinKey, StringComparison.Ordinal)).Select(k => k[AbroadMatch.GtinKey.Length..])).ToList();
        var (maker, kind) = (side.ModelKey, side.KindCode);
        var lego = maker is not null && maker.StartsWith("lego:", StringComparison.Ordinal) ? "%" + maker[5..] + "%" : null;
        var held = await AbroadPairing.HeldAsync(db, now, AbroadPairing.Shown(db, now).Where(o =>
            (o.Gtin13 != null && gtins.Contains(o.Gtin13)) || (o.MakerKey != null && o.MakerKey == maker) || (o.DeviceKey != null && devices.Contains(o.DeviceKey))
            || searchIds.Contains(o.SearchId) || said.Contains(o.UsKey) || said.Contains(o.SourceCode + ":" + o.ExternalId) || o.KindCode == kind || (lego != null && EF.Functions.ILike(o.Title, lego))), ct,
            o => searchIds.Contains(o.SearchId) ? 0 : 1);

        var lines = new List<(HeldOffer, AbroadLineDto)>();
        foreach (var offer in held)
            if (AbroadPairing.Match(offer, side, answers, now.Day) is { } line)
                lines.Add((offer, line));
        var parts = Parts(lines);
        var unpaired = held.Count(h => searchIds.Contains(h.Row.SearchId) && !lines.Exists(l => l.Item1 == h));
        var state = lines.Count > 0 ? AbroadBlockState.Offers : searches.Count == 0 ? AbroadBlockState.NotLookedFor : AbroadBlockState.NothingNow;
        var readable = new List<string>();
        foreach (var market in now.Markets)
            readable.AddRange(await AbroadEndpoints.ReadableAsync(db, keys, market, now.Settings, ct));
        return Results.Ok(new AbroadBlockDto(true, state, parts, lines.Count, state == AbroadBlockState.NothingNow ? NextLook(searches, readable) : null, readable.Count > 0,
            AbroadCatalog.UsVersionNotes(side.KindCode), now.Rate?.ValidFrom, unpaired));
    }

    /// <summary>The next reading of the product's lines on a source that can read. Null: one was never read there, so at the next turn, or none can read.</summary>
    private static DateTimeOffset? NextLook(List<AbroadSearch> searches, List<string> readable)
    {
        DateTimeOffset? next = null;
        foreach (var search in searches.Where(s => !s.Paused))
            foreach (var source in readable.Where(r => search.SourceCode is null || search.SourceCode == r))
            {
                if (!search.ReadAt.TryGetValue(source, out var at))
                    return null;
                var due = at.AddHours(AbroadCatalog.Find(source)!.ReadEveryHours);
                next = next is null || due < next ? due : next;
            }
        return next;
    }

    // ---- search ----

    /// <summary>Under the Georgian lines of a search: offers whose titles have every word, from the owner's searches only. The Georgian answer does not change.</summary>
    private static async Task<IResult> FindAsync(string? q, AppDbContext db, KeyStore keys, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(!string.IsNullOrWhiteSpace(q) && q.Trim().Length <= LongestQuery, "q", $"Words, at most {LongestQuery} characters.");
        if (check.Failed)
            return check.Problem();
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        if (now.Markets.Count == 0)
            return Results.Ok(new AbroadBlockDto(false, AbroadBlockState.NothingNow, [], 0, null, false, [], now.Rate?.ValidFrom, 0));
        var offers = AbroadPairing.Shown(db, now);
        foreach (var word in q!.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(MostWords))
        {
            var pattern = "%" + word.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            offers = offers.Where(o => EF.Functions.ILike(o.Title, pattern));
        }
        var held = await AbroadPairing.HeldAsync(db, now, offers, ct);
        var parts = Parts(held.Select(h => (h, new AbroadLineDto(h.Dto, null, null, null, null, null))));
        var readable = new List<string>();
        foreach (var market in now.Markets)
            readable.AddRange(await AbroadEndpoints.ReadableAsync(db, keys, market, now.Settings, ct));
        return Results.Ok(new AbroadBlockDto(true, held.Count > 0 ? AbroadBlockState.Offers : AbroadBlockState.NothingNow, parts, held.Count, null, readable.Count > 0, [], now.Rate?.ValidFrom, 0));
    }

    // ---- "Same in the USA?" ----

    private static async Task<IResult> SameAsync(AppDbContext db, TimeProvider clock, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        check.Page(page, ShopSame.PageSize);
        if (check.Failed)
            return check.Problem();
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        if (now.Markets.Count == 0)
            return Results.Ok(new AbroadPairsDto(false, [], 0, page, ShopSame.PageSize));
        var pairs = await PairsAsync(db, now, ct);
        return Results.Ok(new AbroadPairsDto(true, [.. pairs.Skip((page - 1) * ShopSame.PageSize).Take(ShopSame.PageSize)], pairs.Count, page, ShopSame.PageSize));
    }

    /// <summary>
    /// Every pair to answer: each offer of a source that may be proposed (not Best Buy, section 6.3) with the Georgian products that its codes, its LEGO set
    /// number, its model or its brand and kind point to. One line for each product and US identity, with the first offer in the source's order. Barcodes
    /// first, then LEGO set numbers, models and words; the dearer Georgian products first.
    /// </summary>
    private static async Task<List<AbroadPairDto>> PairsAsync(AppDbContext db, AbroadNow now, CancellationToken ct)
    {
        var proposing = AbroadCatalog.Sources.Where(s => !s.PairsByCodes).Select(s => s.Code).ToList();
        var held = await AbroadPairing.HeldAsync(db, now, AbroadPairing.Shown(db, now).Where(o => proposing.Contains(o.SourceCode)), ct);
        if (held.Count == 0)
            return [];
        var searchIds = held.Select(h => h.Row.SearchId).OfType<int>().Distinct().ToList();
        var bySearch = await db.AbroadSearches.AsNoTracking().Where(s => searchIds.Contains(s.Id) && s.ProductId != null).ToDictionaryAsync(s => s.Id, s => s.ProductId!.Value, ct);
        var gtins = held.Select(h => h.Row.Gtin13).OfType<string>().Distinct().ToList();
        var byGtin = (await db.ShopProducts.AsNoTracking().Where(p => p.Barcode != null && gtins.Contains(p.Barcode)).Select(p => new { p.Barcode, p.Id }).ToListAsync(ct))
            .Select(p => (Key: p.Barcode!, p.Id))
            .Concat((await db.ShopItems.AsNoTracking().Where(i => i.Barcode != null && gtins.Contains(i.Barcode)).Select(i => new { i.Barcode, i.ProductId }).ToListAsync(ct)).Select(i => (Key: i.Barcode!, Id: i.ProductId)))
            .ToLookup(x => x.Key, x => x.Id);
        var legos = held.SelectMany(h => AbroadMatch.LegoNumbers(h.Row.Title)).Select(n => "lego:" + n).Distinct().ToList();
        var byLego = (await db.ShopProducts.AsNoTracking().Where(p => p.ModelKey != null && legos.Contains(p.ModelKey)).Select(p => new { p.ModelKey, p.Id }).ToListAsync(ct)).ToLookup(p => p.ModelKey!, p => p.Id);
        var devices = held.Select(h => h.Row.DeviceKey).OfType<string>().SelectMany(k => new[] { k, AbroadPairing.ModelOf(k) }).Distinct().ToList();
        var byDevice = (await db.ShopProducts.AsNoTracking().Where(p => p.DeviceKey != null && devices.Contains(p.DeviceKey)).Select(p => new { p.DeviceKey, p.Id }).ToListAsync(ct)).ToLookup(p => p.DeviceKey!, p => p.Id);
        var byWords = new Dictionary<(string, string), List<long>>();
        var brandsOf = new Dictionary<string, List<string>>();
        foreach (var group in held.Where(h => h.Row.KindCode is not null).Select(h => (Kind: h.Row.KindCode!, h.Pair.Brand)).Where(g => g.Brand is not null).Distinct())
        {
            var (kind, brand) = (group.Kind, group.Brand!);
            // The brand in each spelling that the rules take as one: a shop may write "LiquiMoly" for "Liqui Moly".
            if (!brandsOf.TryGetValue(kind, out var brands))
                brandsOf[kind] = brands = await db.ShopProducts.AsNoTracking().Where(p => p.KindCode == kind && p.Brand != null).Select(p => p.Brand!).Distinct().ToListAsync(ct);
            var spellings = brands.Where(ShopBrands.Same(brand)).ToList();
            byWords[(kind, brand)] = await db.ShopProducts.AsNoTracking().Where(p => p.KindCode == kind && spellings.Contains(p.Brand!) && p.Condition == ShopCondition.New)
                .OrderByDescending(p => p.Id).Select(p => p.Id).Take(MostByWords).ToListAsync(ct);
        }

        List<long> Pointed(HeldOffer h) =>
        [
            .. h.Row.SearchId is { } s && bySearch.TryGetValue(s, out var product) ? [product] : Array.Empty<long>(),
            .. h.Row.Gtin13 is { } g ? byGtin[g] : [],
            .. AbroadMatch.LegoNumbers(h.Row.Title).SelectMany(n => byLego["lego:" + n]),
            .. h.Row.DeviceKey is { } d ? byDevice[d].Concat(byDevice[AbroadPairing.ModelOf(d)]) : [],
        ];
        List<long> Worded(HeldOffer h) => h.Row.KindCode is { } k && h.Pair.Brand is { } b && byWords.TryGetValue((k, b), out var same) ? same : [];
        var candidates = held.ToDictionary(h => h, h => (Pointed: Pointed(h).ToHashSet(), All: Pointed(h).Concat(Worded(h)).Distinct().ToList()));
        var ids = candidates.Values.SelectMany(c => c.All).Distinct().ToList();
        var sides = await AbroadPairing.SidesAsync(db, ids, now.Day, ct);
        var answers = (await db.MarketPairs.AsNoTracking().Where(p => ids.Contains(p.ProductId)).ToListAsync(ct)).ToLookup(p => p.ProductId);

        var pairs = new Dictionary<(long, string), (AbroadPairDto Pair, decimal Price, int Order)>();
        foreach (var (offer, order) in held.Select((h, i) => (h, i)))
            foreach (var id in candidates[offer].All)
            {
                if (!sides.TryGetValue(id, out var side))
                    continue;
                // Only words could propose it, and the prices are too far apart: skipped before the slower rules, the same answer.
                if (offer.Pair.DeviceKey is null && !candidates[offer].Pointed.Contains(id) && !AbroadMatch.Near(offer.Pair.LandedGel, side.Side.Price))
                    continue;
                var said = answers[id].ToList();
                if (AbroadPairing.Match(offer, side.Side, said, now.Day) is not { Way: PairWay.Proposed } line || pairs.ContainsKey((id, line.UsKey!)))
                    continue;
                var proposal = AbroadMatch.Propose(offer.Pair, side.Side)!;
                pairs[(id, line.UsKey!)] = (new AbroadPairDto(side.Product, offer.Dto, proposal.Reason, proposal.Why, proposal.AnswerKey, proposal.Model, proposal.Reason == PairReason.Model,
                    AbroadCatalog.UsVersionNotes(side.Side.KindCode)), side.Side.Price ?? 0, order);
            }
        return [.. pairs.Values.OrderBy(p => p.Pair.Reason).ThenByDescending(p => p.Price).ThenBy(p => p.Pair.Product.ProductId).ThenBy(p => p.Order).Select(p => p.Pair)];
    }

    /// <summary>"Same" pairs only what the list would propose now; "Not the same" ends the pair for good, "Skip" for <see cref="ShopSame.SkipDays"/> days.</summary>
    private static async Task<IResult> SayAsync(AbroadPairInputDto input, Said answer, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(input.ProductId > 0, "productId", "Choose a product.");
        check.Check(!string.IsNullOrWhiteSpace(input.UsKey) && input.UsKey.Length <= LongestKey, "usKey", "Choose an offer.");
        if (check.Failed)
            return check.Problem();
        if (!await db.ShopProducts.AnyAsync(p => p.Id == input.ProductId, ct))
            return Results.NotFound();
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        string? reason = null;
        if (answer == Said.Same)
        {
            var (side, _) = (await AbroadPairing.SidesAsync(db, [input.ProductId], now.Day, ct))[input.ProductId];
            var key = input.UsKey;
            var proposing = AbroadCatalog.Sources.Where(s => !s.PairsByCodes).Select(s => s.Code).ToList();
            var held = await AbroadPairing.HeldAsync(db, now, AbroadPairing.Shown(db, now).Where(o => proposing.Contains(o.SourceCode)
                && (o.UsKey == key || o.SourceCode + ":" + o.ExternalId == key || AbroadMatch.GtinKey + o.Gtin13 == key || AbroadMatch.DeviceKeyPrefix + o.DeviceKey == key)), ct);
            // US shop items too (docs/PLAN_0.14.md, section 7.1): their own key, or their whole model.
            held.AddRange(await UsShopOffers.ForKeyAsync(db, now, key, ct));
            if (held.Select(h => AbroadMatch.Propose(h.Pair, side)).FirstOrDefault(p => p?.AnswerKey == key) is not { } proposal)
                return Validation.Conflict("notAPair", "This pair is not proposed now: the US offer may not be shown any more, or it does not pass the rules.");
            reason = proposal.Reason.ToString();
        }
        var row = await db.MarketPairs.SingleOrDefaultAsync(p => p.ProductId == input.ProductId && p.UsKey == input.UsKey, ct);
        if (row is null)
            db.MarketPairs.Add(row = new MarketPair { ProductId = input.ProductId, UsKey = input.UsKey });
        (row.Answer, row.SaidAt, row.SkipUntil) = (answer == Said.Same ? PairAnswer.Same : PairAnswer.NotSame, now.At, answer == Said.Skip ? now.Day.AddDays(ShopSame.SkipDays) : null);
        row.Reason = reason ?? row.Reason;
        await db.SaveChangesAsync(ct);
        return Results.Ok();
    }
}
