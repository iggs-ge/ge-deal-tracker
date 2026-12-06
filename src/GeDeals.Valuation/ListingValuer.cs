using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>What the market says about one listing. The listing itself is not part of it.</summary>
/// <param name="UnitMedian">GEL, for real estate GEL per m². Null = not enough data, see <paramref name="Reason"/>.</param>
/// <param name="UnitLow">A quarter of the prices is lower.</param>
/// <param name="UnitHigh">A quarter of the prices is higher.</param>
/// <param name="DaysOnMarket">Null = unknown.</param>
/// <param name="TrendPct">Null = unknown.</param>
/// <param name="MixedBuildings">Homes: it was also compared with another or an unknown kind of building.</param>
/// <param name="SellSource">The site suggested for selling. Null: the listing's own.</param>
/// <param name="UnitResale">When some of the prices were really paid: the careful resale price, without a discount for those.</param>
/// <param name="Own">With prices of the customer. They chose them, so there is a most to pay, but never a "good deal".</param>
internal sealed record MarketView(
    decimal? UnitMedian, decimal UnitLow, decimal UnitHigh, int Comparables, Confidence Confidence, decimal? DaysOnMarket, decimal? TrendPct,
    NotEnoughReason? Reason = null, bool MixedBuildings = false, bool AlikeByTitle = false, string? SellSource = null, decimal? UnitResale = null, bool Own = false);

/// <summary>Price drops of one ad.</summary>
internal sealed record AdHistory(int Drops, DateTimeOffset? LastDropAt)
{
    public static readonly AdHistory None = new(0, null);
}

/// <summary>The costs that count for one item.</summary>
internal sealed record Costs(IReadOnlyList<CostItem> Items, bool Set, decimal NegotiationPct, decimal? MinProfitGel)
{
    /// <summary>The saved profile. Its costs per m² are for the repair of homes: on a plot of 600 m² they would be absurd.</summary>
    public static Costs Saved(CostProfile profile, string? propertyType) => new(
        !profile.CostsSet ? [] : [.. profile.Costs.Where(c => c.Type != CostType.PerM2 || propertyType != "land")],
        profile.CostsSet, profile.NegotiationPct, profile.MinProfitGel);

    /// <summary>What the customer entered for this one item.</summary>
    public static Costs ForThisItem(CostProfile profile, IReadOnlyList<CostItem> entered) =>
        new(entered, true, profile.NegotiationPct, profile.MinProfitGel);

    /// <summary>Without those that apply only when selling on another site.</summary>
    public Costs On(string sellSource) => this with { Items = [.. Items.Where(c => c.SellSourceCode is null || c.SellSourceCode == sellSource)] };

    public decimal Percent(CostType type) => Items.Where(c => c.Type == type).Sum(c => c.Value) / 100;

    public decimal Fixed(decimal areaM2) => Items.Sum(c => c.Type switch { CostType.Fixed => c.Value, CostType.PerM2 => c.Value * areaM2, _ => 0 });

    /// <summary>What selling on this site costs: percentages of the sale and everything that applies to this site only.</summary>
    public decimal Selling(string source, decimal resaleGel) => On(source).Items.Sum(c => c.Type switch
    {
        CostType.PercentOfSell => c.Value / 100 * resaleGel,
        CostType.Fixed when c.SellSourceCode is not null => c.Value,
        _ => 0,
    });

    public IReadOnlyList<PlanCostDto> Amounts(decimal areaM2, decimal buyGel, decimal resaleGel) =>
    [
        .. Items.Select(c => new PlanCostDto(c.Name, MarketMath.Round(c.Type switch
        {
            CostType.Fixed => c.Value,
            CostType.PerM2 => c.Value * areaM2,
            CostType.PercentOfBuy => c.Value / 100 * buyGel,
            _ => c.Value / 100 * resaleGel,
        }))),
    ];
}

/// <summary>The advisor formulas for one listing, rule version 4 (docs/TECHNICAL.md, section 7.3).</summary>
internal static class ListingValuer
{
    public const int RuleVersion = 4;

    /// <summary>From here on nothing is a good deal, whatever the costs.</summary>
    private const decimal NeverBelowPct = 45;
    /// <summary>Between the price where a good deal begins and the one that is too cheap there are always so many points.</summary>
    private const decimal RoomForDealsPct = 5;
    private const int FreshDropDays = 30;

