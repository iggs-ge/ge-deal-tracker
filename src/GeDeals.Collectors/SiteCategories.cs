using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>The categories of the sites and their places in the common tree (docs/TECHNICAL.md, section 4.11).</summary>
internal sealed class SiteCategories(AppDbContext db)
{
    private static readonly ILookup<string, string> NodesByName = CategorySeed.Flatten()
        .SelectMany(n => new[] { n.Seed.Ka, n.Seed.En }.Concat(n.Seed.NamesKa ?? []).Select(name => (Name: SearchText.Normalize(name.Trim()), n.Seed.Code)))
        .ToLookup(n => n.Name, n => n.Code);

    private List<SourceCategory>? _all;
    private CategoryTree? _tree;

    public CategoryTree Tree => _tree!;

    /// <summary>The positions in these rows can be old: a reading loads its own row.</summary>
    public IReadOnlyList<SourceCategory> All => _all!;

    /// <summary>Once per job.</summary>
    public async Task LoadAsync(CancellationToken ct)
    {
        _tree ??= await CategoryTree.LoadAsync(db, ct);
        _all ??= await db.SourceCategories.AsNoTracking().ToListAsync(ct);
    }

    /// <summary>After a page that was not saved: the next use loads again.</summary>
    public void Forget() => (_all, _tree) = (null, null);

    public CategoryNode? PlaceOf(string source, string? id) => id is null ? null : Tree.Find(Find(source, id)?.CategoryCode);

    /// <summary>Gives every category its place, parents before their children. Adds new rows to the context; the caller saves.</summary>
    public async Task LearnAsync(string source, IEnumerable<SiteCategory> categories, CancellationToken ct)
    {
        await LoadAsync(ct);
        foreach (var category in categories.DistinctBy(c => c.Id))
        {
            var readable = category.Readable && !_all!.Any(c => c.SourceCode == source && c.ParentExternalId == category.Id);
            if (Find(source, category.Id) is { } known)
                await ChangeAsync(known, category.Name, category.ParentId, readable, ct);
            else
            {
                var row = new SourceCategory
                {
                    SourceCode = source, ExternalId = category.Id, Name = category.Name, ParentExternalId = category.ParentId,
                    CategoryCode = PlaceFor(source, category).Code, Readable = readable,
                };
                db.Add(row);
                _all!.Add(row);
            }
            if (category.ParentId is { } id && Find(source, id) is { Readable: true } parent)
                await ChangeAsync(parent, parent.Name, parent.ParentExternalId, false, ct); // its children are read
        }
    }

    private SourceCategory? Find(string source, string id) => _all!.Find(c => c.SourceCode == source && c.ExternalId == id);

    /// <summary>Only what the site says. The place and the position of the reading stay.</summary>
    private async Task ChangeAsync(SourceCategory row, string name, string? parent, bool readable, CancellationToken ct)
    {
        if ((row.Name, row.ParentExternalId, row.Readable) == (name, parent, readable))
            return;
        (row.Name, row.ParentExternalId, row.Readable) = (name, parent, readable);
        if (db.Entry(row).State != EntityState.Added)
            await db.SourceCategories.Where(c => c.SourceCode == row.SourceCode && c.ExternalId == row.ExternalId).ExecuteUpdateAsync(
                s => s.SetProperty(c => c.Name, name).SetProperty(c => c.ParentExternalId, parent).SetProperty(c => c.Readable, readable), ct);
    }

    private CategoryNode PlaceFor(string source, SiteCategory category)
    {
        if (Tree.Find(category.Place) is { } given)
            return given;
        // Only a kind this site has. Car parts on mymarket.ge are goods: the node "car-parts" needs fields that only myparts.ge gives.
        var named = NodesByName[SearchText.Normalize(category.Name.Trim())].Select(Tree.Find)
            .FirstOrDefault(n => n is not null && CategoryCatalog.Get(n.Category).SourceCodes.Contains(source));
        return named ?? NewNode($"{source}-{category.Id}", category.Name, PlaceOf(source, category.ParentId) ?? Tree.Nodes[CategoryTree.Other]);
    }

    private CategoryNode NewNode(string code, string name, CategoryNode parent)
    {
        if (Tree.Find(code) is { } known)
            return known;
        var node = new CategoryNode
        {
            Code = code, ParentCode = parent.Code, Category = parent.Category, LabelKa = name, LabelEn = SearchText.Romanize(name), Size = parent.Size,
            SortOrder = Tree.Nodes.Values.Max(n => n.SortOrder) + 1,
        };
        db.Add(node);
        _tree = new CategoryTree(Tree.Nodes.Values.Append(node));
        return node;
    }
}
