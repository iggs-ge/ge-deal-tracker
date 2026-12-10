using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>Two products that may be one (docs/PLAN_0.10.md, section 9.2). <see cref="A"/> has the smaller number.</summary>
/// <param name="Score">Of the words of both titles without brand, colour, kind and size, the share that both have, in percent.</param>
/// <param name="Model">With <see cref="SameReason.Model"/>: "Apple iPhone 15, 128 GB".</param>
public sealed record SamePair(SameProduct A, SameProduct B, SameReason Reason, int Score, string? Model);

/// <summary>A product as "Same product?" sees it: its current new prices in shops.</summary>
/// <param name="Title">That of its cheapest price: each shop's own title.</param>
/// <param name="Shop">The shop of the cheapest price.</param>
/// <param name="Shops">All shops with a current new price.</param>
/// <param name="Model">The text of <see cref="DeviceKey"/> ("Apple iPhone 15, 128 GB"), from the cheapest current title that gives the key.</param>
public sealed record SameProduct(
    long Id, string KindCode, string? Brand, decimal? SizeAmount, string? SizeUnit, string? DeviceKey, long[] Apart, string Title, string Shop, HashSet<string> Shops,
    decimal Price, HashSet<string> Barcodes, string? Model = null);

/// <summary>
/// "Same product?": pairs of products that may be one, for the owner to join with one click (docs/PLAN_0.10.md, section 9.2). Nothing is joined here:
/// <see cref="ShopSorter.JoinAsync"/> joins a pair only when it still passes these rules.
/// </summary>
public sealed class ShopSame(AppDbContext db)
{
    /// <summary>Shown at once.</summary>
    public const int PageSize = 30;
    /// <summary>Prices of a pair are at most so many times apart.</summary>
    public const decimal MostTimes = 1.5m;
    /// <summary>A product is compared with so many of the next cheaper ones of its group at most: a large brand in one kind would else compare nearly every two.</summary>
    public const int MostCompared = 20;
    /// <summary>Of the words, at least so many percent are the same.</summary>
    public const int LeastScore = 75;
    /// <summary>"Skip" asks again after so many days.</summary>
    public const int SkipDays = 7;

    private static readonly HashSet<string> Colours =
        [.. (ShopFacts.All.GetValueOrDefault("colour")?.Values ?? []).SelectMany(v => v.Value.Append(v.Key)).SelectMany(ShopText.Words)];

    /// <summary>All pairs, in the order of the list: models first, then split barcodes, then the kinds of "What I want to see", then the dearer pairs.</summary>
    public async Task<List<SamePair>> PairsAsync(DateOnly today, CancellationToken ct)
    {
        var products = await ProductsAsync(today, null, ct);
        var said = await SaidAsync(today, null, ct);
        var wanted = (await db.Settings.AsNoTracking().Select(s => s.Shops).FirstOrDefaultAsync(ct))?.Kinds.SelectMany(ShopKinds.WithDescendants).ToHashSet() ?? [];
        var pairs = new Dictionary<(long, long), SamePair>();
        void Add(IEnumerable<IGrouping<string, SameProduct>> groups, Func<SameProduct, SameProduct, SamePair?> judge)
        {
            foreach (var group in groups)
            {
                var members = group.OrderBy(p => p.Price).ThenBy(p => p.Id).ToList();
                for (var j = 1; j < members.Count; j++)
                {
                    // One pair for each product: with the cheaper one that fits best, so that two answers make one product of three.
                    SamePair? best = null;
                    for (var i = j - 1; i >= Math.Max(0, j - MostCompared) && members[j].Price <= MostTimes * members[i].Price; i--)
                        if (Fits(members[i], members[j], said) && judge(members[i], members[j]) is { } pair && !pairs.ContainsKey((pair.A.Id, pair.B.Id)) && pair.Score > (best?.Score ?? -1))
                            best = pair;
                    if (best is not null)
                        pairs[(best.A.Id, best.B.Id)] = best;
                }
            }
        }
        Add(products.Where(p => p.DeviceKey is not null).GroupBy(p => ModelOf(p.DeviceKey!)), ByModel);
        Add(products.SelectMany(p => p.Barcodes.Select(b => (Barcode: b, Product: p))).GroupBy(x => x.Barcode, x => x.Product), ByBarcode);
        var words = new Dictionary<long, HashSet<string>>();
        Add(products.Where(p => p.Brand is not null).GroupBy(p => $"{p.KindCode}|{ShopIdentity.Plain(p.Brand)}|{p.SizeAmount}|{p.SizeUnit}"), (a, b) => ByWords(a, b, words));
        return [.. pairs.Values.OrderBy(p => p.Reason).ThenBy(p => wanted.Contains(p.A.KindCode) ? 0 : 1).ThenByDescending(p => Math.Max(p.A.Price, p.B.Price))
            .ThenBy(p => p.A.Id).ThenBy(p => p.B.Id)];
    }

