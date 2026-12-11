using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <param name="Ideas">The best first.</param>
/// <param name="ToCheck">The fall is so large that it may be another thing.</param>
internal sealed record ResellFound(List<ResellIdeaDto> Ideas, List<ResellIdeaDto> ToCheck);

/// <summary>What another price says about one, the strongest first, and what other shops ask.</summary>
/// <param name="Reasons">Only those that can be the reason. Not yet limited by <paramref name="Limit"/>.</param>
/// <param name="Limit">Nobody pays more to a reseller than a shop asks. Null: no other shop is known.</param>
/// <param name="AtOtherShop">One of them asks it now, so this alone decides.</param>
internal sealed record ResellReasons(List<ResellEvidence> Reasons, decimal? Limit, bool AtOtherShop);

/// <summary>"Buy to resell" (docs/PLAN_0.8.md, section 4.2): differences between known prices. Nothing here is a forecast.</summary>
internal sealed class ResellIdeas(ShopSettings settings, DateOnly today)
{
    private const int HistoryWindow = 90, FewestDays = 14, FewestLooks = 3;
    /// <summary>A younger price is no doubt.</summary>
    private const int OldFrom = 3;
    private const int MostDoubts = 3;

    /// <summary>In the table finds. What was no difference when it was judged is none now, so the rules are asked only for these, the largest first.</summary>
    public const string Candidate = "gap_gel > 0", Order = "gap_gel desc, id";
    public const int MostRows = 3000;

    private static readonly IReadOnlySet<string> Food = ShopKinds.WithDescendants("food");
    private static readonly HashSet<string> Electronics = [.. ShopKinds.WithDescendants("tech"), .. ShopKinds.WithDescendants("appliances")];
    private static readonly IReadOnlySet<string> Car = ShopKinds.WithDescendants("car");
    private static readonly string[] NewerComes = ["phones", "tablets", "smart-watches", "laptops", "tvs"];

