using System.Data.Common;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Valuation.Shops;

/// <param name="Kind">A kind code, or null for all.</param>
/// <param name="Shop">A shop code, or null for all.</param>
public sealed record GoneQuery(string? Kind, int Window, string? Shop);

public interface IGoneService
{
    Task<DashboardGoneDto> BoardAsync(GoneQuery query, CancellationToken ct);
    Task<ProductGoneDto> ProductAsync(long productId, CancellationToken ct);
    /// <summary>Kinds whose verdict is Fast or Slow, for the tags of idea rows. Counted at most once in 30 minutes.</summary>
    Task<IReadOnlyDictionary<string, GoneSpeedDto>> SpeedsAsync(CancellationToken ct);
}

/// <summary>
/// Goods that disappear, counted live from <c>item_disappearances</c>, <c>list_rounds</c>, the trouble of the sites and the items first seen in the
/// period (docs/PLAN_0.13.md, section 5). Reads no site and writes nothing.
/// </summary>
internal sealed class GoneService(AppDbContext db, TimeProvider clock, IServiceScopeFactory scopes) : IGoneService
{
    /// <summary>Only items first seen in so many days are counted, so the answer stays small; a 30-day case needs 47 of them.</summary>
    public const int PeriodDays = 120;
    /// <summary>A list whose last round ended within so many days is part of its site's round: every round ends within 6.</summary>
    private const int ReadLatelyDays = 7;
    /// <summary>Product rows of a chosen kind.</summary>
    private const int MostProducts = 50;

    private static readonly string[] SecondHand = [SourceCodes.MyAuto, SourceCodes.MyMarket, SourceCodes.MyParts, SourceCodes.SsGe, SourceCodes.MyHome, SourceCodes.AutoPapa, SourceCodes.Gancxadebebi];
    private static readonly Lock Gate = new();
    private static (DateTimeOffset At, string Database, IReadOnlyDictionary<string, GoneSpeedDto> Speeds)? _speeds;
    private static Task? _refreshing;

    private sealed record Loaded(List<GoneItem> Items, ILookup<long, GoneEvent> Events, GoneFacts Facts, DateOnly? KeptSince, DateOnly PeriodFrom);

    private sealed record ItemRow(long Id, long ProductId, string KindCode, string ShopCode, string ReadOn, string? ListKey, DateTimeOffset FirstSeenAt);

