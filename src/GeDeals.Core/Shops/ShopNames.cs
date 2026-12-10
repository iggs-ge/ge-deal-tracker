using System.Text.RegularExpressions;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Shops;

/// <summary>English names for things whose titles are Georgian. They are made of facts only. The title of the site always stands next to them.</summary>
public static partial class ShopNames
{
    /// <param name="Kinds">Null: for every kind.</param>
    private sealed record Detail(string Name, string[][] Words, string[]? Kinds = null);

    private static readonly Detail[] Details =
    [
        new("without sugar", Words("უშაქრო", "შაქრის გარეშე", "sugar free", "zero", "ზერო")),
        new("gluten free", Words("უგლუტენო", "გლუტენის გარეშე", "gluten free")),
        new("lactose free", Words("ულაქტოზო", "ლაქტოზის გარეშე", "lactose free")),
        new("black", Words("შავი", "ბლექი", "black"), ["cola", "bread", "tea"]),
        new("green", Words("მწვანე", "green"), ["tea"]),
        new("white", Words("თეთრი", "white"), ["bread", "wine"]),
        new("red", Words("წითელი", "red"), ["wine"]),
    ];

    /// <summary>"Milk, Atena, 3.2%, 1 l". A title without Georgian letters says more than that, except for food.</summary>
    /// <param name="title">Of one of its items.</param>
    public static string Of(ShopProduct product, string title)
    {
        var kind = ShopKinds.Get(product.KindCode);
        return kind.Unit is null && !Georgian().IsMatch(title) && Latin().IsMatch(title) ? title
            : string.Join(", ", new[]
            {
                kind.Name, product.Brand, product.Detail, product.SizeAmount is { } amount && product.SizeUnit is { } unit ? ShopSize.Text(amount, unit) : null,
                kind.Unit is null ? product.ModelCode : null,
            }.OfType<string>());
    }

    /// <summary>Facts that are said together, the smaller one first: "16/512" of a laptop, "8/256" of a phone.</summary>
    private static readonly (string Small, string Large)[] Pairs = [("laptop-ram", "drive"), ("ram", "memory")];

    /// <summary>
    /// The name a person reads (docs/PLAN_0.12.md, section 6, finding 7): brand and model, then the size or the memory when they are known,
    /// "Ekrani Book 15, 16/512". The kind is a label of its own next to it. The model is that of <see cref="ShopModels"/> in the title, else the
    /// model code when it is made of words ("Book 15"); the model code is mostly the shop's article code ("DV3337-200"), which names nothing.
    /// Without a model it is the name of <see cref="Of"/>. Nothing stored changes.
    /// </summary>
    /// <param name="title">Of one of its items.</param>
    public static string Display(ShopProduct product, string title)
    {
        var shown = ShopModels.Of(product.KindCode, product.Brand, title)?.Shown.Split(", ", 2);
        var name = shown?[0];
        if (name is null && !string.IsNullOrWhiteSpace(product.Brand) && product.ModelCode is { } code && ModelName().IsMatch(code.Trim())
            && ShopKinds.Get(product.KindCode).Unit is null)
        {
            var model = code.Trim();
            name = model.StartsWith(product.Brand.Trim() + " ", StringComparison.OrdinalIgnoreCase) ? model : $"{product.Brand.Trim()} {model}";
        }
        // A Georgian title with an article code: the Latin words after the brand ("Book 15" of "ლეპტოპი Ekrani Book 15 16/512") are its model.
        if (name is null && !string.IsNullOrWhiteSpace(product.Brand) && Georgian().IsMatch(title) && ShopKinds.Get(product.KindCode).Unit is null
            && ModelAfter(product.Brand.Trim(), title) is { } words)
            name = $"{product.Brand.Trim()} {words}";
        if (name is null)
            return Of(product, title);
        var more = product.SizeAmount is { } amount && product.SizeUnit is { } unit ? ShopSize.Text(amount, unit) : MemoryOf(product.Facts) ?? shown?.ElementAtOrDefault(1);
        return more is null ? name : $"{name}, {more}";
    }

    private const int MostModelWords = 4;

    /// <summary>The model words right after the brand in a title, up to the first word that is none. Null: no such word.</summary>
    private static string? ModelAfter(string brand, string title)
    {
        var at = Regex.Match(title, $@"(?<![\p{{L}}\d]){Regex.Escape(brand)}(?![\p{{L}}\d])", RegexOptions.IgnoreCase);
        if (!at.Success)
            return null;
        var words = title[(at.Index + at.Length)..].Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeWhile(w => ModelWord().IsMatch(w)).Take(MostModelWords).ToList();
        return words.Exists(w => !char.IsDigit(w[0])) ? string.Join(' ', words) : null;
    }

    private static string? MemoryOf(IReadOnlyDictionary<string, object> facts)
    {
        foreach (var (small, large) in Pairs)
        {
            if (!facts.TryGetValue(large, out var big))
                continue;
            return facts.TryGetValue(small, out var little) ? $"{ShopFacts.Plain(little)}/{ShopFacts.Plain(big)}" : ShopFacts.Text(large, big);
        }
        return null;
    }

    /// <summary>"3.2%", "without sugar". Null when the title says nothing of this.</summary>
    internal static string? DetailOf(ShopKind kind, string title)
    {
        if (kind.Unit is null)
            return null;
        var words = ShopText.Words(title).ToHashSet();
        var found = Details.Where(d => (d.Kinds is null || d.Kinds.Contains(kind.Code)) && d.Words.Any(w => w.All(words.Contains))).Select(d => d.Name);
        var percent = Percent().Match(title);
        return string.Join(", ", percent.Success ? found.Prepend(percent.Groups[1].Value.Replace(',', '.') + "%") : found) is { Length: > 0 } text ? text : null;
    }

    private static string[][] Words(params string[] entries) => [.. entries.Select(ShopText.Words)];

    [GeneratedRegex(@"(?<![\d.,])(\d{1,2}(?:[.,]\d{1,2})?)\s*%")]
    private static partial Regex Percent();

    [GeneratedRegex("[ა-ჰ]")]
    private static partial Regex Georgian();

    /// <summary>"Book 15", "Apple iPhone 15": words with small letters and short numbers, not an article code such as "DV3337-200" or "12116".</summary>
    [GeneratedRegex(@"^(?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3})(?: (?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3}))*$")]
    private static partial Regex ModelName();

    /// <summary>One word of <see cref="ModelName"/>.</summary>
    [GeneratedRegex(@"^(?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3})$")]
    private static partial Regex ModelWord();

    [GeneratedRegex("[A-Za-z]{3}")]
    private static partial Regex Latin();
}
