using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>An active listing with what the lists need to know, so that thousands can be sorted without loading them whole.</summary>
/// <param name="Item">Equal for listings of the same item.</param>
/// <param name="Listing">Only for those that are calculated in memory.</param>
/// <param name="Stale">Shown, but not counted as seen now (<see cref="ListingStale"/>).</param>
internal sealed record Offer(
    long Id, string Item, int? GroupId, decimal? PriceGel, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, Verdict Verdict, Confidence Confidence,
    decimal? BelowPct, decimal? MarketPriceGel, decimal? Score, bool Suspicious, Listing? Listing = null, bool Stale = false)
{
    public static Offer Of(Listing x, string item) => new(
        x.Id, item, x.GroupId, x.PriceGel, x.FirstSeen, x.LastSeen, x.Valuation?.Verdict ?? Verdict.NotValued, x.Valuation?.Confidence ?? Confidence.None,
        x.Valuation?.BelowMarketPct, x.Valuation?.MarketPriceGel, x.Valuation?.Score, x.Valuation?.Warnings.Contains(WarningCode.SuspiciousPrice) == true, x);
}

/// <summary>
/// The three lists that product page, live check and discovery show (docs/TECHNICAL.md, sections 7.4 and 7.6). Every item is in one of
/// them once: good deals, check first, others.
/// </summary>
internal sealed class RankedOffers
{
    private readonly DateTimeOffset _fresh, _now;
    private readonly Dictionary<string, int> _copies;

    public RankedOffers(IEnumerable<Offer> offers, DateTimeOffset now, AppSettings settings)
    {
        (_fresh, _now) = (now.AddDays(-settings.DirectCheckAfterDays), now);
        var items = offers.GroupBy(o => o.Item).ToList();
        _copies = items.ToDictionary(g => g.Key, g => g.Count());
        var shown = items.Select(g => g.OrderByDescending(IsGood).ThenByDescending(o => o.Verdict == Verdict.CheckFirst).ThenByDescending(o => o.PriceGel > 0).ThenBy(o => o.PriceGel)
            .ThenByDescending(o => o.LastSeen).First()).ToList();
        Items = shown;
        Good = [.. shown.Where(IsGood).OrderByDescending(o => o.Score).ThenByDescending(o => o.BelowPct).ThenBy(o => o.Id)];
        CheckFirst = [.. shown.Where(o => o.Verdict == Verdict.CheckFirst).OrderBy(o => o.Suspicious).ThenByDescending(IsFresh)
            .ThenByDescending(o => o.Confidence).ThenByDescending(o => o.BelowPct).ThenBy(o => o.Id)];
        Others = [.. shown.Where(o => !IsGood(o) && o.Verdict != Verdict.CheckFirst).OrderByDescending(IsFresh)
            .ThenBy(o => o.PriceGel is not > 0 ? 3 : o.BelowPct is null ? 2 : o.Verdict == Verdict.Skip ? 1 : 0)
            .ThenByDescending(o => o.BelowPct).ThenBy(o => o.PriceGel).ThenBy(o => o.Id)];
    }

    public IReadOnlyList<Offer> Items { get; }
    public IReadOnlyList<Offer> Good { get; }
    public IReadOnlyList<Offer> CheckFirst { get; }
    public IReadOnlyList<Offer> Others { get; }

    private bool IsFresh(Offer o) => o.LastSeen >= _fresh;

    private bool IsGood(Offer o) => o.Verdict == Verdict.Buy && IsFresh(o);

    /// <summary>The listings behind them, in the same order.</summary>
    public async Task<IReadOnlyList<ListingSummaryDto>> LoadAsync(AppDbContext db, IEnumerable<Offer> offers, CancellationToken ct)
    {
        var all = offers.ToList();
        var ids = all.Where(o => o.Listing is null).Select(o => o.Id).ToList();
        var stopped = await ListingStale.StoppedAsync(db, ct);
        var stored = ids.Count == 0 ? [] : await db.Listings.AsNoTracking().Include(x => x.Group).Include(x => x.Valuation).Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return [.. all.Select(o => (Offer: o, Listing: o.Listing ?? stored.GetValueOrDefault(o.Id))).Where(o => o.Listing is not null)
            .Select(o => o.Listing!.ToSummaryDto(_copies[o.Offer.Item], ListingStale.Since(o.Listing!, stopped, _now)))];
    }
}