    /// <param name="market">Null: nothing says what it is alike.</param>
    public static ListingValuation Value(Listing x, MarketView? market, Costs costs, AppSettings settings, DateTimeOffset now, AdHistory ad)
    {
        var result = new ListingValuation { ListingId = x.Id, CostsSet = costs.Set };
        var daysOnline = (now - FamilyMarket.PostedAt(x)).TotalDays;
        AddFacts(result.Warnings, x, settings, now, ad, daysOnline);
        if (market is null && x.DealType == DealType.Sale && x.PriceGel is not > 0)
        {
            result.Verdict = Verdict.NoPrice;
            return result;
        }
        if (market is null)
        {
            result.Verdict = Verdict.NotValued;
            result.NotEnoughReason = x.DealType == DealType.Sale && x.Category is Categories.Electronics or Categories.Parts or Categories.General ? NotEnoughReason.NotAlike : null;
            return result;
        }
        result.Comparables = market.Comparables;
        if (x.PriceGel is not > 0)
        {
            result.Verdict = Verdict.NoPrice;
            return result;
        }
        if (market.UnitMedian is null)
        {
            (result.Verdict, result.NotEnoughReason) = (Verdict.NotEnoughData, market.Reason);
            return result;
        }

        var realEstate = x.Category == Categories.RealEstate;
        var units = realEstate ? x.AreaM2!.Value : 1;
        var asking = x.PriceGel.Value;
        var median = market.UnitMedian.Value * units;
        var resale = units * (market.UnitResale ?? market.UnitLow * (1 - costs.NegotiationPct / 100));
        var below = 100 * (1 - asking / median);
        costs = costs.On(market.SellSource ?? x.SourceCode);
        var limit = Limit(resale, x.AreaM2 ?? 0, costs, settings);

        var tooCheap = settings.SuspiciousBelowPct;
        if (!realEstate)
            tooCheap = Math.Max(tooCheap, Math.Min(NeverBelowPct, 100 * (1 - limit / median) + RoomForDealsPct));
        var suspicious = below >= tooCheap && asking < market.UnitLow * units; // what a quarter of the others ask is nothing special

        if (market.DaysOnMarket > 60) result.Warnings.Add(WarningCode.SlowSeller);
        if (market.TrendPct <= -5) result.Warnings.Add(WarningCode.FallingPrices);
        if (market.Comparables < 15 && !market.Own) result.Warnings.Add(WarningCode.FewComparables);
        if (market.AlikeByTitle) result.Warnings.Add(Grouping.AlikeOnlyByTitle(x.Category, x.Attributes) ? WarningCode.AlikeByTitle : WarningCode.DetailNotSaid);
        // A saved page of myauto.ge does not always say it. Cars with the wheel on the right cost less and would look like good deals.
        if (x.SourceCode == SourceCodes.MyAuto && x.Category == Categories.Cars && x.Attributes.RightHandDrive is null)
            result.Warnings.Add(WarningCode.WheelNotSaid);
        if (realEstate && (market.MixedBuildings || x.Attributes.PropertyType is not ("flat" or "house" or "cottage") || x.Attributes.BuildingStatus is null))
            result.Warnings.Add(WarningCode.MixedBuildings);
        if (suspicious) result.Warnings.Add(WarningCode.SuspiciousPrice);
        if (!costs.Set) result.Warnings.Add(WarningCode.CostsNotSet);

        var sure = market.Confidence >= Confidence.Medium;
        var proven = sure && !market.Own && !result.Warnings.Any(IsDoubt);
        result.Verdict = suspicious ? Verdict.CheckFirst
            : asking <= limit ? proven ? Verdict.Buy : Verdict.CheckFirst
            : limit >= 0.9m * asking ? Verdict.Negotiate
            : Verdict.Skip;
        result.Confidence = market.Confidence;
        result.MarketPriceGel = MarketMath.Round(median);
        result.MarketLowGel = MarketMath.Round(market.UnitLow * units);
        result.MarketHighGel = MarketMath.Round(market.UnitHigh * units);
        result.BelowMarketPct = MarketMath.Round(below);
        if (suspicious)
            return result;

        if (sure || market.Own)
        {
            // The rounding must not turn a good asking price into "too expensive". Null: the costs are more than it brings.
            result.MaxBuyGel = asking <= limit ? asking : MarketMath.RoundDown(limit) is > 0 and var most ? most : null;
        }
        if (result.MaxBuyGel is not null && result.Verdict != Verdict.Skip)
        {
            var offer = MarketMath.RoundDown(result.MaxBuyGel.Value * (1 - OfferPct(settings, daysOnline, ad) / 100));
            result.FirstOfferGel = offer > 0 ? offer : null;
        }
        // No profit for anything that is not proven. With own prices the customer decides what is alike, and knows the costs.
        if (result.Verdict == Verdict.Buy || (market.Own && costs.Set && result.Verdict == Verdict.CheckFirst))
            AddProfit(result, asking, resale, x.AreaM2 ?? 0, costs, market, settings);
        return result;
    }

