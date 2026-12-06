using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Rules, the deals they found, and alerts.</summary>
internal static class RuleEndpoints
{
    public static void MapRules(this RouteGroupBuilder api)
    {
        api.MapGet("/rules", (AppDbContext db, CancellationToken ct) => ToDtosAsync(db, db.Rules, ct));

        api.MapPost("/rules", async (RuleInputDto input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var rule = new Rule { Name = "", CreatedAt = clock.GetUtcNow() };
            db.Add(rule);
            return await SaveAsync(rule, input, db, queue, ct) is { } problem
                ? problem
                : Results.Created($"/api/rules/{rule.Id}", (await ToDtosAsync(db, db.Rules.Where(r => r.Id == rule.Id), ct)).Single());
        });

        api.MapPut("/rules/{id:int}", async (int id, RuleInputDto input, AppDbContext db, JobQueue queue, CancellationToken ct) =>
        {
            if (await db.Rules.Include(r => r.FocusTargets).SingleOrDefaultAsync(r => r.Id == id, ct) is not { } rule)
                return Results.NotFound();
            return await SaveAsync(rule, input, db, queue, ct) ?? Results.Ok((await ToDtosAsync(db, db.Rules.Where(r => r.Id == id), ct)).Single());
        });

        // Hidden, not removed: its deals stay for analytics, and a calculation that is running can still save them.
        api.MapDelete("/rules/{id:int}", async (int id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            DateTimeOffset? now = clock.GetUtcNow();
            return await db.Rules.Where(r => r.Id == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.DeletedAt, now), ct) > 0
                ? Results.NoContent() : Results.NotFound();
        });

        api.MapGet("/deals", DealsAsync);

