using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// The offers abroad that may be shown, and the landed price of one (docs/PLAN_0.11.md, sections 5.4, 6.3 and 6.5). Only from the owner's searches; an offer
/// older than its source allows is not shown at all, and no average or lowest US price is ever worked out.
/// </summary>
internal static class AbroadOfferEndpoints
{
    private const int PageSize = 50, LongestQuery = 100;

    public static void MapAbroadOffers(this RouteGroupBuilder api)
    {
        api.MapGet("/abroad/offers", OffersAsync);
        api.MapGet("/abroad/offers/{id:long}/landed", LandedAsync);
    }

    private static async Task<IResult> OffersAsync(
        AppDbContext db, TimeProvider clock, long? productId, int? searchId, string? q, string? kind, int? page, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(page is null or >= 1, "page", "From 1.");
        check.Check(kind is null || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
        check.Check(q is null || q.Trim().Length <= LongestQuery, "q", $"At most {LongestQuery} characters.");
        if (check.Failed)
            return check.Problem();

        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;
        var markets = AbroadCatalog.Markets.Where(m => !m.Home && settings.Markets.Contains(m.Code)).Select(m => m.Code).ToList();
        var now = clock.GetUtcNow();
        var day = TbilisiTime.DayOf(now);
        var rate = await AbroadShown.RateAsync(db, day, ct);
        var offers = db.AbroadOffers.AsNoTracking().Where(o => markets.Contains(o.Market));
        if (productId is { } product)
            offers = offers.Where(o => db.AbroadSearches.Any(s => s.Id == o.SearchId && s.ProductId == product));
        if (searchId is { } search)
            offers = offers.Where(o => o.SearchId == search);
        if (kind is not null)
        {
            var kinds = ShopKinds.WithDescendants(kind).ToList();
            offers = offers.Where(o => o.KindCode != null && kinds.Contains(o.KindCode));
        }
        foreach (var word in (q ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(8))
        {
            var pattern = "%" + word.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            offers = offers.Where(o => EF.Functions.ILike(o.Title, pattern));
        }
        var held = await offers.ToListAsync(ct);
        var shown = held.Where(o => AbroadShown.MayShow(o, now)).ToList();
        var searches = await AbroadShown.SearchesAsync(db, shown, ct);
        var lines = shown.Select(o => AbroadShown.Line(o, searches.GetValueOrDefault(o.SearchId ?? 0), settings.Import, rate, day)).ToList();
        // Best Buy may be sorted: the cheapest landed first. eBay never: its own order, line by line (docs/PLAN_0.11.md, section 7.3).
        var ordered = AbroadCatalog.Sources.OrderBy(s => s.Code == AbroadShown.Ebay).SelectMany(s => s.Code == AbroadShown.Ebay
            ? lines.Where(l => l.Source == s.Code).OrderBy(l => l.SearchId ?? 0).ThenBy(l => l.Rank ?? int.MaxValue).ThenBy(l => l.Id)
            : lines.Where(l => l.Source == s.Code).OrderBy(l => l.LandedResellGel ?? decimal.MaxValue).ThenBy(l => l.Id)).ToList();
        var number = page ?? 1;
        return Results.Ok(new AbroadOffersDto(markets.Count > 0, [.. ordered.Skip((number - 1) * PageSize).Take(PageSize)], ordered.Count, number, PageSize,
            held.Count, held.Count - shown.Count, rate?.ValidFrom));
    }

    /// <summary>The breakdown of one offer for both uses. An offer that may not be shown any more has no price here either.</summary>
    private static async Task<IResult> LandedAsync(long id, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (await db.AbroadOffers.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, ct) is not { } offer)
            return Results.NotFound();
        var now = clock.GetUtcNow();
        var info = AbroadCatalog.Find(offer.SourceCode);
        if (!AbroadShown.MayShow(offer, now))
            return Validation.Conflict("tooOld", offer.EndsAt <= now ? $"It has ended on {info?.Name ?? offer.SourceCode}."
                : $"Older than {info?.ShownHours ?? 0} hours: {info?.Name ?? offer.SourceCode} does not allow us to show it.");
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;
        if (!settings.Markets.Contains(offer.Market))
            return Validation.Conflict("marketOff", "Switch this market on first.");
        var day = TbilisiTime.DayOf(now);
        if (await AbroadShown.RateAsync(db, day, ct) is not { } rate)
            return Validation.Conflict("noRate", "No dollar rate yet: the National Bank's rate is read every 6 hours.");
        var search = (await AbroadShown.SearchesAsync(db, [offer], ct)).GetValueOrDefault(offer.SearchId ?? 0);
        var (landed, parcel) = (AbroadShown.Offer(offer), AbroadShown.Parcel(offer, search, settings.Import));
        return Results.Ok(new ImportCostDto(LandedCost.Of(landed, parcel, settings.Import, rate, day, LandedUse.Resell)!,
            LandedCost.Of(landed, parcel, settings.Import, rate, day, LandedUse.Own)!, settings.Import.TaxesFor));
    }
}
