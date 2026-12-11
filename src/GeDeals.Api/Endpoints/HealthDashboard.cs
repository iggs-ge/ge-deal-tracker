using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// Dashboards, Data health (docs/PLAN_0.12.md, section 11): the share of goods seen in 7 days per day, and each site day by day with its one action.
/// Reads the rows of <c>source_days</c> and the state of the sites with the rule of the page Sites (<see cref="SourceEndpoints.TroublesAsync"/>), never
/// <see cref="SourceEndpoints.ToDtosAsync"/>, which counts all goods.
/// </summary>
internal static class HealthDashboard
{
    private static readonly int[] Periods = [14, 30, 90];
    /// <summary>The choices of 0.11 stay, so old links keep their filter; "needsFix" and "toDecide" are the words of section 5.1.</summary>
    private static readonly string[] Shows = ["all", "needsFix", "toDecide", "needsYou", "errors", "stopped", "slow"];
    private const int PageSize = 25;
    /// <summary>A full round that takes longer leaves prices to turn grey (docs/PLAN_0.10.md, section 8.2), as the health table says.</summary>
    private const int SlowDays = 6;
    /// <summary>A usual price needs 14 days of our own history, as Data today says.</summary>
    private const int UsualPriceDays = 14;

    public static void MapHealthDashboard(this RouteGroupBuilder api) => api.MapGet("/dashboards/health", HealthAsync);

    private sealed record Site(Source Source, SiteTrouble? Trouble, bool Moved, bool Error, bool Slow, List<HealthCellDto> Cells)
    {
        public bool NeedsFix => Trouble is { } t && !SourceEndpoints.IsToDecide(t);
        public bool ToDecide => Trouble is { } t && SourceEndpoints.IsToDecide(t);
    }

