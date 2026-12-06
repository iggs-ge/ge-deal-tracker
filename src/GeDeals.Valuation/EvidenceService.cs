using System.Globalization;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>Facts from outside the marketplaces (docs/TECHNICAL.md, section 7.9). They explain and change no number.</summary>
internal sealed class EvidenceService(AppDbContext db, TimeProvider clock) : IEvidenceService
{
    private const string Tbilisi = "თბილისი";
    private const decimal IndexMatters = 3;
    private const int VinPartLength = 11, RateDays = 30;

    /// <summary>A newer quarter comes out some weeks after its end. When it is missing for longer, the old one says nothing about today.</summary>
    private const int IndexDays = 180;
    private static readonly Dictionary<string, string> NoValues = [];

    /// <param name="Estimate">Of the site; null for what the customer entered.</param>
    private sealed record Item(string Category, string? CategoryCode, string? City, ListingAttributes Attributes, string? Vin, Listing? Estimate);

    public async Task<IReadOnlyList<EvidenceDto>> ForProductAsync(ProductQuery query, CancellationToken ct)
    {
        if ((await CategoryTree.LoadAsync(db, ct)).Find(query.CategoryCode) is not { } node)
            return [];
        var city = query.Filters.GetValueOrDefault("city")?.In is [var only] ? only : null;
        return await MarketAsync(node.Category, city, ct);
    }

