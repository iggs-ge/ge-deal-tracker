using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Shops;

namespace GeDeals.Core.Abroad;

/// <summary>A band of a fee: up to <see cref="UpToGel"/> (null: no top) a fixed sum or a part of the value.</summary>
public sealed record FeeBand(decimal? UpToGel, decimal? Gel = null, decimal? Pct = null);

public sealed record StateFeeBand(decimal AboveGel, decimal Gel);

/// <param name="Kinds">The kinds and what is below them.</param>
/// <param name="Rule">The research line it comes from (C9, C11).</param>
public sealed record KindDuty(IReadOnlyList<string> Kinds, string Hs, decimal DutyPct, string Rule);

/// <summary>One rule with its source, for "How we count".</summary>
public sealed record ImportRule(string Code, string Topic, string Says, string Source, string? Url, bool Official, DateOnly Checked);

/// <summary>The Georgian rules of import-rules.json (docs/PLAN_0.11.md, section 5.2).</summary>
/// <param name="LimitGel">Up to it, inclusive, a parcel for own use is free.</param>
/// <param name="VatExemptUntil">From this day the parcel exemption from VAT is gone.</param>
/// <param name="UncheckedDutyPct">The highest rate, for a kind whose heading was not checked.</param>
/// <param name="ResaleSmallFeeGel">Counted for a parcel up to the limit declared for resale: no fee was found for it.</param>
/// <param name="OutsideGroups">Kinds (and what is below them) outside groups 28 to 97: never free.</param>
/// <param name="HolidayNames">The name of a holiday by its "MM-dd" (Labour Code Art. 30); <paramref name="HolidayOther"/> for one that moves (Easter).</param>
/// <param name="FoodRule">Kinds (and what is below them) of food with its own limit for own use, not counted; <see cref="NotFoodRule"/> are below them but not in it.</param>
public sealed record ImportRules(
    DateOnly Read, decimal LimitGel, decimal LimitKg, decimal VatPct, DateOnly VatExemptUntil, decimal UncheckedDutyPct, IReadOnlyList<decimal> DutyRates,
    IReadOnlyList<StateFeeBand> StateFees, decimal ResaleSmallFeeGel, IReadOnlyList<string> OutsideGroups,
    IReadOnlyList<string> FoodRule, IReadOnlyList<string> NotFoodRule, IReadOnlyList<KindDuty> Duties,
    IReadOnlyDictionary<int, IReadOnlyList<DateOnly>> Holidays, IReadOnlyList<ImportRule> Rules,
    IReadOnlyDictionary<string, string>? HolidayNames = null, string? HolidayOther = null);

/// <summary>A forwarder as its own pages said (forwarders.json). Null: not published.</summary>
/// <param name="State">Two letters of the US state of its warehouse. Null: not given.</param>
/// <param name="StepKg">The weight is rounded up to this, published. Null: 0.1 kg is counted as an estimate.</param>
/// <param name="ByVolume">Charges the greater of real and volume weight.</param>
/// <param name="VolumeAboveKg">Volume weight only when it is above this.</param>
/// <param name="NeverByVolume">Kinds (and what is below them) never charged by volume.</param>
/// <param name="Days">Days to Tbilisi at most; <see cref="DaysFrom"/> at least; working days or calendar days.</param>
/// <param name="ClearanceDays">Working days of its clearance at most, when a parcel is not free.</param>
public sealed record ForwarderInfo(
    string Code, string Name, string? Rule, string? State, string StateSays, decimal? UsdPerKg, decimal? MinKg, decimal? StepKg,
    bool ByVolume, int? Divisor, bool DivisorPublished, decimal? VolumeAboveKg, IReadOnlyList<string> NeverByVolume,
    IReadOnlyList<FeeBand>? Handling, decimal? ClearanceGel, int? Days, int? DaysFrom, bool WorkingDays, int? ClearanceDays, int? ClearanceDaysFrom,
    DateOnly? AsOf, string Source, string? Url);

/// <summary>Our guess of the parcel of a kind.</summary>
public sealed record KindParcel(string Kind, decimal Kg, IReadOnlyList<int> Box, string? Note = null);

/// <summary>The three data files of the landed cost, and the lists the owner chooses from (docs/PLAN_0.11.md, sections 5.1 and 5.2).</summary>
public static class ImportCatalog
{
    public const string DefaultForwarder = "usa2georgia", OtherForwarder = "other";
    public const string OtherState = "other";