    private static async Task<IResult> HealthAsync(int? days, string? market, string? show, int? page, AppDbContext db, IShopReader shops, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(days is null || Periods.Contains(days.Value), "days", "Choose 14, 30 or 90.");
        check.Check(market is null or "" or MarketCodes.Georgia or MarketCodes.Usa, "market", "Choose GE or US.");
        check.Check(string.IsNullOrEmpty(show) || Shows.Contains(show), "show", "Choose all, needsFix, toDecide, needsYou, errors, stopped or slow.");
        check.Check(page is null or >= 1, "page", "Pages start at 1.");
        if (check.Failed)
            return check.Problem();

        var (now, today) = (clock.GetUtcNow(), TbilisiTime.Today(clock));
        var (period, code, choice) = (days ?? 14, string.IsNullOrEmpty(market) ? MarketCodes.Georgia : market, string.IsNullOrEmpty(show) ? "all" : show);
        var from = today.AddDays(1 - period);
        // US shops are a block of their own, fed by /api/us-shops (docs/PLAN_0.14.md, section 7.6).
        var sources = await db.Sources.AsNoTracking().Where(s => s.Market == code && s.Reader != UsShops.Reader).ToListAsync(ct);
        var codes = sources.ConvertAll(s => s.Code);
        var rows = await db.SourceDays.AsNoTracking().Where(d => d.Day >= from && d.Day <= today && codes.Contains(d.SourceCode)).ToListAsync(ct);
        var firstDay = await db.SourceDays.Where(d => codes.Contains(d.SourceCode)).MinAsync(d => (DateOnly?)d.Day, ct);
        var troubles = (await SourceEndpoints.TroublesAsync(db, code, today, ct)).ToDictionary(t => t.Code);
        var health = await db.SourceHealthAsync(now, ct);
        // Only shops have rounds; the shop plan is not loaded for the US market, where no site is slow.
        var rounds = code == MarketCodes.Georgia ? await shops.RoundsAsync(ct) : null;
        var cells = rows.ToLookup(r => r.SourceCode);

        var sites = sources.ConvertAll(s => new Site(
            s, troubles.TryGetValue(s.Code, out var t) ? t.Trouble : null, troubles.TryGetValue(s.Code, out var m) && m.Moved,
            health.TryGetValue(s.Code, out var h) && h.Health == SourceHealth.Error, rounds?.GetValueOrDefault(s.Code)?.Days > SlowDays,
            [.. cells[s.Code].OrderBy(r => r.Day).Select(r => new HealthCellDto(r.Day, r.Goods, r.Seen7d is { } seen ? SourceEndpoints.Pct(seen, r.Goods) : null, r.FailedRuns))]));
        bool Fits(Site s, string filter) => filter switch
        {
            "needsFix" => s.NeedsFix,
            "toDecide" => s.ToDecide,
            "needsYou" => s.Trouble is not null,
            "errors" => s.Error,
            "stopped" => s.Source.BlockedAt is not null,
            "slow" => s.Slow,
            _ => true,
        };
        var counts = new HealthCountsDto(sites.Count, sites.Count(s => Fits(s, "needsFix")), sites.Count(s => Fits(s, "toDecide")), sites.Count(s => Fits(s, "needsYou")),
            sites.Count(s => Fits(s, "errors")), sites.Count(s => Fits(s, "stopped")), sites.Count(s => Fits(s, "slow")));

        // The worst first: a fix, then a decision, then the lowest share of the newest row with goods; sites without goods last.
        var shown = sites.Where(s => Fits(s, choice))
            .OrderBy(s => s.NeedsFix ? 0 : s.ToDecide ? 1 : 2)
            .ThenBy(s => Newest(s)?.SharePct ?? decimal.MaxValue)
            .ThenByDescending(s => Newest(s)?.Goods ?? 0)
            .ThenBy(s => s.Source.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var pages = Math.Max(1, (shown.Count + PageSize - 1) / PageSize);
        var at = page ?? 1;

        var byDay = rows.ToLookup(r => r.Day);
        List<HealthDayDto> dayRows = [.. Enumerable.Range(0, period).Select(i =>
        {
            var (day, of) = (from.AddDays(i), byDay[from.AddDays(i)].ToList());
            // A row with goods that cannot tell its 7 days leaves the day without a share: it would rest on fewer goods than the day shows.
            var told = of.Any(r => r.Seen7d is not null) && of.All(r => r.Seen7d is not null || r.Goods == 0);
            var (goods, seen) = (of.Sum(r => r.Goods), told ? of.Sum(r => r.Seen7d ?? 0) : (int?)null);
            return new HealthDayDto(day, of.Count, goods, of.Sum(r => r.Seen2d), seen, seen is { } s ? SourceEndpoints.Pct(s, goods) : null, of.Sum(r => r.FailedRuns), of.Sum(r => r.Pages), of.Count > 0 ? of.Max(r => r.At) : null);
        })];
        var newest = dayRows.LastOrDefault(d => d.Sites > 0);
        var fix = sites.Where(s => s.NeedsFix).ToList();
        var history = await KindIndex.HistoryStartAsync(db, ct);

        return Results.Ok(new DashboardHealthDto(
            code, period, from, firstDay, history, history?.AddDays(UsualPriceDays), dayRows,
            new HealthNowDto(fix.Count, fix.Count(s => troubles[s.Source.Code].Since >= today.AddDays(-1)), sites.Count(s => s.ToDecide), counts.Errors,
                newest?.SharePct, newest?.Day, newest?.At),
            counts, choice, shown.Count,
            [.. shown.Skip((at - 1) * PageSize).Take(PageSize).Select(s => new HealthSiteDto(s.Source.Code, s.Source.Name, ActionOf(s), s.Trouble, s.Cells))],
            at, pages, now));
    }

    private static HealthCellDto? Newest(Site site) => site.Cells.LastOrDefault(c => c.Goods > 0);

    /// <summary>In the order of the health table of Settings, Sites (<c>SiteAction</c> in web/src/components/DataHealth.tsx).</summary>
    private static HealthAction ActionOf(Site site) => site switch
    {
        { Source.BlockedAt: not null } => site.Source.BlockedKind == StopKind.RateLimited ? HealthAction.Resume : HealthAction.SavePage,
        { Trouble: SiteTrouble.ReadRules } => HealthAction.ReadRules,
        { Trouble: SiteTrouble.NoRobots } => HealthAction.NoRobots,
        { Moved: true } => HealthAction.LeaveOut,
        { Trouble: SiteTrouble.PageChanged } => HealthAction.PageChanged,
        { Trouble: SiteTrouble.SoldOut } => HealthAction.SoldOut,
        { Trouble: not null } or { Error: true } => HealthAction.Wait,
        { Source: { Enabled: false, OffBecause: not null } } => HealthAction.SwitchOn,
        _ => HealthAction.Nothing,
    };
}
