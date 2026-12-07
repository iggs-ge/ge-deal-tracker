using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

/// <summary>Mappings that more than one project needs.</summary>
public static class DtoMapper
{
    /// <summary>Load the listing with Include(x => x.Group) and Include(x => x.Valuation).</summary>
    /// <param name="staleSince">See <see cref="Catalog.ListingStale"/>.</param>
    public static ListingSummaryDto ToSummaryDto(this Listing x, int copies = 1, DateOnly? staleSince = null) => new(
        x.Id, x.SourceCode, x.Url, x.Title, x.Category, x.CategoryCode, x.DealType, x.SellerType,
        x.City, x.AreaM2, x.Attributes, x.Status,
        x.Price, x.Currency, x.PriceGel, x.PriceUsd,
        x.Category == Categories.RealEstate && x.PriceGel is not null && x.AreaM2 > 0
            ? Math.Round(x.PriceGel.Value / x.AreaM2.Value, 2) : null,
        x.Views, x.Promoted, x.FirstSeen, x.LastSeen, x.SavedAt == x.LastSeen ? x.SavedAt : null, x.SitePostedDate, copies, x.GroupId, x.Group?.Name, x.Valuation?.ToDto(), staleSince);

    public static ValuationDto ToDto(this ListingValuation v) => new(
        v.Verdict, v.NotEnoughReason, v.Confidence, v.Comparables, v.MarketPriceGel, v.MarketLowGel, v.MarketHighGel, v.BelowMarketPct,
        v.ExpectedResaleGel, v.RoomGel,
        v.CostsGel, v.CostsSet, v.NetProfitGel, v.TotalCostGel, v.MaxBuyGel, v.FirstOfferGel, v.RoiPct,
        v.Score is null ? null : new(v.Score.Value, v.RoiFactor ?? 0, v.SpeedFactor ?? 0, v.ConfidenceFactor ?? 0),
        v.Warnings);

    public static ProductSummaryDto ToDto(this Product p) => new(
        p.Id, p.Name, p.Category, p.CategoryCode, p.Filters, p.ActiveCount, p.GoodDealCount, p.CheckFirstCount, p.LowestPriceGel, p.LastSeen);

    public static LiveCheckDto ToDto(this LiveCheck c) => new(
        c.Id, new ProductQuery(c.CategoryCode, c.Filters), c.Name, c.Keep, c.Status, c.CreatedAt, c.StartedAt, c.FinishedAt, c.ExpiresAt,
        c.SourceCodes, c.CurrentSource, c.PagesPlanned, c.PagesRead, c.ListingsRead, c.NewCount, c.Problem, c.FocusTargetId);

    public static OwnPriceDto ToDto(this OwnPrice p) => new(
        p.Id, p.CategoryCode, p.Title, p.Attributes, p.City, p.AreaM2, p.Price, p.Currency, p.PriceGel, p.Sold, p.SeenOn, p.Place);

    public static MarketPointDto ToDto(this MarketPrice m) => new(
        m.Day, m.Basis, m.Comparables, m.MedianGel, m.MedianUsd, m.P25Gel, m.P75Gel, m.MedianPerM2Gel, m.P25PerM2Gel, m.P75PerM2Gel,
        m.ActiveCount, m.RemovedCount, m.DaysOnMarket, m.Confidence);
}
