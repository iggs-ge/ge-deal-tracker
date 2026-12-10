using System.Diagnostics;
using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

public enum ShopSuggestFor { Search, Kind, Brand, Shop, Name, Size }

/// <summary>
/// Helps to find the words: kinds, brands, shops and products for what was typed so far, and the word that was probably meant. All counts and words
/// are in memory, made of what is stored. Only the products are asked from the table finds.
/// </summary>
public sealed class ShopSuggest
{
    /// <summary>A pasted address can be long, a question not.</summary>
    public const int MaxLink = 2000, MaxQuestion = 200;
    private const int Kinds = 4, Brands = 3, Products = 6, InOwnList = 12, Sizes = 40, Looked = 100;
    /// <summary>With more goods than this a word that is there once is rather a mistake.</summary>
    internal const int Many = 20_000;
    /// <summary>Shorter words are too near to each other for a guess.</summary>
    private const int OneWrongFrom = 4, TwoWrongFrom = 8;

    /// <summary>A thing for another thing. "Samsung tv" is no case, until the question says so.</summary>
    private static readonly IReadOnlySet<string> ForPhones = ShopKinds.WithDescendants("phone-accessories");
    private static readonly string[] Accessory = [.. new[] { "case", "cover", "for", "strap", "protector", "holder", "ქეისი", "ყდა", "სამაგრი" }.SelectMany(ShopText.Words)];

    /// <param name="Shown">The cheapest current price.</param>
    private sealed record Thing(ShopProduct Product, string Name, string Title, string[] Words, int Current, ShopItem? Shown)
    {
        public string Kind => Product.KindCode;
    }

    /// <param name="Prices">Current ones.</param>
    private sealed record OfBrand(string Kind, string? Brand, int Prices, int Products);

    /// <param name="For">For whom, as the shop says it.</param>
    private sealed record OfSize(string Kind, string? Brand, string Size, int Products, ShopAudience? For);

    private readonly DateOnly _today;
    private readonly ILookup<string, OfBrand> _brands;
    private readonly ILookup<string, OfSize> _sizes;
    private readonly Dictionary<string, int> _kindCounts;
    private readonly List<(string Code, string[] Keys, int Count)> _shops;
    private readonly Dictionary<string, string> _shopNames;
    /// <summary>How often a word is there, with the spelling of the sites in Georgian letters.</summary>
    private readonly Dictionary<string, (int Count, string? Georgian)> _words = [];
    private string[] _sorted = [];

