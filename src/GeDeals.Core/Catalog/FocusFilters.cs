using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Catalog;

/// <summary>
/// The one place that decides whether a listing passes the filters of a focus target.
/// Site-side filters only narrow what is fetched; this check is always applied to what was stored.
/// <see cref="ListingSearch"/> is the same as a database query.
/// </summary>
public static class FocusFilters
{
    /// <summary>A listing without a value for a filtered field does not match.</summary>
    public static bool Matches(Listing listing, IReadOnlyDictionary<string, FilterValue> filters)
    {
        var attributes = JsonSerializer.SerializeToElement(listing.Attributes, JsonDefaults.Storage);
        foreach (var field in CategoryCatalog.Get(listing.Category).Fields)
        {
            if (!filters.TryGetValue(field.Key, out var filter) || IsEmpty(filter))
                continue;
            var ok = field.Type switch
            {
                FieldType.Price => InRange(filter.Currency == "USD" ? listing.PriceUsd : listing.PriceGel, filter),
                FieldType.Range => InRange(field.Key == "area" ? listing.AreaM2 : Number(attributes, field.Key), filter),
                FieldType.Text => SearchText.Of(listing) is var text && SearchText.Words(filter.Contains).All(text.Contains),
                FieldType.Bool => attributes.TryGetProperty(field.Key, out var flag) && flag.GetBoolean() == filter.Is,
                _ when field.Key == "city" => listing.City is { } city && filter.In!.Select(SearchText.Normalize).Contains(SearchText.Normalize(city)),
                _ => Text(listing, attributes, field.Key) is { } text
                     && filter.In!.Contains(text, StringComparer.OrdinalIgnoreCase),
            };
            if (!ok)
                return false;
        }
        return true;
    }

    /// <summary>The filters a sweep keeps: make and model, or city and district, but not price or year.</summary>
    public static Dictionary<string, FilterValue> Segment(string category, IReadOnlyDictionary<string, FilterValue> filters) =>
        CategoryCatalog.Get(category).Fields
            .Where(f => f.Segment && filters.TryGetValue(f.Key, out var value) && !IsEmpty(value))
            .ToDictionary(f => f.Key, f => filters[f.Key]);

    /// <summary>
    /// What a normal price is calculated from: without price, place and seller, because cheap or private ones alone are no fair market.
    /// Property keeps its place, which decides its price.
    /// </summary>
    public static Dictionary<string, FilterValue> ForPrice(string category, IReadOnlyDictionary<string, FilterValue> filters)
    {
        var result = new Dictionary<string, FilterValue>(filters);
        result.Remove("price");
        result.Remove("sellerType");
        if (category != Model.Categories.RealEstate)
            result.Remove("city");
        return result;
    }

    /// <summary>What a live check reads: <see cref="ForPrice"/> with a range of years that is one year wider on each side.</summary>
    public static Dictionary<string, FilterValue> Similar(string category, IReadOnlyDictionary<string, FilterValue> filters)
    {
        var result = ForPrice(category, filters);
        if (result.TryGetValue("year", out var year))
            result["year"] = year with { Min = year.Min - 1, Max = year.Max + 1 };
        return result;
    }

    /// <summary>Stable text for a set of filters, independent of key and value order.</summary>
    public static string Key(IReadOnlyDictionary<string, FilterValue> filters) =>
        JsonSerializer.Serialize(
            filters.OrderBy(f => f.Key, StringComparer.Ordinal)
                .Select(f => new { f.Key, Value = f.Value with { In = f.Value.In?.Order(StringComparer.Ordinal).ToArray() } }),
            JsonDefaults.Storage);

    public static bool IsEmpty(FilterValue f) =>
        f.In is not { Length: > 0 } && f.Min is null && f.Max is null && f.Is is null && string.IsNullOrWhiteSpace(f.Contains);

    private static bool InRange(decimal? value, FilterValue f) =>
        value is not null && (f.Min is null || value >= f.Min) && (f.Max is null || value <= f.Max);

    private static decimal? Number(JsonElement attributes, string key) =>
        attributes.TryGetProperty(key, out var value) ? value.GetDecimal() : null;

    private static string? Text(Listing listing, JsonElement attributes, string key) => key switch
    {
        "sellerType" => listing.SellerType.ToString(),
        _ => attributes.TryGetProperty(key, out var value) ? value.GetString() : null,
    };
}
