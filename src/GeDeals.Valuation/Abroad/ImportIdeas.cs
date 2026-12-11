using System.Globalization;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;
using ShopRow = GeDeals.Valuation.Shops.ShopRow;

namespace GeDeals.Valuation.Abroad;

/// <summary>A Georgian product and one US offer paired with it, as the rules of section 8.1 see them.</summary>
/// <param name="ByShopCode">Paired by a code that a shop prints, not by the owner's answer.</param>
/// <param name="DutyChecked">The duty of the kind was checked, so it is no guess of the highest rate.</param>
/// <param name="Landed">To resell, one piece. Null: no weight known (or no rate).</param>
/// <param name="Limit">The cheapest current new Georgian shop price. Null: none.</param>
/// <param name="SecondHand">The Georgian second-hand price (the lower quarter of 12 ads or more, less the negotiation). Null: we cannot say.</param>
/// <param name="CostsEach">The saved costs of one piece.</param>
/// <param name="Large">Its kind needs a car or a van.</param>
/// <param name="NeverIdea">Its kind is never an idea in Georgia either.</param>
/// <param name="Shop">The source: all of it counts as one shop, since no seller is kept.</param>
internal sealed record ImportFacts(
    long ProductId, string Kind, AbroadCondition Condition, bool ByShopCode, bool DutyChecked, decimal? Landed, decimal? Limit, decimal? SecondHand,
    decimal NegotiationPct, decimal CostsEach, decimal FeePct, bool Large, bool NeverIdea, string Shop)
{
    /// <summary>The landed cost to resell of so many pieces as one parcel.</summary>
    public Func<int, decimal?>? LandedOf { get; init; }
    /// <summary>The latest day it is in Tbilisi if bought today.</summary>
    public DateOnly? Arrives { get; init; }
    public long OfferId { get; init; }
    public string Name { get; init; } = "";
    /// <summary>A cheaper Georgian price waits for "Check it first": a buyer can perhaps go there, so <see cref="Limit"/> is no selling price yet.</summary>
    public bool Doubted { get; init; }
}

/// <param name="Candidate">What the budget takes. Null when a rule stops it before any sum (kind, weight, limit, second-hand price, Careful).</param>
/// <param name="One">One piece with this risk. Null: no idea (<see cref="Fell"/>).</param>
internal sealed record ImportVerdict(BudgetCandidate? Candidate, BudgetPick? One, ImportFell? Fell, ImportSellFrom SellFrom);

/// <summary>
/// The rules of an idea from the USA (docs/PLAN_0.11.md, section 8.1), pure. The buying price is the landed cost to resell, never "own use". The selling
/// price is capped by the cheapest current Georgian shop, as <see cref="ResellReasons.Limit"/>: nobody pays a reseller more than a Georgian shop asks. All sums
/// are those of "Spend my budget" (<see cref="BudgetMix"/>), so the tab, the budget and the niches never disagree.
/// </summary>
internal static class ImportJudge
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    /// <param name="large">"Large things" are allowed.</param>
    public static ImportVerdict Judge(ImportFacts f, NicheRisk risk, decimal smallestGel, bool large)
    {
        static ImportVerdict No(ImportFell fell, BudgetCandidate? candidate = null) => new(candidate, null, fell, ImportSellFrom.Shop);
        if (f.NeverIdea)
            return No(ImportFell.Kind);
        if (f.Large && !large)
            return No(ImportFell.Large);
        if (f.Landed is not { } landed)
            return No(ImportFell.NoWeight);
        if (f.Limit is not { } limit)
            return No(ImportFell.NoLimit);
        if (f.Doubted)
            return No(ImportFell.Question);
        // A used, opened or refurbished one is no new one: it sells only for what used ones are asked for.
        var notNew = f.Condition != AbroadCondition.New;
        if (notNew && f.SecondHand is null)
            return No(ImportFell.CannotSay);
        var reference = notNew ? f.SecondHand!.Value : limit;
        var sure = f.ByShopCode && f.DutyChecked;
        var candidate = new BudgetCandidate(f.ProductId, 0, f.Name, f.Shop, f.Kind, landed, reference, ResellReason.OtherShop, sure,
            reference == 0 ? 0 : Math.Round(100 * (reference - landed) / reference, 2), ShopStock.Unknown, null, f.CostsEach, f.FeePct,
            // The second-hand price is already the lower quarter of the ads less the negotiation: it is not lowered twice.
            notNew ? 0 : f.NegotiationPct, notNew ? null : f.SecondHand, f.LandedOf, f.Arrives, f.OfferId);
        if (risk == NicheRisk.Careful && !sure)
            return No(ImportFell.NotCareful, candidate);
        if (risk == NicheRisk.Careful && candidate.PctApart > BudgetMix.FarApartPct)
            return No(ImportFell.FarApart, candidate);
        var line = BudgetMix.Line(candidate, 1, risk);
        var from = notNew || line.FromSecondHand ? ImportSellFrom.SecondHand : ImportSellFrom.Shop;
        if (line.LeftOver <= 0)
            return new(candidate, null, ImportFell.LimitBelow, from);
        var one = BudgetMix.One(candidate, new BudgetLimits(decimal.MaxValue, risk, 1, 100, 100, true, smallestGel));
        return new(candidate, one, one is null ? ImportFell.TooLittle : null, from);
    }

    /// <summary>What always speaks against an idea from the USA. General words, never a promise; nothing suggests sending parcels apart.</summary>
    /// <param name="notes">How US versions of the kind can differ.</param>
    /// <param name="declared">The parcel is declared, so customs may add it up with others.</param>
    public static List<string> Against(int estimates, IEnumerable<string> notes, ArrivalDto arrives, bool declared)
    {
        var against = new List<string>();
        if (estimates > 0)
            against.Add(estimates == 1 ? "Costs carry 1 estimate" : $"Costs carry {estimates} estimates");
        against.Add("No Georgian warranty");
        against.AddRange(notes);
        against.Add($"The Georgian price is of today; your parcel arrives about {arrives.To.ToString("d MMM", En)}");
        if (declared)
            against.Add("Customs may add up parcels of the same shop on the same flight");
        return against;
    }
}