    private async Task<Loaded> LoadAsync(DateOnly today, long? productId, CancellationToken ct)
    {
        var from = today.AddDays(-PeriodDays);
        var facts = new GoneFacts();
        var rounds = await db.ListRounds.AsNoTracking().ToListAsync(ct);
        foreach (var list in rounds.GroupBy(r => (r.SourceCode, r.ListKey)))
            if (Disappearances.ListStart(list) is { } start)
                facts.ListStart[list.Key] = start;
        foreach (var list in rounds.Where(r => r.RoundDoneOn >= from.AddDays(-Disappearances.FlagDays)).GroupBy(r => (r.SourceCode, r.ListKey)))
            facts.Rounds[list.Key] = [.. list.OrderBy(r => r.RoundDoneOn)];
        foreach (var day in await db.SourceDays.AsNoTracking().Where(d => d.Day >= from && d.FailedRuns > 0).Select(d => new { d.SourceCode, d.Day }).ToListAsync(ct))
            (facts.FailedDays.TryGetValue(day.SourceCode, out var set) ? set : facts.FailedDays[day.SourceCode] = []).Add(day.Day);
        foreach (var s in await db.Sources.AsNoTracking().Where(s => s.BlockedAt != null || s.TroubleSince != null).Select(s => new { s.Code, s.BlockedAt, s.Trouble, s.TroubleSince }).ToListAsync(ct))
        {
            DateOnly? blocked = s.BlockedAt is { } at ? TbilisiTime.DayOf(at) : null;
            DateOnly? trouble = s.Trouble is { } t && t is not (SiteTrouble.ReadRules or SiteTrouble.NoRobots) ? s.TroubleSince : null;
            if (new[] { blocked, trouble }.Where(d => d is not null).Min() is { } since)
                facts.TroubleSince[s.Code] = since;
        }
        foreach (var l in await db.ShopLists.AsNoTracking().Where(l => l.ClosedOn != null || l.MovedAt != null).Select(l => new { l.SourceCode, l.Key, l.ClosedOn, l.MovedAt }).ToListAsync(ct))
            if ((l.MovedAt is { } moved ? TbilisiTime.DayOf(moved) : l.ClosedOn) is { } since)
                facts.ListTroubleSince[(l.SourceCode, l.Key)] = since;
        // The reader marks goods gone only when every list of the site's round proves it (ShopReader.GoneAsync). A cut list, or one never read whole
        // (also a partial one), proves nothing, so none of the site's goods can disappear. Lists of the round are those read lately and not closed.
        var lately = today.AddDays(-ReadLatelyDays);
        foreach (var code in await db.ShopLists.AsNoTracking().Where(l => l.ClosedOn == null && l.RoundDoneOn >= lately && (l.Cut || l.ProofBeganAt == null))
                     .Select(l => l.SourceCode).Distinct().ToListAsync(ct))
            facts.CannotTell.Add(code);

        // Items first seen in the period after the first round of their list, and every item with a disappearance in the period.
        var starts = facts.ListStart.Select(x => (x.Key, Day: x.Value < from ? from : x.Value.AddDays(1))).ToList();
        var codes = starts.ConvertAll(x => x.Key.Source).ToArray();
        var lists = starts.ConvertAll(x => x.Key.List).ToArray();
        var times = starts.ConvertAll(x => TbilisiTime.StartOfDayUtc(x.Day)).ToArray();
        var rows = productId is { } product
            ? await db.ShopItems.AsNoTracking().Where(i => i.ProductId == product && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved)
                .Select(i => new ItemRow(i.Id, i.ProductId, i.KindCode, i.ShopCode, i.ReadOn, i.ListKey, i.FirstSeenAt)).ToListAsync(ct)
            : await db.Database.SqlQuery<ItemRow>($"""
                select i.id, i.product_id, i.kind_code, i.shop_code, i.read_on, i.list_key, i.first_seen_at
                from shop_items i join unnest({codes}::text[], {lists}::text[], {times}::timestamptz[]) s(code, list, since) on i.read_on = s.code and i.list_key = s.list
                where i.first_seen_at >= s.since
                """).ToListAsync(ct);
        var events = await db.ItemDisappearances.AsNoTracking()
            .Where(d => productId == null ? d.GoneOn >= from : d.ProductId == productId)
            .Select(d => new { d.ItemId, d.ProductId, d.KindCode, d.SourceCode, d.ListKey, d.FirstSeenOn, d.LastSeenOn, d.GoneOn, d.BackOn, d.WhyLeftOut, d.Item!.ShopCode })
            .ToListAsync(ct);
        var items = rows.ToDictionary(r => r.Id, r => new GoneItem(r.Id, r.ProductId, r.KindCode, r.ShopCode, r.ReadOn, r.ListKey, TbilisiTime.DayOf(r.FirstSeenAt)));
        // An item with a disappearance but not loaded above: only one first seen in the period, or one on sale before its list began (it shows as left
        // out). One first seen before the period would come without the goods of its days that stayed, so only the gone ones would be counted.
        bool StartedBefore(string source, string? list, DateOnly firstSeen) =>
            list is not null && facts.ListStart.TryGetValue((source, list), out var start) && firstSeen <= start;
        foreach (var e in events.Where(e => !items.ContainsKey(e.ItemId) && (productId is not null || e.FirstSeenOn >= from || StartedBefore(e.SourceCode, e.ListKey, e.FirstSeenOn))))
            items[e.ItemId] = new GoneItem(e.ItemId, e.ProductId, e.KindCode ?? ShopKinds.Other, e.ShopCode, e.SourceCode, e.ListKey, e.FirstSeenOn);
        // The same shop still or again offering the same product under another card within 14 days: that card did not really disappear.
        var products = events.Select(e => e.ProductId).Distinct().ToList();
        var cards = (await db.ShopItems.AsNoTracking().Where(i => products.Contains(i.ProductId) && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && (productId != null || i.SeenOn >= from))
                .Select(i => new { i.Id, i.ProductId, i.ShopCode, i.FirstSeenAt, i.SeenOn }).ToListAsync(ct))
            .ToLookup(i => (i.ProductId, i.ShopCode));
        bool Relisted(long itemId, long product, string shop, DateOnly goneOn) => cards[(product, shop)].Any(c =>
            c.Id != itemId && c.SeenOn >= goneOn && TbilisiTime.DayOf(c.FirstSeenAt) <= goneOn.AddDays(Disappearances.BackDays));
        var kept = await db.ItemDisappearances.Where(d => !d.Backfilled).MinAsync(d => (DateTimeOffset?)d.WrittenAt, ct)
            ?? await db.ItemDisappearances.MinAsync(d => (DateTimeOffset?)d.WrittenAt, ct);
        return new([.. items.Values],
            events.Where(e => items.ContainsKey(e.ItemId))
                .Select(e => new GoneEvent(e.ItemId, e.FirstSeenOn, e.LastSeenOn, e.GoneOn, e.BackOn, e.WhyLeftOut, Relisted(e.ItemId, e.ProductId, e.ShopCode, e.GoneOn)))
                .ToLookup(e => e.ItemId),
            facts, kept is { } k ? TbilisiTime.DayOf(k) : null, from);
    }

