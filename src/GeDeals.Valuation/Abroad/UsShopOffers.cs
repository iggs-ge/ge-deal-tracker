using GeDeals.Core.Abroad;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Abroad;

/// <summary>
/// Items of US shops as the pairs, the landed cost and the screens see them (docs/PLAN_0.14.md, section 7). A US shop item is turned into the offer that the
/// rules of 0.11 already take, in memory only: nothing of it is written to <c>abroad_offers</c>. There is no barcode, so it is never paired by itself: LEGO set
/// numbers, maker codes and models are proposals, and only the owner's "Same" pairs. Every query has an index and a limit: there may be 3 million items.
/// </summary>
public static class UsShopOffers
{
    /// <summary>Ideas, the budget and the board take only prices seen in the last so many days (docs/PLAN_0.14.md, section 7.4).</summary>
    public const int FreshDays = 8;
    /// <summary>Items read for one key of a product (a LEGO number, a maker code, a model).</summary>
    public const int MostPerKey = 200;
    /// <summary>Lines of the part "US shops" of a product page, and of a search.</summary>
    public const int Shown = 5;
    /// <summary>Pairs of one page of "Same in the USA?".</summary>
    public const int PageSize = 20;
    private const int Batch = 400, Rounds = 5;

    /// <summary>A US shop as a source of the rules: it proposes, it never pairs by codes, and its order is ours (the cheapest landed first).</summary>
    public static AbroadSourceInfo Info(string code, string name) =>
        new(code, MarketCodes.Usa, name, "", AbroadAccess.FreeKeyCompanyEmail, false, [], "", 0, 0, [], 0, 0, 0, 0, "", [], [], "");

    /// <summary>The item itself: an answer on its LEGO number or maker code is kept for it, never for another item of the same number.</summary>
    public static string OwnKey(UsItem item) => $"{item.SourceCode}:{item.ExternalId}";

    /// <summary>"kith.com:7012345" → its source and Shopify's id. Null: no key of a US shop item (Shopify's ids are digits).</summary>
    public static (string Source, string Id)? Split(string key)
    {
        var at = key.LastIndexOf(':');
        return at > 0 && at < key.Length - 1 && key[(at + 1)..].All(char.IsAsciiDigit) ? (key[..at], key[(at + 1)..]) : null;
    }

    /// <summary>The weight from the shop's grams when it gave some (docs/PLAN_0.14.md, section 7.2), else the owner's or our weight of its kind (an estimate).</summary>
    public static LandedParcel Parcel(UsItem item, ImportSettings settings) =>
        item.Grams is { } grams && grams > 0 ? new(item.KindCode, Math.Round(grams / 1000m, 3), null, WeightFrom.Source) : LandedParcel.For(item.KindCode, settings);

    /// <summary>The asking price, no US shipping said (the setting of Import costs counts, an estimate). So many pieces are one parcel.</summary>
    public static LandedOffer Offer(UsItem item, string shopName, int pieces = 1) => new(item.PriceUsd * pieces, null, shopName);

    public static AbroadOfferDto Line(UsItem item, string shopName, ImportSettings settings, UsdRate? rate, DateOnly day)
    {
        var (offer, parcel) = (Offer(item, shopName), Parcel(item, settings));
        var resell = LandedCost.Of(offer, parcel, settings, rate, day, LandedUse.Resell);
        var own = LandedCost.Of(offer, parcel, settings, rate, day, LandedUse.Own);
        return new AbroadOfferDto(item.Id, item.SourceCode, shopName, item.Title, item.Condition, item.PriceUsd, null, item.SeenAt, item.SeenAt.AddDays(UsShops.KeptDays),
            item.Url, item.KindCode, ShopKinds.Find(item.KindCode)?.Name, null, null, resell?.TotalGel, own?.TotalGel, resell?.Estimates ?? 0,
            rate is null ? "No dollar rate yet" : resell?.Missing, null, new UsShopFactsDto(item.PriceFrom, item.OldUsd, item.Grams, item.InStock, 1, null));
    }

