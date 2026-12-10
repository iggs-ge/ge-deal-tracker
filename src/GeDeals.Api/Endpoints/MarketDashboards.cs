using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// Dashboards, the market (docs/PLAN_0.12.md, section 9): the biggest changes of asking prices, and the weekly price index per kind. Both read the small
/// tables that the jobs Changes and KindIndex write, never shop_prices as a whole.
/// </summary>
internal static class MarketDashboards
{
    private static readonly int[] Periods = [1, 7, 30, 90];
    private static readonly int[] WeekChoices = [12, 26, 52];
    private const int PageSize = 20, ChartRows = 10, MostKinds = 30, MostIndexKinds = 3;
    /// <summary>The kinds the owner named first (docs/PLAN_0.12.md, section 9.2).</summary>
    private static readonly string[] Named = ["phones", "laptops", "tires", "tvs"];

    public static void MapMarketDashboards(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboards/changes", ChangesAsync);
        api.MapGet("/dashboards/changes/kinds", ChangeKindsAsync);
        api.MapGet("/dashboards/kinds", KindsAsync);
        api.MapGet("/dashboards/kinds/list", KindListAsync);
    }

    /// <summary>The net change of one item in the period.</summary>
    internal sealed record Net(long ItemId, long ProductId, string KindCode, string ShopCode, decimal Was, DateOnly WasLastDay, decimal Now, DateOnly NowFirstDay,
        DateTimeOffset NowSeenAt, int Count, bool OfferStarted, bool OfferEnded, bool Current)
    {
        public decimal ChangeGel => Now - Was;
        public decimal ChangePct => Math.Round(ChangeGel * 100 / Was, 2);
        public bool CheckFirst => Math.Abs(ChangeGel) * 100 > PriceChanges.CheckFirstPct * Was;
        public bool Offer => OfferStarted || OfferEnded;
    }

    /// <summary>
    /// Per item, from the old price of its first change whose new price was first seen since <paramref name="first"/> to the new price of its last; a net
    /// of zero is left out. Current: the newest price of the item is that last new price, and it was seen in the last 7 days.
    /// </summary>
    internal static async Task<List<Net>> NetsAsync(AppDbContext db, DateOnly first, string? kind, DateOnly today, CancellationToken ct)
    {
        var since = TbilisiTime.StartOfDayUtc(today.AddDays(-ShopQueries.CurrentDays));
        var changes = await (
            from c in db.PriceChanges
            where c.NewFirstDay >= first && (kind == null || c.Item!.Product!.KindCode == kind)
            join n in db.ShopPrices on c.NewPriceId equals n.Id
            select new
            {
                c.Id, c.ItemId, c.Item!.ProductId, c.Item.Product!.KindCode, c.Item.ShopCode, c.OldPrice, c.OldLastDay, c.NewPrice, c.NewFirstDay,
                n.LastSeenAt, c.OfferStarted, c.OfferEnded, Newest = !db.ShopPrices.Any(q => q.ItemId == c.ItemId && q.FirstSeenAt > n.FirstSeenAt),
            }).AsNoTracking().ToListAsync(ct);
        return [.. changes.GroupBy(c => c.ItemId).Select(g =>
            {
                var ordered = g.OrderBy(c => c.NewFirstDay).ThenBy(c => c.Id).ToList();
                var (oldest, last) = (ordered[0], ordered[^1]);
                return new Net(g.Key, last.ProductId, last.KindCode, last.ShopCode, oldest.OldPrice, oldest.OldLastDay, last.NewPrice, last.NewFirstDay, last.LastSeenAt,
                    ordered.Count, last.OfferStarted, last.OfferEnded, last.Newest && last.LastSeenAt >= since);
            }).Where(n => n.Now != n.Was)];
    }

