using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>New Year (docs/PRODUCT_SHOPS.md, section 6.3): from 1 December to 31 January. After 1 January it is about what is left over.</summary>
internal static class ShopSeason
{
    public const string Tree = "tree", Table = "table", Presents = "presents", Warm = "warm";
    public static readonly string[] Parts = [Tree, Table, Presents, Warm];
    private const int TableFirstFrom = 15, FreshFrom = 24, FreshUntil = 14;

    public static bool IsOn(DateOnly today) => today.Month is 12 or 1;

    /// <summary>31 December of this season. Between two seasons that of the next one.</summary>
    public static DateOnly NewYearsEve(DateOnly today) => new(today.Month == 1 ? today.Year - 1 : today.Year, 12, 31);

    public static string FirstPart(DateOnly today) => today is { Month: 12, Day: < TableFirstFrom } ? Tree : Table;

    /// <summary>The same as a condition of the table finds.</summary>
    public static string Sql(FindSql sql, string part, DateOnly today)
    {
        var kinds = sql.AnyOf("kind_code", ShopKinds.All.Where(k => Has(part, new() { KindCode = k.Code }, today)).Select(k => k.Code));
        return part != Warm ? kinds : $"{kinds} or (for_whom = 'Children' and {sql.AnyOf("kind_code", ShopKinds.All.Where(k => k.Sized is not null).Select(k => k.Code))})";
    }

    /// <summary>Bread that is bought on 5 December is no food for New Year. Children's clothes count as warm clothes.</summary>
    public static bool Has(string part, ShopProduct product, DateOnly today)
    {
        var kind = ShopKinds.Get(product.KindCode);
        return part == Table ? kind.NewYear == Table && (kind.Keeps == true || today is { Month: 12, Day: >= FreshFrom } or { Month: 1, Day: <= FreshUntil })
            : kind.NewYear == part || (part == Warm && kind.Sized is not null && product.ForWhom == ShopAudience.Children);
    }
}
