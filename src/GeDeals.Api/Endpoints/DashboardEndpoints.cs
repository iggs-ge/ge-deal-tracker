using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation;
using GeDeals.Valuation.Abroad;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>The dashboards of version 0.12 (docs/PLAN_0.12.md, section 13).</summary>
internal static class DashboardEndpoints
{
    public static void MapDashboards(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboards/today", TodayAsync);
        api.MapGet("/dashboards/money", MoneyAsync);
        api.MapGet("/dashboards/usa", UsaAsync);
        api.MapMarketDashboards();
        api.MapHealthDashboard();
    }

    /// <summary>
    /// The tiles of Home and the data line of the menu (docs/PLAN_0.12.md, sections 5.1 and 5.2). Four small questions, never /data/health or /shops/home.
    /// The changes come from the table of the job <c>Changes</c> (section 9.1), counted as Biggest changes of 1 day counts them at first, so the tile's
    /// number is the number of rows its link opens; until the job has run they are zero with no <c>asOf</c>, and the tile says they are not counted yet.
    /// </summary>
    private static async Task<DashboardTodayDto> TodayAsync(AppDbContext db, NetsLoads loads, IShopViewService view, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var (_, changes) = MarketDashboards.Totals(await MarketDashboards.SharedNetsAsync(db, loads, today.AddDays(-1), null, today, ct), checkFirst: false, offers: false);
        var money = FlipResults.ToDto(await db.Flips.AsNoTracking().ToListAsync(ct), today).Summary;
        var sites = await SourceEndpoints.TroublesAsync(db, MarketCodes.Georgia, today, ct);
        var fix = sites.FindAll(s => !SourceEndpoints.IsToDecide(s.Trouble));
        return new(
            new TodayChangesDto(changes.Down, changes.Up, changes.Offers, today.AddDays(-1), await MarketDashboards.AsOfAsync(db, queue, ct)),
            MyListCounts.Of(await view.GetTargetsAsync(null, ct)),
            new TodayMoneyDto(money.OpenCount, money.SoldCount, money.InvestedOpenGel, money.RealProfitGel),
            new TodayDataDto(fix.Count, fix.Count(s => s.Since >= today.AddDays(-1)), sites.Count - fix.Count, today),
            clock.GetUtcNow());
    }

    /// <summary>
    /// My money (docs/PLAN_0.12.md, section 10): the flips as My purchases shows them, with the facts of Hold or sell, against the money given to Spend my
    /// budget. <paramref name="days"/>: 30, 90 or all (the default); it limits the result and its points only.
    /// </summary>
    private static async Task<IResult> MoneyAsync(string? days, AppDbContext db, IFlipService flips, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(days is null or "" or "all" or "30" or "90", "days", "Choose 30, 90 or all.");
        if (check.Failed)
            return check.Problem();
        var given = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.Niches.Money;
        var costsSet = (await db.CostProfiles.AsNoTracking().Where(p => p.CostsSet).Select(p => p.Category).ToListAsync(ct)).ToHashSet();
        int? period = days switch { "30" => 30, "90" => 90, _ => null };
        return Results.Ok(MoneyBoard.Of(await flips.ListAsync(ct), given, costsSet, TbilisiTime.Today(clock), period, clock.GetUtcNow()));
    }

    /// <summary>
    /// USA vs Georgia (docs/PLAN_0.12.md, section 12): a live snapshot of the short copies of eBay, with eBay's switch and key so that the empty state can say
    /// what is missing. <paramref name="use"/>: resell (the default) or own; <paramref name="kind"/>: a kind code.
    /// </summary>
    private static async Task<IResult> UsaAsync(string? use, string? kind, int? page, AppDbContext db, KeyStore keys, IImportService import, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(use is null or "" or "resell" or "own", "use", "Choose resell or own.");
        check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
        check.Check(page is null or >= 1, "page", "A page is 1 or more.");
        if (check.Failed)
            return check.Problem();
        const string code = AbroadShown.Ebay;
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;
        var row = await db.Sources.AsNoTracking().SingleAsync(s => s.Code == code, ct);
        var ebay = new UsaEbayDto(row.Enabled && row.BlockedAt is null, AbroadCatalog.KeyState(row, settings, keys.IsSet(code)));
        var query = new UsaQuery(use == "own" ? LandedUse.Own : LandedUse.Resell, string.IsNullOrEmpty(kind) ? null : kind, page ?? 1);
        return Results.Ok(await import.GetBoardAsync(query, ebay, ct));
    }
}