    private sealed record ForwardersFile(List<ForwarderInfo> Forwarders, decimal UnknownClearanceGel, int UnknownDays, int UnknownClearanceDays, int UsLegDays);
    private sealed record WeightsFile(DateOnly Read, List<KindParcel> Weights, List<decimal> KgList, List<List<int>> Boxes);

    public static ImportRules Rules { get; } = Read<ImportRules>("import-rules.json");
    private static readonly ForwardersFile Forwarding = Read<ForwardersFile>("forwarders.json");
    private static readonly WeightsFile Parcels = Read<WeightsFile>("parcel-weights.json");

    public static IReadOnlyList<ForwarderInfo> Forwarders => Forwarding.Forwarders;
    /// <summary>Counted, as estimates, for a forwarder that publishes nothing of it.</summary>
    public static decimal UnknownClearanceGel => Forwarding.UnknownClearanceGel;
    public static int UnknownDays => Forwarding.UnknownDays;
    public static int UnknownClearanceDays => Forwarding.UnknownClearanceDays;
    /// <summary>From the US shop to the forwarder, when the source does not say.</summary>
    public static int UsLegDays => Forwarding.UsLegDays;

    public static DateOnly WeightsRead => Parcels.Read;
    public static IReadOnlyList<KindParcel> Weights => Parcels.Weights;
    public static IReadOnlyList<decimal> KgList => Parcels.KgList;
    public static IReadOnlyList<IReadOnlyList<int>> Boxes => Parcels.Boxes;

    /// <summary>US shipping to the forwarder, when the shop does not say.</summary>
    public static IReadOnlyList<decimal> ShippingUsd { get; } = [0, 4, 7, 10, 15];
    public static IReadOnlyList<decimal> InsurancePct { get; } = [0, 1, 2, 3];
    /// <summary>USD per kg of a forwarder of the owner's own: 7.00 to 12.00 in steps of 0.05.</summary>
    public static IReadOnlyList<decimal> PerKg { get; } = [.. Enumerable.Range(0, 101).Select(i => 7m + i * 0.05m)];
    /// <summary>Sales tax of another state: 0 to 10% in steps of 0.25.</summary>
    public static IReadOnlyList<decimal> SalesTaxPct { get; } = [.. Enumerable.Range(0, 41).Select(i => i * 0.25m)];

    /// <summary>States of a warehouse without a general sales tax (U1).</summary>
    public static IReadOnlyDictionary<string, string> TaxFreeStates { get; } = new Dictionary<string, string> { ["DE"] = "Delaware", ["OR"] = "Oregon" };

    public static ForwarderInfo? Forwarder(string? code) => Forwarders.FirstOrDefault(f => f.Code == code);

    public static bool IsBox(IReadOnlyList<int>? box) => box is null || Boxes.Any(b => b.SequenceEqual(box));

    /// <summary>The kind and those above it, nearest first.</summary>
    public static IEnumerable<string> Up(string kind)
    {
        for (var at = ShopKinds.Find(kind); at is not null; at = ShopKinds.Find(at.Parent))
            yield return at.Code;
    }

    /// <summary>Our guess of the parcel of a kind, from it or the nearest kind above it. Null: not known.</summary>
    public static KindParcel? Parcel(string kind) => Up(kind).Select(k => Weights.FirstOrDefault(w => w.Kind == k)).FirstOrDefault(w => w is not null);

    /// <summary>The checked duty of a kind, from it or the nearest kind above it. Null: not checked.</summary>
    public static KindDuty? Duty(string kind, ImportRules? rules = null) =>
        Up(kind).Select(k => (rules ?? Rules).Duties.FirstOrDefault(d => d.Kinds.Contains(k))).FirstOrDefault(d => d is not null);

    /// <summary>In groups 28 to 97: may be free of duty for own use.</summary>
    public static bool InGroups(string kind) => !Up(kind).Any(k => Rules.OutsideGroups.Contains(k));

    /// <summary>Food of groups 02 to 21: for own use it has its own limit (C1), which is not counted.</summary>
    public static bool HasFoodRule(string kind) => Up(kind).Any(Rules.FoodRule.Contains) && !Up(kind).Any(Rules.NotFoodRule.Contains);

    public static bool NeverByVolume(ForwarderInfo forwarder, string kind) => Up(kind).Any(forwarder.NeverByVolume.Contains);

    private static T Read<T>(string name)
    {
        using var file = typeof(ImportCatalog).Assembly.GetManifestResourceStream("GeDeals.Core.Abroad." + name)
            ?? throw new InvalidOperationException($"{name} is not in the assembly.");
        return JsonSerializer.Deserialize<T>(file, JsonDefaults.Storage) ?? throw new InvalidOperationException($"{name} is empty.");
    }
}
