using System.Collections.Concurrent;
using System.Text.Json;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>One line of shop-kinds.json.</summary>
/// <param name="En">What the customer sees. Null: the code is one of category-tree.json, and so is its name.</param>
/// <param name="Words">Names of the kind: they find it in a search and in a title, and they find its products.</param>
/// <param name="Marks">Other words that show the kind, such as a brand or "potato". They do not find the other products of the kind.</param>
/// <param name="Not">A title with one of these is not of this kind.</param>
/// <param name="Device">A title with a word such as case, holder or cable is something for it, not the thing itself.</param>
/// <param name="Fixed">Words that a title of this kind can have or not, without being another product.</param>
/// <param name="Unit">In which it is compared: l, kg, piece or m2.</param>
/// <param name="Mixed">Different things (cucumbers and oranges), so a price per unit far below the others means nothing.</param>
/// <param name="ByWeight">Without a real barcode, "1კგ" in the title means that the price is for 1 kg. Also for what is below it.</param>
/// <param name="Keeps">May be stored. Also for what is below it.</param>
/// <param name="Sized">Has sizes and is for women, men or children. Also for what is below it.</param>
/// <param name="NewYear">tree, table, presents or warm. Also for what is below it.</param>
/// <param name="Rest">Only what could not be recognised. The same is true for every kind with others below it.</param>
/// <param name="NoReader">No shop lets a program read it.</param>
/// <param name="Sites">Source code to the categories of the site that belong here.</param>
/// <param name="Geostat">Names of goods in the price numbers of Geostat that are of this kind.</param>
/// <param name="Resell">False: never an idea or a niche to resell (docs/PLAN_MARKET.md, section 8.3). Also for what is below it.</param>
/// <param name="Large">Needs a car or a van. Also for what is below it.</param>
public sealed record ShopKind(
    string Code, string? Parent = null, string? En = null, string[]? Words = null, string[]? Marks = null, string[]? Not = null, bool Device = false, string[]? Fixed = null,
    string? Unit = null, bool Mixed = false, bool? ByWeight = null, bool? Keeps = null, ShopSizeType? Sized = null, string? NewYear = null, bool Rest = false, bool NoReader = false,
    Dictionary<string, string[]>? Sites = null, string[]? Geostat = null, bool? Resell = null, bool? Large = null)
{
    public string Name => En ?? ShopKinds.TreeNames[Code];
}

/// <summary>The kinds of new goods (docs/TECHNICAL_SHOPS.md, section 4.1). A file in the code, because the common tree belongs to second-hand.</summary>
public static class ShopKinds
{
    /// <summary>Takes what fits nowhere.</summary>
    public const string Other = "other";

    internal static readonly Dictionary<string, string> TreeNames = CategorySeed.Flatten().ToDictionary(n => n.Node.Code, n => n.Node.LabelEn);

    /// <summary>In the order of the file. What a kind does not say itself it has from the one above it.</summary>
    public static IReadOnlyList<ShopKind> All { get; } = Read();

    private static readonly Dictionary<string, ShopKind> ByCode = All.ToDictionary(k => k.Code);
    private static readonly Dictionary<string, int> Order = All.Select((k, i) => (k.Code, i)).ToDictionary(x => x.Code, x => x.i);
    private static readonly ILookup<string?, ShopKind> Below = All.ToLookup(k => k.Parent);
    private static readonly Dictionary<(string Site, string Category), ShopKind> BySite = All
        .SelectMany(k => (k.Sites ?? []).SelectMany(s => s.Value.Select(c => (Key: (s.Key, c), Kind: k)))).ToDictionary(x => x.Key, x => x.Kind);

    private enum Role { Word, Mark, Not }

    /// <param name="Kind">Its place in <see cref="All"/>.</param>
    /// <param name="Length">Letters of all its words. The longest entry decides.</param>
    private sealed record Entry(int Kind, Role Role, Word[] Words, int Length);