    /// <summary>
    /// <see cref="NetsAsync"/> once for requests that ask the same at the same time: Biggest changes sends /dashboards/changes and /changes/kinds
    /// together, and both need the same load. Only a load that is still running is shared; once it is done, the next request loads again, so no answer
    /// is older than its request (a product can change its kind at any time). A load whose first asker went away is not used.
    /// </summary>
    internal static async Task<List<Net>> SharedNetsAsync(AppDbContext db, NetsLoads loads, DateOnly first, string? kind, DateOnly today, CancellationToken ct)
    {
        var (load, mine) = loads.Join((first, kind, today), () => NetsAsync(db, first, kind, today, ct));
        try
        {
            return await load.WaitAsync(ct);
        }
        catch when (!mine && !ct.IsCancellationRequested)
        {
            return await NetsAsync(db, first, kind, today, ct);
        }
    }

    /// <summary>What the switches show: shop offers and changes to check first only when asked for.</summary>
    internal static (List<Net> Shown, ChangeTotalsDto Totals) Totals(List<Net> nets, bool checkFirst, bool offers)
    {
        var current = nets.FindAll(n => n.Current);
        var shown = current.FindAll(n => (offers || !n.Offer) && (checkFirst || !n.CheckFirst));
        var pcts = shown.Select(n => n.ChangePct).Order().ToList();
        decimal? median = pcts.Count == 0 ? null : Math.Round((pcts[(pcts.Count - 1) / 2] + pcts[pcts.Count / 2]) / 2, 2);
        return (shown, new ChangeTotalsDto(shown.Count, shown.Count(n => n.ChangeGel < 0), shown.Count(n => n.ChangeGel > 0), median,
            current.Count(n => n.CheckFirst && (offers || !n.Offer)), current.Count(n => n.Offer && (checkFirst || !n.CheckFirst)), nets.Count - current.Count));
    }

    /// <summary>The "as of" of every number made from price_changes: the last finished run, or before the first run after a start, the newest row.</summary>
    internal static async Task<DateTimeOffset?> AsOfAsync(AppDbContext db, JobQueue queue, CancellationToken ct) =>
        queue.ChangesAsOf ?? await db.PriceChanges.MaxAsync(c => (DateTimeOffset?)c.WrittenAt, ct);

    private static IEnumerable<Net> Ranked(IEnumerable<Net> nets, bool byGel) =>
        byGel ? nets.OrderByDescending(n => Math.Abs(n.ChangeGel)).ThenByDescending(n => Math.Abs(n.ChangePct)).ThenBy(n => n.ItemId)
            : nets.OrderByDescending(n => Math.Abs(n.ChangePct)).ThenByDescending(n => Math.Abs(n.ChangeGel)).ThenBy(n => n.ItemId);

    private static async Task<IResult> ChangesAsync(AppDbContext db, NetsLoads loads, JobQueue queue, TimeProvider clock, int? days, string? kind, string? direction, string? order,
        bool? checkFirst, bool? offers, int? page, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(days is null || Periods.Contains(days.Value), "days", "Choose 1, 7, 30 or 90 days.");
        check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
        check.Check(direction is null or "all" or "down" or "up", "direction", "Choose all, down or up.");
        check.Check(order is null or "pct" or "gel", "order", "Choose pct or gel.");
        check.Check(page is null or >= 1, "page", "Pages start at 1.");
        if (check.Failed)
            return check.Problem();

        var today = TbilisiTime.Today(clock);
        var period = days ?? 7;
        var from = today.AddDays(-period);
        var history = await KindIndex.HistoryStartAsync(db, ct);
        var (shown, totals) = Totals(await SharedNetsAsync(db, loads, from, string.IsNullOrEmpty(kind) ? null : kind, today, ct), checkFirst ?? false, offers ?? false);
        var byGel = order == "gel";
        var listed = Ranked(shown.Where(n => direction switch { "down" => n.ChangeGel < 0, "up" => n.ChangeGel > 0, _ => true }), byGel).ToList();
        var at = page ?? 1;
        var rows = listed.Skip((at - 1) * PageSize).Take(PageSize).ToList();
        var drops = Ranked(shown.Where(n => n.ChangeGel < 0), byGel).Take(ChartRows).ToList();
        var rises = Ranked(shown.Where(n => n.ChangeGel > 0), byGel).Take(ChartRows).ToList();
        var dtos = await RowsAsync(db, [.. rows, .. drops, .. rises], ct);
        return Results.Ok(new DashboardChangesDto(period, from, history, history > from ? history.Value.AddDays(period) : null, await AsOfAsync(db, queue, ct), totals,
            [.. rows.Select(n => dtos[n.ItemId])], [.. drops.Select(n => dtos[n.ItemId])], [.. rises.Select(n => dtos[n.ItemId])],
            at, Math.Max(1, (listed.Count + PageSize - 1) / PageSize)));
    }

