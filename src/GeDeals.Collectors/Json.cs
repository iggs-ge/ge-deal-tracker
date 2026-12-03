using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GeDeals.Collectors;

/// <summary>Tolerant reading of site JSON: the same field can be a number, a text or null.</summary>
internal static class Json
{
    public static JsonObject ParseObject(string text) =>
        JsonNode.Parse(text) as JsonObject ?? throw new FormatException("Expected a JSON object.");

    /// <summary>The JSON inside the __NEXT_DATA__ script of a page.</summary>
    public static JsonObject ParseNextData(string html)
    {
        var marker = html.IndexOf("id=\"__NEXT_DATA__\"", StringComparison.Ordinal);
        var start = marker < 0 ? -1 : html.IndexOf('>', marker) + 1;
        var end = start <= 0 ? -1 : html.IndexOf("</script>", start, StringComparison.Ordinal);
        return end < 0 ? throw new FormatException("The page has no __NEXT_DATA__.") : ParseObject(html[start..end]);
    }

    /// <summary>Like node["a"]["b"], but null instead of an exception when something on the way is missing or not an object.</summary>
    public static JsonNode? At(this JsonNode? node, params string[] path)
    {
        foreach (var name in path)
            node = (node as JsonObject)?[name];
        return node;
    }

    /// <summary>The objects of an array. Throws when the array is missing: then the site format changed.</summary>
    public static IEnumerable<JsonObject> Objects(this JsonNode? node) =>
        (node as JsonArray ?? throw new FormatException("Expected a JSON array.")).OfType<JsonObject>();

    public static string? Text(this JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;
        var text = value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : value.ToJsonString();
        text = text.Trim();
        return text.Length == 0 ? null : text;
    }

    public static decimal? Number(this JsonNode? node) =>
        decimal.TryParse(node.Text(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    public static int? Int(this JsonNode? node) =>
        node.Number() is { } n && n == decimal.Truncate(n) && Math.Abs(n) <= int.MaxValue ? (int)n : null;

    /// <summary>Accepts true/false and 1/0.</summary>
    public static bool? Flag(this JsonNode? node) => node.Text() switch
    {
        "true" or "1" => true,
        "false" or "0" => false,
        _ => null,
    };

    /// <summary>An id as text; null when missing or 0.</summary>
    public static string? Id(this JsonNode? node) => node.Text() is { } id and not "0" ? id : null;
}
