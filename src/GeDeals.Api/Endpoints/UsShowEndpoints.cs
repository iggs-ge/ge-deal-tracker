using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// US shop prices on the screens (docs/PLAN_0.14.md, sections 7.3 and 9): the part "US shops" of a product page, the US shop lines under a search, "Same in
/// the USA?" for US shop items, and the landed cost of one item. Asking prices with their age; nothing here pairs by itself or writes.
/// </summary>
internal static class UsShowEndpoints
{
    private const int LongestQuery = 100;

    public static void MapUsShow(this RouteGroupBuilder api)
    {
        api.MapGet("/products/{id:long}/us-shops", async (long id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.ShopProducts.AnyAsync(p => p.Id == id, ct))
                return Results.NotFound();
            var now = await AbroadPairing.NowAsync(db, clock, ct);
            if (!now.Markets.Contains(MarketCodes.Usa))
                return Results.Ok(new UsShopBlockDto(false, now.Settings.UsShops.On, 0, [], 0, 0, now.Rate?.ValidFrom, []));
            return Results.Ok(await UsShopOffers.ProductAsync(db, now, id, ct));
        });

        api.MapGet("/search/us-shops", async (string? q, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(!string.IsNullOrWhiteSpace(q) && q.Trim().Length <= LongestQuery, "q", $"Words, at most {LongestQuery} characters.");
            if (check.Failed)
                return check.Problem();
            var now = await AbroadPairing.NowAsync(db, clock, ct);
            if (!now.Markets.Contains(MarketCodes.Usa))
                return Results.Ok(new UsShopFindDto(false, [], now.Rate?.ValidFrom));
            var held = await UsShopOffers.HoldAsync(db, now, await UsShopOffers.LikeAsync(db, q!, await UsShopOffers.HiddenAsync(db, now.Settings, ct), ct), ct);
            return Results.Ok(new UsShopFindDto(true, [.. held.Select(h => h.Dto)], now.Rate?.ValidFrom));
        });

        api.MapGet("/abroad/same/us-shops", async (long? after, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(after is null or >= 0, "after", "From 0.");
            if (check.Failed)
                return check.Problem();
            var now = await AbroadPairing.NowAsync(db, clock, ct);
            if (!now.Markets.Contains(MarketCodes.Usa))
                return Results.Ok(new UsShopPairsDto(false, [], null));
            return Results.Ok(await UsShopOffers.PairsAsync(db, now, after ?? 0, ct));
        });

        // The breakdown of one item for both uses, as for an offer of eBay (AbroadOfferEndpoints).
        api.MapGet("/us-items/{id:long}/landed", async (long id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.UsItems.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct) is not { } item)
                return Results.NotFound();
            var now = await AbroadPairing.NowAsync(db, clock, ct);
            if (!now.Markets.Contains(MarketCodes.Usa))
                return Validation.Conflict("marketOff", "Switch this market on first.");
            if (now.Rate is not { } rate)
                return Validation.Conflict("noRate", "No dollar rate yet: the National Bank's rate is read every 6 hours.");
            var name = await db.Sources.AsNoTracking().Where(s => s.Code == item.SourceCode).Select(s => s.Name).SingleOrDefaultAsync(ct) ?? item.SourceCode;
            var (offer, parcel, import) = (UsShopOffers.Offer(item, name), UsShopOffers.Parcel(item, now.Settings.Import), now.Settings.Import);
            return Results.Ok(new ImportCostDto(LandedCost.Of(offer, parcel, import, rate, now.Day, LandedUse.Resell)!,
                LandedCost.Of(offer, parcel, import, rate, now.Day, LandedUse.Own)!, import.TaxesFor));
        });
    }
}
