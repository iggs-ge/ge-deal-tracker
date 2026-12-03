using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GeDeals.Collectors;

/// <summary>
/// Removes personal data before anything is stored. Works with an allow-list, so a new field added by a site is dropped.
/// </summary>
public static partial class Scrubber
{
    /// <summary>
    /// Copies only the named values. A path like "price.currency.GEL" goes into objects and arrays.
    /// "~" at the end marks free text: phone-like sequences are redacted. Whole objects are never copied.
    /// </summary>
    public static JsonObject Keep(JsonObject source, params string[] paths)
    {
        var result = new JsonObject();
        foreach (var path in paths)
            Copy(source, result, path.TrimEnd('~').Split('.'), path.EndsWith('~'));
        return result;
    }

    /// <summary>
    /// 9 or more digits. Between two of them up to five characters that are not letters ("599 - 12 - 34 - 56").
    /// This also hits some lists of other numbers, which is accepted.
    /// </summary>
    public static string RedactPhones(string text) => PhoneLike().Replace(text, "[...]");

    /// <summary>A VIN identifies the car. Anything else typed into that field is dropped.</summary>
    public static string? Vin(string? text) =>
        text?.Trim().ToUpperInvariant() is { } vin && VinFormat().IsMatch(vin) ? vin : null;

    /// <summary>The text part of a listing link ("iyideba-2-otaxiani-bina"); anything unusual is dropped.</summary>
    public static string? Slug(string? text) =>
        text is not null && SlugFormat().IsMatch(text) && !PhoneLike().IsMatch(text) ? text : null;

    private static void Copy(JsonObject source, JsonObject target, ReadOnlySpan<string> path, bool isText)
    {
        var name = path[0];
        if (!source.TryGetPropertyValue(name, out var node))
            return;
        if (path.Length == 1)
        {
            if (node is null)
                target[name] = null;
            else if (node is JsonValue)
                target[name] = isText ? RedactPhones(node.Text() ?? "") : node.DeepClone();
        }
        else if (node is JsonObject child)
        {
            if (target[name] is not JsonObject copy)
                target[name] = copy = [];
            Copy(child, copy, path[1..], isText);
        }
        else if (node is JsonArray items)
        {
            if (target[name] is not JsonArray copies)
                target[name] = copies = new JsonArray(items.Select(_ => (JsonNode)new JsonObject()).ToArray());
            for (var i = 0; i < items.Count; i++)
                if (items[i] is JsonObject item)
                    Copy(item, (JsonObject)copies[i]!, path[1..], isText);
        }
    }

    /// <summary>", +" starts a new number.</summary>
    [GeneratedRegex(@"\d(?:(?!,\s*\+)[^\p{L}\d]{0,5}\d){8,}")]
    private static partial Regex PhoneLike();

    [GeneratedRegex("^(?=.*[A-Z])[A-HJ-NPR-Z0-9]{17}$")]
    private static partial Regex VinFormat();

    [GeneratedRegex("^[a-z0-9-]{1,300}$")]
    private static partial Regex SlugFormat();
}