    /// <summary>The most to pay for something that brings this resale price. Never negative.</summary>
    public static decimal Limit(decimal resale, decimal areaM2, Costs costs, AppSettings settings)
    {
        var left = resale * (1 - costs.Percent(CostType.PercentOfSell)) - costs.Fixed(areaM2);
        var buy = 1 + costs.Percent(CostType.PercentOfBuy);
        return Math.Max(0, Math.Min((left - (costs.MinProfitGel ?? 0)) / buy, left / (buy + settings.MarginPct / 100)));
    }

    /// <summary>One of these is enough: the price is good, but an important fact is missing.</summary>
    public static bool IsDoubt(WarningCode code) => code is
        WarningCode.MixedBuildings or WarningCode.UnknownMileage or WarningCode.AlikeByTitle or WarningCode.DetailNotSaid or WarningCode.WheelNotSaid or WarningCode.OldAd or WarningCode.MaybeGone;

    public static (decimal Roi, decimal Speed, decimal Confidence) Factors(decimal r, decimal? daysOnMarket, Confidence confidence) => (
        Math.Clamp(r / 0.20m, 0, 1),
        daysOnMarket is null ? 0.75m : 1 - 0.5m * Math.Clamp((daysOnMarket.Value - 14) / (90 - 14), 0, 1),
        confidence switch { Confidence.High => 1.0m, Confidence.Medium => 0.8m, Confidence.Low => 0.6m, _ => 0 });

    /// <summary>What the ad itself says, without any market.</summary>
    private static void AddFacts(List<WarningCode> warnings, Listing x, AppSettings settings, DateTimeOffset now, AdHistory ad, double daysOnline)
    {
        var a = x.Attributes;
        if (x.Category == Categories.Cars)
        {
            if (a.CustomsCleared == false) warnings.Add(WarningCode.CustomsNotCleared);
            if (a.Mileage is not > 0) warnings.Add(WarningCode.UnknownMileage); // sites write 0 when nobody entered it
        }
        if (a.PropertyType == "flat" && a.Floor is not null)
        {
            if (a.Floor <= 1) warnings.Add(WarningCode.FirstFloor);
            else if (a.Floor == a.TotalFloors) warnings.Add(WarningCode.LastFloor);
        }
        if (x.Status != ListingStatus.Active)
            return;
        if (daysOnline > settings.OldAdDays && !(ad.LastDropAt >= now.AddDays(-FreshDropDays))) warnings.Add(WarningCode.OldAd);
        if (x.LastSeen < now.AddDays(-settings.DirectCheckAfterDays)) warnings.Add(WarningCode.MaybeGone);
    }

    private static void AddProfit(ListingValuation result, decimal asking, decimal resale, decimal areaM2, Costs costs, MarketView market, AppSettings settings)
    {
        var room = resale - asking;
        result.ExpectedResaleGel = MarketMath.Round(resale);
        result.RoomGel = MarketMath.Round(room);
        var r = room / asking - settings.MarginPct / 100; // the margin stands for the costs that are not known
        if (costs.Set)
        {
            var amount = costs.Fixed(areaM2) + costs.Percent(CostType.PercentOfBuy) * asking + costs.Percent(CostType.PercentOfSell) * resale;
            r = (room - amount) / (asking + amount);
            result.CostsGel = MarketMath.Round(amount);
            result.NetProfitGel = MarketMath.Round(room - amount);
            result.TotalCostGel = MarketMath.Round(asking + amount);
            result.RoiPct = MarketMath.Round(100 * r);
        }
        var (roi, speed, confidence) = Factors(r, market.DaysOnMarket, market.Confidence);
        result.Score = MarketMath.Round(100 * roi * speed * confidence);
        result.RoiFactor = MarketMath.Round(roi, 4);
        result.SpeedFactor = MarketMath.Round(speed, 4);
        result.ConfidenceFactor = confidence;
    }

    private static decimal OfferPct(AppSettings settings, double daysOnline, AdHistory ad) =>
        Math.Max(settings.FirstOfferPct, daysOnline >= 90 || ad.Drops >= 2 ? 15 : daysOnline >= 30 || ad.Drops >= 1 ? 10 : 5);
}
