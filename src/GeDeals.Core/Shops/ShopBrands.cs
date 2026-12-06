using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>Spellings of brands from shop-brands.json, the name that is shown first. Those seen on a site, and large ones whose name is no other word: "Fairy" and "Ariel" are toys too.</summary>
public static partial class ShopBrands
{
    private const int ShortestName = 3;

    private static readonly string[][] Known = Read();
    /// <summary>The longest spelling first: "pepsi cola" before "pepsi".</summary>
    private static readonly (string[] Words, string Name)[] Spellings =
        [.. Known.SelectMany(b => b.Select(s => (Words: ShopText.Words(s), Name: b[0]))).OrderByDescending(s => s.Words.Sum(w => w.Length))];
    private static readonly Dictionary<string, string> Names = Spellings.DistinctBy(s => ShopText.Join(s.Words)).ToDictionary(s => ShopText.Join(s.Words), s => s.Name);

    /// <summary>What sites write when there is none. As a brand it would join the sugar of two shops.</summary>
    private static readonly HashSet<string> None = ["no brand", "non brand", "non branded", "unbranded", "no name", "pl"];

    /// <summary>The brand that the site names, else a known one in the title. Some sites write "milk" there.</summary>
    public static string? Of(string? brand, string title, ShopKind kind) =>
        (SaysTheKind(brand, kind) ? null : Name(brand)) ?? (ShopText.Words(title) is var words && Find(words) is { } known ? known : kind.Device ? OfSeries(words) : null);

    /// <summary>"iPhone 15" has no maker in its title. Only for the device: a case for it is of anybody.</summary>
    private static string? OfSeries(string[] words) => Array.Find(Series, s => Stands(words, [s.Word])).Brand;

    internal static bool IsSeries(string word) => Array.Exists(Series, s => s.Word == word);

    private static readonly (string Word, string Brand)[] Series = [("iphone", "Apple"), ("ipad", "Apple"), ("macbook", "Apple"), ("imac", "Apple"), ("galaxy", "Samsung"), ("playstation", "Sony")];

    /// <summary>Words of one word that name a maker or a model: brands, series and the names of the catalog ("ps5", "lego").</summary>
    internal static readonly HashSet<string> MakesAndModels =
        [.. Names.Keys.Where(k => !k.Contains(' ')), .. Series.Select(s => s.Word), .. SearchChoices.NameSpellings.Where(n => !n.Contains(' '))];

    /// <summary>Such a word narrows a kind to its goods, and it is no beginning of another word: "chanel" is no "channel", "xbox" no other console.</summary>
    public static bool IsMakeOrModel(string word) => MakesAndModels.Contains(word);

    /// <summary>"Rdze" as the brand of a milk.</summary>
    internal static bool SaysTheKind(string? brand, ShopKind kind) => ShopText.Words(brand).All(ShopKinds.SearchWords(kind).Contains);

    /// <summary>What stands between two slashes or in quotation marks, without percents and sizes. Some shops write the brand there, and other words.</summary>
    private static IEnumerable<string> Marked(string title) =>
        Mark().Matches(title).Select(m => Percent().Replace(ShopSize.Without(m.Groups["text"].Value), " ").Trim()).Where(t => t.Length >= ShortestName);

    /// <summary>Only what is surely wrong in the stored brand of an item, or what its title surely says.</summary>
    internal static string? Repaired(ShopItem item)
    {
        var kind = ShopKinds.Get(item.KindCode);
        var words = ShopText.Words(item.Title);
        if (item.Brand is not { } brand)
            return Find(words);
        if (Name(brand) is not { } clean || SaysTheKind(brand, kind))
            return Find(words);
        var spelling = ShopText.Words(brand);
        return IndexOf(words, spelling) >= 0 && !Stands(words, spelling) ? Find(words)
            : Names.ContainsKey(ShopText.Join(spelling)) || Quote().IsMatch(brand) ? clean : brand;
    }

    /// <summary>The same brand in any of its spellings.</summary>
    public static Func<string?, bool> Same(string brand)
    {
        var key = ShopIdentity.Plain(brand);
        var known = new Dictionary<string, bool>();
        return other => other is not null && (known.TryGetValue(other, out var same) ? same : known[other] = ShopIdentity.Plain(other) == key);
    }

