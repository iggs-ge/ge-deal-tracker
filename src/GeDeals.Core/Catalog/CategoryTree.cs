using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Catalog;

/// <summary>The common category tree in memory. A few hundred nodes, so it is loaded whole.</summary>
public sealed class CategoryTree
{
    /// <summary>Takes site categories that fit nowhere else. Always exists.</summary>
    public const string Other = "other";

    private readonly ILookup<string?, CategoryNode> _children;

    public CategoryTree(IEnumerable<CategoryNode> nodes)
    {
        Nodes = nodes.OrderBy(n => n.SortOrder).ThenBy(n => n.Code, StringComparer.Ordinal).ToDictionary(n => n.Code);
        _children = Nodes.Values.ToLookup(n => n.ParentCode);
    }

    public IReadOnlyDictionary<string, CategoryNode> Nodes { get; }

    public static async Task<CategoryTree> LoadAsync(AppDbContext db, CancellationToken ct) =>
        new(await db.CategoryNodes.AsNoTracking().ToListAsync(ct));

    public CategoryNode? Find(string? code) => code is null ? null : Nodes.GetValueOrDefault(code);

    /// <summary>Null for the top level.</summary>
    public IEnumerable<CategoryNode> Children(string? code) => _children[code];

    /// <summary>The node itself and everything below it.</summary>
    public string[] WithDescendants(string code)
    {
        var result = new List<string> { code };
        for (var i = 0; i < result.Count; i++)
            result.AddRange(_children[result[i]].Select(n => n.Code));
        return [.. result];
    }

    /// <summary>
    /// Different kinds of things are below this node (Vehicles: cars have other fields than boats). There are no common filters,
    /// so nothing can be searched, watched or checked here: the customer chooses one level deeper.
    /// </summary>
    public bool IsMixed(string code) => WithDescendants(code).Any(c => Nodes[c].Category != Nodes[code].Category);

    /// <summary>
    /// The sites for this place: those of its kind, also when a site above or next to it has another kind (myparts.ge has car parts,
    /// but the app reads no tires there). A node with different kinds below it has the sites of all of them.
    /// </summary>
    public IReadOnlyList<string> SourceCodes(string code) =>
        [.. WithDescendants(code).SelectMany(c => CategoryCatalog.Get(Nodes[c].Category).SourceCodes).Distinct()];

    /// <summary>
    /// What is read on a site for this place: its readable categories at or below the place, the largest first. Empty: the app does not
    /// know where the site has it and asks nothing there, because any other category would bring other things and use up the day.
    /// Everything that reads for a place uses this (docs/TECHNICAL.md, section 4.10).
    /// </summary>
    public IReadOnlyList<SourceCategory> ToRead(string code, string source, IEnumerable<SourceCategory> siteCategories)
    {
        if (!SourceCodes(code).Contains(source))
            return [];
        var places = WithDescendants(code).ToHashSet();
        return [.. siteCategories.Where(c => c.SourceCode == source && c.Readable && places.Contains(c.CategoryCode))
            .OrderByDescending(c => c.TotalCount ?? 0).ThenBy(c => c.ExternalId, StringComparer.Ordinal)];
    }

    /// <summary>
    /// For a place that the site has no own category for: the nearest place above it that the site has as a whole, where the customer can
    /// look instead. Null when there is none, or when different kinds of things are above.
    /// </summary>
    public string? Wider(string code, string source, IEnumerable<SourceCategory> siteCategories)
    {
        for (var above = Nodes[code].ParentCode; above is not null && !IsMixed(above); above = Nodes[above].ParentCode)
            if (ToRead(above, source, siteCategories).Any(c => c.CategoryCode == above))
                return above;
        return null;
    }

    /// <summary>The whole-market reading is on for this node and all nodes above it.</summary>
    public bool RotationEnabled(string code)
    {
        for (var node = Find(code); node is not null; node = Find(node.ParentCode))
            if (!node.RotationEnabled)
                return false;
        return true;
    }

    /// <summary>
    /// The place of a listing that no site category decides: from its kind and its attributes.
    /// </summary>
    public static string DefaultCode(string category, ListingAttributes attributes) => category switch
    {
        Categories.Cars => "cars",
        Categories.Parts => "car-parts",
        Categories.Electronics => "electronics",
        Categories.RealEstate => PropertyTypes.GetValueOrDefault(attributes.PropertyType ?? "", "real-estate"),
        _ => Other,
    };

    /// <summary>propertyType to node.</summary>
    public static readonly IReadOnlyDictionary<string, string> PropertyTypes = new Dictionary<string, string>
    {
        ["flat"] = "flats", ["house"] = "houses", ["cottage"] = "cottages", ["land"] = "land", ["commercial"] = "commercial", ["hotel"] = "hotels",
    };
}

/// <summary>One node of Catalog/category-tree.json. Children take what they do not say themselves from their parent.</summary>
/// <param name="Sites">Site code to the site's category ids or paths that belong here.</param>
/// <param name="Names">Well-known makes and models of this category as the sites write them, with other spellings: "iphone": ["აიფონი"].</param>
/// <param name="Ka">The Georgian name: the search finds it, and the categories of the sites are placed by it.</param>
/// <param name="En">What the customer sees.</param>
/// <param name="NamesKa">Other names a site may use for this category, to place new site categories.</param>
public sealed record CategorySeed(
    string Code, string Ka, string En, string? Category = null, ItemSize? Size = null, string[]? Words = null,
    Dictionary<string, string[]>? Names = null, string[]? NamesKa = null,
    Dictionary<string, string[]>? Sites = null, CategorySeed[]? Children = null)
{
    /// <summary>The tree as it is in the file.</summary>
    public static IReadOnlyList<CategorySeed> Roots { get; } = Read();

    private static CategorySeed[] Read()
    {
        using var file = typeof(CategorySeed).Assembly.GetManifestResourceStream("GeDeals.Core.Catalog.category-tree.json")!;
        return JsonSerializer.Deserialize<CategorySeed[]>(file, JsonDefaults.Storage)!;
    }

    /// <summary>All nodes, parents before their children.</summary>
    public static IEnumerable<(CategorySeed Seed, CategoryNode Node)> Flatten()
    {
        var order = 0;
        return Below(Roots, null);

        IEnumerable<(CategorySeed, CategoryNode)> Below(IEnumerable<CategorySeed> seeds, CategoryNode? parent)
        {
            foreach (var seed in seeds)
            {
                var node = new CategoryNode
                {
                    Code = seed.Code, ParentCode = parent?.Code, LabelKa = seed.Ka, LabelEn = seed.En,
                    Category = seed.Category ?? parent?.Category ?? Categories.General, Size = seed.Size ?? parent?.Size ?? ItemSize.Medium,
                    // A name of two words counts only as a whole: "land" alone is not a Land Cruiser.
                    Words = SearchText.Normalize(string.Join(' ',
                        [.. seed.Words ?? [], .. (seed.Names ?? []).SelectMany(n => n.Value.Append(n.Key)).Where(n => !n.Contains(' ')), .. seed.NamesKa ?? []])),
                    SortOrder = ++order,
                };
                yield return (seed, node);
                foreach (var child in Below(seed.Children ?? [], node))
                    yield return child;
            }
        }
    }
}
