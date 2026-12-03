using System.Globalization;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <param name="Market">Latest row of the listing's group; null without a group.</param>
/// <param name="Snapshots">Of this listing, oldest first.</param>
internal sealed record RuleFacts(
    Listing Listing, ListingValuation? Valuation, MarketPrice? Market, IReadOnlyList<ListingSnapshot> Snapshots, DateTimeOffset Now);

/// <summary>Rule conditions and the reasons they give. Unknown data makes a condition false.</summary>
internal static class RuleSignals
{
    /// <summary>Smaller differences are not a price drop.</summary>
    public const decimal MinDropPct = 1;

    /// <summary>Null when the rule does not fire, otherwise every condition that was true.</summary>
    public static List<Reason>? Evaluate(Rule rule, RuleFacts facts)
    {
        var reasons = rule.Conditions.Select(c => Test(c, facts)).OfType<Reason>().ToList();
        return reasons.Count > 0 && (rule.Match == MatchMode.Any || reasons.Count == rule.Conditions.Count) ? reasons : null;
    }

    public static Reason? Test(RuleCondition condition, RuleFacts facts)
    {
        var x = facts.Listing;
        var v = facts.Valuation;
        Reason Because(decimal? value, string text) => new()
        {
            Signal = condition.Signal, Value = value, Threshold = condition.Value, Days = condition.Days, Text = text,
        };

        switch (condition.Signal)
        {
            case RuleSignal.GoodDeal:
                return v is null || !IsGoodDeal(v) ? null
                    : Because(v.BelowMarketPct, v.Verdict == Verdict.Buy ? "Good deal" : "Cheap, check it first") with { Comparables = v.Comparables };

            case RuleSignal.BelowMarketPct:
            case RuleSignal.BelowM2MedianPct:
                var perM2 = condition.Signal == RuleSignal.BelowM2MedianPct;
                if ((perM2 && x.Category != Categories.RealEstate) || !(v?.BelowMarketPct >= condition.Value)
                    || v.Confidence < Confidence.Medium || v.Warnings.Contains(WarningCode.SuspiciousPrice))
                    return null;
                return Because(v.BelowMarketPct,
                    $"{Text(v.BelowMarketPct)}% below the normal price{(perM2 ? " per m²" : "")} of {v.Comparables} similar listings{(facts.Market?.Basis == GroupBasis.Adjacent ? " (also the next year or size)" : "")}") with
                    { Comparables = v.Comparables };

            case RuleSignal.BelowSiteEstimate:
                return x.PriceGel < x.SiteEstimateMinGel
                    ? Because(x.PriceGel, $"Below the site's own estimate, which starts at {Gel(x.SiteEstimateMinGel)}") with { Threshold = x.SiteEstimateMinGel }
                    : null;

            case RuleSignal.PriceDropCount:
                if (condition.Days is null)
                    return null;
                var drops = DropTimes(facts.Snapshots).Count(t => t >= facts.Now.AddDays(-condition.Days.Value));
                return drops > 0 && drops >= condition.Value
                    ? Because(drops, $"Price dropped {(drops == 1 ? "once" : $"{drops} times")} in {condition.Days} days")
                    : null;

            case RuleSignal.PriceDropPct:
                if (condition.Days is null)
                    return null;
                var fall = TotalFallPct(facts.Snapshots, facts.Now.AddDays(-condition.Days.Value));
                return fall > 0 && fall >= condition.Value
                    ? Because(MarketMath.Round(fall.Value), $"Price fell {Text(fall)}% in {condition.Days} days")
                    : null;

            case RuleSignal.MaxDaysOnMarket:
                return facts.Market?.DaysOnMarket <= condition.Value
                    ? Because(facts.Market.DaysOnMarket, $"Similar listings are taken down after about {Text(facts.Market.DaysOnMarket)} days")
                    : null;

            case RuleSignal.FirstSeenWithinHours:
                var hours = (decimal)(facts.Now - x.FirstSeen).TotalHours;
                // An old listing that we found only now is not fresh.
                var siteHours = (decimal?)(facts.Now - (x.SitePostedDate ?? x.SiteOrderDate))?.TotalHours;
                return hours <= condition.Value && !(siteHours > condition.Value)
                    ? Because(MarketMath.Round(hours, 1), $"First seen {(hours < 1 ? "less than 1 hour" : Text(MarketMath.Round(hours, 1)) + " hours")} ago")
                    : null;

            case RuleSignal.SellerType:
                return condition.Seller is not null && x.SellerType == condition.Seller
                    ? Because(null, x.SellerType == SellerType.Dealer ? "Dealer or shop" : x.SellerType == SellerType.Private ? "Private seller" : "Seller type unknown")
                        with { Seller = x.SellerType }
                    : null;

            case RuleSignal.MinNetProfitGel:
                return v?.NetProfitGel >= condition.Value
                    ? Because(v.NetProfitGel, $"About {Gel(v.NetProfitGel)} stay after costs")
                    : null;

            default:
                return null;
        }
    }

