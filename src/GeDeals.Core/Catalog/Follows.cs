using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Catalog;

/// <summary>"Watch this" on a product page and "Save and follow" of a live check: both make a focus target with the rule "good deals".</summary>
public static class Follows
{
    /// <summary>
    /// One way to write a choice, so that the same choice is found again: without empty filters, and a kind of property always with
    /// its propertyType, because the sites need it and older targets have it. Everything that takes a choice uses this first.
    /// </summary>
    public static ProductQuery Normalize(ProductQuery query)
    {
        var filters = query.Filters.Where(f => !FocusFilters.IsEmpty(f.Value)).ToDictionary(f => f.Key, f => f.Value);
        if (CategoryTree.PropertyTypes.FirstOrDefault(t => t.Value == query.CategoryCode).Key is { } type)
            filters["propertyType"] = new() { In = [type] };
        return query with { Filters = filters };
    }

    /// <summary>The target that follows exactly this choice, or null.</summary>
    public static async Task<FocusTarget?> FindAsync(AppDbContext db, ProductQuery query, CancellationToken ct)
    {
        var key = FocusFilters.Key(Normalize(query).Filters);
        return (await db.FocusTargets.Include(t => t.Rules).Where(t => t.CategoryCode == query.CategoryCode).OrderBy(t => t.Id).ToListAsync(ct))
            .FirstOrDefault(t => FocusFilters.Key(t.Filters) == key);
    }

    /// <summary>Changes the target when there is one already. The caller saves.</summary>
    public static async Task<FocusTarget> AddAsync(
        AppDbContext db, ProductQuery query, string name, int refreshMinutes, bool alerts, DateTimeOffset now, CancellationToken ct)
    {
        var target = await FindAsync(db, query, ct);
        if (target is null)
        {
            var category = (await db.CategoryNodes.SingleAsync(n => n.Code == query.CategoryCode, ct)).Category;
            db.Add(target = new FocusTarget
            {
                Name = name, Category = category, CategoryCode = query.CategoryCode, SourceCodes = CategoryCatalog.Get(category).SourceCodes,
                Filters = new(Normalize(query).Filters), Rules = await db.Rules.Where(r => r.IsDefault).ToListAsync(ct), CreatedAt = now,
            });
        }
        (target.RefreshMinutes, target.AlertsEnabled, target.Active, target.UpdatedAt) = (refreshMinutes, alerts, true, now);
        return target;
    }
}