    public async Task<DashboardGoneDto> BoardAsync(GoneQuery query, CancellationToken ct)
    {
        var (now, today) = (clock.GetUtcNow(), TbilisiTime.Today(clock));
        var data = await LoadAsync(today, null, ct);
        var judged = Judge(data, today);
        var shopNames = await db.Shops.AsNoTracking().ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var counted = judged.Where(x => x.J14.LeftOut is null).ToList();
        var kindChoices = counted.Select(x => x.Item.Kind).Distinct().Select(k => new GoneChoiceDto(k, KindName(k))).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
        var shopChoices = counted.Select(x => x.Item.Shop).Distinct().Select(s => new GoneChoiceDto(s, shopNames.GetValueOrDefault(s) ?? s)).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();

        var chosen = judged.Where(x => (query.Kind is null || x.Item.Kind == query.Kind) && (query.Shop is null || x.Item.Shop == query.Shop)).ToList();
        GoneJudged Of((GoneItem Item, GoneJudged J14, GoneJudged J30) x) => query.Window == 30 ? x.J30 : x.J14;
        var all = GoneCount.Sum(chosen.Select(x => (x.Item, Of(x))));
        var leftOut = chosen.Where(x => Of(x).LeftOut is not null).GroupBy(x => Of(x).LeftOut!.Value).Select(g => (g.Key, Count: g.Count()))
            .Append((Key: GoneReason.CameBack, Count: chosen.Sum(x => x.J14.CameBack)))
            .Where(x => x.Count > 0).OrderBy(x => x.Key).Select(x => new GoneLeftOutDto(x.Key, x.Count)).ToList();
        var kinds = chosen.GroupBy(x => x.Item.Kind)
            .Select(g =>
            {
                var (in14, in30) = (GoneCount.Sum(g.Select(x => (x.Item, x.J14))), GoneCount.Sum(g.Select(x => (x.Item, x.J30))));
                var mine = query.Window == 30 ? in30 : in14;
                var (verdict, from) = GoneCount.Verdict(in14, in30, GoneCount.KindCases, GoneCount.KindShops);
                var row = new GoneKindDto(g.Key, KindName(g.Key), mine.Cohort, mine.Shops, in14.Share, in30.Share, GoneCount.Median(mine.Days), g.Sum(x => x.J14.CameBack),
                    verdict, GoneCount.KindCases, from, mine.FirstDay, mine.LastDay);
                // Shown with a case, too early, or with a counted good of its own: found within the group, not by a pass over all goods per kind.
                return (Row: row, Shown: row.Cohort > 0 || row.Verdict == GoneVerdict.TooEarly || g.Any(x => x.J14.LeftOut is null));
            })
            .Where(k => k.Shown).Select(k => k.Row)
            .OrderByDescending(k => (query.Window == 30 ? k.Within30 : k.Within14) is { } s ? (decimal)s.Gone / s.Cases : -1m)
            .ThenByDescending(k => k.Cohort).ThenBy(k => k.Name, StringComparer.Ordinal).ToList();
        DateOnly? tooEarly = all.Cohort == 0 && all.Earliest is { } first ? GoneCount.JudgedFrom(first, query.Window) : null;

        // One kind chosen: its products, from the same counts as a product page. Those that can be judged first, then the fastest.
        var productRows = chosen.Where(_ => query.Kind is not null).GroupBy(x => x.Item.ProductId).Where(g => g.Any(x => x.J14.LeftOut is null))
            .Select(g =>
            {
                var (in14, in30) = (GoneCount.Sum(g.Select(x => (x.Item, x.J14))), GoneCount.Sum(g.Select(x => (x.Item, x.J30))));
                var (verdict, from) = GoneCount.Verdict(in14, in30, GoneCount.ProductCases, GoneCount.ProductShops);
                return (Id: g.Key, in14, verdict, from);
            })
            .OrderBy(p => p.verdict is GoneVerdict.NotEnough or GoneVerdict.TooEarly ? 1 : 0)
            .ThenByDescending(p => p.in14.Share is { } s ? (decimal)s.Gone / s.Cases : -1m).ThenByDescending(p => p.in14.Cohort).ThenBy(p => p.Id).ToList();
        var shown = productRows.Take(MostProducts).Select(p => p.Id).ToList();
        var titles = (await db.ShopItems.AsNoTracking().Where(i => shown.Contains(i.ProductId)).Select(i => new { i.ProductId, i.Id, i.Title }).ToListAsync(ct))
            .GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.MinBy(i => i.Id)!.Title);
        var products = productRows.Take(MostProducts)
            .Select(p => new GoneProductRowDto(p.Id, titles.GetValueOrDefault(p.Id) ?? "", p.in14.Cohort, p.in14.Shops, p.in14.Share, GoneCount.Median(p.in14.Days), p.verdict, p.from))
            .ToList();