    /// <summary>Each brand once, in the spelling that is seen most, those with the most prices first.</summary>
    public static IReadOnlyList<ShopOptionDto> Counted(IEnumerable<(string? Brand, int Count)> brands) =>
        [.. brands.Where(b => b.Brand is not null).GroupBy(b => b.Brand!).Select(g => (Brand: g.Key, Count: g.Sum(b => b.Count))).GroupBy(b => ShopIdentity.Plain(b.Brand))
            .Select(g => (g.OrderByDescending(b => b.Count).ThenBy(b => b.Brand, StringComparer.Ordinal).First().Brand, Count: g.Sum(b => b.Count)))
            .Select(b => new ShopOptionDto(b.Brand, b.Brand, b.Count)).OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal)];

    /// <summary>They write the brand between slashes or in quotation marks.</summary>
    internal static readonly string[] SitesWithMarks = [SourceCodes.Europroduct, SourceCodes.Zgapari];

    /// <summary>The brands that the other sites name, in the spelling that is seen most.</summary>
    internal static async Task<Dictionary<string, string>> OfOtherSitesAsync(AppDbContext db, CancellationToken ct) =>
        (await db.ShopItems.Where(i => i.Brand != null && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && !SitesWithMarks.Contains(i.ReadOn))
            .GroupBy(i => i.Brand!).Select(g => new { Brand = g.Key, Count = g.Count() }).ToListAsync(ct))
        .GroupBy(b => ShopIdentity.Plain(b.Brand)).ToDictionary(g => g.Key, g => g.OrderByDescending(b => b.Count).ThenBy(b => b.Brand, StringComparer.Ordinal).First().Brand);

    /// <summary>One way to write it, in Latin letters and without quotation marks. Null when there is nothing to read.</summary>
    public static string? Name(string? brand)
    {
        var key = ShopText.Join(ShopText.Words(brand));
        return key.Length == 0 || None.Contains(key) ? null : Names.GetValueOrDefault(key) ?? string.Join(' ', SearchText.Romanize(Percent().Replace(Quote().Replace(brand!, " "), " ").Trim()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>For a site that names no brand but writes it in its titles ("რძე/სანტე 2.5%/1ლ"), when another site names the same one.</summary>
    /// <param name="others">Of other sites, by <see cref="ShopIdentity.Plain"/>.</param>
    internal static string? OfMarked(string title, ShopKind kind, IReadOnlyDictionary<string, string> others) =>
        Marked(title).Where(t => !SaysTheKind(t, kind)).Select(t => others.GetValueOrDefault(ShopIdentity.Plain(t))).FirstOrDefault(b => b is not null);

    /// <summary>A known brand whose words stand one after the other. A case "for Samsung" is not of Samsung.</summary>
    public static string? Find(IReadOnlyList<string> words) => Spellings.Where(s => Stands(words, s.Words)).Select(s => s.Name).FirstOrDefault();

    private static bool Stands(IReadOnlyList<string> words, string[] brand)
    {
        for (var at = IndexOf(words, brand); at >= 0; at = IndexOf(words, brand, at + 1))
            if (at == 0 || (words[at - 1] != "for" && !(at > 1 && (words[at - 2], words[at - 1]) is ("compatible", "with"))))
                return true;
        return false;
    }

    /// <summary>The words without the brand, in any of its spellings.</summary>
    public static string[] Without(IReadOnlyList<string> words, string brand)
    {
        var left = words.ToList();
        foreach (var spelling in Spellings.Where(s => s.Name == brand).Select(s => s.Words).Append(ShopText.Words(brand)))
            for (var at = IndexOf(left, spelling); at >= 0; at = IndexOf(left, spelling))
                left.RemoveRange(at, spelling.Length);
        return [.. left];
    }

    private static int IndexOf(IReadOnlyList<string> words, string[] part, int from = 0)
    {
        for (var at = from; part.Length > 0 && at + part.Length <= words.Count; at++)
            if (part.Select((w, i) => words[at + i] == w).All(same => same))
                return at;
        return -1;
    }

    [GeneratedRegex("[\"“”„«»]")]
    private static partial Regex Quote();

    [GeneratedRegex(@"\d+(?:[.,]\d+)?\s*%")]
    private static partial Regex Percent();

    [GeneratedRegex(@"(?<=/)(?<text>[^/]+)(?=/)|[""“”„«'](?<text>[^""“”„«»'/]+)[""“”»']")]
    private static partial Regex Mark();

    private static string[][] Read()
    {
        using var file = typeof(ShopBrands).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-brands.json")!;
        return JsonSerializer.Deserialize<string[][]>(file, JsonDefaults.Storage)!;
    }
}
