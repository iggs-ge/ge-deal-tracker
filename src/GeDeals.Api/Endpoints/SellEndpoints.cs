using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>"Help me sell" (docs/PLAN_0.13.md, section 9.3). Only the choices are written; nothing is posted anywhere.</summary>
internal static class SellEndpoints
{
    private const int MostIncluded = 10, WarrantyYears = 5;

    public static void MapSell(this RouteGroupBuilder api)
    {
        api.MapGet("/flips/{id:int}/sell", async (int id, AppDbContext db, ISellService sell, CancellationToken ct) =>
        {
            var (flip, refused) = await OpenAsync(db.Flips.AsNoTracking(), id, ct);
            return refused ?? Results.Ok(await sell.AnswerAsync(flip!, ct));
        });

        api.MapPut("/flips/{id:int}/sell-facts", async (int id, SellFactsDto input, AppDbContext db, ISellService sell, TimeProvider clock, CancellationToken ct) =>
        {
            var (flip, refused) = await OpenAsync(db.Flips, id, ct);
            if (refused is not null)
                return refused;
            var check = new Validation();
            check.OptionalText(input.Note, "note", SellHelper.MostNote);
            check.Check(input.Note is null || !input.Note.Contains('\0'), "note", "Leave out this character.");
            check.Check(input.Included is not null && input.Included.Count <= MostIncluded && input.Included.All(c => c is not null && SellHelper.AllIncluded.Contains(c)),
                "included", "Choose from the list.");
            var today = TbilisiTime.Today(clock);
            var month = new DateOnly(today.Year, today.Month, 1);
            check.Check(input.Warranty == SellWarranty.None
                || (SellHelper.Month(input.WarrantyUntil) is { } until && until >= month && until <= month.AddYears(WarrantyYears)), "warrantyUntil", "Choose the month the warranty ends.");
            if (check.Failed)
                return check.Problem();
            return Results.Ok(await sell.SaveAsync(flip!, input, ct));
        });
    }

    /// <summary>A purchase with pieces left. A plan or what is all sold has nothing to sell.</summary>
    private static async Task<(Flip? Flip, IResult? Refused)> OpenAsync(IQueryable<Flip> flips, int id, CancellationToken ct) =>
        await flips.SingleOrDefaultAsync(f => f.Id == id, ct) switch
        {
            null => (null, Results.NotFound()),
            { Planned: true } => (null, Validation.Conflict("nothingToSell", "This is a plan. Say first that you bought it.")),
            var flip when FlipResults.PiecesLeft(flip) <= 0 => (null, Validation.Conflict("nothingToSell", "Everything of this is sold.")),
            var flip => (flip, null),
        };
}