/// <summary>One US offer paired with a product, with its landed cost and the facts the rules need.</summary>
internal sealed record ImportChoice(HeldOffer Offer, AbroadLineDto Pair, LandedDto? Landed, ImportFacts Facts, Func<int, LandedDto?> ParcelOf)
{
    /// <summary>One piece for the owner's own use (USA vs Georgia); worked out only when asked.</summary>
    public Func<LandedDto?> OwnOf { get; init; } = () => null;
    /// <summary>A US shop item: the US shops with this product paired, of which it is the cheapest landed.</summary>
    public IReadOnlyList<string> UsSources { get; init; } = [];
}

/// <param name="Limit">The cheapest current new Georgian shop price. Null: none.</param>
/// <param name="Offers">Paired with it, in the source's own order: the offers of its own lines first.</param>
internal sealed record ImportProduct(ShopRow Row, ShopItem? Limit, SecondHandDto? SecondHand, string Category, List<ImportChoice> Offers);

/// <param name="MarketOn">A market abroad is on.</param>
/// <param name="Compared">Offers that may be shown and may be used for ideas.</param>
internal sealed record ImportFound(AbroadNow Now, bool MarketOn, int Compared, List<ImportProduct> Products, bool CostsSet);

/// <summary>
/// Ideas from the USA (docs/PLAN_0.11.md, section 8.1), from the database: the Georgian products with a US offer paired with them by the owner's "Same" or by
/// a shop's code, of sources whose copy may be used for ideas (eBay; Best Buy's is for display only, section 6.3). Georgian ideas do not change.
/// </summary>
internal static class ImportIdeas
{
    /// <summary>The cheapest current new price of a Georgian shop that a US offer is set against: "Check it first" and a price far from its kind never count.</summary>
    internal static ShopItem? LimitOf(ShopRow row) =>
        row.Sellable.Where(i => !i.IsFarFromKind && i.ReadOn is not (ShopItem.Typed or ShopItem.Saved) && i.Condition == ShopCondition.New)
            .OrderBy(i => i.Price).ThenBy(i => i.Id).FirstOrDefault();

    /// <summary>Own history judges a price after so many days (docs/PRODUCT_SHOPS.md).</summary>
    private const int EarlyDays = 14;
    private static readonly IReadOnlySet<string> Food = ShopKinds.WithDescendants("food");

    /// <summary>Sources of the markets that are on whose offers may be used for ideas.</summary>
    public static List<string> Sources(AbroadNow now) => [.. AbroadCatalog.Sources.Where(s => !s.PairsByCodes && now.Markets.Contains(s.Market)).Select(s => s.Code)];

