using System.Globalization;
using System.Text.Json;
using GeDeals.Core.Config;

namespace GeDeals.Core.Shops;

/// <param name="Key">"apple|phones|15|memory=128". Stored as <c>shop_products.device_key</c>.</param>
/// <param name="Shown">"Apple iPhone 15, 128 GB": what the key is built from, for the owner.</param>
public sealed record ShopDeviceKey(string Key, string Shown);

/// <summary>
/// The model of a phone, a tablet, a smart-watch or a game console from its title (docs/PLAN_0.10.md, section 9.1): brand, kind and the facts
/// <c>model</c> and <c>memory</c> (of a watch its case) that <see cref="ShopFacts.Read(string, string, IReadOnlyDictionary{string, string}?, string?, string?, string?)"/>
/// reads, nothing else of the title, no colour and no RAM. It is a guess, so it only proposes a pair in "Same product?" and joins nothing by itself.
/// shop-models.json holds what the facts do not have: series marks, synonyms and words that make a title no plain device.
/// </summary>
public static class ShopModels
{
    /// <param name="Kinds">Kinds with a key, and the fact of the size that it needs. Null: it is taken when the title says it.</param>
    /// <param name="Marks">A word of a series, and its maker, for a title that names no maker.</param>
    /// <param name="Same">Two ways to write one model: "ps5" is "playstation 5".</param>
    /// <param name="Nothing">Words of a model that say nothing: "edition".</param>
    /// <param name="Names">How a word is shown. A series in the title and not in the model stands before it: "Apple iPhone 15".</param>
    /// <param name="Never">With one of these the title is no plain device: a set, a used or refurbished one, a case.</param>
    private sealed record FileRow(Dictionary<string, string?> Kinds, Dictionary<string, string> Marks, Dictionary<string, string> Same, string[] Nothing, Dictionary<string, string> Names, string[] Never);

    private static readonly FileRow Data = Read();
    private static readonly HashSet<string> Never = [.. Data.Never.SelectMany(ShopText.Words)];

    /// <summary>The kinds that have device keys.</summary>
    public static IReadOnlyCollection<string> Kinds => Data.Kinds.Keys;

    /// <param name="brand">Of the item. Null: a known brand in the title, else the mark of its series.</param>
    /// <param name="attributes">The short fields of the shop, which can say the memory.</param>
    public static ShopDeviceKey? Of(string kindCode, string? brand, string title, IReadOnlyDictionary<string, string>? attributes = null)
    {
        if (!Data.Kinds.TryGetValue(kindCode, out var sizeFact) || title.Contains(" + ", StringComparison.Ordinal))
            return null;
        var words = ShopText.Words(title);
        if (Array.Exists(words, Never.Contains))
            return null;
        var maker = ShopBrands.Of(brand, title, ShopKinds.Get(kindCode)) ?? words.Select(w => Data.Marks.GetValueOrDefault(w)).FirstOrDefault(m => m is not null);
        if (maker is null)
            return null;
        var read = ShopFacts.Read(kindCode, title, attributes, maker);
        if (read.Facts.GetValueOrDefault(ShopFacts.Model) is not string said)
            return null;
        var size = (sizeFact ?? "memory") is var name && read.Facts.TryGetValue(name, out var amount) ? (Name: name, Amount: amount) : default;
        if (sizeFact is not null && size.Name is null)
            return null; // "iPhone 15" is any of its memories
        var model = said.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(w => (Data.Same.GetValueOrDefault(w) ?? w).Split(' ')).Where(w => !Data.Nothing.Contains(w)).ToList();
        if (model.Count == 0)
            return null;
        var key = $"{ShopIdentity.Plain(maker)}|{kindCode}|{string.Join(' ', model)}|{(size.Name is null ? "" : $"{size.Name}={ShopFacts.Plain(size.Amount!)}")}";
        var series = Data.Names.Keys.FirstOrDefault(s => words.Contains(s) && !model.Contains(s));
        var shown = string.Join(' ', new[] { maker }.Concat(series is null ? [] : [Data.Names[series]]).Concat(model.Select(Show)))
            + (size.Name is null ? "" : ", " + SizeText(size.Name, size.Amount!));
        return new(key, shown);
    }

    /// <summary>"1 TB", not "1024 GB": the shops write it so.</summary>
    private static string SizeText(string name, object amount) =>
        ShopFacts.Text(name, amount) is var text && text.EndsWith(" GB", StringComparison.Ordinal)
        && decimal.TryParse(ShopFacts.Plain(amount), NumberStyles.Number, CultureInfo.InvariantCulture, out var gb) && gb >= 1024 && gb % 1024 == 0
            ? $"{(gb / 1024).ToString("0", CultureInfo.InvariantCulture)} TB" : text;

    /// <summary>False: a title of a kind with keys that is no plain device (a set, a used or refurbished one), which <see cref="Of"/> gives no key.</summary>
    public static bool IsPlain(string kindCode, string title) =>
        !Data.Kinds.ContainsKey(kindCode) || (!title.Contains(" + ", StringComparison.Ordinal) && !Array.Exists(ShopText.Words(title), Never.Contains));

    /// <summary>"pro" is "Pro", "fe" is "FE", "s24" is "S24".</summary>
    private static string Show(string word) =>
        Data.Names.GetValueOrDefault(word) ?? (word.Count(char.IsLetter) is > 0 and <= 2 && !word.Any(char.IsDigit) ? word.ToUpperInvariant()
            : word.Length == 0 ? word : char.ToUpper(word[0], CultureInfo.InvariantCulture) + word[1..]);

    private static FileRow Read()
    {
        using var file = typeof(ShopModels).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-models.json")!;
        return JsonSerializer.Deserialize<FileRow>(file, JsonDefaults.Storage)!;
    }
}
