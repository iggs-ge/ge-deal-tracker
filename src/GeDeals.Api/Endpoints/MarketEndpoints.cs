using GeDeals.Api.Worker;
using GeDeals.Collectors;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Search, product page, what is worth buying, checking a deal, own prices, evidence (docs/TECHNICAL.md, section 8).</summary>
internal static class MarketEndpoints
{
    private const int ChecksListed = 20, MostOwnPrices = 50, MostDealsSeen = 500;

    public static void MapMarket(this RouteGroupBuilder api)
    {
        api.MapGet("/search", async (string? q, IProductService products, CancellationToken ct) =>
        {
            var check = new Validation();
            check.OptionalText(q, "q");
            return check.Failed ? check.Problem() : Results.Ok(await products.SearchAsync(q ?? "", ct));
        });

        api.MapPost("/products/view", async (ProductQuery query, AppDbContext db, IProductService products, CancellationToken ct) =>
        {
            var check = new Validation();
            FocusEndpoints.CheckQuery(check, await CategoryTree.LoadAsync(db, ct), query);
            return check.Failed ? check.Problem() : Results.Ok(await products.GetProductAsync(Follows.Normalize(query), ct));
        });

        api.MapGet("/discover", async (
            decimal? budgetGel, string? city, string? maxSize, string? category, AppDbContext db, IProductService products, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Amount(budgetGel, "budgetGel");
            check.OptionalText(city, "city");
            var size = check.Choice<ItemSize>(maxSize, "maxSize");
            check.Check(size is null or ItemSize.Small or ItemSize.Medium or ItemSize.Large, "maxSize", "Use small, medium or large.");
            await check.NodeAsync(db, category, "category", ct);
            return check.Failed
                ? check.Problem()
                : Results.Ok(await products.DiscoverAsync(new DiscoverQuery(budgetGel, string.IsNullOrWhiteSpace(city) ? null : city, size, category), ct));
        });

        api.MapPost("/follows", FollowAsync);

        api.MapPost("/deals/seen", async (DealsSeenDto input, AppDbContext db, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(input.ListingIds.Count <= MostDealsSeen, "listingIds", $"Use up to {MostDealsSeen} listings.");
            if (check.Failed)
                return check.Problem();
            await db.DealsOfItems(input.ListingIds).Where(d => d.Status == DealStatus.New)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, DealStatus.Seen), ct);
            return Results.NoContent();
        });

        MapDealChecks(api);

        api.MapPost("/listings/{id:long}/plan", async (long id, PlanInputDto input, AppDbContext db, IDealCheckService deals, CancellationToken ct) =>
        {
            if (await db.Listings.Where(l => l.Id == id).Select(l => l.Category).SingleOrDefaultAsync(ct) is not { } category)
                return Results.NotFound();
            var check = new Validation();
            ItemInput.Costs(check, input.Costs ?? [], category);
            return check.Failed ? check.Problem() : Results.Ok(await deals.PlanWithCostsAsync(id, input.Costs, ct));
        });

        api.MapPut("/listings/{id:long}/checklist", async (
                long id, ChecklistTickDto input, AppDbContext db, IEvidenceService evidence, TimeProvider clock, CancellationToken ct) =>
            await db.Listings.AnyAsync(l => l.Id == id, ct) ? await TickAsync(id, null, input, db, evidence, clock, ct) : Results.NotFound());

        MapOwnPrices(api);
    }

    // ---- watch this ----

    private static async Task<IResult> FollowAsync(
        FollowInputDto input, AppDbContext db, IRuleService rules, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Name(input.Name, "name");
        check.RefreshMinutes(input.RefreshMinutes);
        FocusEndpoints.CheckQuery(check, await CategoryTree.LoadAsync(db, ct), input.Query);
        if (check.Failed)
            return check.Problem();

        var target = await Follows.AddAsync(db, Follows.Normalize(input.Query), input.Name.Trim(), input.RefreshMinutes, input.Alerts, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        var id = target.Id;
        db.ChangeTracker.Clear();
        try
        {
            // At once, also without the worker: the answer says how many listings are watched.
            await rules.EvaluateAsync(id, ct);
        }
        catch (DbUpdateException)
        {
            // The worker evaluates the same target at this moment.
            db.ChangeTracker.Clear();
            queue.Add(new Job(JobKind.Evaluate, id));
        }
        queue.Wake();
        return Results.Created($"/api/focus-targets/{id}", await FocusEndpoints.ToDtoAsync(db, id, clock, ct));
    }

    // ---- check a deal ----

    private static void MapDealChecks(RouteGroupBuilder api)
    {
        api.MapGet("/deal-checks", async (AppDbContext db, IDealCheckService deals, CancellationToken ct) =>
        {
            var result = new List<DealCheckDto>();
            foreach (var id in await db.DealChecks.OrderByDescending(c => c.Id).Take(ChecksListed).Select(c => c.Id).ToListAsync(ct))
                if (await deals.GetAsync(id, ct) is { } check)
                    result.Add(check);
            return result;
        });

        api.MapPost("/deal-checks", async (DealCheckInputDto input, AppDbContext db, IDealCheckService deals, TimeProvider clock, CancellationToken ct) =>
        {
            var (node, problem) = await CheckAsync(input, db, ct);
            if (problem is not null)
                return problem;
            var now = clock.GetUtcNow();
            var check = new DealCheck { CategoryCode = input.CategoryCode, Input = Clean(input, node!), CreatedAt = now, UpdatedAt = now };
            db.Add(check);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/deal-checks/{check.Id}", await deals.GetAsync(check.Id, ct));
        });

        api.MapGet("/deal-checks/{id:int}", async (int id, IDealCheckService deals, CancellationToken ct) =>
            await deals.GetAsync(id, ct) is { } check ? Results.Ok(check) : Results.NotFound());

        api.MapPut("/deal-checks/{id:int}", async (int id, DealCheckInputDto input, AppDbContext db, IDealCheckService deals, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.DealChecks.SingleOrDefaultAsync(c => c.Id == id, ct) is not { } check)
                return Results.NotFound();
            var (node, problem) = await CheckAsync(input, db, ct);
            if (problem is not null)
                return problem;
            (check.CategoryCode, check.Input, check.UpdatedAt) = (input.CategoryCode, Clean(input, node!), clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            return Results.Ok(await deals.GetAsync(id, ct));
        });

        api.MapDelete("/deal-checks/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
            await db.DealChecks.Where(c => c.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        api.MapPut("/deal-checks/{id:int}/checklist", async (
                int id, ChecklistTickDto input, AppDbContext db, IEvidenceService evidence, TimeProvider clock, CancellationToken ct) =>
            await db.DealChecks.AnyAsync(c => c.Id == id, ct) ? await TickAsync(null, id, input, db, evidence, clock, ct) : Results.NotFound());
    }

    /// <returns>Without a problem there is a node.</returns>
    private static async Task<(CategoryNode? Node, IResult? Problem)> CheckAsync(DealCheckInputDto input, AppDbContext db, CancellationToken ct)
    {
        var check = new Validation();
        var node = ItemInput.Check(
            check, await CategoryTree.LoadAsync(db, ct), input.CategoryCode, input.Title, input.Attributes, input.City, input.AreaM2, input.Price, input.Currency);
        ItemInput.Url(check, input.Url);
        check.Check(string.IsNullOrWhiteSpace(input.Vin) || Scrubber.Vin(input.Vin) is not null, "vin", "A VIN has 17 letters and digits, without I, O and Q.");
        ItemInput.Costs(check, input.Costs ?? [], node?.Category);
        return (node, check.Failed ? check.Problem() : null);
    }

    private static DealCheckInputDto Clean(DealCheckInputDto input, CategoryNode node) => input with
    {
        Title = ItemInput.Clean(input.Title)!, Attributes = ItemInput.Clean(input.Attributes, node, input.Title), City = ItemInput.Clean(input.City),
        Url = ItemInput.CleanUrl(input.Url), Vin = Scrubber.Vin(input.Vin),
    };

    /// <summary>Exactly one of the two ids.</summary>
    private static async Task<IResult> TickAsync(
        long? listingId, int? dealCheckId, ChecklistTickDto input, AppDbContext db, IEvidenceService evidence, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check((await evidence.ChecklistAsync(listingId, dealCheckId, ct)).Any(i => i.Code == input.Code), "code", "This point is not in the list.");
        if (check.Failed)
            return check.Problem();
        var tick = await db.ChecklistTicks.SingleOrDefaultAsync(t => t.ListingId == listingId && t.DealCheckId == dealCheckId && t.Code == input.Code, ct);
        if (input.Result is not { } result)
        {
            if (tick is not null)
                db.Remove(tick);
        }
        else
        {
            if (tick is null)
                db.Add(tick = new ChecklistTick { ListingId = listingId, DealCheckId = dealCheckId, Code = input.Code });
            (tick.Result, tick.CheckedAt) = (result, clock.GetUtcNow());
        }
        await db.SaveChangesAsync(ct);
        return Results.Ok(await evidence.ChecklistAsync(listingId, dealCheckId, ct));
    }

    // ---- own prices ----

    private static void MapOwnPrices(RouteGroupBuilder api)
    {
        api.MapGet("/own-prices", async (string? categoryCode, AppDbContext db, CancellationToken ct) =>
        {
            var check = new Validation();
            var codes = await check.NodeAsync(db, categoryCode, "categoryCode", ct);
            return check.Failed
                ? check.Problem()
                : Results.Ok((await db.OwnPrices.AsNoTracking().Where(p => codes == null || codes.Contains(p.CategoryCode))
                    .OrderByDescending(p => p.SeenOn).ThenByDescending(p => p.Id).ToListAsync(ct)).Select(p => p.ToDto()));
        });

        api.MapPost("/own-prices", AddOwnPricesAsync);

        api.MapDelete("/own-prices/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
            await db.OwnPrices.Where(p => p.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());
    }

    private static async Task<IResult> AddOwnPricesAsync(OwnPriceInputDto[] input, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        if (!check.Check(input.Length is > 0 and <= MostOwnPrices && input.All(p => p is not null), "prices", $"Enter 1 to {MostOwnPrices} prices."))
            return check.Problem();
        var tree = await CategoryTree.LoadAsync(db, ct);
        var today = TbilisiTime.Today(clock);
        var rates = (await db.ExchangeRates.AsNoTracking().OrderBy(r => r.ValidFrom).ToListAsync(ct)).ToLookup(r => r.Currency);
        // The rate of that day. A price from before the app knew any has the oldest one.
        decimal? GelFor(string currency, DateOnly day) => currency == "GEL" ? 1
            : (rates[currency].LastOrDefault(r => r.ValidFrom <= day) ?? rates[currency].FirstOrDefault())?.GelPerUnit;

        foreach (var p in input)
        {
            ItemInput.Check(check, tree, p.CategoryCode, p.Title, p.Attributes, p.City, p.AreaM2, p.Price, p.Currency);
            check.Check(p.SeenOn <= today && p.SeenOn >= today.AddYears(-2), "seenOn", "Enter a day of the last two years.");
            check.OptionalText(p.Place, "place");
            check.Check(p.Currency is not ("USD" or "EUR") || GelFor(p.Currency, p.SeenOn) is not null, "currency", "The exchange rate is not known yet. Enter the price in GEL.");
        }
        if (check.Failed)
            return check.Problem();

        var now = clock.GetUtcNow();
        var prices = input.Select(p =>
        {
            var gel = Math.Round(p.Price * GelFor(p.Currency, p.SeenOn)!.Value, 2, MidpointRounding.AwayFromZero);
            return new OwnPrice
            {
                CategoryCode = p.CategoryCode, Title = ItemInput.Clean(p.Title)!, Attributes = ItemInput.Clean(p.Attributes, tree.Nodes[p.CategoryCode], p.Title), City = ItemInput.Clean(p.City),
                AreaM2 = p.AreaM2, Price = p.Price, Currency = p.Currency, PriceGel = gel,
                // 0 while no rate was ever read: only a filter in dollars looks at it.
                PriceUsd = p.Currency == "USD" ? p.Price : GelFor("USD", p.SeenOn) is { } rate ? Math.Round(gel / rate, 2, MidpointRounding.AwayFromZero) : 0,
                Sold = p.Sold, SeenOn = p.SeenOn, Place = ItemInput.Clean(p.Place), CreatedAt = now,
            };
        }).ToList();
        db.AddRange(prices);
        await db.SaveChangesAsync(ct);
        return Results.Created("/api/own-prices", prices.Select(p => p.ToDto()).ToList());
    }
}
