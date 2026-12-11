using System.Globalization;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>What the choices of the customer make of the stored niches (docs/PLAN_MARKET.md, sections 8.3 and 8.4).</summary>
internal static class NicheView
{
    /// <summary>In <see cref="Niche.Facts"/>: the brand as most goods write it.</summary>
    public const string Brand = "brand";
    public const string NoSales = "We see prices and stock, not sales.";
    private const int MostLinks = 6, InList = 3;
    /// <summary>A narrower niche takes the place of a wider one with a middle difference that is so much larger.</summary>
    private const decimal Narrower = 1.25m;

    public static List<NicheSign> Signs(Niche niche) => niche.Signs.Deserialize<List<NicheSign>>(JsonDefaults.Storage) ?? [];

    /// <summary>Met now with these choices. Season only when its month comes within the days of the customer.</summary>
    public static IEnumerable<NicheSignCode> Met(IEnumerable<NicheSign> signs, NicheChoices choices) =>
        signs.Where(s => s.From is null && (choices.Risk == NicheRisk.Careful ? s.MetCareful : s.Met) && !(s.Code == NicheSignCode.Season && s.Days > choices.Days)).Select(s => s.Code);

    /// <summary>The table of risks in section 8.3.</summary>
    public static bool Enough(IReadOnlyList<NicheSign> signs, NicheChoices choices)
    {
        var met = Met(signs, choices).ToList();
        var strong = met.Exists(NicheSigns.Strong.Contains);
        return choices.Risk switch
        {
            NicheRisk.Careful => strong && met.Count >= 2,
            NicheRisk.Normal => (strong && met.Count >= 2) || signs.Any(s => s is { Code: NicheSignCode.OtherShops, Met: true, Count: >= 5 }),
            _ => strong,
        };
    }

