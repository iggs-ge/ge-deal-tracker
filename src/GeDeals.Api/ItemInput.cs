using System.Text.RegularExpressions;
using GeDeals.Collectors;
using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Api;

/// <summary>What a customer types about one item: a deal to check, or a price they saw (docs/TECHNICAL.md, section 8).</summary>
internal static partial class ItemInput
{
    private const int MaxCosts = 50, MaxUrl = 500;
    private const decimal MaxPrice = 1_000_000_000;

    private static readonly (string Key, Func<ListingAttributes, decimal?> Value, decimal Min, decimal Max)[] Numbers =
    [
        ("year", a => a.Year, 1900, 2100), ("engine", a => a.Engine, 0, 100), ("mileage", a => a.Mileage, 0, 10_000_000),
        ("rooms", a => a.Rooms, 0, 200), ("floor", a => a.Floor, -5, 200), ("totalFloors", a => a.TotalFloors, 1, 200),
        ("storageGb", a => a.StorageGb, 0, 1_000_000), ("quantity", a => a.Quantity, 1, 1000),
    ];

    private static readonly Dictionary<string, System.Reflection.PropertyInfo> Texts = typeof(ListingAttributes).GetProperties()
        .Where(p => p.PropertyType == typeof(string)).ToDictionary(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]);

    /// <returns>The place in the tree. Null when it is refused.</returns>
    public static CategoryNode? Check(
        Validation check, CategoryTree tree, string categoryCode, string title, ListingAttributes attributes, string? city, decimal? areaM2, decimal price, string currency)
    {
        var node = tree.Find(categoryCode);
        if (check.Check(node is not null, "categoryCode", "This category does not exist."))
            check.Check(!tree.IsMixed(categoryCode), "categoryCode", "There are different kinds of things in this category. Choose one of them.");
        check.Name(title, "title");
        check.Check(title.Trim().Length != 1, "title", "Use at least 2 characters.");
        check.OptionalText(city, "city");
        check.Check(areaM2 is null or (> 0 and <= 10_000_000), "areaM2", "Enter a number above 0.");
        check.Check(price is > 1 and < MaxPrice, "price", $"Enter a price above 1 and below {MaxPrice}.");
        check.Check(currency is "GEL" or "USD" or "EUR", "currency", "Use GEL, USD or EUR.");
        foreach (var (key, value, min, max) in Numbers)
            check.Range(value(attributes), min, max, $"attributes.{key}");
        var fields = node is null ? [] : CategoryCatalog.Get(node.Category).Fields;
        foreach (var (key, property) in Texts)
        {
            var text = (string?)property.GetValue(attributes);
            check.OptionalText(text, $"attributes.{key}");
            if (text is not null && fields.FirstOrDefault(f => f.Key == key)?.Options is { } options)
                check.Check(options.Any(o => o.Value == text), $"attributes.{key}", "This value does not exist.");
        }
        return node;
    }

    public static void Url(Validation check, string? url) =>
        check.Check(string.IsNullOrWhiteSpace(url)
            || (url.Length <= MaxUrl && !url.Contains((char)0) && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var address) && address.Scheme is "http" or "https"),
            "url", $"Enter an address that starts with http:// or https://, up to {MaxUrl} characters.");

    /// <param name="category">The kind of the item. Null: the category itself is wrong.</param>
    public static void Costs(Validation check, IReadOnlyList<CostItem> costs, string? category)
    {
        if (!check.Check(costs.Count <= MaxCosts && costs.All(c => c is not null), "costs", $"Use up to {MaxCosts} costs."))
            return;
        foreach (var cost in costs)
        {
            check.Name(cost.Name, "costs");
            if (cost.Type is CostType.Fixed or CostType.PerM2)
                check.Amount(cost.Value, "costs");
            else
                check.Range(cost.Value, 0, 100, "costs");
            check.Check(cost.SellSourceCode is null || category is null || CategoryCatalog.Get(category).SourceCodes.Contains(cost.SellSourceCode),
                "costs", "The site does not have this category.");
        }
    }

    /// <summary>Without phone numbers that were pasted with the rest. Null when nothing is left.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : Scrubber.RedactPhones(text.Trim());

    /// <summary>Many sites repeat the title in the address, and some sellers write their number there. The number of an ad stays, or the link is broken.</summary>
    public static string? CleanUrl(string? url) => string.IsNullOrWhiteSpace(url) ? null : Mobile().Replace(url.Trim(), "%5B...%5D");

    /// <summary>A Georgian mobile number: 9 digits from 5 on, in the usual groups. In one piece only where it is not the whole part of an address.</summary>
    [GeneratedRegex(@"(?<![0-9])(?:(?:%2B|[+])?995(?:%20|[-_.+ ])?)?(?:(?<![/=])5[0-9]{8}|5[0-9]{2}(?:%20|[-_.+ ])(?:[0-9]{2}(?:%20|[-_.+ ])[0-9]{2}(?:%20|[-_.+ ])[0-9]{2}|[0-9]{3}(?:%20|[-_.+ ])?[0-9]{3}))(?![0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex Mobile();

    /// <summary>The place decides the kind of a property. Goods say size and number of pieces in their title, as collected ones do.</summary>
    public static ListingAttributes Clean(ListingAttributes attributes, CategoryNode node, string title)
    {
        var result = attributes with { };
        foreach (var property in Texts.Values)
            property.SetValue(result, Clean((string?)property.GetValue(attributes)));
        if (node.Category == Categories.General)
            return result with { Size = result.Size is { } size ? TitleValues.Size(size) ?? size : TitleValues.Size(title), Quantity = result.Quantity ?? TitleValues.Quantity(title) };
        return CategoryTree.PropertyTypes.FirstOrDefault(t => t.Value == node.Code).Key is { } type ? result with { PropertyType = type } : result;
    }
}
