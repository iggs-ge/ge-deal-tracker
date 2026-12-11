using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>How complete an answer is (docs/PLAN_MARKET.md, section 6.3). Each seller that we know of stands in exactly one of the three lists.</summary>
internal sealed class FindCoverage(AppDbContext db)
{
    private const string Words = "{q}";

    /// <param name="question">As it was typed. It is put into the links, and the app itself never opens them.</param>
    /// <param name="shops">Goods of these kinds by shop, from the table finds.</param>
    public async Task<FindCoverageDto> GetAsync(
        string? question, IReadOnlyList<ShopKind> kinds, Dictionary<string, (int Goods, DateOnly SeenOn)> shops, IReadOnlyDictionary<string, ShopRound> rounds, CancellationToken ct)
    {
        // A shop of furniture sells corner sofas, and one of corner sofas sells furniture.
        var near = kinds.SelectMany(k => ShopKinds.WithDescendants(k.Code).Concat(Above(k))).ToHashSet();
        var georgian = kinds is [var only, ..] ? only.Words?.FirstOrDefault(w => w.Any(c => c is >= 'ა' and <= 'ჰ')) : null;
        var sources = (await db.Sources.AsNoTracking().ToListAsync(ct)).ToDictionary(s => s.Code);
        var byHost = sources.Values.DistinctBy(HostOf).ToDictionary(HostOf);
        var known = await db.Shops.AsNoTracking().ToDictionaryAsync(s => s.Code, ct);
        var all = await db.ShopItems.Where(i => i.GoneOn == null && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved).GroupBy(i => i.ReadOn).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

        CoverageSiteDto Site(string name, string host, Source? source, CensusSite? census, string? reason, (int Goods, DateOnly SeenOn)? here)
        {
            string? Link(string? words) => words is null || census?.Search is null ? null : census.Search.Replace(Words, Uri.EscapeDataString(words));
            var asked = string.IsNullOrWhiteSpace(question) || ShopSuggest.IsLink(question.Trim()) ? null : question.Trim();
            return new(name, source?.Code, reason, here?.Goods ?? 0, source is null ? null : all.GetValueOrDefault(source.Code), source?.SiteGoods ?? census?.Goods, here?.SeenOn,
                source is null ? null : rounds.GetValueOrDefault(source.Code)?.NextOn, host.Length == 0 ? null : $"https://{host}/", Link(asked ?? georgian), asked is null ? null : Link(georgian));
        }

        var (inside, later, outside, seen) = (new List<CoverageSiteDto>(), new List<CoverageSiteDto>(), new List<CoverageSiteDto>(), new HashSet<string>());
        foreach (var (code, here) in shops)
        {
            var shop = known.GetValueOrDefault(code);
            var source = sources.GetValueOrDefault(shop?.OwnSourceCode ?? code);
            var host = source is not null ? HostOf(source) : Uri.TryCreate(shop?.Url, UriKind.Absolute, out var url) ? Bare(url.IdnHost) : "";
            inside.Add(Site(shop?.Name ?? source?.Name ?? code, host, source, ShopCensus.Find(host), null, here));
            seen.Add(host);
        }
        foreach (var source in sources.Values.Where(s => s.IsShop && s.Look is null && s.Market == MarketCodes.Georgia && Sells((s.ReaderRow ?? ShopSites.Find(s.Code))?.Sells, near)))
            if (HostOf(source) is var host && ShopCensus.Of(host) is null && seen.Add(host))
                later.Add(Site(source.Name, host, source, ShopCensus.Find(host),
                    source.BlockedAt is not null ? "stopped" : source.WaitsForRules ? "rules" : !source.Enabled ? "off" : "next", null));
        foreach (var site in ShopCensus.Sites.Where(s => (s.Sells.Contains(ShopCensus.Everything) || Sells(s.Sells, near)) && !seen.Contains(s.Host)).OrderByDescending(s => s.Goods ?? 0).ThenBy(s => s.Host, StringComparer.Ordinal))
            if (site.Verdict != CensusVerdict.CanBeRead)
                outside.Add(Site(site.Host, site.Host, null, site, site.Verdict switch { CensusVerdict.Forbidden => "forbidden", CensusVerdict.Refused => "refused", _ => site.Reason }, null));
            else if (!byHost.ContainsKey(site.Host))
                later.Add(Site(site.Host, site.Host, null, site, "notBuilt", null));
        return new([.. kinds.Select(k => new ShopKindDto(k.Code, k.Name, k.Parent, k.Unit, k.Sized, k.NewYear, k.NoReader, shops.Values.Sum(s => s.Goods)))],
            inside.Count + later.Count + outside.Count, inside.Count + later.Count, inside.Count,
            [.. inside.OrderByDescending(s => s.Goods).ThenBy(s => s.Name, StringComparer.Ordinal)], [.. later.OrderBy(s => s.NextOn ?? DateOnly.MaxValue).ThenByDescending(s => s.OfAll ?? 0).ThenBy(s => s.Name, StringComparer.Ordinal)], outside, georgian);
    }

    private static bool Sells(string[]? sells, HashSet<string> near) => sells is not null && Array.Exists(sells, near.Contains);

    private static IEnumerable<string> Above(ShopKind kind)
    {
        for (var parent = ShopKinds.Find(kind.Parent); parent is not null; parent = ShopKinds.Find(parent.Parent))
            yield return parent.Code;
    }

    private static string HostOf(Source source) => Uri.TryCreate(source.BaseUrl, UriKind.Absolute, out var url) ? Bare(url.IdnHost) : source.Code;

    private static string Bare(string host) => host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
}