    public async Task<IReadOnlyList<EvidenceDto>> ForListingAsync(long listingId, CancellationToken ct)
    {
        var x = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == listingId, ct);
        return x is null ? [] : await ForItemAsync(new(x.Category, x.CategoryCode, x.City, x.Attributes, x.Vin, x), await ChecklistAsync(listingId, null, ct), ct);
    }

    public async Task<IReadOnlyList<EvidenceDto>> ForDealCheckAsync(int dealCheckId, CancellationToken ct)
    {
        var check = await db.DealChecks.AsNoTracking().Include(c => c.CategoryNode).SingleOrDefaultAsync(c => c.Id == dealCheckId, ct);
        return check is null ? [] : await ForItemAsync(
            new(check.CategoryNode!.Category, check.CategoryCode, check.Input.City, check.Input.Attributes, check.Input.Vin, null), await ChecklistAsync(null, dealCheckId, ct), ct);
    }

    public async Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(long? listingId, int? dealCheckId, CancellationToken ct)
    {
        var place = listingId is not null
            ? await db.Listings.Where(x => x.Id == listingId).Select(x => new { x.Category, x.CategoryCode }).SingleOrDefaultAsync(ct)
            : await db.DealChecks.Where(x => x.Id == dealCheckId).Select(x => new { x.CategoryNode!.Category, CategoryCode = (string?)x.CategoryCode }).SingleOrDefaultAsync(ct);
        if (place is null)
            return [];
        var ticks = await db.ChecklistTicks.AsNoTracking().Where(t => t.ListingId == listingId && t.DealCheckId == dealCheckId).ToDictionaryAsync(t => t.Code, ct);
        return [.. Checklists.For(place.Category, place.CategoryCode).Select(c =>
            new ChecklistItemDto(c.Code, c.Label, c.Url, ticks.GetValueOrDefault(c.Code)?.Result, ticks.GetValueOrDefault(c.Code)?.CheckedAt))];
    }

    private async Task<IReadOnlyList<EvidenceDto>> ForItemAsync(Item x, IReadOnlyList<ChecklistItemDto> ticks, CancellationToken ct)
    {
        var result = await MarketAsync(x.Category, x.City, ct);
        if (x.Estimate is { } l && (l.SiteEstimateGel ?? l.SiteEstimateMinGel ?? l.SiteEstimateMaxGel) is not null)
            result.Insert(1, await FoundAsync("siteEstimate", l.SourceCode, l.Url,
                l.PriceGel < l.SiteEstimateMinGel ? EvidenceEffect.For : l.PriceGel > l.SiteEstimateMaxGel ? EvidenceEffect.Against : EvidenceEffect.Info, TbilisiTime.DayOf(l.LastSeen),
                [("estimate", Text(l.SiteEstimateGel)), ("min", Text(l.SiteEstimateMinGel)), ("max", Text(l.SiteEstimateMaxGel)), ("asking", Text(l.PriceGel))], ct));
        if (x.Category == Categories.Cars)
        {
            if (x.Vin?.Length >= VinPartLength)
                await AddVinAsync(result, x, ct);
            result.Add(Ticked("carRecords", "Police, inspection, rs.ge", ticks, "customs", "fines", "inspection"));
        }
        if (x.Category == Categories.RealEstate)
            result.Add(Ticked("registry", "Public Registry", ticks, "owner", "mortgage", "shared", "area"));
        if (x.CategoryCode == "land")
            result.Add(Ticked("landUse", "Land use plan", ticks, "use"));
        return result;
    }

    /// <summary>What counts for everything of this kind.</summary>
    private async Task<List<EvidenceDto>> MarketAsync(string category, string? city, CancellationToken ct)
    {
        var result = new List<EvidenceDto>();
        if (category is not (Categories.RealEstate or Categories.Cars))
            return result;
        var rates = db.ExchangeRates.AsNoTracking().Where(r => r.Currency == "USD").OrderByDescending(r => r.ValidFrom);
        if (await rates.FirstOrDefaultAsync(ct) is { } rate)
        {
            var before = TbilisiTime.Today(clock).AddDays(-RateDays);
            var earlier = await rates.Where(r => r.ValidFrom <= before).Select(r => (decimal?)r.GelPerUnit).FirstOrDefaultAsync(ct);
            result.Add(await FoundAsync("usdRate", SourceCodes.Nbg, null, EvidenceEffect.Info, rate.ValidFrom,
                [("rate", Text(rate.GelPerUnit)), ("date", $"{rate.ValidFrom:yyyy-MM-dd}"), ("changePct30", Text(100 * (rate.GelPerUnit / earlier - 1)))], ct));
        }
        else
            result.Add(await NotCheckedAsync("usdRate", SourceCodes.Nbg, ct));
        if (category == Categories.RealEstate && city?.Trim() == Tbilisi)
        {
            var fact = await FactAsync("rppi:tbilisi", ct);
            var year = Number(fact?.Values.GetValueOrDefault("changeYearPct"));
            result.Add(year is null ? await NotCheckedAsync("tbilisiPriceIndex", SourceCodes.Geostat, ct)
                : await FoundAsync("tbilisiPriceIndex", fact!, ExternalFact.EndOfQuarter(fact!.Period).AddDays(IndexDays) < TbilisiTime.Today(clock) ? EvidenceEffect.Info
                    : year >= IndexMatters ? EvidenceEffect.For : year <= -IndexMatters ? EvidenceEffect.Against : EvidenceEffect.Info, [("period", fact.Period)], ct));
        }
        return result;
    }

    private async Task AddVinAsync(List<EvidenceDto> result, Item x, CancellationToken ct)
    {
        var fact = await FactAsync("vin:" + x.Vin![..VinPartLength].ToUpperInvariant(), ct);
        var make = fact?.Values.GetValueOrDefault("make");
        if (make is null)
        {
            result.Add(await NotCheckedAsync("vinDecoded", SourceCodes.Nhtsa, ct)); // also when they do not know it
            return;
        }
        var year = Number(fact!.Values.GetValueOrDefault("year"));
        // The model year can begin in the autumn before, so one year is no contradiction.
        var (ad, off) = (x.Attributes, Math.Abs(year - x.Attributes.Year ?? 0));
        result.Add(await FoundAsync("vinDecoded", fact,
            !SameMake(ad.Make, make) || off > 1 ? EvidenceEffect.Against : year is null || ad.Year is null || ad.Make is null || off == 1 ? EvidenceEffect.Info : EvidenceEffect.For, [], ct));
        if (fact.Values.GetValueOrDefault("model") is not { } model || year is null)
            return;
        var recalls = await FactAsync($"recalls:{make}:{model}:{Text(year)}".ToLowerInvariant(), ct);
        result.Add(recalls is null ? await NotCheckedAsync("recalls", SourceCodes.Nhtsa, ct)
            : await FoundAsync("recalls", recalls, EvidenceEffect.Info, [("make", make), ("model", model), ("year", Text(year))], ct));
    }

    /// <summary>"Mercedes" in an ad is "MERCEDES-BENZ" there. Unknown is no contradiction.</summary>
    private static bool SameMake(string? ad, string official) =>
        ad is null || Grouping.Words(ad) is var a && Grouping.Words(official) is var b && (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal));

    /// <summary>The customer has looked and ticked. Only all of them together are good news, one problem is enough for bad news.</summary>
    private static EvidenceDto Ticked(string code, string name, IReadOnlyList<ChecklistItemDto> ticks, params string[] codes)
    {
        var items = ticks.Where(t => codes.Contains(t.Code)).ToList();
        var problem = items.Any(t => t.Result == ChecklistResult.Problem);
        var found = problem || items.All(t => t.Result == ChecklistResult.Ok);
        return new EvidenceDto(code, name, items.Select(t => t.Url).FirstOrDefault(u => u is not null), found ? EvidenceState.Found : EvidenceState.NotChecked,
            problem ? EvidenceEffect.Against : found ? EvidenceEffect.For : EvidenceEffect.Info,
            found ? TbilisiTime.DayOf(items.Max(t => t.CheckedAt)!.Value) : null, NoValues);
    }

    private Task<ExternalFact?> FactAsync(string key, CancellationToken ct) =>
        db.ExternalFacts.AsNoTracking().Where(f => f.Key == key).OrderByDescending(f => f.Period).FirstOrDefaultAsync(ct);

    private Task<EvidenceDto> FoundAsync(string code, ExternalFact fact, EvidenceEffect effect, (string Key, string? Value)[] more, CancellationToken ct) =>
        FoundAsync(code, fact.SourceCode, fact.Url, effect, TbilisiTime.DayOf(fact.FetchedAt), [.. fact.Values.Select(v => (v.Key, (string?)v.Value)), .. more], ct);

    private async Task<EvidenceDto> FoundAsync(string code, string source, string? url, EvidenceEffect effect, DateOnly day, (string Key, string? Value)[] values, CancellationToken ct)
    {
        var site = await SiteAsync(source, ct);
        return new EvidenceDto(code, site.Name, url ?? site.Url, EvidenceState.Found, effect, day,
            values.Where(v => v.Value is not null).DistinctBy(v => v.Key).ToDictionary(v => v.Key, v => v.Value!));
    }

    private async Task<EvidenceDto> NotCheckedAsync(string code, string source, CancellationToken ct)
    {
        var site = await SiteAsync(source, ct);
        return new EvidenceDto(code, site.Name, site.Url, EvidenceState.NotChecked, EvidenceEffect.Info, null, NoValues);
    }

    private async Task<(string Name, string? Url)> SiteAsync(string code, CancellationToken ct) =>
        await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, ct) is { } source ? (source.Name, source.BaseUrl) : (code, null);

    private static string? Text(decimal? value) => value is null ? null : MarketMath.Round(value.Value, 4).ToString("0.####", CultureInfo.InvariantCulture);

    private static decimal? Number(string? text) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
}
