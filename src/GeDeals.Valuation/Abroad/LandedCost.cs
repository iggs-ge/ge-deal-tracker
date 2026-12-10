using System.Globalization;
using GeDeals.Core.Abroad;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Abroad;

/// <summary>A price abroad: of an offer of a source, or typed by the owner (<see cref="Source"/> null).</summary>
/// <param name="ShippingUsd">To the forwarder's US address. Null: the shop did not say.</param>
/// <param name="DeliveryFrom">When the source says it reaches the forwarder, at the soonest and at the latest.</param>
public sealed record LandedOffer(decimal PriceUsd, decimal? ShippingUsd, string? Source = null, DateOnly? DeliveryFrom = null, DateOnly? DeliveryTo = null);

/// <summary>Whose weight: the source's, the owner's, or our guess of the kind.</summary>
public enum WeightFrom { Source, You, Kind }

/// <param name="Kg">Real weight. Null: not known.</param>
/// <param name="BoxCm">Length, width and height. Null: not known.</param>
public sealed record LandedParcel(string Kind, decimal? Kg, IReadOnlyList<decimal>? BoxCm, WeightFrom From)
{
    private const decimal KgPerPound = 0.4536m, CmPerInch = 2.54m;

    /// <summary>The owner's weight of this item, else his weight of the kind, else our guess of the kind (docs/PLAN_0.11.md, section 5.2, step 1).</summary>
    /// <param name="box">With <paramref name="kg"/>: the box of the item, or none.</param>
    public static LandedParcel For(string kind, ImportSettings settings, decimal? kg = null, IReadOnlyList<int>? box = null)
    {
        if (kg is { } given)
            return new(kind, given, Cm(box), WeightFrom.You);
        if (ImportCatalog.Up(kind).Select(k => settings.Weights.GetValueOrDefault(k)).FirstOrDefault(w => w is not null) is { } mine)
            return new(kind, mine.Kg, Cm(mine.BoxCm), WeightFrom.You);
        return ImportCatalog.Parcel(kind) is { } guess ? new(kind, guess.Kg, Cm(guess.Box), WeightFrom.Kind) : new(kind, null, null, WeightFrom.Kind);
    }

    /// <summary>A source that gives pounds and inches (Best Buy's <c>shippingWeight</c>, <c>width</c>, <c>height</c>, <c>depth</c>): kg to 0.01, cm to 0.1.</summary>
    public static LandedParcel FromSource(string kind, decimal pounds, decimal? width, decimal? height, decimal? depth) =>
        new(kind, Math.Round(pounds * KgPerPound, 2, MidpointRounding.AwayFromZero),
            width is { } w && height is { } h && depth is { } d ? [.. new[] { w, h, d }.Select(x => Math.Round(x * CmPerInch, 1, MidpointRounding.AwayFromZero))] : null,
            WeightFrom.Source);

    private static decimal[]? Cm(IReadOnlyList<int>? box) => box is null ? null : [.. box.Select(x => (decimal)x)];
}

/// <summary>The National Bank's GEL for one USD, and its first day.</summary>
public sealed record UsdRate(decimal GelPerUnit, DateOnly ValidFrom);

