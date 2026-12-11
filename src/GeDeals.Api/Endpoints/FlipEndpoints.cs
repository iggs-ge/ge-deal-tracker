using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>My flips and cost profiles.</summary>
internal static class FlipEndpoints
{
    private const int MaxNotes = 2000, MaxCosts = 50, MaxPieces = 10_000;

    public static void MapFlips(this RouteGroupBuilder api)
    {
        api.MapGet("/cost-profiles", async (AppDbContext db, CancellationToken ct) =>
        {
            var order = CategoryCatalog.All.Select(c => c.Code).ToList();
            return (await db.CostProfiles.AsNoTracking().ToListAsync(ct)).OrderBy(p => order.IndexOf(p.Category)).Select(ToDto).ToList();
        });
        api.MapPut("/cost-profiles/{category}", SaveProfileAsync);

        api.MapGet("/flips", (IFlipService flips, CancellationToken ct) => flips.ListAsync(ct));

        api.MapPost("/flips", async (FlipInputDto input, AppDbContext db, IFlipService flips, IShopTargetService targets, TimeProvider clock, CancellationToken ct) =>
        {
            var check = await CheckAsync(input, db, TbilisiTime.Today(clock), ct);
            var listing = input.ListingId is null ? null
                : await db.Listings.AsNoTracking().Include(l => l.Valuation).SingleOrDefaultAsync(l => l.Id == input.ListingId, ct);
            check.Check(input.ListingId is null || listing is not null, "listingId", "This listing does not exist.");
            if (check.Failed)
                return check.Problem();

            var flip = new Flip
            {
                Title = "", Category = "", ListingId = listing?.Id, CreatedAt = clock.GetUtcNow(),
                MarketPriceAtBuyGel = listing?.Valuation?.MarketPriceGel,
                ExpectedResaleGel = listing?.Valuation?.ExpectedResaleGel,
                ExpectedProfitGel = listing?.Valuation?.NetProfitGel, Evidence = input.Evidence,
            };
            Apply(flip, input);
            db.Add(flip);
            await db.SaveChangesAsync(ct);
            if (input.Track)
                await TrackAsync(flip, db, targets, clock, ct);
            return Results.Created($"/api/flips/{flip.Id}", await ToDtoAsync(flip, flips, ct));
        });

        api.MapPut("/flips/{id:int}", async (int id, FlipInputDto input, AppDbContext db, IFlipService flips, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Flips.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } flip)
                return Results.NotFound();
            // Single sales decide what was sold, and the dialog of the purchase knows nothing of them.
            if (flip.Sales.Count > 0)
                input = input with { SellPriceGel = null, SoldAt = null, SoldWhere = null };
            var check = await CheckAsync(input, db, TbilisiTime.Today(clock), ct);
            check.Check(input.Pieces >= flip.Sales.Sum(s => s.Pieces), "pieces", "You have sold more than that.");
            check.Check(flip.Sales.Count == 0 || !input.Planned, "planned", "Some of it was sold, so it is no plan.");
            check.Check(flip.Sales.All(s => s.Day >= input.BoughtAt), "boughtAt", "The first sale was before this day.");
            if (check.Failed)
                return check.Problem();
            Apply(flip, input);
            SetSold(flip);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ToDtoAsync(flip, flips, ct));
        });

        api.MapPost("/flips/{id:int}/buy", async (int id, FlipBuyInputDto input, AppDbContext db, IFlipService flips, IShopTargetService targets, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Flips.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } flip)
                return Results.NotFound();
            if (!flip.Planned)
                return Validation.Conflict("notPlanned", "This was bought already.");
            var check = new Validation();
            check.Amount(input.BuyPriceGel, "buyPriceGel");
            check.OptionalText(input.Where, "where");
            check.Check(input.Day.Year >= 2000 && input.Day <= TbilisiTime.Today(clock), "day", "Enter the day when you bought it.");
            if (check.Failed)
                return check.Problem();
            (flip.Planned, flip.BoughtAt, flip.BuyPriceGel, flip.BoughtWhere) = (false, input.Day, input.BuyPriceGel ?? flip.BuyPriceGel, input.Where ?? flip.BoughtWhere);
            await db.SaveChangesAsync(ct);
            if (input.Track)
                await TrackAsync(flip, db, targets, clock, ct);
            return Results.Ok(await ToDtoAsync(flip, flips, ct));
        });

        api.MapPost("/flips/{id:int}/sales", async (int id, FlipSaleInputDto input, AppDbContext db, IFlipService flips, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Flips.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } flip)
                return Results.NotFound();
            var check = new Validation();
            check.Check(!flip.Planned, "day", "This is a plan. Say first that you bought it.");
            check.Check(input.Day >= flip.BoughtAt && input.Day <= TbilisiTime.Today(clock), "day", "Enter a day from the purchase until today.");
            check.Check(input.Pieces >= 1 && input.Pieces <= FlipResults.PiecesLeft(flip), "pieces", $"Enter how many you sold. {FlipResults.PiecesLeft(flip)} are left.");
            check.Amount(input.AmountGel, "amountGel");
            check.OptionalText(input.Where, "where");
            if (check.Failed)
                return check.Problem();
            flip.Sales = [.. flip.Sales, new(input.Day, input.Pieces, input.AmountGel, input.Where)];
            SetSold(flip);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ToDtoAsync(flip, flips, ct));
        });

        api.MapDelete("/flips/{id:int}/sales/{index:int}", async (int id, int index, AppDbContext db, IFlipService flips, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Flips.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } flip || index < 0 || index >= flip.Sales.Count)
                return Results.NotFound();
            flip.Sales = [.. flip.Sales.Where((_, i) => i != index)];
            (flip.SellPriceGel, flip.SoldAt, flip.SoldWhere) = (null, null, null);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ToDtoAsync(flip, flips, ct));
        });

        // With receipts only after a yes to deleting them too (docs/PLAN_0.13.md, section 8.2).
        api.MapDelete("/flips/{id:int}", async (int id, bool? withReceipts, AppDbContext db, Books.ReceiptStore store, CancellationToken ct) =>
            !await db.Flips.AnyAsync(f => f.Id == id, ct) ? Results.NotFound()
                : await BooksEndpoints.DeleteWithReceiptsAsync(db, store, db.Receipts.Where(r => r.FlipId == id), withReceipts == true, () => db.Flips.Where(f => f.Id == id).ExecuteDeleteAsync(ct), ct));
    }

    private static async Task<FlipDto> ToDtoAsync(Flip flip, IFlipService flips, CancellationToken ct) => (await flips.OneAsync(flip.Id, ct))!;

    private static async Task TrackAsync(Flip flip, AppDbContext db, IShopTargetService targets, TimeProvider clock, CancellationToken ct)
    {
        if (flip.ShopProductId is { } id)
            await ShopEndpoints.TrackAsync(id, db, targets, clock, ct);
    }

    /// <summary>For exports, and for everything that asks whether it is sold. Results are always worked out from the single sales.</summary>
    private static void SetSold(Flip flip)
    {
        if (flip.Sales.Count == 0)
            return;
        (flip.SellPriceGel, flip.SoldAt, flip.SoldWhere) = (null, null, null);
        if (FlipResults.PiecesLeft(flip) == 0 && flip.Sales.MaxBy(s => s.Day) is { } last)
            (flip.SellPriceGel, flip.SoldAt, flip.SoldWhere) = (flip.Sales.Sum(s => s.AmountGel), last.Day, last.Where);
    }

    internal static void CheckPieces(Validation check, int pieces, decimal? feePct, decimal? hoped)
    {
        check.Range(pieces, 1, MaxPieces, "pieces");
        check.Range(feePct, 0, ResaleMath.HighestFeePct, "sellingFeePct");
        check.Amount(hoped, "hopedPriceGel");
    }

    private static CostProfileDto ToDto(CostProfile p) => new(p.Category, p.Costs, p.CostsSet, p.NegotiationPct, p.MinProfitGel);

    private static async Task<IResult> SaveProfileAsync(string category, CostProfileInputDto input, AppDbContext db, JobQueue queue, CancellationToken ct)
    {
        if (await db.CostProfiles.SingleOrDefaultAsync(p => p.Category == category, ct) is not { } profile)
            return Results.NotFound();
        var check = new Validation();
        check.Range(input.NegotiationPct, 0, 90, "negotiationPct");
        check.Amount(input.MinProfitGel, "minProfitGel");
        ItemInput.Costs(check, input.Costs, category);
        if (check.Failed)
            return check.Problem();

        (profile.Costs, profile.CostsSet, profile.NegotiationPct, profile.MinProfitGel) = ([.. input.Costs], true, input.NegotiationPct, input.MinProfitGel);
        await db.SaveChangesAsync(ct);
        queue.Add(new Job(JobKind.Valuation, Category: category));
        return Results.Ok(ToDto(profile));
    }

    private static async Task<Validation> CheckAsync(FlipInputDto input, AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var check = new Validation();
        CheckPieces(check, input.Pieces, input.SellingFeePct, input.HopedPriceGel);
        check.Check(!(input.SellBy < input.BoughtAt), "sellBy", "The day of the sale is before the purchase.");
        check.Check(input.ShopProductId is null || await db.ShopProducts.AnyAsync(p => p.Id == input.ShopProductId, ct), "shopProductId", "This product does not exist.");
        check.Amount(input.Evidence?.AmountGel, "evidence");
        check.OptionalText(input.Evidence?.Source, "evidence");
        check.OptionalText(input.Evidence?.Mix, "evidence");
        check.Check(input.Evidence?.Exit is null or "shop" or "secondHand", "evidence", "Where it is sold: shop or secondHand.");
        check.Check(input.Evidence?.Niche is null || await db.Niches.AnyAsync(n => n.Key == input.Evidence.Niche, ct), "evidence", "This niche does not exist.");
        check.Check(!input.Planned || (input.SellPriceGel, input.SoldAt) is (null, null), "soldAt", "What is only planned cannot be sold.");
        check.Name(input.Title, "title");
        check.Category(input.Category);
        check.Amount(input.BuyPriceGel, "buyPriceGel");
        check.Amount(input.SellPriceGel, "sellPriceGel");
        check.OptionalText(input.BoughtWhere, "boughtWhere");
        check.OptionalText(input.SoldWhere, "soldWhere");
        check.OptionalText(input.Notes, "notes", MaxNotes);
        if (check.Check(input.ActualCosts.Count <= MaxCosts && input.ActualCosts.All(c => c is not null), "actualCosts", $"Use up to {MaxCosts} costs."))
            foreach (var cost in input.ActualCosts)
            {
                check.Name(cost.Name, "actualCosts");
                check.Amount(cost.AmountGel, "actualCosts");
            }
        check.Check(input.BoughtAt.Year >= 2000 && (input.BoughtAt <= today || (input.Planned && input.BoughtAt <= today.AddYears(2))), "boughtAt", "Enter the day when you bought it.");
        check.Check(!(input.SoldAt > today), "soldAt", "The sale cannot be in the future.");
        check.Check(input.SoldAt is null == input.SellPriceGel is null, "soldAt", "Enter the sale date and the sale price together.");
        check.Check(input.SoldAt is null || input.SoldAt >= input.BoughtAt, "soldAt", "The sale cannot be before the purchase.");
        return check;
    }

    private static void Apply(Flip flip, FlipInputDto input)
    {
        flip.Title = input.Title.Trim();
        flip.Category = input.Category;
        flip.BuyPriceGel = input.BuyPriceGel;
        flip.BoughtAt = input.BoughtAt;
        flip.BoughtWhere = input.BoughtWhere;
        flip.ActualCosts = [.. input.ActualCosts];
        flip.SellPriceGel = input.SellPriceGel;
        flip.SoldAt = input.SoldAt;
        flip.SoldWhere = input.SoldWhere;
        flip.Notes = input.Notes;
        (flip.ShopProductId, flip.Pieces, flip.Planned, flip.HopedPriceGel, flip.SellBy, flip.SellingFeePct) =
            (input.ShopProductId, input.Pieces, input.Planned, input.HopedPriceGel, input.SellBy, input.SellingFeePct);
    }
}