    /// <summary>The offer that the rules of 0.11 take, made in memory. Never saved.</summary>
    public static AbroadOffer Row(UsItem item) => new()
    {
        Id = item.Id, SourceCode = item.SourceCode, ExternalId = item.ExternalId, Market = MarketCodes.Usa, Title = item.Title, Condition = item.Condition,
        Price = item.PriceUsd, Currency = "USD", Url = item.Url, SiteKind = item.SiteKind, KindCode = item.KindCode, DeviceKey = item.DeviceKey, MakerKey = item.MakerKey,
        UsKey = OwnKey(item), WeightKg = item.Grams is > 0 ? Math.Round(item.Grams.Value / 1000m, 3) : null, ReadAt = item.SeenAt,
        ShowUntil = item.SeenAt.AddDays(UsShops.KeptDays), DeleteAt = item.SeenAt.AddDays(UsShops.KeptDays),
    };

    public static HeldOffer Held(UsItem item, string shopName, ImportSettings settings, UsdRate? rate, DateOnly day)
    {
        var dto = Line(item, shopName, settings, rate, day);
        var own = OwnKey(item);
        return new HeldOffer(Row(item), dto,
            new PairOffer(shopName, false, item.Title, item.Condition, item.KindCode, item.Brand, item.DeviceKey, null, item.MakerKey, own, own, dto.LandedResellGel, item.LegoSet, FromShop: true),
            Info(item.SourceCode, shopName));
    }

    /// <summary>Each item once, with the name of its shop.</summary>
    public static async Task<List<HeldOffer>> HoldAsync(AppDbContext db, AbroadNow now, IEnumerable<UsItem> items, CancellationToken ct)
    {
        var rows = items.DistinctBy(i => i.Id).ToList();
        var codes = rows.Select(r => r.SourceCode).Distinct().ToList();
        var names = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        return rows.ConvertAll(r => Held(r, names.GetValueOrDefault(r.SourceCode) ?? r.SourceCode, now.Settings.Import, now.Rate, now.Day));
    }

    /// <summary>
    /// The items that an answer of one of these keys can be about: the item itself ("source:id") or its whole model ("device:…"). <paramref name="fresh"/>: only
    /// new items in stock seen in the last <see cref="FreshDays"/> days, as ideas take them. <paramref name="hidden"/>: sources left out (<see cref="HiddenAsync"/>).
    /// </summary>
    public static async Task<List<UsItem>> WithKeysAsync(AppDbContext db, IReadOnlyCollection<string> keys, IReadOnlyCollection<string> hidden, DateOnly day, bool fresh, CancellationToken ct)
    {
        IQueryable<UsItem> Filter(IQueryable<UsItem> items)
        {
            var since = day.AddDays(-FreshDays);
            items = items.Where(i => !hidden.Contains(i.SourceCode));
            return fresh ? items.Where(i => i.Condition == AbroadCondition.New && i.InStock && i.SeenOn >= since) : items;
        }
        var found = new List<UsItem>();
        var own = keys.Select(Split).OfType<(string Source, string Id)>().ToList();
        if (own.Count > 0)
        {
            var (sources, ids) = (own.Select(k => k.Source).Distinct().ToList(), own.Select(k => k.Id).Distinct().ToList());
            var wanted = keys.ToHashSet();
            found.AddRange((await Filter(db.UsItems.AsNoTracking().Where(i => sources.Contains(i.SourceCode) && ids.Contains(i.ExternalId))).ToListAsync(ct))
                .Where(i => wanted.Contains(OwnKey(i))));
        }
        var devices = keys.Where(k => k.StartsWith(AbroadMatch.DeviceKeyPrefix, StringComparison.Ordinal)).Select(k => k[AbroadMatch.DeviceKeyPrefix.Length..]).Distinct().ToList();
        if (devices.Count > 0)
            found.AddRange(await Filter(db.UsItems.AsNoTracking().Where(i => i.DeviceKey != null && devices.Contains(i.DeviceKey)))
                .OrderBy(i => i.PriceUsd).ThenBy(i => i.Id).Take(MostPerKey * devices.Count).ToListAsync(ct));
        return [.. found.DistinctBy(i => i.Id)];
    }

