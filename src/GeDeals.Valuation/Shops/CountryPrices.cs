using System.Globalization;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>What a kind costs in the whole country, by Geostat. Only a line to compare with: never a verdict.</summary>
internal static class CountryPrices
{
    private static readonly Dictionary<string, string> Units = new() { ["kilogram"] = "kg", ["litre"] = "l", ["piece"] = "piece" };

    /// <param name="unit">In which the product is compared. Averages in another unit say nothing about it.</param>
    public static async Task<IReadOnlyList<ShopAverageDto>> OfAsync(AppDbContext db, ShopKind kind, string? unit, CancellationToken ct)
    {
        if (unit is null || kind.Geostat is not { } names
            || await db.ExternalFacts.AsNoTracking().Where(f => f.Key == ExternalFact.AveragePrices).OrderByDescending(f => f.Period).FirstOrDefaultAsync(ct) is not { } month)
            return [];
        return [.. month.Values.Select(v => (Goods: v.Key.Split('|'), Price: decimal.Parse(v.Value, CultureInfo.InvariantCulture)))
            .Where(v => names.Contains(v.Goods[0]))
            .Select(v => (Name: v.Goods[0], Size: v.Goods[1].Split(' '), v.Price))
            .Where(v => v.Size is [_, var written] && Units.GetValueOrDefault(written) == unit)
            .Select(v => new ShopAverageDto(v.Name, MarketMath.Round(v.Price / decimal.Parse(v.Size[0], CultureInfo.InvariantCulture)), unit, month.Period)).OrderBy(a => a.Name, StringComparer.Ordinal)];
    }
}
