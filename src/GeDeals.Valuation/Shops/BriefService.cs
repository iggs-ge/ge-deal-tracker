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

/// <summary>
/// The money brief (docs/PLAN_0.9.md, section 8): one short answer of what changed that can make or lose money. It puts together what New chances, Hold or
/// sell, Niches, My list, Sites and Geostat say, with their words, and adds no judgement of its own. Built once a day and period, stored, and shown the same
/// all day. The stored one is also the memory of the next brief: which niches stood where, and which chances it named.
/// </summary>
internal sealed class BriefService(AppDbContext db, AlertDispatcher dispatcher, IShopReader reader, TimeProvider clock) : IBriefService
{
    public const string Code = "brief";
    public const int KeepDays = 60, MostChances = 5, MostHoldings = 10, MostNiches = 5, MostList = 5, MostStopped = 3, WeekDays = 7;
    /// <summary>Our own usual price judges after so many days (as ShopViewService).</summary>
    private const int DaysToJudge = 14;

    /// <summary>What is stored: the brief, and what the next one compares with.</summary>
    /// <param name="Niches">Each niche by its key, also those in none of the three groups.</param>
    /// <param name="Chances">Items of all new chances of this brief, also those that were not shown.</param>
    /// <param name="Pending">Days of niche signs that were still ahead.</param>
    /// <param name="LookedAllOn">The day of the first full look at pricechek.ge that was still ahead.</param>
    internal sealed record Stored(BriefDto Brief, Dictionary<string, NicheMemo> Niches, long[] Chances, List<PendingSign> Pending, DateOnly? LookedAllOn);

    /// <param name="Group">Null: in none of Begin, Watch and Early.</param>
    internal sealed record NicheMemo(string Name, NicheState? Group, NicheSignCode[] Met);

    internal sealed record PendingSign(NicheSignCode Code, DateOnly Day, int Niches);

    private DateOnly Today => TbilisiTime.Today(clock);

    public async Task<BriefDto> GetAsync(BriefPeriod period, CancellationToken ct)
    {
        var today = Today;
        if (await db.Briefs.AsNoTracking().SingleOrDefaultAsync(b => b.Day == today && b.Period == period, ct) is { } stored)
            return Read(stored).Brief;
        var made = await MakeAsync(period, today, ct);
        // Before 08:00 the brief of the day is not made yet: the prices of the night and the niches of the morning still come. Shown, not stored.
        if (clock.GetUtcNow().ToOffset(TbilisiTime.Offset).Hour < IBriefService.MorningHour)
            return made.Brief;
        db.Briefs.Add(new Brief { Day = today, Period = period, MadeAt = made.Brief.MadeAt, Content = JsonSerializer.SerializeToElement(made, JsonDefaults.Storage) });
        try
        {
            await db.SaveChangesAsync(ct);
            return made.Brief;
        }
        catch (DbUpdateException)
        {
            // Another request stored one at the same moment: that one is the brief of the day.
            db.ChangeTracker.Clear();
            return Read(await db.Briefs.AsNoTracking().SingleAsync(b => b.Day == today && b.Period == period, ct)).Brief;
        }
    }

    public async Task SendAsync(CancellationToken ct)
    {
        var (now, today) = (clock.GetUtcNow(), Today);
        await db.Briefs.Where(b => b.Day < today.AddDays(-KeepDays)).ExecuteDeleteAsync(ct);
        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        if (settings.Shops.Brief == BriefWhen.Off || now.ToOffset(TbilisiTime.Offset).Hour < IBriefService.MorningHour)
            return;
        if (settings.Shops.Brief == BriefWhen.Week && today.DayOfWeek != DayOfWeek.Monday)
            return;
        var start = TbilisiTime.StartOfDayUtc(today);
        if (await db.Alerts.AnyAsync(a => a.Code == Code && a.CreatedAt >= start, ct))
            return;
        var brief = await GetAsync(settings.Shops.Brief == BriefWhen.Week ? BriefPeriod.Week : BriefPeriod.Day, ct);
        if (brief.Empty)
            return;
        await dispatcher.SaveAndSendAsync([new Alert { Kind = AlertKind.ShopPrice, Code = Code, CreatedAt = now, Text = Text(brief), PhoneText = PhoneText.Brief(brief.Day, brief.Chances.Count + brief.MoreChances, brief.Holdings.Count) }], settings.Data.TelegramMaxPerRun, ct);
    }

    private static Stored Read(Brief brief) => brief.Content.Deserialize<Stored>(JsonDefaults.Storage)!;

