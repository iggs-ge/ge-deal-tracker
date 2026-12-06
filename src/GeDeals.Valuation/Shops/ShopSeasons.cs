using System.Globalization;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <param name="Levels">January to December, 100 is the highest.</param>
/// <param name="Lowest">1 to 12.</param>
internal sealed record Season(IReadOnlyList<int> Levels, int Lowest, int Highest, decimal Pct)
{
    /// <summary>A smaller difference says more about the numbers than about the goods.</summary>
    private const decimal ClearFrom = 8;

    public bool Clear => Pct >= ClearFrom;
}

/// <summary>When things were cheap and dear in many years (docs/PLAN_0.8.md, section 4.5). It describes the past, and never changes a verdict.</summary>
internal static class ShopSeasons
{
    private const int FewestYears = 10;

    /// <returns>Null: some month has fewer than 10 years.</returns>
    public static (Season Season, int Years)? Of(IReadOnlyDictionary<string, string> changes)
    {
        var months = changes.Where(c => c.Key.Length == 7).GroupBy(c => int.Parse(c.Key[5..], CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => g.Select(c => decimal.Parse(c.Value, CultureInfo.InvariantCulture)).Order().ToList());
        return months.Count == 12 && months.Values.All(m => m.Count >= FewestYears)
            ? (Of([.. Enumerable.Range(1, 12).Select(m => MarketMath.Median(months[m]))]), months.Values.Max(m => m.Count)) : null;
    }

    /// <param name="medians">Of the twelve months. What all of them have together is the rise of all prices, and is taken off.</param>
    public static Season Of(IReadOnlyList<decimal> medians)
    {
        var logs = medians.Select(m => Math.Log((double)m / 100)).ToList();
        var (mean, sum) = (logs.Average(), 0.0);
        var levels = logs.ConvertAll(l => sum += l - mean);
        var (low, high) = (levels.Min(), levels.Max());
        return new([.. levels.Select(l => (int)Math.Round(100 * Math.Exp(l - high), MidpointRounding.AwayFromZero))], levels.IndexOf(low) + 1, levels.IndexOf(high) + 1,
            MarketMath.Round((decimal)(100 * (Math.Exp(high - low) - 1)), 1));
    }

    /// <summary>For the kinds that have numbers and that somebody can store. Those with a season first, the largest first.</summary>
    public static async Task<SeasonsDto> LoadAsync(AppDbContext db, CancellationToken ct)
    {
        var facts = (await db.ExternalFacts.AsNoTracking().Where(f => f.SourceCode == SourceCodes.Geostat && f.Key.StartsWith(ExternalFact.PriceChanges)).ToListAsync(ct))
            .GroupBy(f => f.Key[ExternalFact.PriceChanges.Length..]).ToDictionary(g => g.Key, g => g.MaxBy(f => f.Period, StringComparer.Ordinal)!.Values);
        var food = ShopKinds.WithDescendants("food");
        var found = ShopKinds.All.Where(k => k.Keeps == true || !food.Contains(k.Code)).SelectMany(k => (k.Geostat ?? []).Where(facts.ContainsKey).Select(name => (Kind: k, Name: name, Of: Of(facts[name])))).Where(x => x.Of is not null)
            .Select(x => new SeasonDto(x.Kind.Code, x.Kind.Name, x.Name, x.Of!.Value.Season.Levels, x.Of.Value.Season.Lowest, x.Of.Value.Season.Highest, x.Of.Value.Season.Pct, x.Of.Value.Years, x.Of.Value.Season.Clear))
            .OrderByDescending(s => s.Pct).ToList();
        return new(found.Count == 0 ? null : found.SelectMany(s => facts[s.Name].Keys).Max(StringComparer.Ordinal), found);
    }
}
