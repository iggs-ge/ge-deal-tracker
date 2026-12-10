using System.Globalization;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>The landed price in lari of a US price, and the rules it is counted by (docs/PLAN_0.11.md, section 5.4). Nothing here reads a site or writes a row.</summary>
internal static class ImportEndpoints
{
    private const decimal HighestPrice = 1_000_000;
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public static void MapImport(this RouteGroupBuilder api)
    {
        api.MapGet("/import/rules", RulesAsync);
        api.MapPost("/import/landed", LandedAsync);
    }

    /// <summary>"Cost of a US price": what the owner saw in a US shop, for both uses (section 5.1). No source and no key; nothing is read or stored.</summary>
    private static async Task<IResult> LandedAsync(ImportCostInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(input.PriceUsd > 0 && input.PriceUsd <= HighestPrice, "priceUsd", $"Enter the price in dollars, above 0 and up to {HighestPrice:#,0}.");
        check.Check(input.ShippingUsd is null || ImportCatalog.ShippingUsd.Contains(input.ShippingUsd.Value), "shippingUsd", "Choose the US shipping from the list.");
        check.Check(ShopKinds.Find(input.Kind) is not null, "kind", "Choose a kind from the list.");
        check.Check(input.WeightKg is null || ImportCatalog.KgList.Contains(input.WeightKg.Value), "weightKg", "Choose the weight from the list.");
        check.Check(ImportCatalog.IsBox(input.BoxCm), "boxCm", "Choose the box from the list.");
        check.Check(input.BoxCm is null || input.WeightKg is not null, "boxCm", "Choose the weight with the box.");
        if (check.Failed)
            return check.Problem();

        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.Import;
        var day = TbilisiTime.Today(clock);
        if (await AbroadShown.RateAsync(db, day, ct) is not { } rate)
            return Validation.Conflict("noRate", "No dollar rate yet: the National Bank's rate is read every 6 hours.");
        var offer = new LandedOffer(input.PriceUsd, input.ShippingUsd);
        var parcel = LandedParcel.For(input.Kind, settings, input.WeightKg, input.BoxCm);
        return Results.Ok(new ImportCostDto(
            LandedCost.Of(offer, parcel, settings, rate, day, LandedUse.Resell)!, LandedCost.Of(offer, parcel, settings, rate, day, LandedUse.Own)!, settings.TaxesFor));
    }

    /// <summary>"How we count": the rules with their sources and days, the forwarders, the weights, and every list of Import costs.</summary>
    private static async Task<ImportRulesDto> RulesAsync(AppDbContext db, CancellationToken ct)
    {
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.Import;
        var rules = ImportCatalog.Rules;
        var weighed = ImportCatalog.Weights.Select(w => w.Kind).Union(settings.Weights.Keys).Where(k => ShopKinds.Find(k) is not null);
        return new ImportRulesDto(
            rules.Read, rules.LimitGel, rules.LimitKg, rules.VatPct, rules.VatExemptUntil, rules.UncheckedDutyPct,
            [.. rules.Rules.Select(r => new ImportRuleDto(r.Code, r.Topic, r.Says, r.Source, r.Url, r.Official, r.Checked))],
            [.. ImportCatalog.Forwarders.Select(Forwarder)],
            [.. weighed.Select(k => (Kind: k, Guess: ImportCatalog.Weights.FirstOrDefault(w => w.Kind == k)))
                .Select(x => new KindWeightDto(x.Kind, ShopKinds.Get(x.Kind).Name, x.Guess is null ? null : new ParcelSize(x.Guess.Kg, x.Guess.Box),
                    settings.Weights.GetValueOrDefault(x.Kind), x.Guess?.Note))
                .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)],
            [.. rules.Duties.SelectMany(d => d.Kinds.Select(k => new KindDutyDto(k, ShopKinds.Get(k).Name, d.Hs, d.DutyPct, true)))],
            ImportCatalog.KgList, ImportCatalog.Boxes, ImportCatalog.ShippingUsd, ImportCatalog.InsurancePct, ImportCatalog.PerKg, ImportCatalog.SalesTaxPct,
            [.. rules.Holidays.Keys.Order()],
            [
                "Your bank or card converts at its own rate, usually above the National Bank's; the forwarder may bill its freight at its own rate (unverified).",
                "Courier inside Georgia: your choice.",
                "The 3 ₾ per kg fee on clothing and textiles of 25 Nov 2026: known only from news, and not for orders through foreign online platforms.",
                "Selling costs, such as the 1% turnover tax of a small business: set them in Costs.",
            ]);
    }

    private static ForwarderDto Forwarder(ForwarderInfo f)
    {
        var taxFree = f.State is not null && ImportCatalog.TaxFreeStates.ContainsKey(f.State);
        var weighs = !f.ByVolume || f.Divisor is null ? "By real weight"
            : $"The greater of real and volume weight (L × W × H / {f.Divisor}{(f.DivisorPublished ? "" : ", divisor not published")})"
              + (f.VolumeAboveKg is { } above ? $", volume only above {above:0.##} kg" : "")
              + (f.NeverByVolume.Count > 0 ? ", never by volume for clothing and shoes" : "");
        if (f.MinKg is { } min)
            weighs += $"; at least {min.ToString("0.0##", En)} kg";
        weighs += f.StepKg is { } step ? $"; rounded up to {step.ToString("0.0##", En)} kg" : "; rounding not published (0.1 kg counted)";
        var handling = f.Handling is null ? "handling not published"
            : "handling " + string.Join(", ", f.Handling.Select(b => (b.Gel is { } gel ? $"{gel:0.##} ₾" : $"{b.Pct:0.##}%") + (b.UpToGel is { } up ? $" up to {up:#,0} ₾" : " above")));
        var clearance = f.ClearanceGel is { } c ? $"clearance {c:0.##} ₾" : "clearance not published";
        var days = f.Days is null ? "not published" : $"{(f.DaysFrom is { } from ? $"{from} to " : "")}{f.Days} {(f.WorkingDays ? "working days" : "days")}";
        return new(f.Code, f.Name, f.StateSays, taxFree, f.UsdPerKg, weighs, $"{handling}; {clearance}", days, f.AsOf, f.Source, f.Url);
    }
}
