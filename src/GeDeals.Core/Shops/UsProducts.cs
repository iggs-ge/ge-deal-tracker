using System.Globalization;
using System.Text.Json;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Shops;

/// <summary>
/// One product of a page of <c>/products.json</c>, as a US shop gives it (docs/PLAN_0.14.md, section 5.2). Only what is stored or judged: no description,
/// image or option, and nothing about a person. The tags are only for the condition and are dropped after it.
/// </summary>
/// <param name="Price">The lowest variant price above 0, in dollars.</param>
/// <param name="Old">compare_at_price of the cheapest variant, only when it is above the price.</param>
/// <param name="From">Other variants cost more.</param>
/// <param name="Grams">Of the cheapest variant, when above 0.</param>
/// <param name="Sku">Of the cheapest variant.</param>
public sealed record UsDraft(
    string ExternalId, string Title, string Handle, decimal Price, decimal? Old, bool From, bool InStock, int? Grams, string? Sku, string? Vendor, string? ProductType,
    IReadOnlyList<string> Tags);

/// <summary>Reads a page of a Shopify <c>/products.json</c>. The generic places of shop-sites.json cannot say "the grams of the cheapest variant".</summary>
public static class UsProducts
{
    /// <summary>A price above this is no price of a thing for one person.</summary>
    private const decimal Highest = 1_000_000m;

    /// <exception cref="FormatException">The answer has no list of products.</exception>
    public static IReadOnlyList<UsDraft> Read(string body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new FormatException("The answer is no list of products.");
        }
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
                throw new FormatException("The answer is no list of products.");
            var result = new List<UsDraft>();
            foreach (var product in products.EnumerateArray())
                if (Of(product) is { } draft)
                    result.Add(draft);
            return result;
        }
    }

    /// <summary>How many products the page had, also those without a price: a page of fewer than 250 is the last one.</summary>
    public static int Count(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.TryGetProperty("products", out var products) && products.ValueKind == JsonValueKind.Array ? products.GetArrayLength() : 0;
    }

    private static UsDraft? Of(JsonElement product)
    {
        if (Text(product, "id") is not { } id || Text(product, "title") is not { Length: > 0 } title
            || !product.TryGetProperty("variants", out var list) || list.ValueKind != JsonValueKind.Array)
            return null;
        var variants = list.EnumerateArray().Select(v => (Price: Money(Text(v, "price")), Old: Money(Text(v, "compare_at_price")),
            Available: v.TryGetProperty("available", out var a) && a.ValueKind == JsonValueKind.True, Grams: Whole(v, "grams"), Sku: Text(v, "sku"))).ToList();
        var priced = variants.Where(v => v.Price is > 0 and <= Highest).ToList();
        if (priced.Count == 0)
            return null;
        var cheapest = priced.MinBy(v => v.Price!.Value);
        var price = cheapest.Price!.Value;
        var tags = product.TryGetProperty("tags", out var t) ? t.ValueKind switch
        {
            JsonValueKind.Array => t.EnumerateArray().Select(x => x.ToString()).ToList(),
            JsonValueKind.String => [.. t.GetString()!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)],
            _ => [],
        } : [];
        return new UsDraft(id, title.Trim(), Text(product, "handle") ?? id, price, cheapest.Old > price ? cheapest.Old : null,
            priced.Exists(v => v.Price != price), variants.Exists(v => v.Available), cheapest.Grams is > 0 ? cheapest.Grams : null,
            string.IsNullOrWhiteSpace(cheapest.Sku) ? null : cheapest.Sku.Trim(), Clean(Text(product, "vendor")), Clean(Text(product, "product_type")), tags);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        } : null;

    private static int? Whole(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    private static decimal? Money(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
}

/// <summary>
/// The condition of a US shop item from its words (docs/PLAN_0.14.md, section 5.2): <c>/products.json</c> has no field for it. Only New items are proposed,
/// paired or used in ideas.
/// </summary>
public static class UsConditions
{
    private static readonly string[] Refurbished = ["certified refurbished", "refurbished", "renewed", "reconditioned"];
    private static readonly string[] Used = ["used", "pre owned", "preowned", "pre loved", "preloved", "second hand", "secondhand", "like new", "grade a", "grade b", "grade c"];
    private static readonly string[] Opened = ["open box", "openbox", "opened"];
    private static readonly string[] SaysNew = ["new", "sealed"];

    /// <summary>The words of a shop that sells used goods: its name or its description says so.</summary>
    public static bool SellsUsed(string? text) => Has(Words(text), Refurbished) || Has(Words(text), Used) || Has(Words(text), Opened);

    public static AbroadCondition Of(string title, string? productType, IEnumerable<string> tags, bool shopSellsUsed)
    {
        var words = Words(string.Join(" | ", new[] { title, productType ?? "" }.Concat(tags)));
        if (Has(words, Refurbished))
            return AbroadCondition.Refurbished;
        if (Has(words, Used))
            return AbroadCondition.Used;
        if (Has(words, Opened))
            return AbroadCondition.Opened;
        return !shopSellsUsed || Has(Words(title), SaysNew) ? AbroadCondition.New : AbroadCondition.Used;
    }

    /// <summary>" word word ": lower case, every sign a space, so "open-box" is "open box".</summary>
    private static string Words(string? text) =>
        " " + string.Join(' ', (text ?? "").ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries)) + " ";

    private static readonly char[] Separators = [.. Enumerable.Range(0, 128).Select(c => (char)c).Where(c => !char.IsAsciiLetterOrDigit(c)), '’', '–', '—'];

    private static bool Has(string words, string[] phrases) => Array.Exists(phrases, p => words.Contains(" " + p + " ", StringComparison.Ordinal));
}