        api.MapPatch("/deals/{listingId:long}", async (long listingId, DealStatusInputDto input, AppDbContext db, CancellationToken ct) =>
            await db.DealsOfItems([listingId]).ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, input.Status), ct) > 0
                ? Results.NoContent() : Results.NotFound());

        api.MapGet("/alerts", async (AppDbContext db, int limit = 50, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Range(limit, 1, 500, "limit");
            return check.Failed
                ? check.Problem()
                // Messages about deals without reasons are from before v0.5: their text names amounts of the old rules.
                : Results.Ok((await db.Alerts.FromSql($"select * from alerts where kind <> 'Deal' or jsonb_array_length(reasons) > 0")
                    .AsNoTracking().Include(a => a.Listing).Include(a => a.ShopItem).OrderByDescending(a => a.Id).Take(limit).ToListAsync(ct)).Select(a => new AlertDto(
                    a.Id, a.CreatedAt, a.Kind, a.Channel, a.Status, a.StatusDetail, a.Code,
                    a.ListingId, a.Listing is null ? null : ListingName.Of(a.Listing), a.SourceCode, a.Reasons, a.Text, a.SentAt, a.ShopItem?.ProductId, a.FlipId)));
        });
    }

    private static async Task<IResult?> SaveAsync(Rule rule, RuleInputDto input, AppDbContext db, JobQueue queue, CancellationToken ct)
    {
        var check = new Validation();
        check.Name(input.Name, "name");
        check.Check(input.Conditions.Count is > 0 and <= 20, "conditions", "Add 1 to 20 conditions.");
        check.Check(input.Conditions.All(c => c is not null && IsComplete(c)), "conditions", "A condition needs a number above 0, a period or a seller.");
        if (check.Failed)
            return check.Problem();

        rule.Name = input.Name.Trim();
        rule.Match = input.Match;
        rule.Conditions = [.. input.Conditions];
        rule.Channel = input.Channel;
        rule.Enabled = input.Enabled;
        await db.SaveChangesAsync(ct);
        foreach (var target in rule.FocusTargets)
            queue.Add(new Job(JobKind.Evaluate, target.Id));
        return null;
    }

    private static bool IsComplete(RuleCondition c)
    {
        const decimal max = 1_000_000_000;
        return c.Signal switch
        {
            RuleSignal.BelowSiteEstimate or RuleSignal.GoodDeal => true,
            RuleSignal.SellerType => c.Seller is SellerType.Private or SellerType.Dealer,
            RuleSignal.BelowMarketPct or RuleSignal.BelowM2MedianPct => c.Value is > 0 and < 100,
            RuleSignal.PriceDropPct => c.Value is > 0 and < 100 && c.Days is > 0 and <= 365,
            RuleSignal.PriceDropCount => c.Value is >= 1 and <= 100 && c.Days is > 0 and <= 365,
            RuleSignal.FirstSeenWithinHours => c.Value is > 0 and <= 8760,
            _ => c.Value is > 0 and <= max,
        };
    }

    private static Task<List<RuleDto>> ToDtosAsync(AppDbContext db, IQueryable<Rule> rules, CancellationToken ct) =>
        rules.AsNoTracking().OrderBy(r => r.Id).Select(r => new RuleDto(
            r.Id, r.Name, r.Match, r.Conditions, r.Channel, r.Enabled, r.IsDefault,
            r.FocusTargets.OrderBy(t => t.Id).Select(t => t.Id).ToList(), db.Deals.Count(d => d.RuleId == r.Id))).ToListAsync(ct);

    /// <summary>What the watch list found and what can still be bought. Also what the number in the menu counts.</summary>
    public static IQueryable<Deal> CurrentDeals(this AppDbContext db) =>
        db.Deals.Where(d => d.Rule!.DeletedAt == null && d.FocusTarget!.DeletedAt == null && d.Listing!.Status == ListingStatus.Active);

    /// <summary>Of these listings and of every other post of the same items: a list shows only one of them.</summary>
    public static IQueryable<Deal> DealsOfItems(this AppDbContext db, IReadOnlyList<long> listingIds)
    {
        var items = db.Listings.Where(l => listingIds.Contains(l.Id) && l.DuplicateKey != null).Select(l => l.DuplicateKey);
        return db.Deals.Where(d => listingIds.Contains(d.ListingId) || items.Contains(d.Listing!.DuplicateKey));
    }

    private static async Task<IResult> DealsAsync(
        AppDbContext db, TimeProvider clock, string? status, string? category, int? focusTargetId, int days = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        check.Range(days, 1, 365, "days");
        check.Category(category);
        var wanted = check.Choice<DealStatus>(status, "status");
        if (check.Failed)
            return check.Problem();

        // New ones whatever their age, so that the list never shows less than the number in the menu.
        var since = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock).AddDays(1 - days));
        var deals = await db.CurrentDeals().AsNoTracking()
            .Include(d => d.Rule).Include(d => d.FocusTarget)
            .Include(d => d.Listing!.Group).Include(d => d.Listing!.Valuation)
            .Where(d => (d.FiredAt >= since || d.Status == DealStatus.New)
                && (category == null || d.Listing!.Category == category) && (focusTargetId == null || d.FocusTargetId == focusTargetId))
            .ToListAsync(ct);
        var items = deals.Select(d => d.Listing!.DuplicateKey).OfType<string>().Distinct().ToList();
        var copies = await db.Listings.Where(l => items.Contains(l.DuplicateKey!) && l.Status == ListingStatus.Active)
            .GroupBy(l => l.DuplicateKey!).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

        return Results.Ok(deals.GroupBy(d => d.Listing!.DuplicateKey ?? $"id:{d.ListingId}").Select(g => ToDto(g, copies.GetValueOrDefault(g.Key, 1)))
            .Where(d => wanted is null ? d.Status != DealStatus.Dismissed : d.Status == wanted)
            // Never by the amount: a mistake in an ad promises the highest profit.
            .OrderBy(d => d.Listing.Valuation?.Warnings.Contains(WarningCode.SuspiciousPrice) == true)
            .ThenBy(d => d.Status).ThenBy(d => d.Listing.Valuation?.Verdict != Verdict.Buy)
            .ThenByDescending(d => d.Listing.Valuation is { Verdict: Verdict.Buy } v ? v.Score?.Value : null)
            .ThenByDescending(d => d.Listing.Valuation?.BelowMarketPct).ThenByDescending(d => d.FiredAt)
            .ToList());
    }

    /// <summary>A new deal of an item that was dismissed earlier is shown again, without the dismissed ones.</summary>
    private static DealDto ToDto(IEnumerable<Deal> deals, int copies)
    {
        var all = deals.ToList();
        var status = all.Min(d => d.Status); // New, then Seen, then Dismissed
        var shown = all.Where(d => status == DealStatus.Dismissed || d.Status != DealStatus.Dismissed).OrderByDescending(d => d.FiredAt).ThenBy(d => d.Id).ToList();
        // The same choice as on the product page: the good one, else the cheapest.
        var best = shown.Select(d => d.Listing!).OrderByDescending(x => x.Valuation?.Verdict == Verdict.Buy).ThenBy(x => x.PriceGel ?? decimal.MaxValue).ThenBy(x => x.Id).First();
        return new DealDto(best.ToSummaryDto(copies), shown[0].FiredAt, status,
            [.. shown.Select(d => new DealHitDto(d.Id, d.RuleId, d.Rule!.Name, d.FocusTargetId, d.FocusTarget!.Name, d.FiredAt, d.PriceGel, d.Reasons))]);
    }
}
