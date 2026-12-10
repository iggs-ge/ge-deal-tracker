using System.Text;
using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GeDeals.Api.Endpoints;

/// <summary>Categories with their coverage, live check, CSV export (docs/TECHNICAL.md, section 8). Nothing here calls a site: the worker does.</summary>
internal static class CollectingEndpoints
{
    private const int HourlyByDefault = 60, ExportDays = 30;
    /// <summary>As for a check that was started (section 4.13).</summary>
    public static readonly TimeSpan ResultsLive = TimeSpan.FromHours(24);

    public static void MapCollecting(this RouteGroupBuilder api)
    {
        api.MapGet("/categories", async (AppDbContext db, TimeProvider clock, CancellationToken ct) => new CategoryTreeDto(
            (await db.AppSettingsAsync(ct)).RotationEnabled, await CategoryCoverage.LoadAsync(db, await CategoryTree.LoadAsync(db, ct), clock.GetUtcNow(), ct)));

        api.MapPut("/categories/{code}", async (string code, CategoryUpdateDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.CategoryNodes.Where(n => n.Code == code).ExecuteUpdateAsync(s => s.SetProperty(n => n.RotationEnabled, input.RotationEnabled), ct) == 0)
                return Results.NotFound();
            queue.Wake();
            return Results.Ok((await CategoryCoverage.LoadAsync(db, await CategoryTree.LoadAsync(db, ct), clock.GetUtcNow(), ct)).Single(n => n.Code == code));
        });

        api.MapPost("/live-checks/estimate", async (ProductQuery query, AppDbContext db, ILiveCheckService checks, CancellationToken ct) =>
        {
            var check = new Validation();
            FocusEndpoints.CheckQuery(check, await CategoryTree.LoadAsync(db, ct), query);
            return check.Failed ? check.Problem() : Results.Ok(await checks.EstimateAsync(Follows.Normalize(query), ct));
        });

        api.MapGet("/live-checks", async (AppDbContext db, TimeProvider clock, CancellationToken ct) =>
            (await Existing(db, clock).AsNoTracking().OrderByDescending(c => c.Id).ToListAsync(ct)).Select(c => c.ToDto()));

        api.MapPost("/live-checks", StartAsync);

        api.MapGet("/live-checks/{id:int}", async (int id, AppDbContext db, IProductService products, TimeProvider clock, CancellationToken ct) =>
            await Existing(db, clock).AnyAsync(c => c.Id == id, ct) && await products.GetLiveCheckResultAsync(id, ct) is { } result
                ? Results.Ok(result) : Results.NotFound());

        api.MapPost("/live-checks/{id:int}/stop", StopAsync);
        api.MapPost("/live-checks/{id:int}/keep", KeepAsync);

