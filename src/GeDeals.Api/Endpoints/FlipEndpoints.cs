using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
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
    private const int MaxNotes = 2000, MaxCosts = 50;

    public static void MapFlips(this RouteGroupBuilder api)
    {
        api.MapGet("/cost-profiles", async (AppDbContext db, CancellationToken ct) =>
        {
            var order = CategoryCatalog.All.Select(c => c.Code).ToList();
            return (await db.CostProfiles.AsNoTracking().ToListAsync(ct)).OrderBy(p => order.IndexOf(p.Category)).Select(ToDto).ToList();
        });
        api.MapPut("/cost-profiles/{category}", SaveProfileAsync);

        api.MapGet("/flips", async (AppDbContext db, TimeProvider clock, CancellationToken ct) =>
            FlipResults.ToDto(await db.Flips.AsNoTracking().ToListAsync(ct), TbilisiTime.Today(clock)));

        api.MapPost("/flips", async (FlipInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = Check(input, TbilisiTime.Today(clock));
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
                ExpectedProfitGel = listing?.Valuation?.NetProfitGel,
            };
            Apply(flip, input);
            db.Add(flip);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/flips/{flip.Id}", FlipResults.ToDto(flip, TbilisiTime.Today(clock)));
        });

        api.MapPut("/flips/{id:int}", async (int id, FlipInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Flips.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } flip)
                return Results.NotFound();
            var check = Check(input, TbilisiTime.Today(clock));
            if (check.Failed)
                return check.Problem();
            Apply(flip, input);
            await db.SaveChangesAsync(ct);
            return Results.Ok(FlipResults.ToDto(flip, TbilisiTime.Today(clock)));
        });

        api.MapDelete("/flips/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
            await db.Flips.Where(f => f.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());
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

    private static Validation Check(FlipInputDto input, DateOnly today)
    {
        var check = new Validation();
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
        check.Check(input.BoughtAt.Year >= 2000 && input.BoughtAt <= today, "boughtAt", "Enter the day when you bought it.");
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
    }
}