    /// <summary>The pair as the list would show it now. Null: it does not pass the rules any more, or a product is not there.</summary>
    public async Task<SamePair?> JudgeAsync(long a, long b, DateOnly today, CancellationToken ct)
    {
        if (a == b)
            return null;
        var two = await ProductsAsync(today, [a, b], ct);
        if (two is not [var one, var other] || !Fits(one, other, await SaidAsync(today, [a, b], ct)))
            return null;
        return ByModel(one, other) ?? ByBarcode(one, other) ?? ByWords(one, other, []);
    }

    /// <summary>"Not the same" (never again), or "Skip" (again after <see cref="SkipDays"/> days). False: a product is not there.</summary>
    public async Task<bool> SayAsync(long a, long b, bool skip, DateTimeOffset now, CancellationToken ct)
    {
        (a, b) = (Math.Min(a, b), Math.Max(a, b));
        if (a == b || await db.ShopProducts.CountAsync(p => p.Id == a || p.Id == b, ct) != 2)
            return false;
        var skipUntil = skip ? TbilisiTime.DayOf(now).AddDays(SkipDays) : (DateOnly?)null;
        if (await db.ShopNotSame.SingleOrDefaultAsync(s => s.ProductA == a && s.ProductB == b, ct) is { } row)
            (row.SaidAt, row.SkipUntil) = (now, skipUntil);
        else
            db.ShopNotSame.Add(new ShopNotSame { ProductA = a, ProductB = b, SaidAt = now, SkipUntil = skipUntil });
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static bool Fits(SameProduct one, SameProduct other, HashSet<(long, long)> said) =>
        one.Id != other.Id && one.KindCode == other.KindCode && !one.Shops.Overlaps(other.Shops) && !one.Apart.Contains(other.Id) && !other.Apart.Contains(one.Id)
        && !said.Contains((Math.Min(one.Id, other.Id), Math.Max(one.Id, other.Id))) && Math.Max(one.Price, other.Price) <= MostTimes * Math.Min(one.Price, other.Price);

    private static SamePair Pair(SameProduct one, SameProduct other, SameReason reason, int score, string? model) =>
        one.Id < other.Id ? new(one, other, reason, score, model) : new(other, one, reason, score, model);

    /// <summary>Only with the text of the key from a current title: else the list could not say what the key is built from.</summary>
    private static SamePair? ByModel(SameProduct one, SameProduct other)
    {
        if (one.DeviceKey is null || other.DeviceKey is null || !SameModel(one.DeviceKey, other.DeviceKey))
            return null;
        // Of a console that says its memory and one that does not, the model as both say it.
        var model = one.DeviceKey == other.DeviceKey ? one.Model ?? other.Model : (one.DeviceKey.Length < other.DeviceKey.Length ? one : other).Model;
        return model is null ? null : Pair(one, other, SameReason.Model, Score(one, other, []), model);
    }

    /// <summary>One model: the same key, or of a console one whose title says no memory and one that says it.</summary>
    public static bool SameModel(string one, string other) => one == other || (ModelOf(one) == ModelOf(other) && (one.EndsWith('|') || other.EndsWith('|')));

    /// <summary>The key without its memory: "sony|game-consoles|playstation 5 slim digital|".</summary>
    private static string ModelOf(string key) => key[..(key.LastIndexOf('|') + 1)];

    private static SamePair? ByBarcode(SameProduct one, SameProduct other) =>
        one.Barcodes.Overlaps(other.Barcodes) ? Pair(one, other, SameReason.Barcode, Score(one, other, []), null) : null;

    /// <summary>
    /// The same brand and size, and nearly the same words. A kind without a stored size compares the sizes of the titles: "Airfryer XL 6.2L" is not
    /// "Airfryer XL 7.3L". Two devices of other models are never one, and a refurbished or demo device is never one with a plain one.
    /// </summary>
    private static SamePair? ByWords(SameProduct one, SameProduct other, Dictionary<long, HashSet<string>> words)
    {
        if (one.Brand is null || other.Brand is null || ShopIdentity.Plain(one.Brand) != ShopIdentity.Plain(other.Brand) || (one.SizeAmount, one.SizeUnit) != (other.SizeAmount, other.SizeUnit)
            || (one.SizeAmount is null && ShopSize.Parse(one.Title) is { } size && ShopSize.Parse(other.Title) is { } otherSize && size != otherSize)
            || (one.DeviceKey is not null && other.DeviceKey is not null && !SameModel(one.DeviceKey, other.DeviceKey))
            || ShopModels.IsPlain(one.KindCode, one.Title) != ShopModels.IsPlain(other.KindCode, other.Title))
            return null;
        var score = Score(one, other, words);
        return score >= LeastScore ? Pair(one, other, SameReason.Words, score, null) : null;
    }

    /// <summary>Of the words of two titles of one kind and brand, without brand, colour, kind and size, the share that both have, in percent (US offers, docs/PLAN_0.11.md, section 7.1).</summary>
    public static int TitleScore(string kindCode, string? brand, string one, string other) =>
        Score(new SameProduct(1, kindCode, brand, null, null, null, [], one, "", [], 0, []), new SameProduct(2, kindCode, brand, null, null, null, [], other, "", [], 0, []), []);

    private static int Score(SameProduct one, SameProduct other, Dictionary<long, HashSet<string>> words)
    {
        var (a, b) = (WordsOf(one, words), WordsOf(other, words));
        var all = a.Union(b).Count();
        return all == 0 ? 0 : (int)Math.Floor(100m * a.Intersect(b).Count() / all);
    }

    /// <summary>The words that can tell two things apart: not the brand, the colour, the words of the kind or the size.</summary>
    internal static HashSet<string> WordsOf(SameProduct product, Dictionary<long, HashSet<string>> known)
    {
        if (known.TryGetValue(product.Id, out var found))
            return found;
        var kind = ShopKinds.Get(product.KindCode);
        IEnumerable<string> words = ShopText.Words(ShopSize.Without(product.Title));
        if (product.Brand is not null)
            words = ShopBrands.Without([.. words], product.Brand);
        return known[product.Id] = [.. words.Except(ShopKinds.NameWords(kind)).Except(ShopKinds.SearchWords(kind)).Where(w => !Colours.Contains(w))];
    }

    /// <summary>New products with a current new price in a shop that was read, each with its cheapest one.</summary>
    private async Task<List<SameProduct>> ProductsAsync(DateOnly today, long[]? only, CancellationToken ct)
    {
        var items = db.ShopItems.AsNoTracking().Where(ShopQueries.Current(today))
            .Where(i => !i.LeftOut && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && i.Condition == ShopCondition.New && i.Price > 0 && !i.PriceFrom && i.AskedIn == null
                && i.PriceFor != PriceFor.NotSaid && i.Product!.Condition == ShopCondition.New);
        if (only is not null)
            items = items.Where(i => only.Contains(i.ProductId));
        var rows = await items.Select(i => new
        {
            i.Id, i.ProductId, i.ShopCode, ShopName = i.Shop!.Name, i.Price, i.Title, i.Barcode,
            i.Product!.KindCode, i.Product.Brand, i.Product.SizeAmount, i.Product.SizeUnit, i.Product.DeviceKey, i.Product.Apart, ProductBarcode = i.Product.Barcode,
        }).ToListAsync(ct);
        var products = rows.GroupBy(r => r.ProductId).Select(g =>
        {
            var cheapest = g.OrderBy(r => r.Price).ThenBy(r => r.Id).First();
            return new SameProduct(g.Key, cheapest.KindCode, cheapest.Brand, cheapest.SizeAmount, cheapest.SizeUnit, cheapest.DeviceKey, cheapest.Apart, cheapest.Title,
                cheapest.ShopName, [.. g.Select(r => r.ShopCode)], cheapest.Price, [.. g.Select(r => r.Barcode).Append(cheapest.ProductBarcode).OfType<string>()]);
        }).OrderBy(p => p.Id).ToList();
        // The model of a device is named by its cheapest current title that gives its key, which need not be the cheapest title. With the fields of the
        // shop, which can say the memory. Only of devices: the fields of all goods are large.
        var devices = products.Where(p => p.DeviceKey is not null).ToDictionary(p => p.Id);
        var named = new List<(decimal Price, long Id, long ProductId, string Shown)>();
        foreach (var chunk in rows.Where(r => devices.ContainsKey(r.ProductId)).Select(r => r.Id).Chunk(5000))
            foreach (var item in await db.ShopItems.AsNoTracking().Where(i => chunk.Contains(i.Id)).Select(i => new { i.Id, i.ProductId, i.Price, i.Brand, i.Title, i.Attributes }).ToListAsync(ct))
                if (devices[item.ProductId] is var device && ShopModels.Of(device.KindCode, item.Brand, item.Title, item.Attributes) is { } key && key.Key == device.DeviceKey)
                    named.Add((item.Price, item.Id, item.ProductId, key.Shown));
        var models = named.OrderBy(n => n.Price).ThenBy(n => n.Id).DistinctBy(n => n.ProductId).ToDictionary(n => n.ProductId, n => n.Shown);
        return [.. products.Select(p => models.TryGetValue(p.Id, out var model) ? p with { Model = model } : p)];
    }

    /// <summary>Pairs that the owner said are not the same, or skipped until after today.</summary>
    private async Task<HashSet<(long, long)>> SaidAsync(DateOnly today, long[]? only, CancellationToken ct)
    {
        var rows = db.ShopNotSame.AsNoTracking().Where(s => s.SkipUntil == null || s.SkipUntil > today);
        if (only is not null)
            rows = rows.Where(s => only.Contains(s.ProductA) && only.Contains(s.ProductB));
        return [.. (await rows.Select(s => new { s.ProductA, s.ProductB }).ToListAsync(ct)).Select(s => (s.ProductA, s.ProductB))];
    }
}

/// <summary>
/// The list of "Same product?" for a few minutes, one in the app: making it reads every current new price of the shops, and a page, another page
/// or a click would make it again. "Not the same" and "Skip" take their pair away at once; a join makes it again, because the joined product can
/// make other pairs. A new reading shows within <see cref="Life"/>; a join checks the pair again anyway (<see cref="ShopSorter.JoinAsync"/>).
/// </summary>
public sealed class ShopSameCache
{
    public static readonly TimeSpan Life = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private (DateOnly Day, DateTimeOffset At, List<SamePair> Pairs)? _kept;

    public async Task<List<SamePair>> PairsAsync(DateOnly today, DateTimeOffset now, Func<Task<List<SamePair>>> make)
    {
        lock (_lock)
            if (_kept is { } kept && kept.Day == today && now - kept.At < Life)
                return kept.Pairs;
        var pairs = await make();
        lock (_lock)
            _kept = (today, now, pairs);
        return pairs;
    }

    /// <summary>After "Not the same" or "Skip".</summary>
    public void Drop(long a, long b)
    {
        lock (_lock)
            if (_kept is { } kept)
                _kept = kept with { Pairs = [.. kept.Pairs.Where(p => (p.A.Id, p.B.Id) != (Math.Min(a, b), Math.Max(a, b)))] };
    }

    /// <summary>After a join.</summary>
    public void Clear()
    {
        lock (_lock)
            _kept = null;
    }
}