    private async Task<Stored> MakeAsync(BriefPeriod period, DateOnly today, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var shops = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        // A week compares with the week brief of 7 days before, not with the one that Home stored yesterday.
        // No memory older than 7 days: what it is compared with is always the day "since" that the brief names.
        var oldest = today.AddDays(-WeekDays);
        var before = period == BriefPeriod.Week ? oldest : today.AddDays(-1);
        var last = await db.Briefs.AsNoTracking().Where(b => b.Period == period && b.Day <= before && b.Day >= oldest).OrderByDescending(b => b.Day).FirstOrDefaultAsync(ct);
        var memory = last is null ? null : Read(last);
        var (since, sinceAt) = period == BriefPeriod.Week ? (oldest, TbilisiTime.StartOfDayUtc(oldest))
            : last is not null ? (last.Day, last.MadeAt)
            : (today.AddDays(-1), TbilisiTime.StartOfDayUtc(today.AddDays(-1)));
        bool InPeriod(DateOnly day) => day > since && day <= today;

        // New chances: the rule of section 7.2, whatever the switch of the messages says. Those that the last brief named are not named again.
        var choices = shops.Niches;
        var (fresh, found) = await ChanceService.NewSinceAsync(db, clock, choices, shops.Chances.SmallestLeftGel, sinceAt - ChanceService.Behind, ct);
        var named = memory?.Chances.ToHashSet() ?? [];
        fresh.RemoveAll(x => named.Contains(x.Pick.Candidate.ItemId));
        var chances = fresh.Take(MostChances).Select(x => new BriefChanceDto(x.Pick.Candidate.ProductId, x.Idea.Line.Name, x.Idea.Line.Price.ShopName, x.Pick.Candidate.Price,
            x.Pick.Sell, x.Pick.LeftOver, found.Profiles.GetValueOrDefault(x.Idea.Category)?.CostsSet == true, BudgetMix.Doubts(x.Pick, x.Idea.Against, x.Idea.Evidence).FirstOrDefault())).ToList();

        // Hold or sell: what the page "To sell" puts first.
        var holdings = (await FlipService.ToSellAsync(db, today, ct))
            .Where(x => x.Hold is { } h && (h.BelowLine || h.DaysLeft < 0 || h.Direction == HoldDirection.Falling)).Take(MostHoldings)
            .Select(x => new BriefHoldingDto(x.Id, x.Title, x.PiecesLeft, x.BreakEvenGel, x.SellBy, x.ShopNow, x.Hold!)).ToList();

        var (memo, pendingNow) = await NichesAsync(choices, today, ct);
        var niches = memory is null ? [] : NicheChanges(memory.Niches, memo);

        // Can be judged from today.
        var judged = new List<BriefJudgedDto>();
        var firstRead = await db.ShopItems.Where(i => i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved).MinAsync(i => (DateTimeOffset?)i.FirstSeenAt, ct);
        if (firstRead is { } first && TbilisiTime.DayOf(first).AddDays(DaysToJudge) is var usual && InPeriod(usual))
            judged.Add(new(BriefJudged.OwnUsual, usual, null, 0));
        var looked = (await reader.RoundsAsync(ct)).GetValueOrDefault(SourceCodes.Pricechek)?.IdeasDoneOn;
        if (new[] { memory?.LookedAllOn, looked }.OfType<DateOnly>().Where(InPeriod).Order().FirstOrDefault() is var lookedDay && lookedDay != default)
            judged.Add(new(BriefJudged.PricechekAll, lookedDay, null, 0));
        judged.AddRange((memory?.Pending ?? []).Concat(pendingNow).Where(p => InPeriod(p.Day)).GroupBy(p => (p.Code, p.Day))
            .OrderBy(g => g.Key.Day).ThenBy(g => g.Key.Code).Select(g => new BriefJudgedDto(BriefJudged.NicheSign, g.Key.Day, g.Key.Code, g.Max(p => p.Niches))));

        var list = await db.Alerts.AsNoTracking().Where(a => a.ShopTargetId != null && a.CreatedAt > sinceAt).OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Take(MostList)
            .Select(a => new BriefListDto(a.Id, a.Code, a.Text, a.ShopItem == null ? null : a.ShopItem.ProductId, a.CreatedAt)).ToListAsync(ct);
        var stopped = await db.Sources.AsNoTracking().Where(s => s.Trouble != null && s.TroubleSince >= since).OrderBy(s => s.Name).Select(s => s.Name).ToListAsync(ct);

        var brief = new BriefDto(today, period, since, now, choices.Money, chances, fresh.Count - chances.Count, holdings, niches, list, judged, stopped.Count,
            [.. stopped.Take(MostStopped)], await SeasonAsync(today, ct),
            chances.Count == 0 && holdings.Count == 0 && niches.Count == 0 && list.Count == 0 && judged.Count == 0 && stopped.Count == 0);
        return new(brief, memo, [.. fresh.Select(x => x.Pick.Candidate.ItemId)], [.. pendingNow.Where(p => p.Day > today)], looked > today ? looked : null);
    }

