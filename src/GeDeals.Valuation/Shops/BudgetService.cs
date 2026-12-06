using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// "Spend my budget" (docs/PLAN_0.9.md, section 4) on the ideas of 0.8, exactly as <c>/resell/ideas</c> makes them: every exclusion of
/// <see cref="ResellIdeas.FindAsync"/> holds, and "Look at these first" is never a candidate. Built per request; no table of its own.
/// </summary>
internal sealed class BudgetService(AppDbContext db, TimeProvider clock) : IBudgetService
{
    /// <summary>Own history judges a price after so many days (docs/PRODUCT_SHOPS.md).</summary>
    private const int EarlyDays = 14;
    private const int MostExamples = 3;
    /// <summary>The longest name of a purchase that the page of a purchase takes.</summary>
    private const int MostTitle = 200;
    public const string ExitShop = "shop", ExitSecondHand = "secondHand";
    private static readonly decimal DefaultNegotiation = new CostProfile { Category = "" }.NegotiationPct;

    private DateOnly Today => TbilisiTime.Today(clock);

    /// <param name="Ideas">OtherSeenAt: when the item of the other shop that the reason names was first seen. Null: the reason is no other shop.</param>
    internal sealed record Found(
        List<(BudgetCandidate Candidate, ResellIdeaDto Idea, DateOnly FirstSeen, DateTimeOffset? OtherSeenAt)> Ideas, ShopSettings Settings, Dictionary<string, CostProfile> Profiles);

    private sealed record Worked(BudgetDto Dto, BudgetResult Mix, Dictionary<long, ResellIdeaDto> Ideas, Dictionary<string, CostProfile> Profiles);

    public async Task<BudgetDto> GetAsync(NicheChoices choices, IReadOnlyCollection<long> without, CancellationToken ct) => (await WorkAsync(choices, without, ct)).Dto;

    public async Task<BudgetSaved> SavePlansAsync(BudgetPlansInputDto input, CancellationToken ct)
    {
        var worked = await WorkAsync(input.Choices, input.Without ?? [], ct);
        // The selling price is a price of another shop too: when it moved, the plans would hope for another price than the page showed.
        var now = worked.Mix.Picks.Select(p => (p.Candidate.ItemId, p.Pieces, p.Candidate.Price, p.Sell)).Order().ToList();
        if (!now.SequenceEqual(input.Lines.Select(l => (l.ItemId, l.Pieces, l.Price, l.Sell)).Order()) || now.Count == 0)
            return new(null, worked.Dto, []);
        // A second click on the same mix saves nothing twice: a line that is already a plan of a mix of today, with the same pieces and price, is left.
        var day = $"{Today:yyyy-MM-dd}/";
        var planned = (await db.Flips.AsNoTracking().Where(f => f.Planned && f.ShopProductId != null && f.Evidence != null).ToListAsync(ct))
            .FindAll(f => f.Evidence!.Mix?.StartsWith(day, StringComparison.Ordinal) == true);
        bool Already(BudgetPick p) => planned.Exists(f => f.ShopProductId == p.Candidate.ProductId && f.Pieces == p.Pieces && f.BuyPriceGel == p.Pieces * p.Candidate.Price);
        var picks = worked.Mix.Picks.FindAll(p => !Already(p));
        var already = worked.Mix.Picks.Count - picks.Count;
        if (picks.Count == 0)
            return new(new(planned.Where(f => worked.Mix.Picks.Exists(p => p.Candidate.ProductId == f.ShopProductId)).MaxBy(f => f.CreatedAt)!.Evidence!.Mix!, [], already), worked.Dto, []);

        var mix = $"{day}{await NextNumberAsync(ct)}";
        var (at, sellBy) = (clock.GetUtcNow(), Today.AddDays(input.Choices.Days));
        var flips = picks.ConvertAll(p =>
        {
            var idea = worked.Ideas[p.Candidate.ProductId];
            var (costs, fee, _) = ResaleMath.Saved(worked.Profiles.GetValueOrDefault(idea.Category), p.Pieces, p.Candidate.Price, input.Choices.SellAt);
            return new Flip
            {
                Title = PlanTitle(idea.Line), Category = idea.Category, BuyPriceGel = p.Pieces * p.Candidate.Price, BoughtAt = Today, BoughtWhere = idea.Line.Price.ShopName,
                ActualCosts = [.. costs], SellingFeePct = fee, HopedPriceGel = p.Sell, SellBy = sellBy, ShopProductId = p.Candidate.ProductId, Pieces = p.Pieces, Planned = true,
                Evidence = idea.Evidence[0] with { Mix = mix, Exit = p.FromSecondHand ? ExitSecondHand : ExitShop }, CreatedAt = at,
            };
        });
        db.Flips.AddRange(flips);
        await db.SaveChangesAsync(ct);
        return new(new(mix, [.. flips.Select(f => f.Id)], already), worked.Dto, [.. flips.Select(f => f.ShopProductId!.Value)]);
    }