    /// <param name="Key">Without its ending, see <see cref="ShopText.Stem"/>.</param>
    /// <param name="Latin">A Georgian word as an address of a site writes it.</param>
    private readonly record struct Word(string Text, string Key, string? Latin);

    /// <summary>
    /// Words of a title, without their endings. Two Georgian letters can share one Latin letter ("ჭირი" is the plague, "ჩირი" is dried fruit), so Georgian
    /// is compared with Georgian as it is written, and only a word in Latin letters with the Latin form of a Georgian one.
    /// </summary>
    private sealed class Said
    {
        private readonly HashSet<string> _keys = [];

        public Said(IEnumerable<string> words)
        {
            foreach (var word in words)
            {
                _keys.Add(ShopText.Stem(word));
                if (char.IsAsciiLetter(word[0]))
                    _keys.Add(LatinKey(word));
            }
        }

        public IEnumerable<string> Keys => _keys;

        public bool Has(Word word) => _keys.Contains(word.Key) || (word.Latin is not null && _keys.Contains(word.Latin));

        public bool Has(Word[] entry) => Array.TrueForAll(entry, Has);
    }

    private static readonly string[] ForWords = ["for", "для"];

    /// <summary>Every entry under the first of its words, so that a title is compared only with those that it can have.</summary>
    private static readonly Dictionary<string, List<Entry>> Index = [];
    private static readonly Entry[][] Entries = ReadEntries();

    private static readonly ConcurrentDictionary<string, IReadOnlyList<string>> SearchWordsOf = new();
    private static readonly HashSet<string> NamesOfAll = [.. All.SelectMany(SearchWords)];

    /// <summary>What shops sell, by its groups: their kinds are looked for in every title.</summary>
    private static readonly ConcurrentDictionary<string, bool[]> SoldByGroups = new();

    /// <summary>What a shop sells, each with everything below it. Words of a title are looked for in these groups only: a shoe "TH PLATE" is no dish.</summary>
    private static readonly Dictionary<string, string[]> Groups = new()
    {
        [SourceCodes.Biblusi] = ["presents", "kids", "books", "new-year"], [SourceCodes.Europroduct] = ["food", "household", "pets"], [SourceCodes.Zgapari] = ["food", "household", "pets"],
        [SourceCodes.Topsport] = ["fashion", "sport", "kids", "textiles"], [SourceCodes.Dressup] = ["fashion", "sport", "kids"],
        [SourceCodes.Alta] = ["tech", "appliances"], [SourceCodes.Babyhouse] = ["kids", "new-year"],
    };

    /// <summary>Dressup has other things too, in lists of their own.</summary>
    private static readonly string[] GroupsOfOtherLists = ["new-year", "home-garden"];

    private static readonly bool[] Everything = [.. All.Select(_ => true)];

    /// <summary>Something for a device, not the device.</summary>
    private static readonly Word[][] ForDevices = Split(["case", "cover", "protector", "for", "holder", "charger", "cable", "strap", "sleeve", "bag", "backpack", "stand", "keyboard", "mount", "skin", "toploader",
        "ქეისი", "დამცავი", "დამჭერი", "დამტენი", "ჩანთა", "კაბელი", "სამაგრი", "საკიდი", "ზურგჩანთა", "чехол", "для", "кабель", "зарядка", "держатель", "стекло"]);

    private static readonly Word[][] Tobacco = Split(["სიგარეტი", "სიგარეტის", "თამბაქო", "თამბაქოს", "სიგარა", "ჰითსი", "ვეიპი", "cigarette", "cigarettes", "cigar", "cigars", "tobacco", "heets", "iqos", "vape", "terea"]);