    /// <summary>Names of the products and shops, only for the rows that are sent.</summary>
    private static async Task<Dictionary<long, ChangeRowDto>> RowsAsync(AppDbContext db, List<Net> nets, CancellationToken ct)
    {
        var ids = nets.Select(n => n.ItemId).Distinct().ToList();
        var items = await db.ShopItems.AsNoTracking().Include(i => i.Product).Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var codes = items.Values.Select(i => i.ShopCode).Distinct().ToList();
        var shops = await db.Shops.AsNoTracking().Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var result = new Dictionary<long, ChangeRowDto>();
        foreach (var n in nets.DistinctBy(n => n.ItemId))
        {
            var item = items[n.ItemId];
            result[n.ItemId] = new(n.ItemId, n.ProductId, ShopNames.Display(item.Product!, item.Title), n.KindCode, ShopKinds.Get(n.KindCode).Name, n.ShopCode,
                shops.GetValueOrDefault(n.ShopCode) ?? n.ShopCode, n.Was, n.WasLastDay, n.Now, n.NowFirstDay, n.NowSeenAt, n.ChangeGel, n.ChangePct, n.Count,
                n.OfferStarted, n.OfferEnded, n.CheckFirst);
        }
        return result;
    }

    /// <summary>The 30 kinds with the most changes, as the view shows them at first. Shop offers are counted apart.</summary>
    private static async Task<IResult> ChangeKindsAsync(AppDbContext db, NetsLoads loads, JobQueue queue, TimeProvider clock, int? days, CancellationToken ct)
    {
        if (days is not null && !Periods.Contains(days.Value))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["days"] = ["Choose 1, 7, 30 or 90 days."] });
        var today = TbilisiTime.Today(clock);
        var nets = await SharedNetsAsync(db, loads, today.AddDays(-(days ?? 7)), null, today, ct);
        return Results.Ok(nets.GroupBy(n => n.KindCode).Select(g =>
            {
                var (shown, totals) = Totals([.. g], checkFirst: false, offers: false);
                return new ChangeKindDto(g.Key, ShopKinds.Get(g.Key).Name, totals.Changes, totals.Down, totals.Up, totals.MedianPct, totals.Offers);
            })
            .Where(k => k.Changes + k.Offers > 0).OrderByDescending(k => k.Changes).ThenByDescending(k => k.Offers).ThenBy(k => k.Name, StringComparer.Ordinal)
            .Take(MostKinds).ToList());
    }

    private static async Task<IResult> KindsAsync(AppDbContext db, TimeProvider clock, string? kinds, int? weeks, CancellationToken ct)
    {
        var codes = (kinds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        var check = new Validation();
        check.Check(codes.Count <= MostIndexKinds, "kinds", "Choose up to 3 kinds.");
        check.Check(codes.TrueForAll(c => ShopKinds.Find(c) is not null), "kinds", "This kind does not exist.");
        check.Check(weeks is null || WeekChoices.Contains(weeks.Value), "weeks", "Choose 12, 26 or 52 weeks.");
        if (check.Failed)
            return check.Problem();
        if (codes.Count == 0)
            codes.Add(Named[0]);

        var last = KindIndex.LastEnded(TbilisiTime.Today(clock));
        var since = last.AddDays(-7 * ((weeks ?? 12) - 1));
        var rows = await db.KindIndexWeeks.AsNoTracking().Where(w => codes.Contains(w.KindCode) && w.Week >= since).OrderBy(w => w.Week).ToListAsync(ct);
        var history = await KindIndex.HistoryStartAsync(db, ct);
        var written = await db.KindIndexWeeks.MaxAsync(w => (DateOnly?)w.Week, ct);
        return Results.Ok(new DashboardKindsDto(history, history is { } start ? KindIndex.FirstWeek(start).AddDays(14) : null, last, written,
            [.. codes.Select(code => new KindIndexDto(code, ShopKinds.Get(code).Name, [.. rows.Where(w => w.KindCode == code).Select(w => new IndexWeekDto(
                w.Week, w.IndexValue, w.Link, w.MatchedProducts, w.MatchedItems, w.Shops, w.LeftOut, w.MedianChangePct, w.Gap, w.WrittenAt))]))]));
    }

    /// <summary>The owner's four kinds first, then the kinds of the last written week by the products compared.</summary>
    private static async Task<List<IndexKindDto>> KindListAsync(AppDbContext db, CancellationToken ct)
    {
        var week = await db.KindIndexWeeks.MaxAsync(w => (DateOnly?)w.Week, ct);
        var rows = await db.KindIndexWeeks.AsNoTracking().Where(w => w.Week == week).ToDictionaryAsync(w => w.KindCode, ct);
        IndexKindDto Of(string code) => rows.TryGetValue(code, out var w)
            ? new(code, ShopKinds.Get(code).Name, w.MatchedProducts, w.IndexValue is not null, w.Link is { } link ? Math.Round((link - 1) * 100, 2) : null, w.Week)
            : new(code, ShopKinds.Get(code).Name, 0, false);
        return [.. Named.Where(c => ShopKinds.Find(c) is not null).Select(Of),
            .. rows.Values.Where(w => !Named.Contains(w.KindCode) && ShopKinds.Find(w.KindCode) is not null)
                .OrderByDescending(w => w.MatchedProducts).ThenBy(w => w.KindCode, StringComparer.Ordinal).Select(w => Of(w.KindCode))];
    }
}