    /// <summary>
    /// Also cheap ones whose only doubt is something that their site or their kind never tells: ss.ge does not say the condition of a
    /// building, so who watches its flats would wait for ever.
    /// </summary>
    private static bool IsGoodDeal(ListingValuation v) =>
        v.Verdict == Verdict.Buy
        || (v.Verdict == Verdict.CheckFirst && v.Confidence >= Confidence.Medium && !v.Warnings.Contains(WarningCode.SuspiciousPrice)
            && v.Warnings.Where(ListingValuer.IsDoubt).All(w => w is WarningCode.MixedBuildings or WarningCode.AlikeByTitle));

    /// <summary>Percent by which <paramref name="price"/> is lower than an earlier price; negative when higher.</summary>
    /// <returns>Null when they cannot be compared. A change of the exchange rate alone is never a fall.</returns>
    public static decimal? FallPct(
        decimal? earlierPrice, string? earlierCurrency, decimal? earlierUsd, decimal? price, string? currency, decimal? usd)
    {
        var (from, to) = earlierCurrency == currency ? (earlierPrice, price) : (earlierUsd, usd);
        return from > 0 && to is not null ? 100 * (1 - to / from) : null;
    }

    private static decimal? FallPct(ListingSnapshot earlier, ListingSnapshot later) =>
        FallPct(earlier.Price, earlier.Currency, earlier.PriceUsd, later.Price, later.Currency, later.PriceUsd);

    /// <summary>When the price dropped, oldest first.</summary>
    private static List<DateTimeOffset> DropTimes(IReadOnlyList<ListingSnapshot> snapshots)
    {
        var priced = snapshots.Where(s => s.Price is not null).ToList();
        return [.. priced.Zip(priced.Skip(1)).Where(p => FallPct(p.First, p.Second) >= MinDropPct).Select(p => p.Second.SeenAt)];
    }

    /// <param name="snapshots">Of one listing, oldest first.</param>
    public static AdHistory Drops(IReadOnlyList<ListingSnapshot> snapshots) =>
        DropTimes(snapshots) is { Count: > 0 } drops ? new(drops.Count, drops[^1]) : AdHistory.None;

    /// <summary>Against the price at the start of the window, so raising and lowering a price is not a fall.</summary>
    private static decimal? TotalFallPct(IReadOnlyList<ListingSnapshot> snapshots, DateTimeOffset since)
    {
        var priced = snapshots.Where(s => s.Price is not null).ToList();
        return priced.Count == 0 ? null : FallPct(priced.LastOrDefault(s => s.SeenAt <= since) ?? priced[0], priced[^1]);
    }

    public static string Gel(decimal? value) => value?.ToString("#,0", CultureInfo.InvariantCulture) + " GEL";

    private static string Text(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
}
