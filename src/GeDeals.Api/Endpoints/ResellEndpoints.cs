using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>"Buy to resell" (docs/PLAN_0.8.md, section 4). Purchases themselves are flips.</summary>
internal static class ResellEndpoints
{
    private static readonly string[] Sorts = ["best", "difference", "pct", "price", "seen"];

    public static void MapResell(this RouteGroupBuilder api)
    {
        var resell = api.MapGroup("/resell");
        resell.MapGet("/ideas", async (
            IResellService service, IShopReader reader, AppDbContext db, IGoneService gone, decimal? money, string? kind, string? evidence, decimal? min, string? sort, string? niche, int page = 1, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Amount(money, "money");
            check.Amount(min, "min");
            check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
            check.Check(string.IsNullOrEmpty(sort) || Sorts.Contains(sort), "sort", "This order does not exist.");
            check.Page(page, 1);
            check.OptionalText(niche, "niche");
            check.Check(niche is null || check.Failed || await db.Niches.AnyAsync(n => n.Key == niche, ct), "niche", "This niche does not exist.");
            var reason = check.Choice<ResellReason>(string.IsNullOrEmpty(evidence) ? null : evidence, "evidence");
            return check.Failed ? check.Problem()
                : Results.Ok(GoneTags.Tag(await service.GetIdeasAsync(new(money, kind, reason, min, sort, page, niche), ct), await gone.SpeedsAsync(ct)) with { LookedAllOn = (await reader.RoundsAsync(ct)).GetValueOrDefault(SourceCodes.Pricechek)?.IdeasDoneOn });
        });
        // How ideas did (docs/PLAN_0.13.md, section 6.5): ideas written down and judged after 7 (the default), 30 or 90 days, on asking prices.
        resell.MapGet("/ideas-results", async (IIdeaMarkService marks, int? after, string? kind, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(after is null or 7 or 30 or 90, "after", "Choose 7, 30 or 90.");
            check.Check(string.IsNullOrEmpty(kind) || IdeaKinds.All.Contains(kind), "kind", "This kind of idea does not exist.");
            return check.Failed ? check.Problem() : Results.Ok(await marks.ResultsAsync(after ?? 7, string.IsNullOrEmpty(kind) ? null : kind, ct));
        });
        resell.MapGet("/ideas-results/rows", async (IIdeaMarkService marks, string? kind, int page = 1, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Check(string.IsNullOrEmpty(kind) || IdeaKinds.All.Contains(kind), "kind", "This kind of idea does not exist.");
            check.Page(page, 1);
            return check.Failed ? check.Problem() : Results.Ok(await marks.RowsAsync(string.IsNullOrEmpty(kind) ? null : kind, page, ct));
        });
        // Ideas from the USA (docs/PLAN_0.11.md, section 8.1): the landed cost to resell as the buying price, the cheapest Georgian shop as the limit.
        resell.MapGet("/import", async (IImportService service, AppDbContext db, decimal? money, string? risk, string? kind, string? niche, int page = 1, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Amount(money, "money");
            check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
            check.Page(page, 1);
            check.OptionalText(niche, "niche");
            check.Check(niche is null || check.Failed || await db.Niches.AnyAsync(n => n.Key == niche, ct), "niche", "This niche does not exist.");
            var chosen = check.Choice<NicheRisk>(string.IsNullOrEmpty(risk) ? null : risk, "risk");
            return check.Failed ? check.Problem() : Results.Ok(await service.GetIdeasAsync(new(money, chosen, string.IsNullOrEmpty(kind) ? null : kind, niche, page), ct));
        });
        resell.MapGet("/niches", async (INicheService service, AppDbContext db, IGoneService gone, decimal? money, int? days, bool? large, string? kinds, string? risk, string? condition, bool? hidden, CancellationToken ct) =>
        {
            var saved = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.Niches;
            var check = new Validation();
            var choices = saved with
            {
                Money = money ?? saved.Money, Days = days ?? saved.Days, Large = large ?? saved.Large, Kinds = kinds is null ? saved.Kinds : kinds.Split(',', StringSplitOptions.RemoveEmptyEntries),
                Risk = check.Choice<NicheRisk>(risk, "risk") ?? saved.Risk,
                Condition = condition is null ? saved.Condition : condition == "both" ? null : check.Choice<ShopCondition>(condition, "condition"),
            };
            Check(check, choices);
            return check.Failed ? check.Problem() : Results.Ok(GoneTags.Tag(await service.GetAsync(choices, hidden ?? false, ct), await gone.SpeedsAsync(ct)));
        });
        // Second-hand price (docs/PLAN_0.9.md, section 5): what private ads of the same model ask.
        resell.MapGet("/secondhand/{productId:long}", async (long productId, IResellService service, CancellationToken ct) =>
            await service.SecondHandAsync(productId, ct) is { } found ? Results.Ok(found) : Results.NotFound());
        resell.MapGet("/niches/{key}", async (string key, INicheService service, IGoneService gone, CancellationToken ct) =>
            await service.GetOneAsync(key, ct) is { } niche ? Results.Ok(GoneTags.Tag(niche, await gone.SpeedsAsync(ct))) : Results.NotFound());
        resell.MapPut("/niches/choices", async (NicheChoices input, INicheService service, IBudgetService budget, CancellationToken ct) =>
        {
            var check = new Validation();
            Check(check, input);
            await CheckSellAtAsync(check, input, budget, ct);
            return check.Failed ? check.Problem() : Results.Ok(await service.SaveChoicesAsync(input, ct));
        });

        // "Spend my budget" (docs/PLAN_0.9.md, section 4). One set of choices with the niches.
        resell.MapGet("/budget", async (
            IBudgetService budget, AppDbContext db, IGoneService gone, decimal? money, int? days, string? risk, string? kinds, bool? large, int? pieces, int? kindPct, int? shopPct, string? sellAt, string? without,
            bool? includeUsa, CancellationToken ct) =>
        {
            var saved = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.Niches;
            var check = new Validation();
            var choices = saved with
            {
                Money = money ?? saved.Money, Days = days ?? saved.Days, Large = large ?? saved.Large, Kinds = kinds is null ? saved.Kinds : kinds.Split(',', StringSplitOptions.RemoveEmptyEntries),
                Risk = check.Choice<NicheRisk>(risk, "risk") ?? saved.Risk, MostPieces = pieces ?? saved.MostPieces, MostKindPct = kindPct ?? saved.MostKindPct,
                MostShopPct = shopPct ?? saved.MostShopPct, SellAt = sellAt is null ? saved.SellAt : sellAt is "" or "none" ? null : sellAt,
                IncludeUsa = includeUsa ?? saved.IncludeUsa,
            };
            Check(check, choices);
            if (sellAt is not null)
                await CheckSellAtAsync(check, choices, budget, ct);
            // A saved site whose cost was removed since then is "not said".
            else if (choices.SellAt is { } code && !(await budget.BoardsAsync(ct)).Any(b => b.Code == code))
                choices = choices with { SellAt = null };
            var left = (without ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => long.TryParse(x, out var id) ? id : -1).ToList();
            check.Check(left.Count <= 1_000 && left.All(x => x > 0), "without", "Give the numbers of products.");
            return check.Failed ? check.Problem() : Results.Ok(GoneTags.Tag(await budget.GetAsync(choices, left, ct), await gone.SpeedsAsync(ct)));
        });
        resell.MapPost("/budget/plans", async (BudgetPlansInputDto input, IBudgetService budget, AppDbContext db, IShopTargetService targets, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            Check(check, input.Choices);
            await CheckSellAtAsync(check, input.Choices, budget, ct);
            check.Check(input.Lines is { Count: > 0 and <= 1_000 } && input.Lines.All(l => l is not null && l.Pieces >= 1), "lines", "There is nothing to save.");
            check.Check(input.Without is null || input.Without.Count <= 1_000, "without", "Too many products.");
            if (check.Failed)
                return check.Problem();
            var saved = await budget.SavePlansAsync(input, ct);
            if (saved.Saved is null)
                return Results.Conflict(saved.Now);
            // Each plan tracks its product, so that its price stays current (0.8). One switch turns it off.
            foreach (var id in saved.ProductIds.Distinct())
                await ShopEndpoints.TrackAsync(id, db, targets, clock, ct);
            return saved.Saved.FlipIds.Count == 0 ? Results.Ok(saved.Saved) : Results.Created("/api/flips", saved.Saved);
        });
        resell.MapDelete("/budget/plans/{**mix}", async (string mix, IBudgetService budget, CancellationToken ct) =>
            await budget.DeletePlansAsync(mix, ct) > 0 ? Results.NoContent() : Results.NotFound());
        foreach (var action in Enum.GetValues<NicheAction>())
            resell.MapPost($"/niches/{{key}}/{action.ToString().ToLowerInvariant()}", async (string key, INicheService service, CancellationToken ct) =>
                await service.MarkAsync(key, action, ct) ? Results.NoContent() : Results.NotFound());
        resell.MapGet("/seasons", (IResellService service, CancellationToken ct) => service.GetSeasonsAsync(ct));
        // When prices move, from our own history only (docs/PLAN_0.13.md, section 10.3). Geostat stays in /seasons.
        resell.MapGet("/timing", async (string? kind, long? product, ITimingService timing, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Check(string.IsNullOrEmpty(kind) != (product is null), "kind", "Choose a kind or a product.");
            check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
            if (check.Failed)
                return check.Problem();
            return await timing.GetAsync(string.IsNullOrEmpty(kind) ? null : kind, product, ct) is { } answer ? Results.Ok(answer) : Results.NotFound();
        });
        // The money brief (docs/PLAN_0.9.md, section 8): built once a day and period, then read.
        api.MapGet("/brief", async (IBriefService service, string? period, CancellationToken ct) =>
        {
            var check = new Validation();
            var which = check.Choice<BriefPeriod>(string.IsNullOrEmpty(period) ? null : period, "period");
            return check.Failed ? check.Problem() : Results.Ok(await service.GetAsync(which ?? BriefPeriod.Day, ct));
        });
        resell.MapPost("/calculate", async (ResaleSumInputDto input, IResellService service, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = new Validation();
            check.Category(input.Category);
            FlipEndpoints.CheckPieces(check, input.Pieces, input.SellingFeePct, input.HopedPriceGel);
            check.Amount(input.PriceEachGel, "priceEachGel");
            check.Amount(input.CostsGel, "costsGel");
            check.Check(!(input.SellBy < (input.BuyOn ?? TbilisiTime.Today(clock))), "sellBy", "The day of the sale is before the purchase.");
            check.Check(input.ShopProductId is null || await db.ShopProducts.AnyAsync(p => p.Id == input.ShopProductId, ct), "shopProductId", "This product does not exist.");
            return check.Failed ? check.Problem() : Results.Ok(await service.CalculateAsync(input, ct));
        });
    }