    /// <summary>
    /// Items that may belong to this product: answered "Same" for it, or with its LEGO set number, its maker code or its model. The rules then say which are
    /// paired or proposed (<see cref="AbroadPairing.Match"/>).
    /// </summary>
    public static async Task<List<UsItem>> ForProductAsync(AppDbContext db, PairSide side, IReadOnlyCollection<MarketPair> answers, IReadOnlyCollection<string> hidden, DateOnly day,
        CancellationToken ct)
    {
        var said = answers.Where(a => a.Answer == PairAnswer.Same).Select(a => a.UsKey).ToList();
        var items = await WithKeysAsync(db, said, hidden, day, fresh: false, ct);
        var news = db.UsItems.AsNoTracking().Where(i => i.Condition == AbroadCondition.New && !hidden.Contains(i.SourceCode));
        if (side.ModelKey is { } key && key.StartsWith("lego:", StringComparison.Ordinal))
        {
            var number = key["lego:".Length..];
            items.AddRange(await news.Where(i => i.LegoSet == number).OrderBy(i => i.PriceUsd).ThenBy(i => i.Id).Take(MostPerKey).ToListAsync(ct));
        }
        else if (side.ModelKey is { } maker)
            items.AddRange(await news.Where(i => i.MakerKey == maker).OrderBy(i => i.PriceUsd).ThenBy(i => i.Id).Take(MostPerKey).ToListAsync(ct));
        if (side.DeviceKey is { } device)
        {
            var devices = new[] { device, AbroadPairing.ModelOf(device) }.Distinct().ToList();
            items.AddRange(await news.Where(i => i.DeviceKey != null && devices.Contains(i.DeviceKey)).OrderBy(i => i.PriceUsd).ThenBy(i => i.Id).Take(MostPerKey).ToListAsync(ct));
        }
        return [.. items.DistinctBy(i => i.Id)];
    }

    /// <summary>The part "US shops" of a product page: what is paired or proposed, the cheapest landed first.</summary>
    public static async Task<UsShopBlockDto> ProductAsync(AppDbContext db, AbroadNow now, long productId, CancellationToken ct)
    {
        var kept = await UsBudget.ReadShopsAsync(db, now.Settings, ct);
        var (side, _) = (await AbroadPairing.SidesAsync(db, [productId], now.Day, ct))[productId];
        var answers = await db.MarketPairs.AsNoTracking().Where(p => p.ProductId == productId).ToListAsync(ct);
        var held = await HoldAsync(db, now, await ForProductAsync(db, side, answers, await HiddenAsync(db, now.Settings, ct), now.Day, ct), ct);
        var lines = held.Select(h => AbroadPairing.Match(h, side, answers, now.Day)).OfType<AbroadLineDto>().Where(l => l.Way is PairWay.Said or PairWay.Proposed)
            .OrderBy(l => l.Offer.LandedResellGel ?? decimal.MaxValue).ThenBy(l => l.Offer.PriceUsd).ThenBy(l => l.Offer.Id).ToList();
        // The price that USA vs Georgia sets a US line against, so the page can say the same difference.
        var row = lines.Count == 0 ? null : (await Valuation.Shops.ShopRow.LoadAsync(db, p => p.Id == productId, now.Day, ct)).FirstOrDefault();
        var georgia = row is not null && ImportIdeas.LimitOf(row) is { } limit ? Valuation.Shops.ShopViewService.ToLine(row, limit).Price.Price : (decimal?)null;
        return new(true, now.Settings.UsShops.On, kept, [.. lines.Take(Shown)], lines.Count, lines.Select(l => l.Offer.Source).Distinct().Count(), now.Rate?.ValidFrom,
            lines.Count > 0 ? AbroadCatalog.UsVersionNotes(side.KindCode) : [], georgia);
    }