    /// <param name="sellAt">The site where the owner sells: its costs count too.</param>
    /// <param name="displayOnly">
    /// Also Best Buy, paired by the codes it prints, for USA vs Georgia only (docs/PLAN_0.14.md, section 7.5): its copy is for display, never for ideas.
    /// </param>
    public static async Task<ImportFound> FindAsync(AppDbContext db, AbroadNow now, ShopSettings shopSettings, string? sellAt, CancellationToken ct, bool displayOnly = false)
    {
        var profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);
        var costsSet = profiles.Values.Any(p => p.CostsSet && p.Category is Categories.General or Categories.Electronics);
        if (now.Markets.Count == 0 || now.Rate is not { } rate)
            return new(now, now.Markets.Count > 0, 0, [], costsSet);
        var sources = Sources(now);
        var offers = AbroadPairing.Shown(db, now).Where(o => sources.Contains(o.SourceCode));
        var compared = await offers.Select(o => new { o.SourceCode, o.ExternalId }).Distinct().CountAsync(ct);
        var same = await db.MarketPairs.AsNoTracking().Where(p => p.Answer == PairAnswer.Same).Select(p => new { p.ProductId, p.UsKey }).ToListAsync(ct);
        (List<long> Ids, List<HeldOffer> Held) display = displayOnly ? await DisplayOnlyAsync(db, now, ct) : ([], []);
        if (same.Count == 0 && display.Ids.Count == 0)
            return new(now, true, compared, [], costsSet);