    private static void Check(Validation check, NicheChoices choices)
    {
        check.Range(choices.Money, 1, 10_000_000, "money");
        check.Range(choices.Days, 7, 365, "days");
        check.Check(choices.Kinds.Length <= 100 && choices.Kinds.All(k => ShopKinds.Find(k) is not null), "kinds", "A kind does not exist.");
        check.Check(choices.Condition is null or ShopCondition.New or ShopCondition.Used, "condition", "Choose new, used or both.");
        check.Check(NicheChoices.PiecesChoices.Contains(choices.MostPieces), "mostPieces", "Choose 1, 2, 3 or 5.");
        check.Check(NicheChoices.KindPctChoices.Contains(choices.MostKindPct), "mostKindPct", "Choose 25, 40, 60 or 100%.");
        check.Check(NicheChoices.ShopPctChoices.Contains(choices.MostShopPct), "mostShopPct", "Choose 25, 50 or 100%.");
    }

    /// <summary>Only a site that has a cost of its own in Costs.</summary>
    private static async Task CheckSellAtAsync(Validation check, NicheChoices choices, IBudgetService budget, CancellationToken ct) =>
        check.Check(choices.SellAt is null || (await budget.BoardsAsync(ct)).Any(b => b.Code == choices.SellAt), "sellAt", "Enter a cost of this site in Costs first.");
}