    public static async Task<ShopSuggest> LoadAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var sql = new FindSql();
        var current = sql.Current(today);
        var brands = await sql.ReadAsync(db, $"select kind_code, brand, sum(case when {current} then prices else 0 end)::int, count(*)::int from finds where product_id is not null group by 1, 2",
            r => new OfBrand(r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1), r.GetInt32(2), r.GetInt32(3)), ct);
        var sizes = await sql.ReadAsync(db, $"select kind_code, brand, size, count(*)::int, for_whom from finds, unnest(sizes) size where product_id is not null and {current} group by 1, 2, 3, 5",
            r => new OfSize(r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1), r.GetString(2), r.GetInt32(3), r.IsDBNull(4) ? null : Enum.Parse<ShopAudience>(r.GetString(4))), ct);
        var ofShop = (await sql.ReadAsync(db, $"select shop, count(*)::int from finds, unnest(shops) shop where product_id is not null and {current} group by 1", r => (Shop: r.GetString(0), Count: r.GetInt32(1)), ct))
            .ToDictionary(s => s.Shop, s => s.Count);
        var suggest = new ShopSuggest(brands, sizes, ofShop, await db.Shops.AsNoTracking().ToListAsync(ct), today);
        await foreach (var title in db.ShopItems.Select(i => i.Title).AsAsyncEnumerable().WithCancellation(ct))
            suggest.Learn(title);
        suggest.Sort(brands.Sum(b => b.Products) > Many);
        return suggest;
    }

    private ShopSuggest(List<OfBrand> brands, List<OfSize> sizes, Dictionary<string, int> ofShop, IReadOnlyList<Shop> shops, DateOnly today)
    {
        _today = today;
        _shopNames = shops.ToDictionary(s => s.Code, s => s.Name);
        (_brands, _sizes) = (brands.ToLookup(b => b.Kind), sizes.ToLookup(s => s.Kind));
        _kindCounts = ShopKinds.All.ToDictionary(k => k.Code, k => ShopKinds.WithDescendants(k.Code).Sum(c => _brands[c].Sum(b => b.Prices)));
        _shops = [.. shops.Select(s => (s.Code, ShopFinder.NamesOf(s).Select(n => ShopText.Join(ShopText.Words(n))).Distinct().ToArray(), ofShop.GetValueOrDefault(s.Code)))];

        foreach (var kind in ShopKinds.All)
            foreach (var text in (kind.Words ?? []).Append(kind.Name))
                Learn(text);
        foreach (var brand in brands.Where(b => b.Brand is not null))
            Learn(brand.Brand!);
    }

    private void Learn(string text)
    {
        foreach (var (original, word) in ShopText.Originals(text).Zip(ShopText.Words(text)))
            _words[word] = (_words.GetValueOrDefault(word).Count + 1, original == word ? _words.GetValueOrDefault(word).Georgian : original);
    }

    private void Sort(bool many)
    {
        if (many)
            foreach (var word in _words.Where(w => w.Value.Count < 2 || w.Key.Any(char.IsDigit)).Select(w => w.Key).ToList())
                _words.Remove(word);
        _sorted = [.. _words.Keys.Order(StringComparer.Ordinal)];
    }

    // ---- answers ----

    /// <param name="kind">Only of this kind and what is below it. For brands, sizes and products.</param>
    /// <param name="whom">For sizes: only of things for them. Children's shoes have no size 40.</param>
    public async Task<ShopSuggestDto> FindAsync(AppDbContext db, string? question, ShopSuggestFor wanted, string? kind, ShopAudience? whom, CancellationToken ct)
    {
        var text = question?.Trim() ?? "";
        if (IsLink(text))
        {
            // The product itself, so that a field can offer it, as Enter opens it.
            var linked = await LinkOfAsync(db, text, ct);
            return new(null, [], [], linked is { } id ? [.. (await ThingsAsync(db, new FindSql(), $"product_id = {id}", "product_id", ct)).Take(1).Select(Suggested)] : [], [], [], true, linked, null);
        }
        var kinds = kind is null ? null : ShopKinds.WithDescendants(kind);
        if (wanted is ShopSuggestFor.Size)
            return Empty with { Sizes = SizesOf(kinds, ShopText.Words(text), whom) };
        text = ShopText.Joined(text);
        if (ShopText.Words(text).Length == 0)
            return await FoundAsync(db, [], wanted, kinds, ct);

        var meant = Corrected(text);
        var meansKind = meant is not null && MeansKind(text, meant);
        // A Georgian word in Latin letters has several spellings, and the first that finds something is right. But "jaket" is rather a jacket than
        // a book of Jacques or a cardigan, which "zhaket" finds.
        foreach (var spelling in SearchText.Spellings(text))
            if (Corrected(spelling) is null && await FoundAsync(db, ShopText.Words(spelling), wanted, kinds, ct) is var found && HasAny(found)
                && !(meansKind && ((spelling != text && spelling != meant) || (found.Kinds.Count + found.Brands.Count + found.Shops.Count == 0 && !Array.TrueForAll(ShopText.Words(spelling), BeginsWord)))))
                return found with { Understood = Understand(spelling) };
        return meant is not null ? await FoundAsync(db, ShopText.Words(meant), wanted, kinds, ct) with { DidYouMean = meant, Understood = Understand(meant) } : Empty;
    }

    private static readonly ShopSuggestDto Empty = new(null, [], [], [], [], [], false, null, null);

    private static bool HasAny(ShopSuggestDto x) => x.Kinds.Count + x.Brands.Count + x.Products.Count + x.Shops.Count > 0;

    private async Task<ShopSuggestDto> FoundAsync(AppDbContext db, string[] words, ShopSuggestFor wanted, IReadOnlySet<string>? kinds, CancellationToken ct)
    {
        bool For(params ShopSuggestFor[] places) => places.Contains(wanted);
        var own = wanted == ShopSuggestFor.Search ? 1 : 0;
        return Empty with
        {
            Kinds = For(ShopSuggestFor.Search, ShopSuggestFor.Kind) ? [.. KindsOf(words).Take(own == 1 ? Kinds : InOwnList)] : [],
            Brands = For(ShopSuggestFor.Brand) || (own == 1 && words.Length > 0) ? [.. BrandsOf(words, kinds).Take(own == 1 ? Brands : InOwnList)] : [],
            Products = For(ShopSuggestFor.Search, ShopSuggestFor.Kind, ShopSuggestFor.Name) && words.Length > 0 ? await ProductsOfAsync(db, words, kinds, ct) : [],
            Shops = For(ShopSuggestFor.Shop) ? [.. ShopsOf(words).Take(InOwnList)] : [],
        };
    }

    private IEnumerable<ShopKindHitDto> KindsOf(string[] words)
    {
        if (words.Length == 0) // examples that have something
            return ShopKinds.All.Where(k => !ShopKinds.IsRest(k.Code)).Select(k => Hit(k, null)).Where(h => h.PriceCount > 0).OrderByDescending(h => h.PriceCount);
        var brand = ShopBrands.Find(words);
        var rest = brand is null ? words : ShopBrands.Without(words, brand);
        IEnumerable<ShopKindHitDto> ofBrand = brand is null ? []
            : (rest.Length > 0 ? ShopKinds.Search(rest) : ShopKinds.All.Where(k => !ShopKinds.Children(k.Code).Any())).Select(k => Hit(k, brand)).Where(h => h.PriceCount > 0)
                .OrderByDescending(h => rest.Length == 0 ? h.PriceCount : 0);
        var said = ShopKinds.Search(words).ToList();
        int Fit(ShopKind k) => ShopKinds.Covers(k, words) ? 0 : Begins(k, words) ? 1 : 2;
        return ofBrand.Concat(ShopKinds.All.Where(k => Begins(k, words)).Union(said).OrderBy(Fit).ThenByDescending(k => _kindCounts[k.Code] > 0)
            .ThenBy(k => said.Contains(k) ? said.IndexOf(k) : said.Count).ThenByDescending(k => _kindCounts[k.Code]).Select(k => Hit(k, null)));
    }

    /// <summary>All that was typed so far begins words of this kind: "jack" is also a jacket.</summary>
    private static bool Begins(ShopKind kind, string[] words) =>
        ShopKinds.SearchWords(kind).ToList() is var names && Array.TrueForAll(words, w => names.Exists(n => n.StartsWith(w, StringComparison.Ordinal)));

    private ShopKindHitDto Hit(ShopKind kind, string? brand) => new(kind.Code, kind.Name, brand is null ? _kindCounts[kind.Code] : CountOf(kind.Code, brand, null), brand, kind.NoReader);

    /// <summary>Current prices of the kind and everything below it. With a size the products that have it.</summary>
    public int CountOf(string kind, string? brand, string? size)
    {
        var same = brand is null ? null : ShopBrands.Same(brand);
        return ShopKinds.WithDescendants(kind).Sum(code => size is null ? _brands[code].Where(b => same?.Invoke(b.Brand) != false).Sum(b => b.Prices)
            : _sizes[code].Where(s => s.Size.Equals(size, StringComparison.OrdinalIgnoreCase) && same?.Invoke(s.Brand) != false).Sum(s => s.Products));
    }

    private IEnumerable<OfBrand> Of(IReadOnlySet<string>? kinds) => kinds is null ? _brands.SelectMany(b => b) : kinds.SelectMany(k => _brands[k]);

    /// <summary>The same brand as shops write it.</summary>
    public string[] SpellingsOf(string brand) => ShopBrands.Same(brand) is var same ? [.. Of(null).Select(b => b.Brand).Where(same).Distinct().OfType<string>()] : [];

    private IEnumerable<ShopOptionDto> BrandsOf(string[] words, IReadOnlySet<string>? kinds) => ShopBrands.Counted(Of(kinds).Select(b => (b.Brand, b.Prices)))
        .Where(b => ShopText.Words(b.Name) is var name && Array.TrueForAll(words, w => Array.Exists(name, n => n.StartsWith(w, StringComparison.Ordinal))) || ShopBrands.Find(words) == b.Name);

    private IEnumerable<ShopOptionDto> ShopsOf(string[] words) => _shops
        .Where(s => words.Length == 0 || Array.Exists(s.Keys, k => Array.TrueForAll(words, w => (" " + k).Contains(" " + w, StringComparison.Ordinal))))
        .OrderByDescending(s => s.Count).ThenBy(s => s.Code, StringComparer.Ordinal).Select(s => new ShopOptionDto(s.Code, _shopNames[s.Code], s.Count));

    private IReadOnlyList<ShopOptionDto> SizesOf(IReadOnlySet<string>? kinds, string[] words, ShopAudience? whom) =>
        [.. (kinds ?? ShopKinds.All.Select(k => k.Code)).Where(k => ShopKinds.Get(k).Sized is not null).SelectMany(k => _sizes[k])
            .Where(s => whom is null || s.For == whom || (s.For == ShopAudience.Unisex && whom != ShopAudience.Children))
            .Where(s => words.Length == 0 || ShopText.Join(ShopText.Words(s.Size)).StartsWith(ShopText.Join(words), StringComparison.Ordinal))
            .GroupBy(s => s.Size.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => new ShopOptionDto(g.Key, g.Key, g.Sum(s => s.Products))).OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal).Take(Sizes)];

    /// <summary>All words must fit. First what has them as whole words, then what begins with them, and a case for a phone behind the phones.</summary>
    private async Task<IReadOnlyList<ShopSuggestedDto>> ProductsOfAsync(AppDbContext db, string[] words, IReadOnlySet<string>? kinds, CancellationToken ct)
    {
        var accessory = words.Any(Accessory.Contains);
        var start = ShopText.Join(words);
        var sql = new FindSql();
        var things = await ThingsAsync(db, sql, FindSql.And([sql.Words(words), kinds is null ? null : sql.AnyOf("kind_code", kinds)]),
            $"{(accessory ? "" : sql.AnyOf("kind_code", ForPhones) + ", ")}not ({sql.Exactly([words.Select(w => new[] { w })])}), not ({sql.Current(_today)}), prices desc, product_id", ct);
        return [.. things.Where(t => ShopText.Has(t.Product.SearchText, words))
            .OrderBy(t => !accessory && (ForPhones.Contains(t.Kind) || ShopText.Words(t.Title).Any(Accessory.Contains)))
            .ThenByDescending(t => words.Count(t.Words.Contains))
            .ThenBy(t => !ShopText.Join(ShopText.Words(t.Title)).StartsWith(start, StringComparison.Ordinal) && !ShopText.Join(ShopText.Words(t.Name)).StartsWith(start, StringComparison.Ordinal))
            .ThenBy(t => t.Shown is null).ThenByDescending(t => t.Current).ThenBy(t => t.Product.Id).Take(Products).Select(Suggested)];
    }

    private ShopSuggestedDto Suggested(Thing t) => new(t.Product.Id, t.Name, t.Title, t.Kind, ShopKinds.Get(t.Kind).Name, t.Product.Brand, t.Product.SizeAmount, t.Product.SizeUnit,
        t.Shown?.Price, t.Shown?.PriceFor, t.Shown is null ? null : _shopNames[t.Shown.ShopCode]);

    private async Task<List<Thing>> ThingsAsync(AppDbContext db, FindSql sql, string where, string order, CancellationToken ct)
    {
        var ids = await sql.ProductsAsync(db, where, order, Looked, ct);
        return (await db.ShopProducts.AsNoTracking().Include(p => p.Items).Where(p => ids.Contains(p.Id)).ToListAsync(ct)).ConvertAll(product =>
        {
            var current = product.Items.FindAll(i => i.StateOf(_today) == ShopState.Current);
            var shown = current.OrderBy(i => i.Price).ThenBy(i => i.Id).FirstOrDefault();
            var title = (shown ?? product.Items.MinBy(i => i.Id)!).Title;
            return new Thing(product, ShopNames.Display(product, title), title, product.SearchText.Split(' '), current.Count, shown);
        });
    }

    // ---- what Enter opens ----

    /// <summary>Exactly what was typed: a kind with prices, with its brand and size, or the one product with this name. Null: the list of results.</summary>
    public async Task<string?> AnswerAsync(AppDbContext db, string question, CancellationToken ct)
    {
        var text = question.Trim();
        if (IsLink(text))
            return await LinkOfAsync(db, text, ct) is { } linked ? Address(linked) : null;
        text = ShopText.Joined(text);
        // Other spellings are for Georgian in Latin letters. When the words, or what they are near, begin names of kinds, another spelling may only open
        // one of these: "fan" opens no pan, and "jaket" no ჟაკეტი. "kveli" is near "qveli", a name of cheese, so its spelling "qveli" opens cheese.
        var near = Corrected(text) is { } corrected ? ShopText.Words(corrected) : null; // once: it reads every known word
        var named = ShopKinds.All.Where(k => Begins(k, ShopText.Words(text)) || near is not null && Begins(k, near)).Select(k => k.Code).ToHashSet();
        foreach (var spelling in SearchText.Spellings(text))
            if (Understand(spelling) is { } understood && (spelling == text || named.Count == 0 || named.Contains(understood.KindCode)))
                return understood.Path;
        var name = ShopText.Join(ShopText.Words(text));
        if (name.Length == 0)
            return null;
        var brand = ShopBrands.Same(ShopBrands.Name(text) ?? text);
        // Some shops write only the brand as the title, and then it is not the name of this one thing.
        var sql = new FindSql();
        // The name has its amount in one way, and the title in another one.
        var words = ShopText.Words(ShopSize.Without(text)) is { Length: > 0 } rest ? rest : ShopText.Words(text);
        var things = await ThingsAsync(db, sql, sql.Words(words), "length(words), product_id", ct);
        return things.FindAll(t => ShopText.Join(ShopText.Words(t.Title)) == name || ShopText.Join(ShopText.Words(t.Name)) == name) is [var only]
            && Of(null).Where(b => brand(b.Brand)).Sum(b => b.Products) <= (brand(only.Product.Brand) ? 1 : 0) ? Address(only.Product.Id) : null;
    }

    private static string Address(long product) => $"/shops/products/{product}";

    /// <summary>"Boots 42", "coca cola 2l", "samsung tv". Null when a word is left that says something else, or when there is no such price.</summary>
    private ShopUnderstoodDto? Understand(string question)
    {
        var amount = ShopSize.Parse(question);
        // "Galaxy 5g" is no weight, so a question is also understood without its size.
        return (amount is { } a && ShopText.Words(ShopSize.Without(question)) is { Length: > 0 } rest ? Understand(rest, ShopSize.Text(a.Amount, a.Unit)) : null)
            ?? Understand(ShopText.Words(question), null);
    }

    private ShopUnderstoodDto? Understand(string[] words, string? size)
    {
        if (words.Length == 0)
            return null;
        var brand = ShopBrands.Find(words);
        if (brand is not null && Understand(ShopBrands.Without(words, brand), brand, size) is { } ofBrand)
            return ofBrand;
        return Understand(words, null, size);
    }

    private ShopUnderstoodDto? Understand(string[] words, string? brand, string? size)
    {
        if (words.Length == 0)
            // Only a brand: "coca cola" is cola, when it has nothing else here. "Samsung" is no phone case.
            return brand is not null && ShopBrands.Same(brand) is var same
                && Of(null).Where(b => b.Prices > 0 && same(b.Brand)).Select(b => b.Kind).Distinct().Where(k => CountOf(k, brand, size) > 0).ToList() is [var only] ? Understood(ShopKinds.Get(only), brand, size) : null;
        // "xbox" or "iphone" is not every console or phone.
        if (words.Any(ShopBrands.IsMakeOrModel))
            return null;
        foreach (var kind in ShopKinds.Search(words))
        {
            if (ShopKinds.Covers(kind, words))
                return Understood(kind, brand, size);
            if (size is null && kind.Sized is not null && Array.Find(words, w => w.Length <= 5 && ShopKinds.Covers(kind, [.. words.Where(x => x != w)]) && words.Length > 1
                    && CountOf(kind.Code, brand, w) > 0) is { } name)
                return Understood(kind, brand, name.ToUpperInvariant());
        }
        return null;
    }

    private ShopUnderstoodDto? Understood(ShopKind kind, string? brand, string? size)
    {
        if (CountOf(kind.Code, brand, size) is not (> 0 and var count))
            return null;
        var filters = new[] { ("brand", brand), ("size", size) }.Where(f => f.Item2 is not null).Select(f => $"{f.Item1}={Uri.EscapeDataString(f.Item2!)}").ToList();
        return new(kind.Code, kind.Name, brand, size, count, $"/shops/kind/{kind.Code}" + (filters.Count > 0 ? "?" + string.Join('&', filters) : ""));
    }

    /// <summary>Sizes of clothes that are in stock, or how much is in one piece.</summary>
    public static IEnumerable<string> SizesOf(ShopProduct product, ShopItem item) =>
        item.Sizes.Count > 0 ? item.Sizes.Where(s => s.InStock != false).Select(s => s.Name)
            : product is { SizeAmount: { } amount, SizeUnit: { } unit } ? [ShopSize.Text(amount, unit)] : [];

    // ---- addresses ----

    public static bool IsLink(string text) =>
        text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    public static async Task<long?> LinkOfAsync(AppDbContext db, string link, CancellationToken ct)
    {
        if (LinkKey(link) is not { } key)
            return null;
        var sql = new FindSql();
        // "+ 0": without it PostgreSQL walks the index of product_id through all rows for a link that is not there, and not the index of words.
        return (await sql.ProductsAsync(db, sql.Link(key), "product_id + 0", 1, ct)) is [var product] ? product : null;
    }

    /// <summary>The same page from a newsletter, from a search and from the browser is one page.</summary>
    public static string? LinkKey(string link) =>
        link.Length <= MaxLink && Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.IdnHost.ToLowerInvariant() is { Length: > 0 } host
            ? $"{(host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host)}{Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/')}?{Uri.UnescapeDataString(PublicAddress.WithoutCampaign(uri.GetLeftPart(UriPartial.Query)).Split('?', 2) is [_, var query] ? query : "")}"
            : null;

    // ---- a wrong letter ----

    /// <summary>The question with the words that were probably meant. Null when each word is the beginning of something, or when nothing is near.</summary>
    private string? Corrected(string question)
    {
        var originals = ShopText.Originals(question);
        var words = ShopText.Words(question);
        var changed = false;
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i].Length < OneWrongFrom || words[i].Any(char.IsDigit) || ShopBrands.IsMakeOrModel(words[i]) || IsKnown(words[i]))
                continue;
            var allowed = words[i].Length >= TwoWrongFrom ? 2 : 1;
            // Near a maker or a model it can only be one of those: "chanell" is no "channel".
            var nearMake = ShopBrands.MakesAndModels.Any(m => Math.Abs(m.Length - words[i].Length) <= allowed && Distance(words[i], m) <= allowed);
            var near = _words.Where(w => !w.Key.Any(char.IsDigit) && w.Key.Length >= OneWrongFrom - 1 && Math.Abs(w.Key.Length - words[i].Length) <= allowed && (!nearMake || ShopBrands.IsMakeOrModel(w.Key)))
                .Select(w => (w.Key, w.Value, Distance: Distance(words[i], w.Key))).Where(w => w.Distance <= allowed)
                .OrderBy(w => w.Distance).ThenBy(w => w.Key[0] != words[i][0]).ThenByDescending(w => ShopKinds.IsWord(w.Key)).ThenByDescending(w => w.Value.Count).ThenBy(w => w.Key, StringComparer.Ordinal).ToList();
            if (near.Count == 0)
                return null;
            originals[i] = originals[i] != words[i] && near[0].Value.Georgian is { } georgian ? georgian : near[0].Key;
            changed = true;
        }
        return changed ? string.Join(' ', originals) : null;
    }

    /// <summary>The question with the words that were probably meant, when the new words are words of kinds: "jaket" is a jacket, "mlik" milk. Else null.</summary>
    public string? Meant(string question) => Corrected(question) is { } meant && MeansKind(question, meant) ? meant : null;

    private static bool MeansKind(string question, string meant) => ShopText.Words(meant).Except(ShopText.Words(question)).All(ShopKinds.IsWord);

    /// <summary>It begins a word that we know.</summary>
    private bool BeginsWord(string word)
    {
        var at = Array.BinarySearch(_sorted, word, StringComparer.Ordinal);
        return at >= 0 || (~at < _sorted.Length && _sorted[~at].StartsWith(word, StringComparison.Ordinal));
    }

    /// <summary>It begins a word that we know, or it is one with another ending. "Jaket" is rather a jacket than Jake with a Georgian ending.</summary>
    private bool IsKnown(string word)
    {
        if (BeginsWord(word))
            return true;
        var forms = SearchText.Forms(word);
        return Array.Exists(forms, ShopKinds.IsWord) || (Array.Exists(forms, _words.ContainsKey) && !_words.Keys.Any(w => ShopKinds.IsWord(w) && Math.Abs(w.Length - word.Length) <= 1 && Distance(word, w) == 1));
    }

    /// <summary>Letters that are changed, missing, extra, or two next to each other that are swapped.</summary>
    public static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
            d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++)
            d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }
}

/// <summary>Keeps the words until something new was read, or until the next day: then other prices count. With many goods an hour is soon enough.</summary>
public sealed class ShopWords
{
    private static readonly TimeSpan Kept = TimeSpan.FromHours(1);
    private readonly SemaphoreSlim _one = new(1);
    private ((DateOnly Day, long Count, long Last) Of, ShopSuggest Words, long At)? _built;

    public async Task<ShopSuggest> GetAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        await _one.WaitAsync(ct);
        try
        {
            if (_built is { } kept && kept.Of.Day == today && kept.Of.Count > ShopSuggest.Many && Stopwatch.GetElapsedTime(kept.At) < Kept)
                return kept.Words;
            // Whoever changes a row writes a new one.
            var of = (await new FindSql().ReadAsync(db, "select count(*), coalesce(max(id), 0) from finds", r => (today, r.GetInt64(0), r.GetInt64(1)), ct))[0];
            if (_built is not { } built || built.Of != of)
                _built = built = (of, await ShopSuggest.LoadAsync(db, today, ct), 0);
            _built = built with { At = Stopwatch.GetTimestamp() };
            return built.Words;
        }
        finally
        {
            _one.Release();
        }
    }
}