        var keys = same.Select(p => p.UsKey).Distinct().ToList();
        var held = (await AbroadPairing.HeldAsync(db, now, AbroadPairing.WithKeys(offers, keys), ct)).Concat(display.Held).ToList();
        // US shop items the owner said are the same: new, in stock, seen in the last 8 days (docs/PLAN_0.14.md, section 7.4).
        var usHeld = await UsShopOffers.HoldAsync(db, now, await UsShopOffers.WithKeysAsync(db, keys, await UsShopOffers.HiddenAsync(db, now.Settings, ct), now.Day, fresh: true, ct), ct);
        compared += usHeld.Count;
        var ids = same.Select(p => p.ProductId).Concat(display.Ids).Distinct().ToList();
        var answers = (await db.MarketPairs.AsNoTracking().Where(p => ids.Contains(p.ProductId)).ToListAsync(ct)).ToLookup(p => p.ProductId);
        var sides = await AbroadPairing.SidesAsync(db, ids, now.Day, ct);
        var own = (await db.AbroadSearches.AsNoTracking().Where(s => s.ProductId != null && ids.Contains(s.ProductId.Value)).Select(s => new { s.Id, s.ProductId }).ToListAsync(ct))
            .ToLookup(s => s.ProductId!.Value, s => s.Id);
        var searches = await AbroadShown.SearchesAsync(db, held.Select(h => h.Row), ct);
        var rows = (await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), now.Day, ct)).ToDictionary(r => r.Product.Id);
        var used = rows.Values.Any(r => UsedGoods.Comparable(r.Product)) ? await UsedGoods.LoadAsync(db, now.Day, ct) : new UsedGoods([]);
        var import = now.Settings.Import;

        var products = new List<ImportProduct>();
        foreach (var id in ids.Order())
        {
            if (!sides.TryGetValue(id, out var side) || !rows.TryGetValue(id, out var row))
                continue;
            var mine = own[id].ToHashSet();
            var said = answers[id].ToList();
            var paired = held.Select(h => (Held: h, Line: AbroadPairing.Match(h, side.Side, said, now.Day)))
                .Where(x => x.Line is { Way: PairWay.Said or PairWay.Barcode or PairWay.MakerCode })
                .OrderBy(x => x.Held.Row.SearchId is { } s && mine.Contains(s) ? 0 : 1).ToList();
            // Of several US shops, the cheapest landed is used, and says of how many shops it is the cheapest (docs/PLAN_0.14.md, section 7.4).
            var usPaired = usHeld.Select(h => (Held: h, Line: AbroadPairing.Match(h, side.Side, said, now.Day))).Where(x => x.Line is { Way: PairWay.Said }).ToList();
            var usSources = usPaired.Select(x => x.Held.Row.SourceCode).Distinct().ToList();
            if (usPaired.Count > 0)
            {
                var cheapest = usPaired.OrderBy(x => x.Held.Dto.LandedResellGel ?? decimal.MaxValue).ThenBy(x => x.Held.Dto.PriceUsd).ThenBy(x => x.Held.Row.Id).First();
                var dto = cheapest.Held.Dto with { Shop = cheapest.Held.Dto.Shop! with { Shops = usSources.Count, OldestSeenAt = usPaired.Min(x => x.Held.Dto.SeenAt) } };
                paired.Add((cheapest.Held with { Dto = dto }, cheapest.Line! with { Offer = dto }));
            }
            if (paired.Count == 0)
                continue;

            // The cheapest current new price of a Georgian shop: "Check it first" and a price far from its kind never count.
            var limit = LimitOf(row);
            // A cheaper one to check first makes the product a question, as in Georgian ideas (ShopRow.ResellState).
            var doubted = limit is not null && row.Main.Exists(i => i.Verdict == ShopVerdict.CheckFirst && !i.IsFarFromKind && i.Condition == ShopCondition.New
                && i.PriceFor == limit.PriceFor && i.Price < limit.Price);
            var kind = row.Kind;
            var category = ResellIdeas.CategoryOf(kind.Code);
            var profile = profiles.GetValueOrDefault(category);
            var negotiation = profile?.NegotiationPct ?? SecondHandPrices.DefaultNegotiation;
            var secondHand = UsedGoods.Comparable(row.Product)
                ? SecondHandPrices.For(used, row.Product, limit?.Title ?? row.Items.FirstOrDefault()?.Title ?? "", negotiation, limit?.Price) : null;
            var name = limit is not null ? ShopNames.Display(row.Product, limit.Title) : ShopNames.Display(row.Product, row.Items.FirstOrDefault()?.Title ?? "");
            var neverIdea = kind.Resell == false || (kind.Keeps != true && Food.Contains(kind.Code));

            var choices = paired.ConvertAll(x =>
            {
                var offer = x.Held.Row;
                var parcel = AbroadShown.Parcel(offer, searches.GetValueOrDefault(offer.SearchId ?? 0), import);
                // A US shop is named by its own name, and says no shipping.
                LandedOffer Bought(int pieces) => x.Held.Dto.Shop is null ? AbroadShown.Offer(offer, pieces) : new(offer.Price * pieces, null, x.Held.Info.Name);
                LandedDto? ParcelOf(int pieces) => LandedCost.Of(Bought(pieces), AbroadShown.Times(parcel, pieces), import, rate, now.Day, LandedUse.Resell);
                var landed = ParcelOf(1);
                var total = landed?.TotalGel;
                var (costs, fee, _) = ResaleMath.Saved(profile, 1, total ?? 0, sellAt);
                var facts = new ImportFacts(id, kind.Code, offer.Condition, x.Line!.Way is PairWay.Barcode or PairWay.MakerCode,
                    landed?.Parts.FirstOrDefault(p => p.Part == LandedPart.Duty) is { Estimate: false }, total, limit?.Price,
                    secondHand is { State: SecondHandState.Known } known ? known.Price : null, negotiation, costs.Sum(c => c.AmountGel), fee,
                    kind.Large == true, neverIdea, offer.SourceCode)
                {
                    LandedOf = n => ParcelOf(n)?.TotalGel, Arrives = landed?.Arrives?.To, OfferId = offer.Id, Name = name, Doubted = doubted,
                };
                return new ImportChoice(x.Held, x.Line, landed, facts, ParcelOf)
                {
                    OwnOf = () => LandedCost.Of(Bought(1), AbroadShown.Times(parcel, 1), import, rate, now.Day, LandedUse.Own),
                    UsSources = x.Held.Dto.Shop is null ? [] : usSources,
                };
            });
            products.Add(new(row, limit, secondHand, category, choices));
        }
        return new(now, true, compared, products, costsSet);
    }

    /// <summary>Best Buy's offers that may be shown, and the products its barcodes and maker codes point to. For USA vs Georgia only.</summary>
    private static async Task<(List<long> Ids, List<HeldOffer> Held)> DisplayOnlyAsync(AppDbContext db, AbroadNow now, CancellationToken ct)
    {
        var byCodes = AbroadCatalog.Sources.Where(s => s.PairsByCodes && now.Markets.Contains(s.Market)).Select(s => s.Code).ToList();
        var held = await AbroadPairing.HeldAsync(db, now, AbroadPairing.Shown(db, now).Where(o => byCodes.Contains(o.SourceCode)), ct);
        var gtins = held.Select(h => h.Row.Gtin13).OfType<string>().Distinct().ToList();
        var makers = held.Select(h => h.Row.MakerKey).OfType<string>().Distinct().ToList();
        if (gtins.Count == 0 && makers.Count == 0)
            return ([], held);
        var ids = await db.ShopProducts.AsNoTracking().Where(p => (p.Barcode != null && gtins.Contains(p.Barcode)) || (p.ModelKey != null && makers.Contains(p.ModelKey)))
            .Select(p => p.Id).ToListAsync(ct);
        ids.AddRange(await db.ShopItems.AsNoTracking().Where(i => i.Barcode != null && gtins.Contains(i.Barcode)).Select(i => i.ProductId).Distinct().ToListAsync(ct));
        return ([.. ids.Distinct()], held);
    }

    /// <summary>
    /// The first offer of the product in the source's own order that passes the rules with this risk, never the cheapest picked by us (section 8.1). Null: none
    /// passes; <paramref name="fell"/> says why the first one does not.
    /// </summary>
    public static (ImportChoice Choice, ImportVerdict Verdict)? Pick(ImportProduct product, NicheRisk risk, decimal smallestGel, bool large, out ImportFell? fell)
    {
        fell = null;
        foreach (var choice in product.Offers)
        {
            var verdict = ImportJudge.Judge(choice.Facts, risk, smallestGel, large);
            if (verdict.One is not null)
                return (choice, verdict);
            fell ??= verdict.Fell;
        }
        return null;
    }

    /// <summary>The line of a tab, the budget or a niche.</summary>
    public static ImportIdeaDto Idea(ImportProduct product, ImportChoice choice, ImportVerdict verdict, DateOnly today)
    {
        var (one, landed) = (verdict.One!, choice.Landed!);
        var limit = product.Limit!;
        var judgeOn = TbilisiTime.DayOf(limit.FirstSeenAt).AddDays(EarlyDays) is var day && day > today ? day : (DateOnly?)null;
        return new(choice.Offer.Dto, choice.Pair.Way!.Value, choice.Pair.Why, landed, ShopViewService.ToLine(product.Row, limit), one.Sell, verdict.SellFrom, one.SellLessPct,
            one.CostsGel, verdict.Candidate!.FeePct, one.BreakEven, one.LeftOver, one.Ratio, landed.Arrives!,
            ImportJudge.Against(landed.Estimates, AbroadCatalog.UsVersionNotes(product.Row.Product.KindCode), landed.Arrives!, !landed.Exempt),
            judgeOn, product.Category, product.SecondHand);
    }
}

