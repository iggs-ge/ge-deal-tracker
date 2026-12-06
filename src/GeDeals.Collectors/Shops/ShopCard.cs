using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace GeDeals.Collectors;

/// <summary>One thing on a page, and where its values stand, see <see cref="Core.Shops.ShopRow"/>.</summary>
internal abstract partial class ShopCard
{
    private static readonly ConcurrentDictionary<string, (string Where, Regex? Part)[]> Places = new();

    /// <summary>As it stands there, without tags. Null: not there, or empty.</summary>
    protected abstract string? Value(string where);

    protected abstract Money? MoneyAt(string where, int? decimals);

    protected abstract bool IsThere(string where);

    /// <summary>Short fields of the shop. Names of any length, the ingestor chooses.</summary>
    public abstract IReadOnlyDictionary<string, string> Attributes(string where);

    internal static (string Where, Regex? Part)[] Parse(string place) => Places.GetOrAdd(place, p =>
        [.. p.Split(" ?? ").Select(a => a.Split(" =~ ", 2) is [var where, var part] ? (where.Trim(), new Regex(part, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))) : (a.Trim(), null))]);

    /// <summary>The first place with a value, or a text with {places} in it.</summary>
    public string? Text(string? place)
    {
        if (place is null)
            return null;
        if (Filled().IsMatch(place))
        {
            var missing = false;
            var text = Filled().Replace(place, m =>
            {
                var value = Text(m.Groups[1].Value);
                missing |= value is null;
                return value ?? "";
            });
            return missing && place.StartsWith('/') ? null : Cards.Text(text); // an address needs all its parts
        }
        foreach (var (where, part) in Parse(place))
            if (where.StartsWith('='))
                return where[1..];
            else if (Value(where) is { } value && (part is null ? value : Part(part, value)) is { } found)
                return found;
        return null;
    }

    private static string? Part(Regex part, string value) =>
        part.Match(value) is { Success: true } match && match.Groups[match.Groups.Count > 1 ? 1 : 0].Value.Trim() is { Length: > 0 } text ? text : null;

    /// <summary>The first place with an amount above 0.</summary>
    public Money? Amount(string? place, int? decimals)
    {
        foreach (var (where, part) in place is null ? [] : Parse(place))
            if ((part is null ? MoneyAt(where, decimals) : Money.Parse(Value(where) is { } text ? Part(part, text) : null, decimals)) is { Amount: > 0 } money)
                return money;
        return null;
    }

    public bool Has(string? place) => place is not null && Parse(place).Any(p => IsThere(p.Where) && (p.Part is null || (Value(p.Where) is { } value && p.Part.IsMatch(value))));

    [GeneratedRegex(@"\{([^{}\d][^{}]*)\}")]
    private static partial Regex Filled();
}

/// <summary>A card of an HTML page.</summary>
internal sealed partial class HtmlCard(IElement element) : ShopCard
{
    private (IElement? Element, string? Attribute) Find(string where)
    {
        var at = where.LastIndexOf('@');
        var (selector, attribute) = at < 0 ? (where, null) : (where[..at].Trim(), where[(at + 1)..]);
        return (selector.Length == 0 ? element : element.Matches(selector) && attribute is not null ? element : element.QuerySelector(selector), attribute);
    }

    protected override string? Value(string where)
    {
        var (found, attribute) = Find(where);
        return found is null ? null : attribute is null ? Clean(found.TextContent) : Clean(found.GetAttribute(attribute));
    }

    protected override bool IsThere(string where) => Find(where) is ({ } found, var attribute) && (attribute is null || found.HasAttribute(attribute));

    protected override Money? MoneyAt(string where, int? decimals)
    {
        var (found, attribute) = Find(where);
        return found is null ? null : Money.Parse(attribute is null ? PriceText(found) : found.GetAttribute(attribute), decimals);
    }

    /// <summary>"500&lt;sup&gt;00&lt;/sup&gt;" is 500.00: two small digits are tetri, three are thousands.</summary>
    internal static string PriceText(INode node)
    {
        var text = new StringBuilder();
        Add(node);
        return text.ToString();

        void Add(INode from)
        {
            foreach (var child in from.ChildNodes)
                if (child is IElement { LocalName: "sup" } sup && Small().Match(sup.TextContent) is { Success: true } digits)
                    text.Append(digits.Groups[1].Length == 2 ? "." : "").Append(digits.Groups[1].Value);
                else if (child is IElement)
                    Add(child);
                else if (child is IText t)
                    text.Append(t.Data);
        }
    }