    /// <summary>
    /// Sources of US shops the owner stopped, or of a type of shop he switched off. Their prices stay kept until they are <see cref="UsShops.KeptDays"/> days
    /// old, but no screen shows them.
    /// </summary>
    public static Task<List<string>> HiddenAsync(AppDbContext db, AppSettings settings, CancellationToken ct)
    {
        var groupsOff = settings.UsShops.Groups.Where(g => !g.Value.On).Select(g => g.Key).ToList();
        return db.UsShops.AsNoTracking().Where(s => s.SourceCode != null && (s.OffByOwner || (s.GroupCode != null && groupsOff.Contains(s.GroupCode))))
            .Select(s => s.SourceCode!).Distinct().ToListAsync(ct);
    }

    /// <summary>The smallest word similarity of a title to the words of a search (pg_trgm), from 0 to 1.</summary>
    public const double LeastLike = 0.3;

    /// <summary>
    /// Under a search: the 5 items whose titles are most like the words, by the word similarity of pg_trgm (at least <see cref="LeastLike"/>), with the trigram
    /// index. Never a pair.
    /// </summary>
    public static async Task<List<UsItem>> LikeAsync(AppDbContext db, string q, IReadOnlyCollection<string> hidden, CancellationToken ct)
    {
        var words = q.Trim();
        var left = hidden.ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(FormattableString.Invariant($"set local pg_trgm.word_similarity_threshold = {LeastLike}"), ct);
        var items = await db.UsItems.FromSqlInterpolated(
                $"select * from us_items where {words} <% title and source_code <> all({left}) order by word_similarity({words}, title) desc, id limit {Shown}")
            .AsNoTracking().ToListAsync(ct);
        await transaction.CommitAsync(ct);
        return items;
    }

    /// <summary>
    /// US shop items after <paramref name="after"/> that may be one of the Georgian products: new, with a LEGO number, a maker code or a model that a new
    /// product has too. Driven from the Georgian side: the keys of the new products (a few thousand) are loaded first, then each of the three indexed columns
    /// of us_items is asked for them, so no query walks the whole table item by item.
    /// </summary>
    private static async Task<List<UsItem>> CandidatesAsync(AppDbContext db, GeorgianKeys keys, IReadOnlyCollection<string> hidden, long after, CancellationToken ct)
    {
        var (legos, makers, devices) = keys;
        var items = db.UsItems.AsNoTracking().Where(i => i.Id > after && i.Condition == AbroadCondition.New && !hidden.Contains(i.SourceCode));
        var found = new List<UsItem>();
        if (legos.Count > 0)
            found.AddRange(await items.Where(i => i.LegoSet != null && legos.Contains(i.LegoSet)).OrderBy(i => i.Id).Take(Batch).ToListAsync(ct));
        if (makers.Count > 0)
            found.AddRange(await items.Where(i => i.MakerKey != null && makers.Contains(i.MakerKey)).OrderBy(i => i.Id).Take(Batch).ToListAsync(ct));
        if (devices.Count > 0)
            found.AddRange(await items.Where(i => i.DeviceKey != null && devices.Contains(i.DeviceKey)).OrderBy(i => i.Id).Take(Batch).ToListAsync(ct));
        return [.. found.DistinctBy(i => i.Id).OrderBy(i => i.Id).Take(Batch)];
    }

    private sealed record GeorgianKeys(List<string> Legos, List<string> Makers, List<string> Devices);

    /// <summary>The LEGO numbers, maker codes and models of the new Georgian products.</summary>
    private static async Task<GeorgianKeys> KeysAsync(AppDbContext db, CancellationToken ct)
    {
        var news = db.ShopProducts.AsNoTracking().Where(p => p.Condition == ShopCondition.New);
        var models = await news.Where(p => p.ModelKey != null).Select(p => p.ModelKey!).Distinct().ToListAsync(ct);
        var devices = await news.Where(p => p.DeviceKey != null).Select(p => p.DeviceKey!).Distinct().ToListAsync(ct);
        return new([.. models.Where(m => m.StartsWith("lego:", StringComparison.Ordinal)).Select(m => m["lego:".Length..])],
            [.. models.Where(m => !m.StartsWith("lego:", StringComparison.Ordinal))], devices);
    }