/// <summary>"From the USA" of Buy to resell (docs/PLAN_0.11.md, section 8.1). Built per request from the short copies; no table of its own.</summary>
internal sealed class ImportService(AppDbContext db, TimeProvider clock) : IImportService
{
    private const int PageSize = 20;

    public async Task<ImportIdeasDto> GetIdeasAsync(ImportQuery query, CancellationToken ct)
    {
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        var shops = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var risk = query.Risk ?? shops.Niches.Risk;
        var found = await ImportIdeas.FindAsync(db, now, shops, null, ct);
        var niche = NicheKey.Parse(query.Niche);
        HashSet<string>? kinds = niche is not null ? [niche.Kind] : query.Niche is not null ? [] : ShopKinds.Find(query.Kind) is { } kind ? [.. ShopKinds.WithDescendants(kind.Code)] : null;

        var ideas = new List<ImportIdeaDto>();
        var fell = new Dictionary<ImportFell, int>();
        foreach (var product in found.Products.Where(p => (kinds is null || kinds.Contains(p.Row.Product.KindCode))
                     && niche?.Matches(p.Row.Product.Condition, p.Row.Product.Brand, p.Row.Product.Facts) != false))
        {
            if (ImportIdeas.Pick(product, risk, shops.SmallestDifferenceGel, shops.Niches.Large, out var why) is { } picked)
            {
                if (!(picked.Choice.Landed!.TotalGel > query.Money))
                    ideas.Add(ImportIdeas.Idea(product, picked.Choice, picked.Verdict, now.Day));
            }
            else if (why is { } code)
                fell[code] = fell.GetValueOrDefault(code) + 1;
        }
        var sorted = ideas.OrderByDescending(i => i.LeftOver).ThenByDescending(i => i.Ratio).ThenBy(i => i.Limit.ProductId).ToList();
        return new(found.MarketOn, now.Rate?.ValidFrom, risk, [.. sorted.Skip((query.Page - 1) * PageSize).Take(PageSize)], sorted.Count, query.Page, PageSize,
            found.Compared, found.Products.Count, [.. fell.OrderByDescending(f => f.Value).ThenBy(f => f.Key).Select(f => new ImportFellDto(f.Key, f.Value))], found.CostsSet);
    }

