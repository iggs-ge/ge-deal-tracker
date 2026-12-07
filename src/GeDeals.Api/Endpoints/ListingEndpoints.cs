using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Explore and listing detail.</summary>
internal static class ListingEndpoints
{
    private const int ComparablesShown = 20;

    private sealed record ListingQuery(
        string? Q, string? Source, string? Category, string? CategoryCode, string? DealType, string? Status, string? City, string? SellerType,
        decimal? PriceMin, decimal? PriceMax, int? FocusTargetId, int? GroupId, string? Sort, int Page = 1, int PageSize = 50);

    public static void MapListings(this RouteGroupBuilder api)
    {
        api.MapGet("/listings", SearchAsync);
        api.MapGet("/listings/{id:long}", DetailAsync);
    }

    private static async Task<IResult> SearchAsync([AsParameters] ListingQuery query, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Page(query.Page, query.PageSize);
        check.Category(query.Category);
        check.OptionalText(query.Q, "q");
        check.OptionalText(query.City, "city");
        var places = await check.NodeAsync(db, query.CategoryCode, "categoryCode", ct); // also one with different kinds below it
        check.Check(string.IsNullOrEmpty(query.Source) || await db.Sources.AnyAsync(s => s.Code == query.Source, ct), "source", "This site does not exist.");
        ListingStatus? status = query.Status == "all" ? null : check.Choice<ListingStatus>(query.Status, "status") ?? ListingStatus.Active;
        var dealType = check.Choice<DealType>(query.DealType, "dealType") ?? DealType.Sale;
        var seller = check.Choice<SellerType>(query.SellerType, "sellerType");

        var found = db.Listings.AsNoTracking().Where(l => l.DealType == dealType);
        if (status is not null)
            found = found.Where(l => l.Status == status);
        foreach (var word in SearchText.Words(query.Q))
            found = found.Where(l => l.SearchText.Contains(word));
        if (places is not null)
            found = found.Where(l => places.Contains(l.CategoryCode!));
        if (query.Source is { Length: > 0 })
            found = found.Where(l => l.SourceCode == query.Source);
        if (query.Category is not null)
            found = found.Where(l => l.Category == query.Category);
        if (query.City is { Length: > 0 })
            found = found.Where(l => l.City == query.City);
        if (seller is not null)
            found = found.Where(l => l.SellerType == seller);
        if (query.PriceMin is not null)
            found = found.Where(l => l.PriceGel >= query.PriceMin);
        if (query.PriceMax is not null)
            found = found.Where(l => l.PriceGel <= query.PriceMax);
        if (query.GroupId is not null)
            found = found.Where(l => l.GroupId == query.GroupId);
        if (query.FocusTargetId is not null)
            found = found.Where(l => db.FocusMatches.Any(m => m.FocusTargetId == query.FocusTargetId && m.ListingId == l.Id));

        // One row per item: what can still be bought, then the cheapest post of it.
        var items = found.Where(l => l.DuplicateKey == null || !found.Any(o => o.DuplicateKey == l.DuplicateKey
            && (o.Status == ListingStatus.Active && l.Status != ListingStatus.Active
                || (o.Status == ListingStatus.Active) == (l.Status == ListingStatus.Active)
                    && (o.PriceGel < l.PriceGel || o.PriceGel != null && l.PriceGel == null || (o.PriceGel == l.PriceGel || o.PriceGel == null && l.PriceGel == null) && o.Id < l.Id))));

        // PostgreSQL puts nulls first when sorting down, so they are moved to the end explicitly.
        IOrderedQueryable<Listing>? sorted = query.Sort switch
        {
            null or "newest" => items.OrderByDescending(l => l.FirstSeen),
            "priceAsc" => items.OrderBy(l => l.PriceGel == null).ThenBy(l => l.PriceGel),
            "priceDesc" => items.OrderBy(l => l.PriceGel == null).ThenByDescending(l => l.PriceGel),
            "score" => items.OrderBy(l => l.Valuation!.Score == null).ThenByDescending(l => l.Valuation!.Score),
            // Suspicious prices have a profit but no score: they must not lead the list.
            "profit" => items.OrderBy(l => l.Valuation!.Score == null).ThenBy(l => l.Valuation!.NetProfitGel == null)
                .ThenByDescending(l => l.Valuation!.NetProfitGel),
            "views" => items.OrderBy(l => l.Views == null).ThenByDescending(l => l.Views),
            _ => null,
        };
        check.Check(sorted is not null, "sort", "This order does not exist.");
        if (check.Failed)
            return check.Problem();

        var page = await sorted!.ThenByDescending(l => l.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Include(l => l.Group).Include(l => l.Valuation).ToListAsync(ct);
        var shown = page.Select(l => l.DuplicateKey).OfType<string>().Distinct().ToList();
        var copies = await found.Where(l => shown.Contains(l.DuplicateKey!)).GroupBy(l => l.DuplicateKey!)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        // The same number as of "items", without looking for the copies of every listing again.
        var total = await found.CountAsync(l => l.DuplicateKey == null, ct) + await found.Where(l => l.DuplicateKey != null).Select(l => l.DuplicateKey).Distinct().CountAsync(ct);
        var (stopped, now) = (await ListingStale.StoppedAsync(db, ct), clock.GetUtcNow());
        return Results.Ok(new PagedDto<ListingSummaryDto>(
            [.. page.Select(l => l.ToSummaryDto(l.DuplicateKey is null ? 1 : copies.GetValueOrDefault(l.DuplicateKey, 1), ListingStale.Since(l, stopped, now)))], total, query.Page, query.PageSize));
    }

    private static async Task<IResult> DetailAsync(long id, AppDbContext db, IAdvisorService advisor, IEvidenceService evidence, TimeProvider clock, CancellationToken ct)
    {
        var listings = db.Listings.AsNoTracking().Include(l => l.Group).Include(l => l.Valuation);
        var listing = await listings.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (listing is null || await advisor.GetBuyPlanAsync(id, ct) is not { } plan)
            return Results.NotFound();
        var snapshots = await db.ListingSnapshots.AsNoTracking().Where(s => s.ListingId == id).OrderBy(s => s.SeenAt).ThenBy(s => s.Id)
            .Select(s => new SnapshotDto(s.SeenAt, s.Reason, s.Status, s.Price, s.Currency, s.PriceGel, s.PriceUsd, s.Views, s.Promoted)).ToListAsync(ct);
        var market = await db.MarketPrices.AsNoTracking().Where(m => m.GroupId == listing.GroupId).OrderByDescending(m => m.Day).FirstOrDefaultAsync(ct);
        var duplicates = listing.DuplicateKey is null ? []
            : await listings.Where(l => l.DuplicateKey == listing.DuplicateKey && l.Id != id).OrderByDescending(l => l.LastSeen).ToListAsync(ct);
        var (stopped, now) = (await ListingStale.StoppedAsync(db, ct), clock.GetUtcNow());
        var hasEstimate = listing.SiteEstimateGel is not null || listing.SiteEstimateMinGel is not null || listing.SiteEstimateMaxGel is not null;
        return Results.Ok(new ListingDetailDto(
            listing.ToSummaryDto(1 + duplicates.Count(l => l.Status == ListingStatus.Active), ListingStale.Since(listing, stopped, now)), listing.Vin, listing.SiteOrderDate, listing.SitePostedDate, listing.RemovedAt,
            hasEstimate ? new SiteEstimateDto(listing.SiteEstimateGel, listing.SiteEstimateMinGel, listing.SiteEstimateMaxGel) : null,
            snapshots, market?.ToDto(), plan,
            await advisor.GetComparablesAsync(id, ComparablesShown, ct), [.. duplicates.Select(l => l.ToSummaryDto(1, ListingStale.Since(l, stopped, now)))],
            await db.ListingVersions.AsNoTracking().Where(v => v.ListingId == id).OrderBy(v => v.SeenAt).ThenBy(v => v.Id)
                .Select(v => new ListingVersionDto(v.SeenAt, v.Title, v.Category, v.CategoryCode, v.SellerType, v.City, v.AreaM2, v.Attributes)).ToListAsync(ct),
            await evidence.ForListingAsync(id, ct), await evidence.ChecklistAsync(id, null, ct),
            await db.Flips.Where(f => f.ListingId == id).OrderByDescending(f => f.Id).Select(f => (int?)f.Id).FirstOrDefaultAsync(ct)));
    }
}