    /// <param name="rows">Of current goods.</param>
    public static async Task<ResellFound> FindAsync(AppDbContext db, IReadOnlyCollection<ShopRow> rows, ShopSettings settings, DateOnly today, CancellationToken ct)
    {
        var (ideas, filter) = (new ResellIdeas(settings, today), new ShopFilter(settings));
        var wanted = rows.Where(r => Price(r) is not null && r.Product.Condition == ShopCondition.New && r.Kind.Resell != false && (r.Kind.Keeps == true || !Food.Contains(r.Kind.Code)) && !filter.Hides(r.Product)).ToList();
        var ids = wanted.ConvertAll(r => r.Product.Id);
        var periods = (await db.ShopPrices.AsNoTracking().Where(p => ids.Contains(p.Item!.ProductId)).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct)).ToLookup(p => p.ItemId);
        var profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);
        var tracked = (await db.ShopTargets.Where(t => t.Active && t.ProductId != null).Select(t => t.ProductId!.Value).ToListAsync(ct)).ToHashSet();
        var seasons = (await ShopSeasons.LoadAsync(db, ct)).Seasons.Where(s => s.Clear).ToLookup(s => s.KindCode);

        var used = await UsedGoods.LoadAsync(db, today, ct);
        // Two shops write one phone in two ways, so they are two products. The same facts at another shop are worth a look.
        var keys = wanted.Select(r => r.Product.FactKey).OfType<string>().Select(Model).Distinct().ToList();
        var models = keys.Where(k => k.EndsWith('|')).Select(k => k.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%").ToArray();
        var elsewhere = (await db.ShopItems.AsNoTracking().Include(i => i.Product)
                .Where(i => i.ReadOn != ShopItem.Typed && (keys.Contains(i.Product!.FactKey!) || models.Any(m => EF.Functions.Like(i.Product!.FactKey!, m)))).ToListAsync(ct))
            .Where(i => i.StateOf(today) == ShopState.Current).ToLookup(i => Model(i.Product!.FactKey!));

        var found = new ResellFound([], []);
        foreach (var row in wanted)
            if (ideas.Idea(row, Price(row)!, periods, profiles, seasons[row.Kind.Code], used, tracked.Contains(row.Product.Id),
                    row.Product.FactKey is { } key && elsewhere[Model(key)].Any(i => i.ProductId != row.Product.Id && !row.Product.Apart.Contains(i.ProductId) && i.ShopCode != Price(row)!.ShopCode)) is { } idea)
                (row.ResellState() == ShopResellState.Question ? found.ToCheck : found.Ideas).Add(idea);
        return new([.. found.Ideas.OrderBy(Group).ThenByDescending(i => i.Difference).ThenBy(i => i.Line.ProductId)], [.. found.ToCheck.OrderByDescending(i => i.Difference).ThenBy(i => i.Line.ProductId)]);
    }

    /// <summary>
    /// With a model the words that are left say nothing here: "iPhone Duo e-SIM Only 256GB Night Sky" and "iPhone Duo eSIM 256GB Night Sky" are perhaps
    /// the same. Brand, kind and facts, ending with "|".
    /// </summary>
    internal static string Model(string key) => key.Split('|') is [var brand, var kind, var facts, _] && facts.Split(';').Any(f => f.StartsWith("model=", StringComparison.Ordinal))
        ? $"{brand}|{kind}|{facts}|" : key;

    /// <summary>What another shop asks now and what we saw ourselves stand before what one site says.</summary>
    private static int Group(ResellIdeaDto idea) => idea.Evidence[0].Code is ResellReason.SeenBefore ? 1 : 0;

    /// <summary>To buy at: the cheapest that is sure, or the doubtful one with the question.</summary>
    internal static ShopItem? Price(ShopRow row) =>
        (row.ResellState() == ShopResellState.Question ? row.Main.Find(i => i.Verdict == ShopVerdict.CheckFirst && i.Compares && !i.IsFarFromKind && i.Shop is { PrivateUse: false, Evidence: true }) : row.Sellable.FirstOrDefault()) is { CheckSize: false, IsFarFromKind: false } item ? item : null;

    private ResellIdeaDto? Idea(
        ShopRow row, ShopItem item, ILookup<long, ShopPrice> periods, Dictionary<string, CostProfile> profiles, IEnumerable<SeasonDto> seasons, UsedGoods used, bool tracked, bool perhapsElsewhere = false)
    {
        var (said, category) = (Reasons(row, item, [.. periods[item.Id]]), CategoryOf(row.Product));
        var (costs, fee, _) = ResaleMath.Saved(profiles.GetValueOrDefault(category), 1, item.Price);
        var breakEven = ResaleMath.BreakEven(1, ResaleMath.TiedUp(1, item.Price, costs.Sum(c => c.AmountGel)), fee);
        foreach (var reason in said.AtOtherShop ? said.Reasons.Take(1) : said.Reasons)
        {
            var reference = Math.Min(reason.AmountGel!.Value, said.Limit ?? decimal.MaxValue);
            if (!settings.IsLarge(item.Price, reference) || reference <= breakEven)
                continue;
            var lines = said.Reasons.Where(r => r != reason).Prepend(reason).ToList();
            if (used.Of(row.Product, item.Title) is [var cheapest, ..])
                lines.Add(new(ResellReason.Used, cheapest.Price, cheapest.Shop, cheapest.SeenOn));
            lines.AddRange(seasons.Where(s => s.Levels[today.Month - 1] - s.Levels[s.Lowest - 1] < s.Levels[s.Highest - 1] - s.Levels[today.Month - 1])
                .Select(s => new ResellEvidence(ResellReason.Season, null, s.Name, null)));
            if (item.ReadOn != SourceCodes.Pricechek && ShopQueries.BelievableOld(item.Price, item.OldPrice) is { } old)
                lines.Add(new(ResellReason.ShopSays, old, item.Shop!.Name, item.SeenOn));
            return new(ShopViewService.ToLine(row, item), reference, reference - item.Price, ShopVerdicts.Below(item.Price, reference), breakEven, lines,
                [.. Against(row, item, said.Limit is null, reason.Code == ResellReason.OtherShop, perhapsElsewhere).Take(MostDoubts)], category, tracked,
                UsedGoods.Comparable(row.Product) ? SecondHandPrices.For(used, row.Product, item.Title, profiles.GetValueOrDefault(category)?.NegotiationPct ?? SecondHandPrices.DefaultNegotiation, item.Price) : null);
        }
        return null;
    }

    /// <summary>The fall is large enough, whatever other shops ask. So the prices of all shops are worth a look.</summary>
    public bool IsWorthALook(ShopItem item) => ShopQueries.BelievableOld(item.Price, item.OldPrice) is { } earlier && settings.IsLarge(item.Price, earlier);

    /// <param name="periods">Of the item, the oldest first.</param>
    public ResellReasons Reasons(ShopRow row, ShopItem item, IReadOnlyList<ShopPrice> periods)
    {
        var others = row.Items.Where(i => i.ShopCode != item.ShopCode && Asks(i, item, row))
            .GroupBy(i => i.ShopCode).Select(g => g.OrderByDescending(IsCurrent).ThenByDescending(ShopRow.IsOwnSite).ThenBy(i => i.Price).ThenBy(i => i.Id).First()).OrderBy(i => i.Price).ThenBy(i => i.Id).ToList();
        var reasons = new List<ResellEvidence>();
        if (others.Find(IsCurrent) is { } next)
            reasons.Add(new(ResellReason.OtherShop, next.Price, next.Shop!.Name, next.SeenOn));
        if (OwnHistory(item, periods) is { } own)
            reasons.Add(own);
        if (ShopVerdicts.Earlier(item, row.Items) is { } earlier)
            reasons.Add(new(ResellReason.SeenBefore, earlier, "pricechek.ge", null));
        return new(reasons, others.Count == 0 ? null : others[0].Price, reasons is [{ Code: ResellReason.OtherShop }, ..]);
    }

    private bool IsCurrent(ShopItem item) => item.StateOf(today) == ShopState.Current;

    /// <summary>Another shop sells the same for this. What somebody typed is no offer of a shop.</summary>
    private bool Asks(ShopItem other, ShopItem item, ShopRow row) =>
        other.PriceFor == item.PriceFor && other.Compares && other.ReadOn != ShopItem.Typed && other.Shop is { PrivateUse: false, Evidence: true } && ShopVerdicts.ProbablyStillAsks(other, today)
        && !ShopVerdicts.IsOther(other, row.Items)
        // An old price has no verdict any more, so the question is asked again here.
        && (IsCurrent(other) ? other.Verdict != ShopVerdict.CheckFirst : ShopVerdicts.IsRight(other, row.Items) || other.Price >= ShopVerdicts.Question * item.Price);

    /// <summary>The lower of its usual price and a normal price that stood for two weeks.</summary>
    private ResellEvidence? OwnHistory(ShopItem item, IReadOnlyList<ShopPrice> periods)
    {
        if (periods.Count < 2)
            return null;
        var before = periods.Where(p => p != periods[^1] && p.IsLike(periods[^1]) && UsualPrice.IsKnown(p)).ToList();
        var stood = before.FindAll(p => !p.Reduced && p.LookDays >= FewestLooks && UsualPrice.Last(p).DayNumber - UsualPrice.First(p).DayNumber + 1 >= FewestDays
            && UsualPrice.Last(p) >= today.AddDays(-HistoryWindow)).MinBy(p => p.Price)?.Price;
        var usual = UsualPrice.Of(periods) is { IsPresent: false } u ? u.Price : (decimal?)null;
        if ((stood, usual) is (null, null))
            return null;
        var price = Math.Min(stood ?? decimal.MaxValue, usual ?? decimal.MaxValue);
        var seen = before.FindLast(p => p.Price == price);
        return new(ResellReason.OwnHistory, price, item.Shop!.Name, seen is null ? null : UsualPrice.First(seen), seen is null ? null : UsualPrice.Last(seen));
    }

    /// <param name="otherShop">The reason is what another shop asks. Everybody can buy at the cheap shop too, whether a sale is on or not (docs/PLAN_MARKET.md, section 8.1).</param>
    /// <param name="perhapsElsewhere">Another shop has a product with the same facts.</param>
    private IEnumerable<ResellDoubtDto> Against(ShopRow row, ShopItem item, bool onlyShop, bool otherShop, bool perhapsElsewhere)
    {
        if (otherShop)
            yield return new(ResellDoubt.BuyerCanToo);
        else if (ShopQueries.BelievableOld(item.Price, item.OldPrice) is not null || item.OfferUntil is not null)
            yield return new(ResellDoubt.SaleIsOn);
        if (onlyShop)
            yield return new(perhapsElsewhere ? ResellDoubt.PerhapsElsewhere : ResellDoubt.OneShop);
        if (today.DayNumber - item.SeenOn.DayNumber is >= OldFrom and var days)
            yield return new(ResellDoubt.PriceOld, days);
        if (Food.Contains(row.Kind.Code))
            yield return new(ResellDoubt.BestBefore);
        if (row.Kind.Sized is not null && item.Sizes.Count == 0)
            yield return new(ResellDoubt.SizeNotKnown);
        if (NewerComes.Contains(row.Kind.Code))
            yield return new(ResellDoubt.NewerComes);
        if (Electronics.Contains(row.Kind.Code))
            yield return new(ResellDoubt.Warranty);
    }

    /// <summary>The second-hand category whose costs count, and where a purchase of it belongs.</summary>
    public static string CategoryOf(ShopProduct product) => CategoryOf(product.KindCode);

    public static string CategoryOf(string kind) => Electronics.Contains(kind) ? Categories.Electronics : Car.Contains(kind) ? Categories.Parts : Categories.General;
}