/// <summary>The loads of <see cref="MarketDashboards.NetsAsync"/> that are running now, by what they ask. One for the app.</summary>
internal sealed class NetsLoads
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(DateOnly, string?, DateOnly), Task<List<MarketDashboards.Net>>> _running = new();

    /// <summary>The load that runs for this key, or a new one started by <paramref name="start"/>. Mine: this call started it.</summary>
    public (Task<List<MarketDashboards.Net>> Load, bool Mine) Join((DateOnly, string?, DateOnly) key, Func<Task<List<MarketDashboards.Net>>> start)
    {
        if (_running.TryGetValue(key, out var running))
            return (running, false);
        var source = new TaskCompletionSource<List<MarketDashboards.Net>>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_running.TryAdd(key, source.Task))
            return _running.TryGetValue(key, out running) ? (running, false) : (start(), true);
        _ = RunAsync(key, source, start);
        return (source.Task, true);
    }

    private async Task RunAsync((DateOnly, string?, DateOnly) key, TaskCompletionSource<List<MarketDashboards.Net>> source, Func<Task<List<MarketDashboards.Net>>> start)
    {
        try
        {
            source.SetResult(await start());
        }
        catch (OperationCanceledException)
        {
            source.SetCanceled();
        }
        catch (Exception e)
        {
            source.SetException(e);
        }
        finally
        {
            _running.TryRemove(new KeyValuePair<(DateOnly, string?, DateOnly), Task<List<MarketDashboards.Net>>>(key, source.Task));
        }
    }
}