    /// <summary>What a message about a followed niche says. Null: nothing new.</summary>
    /// <param name="phone">For the phone: the age of the cheapest price is not known here, so the price is left out (docs/PLAN_0.13.md, section 7.1).</param>
    public static string? Change(NicheTold told, NicheSignCode[] met, decimal? cheapest, bool phone = false)
    {
        var lines = new List<string>();
        if (met.Except(told.Met).ToList() is { Count: > 0 } added)
            lines.Add("Now met: " + string.Join(", ", added.Select(Said)) + ".");
        if (told.Met.Except(met).ToList() is { Count: > 0 } lost)
            lines.Add("No longer met: " + string.Join(", ", lost.Select(Said)) + ".");
        if (cheapest < told.Cheapest)
            lines.Add(phone ? "One of its goods has a lower price than all since you follow it. Open it on your PC to see the price and when it was seen."
                : $"One of its goods costs {cheapest.Value.ToString("#,0.00", CultureInfo.InvariantCulture)} ₾ now, less than all since you follow it.");
        return lines.Count == 0 ? null : string.Join(' ', lines);
    }

    internal static string Said(NicheSignCode code) => code switch
    {
        NicheSignCode.OtherShops => "other shops ask more",
        NicheSignCode.FewSellers => "few sellers",
        NicheSignCode.SoldOut => "sold out in several shops",
        NicheSignCode.StockFalls => "pieces fewer",
        NicheSignCode.AdsGo => "ads gone quickly",
        NicheSignCode.UsedKeeps => "used ones keep their price",
        NicheSignCode.Season => "dearer later in the year",
        NicheSignCode.FromUsa => "cheaper to bring from the USA",
        _ => "the lowest price rises",
    };

    /// <summary>"Construction sets, LEGO, Technic", "Phones, Apple, iPhone 15, 128 GB, used".</summary>
    /// <param name="facts">Of the stored niche, with the brand. Null: the key alone.</param>
    public static string Name(NicheKey key, IReadOnlyDictionary<string, object>? facts) =>
        string.Join(", ", new[] { ShopKinds.Get(key.Kind).Name }
            .Concat(key.Brand is null ? [] : [facts?.GetValueOrDefault(Brand)?.ToString() ?? key.Brand])
            .Concat(key.Facts.OrderBy(f => Array.IndexOf(NicheKey.MainFacts(key.Kind), f.Key)).Select(f => ShopFacts.Text(f.Key, facts?.GetValueOrDefault(f.Key) ?? f.Value)))
            .Concat(key.Condition == ShopCondition.Used ? ["used"] : []));

    /// <summary>Sellers that we do not read, with their search: the customer looks there. The largest first.</summary>
    public static List<NicheLinkDto> Links(NicheKey key, IReadOnlyDictionary<string, object> facts)
    {
        var kind = ShopKinds.Get(key.Kind);
        var near = ShopKinds.WithDescendants(kind.Code).ToHashSet();
        for (var parent = ShopKinds.Find(kind.Parent); parent is not null; parent = ShopKinds.Find(parent.Parent))
            near.Add(parent.Code);
        var said = facts.Where(f => f.Key == Brand || key.Facts.ContainsKey(f.Key)).Select(f => ShopFacts.Plain(f.Value)).ToList();
        var words = said.Count > 0 ? string.Join(' ', said) : kind.Words?.FirstOrDefault(w => w.Any(c => c is >= 'ა' and <= 'ჰ')) ?? kind.Name;
        return [.. ShopCensus.Sites.Where(s => s.Verdict != CensusVerdict.CanBeRead && Array.Exists(s.Sells, x => x == ShopCensus.Everything || near.Contains(x)))
            .OrderByDescending(s => s.Goods ?? 0).ThenBy(s => s.Host, StringComparer.Ordinal).Take(MostLinks)
            .Select(s => new NicheLinkDto(s.Host, s.Verdict switch { CensusVerdict.Forbidden => "forbidden", CensusVerdict.Refused => "refused", _ => s.Reason },
                s.Search?.Replace("{q}", Uri.EscapeDataString(words)) ?? $"https://{s.Host}/"))];
    }

    /// <param name="all">Whether all ideas are wanted, or the first three of a list.</param>
    public static NicheDto Dto(Niche niche, NicheMark? mark, NicheChoices choices, bool all)
    {
        var key = NicheKey.Parse(niche.Key)!;
        var ideas = niche.Ideas.ValueKind == JsonValueKind.Array ? niche.Ideas.Deserialize<List<NicheIdea>>(JsonDefaults.Storage)! : [];
        var within = ideas.FindAll(i => i.Price <= choices.Money);
        var three = within.Take(3).ToList();
        var begin = three.Count == 0 ? null : three.Sum(i => i.Price) <= choices.Money ? three : three.Take(1).ToList();
        return new(niche.Key, Name(key, niche.Facts), niche.KindCode, key.Condition, niche.Facts.GetValueOrDefault(Brand)?.ToString(),
            niche.Facts.Where(f => f.Key != Brand).ToDictionary(f => f.Key, f => ShopFacts.Plain(f.Value)), niche.Goods, niche.Sellers, Signs(niche),
            niche.Against.ValueKind == JsonValueKind.Array ? niche.Against.Deserialize<List<NicheDoubt>>(JsonDefaults.Storage)! : [],
            begin?.Sum(i => i.Price), begin?.Count ?? 0, within.FirstOrDefault()?.LeftOver, within.FirstOrDefault()?.LeavesNothing,
            niche.MostToPayGel, niche.LowestGel, niche.LowestProductId, all ? ideas : [.. within.Take(InList)], Links(key, niche.Facts),
            mark?.Followed == true, mark?.Hidden == true, niche.EarlyUntil, niche.FirstShownOn, niche.CalculatedOn);
    }

    /// <summary>
    /// A narrower niche takes the place of a wider one only with a middle difference that is at least 25% larger, or with a sign more. Otherwise the wider
    /// one is shown, once.
    /// </summary>
    public static List<NicheDto> Narrow(List<NicheDto> shown, NicheChoices choices)
    {
        var keys = shown.ToDictionary(n => n.Key, n => NicheKey.Parse(n.Key)!);
        var dropped = new HashSet<string>();
        foreach (var narrow in shown)
            foreach (var wide in shown.Where(w => keys[narrow.Key].IsBelow(keys[w.Key])))
                dropped.Add(Better(narrow, wide, choices) ? wide.Key : narrow.Key);
        return shown.FindAll(n => !dropped.Contains(n.Key));
    }

    private static bool Better(NicheDto narrow, NicheDto wide, NicheChoices choices)
    {
        static decimal Middle(NicheDto n) => n.Signs.FirstOrDefault(s => s.Code == NicheSignCode.OtherShops)?.Amount ?? 0;
        return (Middle(narrow) > 0 && Middle(narrow) >= Narrower * Middle(wide)) || Met(narrow.Signs, choices).Count() > Met(wide.Signs, choices).Count();
    }
}

internal sealed class NicheService(AppDbContext db, AlertDispatcher dispatcher, TimeProvider clock) : INicheService
{
    private DateOnly Today => TbilisiTime.Today(clock);

    public Task<int> CalculateAsync(CancellationToken ct) => new NicheFinder(db, dispatcher, clock).CalculateAsync(ct);