    public static ShopKind? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);

    /// <summary>A kind that the file does not have any more.</summary>
    public static ShopKind Get(string code) => Find(code) ?? ByCode[Other];

    public static IEnumerable<ShopKind> Children(string? code) => Below[code];

    /// <summary>The kind itself and everything below it.</summary>
    public static IReadOnlySet<string> WithDescendants(string code)
    {
        var result = new List<string> { code };
        for (var i = 0; i < result.Count; i++)
            result.AddRange(Below[result[i]].Select(k => k.Code));
        return result.ToHashSet();
    }

    /// <summary>What is here was not recognised any better.</summary>
    public static bool IsRest(string code) => Get(code) is { Rest: true } || Below[code].Any();

    public static bool IsTobacco(string title) => new Said(ShopText.Originals(title)) is var words && Array.Exists(Tobacco, words.Has);

    /// <summary>
    /// Where a thing belongs: by what the customer said about the category, by the category of the site, then by the words of its title. Between two
    /// kinds nothing is guessed, then it stays in the group above them, or in <see cref="Other"/>.
    /// </summary>
    /// <param name="siteCategory">Slug, number or name.</param>
    /// <param name="listKind">What the list mostly brings in which it stood. Better than nothing.</param>
    /// <param name="sells">Groups of the shop, when the customer added it. Else they are known by its source.</param>
    /// <param name="chosen">What the customer said about this category.</param>
    public static ShopKind Of(string? source, string? siteCategory, string title, string? listKind = null, string[]? sells = null, string? chosen = null)
    {
        var words = ShopText.Originals(title);
        var sold = Sold(source, listKind, sells);
        var group = Find(chosen);
        if (group is not null)
            return Below[group.Code].Any() ? Best(SoldBy([group.Code]), words) ?? group : group;
        if (ShopSites.Find(source)?.TitlesFirst == true && Best(sold, words) is { } said)
            return said;
        group = source is not null && siteCategory is not null ? BySite.GetValueOrDefault((source, siteCategory)) : null;
        // Many sites write the kind itself there: "ქურთუკი ნაჭრის".
        if (group is null && siteCategory is not null && !HasKind(source, siteCategory) && ShopText.Originals(siteCategory) is var name
            && (group = Best(sold, name) ?? Best(SoldNames(source, sold), name)) is not null && Names(words) is { } named && named != group)
            return named;
        if (group is not null && IsNot(group, words))
        {
            // The title says that the category does not fit: lights for New Year stand under "lighting".
            if (Best(sold, words) is { } better)
                return better;
            group = Find(group.Parent);
        }
        if (group is null)
            return Best(sold, words) ?? Get(listKind ?? Other);
        if (!Below[group.Code].Any())
            return group;
        return Best(SoldBy([group.Code]), words) ?? Best(group.Parent is { } parent ? SoldBy([parent]) : sold, words) ?? group;

        // A shop puts its freezers under "fridges": the title has the name of another kind near it, and no word of this one.
        ShopKind? Names(string[] title) => !Below[group.Code].Any() && new Said(title) is var said && !Array.Exists(Entries[Order[group.Code]], e => e.Role != Role.Not && said.Has(e.Words))
            && Best(SoldBy([TopOf(group)]), title) is { } other && !Below[other.Code].Any() && Array.Exists(Entries[Order[other.Code]], e => e.Role == Role.Word && said.Has(e.Words)) ? other : null;
    }

    private static string TopOf(ShopKind kind) => kind.Parent is { } parent ? TopOf(Get(parent)) : kind.Code;

    /// <summary>A title can say this kind there. Also true when the file gives the kind to a category of the site.</summary>
    internal static bool IsSold(string source, string? listKind, string kind) =>
        Get(kind) is var known && (known.Sites?.ContainsKey(source) == true || Sold(source, listKind)[Order[known.Code]]);

    /// <summary>The key of a list whose kind the row says. Its words prove nothing: the hair care "Food-For-Soft" is no food.</summary>
    private static bool HasKind(string? source, string key) => ShopSites.Find(source)?.Lists!.Any(l => l.In?.GetValueOrDefault(key) is not null) == true;

    /// <summary>A shop can have more than its main groups, so the name of a category may say any kind. Not in shops for cars only: a mirror is no decor there.</summary>
    private static bool[] SoldNames(string? source, bool[] sold) => ShopSites.Find(source)?.Sells is ["car"] ? sold : Everything;

    private static bool[] Sold(string? source, string? listKind, string[]? sells = null)
    {
        var groups = sells ?? (source is null ? null : Groups.GetValueOrDefault(source) ?? ShopSites.Find(source)?.Sells);
        if (groups is null)
            return Everything;
        return SoldBy([.. groups, .. source == SourceCodes.Dressup && listKind is not null && !WithDescendants("fashion").Contains(listKind) ? GroupsOfOtherLists : [],
            .. listKind is null or Other ? Array.Empty<string>() : [listKind]]);
    }

    private static bool[] SoldBy(string[] groups) => SoldByGroups.GetOrAdd(string.Join(' ', groups), _ => groups.SelectMany(WithDescendants).ToHashSet() is var codes
        ? [.. All.Select(k => codes.Contains(k.Code))] : []);

    /// <summary>The longest words win, and the lowest kind. Between two: the group that has both. Null without a word, or when nothing has both.</summary>
    private static ShopKind? Best(bool[] among, string[] words)
    {
        // "Chair for a car" is a chair: what stands behind "for" counts only when nothing stands before it.
        if (Array.FindIndex(words, w => ForWords.Contains(w)) is > 0 and var at && Best(among, words[..at], words) is { } before)
            return before;
        return Best(among, words, words);
    }

    private static ShopKind? Best(bool[] among, string[] words, string[] all)
    {
        var said = new Said(words);
        Dictionary<int, int>? found = null;
        foreach (var key in said.Keys)
            foreach (var entry in Index.GetValueOrDefault(key) ?? [])
                if (among[entry.Kind] && entry.Role != Role.Not && entry.Length > (found?.GetValueOrDefault(entry.Kind) ?? 0) && said.Has(entry.Words))
                    (found ??= [])[entry.Kind] = entry.Length;
        if (found is null)
            return null;
        var title = new Said(all);
        var kinds = found.Where(f => !IsNot(All[f.Key], title)).Select(f => (Kind: All[f.Key], Length: f.Value)).ToList();
        if (kinds.Exists(k => !Below[k.Kind.Code].Any()))
            kinds.RemoveAll(k => Below[k.Kind.Code].Any());
        if (kinds.Count == 0)
            return null;
        var longest = kinds.Max(k => k.Length);
        var best = kinds.FindAll(k => k.Length == longest);
        return best.Count == 1 ? best[0].Kind : GroupOf([.. best.Select(k => k.Kind)]);
    }

    private static ShopKind? GroupOf(ShopKind[] kinds)
    {
        for (var group = Find(kinds[0].Parent); group is not null; group = Find(group.Parent))
            if (WithDescendants(group.Code) is var codes && Array.TrueForAll(kinds, k => codes.Contains(k.Code)))
                return group;
        return null;
    }

    /// <summary>The title has a word that this kind never has: a "Keratin Protect Dryer" is no washing machine.</summary>
    internal static bool IsNot(ShopKind kind, string[] words) => IsNot(kind, new Said(words));

    private static bool IsNot(ShopKind kind, Said words) =>
        (kind.Device && Array.Exists(ForDevices, words.Has)) || Array.Exists(Entries[Order[kind.Code]], e => e.Role == Role.Not && words.Has(e.Words));

    /// <summary>Kinds that a question means, the best first. All words of one entry must be in it, with or without their endings.</summary>
    /// <param name="question">In Latin letters, because people write Georgian so. Russian stays.</param>
    public static IReadOnlyList<ShopKind> Search(IReadOnlyList<string> question)
    {
        var words = new Said(question.SelectMany(SearchText.Forms));
        return [.. All.Select((k, i) => (Kind: k, Order: i, Length: Entries[i].Where(e => e.Role != Role.Not && words.Has(e.Words)).Select(e => e.Length).DefaultIfEmpty().Max()))
            .Where(x => x.Length > 0).OrderByDescending(x => x.Length).ThenBy(x => x.Order).Select(x => x.Kind)];
    }

    /// <summary>The question says nothing more than this kind.</summary>
    /// <param name="marks">Also a mark: "iphone" covers phones.</param>
    public static bool Covers(ShopKind kind, IReadOnlyList<string> question, bool marks = true)
    {
        var words = question.Select(w => new Said(SearchText.Forms(w))).ToList();
        return Array.Exists(Entries[Order[kind.Code]], e => (e.Role == Role.Word || marks && e.Role == Role.Mark) && words.TrueForAll(w => Array.Exists(e.Words, w.Has)));
    }

    /// <summary>A word of the names of the kinds. Such a word is meant more often than one of a title.</summary>
    internal static bool IsWord(string word) => NamesOfAll.Contains(word);

    /// <summary>For the search in products.</summary>
    public static IReadOnlyList<string> SearchWords(ShopKind kind) => SearchWordsOf.GetOrAdd(kind.Code, _ =>
        [.. ShopText.Words(kind.Name).Concat((kind.Words ?? []).SelectMany(ShopText.Words)).Distinct()]);

    /// <summary>Words that say nothing about which product of this kind it is.</summary>
    internal static IEnumerable<string> NameWords(ShopKind kind) => (kind.Fixed ?? []).SelectMany(ShopText.Words);

    private static Entry[][] ReadEntries()
    {
        Entry[] Of(int kind, string[]? texts, Role role) => [.. Split(texts).Select(w => new Entry(kind, role, w, w.Sum(x => ShopText.Words(x.Text)[0].Length)))];
        Entry[][] entries = [.. All.Select((k, i) => (Entry[])[.. Of(i, k.Words, Role.Word), .. Of(i, k.Marks, Role.Mark), .. Of(i, k.Not, Role.Not)])];
        foreach (var entry in entries.SelectMany(e => e))
            foreach (var key in new[] { entry.Words[0].Key, entry.Words[0].Latin }.OfType<string>().Distinct())
            {
                if (!Index.TryGetValue(key, out var list))
                    Index[key] = list = [];
                list.Add(entry);
            }
        return entries;
    }

    private static Word[][] Split(string[]? entries) => [.. (entries ?? []).Select(e => ShopText.Originals(e).Select(w => new Word(w, ShopText.Stem(w),
        w.Any(SearchText.IsGeorgian) ? LatinKey(SearchText.Normalize(w)) : null)).ToArray()).Where(w => w.Length > 0)];

    /// <summary>"skamebi" and "skami" are both "სკამი". The mark keeps it apart from an English word.</summary>
    private static string LatinKey(string word) => "~" + ShopText.WithoutVowel(ShopText.Cut(word, 3, "ebi", "i", "a"));

    private static ShopKind[] Read()
    {
        using var file = typeof(ShopKinds).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-kinds.json")!;
        var kinds = JsonSerializer.Deserialize<ShopKind[]>(file, JsonDefaults.Storage)!;
        var done = new Dictionary<string, ShopKind>(); // parents stand before their children
        foreach (var kind in kinds)
        {
            var above = kind.Parent is null ? null : done[kind.Parent];
            done[kind.Code] = kind with
            {
                ByWeight = kind.ByWeight ?? above?.ByWeight ?? false, Keeps = kind.Keeps ?? above?.Keeps ?? false,
                Sized = kind.Sized ?? above?.Sized, NewYear = kind.NewYear ?? above?.NewYear, Resell = kind.Resell ?? above?.Resell ?? true, Large = kind.Large ?? above?.Large ?? false,
            };
        }
        return [.. done.Values];
    }
}
