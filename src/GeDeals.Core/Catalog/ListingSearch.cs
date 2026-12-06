using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GeDeals.Core.Catalog;

/// <summary>
/// <see cref="FocusFilters.Matches"/> as a database query, so that a large category is not loaded to filter it. Both must give
/// the same answer; ListingSearchTests compares them. The result can be combined with more LINQ.
/// </summary>
public static class ListingSearch
{
    /// <param name="categoryCodes">From <see cref="CategoryTree.WithDescendants"/>. Null = the whole category.</param>
    public static IQueryable<Listing> SearchListings(
        this AppDbContext db, string category, string[]? categoryCodes, IReadOnlyDictionary<string, FilterValue> filters)
    {
        var parameters = new List<NpgsqlParameter>();
        var where = new List<string> { $"category = {Add(category)}" };
        if (categoryCodes is not null)
            where.Add($"category_code = any({Add(categoryCodes)})");

        // Column names and attribute keys come from CategoryCatalog. Everything a user typed is a parameter.
        foreach (var field in CategoryCatalog.Get(category).Fields)
        {
            if (!filters.TryGetValue(field.Key, out var filter) || FocusFilters.IsEmpty(filter))
                continue;
            switch (field.Type)
            {
                case FieldType.Price:
                    Range(filter.Currency == "USD" ? "price_usd" : "price_gel", filter);
                    break;
                case FieldType.Range:
                    Range(field.Key == "area" ? "area_m2" : $"(attributes->>'{field.Key}')::numeric", filter);
                    break;
                case FieldType.Text:
                    where.AddRange(SearchText.Words(filter.Contains).Select(word => $"strpos(search_text, {Add(word)}) > 0"));
                    break;
                case FieldType.Bool:
                    where.Add($"(attributes->>'{field.Key}')::boolean = {Add(filter.Is!.Value)}");
                    break;
                case var _ when field.Key == "city": // "Tbilisi" is also "თბილისი"
                    where.Add($"{SearchText.NormalizeSql("city")} = any({Add(filter.In!.Select(SearchText.Normalize).ToArray())})");
                    break;
                default:
                    var column = field.Key == "sellerType" ? "seller_type" : $"attributes->>'{field.Key}'";
                    where.Add($"lower({column}) = any({Add(filter.In!.Select(v => v.ToLowerInvariant()).ToArray())})");
                    break;
            }
        }
#pragma warning disable EF1002 // every typed value is a parameter, see above
        return db.Listings.FromSqlRaw($"select * from listings where {string.Join(" and ", where)}", [.. parameters]);
#pragma warning restore EF1002

        string Add(object value)
        {
            parameters.Add(new NpgsqlParameter($"f{parameters.Count}", value));
            return $"@f{parameters.Count - 1}";
        }

        void Range(string column, FilterValue filter)
        {
            if (filter.Min is { } min)
                where.Add($"{column} >= {Add(min)}");
            if (filter.Max is { } max)
                where.Add($"{column} <= {Add(max)}");
        }
    }
}