    public async Task<NichesDto> GetAsync(NicheChoices? choices, bool hidden, CancellationToken ct)
    {
        choices ??= (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.Niches;
        var kinds = choices.Kinds.SelectMany(ShopKinds.WithDescendants).ToHashSet();
        var marks = await db.NicheMarks.AsNoTracking().ToDictionaryAsync(m => m.Key, ct);
        // Stored before a data file changed, a key may not read back until the next calculation. Then it is left out.
        var niches = (await db.Niches.AsNoTracking().OrderBy(n => n.Key).ToListAsync(ct)).FindAll(n => NicheKey.Parse(n.Key) is not null &&
            (kinds.Count == 0 || kinds.Contains(n.KindCode)) && (choices.Large || ShopKinds.Get(n.KindCode).Large != true)
            && (choices.Condition is null || NicheKey.Parse(n.Key)?.Condition == choices.Condition));
        var hiddenCount = niches.Count(n => marks.GetValueOrDefault(n.Key)?.Hidden == true);

        var shown = niches.Where(n => (marks.GetValueOrDefault(n.Key)?.Hidden == true) == hidden).ToList();
        var (begin, watch, early, above) = Split(shown, marks, choices);
        int More(NicheRisk risk) => choices.Risk < risk && Split(shown, marks, choices with { Risk = risk }) is var (b, w, _, _) ? b.Count + w.Count - begin.Count - watch.Count : 0;
        var step = above.Count == 0 ? (decimal?)null : ResellService.Steps.Append(above.Min()).First(s => s >= above.Min());
        return new(begin, watch, early, early.Min(n => n.EarlyUntil), new(More(NicheRisk.Normal), More(NicheRisk.Open), step, step is null ? 0 : Split(shown, marks, choices with { Money = step.Value }).Begin.Count - begin.Count), hiddenCount,
            await db.Niches.MaxAsync(n => (DateOnly?)n.CalculatedOn, ct), choices);
    }

    /// <summary>The three groups of section 8.3, each in its order, and the cheapest first idea of each niche that the money does not reach.</summary>
    private (List<NicheDto> Begin, List<NicheDto> Watch, List<NicheDto> Early, List<decimal> Above) Split(List<Niche> niches, Dictionary<string, NicheMark> marks, NicheChoices choices)
    {
        var (begin, watch, early, above) = (new List<NicheDto>(), new List<NicheDto>(), new List<NicheDto>(), new List<decimal>());
        foreach (var niche in niches)
        {
            var dto = NicheView.Dto(niche, marks.GetValueOrDefault(niche.Key), choices, all: false);
            if (!NicheView.Enough(dto.Signs, choices))
            {
                if (niche.EarlyUntil > Today)
                    early.Add(dto);
            }
            else if (niche.State == NicheState.Watch)
                watch.Add(dto);
            else if (dto.Begin is not null)
                begin.Add(dto);
            else if (niche.BeginGel is { } least)
                above.Add(least); // there is something to buy, but not with this money
        }
        int Met(NicheDto n) => NicheView.Met(n.Signs, choices).Count();
        return ([.. NicheView.Narrow(begin, choices).OrderByDescending(Met).ThenByDescending(n => n.LeftOver).ThenBy(n => n.Key, StringComparer.Ordinal)],
            [.. NicheView.Narrow(watch, choices).OrderByDescending(Met).ThenByDescending(n => n.Goods).ThenBy(n => n.Key, StringComparer.Ordinal)],
            [.. NicheView.Narrow(early, choices).OrderBy(n => n.EarlyUntil).ThenByDescending(n => n.Goods).ThenBy(n => n.Key, StringComparer.Ordinal)], above);
    }

    public async Task<NicheDto?> GetOneAsync(string key, CancellationToken ct) =>
        await db.Niches.AsNoTracking().SingleOrDefaultAsync(n => n.Key == key, ct) is { } niche && NicheKey.Parse(key) is not null
            ? NicheView.Dto(niche, await db.NicheMarks.AsNoTracking().SingleOrDefaultAsync(m => m.Key == key, ct), (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.Niches, all: true)
            : null;

    public async Task<NicheChoices> SaveChoicesAsync(NicheChoices choices, CancellationToken ct)
    {
        var row = await db.Settings.SingleAsync(ct);
        row.Shops = row.Shops with { Niches = choices with { Kinds = [.. choices.Kinds.Distinct()] } };
        await db.SaveChangesAsync(ct);
        return row.Shops.Niches;
    }

    public async Task<bool> MarkAsync(string key, NicheAction action, CancellationToken ct)
    {
        if (!await db.Niches.AnyAsync(n => n.Key == key, ct) && !await db.NicheMarks.AnyAsync(m => m.Key == key, ct))
            return false;
        var mark = await db.NicheMarks.SingleOrDefaultAsync(m => m.Key == key, ct);
        if (mark is null)
            db.NicheMarks.Add(mark = new() { Key = key, Told = JsonSerializer.SerializeToElement<object?>(null) });
        switch (action)
        {
            case NicheAction.Follow:
                // The next calculation remembers what is true then, and tells only what changes after it.
                (mark.Followed, mark.Told) = (true, JsonSerializer.SerializeToElement<object?>(null));
                break;
            case NicheAction.Unfollow:
                mark.Followed = false;
                break;
            case NicheAction.Hide:
                mark.Hidden = true;
                break;
            case NicheAction.Show:
                mark.Hidden = false;
                break;
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}