    /// <summary>
    /// "Microwaves, Samsung" does not say which one to buy: the title of the shop does, when it says more than the name. Cut to what a name of a purchase may hold.
    /// </summary>
    internal static string PlanTitle(ShopLineDto line)
    {
        var title = line.OwnWords || string.IsNullOrWhiteSpace(line.Title) || line.Title == line.Name ? line.Name : line.Title.Trim();
        return title.Length <= MostTitle ? title : title[..MostTitle].TrimEnd();
    }

    /// <summary>The first mix of a day is 1.</summary>
    private async Task<int> NextNumberAsync(CancellationToken ct)
    {
        var day = $"{Today:yyyy-MM-dd}/";
        var mixes = (await db.Flips.AsNoTracking().Where(f => f.Evidence != null).Select(f => f.Evidence).ToListAsync(ct)).Select(e => e!.Mix).OfType<string>();
        return mixes.Where(m => m.StartsWith(day, StringComparison.Ordinal)).Select(m => int.TryParse(m[day.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
    }

    public async Task<int> DeletePlansAsync(string mix, CancellationToken ct)
    {
        var plans = (await db.Flips.Where(f => f.Planned && f.Evidence != null).ToListAsync(ct)).FindAll(f => f.Evidence!.Mix == mix);
        db.Flips.RemoveRange(plans);
        await db.SaveChangesAsync(ct);
        if (plans.Count == 0)
            return 0;
        // Undo also stops the following that this save started: a target made at or after the plans, of a product that no flip has any more. One that was there before stays.
        var (ids, at) = (plans.Select(f => f.ShopProductId).OfType<long>().Distinct().ToList(), plans.Min(f => f.CreatedAt));
        var held = await db.Flips.Where(f => f.ShopProductId != null && ids.Contains(f.ShopProductId.Value)).Select(f => f.ShopProductId!.Value).Distinct().ToListAsync(ct);
        await db.ShopTargets.Where(t => t.ProductId != null && ids.Contains(t.ProductId.Value) && !held.Contains(t.ProductId.Value) && t.ShopCode == null && t.SizeName == null && t.CreatedAt >= at)
            .ExecuteDeleteAsync(ct);
        return plans.Count;
    }

    public async Task<IReadOnlyList<BudgetBoardDto>> BoardsAsync(CancellationToken ct)
    {
        var codes = (await db.CostProfiles.AsNoTracking().ToListAsync(ct)).SelectMany(p => p.Costs).Select(c => c.SellSourceCode).OfType<string>().Distinct().ToList();
        var names = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        return [.. codes.Order().Select(c => new BudgetBoardDto(c, names.GetValueOrDefault(c, c)))];
    }

    private async Task<Worked> WorkAsync(NicheChoices choices, IReadOnlyCollection<long> without, CancellationToken ct)
    {
        var found = await FindAsync(choices, ct);
        var candidates = found.Ideas.Where(x => !without.Contains(x.Candidate.ProductId)).Select(x => x.Candidate).ToList();
        var ideas = found.Ideas.ToDictionary(x => x.Candidate.ProductId, x => x.Idea);
        var seen = found.Ideas.ToDictionary(x => x.Candidate.ProductId, x => x.FirstSeen);
        var limits = BudgetLimits.Of(choices, found.Settings.SmallestDifferenceGel);
        var mix = BudgetMix.Make(candidates, limits);

        var more = new List<BudgetMoreDto>();
        void Compare(BudgetMore code, BudgetLimits other)
        {
            var then = BudgetMix.Make(candidates, other);
            // The count is of the goods that are new, as the examples: the other risk may also drop a line of now.
            if (then.Picks.Count > mix.Picks.Count && BudgetMix.Added(mix, then) is var added)
                more.Add(new(code, added.Count, [.. added.Take(MostExamples)
                    .Select(p => new BudgetExampleDto(p.Candidate.ProductId, ideas[p.Candidate.ProductId].Line.Name, p.Candidate.Price, ideas[p.Candidate.ProductId].Line.Price.ShopName))]));
        }
        if (choices.Risk != NicheRisk.Open)
            Compare(choices.Risk == NicheRisk.Careful ? BudgetMore.Normal : BudgetMore.Open, limits with { Risk = choices.Risk + 1 });
        if (mix.Why.Exists(w => w.Code is BudgetLimit.Kind or BudgetLimit.Shop))
            Compare(BudgetMore.NoLimits, limits with { MostKindPct = 100, MostShopPct = 100 });

        // With no line, the goods above the money name the next amount. A line means that an idea fits anyway.
        var all = mix.Picks.Count > 0 ? candidates
            : [.. candidates, .. (await FindAsync(choices, ct, dearer: true)).Ideas.Where(x => !without.Contains(x.Candidate.ProductId)).Select(x => x.Candidate)];
        var sql = new FindSql();
        var current = FindSql.And(["product_id is not null", sql.Current(Today)]);
        var compared = await sql.CountAsync(db, "count(*)", FindSql.And([current, "cardinality(shops) >= 2"]), ct);
        var goods = await sql.CountAsync(db, "count(*)", current, ct);
        var first = await db.ShopItems.Where(i => i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved).MinAsync(i => (DateTimeOffset?)i.FirstSeenAt, ct);
        var since = first is { } at ? TbilisiTime.DayOf(at) : (DateOnly?)null;
        var costsSet = found.Profiles.Values.Any(p => p.CostsSet && p.Category is Categories.General or Categories.Electronics);

        var dto = new BudgetDto(
            [.. mix.Picks.Select(p => Line(p, ideas[p.Candidate.ProductId], seen[p.Candidate.ProductId], choices.Days))], mix.TiedUp, mix.LeftOver, mix.NotPlaced, mix.Why, more,
            mix.Picks.Count == 0 ? BudgetMix.Next(all, limits, ResellService.Steps) : null, (int)compared, (int)goods, costsSet, since, Ahead(since?.AddDays(EarlyDays)),
            choices, await BoardsAsync(ct), [.. without.Distinct().Order()], found.Profiles.GetValueOrDefault(Categories.General)?.NegotiationPct ?? DefaultNegotiation,
            all.Exists(c => BudgetMix.One(c, limits with { Risk = NicheRisk.Open }) is not null));
        return new(dto, mix, ideas, found.Profiles);
    }

    /// <summary>A day to judge on that is past would be a promise that was not kept.</summary>
    private DateOnly? Ahead(DateOnly? day) => day > Today ? day : null;

    private BudgetLineDto Line(BudgetPick p, ResellIdeaDto idea, DateOnly firstSeen, int days)
    {
        var against = BudgetMix.Doubts(p, idea.Against, idea.Evidence);
        var from = BudgetMix.SellFrom(idea.Evidence[0], idea.Reference, p.FromSecondHand ? p.Candidate.SecondHand : null);
        // The verdict is of this price at this shop, so the day is of it too, not of the first price that we read anywhere.
        var judgeOn = idea.Line.Price.Verdict == ShopVerdict.TooEarly ? Ahead(firstSeen.AddDays(EarlyDays)) : null;
        return new(idea with { Against = [.. against.Take(3)] }, p.Pieces, p.TiedUp, p.Sell, from, p.SellLessPct, p.BreakEven, p.LeftOver, p.Ratio, Today.AddDays(days), p.CostsGel,
            p.Candidate.FeePct, judgeOn);
    }

    /// <summary>
    /// The ideas of the choices whose cheapest price fits the money, so that dear goods with large gaps never fill the rows that are read (<see cref="ResellIdeas.MostRows"/>).
    /// <paramref name="dearer"/>: only those that cost more, for the next amount when nothing fits.
    /// </summary>
    internal async Task<Found> FindAsync(NicheChoices choices, CancellationToken ct, bool dearer = false)
    {
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var kinds = choices.Kinds.Length == 0 ? null : choices.Kinds.SelectMany(ShopKinds.WithDescendants).Distinct().ToList();
        var sql = new FindSql();
        var money = $"price {(dearer ? ">" : "<=")} {sql.Add(choices.Money)}";
        var ids = await sql.ProductsAsync(db, FindSql.And([sql.Current(Today), ResellIdeas.Candidate, money, kinds is null ? null : sql.AnyOf("kind_code", kinds)]), ResellIdeas.Order, ResellIdeas.MostRows, ct);
        var rows = (await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), Today, ct)).ToDictionary(r => r.Product.Id);
        var found = await ResellIdeas.FindAsync(db, rows.Values, settings, Today, ct);
        var profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);

        var result = new List<(BudgetCandidate, ResellIdeaDto, DateOnly, DateTimeOffset?)>();
        foreach (var idea in found.Ideas)
        {
            var row = rows[idea.Line.ProductId];
            if (!choices.Large && row.Kind.Large == true)
                continue;
            var price = idea.Line.Price;
            var item = row.Items.Find(i => i.Id == price.ItemId)!;
            var reason = idea.Evidence[0];
            var sure = reason.Code == ResellReason.OtherShop && ShopRow.Sure(row.Product, item)
                && row.Items.Exists(i => i.Id != item.Id && i.Shop!.Name == reason.Source && i.Price == reason.AmountGel && ShopRow.Sure(row.Product, i));
            var profile = profiles.GetValueOrDefault(idea.Category);
            var (costs, fee, _) = ResaleMath.Saved(profile, 1, price.Price, choices.SellAt);
            var other = reason.Code != ResellReason.OtherShop ? null : row.Items.Where(i => i.Id != item.Id && i.Shop!.Name == reason.Source)
                .OrderByDescending(i => i.Price == reason.AmountGel).ThenBy(i => i.FirstSeenAt).FirstOrDefault()?.FirstSeenAt;
            result.Add((new(row.Product.Id, price.ItemId, idea.Line.Name, price.ShopCode, row.Kind.Code, price.Price, idea.Reference, reason.Code, sure, idea.DifferencePct,
                price.Stock, price.StockCount, costs.Sum(c => c.AmountGel), fee, profile?.NegotiationPct ?? DefaultNegotiation,
                idea.SecondHand is { State: SecondHandState.Known } used ? used.Price : null), idea, TbilisiTime.DayOf(item.FirstSeenAt), other));
        }
        return new(result, settings, profiles);
    }
}
