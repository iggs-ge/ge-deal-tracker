using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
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

/// <summary>Health, status, settings and catalog.</summary>
internal static class SystemEndpoints
{
    public static void MapSystem(this RouteGroupBuilder api)
    {
        api.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
            await db.Database.CanConnectAsync(ct)
                ? Results.Ok(new { status = "ok" })
                : Results.Json(new { status = "database unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable));
        api.MapGet("/status", StatusAsync);
        api.MapGet("/settings", (AppDbContext db, CancellationToken ct) => db.AppSettingsAsync(ct));
        api.MapPut("/settings", SaveSettingsAsync);
        api.MapGet("/catalog", CatalogAsync);
    }

    public static async Task<AppSettings> AppSettingsAsync(this AppDbContext db, CancellationToken ct) =>
        (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;

    private static async Task<StatusDto> StatusAsync(AppDbContext db, JobQueue queue, ShopBoard shops, IAlertService alerts, Backup backup, TimeProvider clock, IConfiguration configuration, CancellationToken ct)
    {
        var settings = await db.AppSettingsAsync(ct);
        var since = await db.ListingSnapshots.MinAsync(s => (DateTimeOffset?)s.SeenAt, ct);
        var history = since is null ? 0 : (int)(clock.GetUtcNow() - since.Value).TotalDays;
        var today = TbilisiTime.Today(clock);
        var rate = await db.ExchangeRates.Where(r => r.Currency == "USD" && r.ValidFrom <= today).OrderByDescending(r => r.ValidFrom).FirstOrDefaultAsync(ct);
        var restore = await db.BackupChecks.AsNoTracking().Where(c => c.Kind == BackupCheckKind.Restore).OrderByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        var copy = await BackupChecker.SecondCopyAsync(db, settings.BackupCopyFolder, ct);
        return new StatusDto(
            since, history, settings.MinHistoryDays, history < settings.MinHistoryDays ? DataState.Collecting : DataState.Ok,
            await db.Listings.CountAsync(ct), await db.Listings.Where(ListingStale.NotStale(db, clock.GetUtcNow())).CountAsync(l => l.Status == ListingStatus.Active, ct), await db.ListingSnapshots.CountAsync(ct),
            queue.Running?.Name ?? (shops.Busy.Count > 0 ? "shops" : null), queue.WaitingCount,
            rate?.GelPerUnit, rate?.ValidFrom,
            alerts.TelegramConnected,
            await db.Sources.Where(s => s.Enabled && s.BlockedAt != null && s.Reader == null && s.Look == null && !SourceCodes.Shops.Contains(s.Code)).OrderBy(s => s.Code).Select(s => s.Code).ToListAsync(ct),
            await db.Listings.MaxAsync(l => (DateTimeOffset?)l.FirstSeen, ct),
            await db.CurrentDeals().Where(d => d.Status == DealStatus.New).Select(d => d.Listing!.DuplicateKey ?? d.ListingId.ToString()).Distinct().CountAsync(ct),
            await db.Database.SqlQueryRaw<long>("select pg_database_size(current_database()) as \"Value\"").SingleAsync(ct),
            backup.LastAt, ServerMode.IsOn(configuration) ? "" : Path.Combine(ProjectPaths.Root, "extension"), queue.ReadsSites,
            await db.Alerts.CountAsync(a => a.Kind == AlertKind.ShopPrice && a.SeenAt == null, ct), await db.ShopItems.CountAsync(ct),
            restore?.At, restore?.Ok, copy.At, copy.Folder, rate is null ? null : AbroadHealthRules.DaysOld(rate.ValidFrom, today),
            ServerMode.IsOn(configuration));
    }

    private static async Task<IResult> SaveSettingsAsync(AppSettings input, AppDbContext db, JobQueue queue, IDisks disks, Backup backup, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        var before = await db.AppSettingsAsync(ct);
        // What goes to the phone is changed only through /api/telegram (docs/PLAN_0.13.md, section 7.3).
        // The status of the books only through /api/books/status (section 8.5).
        // US shops only through /api/settings/us-shops (docs/PLAN_0.14.md, section 9).
        input = input with { Phone = before.Phone, Books = before.Books, UsShops = before.UsShops };
        // A drive from the list, or the one that was chosen before, also while it is not connected.
        check.Check(input.BackupCopyFolder is null || input.BackupCopyFolder == before.BackupCopyFolder || disks.Drives(backup.Folder).Any(d => d.Root == input.BackupCopyFolder),
            "backupCopyFolder", "Choose a drive from the list.");
        check.Range(input.SweepPagesPerDay, 1, 200, "sweepPagesPerDay");
        check.Range(input.FocusMaxPages, 1, 20, "focusMaxPages");
        check.Range(input.FocusStopAfterUnchanged, 1, 365, "focusStopAfterUnchanged");
        check.Range(input.HeartbeatHours, 1, 365, "heartbeatHours");
        check.Range(input.DirectChecksPerSourcePerDay, 0, 200, "directChecksPerSourcePerDay");
        check.Range(input.DirectCheckAfterDays, 1, 365, "directCheckAfterDays");
        check.Range(input.MinComparables, 5, 100, "minComparables");
        check.Range(input.ComparableWindowDays, 1, 365, "comparableWindowDays");
        check.Range(input.MinHistoryDays, 1, 365, "minHistoryDays");
        check.Range(input.MinRemovedForResaleTime, 1, 365, "minRemovedForResaleTime");
        check.Range(input.FirstOfferPct, 0, 90, "firstOfferPct");
        check.Range(input.SuspiciousBelowPct, 0, 90, "suspiciousBelowPct");
        check.Range(input.MarginPct, 0, 90, "marginPct");
        check.Range(input.OldAdDays, 1, 365, "oldAdDays");
        check.Range(input.LiveCheckMaxPages, 1, 30, "liveCheckMaxPages");
        check.Range(input.TelegramMaxPerRun, 1, 365, "telegramMaxPerRun");
        // Markets and the approvals of sources abroad (docs/PLAN_0.11.md, section 4.5).
        check.Check(input.Markets.Count == input.Markets.Distinct().Count() && input.Markets.All(m => AbroadCatalog.Market(m) is not null), "markets", "Choose markets from the list.");
        check.Check(input.AbroadIdeaProducts is 0 or 25 or 50 or 100, "abroadIdeaProducts", "Choose 0, 25, 50 or 100.");
        var today = TbilisiTime.Today(clock);
        check.Check(input.Approvals.All(a => AbroadCatalog.Find(a.Key) is { NeedsApproval: true }
            && (a.Value.State == ApprovalState.Approved ? a.Value.On <= today : a.Value.On is null)), "approvals", "Choose the approval from the list, and the day it was approved, not after today.");
        CheckImport(check, input.Import);
        if (check.Failed)
            return check.Problem();

        (await db.Settings.SingleAsync(ct)).Data = input;
        await db.SaveChangesAsync(ct);
        // "Not applied" or "Applied, waiting" again: the source is not read any more (section 4.2).
        var notApproved = AbroadCatalog.Sources.Where(s => s.NeedsApproval && !AbroadCatalog.Approved(s.Code, input)).Select(s => s.Code).ToList();
        await db.Sources.Where(s => notApproved.Contains(s.Code) && s.Enabled).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false), ct);
        queue.Wake();
        // Neither a new drive of the second copy, the markets nor the import costs change any Georgian advice.
        var onlyThose = input != before
            && input with { BackupCopyFolder = before.BackupCopyFolder, Markets = before.Markets, AbroadIdeaProducts = before.AbroadIdeaProducts, Approvals = before.Approvals, Import = before.Import } == before;
        if (!onlyThose)
            queue.Add(new Job(JobKind.Valuation));
        return Results.Ok(input);
    }

    /// <summary>Import costs: every value from its list (docs/PLAN_0.11.md, section 5.1).</summary>
    private static void CheckImport(Validation check, ImportSettings import)
    {
        var other = import.Forwarder == ImportCatalog.OtherForwarder;
        check.Check(ImportCatalog.Forwarder(import.Forwarder) is not null, "import.forwarder", "Choose the forwarder from the list.");
        check.Check(other ? import.OtherUsdPerKg is { } perKg && ImportCatalog.PerKg.Contains(perKg) : import.OtherUsdPerKg is null,
            "import.otherUsdPerKg", "Choose the price per kg of your forwarder from the list.");
        check.Check(import.UsState is null or ImportCatalog.OtherState || ImportCatalog.TaxFreeStates.ContainsKey(import.UsState), "import.usState", "Choose the state from the list.");
        check.Check(ImportCatalog.SalesTaxPct.Contains(import.SalesTaxPct), "import.salesTaxPct", "Choose the sales tax from the list.");
        check.Check(ImportCatalog.ShippingUsd.Contains(import.UsShippingUsd), "import.usShippingUsd", "Choose the US shipping from the list.");
        check.Check(ImportCatalog.InsurancePct.Contains(import.InsurancePct), "import.insurancePct", "Choose the insurance from the list.");
        check.Check(import.Weights.All(w => ShopKinds.Find(w.Key) is not null && ImportCatalog.KgList.Contains(w.Value.Kg) && ImportCatalog.IsBox(w.Value.BoxCm)),
            "import.weights", "Choose the kind, the weight and the box from the lists.");
        check.Check(Enum.IsDefined(import.TaxesFor), "import.taxesFor", "Choose from the list.");
    }

    private static async Task<CatalogDto> CatalogAsync(AppDbContext db, CancellationToken ct)
    {
        var stored = (await db.CatalogOptions.AsNoTracking().ToListAsync(ct)).ToLookup(o => (o.Category, o.Field));

        // Fixed values have their own labels. The others come from the sites; two sites can offer the same value.
        List<OptionDto> Options(string category, FieldDef field) => field.Options is { } options
            ? [.. options.Select(o => new OptionDto(o.Value, o.Label, null))]
            : [.. stored[(category, field.Key)].DistinctBy(o => (o.Value.ToUpperInvariant(), o.ParentValue.ToUpperInvariant()))
                .Select(o => new OptionDto(o.Value, SearchText.Romanize(o.LabelEn ?? o.Value), o.ParentValue.Length > 0 ? o.ParentValue : null))
                .OrderBy(o => o.Label, StringComparer.OrdinalIgnoreCase)];

        // Sites that offer no list of cities still have listings in them.
        var cities = await db.Listings.Where(l => l.City != null && l.Status == ListingStatus.Active && l.DealType == DealType.Sale).Select(l => l.City!).Distinct().ToListAsync(ct);
        cities = [.. cities.OrderBy(SearchText.Romanize, StringComparer.OrdinalIgnoreCase)];
        List<OptionDto> CityOptions(string category, FieldDef field) =>
            Options(category, field) is { Count: > 0 } offered ? offered : [.. cities.Select(c => new OptionDto(c, SearchText.Romanize(c), null))];
        return new CatalogDto([.. CategoryCatalog.All.Select(c => new CategoryDto(c.Code, c.Label, c.Valued, c.SourceCodes,
            [.. c.Fields.Select(f => new FieldDto(f.Key, f.Type, f.Label, f.Segment, f.Unit, f.ParentKey, f.IncompleteOn ?? [],
                f.Key == "city" ? CityOptions(c.Code, f) : f.Type == FieldType.Multi ? Options(c.Code, f) : []))]))],
            cities);
    }
}
