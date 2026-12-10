using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Abroad;

/// <param name="Home">Georgia: the market whose prices are kept as history and judged.</param>
/// <param name="Forwarders">Goods of it reach Tbilisi through a forwarder (docs/PLAN_0.11.md, section 5).</param>
public sealed record MarketInfo(string Code, string Name, string Currency, bool Home, bool Forwarders);

public sealed record KeyField(string Name, string Label);

public sealed record SourceLink(string Label, string Url);

/// <summary>Official API, free key for a company e-mail; or official API that needs an approval of the source first.</summary>
public enum AbroadAccess { FreeKeyCompanyEmail, Approval }

/// <summary>A source of another market, from abroad-sources.json (docs/PLAN_0.11.md, section 4.5).</summary>
/// <param name="BaseUrl">The host of its API. Its robots.txt is read there, and never with the key.</param>
/// <param name="NeedsApproval">Nothing is sent before the owner said that the source approved him (setting Approvals).</param>
/// <param name="Quota">The source's own limit, in words.</param>
/// <param name="DailyLimit">Our default of calls a day, one of <see cref="Limits"/>.</param>
/// <param name="ReadEveryHours">How often one search is read.</param>
/// <param name="ShownHours">How long an offer may be shown after it was read; <see cref="KeptHours"/>: when it is deleted.</param>
/// <param name="Says">The access type in words, for the card.</param>
/// <param name="PairsByCodes">Its offers point to a Georgian product only by codes that a shop prints, and are never proposed: its copy is for display only (docs/PLAN_0.11.md, sections 6.3 and 7.1).</param>
/// <param name="KeepsOrder">Its offers are shown in its own order, never sorted by us (section 7.3).</param>
public sealed record AbroadSourceInfo(
    string Code, string Market, string Name, string BaseUrl, AbroadAccess Access, bool NeedsApproval, IReadOnlyList<KeyField> KeyFields,
    string Quota, int QuotaPerDay, int DailyLimit, IReadOnlyList<int> Limits, decimal PauseSeconds, int ReadEveryHours, int ShownHours, int KeptHours,
    string TermsUrl, IReadOnlyList<SourceLink> Links, IReadOnlyList<string> HowTo, string Says, bool PairsByCodes = false, bool KeepsOrder = false);

/// <summary>The markets and their sources. Georgia's sources are the rows of <c>sources</c> with market GE; they are not in these files.</summary>
public static class AbroadCatalog
{
    private sealed record MarketsFile(List<MarketInfo> Markets);
    private sealed record SourcesFile(List<AbroadSourceInfo> Sources);

    public static IReadOnlyList<MarketInfo> Markets { get; } = Read<MarketsFile>("markets.json").Markets;
    public static IReadOnlyList<AbroadSourceInfo> Sources { get; } = Read<SourcesFile>("abroad-sources.json").Sources;

    /// <summary>
    /// Read whatever the market switches say: the dollar rate is needed for every landed price, and the facts are no market (docs/PLAN_0.11.md, section 4.2).
    /// Each keeps its own switch.
    /// </summary>
    public static readonly string[] NoMarket = [SourceCodes.Nbg, SourceCodes.Geostat, SourceCodes.Nhtsa];

    public static AbroadSourceInfo? Find(string code) => Sources.FirstOrDefault(s => s.Code == code);

    public static MarketInfo? Market(string code) => Markets.FirstOrDefault(m => m.Code == code);

    /// <summary>The market switches allow this source to be read. Its own switch, stop and rules are asked elsewhere.</summary>
    public static bool MarketOn(Source source, AppSettings settings) => NoMarket.Contains(source.Code) || settings.Markets.Contains(source.Market);

    /// <summary>Only sources whose market is on, and those of no market. A source of a market that is off is treated like one that is off (section 4.2).</summary>
    public static IQueryable<Source> InMarketsOn(this IQueryable<Source> sources, AppSettings settings)
    {
        var markets = settings.Markets.ToArray();
        var free = NoMarket;
        return sources.Where(s => free.Contains(s.Code) || markets.Contains(s.Market));
    }

    /// <summary>
    /// What the app knows of the owner's key of a source abroad, and what stands in the way of using it, with or without a key: the rules and the approval
    /// come before the key (docs/PLAN_0.11.md, section 4.1). Never the key.
    /// </summary>
    /// <param name="set">The secrets file has a key for it.</param>
    public static Dtos.KeyStateDto KeyState(Source source, AppSettings settings, bool set) => new(set, source.KeyWorkedAt, source.KeyError,
        !MarketOn(source, settings) ? Dtos.KeyWait.MarketOff
        : source.RulesAnswer != RulesAnswer.Read ? Dtos.KeyWait.Rules
        : !Approved(source.Code, settings) ? Dtos.KeyWait.Approval
        : source.WaitsForRobots ? Dtos.KeyWait.Robots
        : source.BlockedAt is not null && source.Trouble != SiteTrouble.KeyRefused ? Dtos.KeyWait.Stopped
        : null);

    /// <summary>The owner said that the source approved him, where it needs that.</summary>
    public static bool Approved(string code, AppSettings settings) =>
        Find(code) is not { NeedsApproval: true } || settings.Approvals.GetValueOrDefault(code) is { State: ApprovalState.Approved, On: not null };

    private sealed record VersionNote(List<string> Kinds, string Text);
    private sealed record VersionsFile(List<VersionNote> Notes);

    private static readonly IReadOnlyList<VersionNote> VersionNotes = Read<VersionsFile>("us-versions.json").Notes;

    /// <summary>
    /// How US versions of this kind can differ (us-versions.json, docs/PLAN_0.11.md, section 7.4): the notes of the kind and of every group above it. General
    /// notes, said as such, not about one item.
    /// </summary>
    public static IReadOnlyList<string> UsVersionNotes(string? kindCode)
    {
        var codes = new List<string>();
        for (var kind = Shops.ShopKinds.Find(kindCode); kind is not null; kind = Shops.ShopKinds.Find(kind.Parent))
            codes.Add(kind.Code);
        return [.. VersionNotes.Where(n => n.Kinds.Exists(codes.Contains)).Select(n => n.Text)];
    }

    private static T Read<T>(string name)
    {
        using var file = typeof(AbroadCatalog).Assembly.GetManifestResourceStream("GeDeals.Core.Abroad." + name)
            ?? throw new InvalidOperationException($"{name} is not in the assembly.");
        return JsonSerializer.Deserialize<T>(file, JsonDefaults.Storage) ?? throw new InvalidOperationException($"{name} is empty.");
    }
}
