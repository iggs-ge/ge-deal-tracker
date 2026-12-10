using GeDeals.Core.Abroad;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Abroad;

/// <summary>
/// An offer abroad as every page shows it: only while its licence allows, with its landed price in lari (docs/PLAN_0.11.md, sections 5.2, 6.3 and 6.5). Used
/// by the pages of offers and pairs and by the ideas, the budget and the niches from the USA, so that they all count one landed price.
/// </summary>
public static class AbroadShown
{
    /// <summary>The codes of the sources abroad, for the places that treat one of them in its own way.</summary>
    public const string Ebay = "ebay-us", BestBuy = "bestbuy";
    /// <summary>The words its licence asks for wherever its content is shown (developer.bestbuy.com/legal).</summary>
    public const string BestBuyWords = "Data from Best Buy";

    public static bool MayShow(AbroadOffer offer, DateTimeOffset now) => now < offer.ShowUntil && !(offer.EndsAt <= now);

    /// <summary>The newest National Bank USD rate of the day. Null: none yet.</summary>
    public static async Task<UsdRate?> RateAsync(AppDbContext db, DateOnly day, CancellationToken ct) =>
        await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == "USD" && r.ValidFrom <= day).OrderByDescending(r => r.ValidFrom)
            .Select(r => new UsdRate(r.GelPerUnit, r.ValidFrom)).FirstOrDefaultAsync(ct);

    public static async Task<Dictionary<int, AbroadSearch>> SearchesAsync(AppDbContext db, IEnumerable<AbroadOffer> offers, CancellationToken ct)
    {
        var ids = offers.Select(o => o.SearchId).OfType<int>().Distinct().ToList();
        return await db.AbroadSearches.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
    }

    /// <param name="pieces">One parcel of so many of it: the price, the shipping and the weight times so many.</param>
    public static LandedOffer Offer(AbroadOffer offer, int pieces = 1) =>
        new(offer.Price * pieces, offer.Shipping * pieces, AbroadCatalog.Find(offer.SourceCode)?.Name ?? offer.SourceCode, offer.DeliveryFrom, offer.DeliveryTo);

    /// <summary>The source's weight and box, else the owner's of its line, else his or our weight of its kind (section 5.2, step 1).</summary>
    public static LandedParcel Parcel(AbroadOffer offer, AbroadSearch? search, ImportSettings settings)
    {
        var kind = offer.KindCode ?? ShopKinds.Other;
        if (offer.WeightKg is { } kg)
            return new(kind, kg, offer.BoxCm?.Select(x => (decimal)x).ToList(), WeightFrom.Source);
        return LandedParcel.For(kind, settings, search?.WeightKg, search?.WeightKg is null ? null : search.BoxCm);
    }

    /// <summary>
    /// The parcel of so many pieces of one offer: so many times the weight, and a box so many times as high, so that the volume weight is so many times too.
    /// One parcel pays one state fee and one clearance (docs/PLAN_0.11.md, section 8.2).
    /// </summary>
    public static LandedParcel Times(LandedParcel parcel, int pieces) => pieces == 1 ? parcel
        : parcel with { Kg = parcel.Kg * pieces, BoxCm = parcel.BoxCm is [var l, var w, var h] ? [l, w, h * pieces] : parcel.BoxCm };

    public static AbroadOfferDto Line(AbroadOffer offer, AbroadSearch? search, ImportSettings settings, UsdRate? rate, DateOnly day)
    {
        var (landed, parcel) = (Offer(offer), Parcel(offer, search, settings));
        var resell = LandedCost.Of(landed, parcel, settings, rate, day, LandedUse.Resell);
        var own = LandedCost.Of(landed, parcel, settings, rate, day, LandedUse.Own);
        var info = AbroadCatalog.Find(offer.SourceCode);
        return new AbroadOfferDto(offer.Id, offer.SourceCode, info?.Name ?? offer.SourceCode, offer.Title, offer.Condition, offer.Price, offer.Shipping, offer.ReadAt,
            offer.ShowUntil, offer.Url, offer.KindCode, offer.KindCode is null ? null : ShopKinds.Find(offer.KindCode)?.Name, offer.SearchId, offer.SourceRank,
            resell?.TotalGel, own?.TotalGel, resell?.Estimates ?? 0, rate is null ? "No dollar rate yet" : resell?.Missing,
            offer.SourceCode == BestBuy ? BestBuyWords : null);
    }
}