    /// <summary>Where each niche stands with the saved choices, as the page of niches shows them, and the days of signs that wait.</summary>
    private async Task<(Dictionary<string, NicheMemo> Memo, List<PendingSign> Pending)> NichesAsync(NicheChoices choices, DateOnly today, CancellationToken ct)
    {
        var shown = await new NicheService(db, dispatcher, clock).GetAsync(choices, false, ct);
        var group = shown.Begin.Select(n => (n.Key, State: NicheState.Begin)).Concat(shown.Watch.Select(n => (n.Key, State: NicheState.Watch)))
            .Concat(shown.Early.Select(n => (n.Key, State: NicheState.Early))).ToDictionary(x => x.Key, x => x.State);
        var hidden = (await db.NicheMarks.AsNoTracking().Where(m => m.Hidden).Select(m => m.Key).ToListAsync(ct)).ToHashSet();
        var kinds = choices.Kinds.SelectMany(ShopKinds.WithDescendants).ToHashSet();
        var memo = new Dictionary<string, NicheMemo>();
        var pending = new List<(NicheSignCode Code, DateOnly Day)>();
        foreach (var niche in await db.Niches.AsNoTracking().OrderBy(n => n.Key).ToListAsync(ct))
        {
            // The same niches as the page: not hidden, and within the kinds, large things and condition of the choices.
            if (hidden.Contains(niche.Key) || NicheKey.Parse(niche.Key) is not { } key || (kinds.Count > 0 && !kinds.Contains(niche.KindCode))
                || (!choices.Large && ShopKinds.Get(niche.KindCode).Large == true) || (choices.Condition is not null && key.Condition != choices.Condition))
                continue;
            var signs = NicheView.Signs(niche);
            memo[niche.Key] = new(NicheView.Name(key, niche.Facts), group.TryGetValue(niche.Key, out var state) ? state : null, [.. NicheView.Met(signs, choices).Order()]);
            pending.AddRange(signs.Where(s => s.From >= today).Select(s => (s.Code, s.From!.Value)));
        }
        return (memo, [.. pending.GroupBy(p => p).Select(g => new PendingSign(g.Key.Code, g.Key.Day, g.Count()))]);
    }

    /// <summary>Only niches that are, or were, in Begin, Watch or Early: a weak sign of a niche that nobody sees is no news.</summary>
    internal static List<BriefNicheDto> NicheChanges(IReadOnlyDictionary<string, NicheMemo> before, IReadOnlyDictionary<string, NicheMemo> now)
    {
        var changes = new List<BriefNicheDto>();
        foreach (var key in before.Keys.Union(now.Keys).Order(StringComparer.Ordinal))
        {
            var (was, @is) = (before.GetValueOrDefault(key), now.GetValueOrDefault(key));
            if (was?.Group is null && @is?.Group is null)
                continue;
            var gained = (@is?.Met ?? []).Except(was?.Met ?? []).ToList();
            var lost = (was?.Met ?? []).Except(@is?.Met ?? []).ToList();
            if (was?.Group != @is?.Group || gained.Count > 0 || lost.Count > 0)
                changes.Add(new(key, (@is ?? was)!.Name, was?.Group, @is?.Group, gained, lost));
        }
        return [.. changes.OrderBy(c => c.Now ?? (NicheState)int.MaxValue).ThenByDescending(c => c.Gained.Count).ThenBy(c => c.Key, StringComparer.Ordinal).Take(MostNiches)];
    }

    /// <summary>A clear season whose lowest month is this or the next ("buy now"); else one that is at its highest now. The largest first, as Geostat's list.</summary>
    private async Task<BriefSeasonDto?> SeasonAsync(DateOnly today, CancellationToken ct)
    {
        var seasons = (await ShopSeasons.LoadAsync(db, ct)).Seasons;
        var next = today.Month % 12 + 1;
        if (seasons.FirstOrDefault(s => s.Clear && (s.Lowest == today.Month || s.Lowest == next)) is { } buy)
            return new(buy, true);
        return seasons.FirstOrDefault(s => s.Clear && s.Highest == today.Month) is { } high ? new(high, false) : null;
    }

