using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>What to do with one listing: the verdict with its costs, places to sell and reasons.</summary>
internal static class BuyPlans
{
    /// <summary>Window for "price dropped" in the reasons.</summary>
    private const int DropDays = 14;

    /// <param name="entered">Costs for this item only. Null: the stored answer, which has the saved costs.</param>
    /// <returns>Null when the listing does not exist.</returns>
    public static async Task<BuyPlanDto?> ForListingAsync(AppDbContext db, long listingId, IReadOnlyList<CostItem>? entered, DateTimeOffset now, CancellationToken ct)
    {
        var listing = await db.Listings.AsNoTracking().Include(x => x.Group).Include(x => x.Valuation).SingleOrDefaultAsync(x => x.Id == listingId, ct);
        if (listing is null)
            return null;
        var settings = await db.GetSettingsAsync(ct);
        var profile = await db.GetCostProfileAsync(listing.Category, ct);
        var costs = entered is null ? Costs.Saved(profile, listing.Attributes.PropertyType) : Costs.ForThisItem(profile, entered);
        var latest = listing.GroupId is null ? null : await db.MarketPrices.AsNoTracking().Where(m => m.GroupId == listing.GroupId).OrderByDescending(m => m.Day).FirstOrDefaultAsync(ct);
        var family = listing.Group is null ? null : (await db.FamiliesAsync([listing.Group], now, settings, ct)).GetValueOrDefault(listing.Group.FamilyKey);
        var member = family?.Members(listing.Group!.Ordinal).SingleOrDefault(x => x.Id == listing.Id);
        var snapshots = await db.ListingSnapshots.AsNoTracking().Where(s => s.ListingId == listingId && s.Reason != SnapshotReason.Heartbeat)
            .OrderBy(s => s.SeenAt).ThenBy(s => s.Id).ToListAsync(ct);

        // The price can be gone since the last calculation. Then its amounts mean nothing.
        var outdated = listing.PriceGel is null && listing.Valuation?.MarketPriceGel is not null;
        var valuation = outdated ? null : listing.Valuation;
        if (entered is not null && valuation is not null && member is not null && (listing.Category != Categories.RealEstate || listing.AreaM2 > 0))
            valuation = ListingValuer.Value(listing, Judging.View(family!, member, latest?.DaysOnMarket, latest?.TrendPct, costs), costs, settings, now, RuleSignals.Drops(snapshots));

        return Plan(listing, valuation, valuation?.Verdict ?? (outdated ? Verdict.NoPrice : Verdict.NotValued), costs,
            valuation?.MarketPriceGel is null || member is null ? [] : Channels.Sell(family!, member.Group!.Ordinal, costs, member),
            // Without a group there is nothing to wait for.
            FamilyMarket.ResaleTime(latest?.DaysOnMarket, latest?.RemovedCount ?? 0, family?.HistoryDays ?? settings.MinHistoryDays, settings),
            FamilyMarket.Trend(latest?.TrendPct, family?.HistoryDays ?? settings.MinHistoryDays, settings),
            listing.PriceGel is null ? [] : Reasons(new RuleFacts(listing, valuation, latest, snapshots, now)), settings, settings.MinComparables,
            valuation?.MarketPriceGel is null || member is null ? 0 : family!.Stats(member.Group!.Ordinal, member).FromNeighbours);
    }

    /// <summary>What it would bring is said only for what is proven. The others see what similar ones ask and where.</summary>
    public static BuyPlanDto Plan(
        Listing x, ListingValuation? v, Verdict verdict, Costs costs, IReadOnlyList<ChannelDto> sell, ResaleTimeDto resaleTime, TrendDto trend,
        IReadOnlyList<Reason> reasons, AppSettings settings, int minComparables, int fromNeighbours) => new(
        v?.ToDto(), verdict, minComparables, fromNeighbours, x.PriceGel,
        v?.ExpectedResaleGel is null ? null : sell.Count > 0 ? sell[0].MedianGel : v.MarketPriceGel,
        costs.NegotiationPct, costs.MinProfitGel, settings.MarginPct,
        // At the most to pay, which is the asking price of a good deal.
        v?.MarketPriceGel is null ? [] : costs.On(sell.Count > 0 ? sell[0].SourceCode : x.SourceCode)
            .Amounts(x.AreaM2 ?? 0, v.MaxBuyGel ?? x.PriceGel!.Value, v.ExpectedResaleGel ?? v.MarketLowGel!.Value * (1 - costs.NegotiationPct / 100)),
        resaleTime, trend, v?.ExpectedResaleGel is null ? [.. sell.Select(c => c with { ExpectedNetGel = null })] : sell, reasons);

    /// <summary>Facts, not rules: no thresholds.</summary>
    private static IReadOnlyList<Reason> Reasons(RuleFacts facts)
    {
        RuleCondition[] checks =
        [
            new() { Signal = RuleSignal.BelowMarketPct, Value = 0.01m },
            new() { Signal = RuleSignal.PriceDropCount, Value = 1, Days = DropDays },
            new() { Signal = RuleSignal.BelowSiteEstimate },
        ];
        return [.. checks.Select(c => RuleSignals.Test(c, facts)).OfType<Reason>().Select(r => r.Signal == RuleSignal.BelowSiteEstimate ? r : r with { Threshold = null })];
    }
}