    /// <summary>
    /// "Same in the USA?" for US shop items (docs/PLAN_0.14.md, section 7.3): items by id after <paramref name="after"/>, with the Georgian products that
    /// their LEGO number, maker code or model point to, as long as the rules propose them and no answer ends them. About <see cref="PageSize"/> a page; an item's
    /// pairs are never split over two pages.
    /// </summary>
    public static async Task<UsShopPairsDto> PairsAsync(AppDbContext db, AbroadNow now, long after, CancellationToken ct)
    {
        var lines = new List<AbroadPairDto>();
        var last = after;
        var (keys, hidden) = (await KeysAsync(db, ct), await HiddenAsync(db, now.Settings, ct));
        for (var round = 0; round < Rounds; round++)
        {
            var items = await CandidatesAsync(db, keys, hidden, last, ct);
            if (items.Count == 0)
                return new(true, lines, null);
            var legos = items.Select(i => i.LegoSet).OfType<string>().Select(n => "lego:" + n).Distinct().ToList();
            var makers = items.Select(i => i.MakerKey).OfType<string>().Distinct().ToList();
            var models = legos.Concat(makers).ToList();
            var devices = items.Select(i => i.DeviceKey).OfType<string>().SelectMany(k => new[] { k, AbroadPairing.ModelOf(k) }).Distinct().ToList();
            var products = await db.ShopProducts.AsNoTracking().Where(p => p.Condition == ShopCondition.New
                    && ((p.ModelKey != null && models.Contains(p.ModelKey)) || (p.DeviceKey != null && devices.Contains(p.DeviceKey))))
                .Select(p => new { p.Id, p.ModelKey, p.DeviceKey }).ToListAsync(ct);
            var byModel = products.Where(p => p.ModelKey is not null).ToLookup(p => p.ModelKey!, p => p.Id);
            var byDevice = products.Where(p => p.DeviceKey is not null).ToLookup(p => p.DeviceKey!, p => p.Id);
            var ids = products.Select(p => p.Id).Distinct().ToList();
            var sides = await AbroadPairing.SidesAsync(db, ids, now.Day, ct);
            var answers = (await db.MarketPairs.AsNoTracking().Where(p => ids.Contains(p.ProductId)).ToListAsync(ct)).ToLookup(p => p.ProductId);
            var held = (await HoldAsync(db, now, items, ct)).ToDictionary(h => h.Row.Id);
            foreach (var item in items)
            {
                last = item.Id;
                var pointed = new List<long>();
                if (item.LegoSet is { } lego)
                    pointed.AddRange(byModel["lego:" + lego]);
                if (item.MakerKey is { } maker)
                    pointed.AddRange(byModel[maker]);
                if (item.DeviceKey is { } device)
                    pointed.AddRange(byDevice[device].Concat(byDevice[AbroadPairing.ModelOf(device)]));
                var offer = held[item.Id];
                foreach (var id in pointed.Distinct().Order())
                {
                    if (!sides.TryGetValue(id, out var side) || AbroadPairing.Match(offer, side.Side, [.. answers[id]], now.Day) is not { Way: PairWay.Proposed })
                        continue;
                    var proposal = AbroadMatch.Propose(offer.Pair, side.Side)!;
                    lines.Add(new AbroadPairDto(side.Product, offer.Dto, proposal.Reason, proposal.Why, proposal.AnswerKey, proposal.Model, proposal.Reason == PairReason.Model,
                        AbroadCatalog.UsVersionNotes(side.Side.KindCode)));
                }
                if (lines.Count >= PageSize)
                    return new(true, lines, item.Id);
            }
            if (items.Count < Batch)
                return new(true, lines, null);
        }
        return new(true, lines, last);
    }

    /// <summary>The US shop items that the owner's "Same" for this key would pair with the product, for the check before the answer is kept.</summary>
    public static async Task<List<HeldOffer>> ForKeyAsync(AppDbContext db, AbroadNow now, string key, CancellationToken ct) =>
        await HoldAsync(db, now, await WithKeysAsync(db, [key], await HiddenAsync(db, now.Settings, ct), now.Day, fresh: false, ct), ct);
}