    private const int BoardPageSize = 10;

    /// <summary>
    /// USA vs Georgia (docs/PLAN_0.12.md, section 12; docs/PLAN_0.14.md, section 7.5): every product of <see cref="ImportIdeas.FindAsync"/> with an offer of
    /// the chosen source, no rule of ideas applied. eBay in its own order (the search, then eBay's rank); US shops by name, each row the cheapest landed of
    /// its US shops; never sorted by the difference. Nothing is written.
    /// </summary>
    public async Task<DashboardUsaDto> GetBoardAsync(UsaQuery query, UsaEbayDto ebay, CancellationToken ct)
    {
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        var shops = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var found = await ImportIdeas.FindAsync(db, now, shops, null, ct, displayOnly: query.Source == AbroadShown.BestBuy);
        bool Of(ImportChoice c) => query.Source == UsaQuery.UsShops ? c.Offer.Dto.Shop is not null : c.Offer.Row.SourceCode == query.Source;
        var all = found.Products.Select(p => (Product: p, Choice: p.Offers.FirstOrDefault(Of))).Where(x => x.Choice is not null).ToList();
        var kinds = all.GroupBy(x => x.Product.Row.Product.KindCode).Select(g => new UsaKindDto(g.Key, g.First().Product.Row.Kind.Name, g.Count()))
            .OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
        HashSet<string>? only = query.Kind is null ? null : [.. ShopKinds.WithDescendants(query.Kind)];
        var chosen = all.Where(x => only is null || only.Contains(x.Product.Row.Product.KindCode)).ToList();
        var ordered = query.Source == UsaQuery.UsShops
            ? chosen.OrderBy(x => x.Choice!.Facts.Name, StringComparer.Ordinal).ThenBy(x => x.Product.Row.Product.Id)
            : chosen.OrderBy(x => x.Choice!.Offer.Row.SearchId ?? 0).ThenBy(x => x.Choice!.Offer.Row.SourceRank ?? int.MaxValue).ThenBy(x => x.Choice!.Offer.Row.Id);
        var rows = ordered.Select(x =>
            {
                var choice = x.Choice!;
                var landed = query.Use == LandedUse.Own ? choice.OwnOf() : choice.Landed;
                var line = x.Product.Limit is { } limit ? ShopViewService.ToLine(x.Product.Row, limit) : null;
                var (gel, pct) = UsaBoard.Difference(landed?.TotalGel, line?.Price.Price);
                var product = x.Product.Row.Product;
                return new UsaRowDto(product.Id, choice.Facts.Name, product.KindCode, x.Product.Row.Kind.Name, choice.Offer.Dto, choice.Pair.Way!.Value, choice.Pair.Why,
                    landed, line?.Price, line?.ShopCount ?? 0, choice.Facts.Doubted, gel, pct);
            }).ToList();
        var counts = UsaBoard.Count([.. rows.Select(r => (r.Landed?.TotalGel, r.Georgia?.Price))]);
        // What the numbers rest on: every US shop of a row, not only its cheapest; and the newest and the oldest of their prices.
        var sources = chosen.SelectMany(x => x.Choice!.UsSources.Count > 0 ? x.Choice.UsSources : [x.Choice.Offer.Row.SourceCode]).Distinct().Count();
        var seen = rows.Select(r => r.Offer.SeenAt).Concat(rows.Select(r => r.Offer.Shop?.OldestSeenAt).OfType<DateTimeOffset>()).ToList();
        var usShops = new UsaShopsDto(now.Settings.UsShops.On, await UsBudget.ReadShopsAsync(db, now.Settings, ct));
        return new(found.MarketOn, ebay, now.Rate?.ValidFrom, query.Use, query.Kind, kinds, counts,
            [.. rows.Skip((query.Page - 1) * BoardPageSize).Take(BoardPageSize)], rows.Count, query.Page, BoardPageSize, found.Compared, clock.GetUtcNow(),
            query.Source, usShops, sources, seen.Count > 0 ? seen.Max() : null, seen.Count > 0 ? seen.Min() : null);
    }
}