/// <summary>
/// What a price in a US shop costs in Tbilisi, part by part (docs/PLAN_0.11.md, section 5.2; docs/research/usa-import-costs.md, section 2). Pure: the rules come
/// from the data files of <see cref="ImportCatalog"/>, the rate and the day from the caller. Each part is rounded to 0.01 ₾ first, half away from zero.
/// </summary>
public static class LandedCost
{
    public const string WeightUnknown = "Weight not known: choose it";
    private const int OldRateDays = 2;
    /// <summary>From this part of the limit, a parcel free for own use says it may become taxed.</summary>
    private const decimal NearLimit = 0.9m;
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    /// <summary>Null: no dollar rate yet, so no landed price.</summary>
    /// <param name="rules">Null: import-rules.json.</param>
    /// <param name="forwarder">Null: the one of the settings.</param>
    public static LandedDto? Of(LandedOffer offer, LandedParcel parcel, ImportSettings settings, UsdRate? rate, DateOnly day, LandedUse use,
        ImportRules? rules = null, ForwarderInfo? forwarder = null)
    {
        if (rate is null)
            return null;
        rules ??= ImportCatalog.Rules;
        var fw = forwarder ?? ImportCatalog.Forwarder(settings.Forwarder) ?? ImportCatalog.Forwarder(ImportCatalog.DefaultForwarder)!;
        decimal Gel(decimal usd) => Money(usd * rate.GelPerUnit);
        var kindName = KindName(parcel.Kind);
        var parts = new List<LandedPartDto>();
        var notes = new List<string>();

        // 1. Item.
        var item = Gel(offer.PriceUsd);
        parts.Add(new(LandedPart.Item, $"Item, {Usd(offer.PriceUsd)} $", item, offer.PriceUsd, offer.Source is null ? PartFrom.You : PartFrom.Source, false,
            offer.Source is null ? "Your price, entered now" : $"From {offer.Source}"));

        // 3 before 2: the tax is on the item and the shipping.
        var (shipUsd, shipFrom, shipEstimate, shipWhy) = offer.ShippingUsd is { } said
            ? (said, offer.Source is null ? PartFrom.You : PartFrom.Source, false, offer.Source is null ? "Your choice" : $"From {offer.Source}")
            : (settings.UsShippingUsd, PartFrom.Setting, true, $"estimate: the shop did not say, your setting of {Usd(settings.UsShippingUsd)} $");

        // 2. US sales tax of the warehouse state.
        var state = settings.UsState ?? fw.State;
        var (taxPct, taxFrom, taxEstimate, taxWhy) = state is not null && ImportCatalog.TaxFreeStates.TryGetValue(state, out var stateName)
            ? (0m, PartFrom.Official, false, $"{stateName} has no sales tax ({(settings.UsState is null ? $"{fw.Name}'s warehouse" : "your choice")})")
            : state == ImportCatalog.OtherState
                ? (settings.SalesTaxPct, PartFrom.Setting, false, $"{Pct(settings.SalesTaxPct)}% of the warehouse state (your choice)")
                : (0m, PartFrom.Forwarder, true, $"estimate: {fw.Name}: {fw.StateSays}; 0% counted, choose the state in Import costs if you know it");
        var taxUsd = taxPct / 100 * (offer.PriceUsd + shipUsd);
        parts.Add(new(LandedPart.UsTax, "US sales tax", Gel(taxUsd), taxUsd, taxFrom, taxEstimate, taxWhy));
        parts.Add(new(LandedPart.UsShipping, "US shipping", Gel(shipUsd), shipUsd, shipFrom, shipEstimate, shipWhy));

        // 4. Freight by the weight the forwarder charges.
        var perKg = fw.UsdPerKg ?? settings.OtherUsdPerKg;
        if (parcel.Kg is not { } real || perKg is null)
        {
            var missing = parcel.Kg is null ? WeightUnknown : "Price per kg of your forwarder not known: choose it in Import costs";
            parts.Add(new(LandedPart.Freight, "Freight", 0, null, PartFrom.Forwarder, true, missing));
            return new(use, parts, null, false, missing, null, rate.GelPerUnit, rate.ValidFrom, RateDays(rate, day), null, parts.Count(p => p.Estimate),
                RateNotes(rate, day), missing, parcel.Kg, parcel.BoxCm, fw.Name);
        }
        var (charged, freightWhy) = Charged(parcel, real, fw, kindName, offer.Source);
        var freightUsd = perKg.Value * charged;
        parts.Add(new(LandedPart.Freight, $"Freight, {Kg(charged)} kg × {Usd(perKg.Value)} $", Gel(freightUsd), freightUsd,
            fw.UsdPerKg is null ? PartFrom.Setting : PartFrom.Forwarder, freightWhy.Estimate,
            string.Join(" · ", new[] { fw.UsdPerKg is null ? $"{fw.Name}, your price per kg" : $"{fw.Name}, tariff of {DayText(fw.AsOf)}" }.Concat(freightWhy.Texts))));

        if (settings.InsurancePct > 0)
            parts.Add(new(LandedPart.Insurance, $"Insurance {Pct(settings.InsurancePct)}%", Money(item * settings.InsurancePct / 100), null, PartFrom.Setting, false, "Your setting"));

        // 5. Customs value: what it cost up to the border.
        var customs = parts.Sum(p => p.Gel);

        // 6. Handling by the forwarder's table on the item.
        parts.Add(Handling(fw, item));

        // 7. Free as a parcel for own use?
        var why = new List<string>();
        if (use == LandedUse.Resell)
            why.Add($"Bought to resell: duty, VAT and fees are counted also below {Lari(rules.LimitGel)} (Tax Code Art. 9 and 199)");
        if (customs > rules.LimitGel)
            why.Add($"Above {Lari(rules.LimitGel)}: the whole value is taxed (Tax Code Art. 199)");
        if (real > rules.LimitKg)
            why.Add($"Over {Pct(rules.LimitKg)} kg (Tax Code Art. 199)");
        if (!ImportCatalog.InGroups(parcel.Kind))
            why.Add("Food and pet food are not in groups 28 to 97 of the nomenclature (Tax Code Art. 199)");
        var exempt = why.Count == 0;
        var exemptWhy = exempt ? $"For your own use, up to {Lari(rules.LimitGel)} and {Pct(rules.LimitKg)} kg: no duty (Tax Code Art. 199)" : string.Join(". ", why);

        // 8. Duty.
        var duty = ImportCatalog.Duty(parcel.Kind, rules);
        var dutyPct = duty?.DutyPct ?? rules.UncheckedDutyPct;
        var dutyGel = exempt ? 0 : Money(customs * dutyPct / 100);
        parts.Add(exempt
            ? new(LandedPart.Duty, "Import duty", 0, null, PartFrom.Official, false, $"Not paid: for your own use up to {Lari(rules.LimitGel)} and {Pct(rules.LimitKg)} kg (Tax Code Art. 199)")
            : new(LandedPart.Duty, $"Import duty {Pct(dutyPct)}%", dutyGel, null, PartFrom.Official, duty is null,
                duty is null ? $"estimate: rate of {kindName} not checked ({string.Join(", ", rules.DutyRates.SkipLast(1).Select(Pct))} or {Pct(rules.DutyRates[^1])}%)"
                    : $"HS {duty.Hs}: {Pct(duty.DutyPct)}% (Tax Code Art. 197)"));

        // 9. VAT, on the customs value and the duty. Parcels free of duty are free of VAT until 2028, by the day of the declaration: the latest arrival.
        var arrives = Arrival(day, offer, fw, exempt, rules);
        var vatDue = !exempt || arrives.To >= rules.VatExemptUntil;
        var vatAfter = exempt && vatDue;
        var vat = vatDue ? Money((customs + dutyGel) * rules.VatPct / 100) : 0;
        parts.Add(new(LandedPart.Vat, $"VAT {Pct(rules.VatPct)}%", vat, null, PartFrom.Official, vatAfter,
            !vatDue ? $"Not paid until {DayText(rules.VatExemptUntil)} {rules.VatExemptUntil.Year} (Tax Code, transitional paragraph 132)"
            : vatAfter ? $"estimate: the parcel exemption from VAT ends on {DayText(rules.VatExemptUntil)} {rules.VatExemptUntil.Year}"
            : "Tax Code Art. 164-1, 166"));
        if (vatAfter)
            notes.Add($"The parcel exemption from VAT ends on {DayText(rules.VatExemptUntil)} {rules.VatExemptUntil.Year}; what applies after is not settled.");

        // 10. State fee by band; 11. the forwarder's clearance.
        parts.Add(StateFee(rules, customs, exempt, use));
        parts.Add(exempt
            ? new(LandedPart.Clearance, "Clearance", 0, null, PartFrom.Forwarder, false, "Not needed: nothing to declare")
            : fw.ClearanceGel is { } clearance
                ? new(LandedPart.Clearance, "Clearance", clearance, null, PartFrom.Forwarder, false, fw.Name)
                : new(LandedPart.Clearance, "Clearance", ImportCatalog.UnknownClearanceGel, null, PartFrom.Forwarder, true,
                    $"estimate: {fw.Name} publishes no clearance fee; {Lari(ImportCatalog.UnknownClearanceGel)} of USA2Georgia counted"));

        // Food for own use has its own limit (C1), not counted: what it may not pay is an estimate.
        if (use == LandedUse.Own && ImportCatalog.HasFoodRule(parcel.Kind))
        {
            parts = [.. parts.Select(p => p.Part is LandedPart.Duty or LandedPart.Vat or LandedPart.StateFee or LandedPart.Clearance
                ? p with { Estimate = true, Why = $"estimate: food for own use has its own limit · {p.Why}" }
                : p)];
            notes.Add("Food for own use has its own limit (500 ₾ and 30 kg once a day, Tax Code Art. 199): not counted here.");
        }
        if (exempt && customs >= rules.LimitGel * NearLimit)
            notes.Add($"Close to {Lari(rules.LimitGel)}: a heavier parcel, other shipping or the rate of the day of the declaration may make it taxed.");

        // 12. Landed.
        var total = parts.Sum(p => p.Gel);

        notes.Add(use == LandedUse.Resell
            // Why it is taxed is said above the notes (exemptWhy): here only what own use would change.
            ? $"For your own use a parcel up to {Lari(rules.LimitGel)} and {Pct(rules.LimitKg)} kg pays none; VAT so until {DayText(rules.VatExemptUntil)} {rules.VatExemptUntil.Year}."
            : $"For your own use a parcel up to {Lari(rules.LimitGel)} and {Pct(rules.LimitKg)} kg pays no duty, and no VAT until {DayText(rules.VatExemptUntil)} {rules.VatExemptUntil.Year} (Tax Code Art. 199). Goods bought to resell pay them also below {Lari(rules.LimitGel)}.");
        notes.Add($"The {Lari(rules.LimitGel)} count the shipping too (cautious: the law says \"value\").");
        notes.AddRange(RateNotes(rate, day));
        notes.Add("Not counted: your bank or card converts at its own rate, usually above the National Bank's (and the forwarder may bill its freight at its own rate, unverified); courier inside Georgia; the 3 ₾ per kg fee on clothing and textiles, known only from news.");
        if (!exempt)
            notes.Add("Customs may add up parcels of the same shop on the same flight (forwarders say so).");
        if (!arrives.HolidaysCounted)
            notes.Add("Arrival: holidays not counted, the list of a year on the way is not known.");
        notes.Add("This is an estimate, not a customs decision.");

        return new(use, parts, customs, exempt, exemptWhy, total, rate.GelPerUnit, rate.ValidFrom, RateDays(rate, day), arrives, parts.Count(p => p.Estimate),
            notes, null, parcel.Kg, parcel.BoxCm, fw.Name);
    }

    /// <summary>The weight the forwarder charges: the greater of real and volume weight where it says so, at least its minimum, rounded up to its step.</summary>
    private static (decimal Kg, (bool Estimate, List<string> Texts) Why) Charged(LandedParcel parcel, decimal real, ForwarderInfo fw, string kindName, string? source)
    {
        var texts = new List<string>();
        var estimate = false;
        void Guess(string text)
        {
            estimate = true;
            texts.Add("estimate: " + text);
        }

        switch (parcel.From)
        {
            case WeightFrom.Kind: Guess($"weight of {kindName}, change it"); break;
            case WeightFrom.You: texts.Add("your weight"); break;
            default: texts.Add($"weight from {source ?? "the source"}"); break;
        }

        var byVolume = fw.ByVolume && fw.Divisor is not null && !ImportCatalog.NeverByVolume(fw, parcel.Kind);
        decimal? volume = byVolume && parcel.BoxCm is { Count: 3 } box ? box[0] * box[1] * box[2] / fw.Divisor!.Value : null;
        var charged = real;
        if (volume is { } v && v > real && (fw.VolumeAboveKg is null || v > fw.VolumeAboveKg))
        {
            charged = v;
            texts.Add($"volume weight {Kg(Math.Round(v, 2))} kg (L × W × H / {fw.Divisor})");
            if (!fw.DivisorPublished)
                Guess("divisor not published");
        }
        else if (byVolume && volume is null && fw.VolumeAboveKg is null && parcel.From != WeightFrom.Kind)
            Guess("size not known, counted by weight only");

        if (fw.MinKg is { } min && charged < min)
            charged = min;
        var step = fw.StepKg ?? 0.1m;
        var rounded = Math.Ceiling(charged / step) * step;
        if (rounded != charged && fw.StepKg is null)
            Guess("rounding to 0.1 kg not published");
        return (rounded, (estimate, texts));
    }

    private static LandedPartDto Handling(ForwarderInfo fw, decimal item)
    {
        if (fw.Handling is null)
            return new(LandedPart.Handling, "Handling", 0, null, PartFrom.Forwarder, true, $"estimate: {fw.Name} publishes no handling fee; none counted");
        var band = fw.Handling.First(b => b.UpToGel is null || item <= b.UpToGel);
        var gel = band.Gel ?? Money(item * band.Pct!.Value / 100);
        var name = band.Pct is { } pct ? $"Handling {Pct(pct)}%" : "Handling";
        return item == band.UpToGel
            ? new(LandedPart.Handling, name, gel, null, PartFrom.Forwarder, true, $"estimate: {fw.Name} does not say the band of exactly {Lari(item)}; the lower one counted")
            : new(LandedPart.Handling, name, gel, null, PartFrom.Forwarder, false, fw.Name);
    }

    private static LandedPartDto StateFee(ImportRules rules, decimal customs, bool exempt, LandedUse use)
    {
        if (exempt)
            return new(LandedPart.StateFee, "State fee", 0, null, PartFrom.Official, false, $"Not paid: up to {Lari(rules.LimitGel)}");
        if (customs <= rules.LimitGel)
            return new(LandedPart.StateFee, "State fee", rules.ResaleSmallFeeGel, null, PartFrom.Official, true,
                $"estimate: no fee found for a parcel up to {Lari(rules.LimitGel)} {(use == LandedUse.Resell ? "declared for resale" : "that must be declared")}");
        var band = rules.StateFees.Last(b => customs > b.AboveGel);
        return rules.StateFees.Any(b => b.AboveGel == customs)
            ? new(LandedPart.StateFee, "State fee", band.Gel, null, PartFrom.Official, true, $"estimate: the band of exactly {Lari(customs)} is not said; the lower one counted")
            : new(LandedPart.StateFee, "State fee", band.Gel, null, PartFrom.Official, false, "Government Resolution No 96, row 87");
    }

    /// <summary>
    /// When the parcel is in Tbilisi if bought today: the US leg (the source's day, else 7 days), the forwarder's days, and its clearance in working days when the
    /// parcel is not free. Working days are Monday to Friday without the Georgian public holidays of the file. Always an estimate.
    /// </summary>
    public static ArrivalDto Arrival(DateOnly day, LandedOffer offer, ForwarderInfo fw, bool exempt, ImportRules? rules = null)
    {
        rules ??= ImportCatalog.Rules;
        var holidays = rules.Holidays.SelectMany(h => h.Value).ToHashSet();
        DateOnly Leg(DateOnly start, int? fwDays, int? clearanceDays)
        {
            var at = fw.WorkingDays ? Working(start, fwDays ?? ImportCatalog.UnknownDays, holidays) : start.AddDays(fwDays ?? ImportCatalog.UnknownDays);
            return exempt ? at : Working(at, clearanceDays ?? ImportCatalog.UnknownClearanceDays, holidays);
        }
        var to = Leg(offer.DeliveryTo ?? day.AddDays(ImportCatalog.UsLegDays), fw.Days, fw.ClearanceDays);
        var from = Leg(offer.DeliveryFrom ?? offer.DeliveryTo ?? day.AddDays(ImportCatalog.UsLegDays), fw.DaysFrom ?? fw.Days, fw.ClearanceDaysFrom ?? fw.ClearanceDays);
        var counted = Enumerable.Range(day.Year, to.Year - day.Year + 1).All(rules.Holidays.ContainsKey);
        return new(from, to, counted);
    }

    private static DateOnly Working(DateOnly from, int days, HashSet<DateOnly> holidays)
    {
        var at = from;
        for (var left = days; left > 0;)
        {
            at = at.AddDays(1);
            if (at.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(at))
                left--;
        }
        return at;
    }

    private static int RateDays(UsdRate rate, DateOnly day) => day.DayNumber - rate.ValidFrom.DayNumber;

    private static List<string> RateNotes(UsdRate rate, DateOnly day)
    {
        var notes = new List<string>
        {
            $"Rate of the National Bank: {rate.GelPerUnit.ToString("0.0000", En)} ₾ per $, of {DayText(rate.ValidFrom)}; customs uses the rate of the day of the declaration.",
        };
        if (RateDays(rate, day) > OldRateDays)
            notes.Add($"Rate of {DayText(rate.ValidFrom)}, {RateDays(rate, day)} days old.");
        return notes;
    }

    private static string KindName(string kind) => ShopKinds.Find(kind)?.Name is { Length: > 0 } name ? char.ToLowerInvariant(name[0]) + name[1..] : kind;

    private static decimal Money(decimal gel) => Math.Round(gel, 2, MidpointRounding.AwayFromZero);
    private static string Usd(decimal usd) => usd.ToString("#,0.00", En);
    private static string Lari(decimal gel) => gel.ToString(gel == Math.Round(gel) ? "#,0" : "#,0.00", En) + " ₾";
    private static string Kg(decimal kg) => kg.ToString("0.0##", En);
    private static string Pct(decimal pct) => pct.ToString("0.##", En);
    private static string DayText(DateOnly? day) => day?.ToString("d MMM", En) ?? "unknown day";
}