internal sealed class ResellService(AppDbContext db, TimeProvider clock) : IResellService
{
    private const int MostToCheck = 100;
    /// <summary>Amounts of money that a person would choose.</summary>
    internal static readonly decimal[] Steps = [50, 100, 200, 500, 1_000, 2_000, 5_000, 10_000, 20_000, 50_000];

    private DateOnly Today => TbilisiTime.Today(clock);

    public async Task<ResellIdeasDto> GetIdeasAsync(ResellQuery query, CancellationToken ct)
    {
        var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var niche = NicheKey.Parse(query.Niche);
        // A niche whose key no longer reads back gives nothing, not everything.
        var kinds = niche is not null ? [niche.Kind] : query.Niche is not null ? [] : ShopKinds.Find(query.Kind) is { } kind ? ShopKinds.WithDescendants(kind.Code).ToList() : null;
        var sql = new FindSql();
        var ids = await sql.ProductsAsync(db, FindSql.And([sql.Current(Today), ResellIdeas.Candidate, kinds is null ? null : sql.AnyOf("kind_code", kinds)]), ResellIdeas.Order, ResellIdeas.MostRows, ct);
        var all = await ResellIdeas.FindAsync(db, (await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), Today, ct)).FindAll(r => niche?.Matches(r.Product.Condition, r.Product.Brand, r.Product.Facts) != false), settings, Today, ct);

        bool Wanted(ResellIdeaDto i) => (query.Evidence is null || i.Evidence[0].Code == query.Evidence) && !(i.Difference < query.Min);
        var dear = all.Ideas.FindAll(Wanted);
        var ideas = dear.FindAll(i => !(i.Line.Price.Price > query.Money));
        var sorted = (query.Sort switch
        {
            "difference" => ideas.OrderByDescending(i => i.Difference),
            "pct" => ideas.OrderByDescending(i => i.DifferencePct),
            "price" => ideas.OrderBy(i => i.Line.Price.Price),
            "seen" => ideas.OrderByDescending(i => i.Line.Price.SeenOn),
            _ => ideas.OrderBy(_ => 0),
        }).ToList();
        ResellNextDto? next = ideas.Count == 0 && dear.Count > 0 && dear.Min(i => i.Line.Price.Price) is var least && Steps.Append(least).FirstOrDefault(s => s >= least) is var step
            ? new(step, dear.Count(i => i.Line.Price.Price <= step)) : null;

        var first = await db.ShopItems.Where(i => i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved).MinAsync(i => (DateTimeOffset?)i.FirstSeenAt, ct);
        var rule = new ResellIdeas(settings, Today);
        var fallen = db.ShopItems.Where(ShopQueries.Current(Today)).Where(i => i.ReadOn == SourceCodes.Pricechek && i.OldPrice != null && (kinds == null || kinds.Contains(i.Product!.KindCode))).Select(i => i.ProductId);
        var rows = await ShopRow.LoadAsync(db, p => fallen.Contains(p.Id), Today, ct);
        var toLookAt = rows.Where(r => r.Main.Exists(i => i.ReadOn == SourceCodes.Pricechek && rule.IsWorthALook(i))).SelectMany(r => r.Items).Where(i => i.ReadOn == SourceCodes.Pricechek && i.Url is not null)
            .GroupBy(i => i.ProductId).Select(g => g.Select(i => "p/" + i.Url!.Split("/p/")[^1]).ToList()).ToList();
        var read = (await db.ShopLists.Where(l => l.SourceCode == SourceCodes.Pricechek && l.RoundDoneOn != null && l.Key.StartsWith("p/")).Select(l => l.Key).ToListAsync(ct)).ToHashSet();
        return new([.. sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)], sorted.Count, query.Page, query.PageSize,
            [.. all.ToCheck.Where(i => Wanted(i) && !(i.Line.Price.Price > query.Money)).Take(MostToCheck)], next, first is { } at ? TbilisiTime.DayOf(at) : null,
            toLookAt.Count(keys => keys.Exists(read.Contains)), toLookAt.Count, null, await db.CostProfiles.AnyAsync(p => p.CostsSet && (p.Category == Categories.General || p.Category == Categories.Electronics), ct));
    }

    public Task<SeasonsDto> GetSeasonsAsync(CancellationToken ct) => ShopSeasons.LoadAsync(db, ct);

    public async Task<ResaleSumDto> CalculateAsync(ResaleSumInputDto input, CancellationToken ct)
    {
        var profile = await db.CostProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.Category == input.Category, ct);
        var (costs, savedFee, notCounted) = ResaleMath.Saved(profile, input.Pieces, input.PriceEachGel);
        var fee = input.SellingFeePct ?? savedFee;
        var tiedUp = ResaleMath.TiedUp(input.Pieces, input.PriceEachGel, input.CostsGel ?? costs.Sum(c => c.AmountGel));

        List<ResellEvidence> choices = [];
        List<ShopItem> shops = [];
        if (input.ShopProductId is { } id && (await ShopRow.LoadAsync(db, p => p.Id == id, Today, ct)).FirstOrDefault() is { } row)
        {
            shops = row.Main.FindAll(i => i.Verdict != ShopVerdict.CheckFirst);
            if (shops.Count > 0)
            {
                var periods = await db.ShopPrices.AsNoTracking().Where(p => p.ItemId == shops[0].Id).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct);
                var settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
                var said = new ResellIdeas(settings, Today).Reasons(row, shops[0], periods);
                choices = said.Reasons.FindAll(r => r.AmountGel > input.PriceEachGel && !(r.AmountGel > said.Limit));
            }
            // What private ads ask, careful: also when it is below the price, so that a loss can be seen before buying.
            if (UsedGoods.Comparable(row.Product)
                && SecondHandOf(await UsedGoods.LoadAsync(db, Today, ct), row.Product, profile?.NegotiationPct ?? SecondHandPrices.DefaultNegotiation)
                    is { State: SecondHandState.Known } used)
                choices.Add(new(ResellReason.Used, used.Price, string.Join(", ", used.Sources), null));
        }
        return new(tiedUp, ResaleMath.BreakEven(input.Pieces, tiedUp, fee),
            input.HopedPriceGel is { } hoped ? ResaleMath.Result(input.Pieces * hoped, input.Pieces, input.Pieces, tiedUp, fee) : null,
            input.SellBy?.DayNumber - (input.BuyOn ?? Today).DayNumber, fee, costs, notCounted, profile is { CostsSet: true }, [.. shops.Select(ShopNow)], choices);
    }

    public async Task<IReadOnlyDictionary<long, ShopNowDto>> ShopsNowAsync(IReadOnlyCollection<long> productIds, CancellationToken ct) => await ShopsNowAsync(db, productIds, Today, ct);

    /// <param name="evidence">Only shops that are evidence and not for private use ("Hold or sell", docs/PLAN_0.9.md, section 6.2).</param>
    internal static async Task<IReadOnlyDictionary<long, ShopNowDto>> ShopsNowAsync(AppDbContext db, IReadOnlyCollection<long> productIds, DateOnly today, CancellationToken ct, bool evidence = false) =>
        productIds.Count == 0 ? new Dictionary<long, ShopNowDto>()
            : (await ShopRow.LoadAsync(db, p => productIds.Contains(p.Id), today, ct))
                .Select(r => (r.Product.Id, Item: r.Main.Find(i => i.Verdict != ShopVerdict.CheckFirst && (!evidence || i.Shop is { Evidence: true, PrivateUse: false }))))
                .Where(x => x.Item is not null).ToDictionary(x => x.Id, x => ShopNow(x.Item!));

    private static ShopNowDto ShopNow(ShopItem item) => new(item.Shop!.Name, item.Price, item.SeenOn);

    public async Task<SecondHandDto?> SecondHandAsync(long productId, CancellationToken ct) => (await SecondHandsAsync([productId], ct)).GetValueOrDefault(productId);

    public async Task<IReadOnlyDictionary<long, SecondHandDto>> SecondHandsAsync(IReadOnlyCollection<long> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0)
            return new Dictionary<long, SecondHandDto>();
        var products = await db.ShopProducts.AsNoTracking().Include(p => p.Items).Where(p => productIds.Contains(p.Id)).ToListAsync(ct);
        var profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);
        var used = products.Exists(UsedGoods.Comparable) ? await UsedGoods.LoadAsync(db, Today, ct) : new UsedGoods([]);
        return products.ToDictionary(p => p.Id,
            p => SecondHandOf(used, p, profiles.GetValueOrDefault(ResellIdeas.CategoryOf(p))?.NegotiationPct ?? SecondHandPrices.DefaultNegotiation));
    }

    /// <summary>
    /// With the title of a shop, the cheapest current one first, and its price as the new price when it is current. What somebody typed only without any other.
    /// </summary>
    private SecondHandDto SecondHandOf(UsedGoods used, ShopProduct product, decimal negotiationPct)
    {
        var item = TitleItem(product);
        return SecondHandPrices.For(used, product, item?.Title ?? "", negotiationPct, item?.StateOf(Today) == ShopState.Current ? item.Price : null);
    }

    private ShopItem? TitleItem(ShopProduct product) =>
        product.Items.OrderBy(i => i.ReadOn == ShopItem.Typed).ThenBy(i => i.StateOf(Today) != ShopState.Current).ThenBy(i => i.Price).ThenBy(i => i.Id).FirstOrDefault();

    /// <summary>
    /// <see cref="SecondHandAsync"/> with the first and last day the counted private ads were seen ("Help me sell", docs/PLAN_0.13.md, section 9.2).
    /// The same rule and the same ads, so the sell page and My purchases never show two asking prices. Null: no such product.
    /// </summary>
    internal async Task<(SecondHandDto Price, DateOnly? From, DateOnly? To)?> SecondHandWithDaysAsync(long productId, CancellationToken ct)
    {
        if (await db.ShopProducts.AsNoTracking().Include(p => p.Items).SingleOrDefaultAsync(p => p.Id == productId, ct) is not { } product)
            return null;
        var category = ResellIdeas.CategoryOf(product);
        var negotiation = (await db.CostProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.Category == category, ct))?.NegotiationPct ?? SecondHandPrices.DefaultNegotiation;
        var used = UsedGoods.Comparable(product) ? await UsedGoods.LoadAsync(db, Today, ct) : new UsedGoods([]);
        var ads = used.Ads(product, TitleItem(product)?.Title ?? "");
        return (SecondHandOf(used, product, negotiation), ads.Count == 0 ? null : ads.Min(a => a.SeenOn), ads.Count == 0 ? null : ads.Max(a => a.SeenOn));
    }
}