        api.MapGet("/export/{name}.csv", ExportAsync);
    }

    private static IQueryable<LiveCheck> Existing(AppDbContext db, TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        return db.LiveChecks.Where(c => c.ExpiresAt == null || c.ExpiresAt > now);
    }

    private static async Task<IResult> StartAsync(
        LiveCheckInputDto input, AppDbContext db, ILiveCheckService checks, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Name(input.Name, "name");
        check.RefreshMinutes(input.RefreshMinutes ?? HourlyByDefault);
        FocusEndpoints.CheckQuery(check, await CategoryTree.LoadAsync(db, ct), input.Query);
        if (check.Failed)
            return check.Problem();

        var query = Follows.Normalize(input.Query);
        var key = FocusFilters.Key(query.Filters);
        var same = (await db.LiveChecks.AsNoTracking()
                .Where(c => c.CategoryCode == query.CategoryCode && (c.Status == LiveCheckStatus.Queued || c.Status == LiveCheckStatus.Running) && !c.StopRequested)
                .OrderBy(c => c.Id).ToListAsync(ct)).FirstOrDefault(c => FocusFilters.Key(c.Filters) == key);
        if (same is not null)
            return Results.Ok(same.ToDto());
        if (!queue.ReadsSites)
            return Validation.Conflict("readingOff", "The app was started without reading any site.");
        if (!(await db.Settings.AsNoTracking().SingleAsync(ct)).Data.Markets.Contains(MarketCodes.Georgia))
            return Validation.Conflict("georgiaOff", "Georgia is switched off: no Georgian site is read.");
        var estimate = await checks.EstimateAsync(query, ct);
        if (estimate.Pages == 0)
            return Validation.Conflict("noSite", "No site can be read for this now.");

        var now = clock.GetUtcNow();
        var added = new LiveCheck
        {
            Name = input.Name.Trim(), CategoryCode = query.CategoryCode, Filters = new(query.Filters), Keep = input.Keep, Status = LiveCheckStatus.Queued, CreatedAt = now,
            SourceCodes = [.. estimate.Sites.Where(s => s.Pages > 0).Select(s => s.SourceCode)], PagesPlanned = estimate.Pages,
        };
        if (input.Keep == KeepMode.Follow)
        {
            added.RefreshMinutes = input.RefreshMinutes ?? HourlyByDefault;
            added.FocusTarget = await Follows.AddAsync(db, query, added.Name, added.RefreshMinutes.Value, input.Alerts, now, ct);
        }
        db.Add(added);
        await db.SaveChangesAsync(ct);
        queue.GiveWay();
        return Results.Created($"/api/live-checks/{added.Id}", added.ToDto());
    }

    private static async Task<IResult> StopAsync(int id, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        DateTimeOffset? now = clock.GetUtcNow();
        // One that has not begun is over at once. The worker looks at the other before every page.
        await db.LiveChecks.Where(c => c.Id == id && c.Status == LiveCheckStatus.Queued).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.Status, LiveCheckStatus.Stopped).SetProperty(c => c.StopRequested, true).SetProperty(c => c.FinishedAt, now)
            .SetProperty(c => c.ExpiresAt, c => c.Keep == KeepMode.Once ? now + ResultsLive : null), ct);
        await db.LiveChecks.Where(c => c.Id == id && c.Status == LiveCheckStatus.Running).ExecuteUpdateAsync(s => s.SetProperty(c => c.StopRequested, true), ct);
        return await Existing(db, clock).AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } check ? Results.Ok(check.ToDto()) : Results.NotFound();
    }

    private static async Task<IResult> KeepAsync(
        int id, KeepLiveCheckDto input, AppDbContext db, ILiveCheckService checks, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var validation = new Validation();
        validation.RefreshMinutes(input.RefreshMinutes);
        if (validation.Failed)
            return validation.Problem();
        if (await db.LiveChecks.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } check)
            return Results.NotFound();
        if (check.Status is LiveCheckStatus.Queued or LiveCheckStatus.Running)
            return Validation.Conflict("checkRunning", "The check is still running. Try again when it is done.");
        if (await checks.KeepAsync(id, input.RefreshMinutes, input.Alerts, ct) is null)
            return Validation.Conflict("resultsGone", "The results are no longer there. Check again.");
        // Its listings are in the history now and need advice. The target is evaluated with them.
        queue.Add(new Job(JobKind.Recompute, Category: (await CategoryTree.LoadAsync(db, ct)).Nodes[check.CategoryCode].Category));
        db.ChangeTracker.Clear();
        return Results.Ok((await db.LiveChecks.AsNoTracking().SingleAsync(c => c.Id == id, ct)).ToDto());
    }

    // ---- export ----

    private static async Task<IResult> ExportAsync(string name, DateOnly? from, DateOnly? to, string? category, bool? tracked, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (!AnalyticsViews.DayColumns.TryGetValue(name, out var day))
            return Results.NotFound();
        var check = new Validation();
        check.Category(category = string.IsNullOrEmpty(category) ? null : category);
        check.Check(category is null || !AnalyticsViews.ShopViews.Contains(name), "category", "Shops have other kinds. Save all of them.");
        check.Check(tracked != true || AnalyticsViews.ShopViews.Contains(name), "tracked", "Only goods of shops are followed.");
        var last = to ?? TbilisiTime.Today(clock);
        var first = from ?? last.AddDays(1 - ExportDays);
        check.Check(first <= last, "from", "The first day is after the last day.");
        if (check.Failed)
            return check.Problem();

        // COPY takes no parameters. The view and the category are from our own lists, and the days are days.
        var columns = await db.Database.SqlQuery<Column>(
            $"select column_name::text as name, data_type = 'text' as is_text from information_schema.columns where table_schema = {AnalyticsViews.Schema} and table_name = {name} order by ordinal_position")
            .ToListAsync(ct);
        var cells = columns.Select(c => c.IsText ? $"{Safe(c.Name)} as {c.Name}" : c.Name);
        var sql = $"copy (select {string.Join(", ", cells)} from {AnalyticsViews.Schema}.{name} where {day} between '{first:yyyy-MM-dd}' and '{last:yyyy-MM-dd}'"
            + (category is null ? "" : $" and category = '{category}'")
            + (tracked == true ? " and product_id in (select product_id from shop_targets)" : "") + $" order by {day}, 1) to stdout (format csv, header)";

        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        return Results.Stream(async stream =>
        {
            await db.Database.OpenConnectionAsync(ct);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(true)); // without the mark a spreadsheet shows no Georgian letters
            using var rows = await connection.BeginTextExportAsync(sql, ct);
            var buffer = new char[16 * 1024];
            while (await rows.ReadAsync(buffer, ct) is > 0 and var length)
                await writer.WriteAsync(buffer.AsMemory(0, length), ct);
        }, "text/csv; charset=utf-8", $"{name}_{first:yyyy-MM-dd}_{last:yyyy-MM-dd}.csv");

        // A spreadsheet would run a title that begins like a formula.
        static string Safe(string column) => $"case when {column} ~ '^[=+@-]' and {column} !~ '^[+-]?[0-9]+([.][0-9]+)?$' then '''' || {column} else {column} end";
    }

    private sealed record Column(string Name, bool IsText);
}
