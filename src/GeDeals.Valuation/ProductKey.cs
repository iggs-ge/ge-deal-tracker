using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>The kind of product a listing is, as a customer would name it (docs/TECHNICAL.md, section 7.4).</summary>
internal sealed record ProductKey(string CategoryCode, string Key, string Name, Dictionary<string, FilterValue> Filters)
{
    /// <summary>Makes and models of a category, in all spellings. They name one product, not every product of that category.</summary>
    private static readonly HashSet<string> Names =
        [.. CategorySeed.Flatten().SelectMany(n => n.Seed.Names ?? []).SelectMany(n => n.Value.Append(n.Key)).SelectMany(n => SearchText.Words(n))];

    /// <summary>Null: what it is, is not known well enough to name it.</summary>
    public static ProductKey? For(string category, string? categoryCode, string? city, ListingAttributes a, CategoryTree tree, Kinds kinds)
    {
        if (tree.Find(categoryCode) is not { } node || kinds.IsMixed(node.Code))
            return null;
        switch (category)
        {
            case Categories.Cars:
                return Of($"{a.Make?.Trim()} {a.Model?.Trim()}", ("make", a.Make), ("model", a.Model));
            case Categories.RealEstate:
                return Of($"{node.LabelEn}, {a.District?.Trim()}, {city?.Trim()}", ("propertyType", a.PropertyType), ("city", city), ("district", a.District));
            case Categories.Electronics:
                return Of($"{a.Brand?.Trim()} {a.Model?.Trim()}", ("brand", a.Brand), ("model", a.Model));
            case Categories.Parts:
                return Of($"{a.PartType?.Trim()}, {a.Make?.Trim()} {a.Model?.Trim()}", ("partType", a.PartType), ("make", a.Make), ("model", a.Model));
            case Categories.General:
                return string.IsNullOrWhiteSpace(a.Brand) ? Of(node.LabelEn) : Of($"{node.LabelEn}, {a.Brand.Trim()}", ("brand", a.Brand));
            default:
                return null;
        }

        ProductKey? Of(string name, params (string Field, string? Value)[] filters) =>
            filters.Any(f => string.IsNullOrWhiteSpace(f.Value)) ? null : new ProductKey(
                node.Code, string.Join('|', filters.Select(f => f.Value!.Trim().ToLowerInvariant().Replace('|', '/')).Prepend(node.Code)), name,
                filters.ToDictionary(f => f.Field, f => new FilterValue { In = [f.Value!.Trim()] }));
    }

    /// <summary>The same place without a brand holds all its goods, also those of this brand.</summary>
    public string? WholeNode(string category) => category == Categories.General && Key != CategoryCode ? CategoryCode : null;

    public Product ToProduct(string category, CategoryTree tree)
    {
        var node = tree.Nodes[CategoryCode];
        var words = string.Join(' ', SearchText.Words(node.Words).Where(w => !Names.Contains(w)));
        return new Product
        {
            Category = category, CategoryCode = CategoryCode, Key = Key, Name = Name, Filters = Filters,
            SearchText = SearchText.Normalize($"{Name} {node.LabelKa} {node.LabelEn} {words}"),
        };
    }
}