    /// <summary>Each element is a pair, "Condition: new", or has the name and the value in its first two parts.</summary>
    public override IReadOnlyDictionary<string, string> Attributes(string where)
    {
        var result = new Dictionary<string, string>();
        foreach (var pair in element.QuerySelectorAll(where))
        {
            var parts = pair.Children.Length == 2 ? [Clean(pair.Children[0].TextContent), Clean(pair.Children[1].TextContent)] : pair.TextContent.Split(':', 2).Select(Clean).ToArray();
            if (parts is [{ } name, { } value])
                result.TryAdd(name.TrimEnd(':', ' '), value);
        }
        return result;
    }

    private static string? Clean(string? text) => text is null ? null : Joined().Replace(Spaces().Replace(text, " "), "").Trim() is { Length: > 0 } clean ? clean : null;

    [GeneratedRegex(@"^\s*[.,]?(\d{2,3})\s*$")]
    private static partial Regex Small();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex("[​-‍﻿]")]
    private static partial Regex Joined();
}

/// <summary>An object of JSON.</summary>
internal sealed partial class JsonCard(JsonElement data) : ShopCard
{
    /// <summary>"prices.price", "categories.0.name". With * all of a list, with a comma between them.</summary>
    public static JsonElement? At(JsonElement from, string path)
    {
        foreach (var name in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
            if (from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var inner))
                from = inner;
            else if (from.ValueKind == JsonValueKind.Array && int.TryParse(name, CultureInfo.InvariantCulture, out var i) && i < from.GetArrayLength())
                from = from[i];
            else
                return null;
        return from.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : from;
    }

    private static string? TextOf(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } s when s.ValueEquals("$undefined") => null, // so React writes what is not there
        { ValueKind: JsonValueKind.String } s => Cards.Text(s.GetString()!),
        { ValueKind: JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False } other => other.GetRawText(),
        _ => null,
    };

    protected override string? Value(string where)
    {
        if (where.Split(".*.") is not [var list, var rest])
            return TextOf(At(data, where));
        return At(data, list) is { ValueKind: JsonValueKind.Array } all
            && string.Join(", ", all.EnumerateArray().Select(x => TextOf(At(x, rest))).OfType<string>()) is { Length: > 0 } joined ? joined : null;
    }

    protected override bool IsThere(string where) => Value(where) is not (null or "false" or "0") || At(data, where) is { ValueKind: JsonValueKind.Object or JsonValueKind.Array };

    protected override Money? MoneyAt(string where, int? decimals)
    {
        if (where.Split(".*.") is [var list, var rest])
        {
            // Variants without a price of their own say nothing.
            var all = At(data, list) is { ValueKind: JsonValueKind.Array } variants ? variants.EnumerateArray().Select(v => new JsonCard(v).MoneyAt(rest, decimals)).Where(m => m?.Amount > 0).ToList() : [];
            return all.MinBy(m => m!.Amount) is { } lowest ? lowest with { From = all.Exists(m => m!.Amount != lowest.Amount) } : null;
        }
        if (At(data, where) is not { } value)
            return null;
        // "1.999" in quotes is written by a program, with a point for the tetri. Only with other signs it is a text for people.
        var text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
        if (Plain().IsMatch(text))
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) ? new(amount, null) : null;
        return text.Contains('<') ? HtmlGoods.MoneyIn(text, decimals) : Money.Parse(Cards.Text(text), decimals);
    }

    public override IReadOnlyDictionary<string, string> Attributes(string where)
    {
        var result = new Dictionary<string, string>();
        if (At(data, where) is { ValueKind: JsonValueKind.Object } map)
            foreach (var pair in map.EnumerateObject())
            {
                if (TextOf(pair.Value) is { } value)
                    result.TryAdd(pair.Name, value);
            }
        else if (At(data, where) is { ValueKind: JsonValueKind.Array } list)
            foreach (var pair in list.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object))
            {
                // WooCommerce: { name, taxonomy, terms: [{ name }] }
                var card = new JsonCard(pair);
                if ((card.Value("name") ?? card.Value("key")) is { } name && (card.Value("terms.*.name") ?? card.Value("value")) is { } value)
                    result.TryAdd(name, value);
            }
        return result;
    }

    [GeneratedRegex(@"^\s*\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\s*$")]
    private static partial Regex Plain();
}
