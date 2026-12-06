using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// A kind, narrowed by a brand and up to two of its first facts, new or used (docs/PLAN_MARKET.md, section 8.3): "construction-sets|brand=lego|theme=technic",
/// "phones|brand=apple|model=iphone 15|used".
/// </summary>
/// <param name="Brand">As <see cref="ShopIdentity.Plain"/> writes it.</param>
/// <param name="Facts">Code to the value. The key writes it in small letters, and small and capital letters are the same.</param>
internal sealed record NicheKey(string Kind, ShopCondition Condition, string? Brand, IReadOnlyDictionary<string, string> Facts)
{
    private const string Used = "used", BrandPart = "brand=";
    public const int MostFacts = 2;

    public string Text => string.Join('|', new[] { Kind }
        .Concat(Brand is null ? [] : [BrandPart + Brand])
        .Concat(Facts.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}={f.Value.ToLowerInvariant()}"))
        .Concat(Condition == ShopCondition.Used ? [Used] : []));

    /// <summary>Null: it is no key of a niche.</summary>
    public static NicheKey? Parse(string? text)
    {
        var parts = text?.Split('|') ?? [];
        if (parts.Length == 0 || ShopKinds.Find(parts[0]) is not { Resell: not false } kind || parts.Length > 2 + MostFacts + 1)
            return null;
        var (condition, brand, facts) = (ShopCondition.New, (string?)null, new Dictionary<string, string>());
        foreach (var (index, part) in parts.Index().Skip(1))
            if (part == Used && index == parts.Length - 1)
                condition = ShopCondition.Used;
            else if (part.StartsWith(BrandPart, StringComparison.Ordinal) && index == 1 && part.Length > BrandPart.Length)
                brand = part[BrandPart.Length..];
            else if (part.Split('=', 2) is [var code, { Length: > 0 } value] && MainFacts(kind.Code).Contains(code) && facts.TryAdd(code, value))
                continue;
            else
                return null;
        var key = new NicheKey(kind.Code, condition, brand, facts);
        return key.Text == text ? key : null;
    }

    /// <summary>Facts that can make a niche: words, models, and numbers that have few values. Not the colour.</summary>
    public static string[] MainFacts(string kind) =>
        [.. (ShopFacts.Of(kind)?.Facts ?? []).Where(f => f != "colour" && ShopFacts.All[f] is { Type: ShopFactType.Word or ShopFactType.Model } or { Type: ShopFactType.Number, Only: not null }).Take(MostFacts)];

    /// <summary>The main facts of a thing.</summary>
    public static Dictionary<string, string> FactsOf(string kind, IReadOnlyDictionary<string, object> facts) =>
        MainFacts(kind).Where(facts.ContainsKey).ToDictionary(f => f, f => ShopFacts.Plain(facts[f]));

    /// <summary>All keys that a thing belongs to: with and without its brand, with none, one or two of its main facts.</summary>
    public static IEnumerable<NicheKey> Of(string kind, ShopCondition condition, string? brand, IReadOnlyDictionary<string, string> facts)
    {
        var plain = brand is null ? null : ShopIdentity.Plain(brand) is { Length: > 0 } p ? p : null;
        var codes = facts.Keys.Order(StringComparer.Ordinal).ToList();
        var subsets = Enumerable.Range(0, 1 << codes.Count).Select(mask => codes.Where((_, i) => (mask & (1 << i)) != 0).ToDictionary(c => c, c => facts[c]));
        foreach (var subset in subsets)
        {
            yield return new(kind, condition, null, subset);
            if (plain is not null)
                yield return new(kind, condition, plain, subset);
        }
    }

    public bool Matches(ShopCondition condition, string? brand, IReadOnlyDictionary<string, object> facts) =>
        condition == Condition && (Brand is null || (brand is not null && ShopIdentity.Plain(brand) == Brand))
        && Facts.All(f => facts.TryGetValue(f.Key, out var value) && ShopFacts.Plain(value).Equals(f.Value, StringComparison.OrdinalIgnoreCase));

    /// <summary>The other is wider and holds all of this.</summary>
    public bool IsBelow(NicheKey wider) =>
        wider.Kind == Kind && wider.Condition == Condition && (wider.Brand is null || wider.Brand == Brand)
        && wider.Facts.All(f => Facts.TryGetValue(f.Key, out var value) && value.Equals(f.Value, StringComparison.OrdinalIgnoreCase)) && wider.Text != Text;

    /// <summary>The same with new goods: what the used ones are compared with.</summary>
    public string NewText => (this with { Condition = ShopCondition.New }).Text;
}
