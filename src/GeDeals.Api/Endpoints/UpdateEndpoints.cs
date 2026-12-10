using GeDeals.Api.Worker;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>"Update now" for one product, one search or one site (docs/PLAN_0.10.md, section 7.4). Nothing here calls a site: the shop lanes read the pages.</summary>
internal static class UpdateEndpoints
{
    private const int MaxFind = 2_000;

    public static void MapUpdates(this RouteGroupBuilder api)
    {
        var updates = api.MapGroup("/shops/updates");
        updates.MapPost("/estimate", async (UpdateInputDto input, AppDbContext db, IFindService finds, IShopViewService view, IShopUpdateService service, CancellationToken ct) =>
        {
            var (ask, problem) = await AskOfAsync(input, db, finds, view, ct);
            return ask is null ? problem! : Results.Ok(await service.EstimateAsync(ask, ct));
        });
        updates.MapPost("", async (UpdateInputDto input, AppDbContext db, IFindService finds, IShopViewService view, IShopUpdateService service, JobQueue queue, CancellationToken ct) =>
        {
            var (ask, problem) = await AskOfAsync(input, db, finds, view, ct);
            if (ask is null)
                return problem!;
            if (!queue.ReadsSites)
                return Results.Conflict(new UpdateRefusedDto(UpdateRefusal.Off, null, null));
            // Every shop is Georgian: the shop lanes read none while Georgia is off (docs/PLAN_0.11.md, section 4.2).
            if (!(await db.Settings.AsNoTracking().SingleAsync(ct)).Data.Markets.Contains(MarketCodes.Georgia))
                return Results.Conflict(new UpdateRefusedDto(UpdateRefusal.GeorgiaOff, null, null));
            var (update, refused) = await service.AskAsync(ask, input.Tomorrow, ct);
            if (update is null)
                return Results.Conflict(refused);
            queue.Wake();
            return Results.Accepted($"/api/shops/updates/{update.Id}", update);
        });
        updates.MapGet("", async (IShopUpdateService service, CancellationToken ct) => Results.Ok(await service.ActiveAsync(ct)));
        updates.MapGet("/{id:int}", async (int id, IShopUpdateService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } update ? Results.Ok(update) : Results.NotFound());
        updates.MapPost("/{id:int}/stop", async (int id, IShopUpdateService service, JobQueue queue, CancellationToken ct) =>
        {
            if (await service.StopAsync(id, ct) is not { } update)
                return Results.NotFound();
            queue.Wake();
            return Results.Ok(update);
        });
    }

    /// <returns>What to read, or the answer that says what is wrong.</returns>
    private static async Task<(UpdateAsk? Ask, IResult? Problem)> AskOfAsync(UpdateInputDto input, AppDbContext db, IFindService finds, IShopViewService view, CancellationToken ct)
    {
        var check = new Validation();
        check.OptionalText(input.Kind, "kind");
        if (!check.Check(string.IsNullOrEmpty(input.Kind) || ShopKinds.Find(input.Kind) is not null, "kind", "This kind does not exist."))
            return (null, check.Problem());
        switch (input.Scope)
        {
            case UpdateScope.Product:
                if (!check.Check(input.ProductId is > 0, "productId", "Choose a product."))
                    break;
                var product = await view.GetProductAsync(input.ProductId!.Value, ct);
                if (check.Check(product is not null, "productId", "This product does not exist."))
                    return (new(UpdateScope.Product, [product!.Id], null, null, null, product.Name), null);
                break;
            case UpdateScope.Search:
                check.Check(!string.IsNullOrWhiteSpace(input.Find), "find", "Search first.");
                check.OptionalText(input.Find, "find", MaxFind);
                if (check.Failed)
                    break;
                var query = FindEndpoints.Query(check, finds, input.Find!.TrimStart('?'), "find");
                if (check.Failed)
                    break;
                var found = await finds.GetAsync(query, ct);
                // The goods of the page that is shown, in its order. Private ads are not in any shop.
                var ids = found.Lines.Where(l => l.ListingId is null && l.ProductId > 0).Select(l => l.ProductId).Distinct().ToList();
                var name = !string.IsNullOrWhiteSpace(query.Q) ? query.Q.Trim() : found.Kind?.Name ?? "Search";
                return (new(UpdateScope.Search, ids, input.Find!.TrimStart('?'), null, null, name), null);
            case UpdateScope.Site:
                if (!check.Check(!string.IsNullOrEmpty(input.Source), "source", "Choose a site."))
                    break;
                var source = await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == input.Source, ct);
                if (check.Check(source is { IsShop: true, Look: null }, "source", "This shop site does not exist."))
                    return (new(UpdateScope.Site, [], null, source!.Code, string.IsNullOrEmpty(input.Kind) ? null : input.Kind, source.Name), null);
                break;
            default:
                check.Check(false, "scope", "This value does not exist.");
                break;
        }
        return (null, check.Failed ? check.Problem() : Results.BadRequest());
    }
}