    // ---- the message: the first line of each part ----

    internal static string Text(BriefDto b)
    {
        var lines = new List<string>
        {
            $"Money brief, {b.Day.ToString("dddd d MMMM", CultureInfo.InvariantCulture)}",
            $"Since {Day(b.Since)}. We see prices and stock, not sales.",
        };
        if (b.Chances is [var c, ..])
            lines.Add($"New chances within {Lari(b.Money)} ({b.Chances.Count + b.MoreChances}): {c.Title}, {Lari(c.Price)} at {c.Shop}, {Lari(c.LeftOver)} left over {(c.CostsSet ? "after your costs and fee" : "before costs (no costs set)")} if it sells for {Lari(c.Sell)}.");
        if (b.Holdings is [var h, ..])
            lines.Add($"What you hold ({b.Holdings.Count}): {h.Title}: {Fact(h)}.");
        if (b.Niches is [var n, ..])
            lines.Add($"Niches ({b.Niches.Count}): {n.Name}: {Change(n, b.Since)}.");
        if (b.List is [var l, ..])
            lines.Add($"Your list ({b.List.Count}): {string.Join(", ", l.Text.Split('\n').Take(2))}");
        if (b.JudgedToday is [var j, ..])
            lines.Add($"Can be judged from today: {Judged(j)}.");
        if (b.Stopped > 0)
            lines.Add($"Sites that stopped ({b.Stopped}): {string.Join(", ", b.StoppedNames)}.");
        if (b.Season is { } season)
            lines.Add($"Season: {Season(season)}.");
        return string.Join('\n', lines);
    }

    internal static string Fact(BriefHoldingDto h) =>
        h.Hold.DaysLeft < 0 && h.SellBy is { } by ? $"past the day you gave ({Day(by)}), {Lari(h.Hold.TiedUpLeft)} tied up for {h.Hold.DaysHeld} {(h.Hold.DaysHeld == 1 ? "day" : "days")}"
        : h.Hold.BelowLine && h.ShopNow is { } now ? $"shops now {Lari(now.Price)}, below your break-even {Lari(h.BreakEvenGel)} and the {Lari(h.Hold.BoughtDayPrice)} of the day you bought"
        : $"falling: {Lari(h.Hold.From ?? 0)} → {Lari(h.Hold.To ?? 0)} in 14 days";

    internal static string Change(BriefNicheDto n, DateOnly since)
    {
        var parts = new List<string>();
        if (n.Was != n.Now)
            parts.Add($"from \"{Group(n.Was)}\" to \"{Group(n.Now)}\"");
        parts.AddRange(n.Gained.Select(s => $"\"{Capital(NicheView.Said(s))}\" is met now, not on {Day(since)}"));
        parts.AddRange(n.Lost.Select(s => $"\"{Capital(NicheView.Said(s))}\" is no longer met"));
        return string.Join("; ", parts);
    }

    private static string Group(NicheState? state) => state switch
    {
        NicheState.Begin => "You can begin",
        NicheState.Watch => "Worth watching",
        NicheState.Early => "Too early to say",
        _ => "Not shown",
    };

    private static string Judged(BriefJudgedDto j) => j.What switch
    {
        BriefJudged.OwnUsual => $"own usual price for goods read since {Day(j.Day.AddDays(-DaysToJudge))}",
        BriefJudged.PricechekAll => "the first full look at the pages of pricechek.ge",
        _ => $"\"{Capital(NicheView.Said(j.Sign!.Value))}\" in {j.Niches} {(j.Niches == 1 ? "niche" : "niches")}",
    };

    private static string Season(BriefSeasonDto s) =>
        $"{s.Season.KindName}: the country average is {(s.BuyNow ? $"lowest in {Month(s.Season.Lowest)}, highest in {Month(s.Season.Highest)}" : $"highest in {Month(s.Season.Highest)}, lowest in {Month(s.Season.Lowest)}")}, {s.Season.Pct.ToString("0.#", CultureInfo.InvariantCulture)}% apart in {s.Season.Years} years";

    private static string Month(int month) => CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
    private static string Day(DateOnly day) => day.ToString("d MMMM", CultureInfo.InvariantCulture);
    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
    private static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture) + " GEL";
}
