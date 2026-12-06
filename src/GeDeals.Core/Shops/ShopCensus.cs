using System.Text.Json;
using GeDeals.Core.Config;

namespace GeDeals.Core.Shops;

public enum CensusVerdict { CanBeRead, Forbidden, Refused, OnlyByHand }

/// <param name="Reason">Of OnlyByHand: consent, personal, rulesNotRead, programs, others or noList.</param>
/// <param name="Sells">Codes of kinds, or "all" for a shop of nearly everything.</param>
/// <param name="Goods">So many it had in December 2026, when it could be seen.</param>
/// <param name="Search">The address of its search, with {q} for the words. Most of them were never opened.</param>
public sealed record CensusSite(string Host, CensusVerdict Verdict, string[] Sells, string? Reason = null, int? Goods = null, string? Search = null);

/// <summary>What the count of all shops of 4 December 2026 found (docs/research/market.md). Those that cannot be read are never asked by a program.</summary>
public static class ShopCensus
{
    public const string Everything = "all";

    private static readonly Dictionary<string, CensusSite> All = Load();

    public static IReadOnlyCollection<CensusSite> Sites => All.Values;

    /// <param name="host">With or without www, also one below a name that we know.</param>
    public static CensusSite? Find(string host)
    {
        for (var name = host.ToLowerInvariant(); name.Contains('.'); name = name[(name.IndexOf('.') + 1)..])
            if (All.TryGetValue(name, out var site))
                return site;
        return null;
    }

    /// <summary>Why no program asks it. Null: it can be read, or nobody looked at it.</summary>
    public static CensusVerdict? Of(string host) => Find(host)?.Verdict is { } verdict and not CensusVerdict.CanBeRead ? verdict : null;

    private static Dictionary<string, CensusSite> Load()
    {
        using var file = typeof(ShopCensus).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-census.json")!;
        return JsonSerializer.Deserialize<CensusSite[]>(file, JsonDefaults.Storage)!.ToDictionary(s => s.Host);
    }
}