        var secondHand = await db.Sources.AsNoTracking().Where(s => SecondHand.Contains(s.Code)).Select(s => new { s.Enabled, s.BlockedAt }).ToListAsync(ct);
        var removed = await db.Listings.CountAsync(l => l.Status == ListingStatus.Removed, ct);
        return new DashboardGoneDto(now, query.Window, all.Cohort, all.Within, GoneCount.Median(all.Days), tooEarly, leftOut, kinds, kindChoices, shopChoices,
            new GoneSecondHandDto(removed, secondHand.Count(s => s.Enabled && s.BlockedAt == null), secondHand.Count(s => !s.Enabled || s.BlockedAt != null)),
            data.KeptSince, data.PeriodFrom, products, productRows.Count);
    }

    public async Task<ProductGoneDto> ProductAsync(long productId, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var data = await LoadAsync(today, productId, ct);
        var judged = Judge(data, today);
        var (in14, in30) = (GoneCount.Sum(judged.Select(x => (x.Item, x.J14))), GoneCount.Sum(judged.Select(x => (x.Item, x.J30))));
        var (verdict, from) = GoneCount.Verdict(in14, in30, GoneCount.ProductCases, GoneCount.ProductShops);
        var shopNames = await db.Shops.AsNoTracking().ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var items = data.Items.ToDictionary(i => i.Id);
        var byItem = judged.ToDictionary(j => j.Item.Id, j => j.J14);
        var cases = data.Events.SelectMany(g => g.Select(e => (Event: e, Item: items[g.Key])))
            .OrderByDescending(x => x.Event.GoneOn).ThenBy(x => x.Item.Shop)
            .Select(x =>
            {
                var j14 = byItem[x.Item.Id];
                var leftOut = GoneCount.CameBack(x.Event) ? GoneReason.CameBack : x.Event.Relisted ? GoneReason.Relisted : j14.LeftOut;
                // Clean, but its good is not old enough for the cohort yet: it counts from that day, not now.
                DateOnly? countsFrom = leftOut is null && !j14.InCohort ? GoneCount.JudgedFrom(x.Item.FirstSeen, 14) : null;
                return new GoneCaseDto(shopNames.GetValueOrDefault(x.Item.Shop) ?? x.Item.Shop, x.Event.FirstSeen, x.Event.LastSeen, x.Event.GoneOn, x.Event.BackOn, leftOut, countsFrom);
            })
            .ToList();
        return new ProductGoneDto(verdict, in14.Cohort, in14.Shops, in14.Share, GoneCount.ProductCases, GoneCount.ProductShops, from, cases);
    }

    /// <summary>
    /// Counted once, then kept 30 minutes. When the kept answer is older, it is still given at once and a new count runs on its own scope, so the pages
    /// of ideas, niches and budget wait for the board only on the first ask after a start.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, GoneSpeedDto>> SpeedsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var database = db.Database.GetDbConnection().Database;
        lock (Gate)
            if (_speeds is { } kept && kept.Database == database)
            {
                if (now - kept.At >= TimeSpan.FromMinutes(30) || now < kept.At)
                    _refreshing = _refreshing is { IsCompleted: false } ? _refreshing : Task.Run(() => RefreshAsync(scopes, database));
                return kept.Speeds;
            }
        return await CountSpeedsAsync(database, ct);
    }

    private async Task<IReadOnlyDictionary<string, GoneSpeedDto>> CountSpeedsAsync(string database, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var board = await BoardAsync(new GoneQuery(null, 14, null), ct);
        var speeds = board.Kinds.Where(k => k.Verdict is GoneVerdict.Fast or GoneVerdict.Slow).ToDictionary(k => k.Kind, k => k.Verdict == GoneVerdict.Fast
            ? new GoneSpeedDto(GoneVerdict.Fast, k.Within14!.Gone, k.Within14.Cases, 14)
            : new GoneSpeedDto(GoneVerdict.Slow, k.Within30!.Gone, k.Within30.Cases, 30));
        lock (Gate)
            _speeds = (now, database, speeds);
        return speeds;
    }

    /// <summary>A new count of the speeds, apart from any request. If it fails, the kept answer stays and the next ask tries again.</summary>
    private static async Task RefreshAsync(IServiceScopeFactory scopes, string database)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await ((GoneService)scope.ServiceProvider.GetRequiredService<IGoneService>()).CountSpeedsAsync(database, CancellationToken.None);
        }
        catch (Exception e) when (e is DbException or InvalidOperationException or TimeoutException)
        {
        }
    }

    private static List<(GoneItem Item, GoneJudged J14, GoneJudged J30)> Judge(Loaded data, DateOnly today) =>
        data.Items.ConvertAll(i =>
        {
            var events = data.Events[i.Id].ToList();
            return (i, GoneCount.Judge(i, events, data.Facts, 14, today), GoneCount.Judge(i, events, data.Facts, 30, today));
        });

    private static string KindName(string code) => ShopKinds.Find(code)?.Name ?? code;
}
