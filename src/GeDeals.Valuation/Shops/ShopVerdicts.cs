using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <param name="Periods">The oldest first.</param>
internal sealed record ShopOffer(ShopItem Item, bool OwnSite, IReadOnlyList<ShopPrice> Periods);

/// <param name="Price">The middle price per unit of the kind.</param>
/// <param name="Count">Of so many different things with a current price.</param>
internal sealed record KindMiddle(decimal Price, string Unit, int Count);

internal sealed record ShopJudgement(ShopVerdict Verdict, List<ShopFact> Facts, bool CheckSize = false, short Rank = ShopVerdicts.RestRank, decimal RankPct = 0);

/// <summary>Is it a good price? (docs/PRODUCT_SHOPS.md, section 4, and docs/TECHNICAL_SHOPS.md, section 7). Nobody has seen these numbers with prices of many weeks yet.</summary>
internal static class ShopVerdicts
{
    /// <summary>Below this part of the next price it is more often an error than a good price.</summary>
    internal const decimal Question = 0.6m;
    private const decimal CheaperElsewhere = 0.95m, AboveUsual = 1.10m;
    /// <summary>Below this part of the middle of its kind a size is probably wrong.</summary>
    private const decimal WrongSize = 0.08m;
    /// <summary>So many times the middle of its kind, and its size is wrong too.</summary>
    private const decimal WrongSizeAbove = 20;
    private const decimal CheapUnit = 0.9m;
    private const int FewestForWrongSize = 5, FewestForKind = 8, FewestShops = 2;
    /// <summary>Two prices that are so near to each other are the same one.</summary>
    private const decimal Near = 0.1m;
    /// <summary>A second look on a later day shows that a half price is no error.</summary>
    private const int LooksAgainstQuestion = 2;
    private const int FallDays = 30, LimitDays = 21;
    /// <summary>
    /// A piece price so many times above or below the middle of its kind may be another thing or a wrong price (docs/PLAN_0.10.md, section 5.2). Not 30 or 50:
    /// those flagged too many real goods on real data, and a band for the price per unit was dropped for the same reason (docs/TECHNICAL_SHOPS.md, section 28).
    /// </summary>
    internal const decimal FarTimes = 100;
    /// <summary>With fewer things of the kind its middle says too little.</summary>
    internal const int FewestForFar = 30;
    internal const short RestRank = 5, QuestionRank = 6;

    /// <summary>One price for each shop: that of its own site, else the cheapest that another site names. Only current ones that the app did not get typed, and not what the customer called something else.</summary>
    /// <param name="offers">All of one product.</param>
    public static List<T> OnePerShop<T>(IReadOnlyCollection<T> offers, Func<T, ShopItem> item, Func<T, bool> ownSite, DateOnly today) =>
        [.. offers.Where(o => item(o).ReadOn != ShopItem.Typed && item(o).StateOf(today) == ShopState.Current && !IsOther(item(o), offers.Select(item)))
            .GroupBy(o => (item(o).ShopCode, item(o).PriceFor))
            .Select(g => g.OrderByDescending(ownSite).ThenBy(o => item(o).Price).ThenBy(o => item(o).Id).First())
            .OrderBy(o => item(o).Price).ThenBy(o => item(o).Id)];

    /// <summary>The same price of the same shop, perhaps read on another site. What is known of one is true for the other.</summary>
    private static IEnumerable<ShopItem> SamePrice(ShopItem item, IEnumerable<ShopItem> all) =>
        all.Where(i => (i.ShopCode, i.Price, i.PriceFor) == (item.ShopCode, item.Price, item.PriceFor) && i.ReadOn != ShopItem.Typed).Append(item);

    /// <summary>The customer looked at this price: "It is something else".</summary>
    internal static bool IsOther(ShopItem item, IEnumerable<ShopItem> all) => SamePrice(item, all).Any(i => i.LeftOut && i.CheckedPrice == i.Price);

    internal static bool IsRight(ShopItem item, IEnumerable<ShopItem> all) => SamePrice(item, all).Any(i => !i.LeftOut && i.CheckedPrice == i.Price);

    /// <summary>The earlier price that pricechek.ge saw. With another price than there it says nothing about the one of the shop itself.</summary>
    internal static decimal? Earlier(ShopItem item, IEnumerable<ShopItem> all) =>
        SamePrice(item, all).FirstOrDefault(i => i.ReadOn == SourceCodes.Pricechek && i.OldPrice is not null)?.OldPrice;

    /// <summary>
    /// Pages with the prices of all shops are read again after 14 days. Until then an old price can answer a question or take an idea away. It is never the reason for anything.
    /// </summary>
    internal static bool ProbablyStillAsks(ShopItem item, DateOnly today) => item.StateOf(today) is ShopState.Current or ShopState.Old && item.SeenOn >= today.AddDays(-LimitDays);

    /// <param name="offers">All of one product.</param>
    /// <param name="goodPct">So many percent below is a good price.</param>
    /// <param name="middle">Null when the things of the kind cannot be compared by unit.</param>
    /// <param name="pieces">The middle price of one piece of the kind. Null: not known.</param>
    public static Dictionary<long, ShopJudgement> Judge(IReadOnlyList<ShopOffer> offers, DateOnly today, int goodPct, KindMiddle? middle, KindMiddle? pieces = null)
    {
        var main = OnePerShop(offers, o => o.Item, o => o.OwnSite, today);
        var result = new Dictionary<long, ShopJudgement>();
        foreach (var offer in offers.Where(o => o.Item.StateOf(today) != ShopState.Current))
            result[offer.Item.Id] = new(ShopVerdict.TooEarly, offer.Item.StateOf(today) == ShopState.Ended ? [new(ShopFactCode.OfferEnded, Day: offer.Item.OfferUntil)] : []);
        // A price for 1 m² is never compared with one for a box.
        foreach (var unit in offers.Where(o => !result.ContainsKey(o.Item.Id)).GroupBy(o => o.Item.PriceFor))
            JudgeUnit([.. unit], [.. main.Where(o => o.Item.PriceFor == unit.Key)], [.. offers.Select(o => o.Item).Where(i => i.PriceFor == unit.Key && ProbablyStillAsks(i, today))],
                goodPct, today, middle, pieces, result);
        return result;
    }

    private static void JudgeUnit(
        List<ShopOffer> offers, List<ShopOffer> main, List<ShopItem> asked, int goodPct, DateOnly today, KindMiddle? middle, KindMiddle? pieces, Dictionary<long, ShopJudgement> result)
    {
        var usual = offers.ToDictionary(o => o.Item.Id, o => UsualPrice.Of(o.Periods));
        var questions = new Dictionary<long, ShopFact>();
        var shops = main.Select(o => o.Item).ToList();
        var items = offers.ConvertAll(o => o.Item);
        var right = items.Where(i => IsRight(i, items)).Select(i => i.Id).ToHashSet();
        foreach (var offer in offers.Where(o => !right.Contains(o.Item.Id)))
            if ((FarFromKind(offer.Item, pieces) ?? AgainstItself(offer, usual[offer.Item.Id], items, asked)) is { } question)
                questions.Add(offer.Item.Id, question);
        main.RemoveAll(o => questions.ContainsKey(o.Item.Id));
        bool MustLook(ShopItem item, ShopItem next) => item.Price < Question * next.Price && !right.Contains(item.Id) && !IsSurelySame(item, next);
        while (main.Count >= 2 && MustLook(main[0].Item, main[1].Item))
        {
            questions.Add(main[0].Item.Id, AtShop(ShopFactCode.CheckShop, main[0].Item, main[1].Item));
            main.RemoveAt(0);
        }
        // Typed prices and second places of a shop are judged too, but nothing is judged by them.
        foreach (var x in offers.Select(o => o.Item).Where(i => !questions.ContainsKey(i.Id)))
            if (main.Find(o => o.Item.ShopCode != x.ShopCode) is { } next && MustLook(x, next.Item))
                questions.Add(x.Id, AtShop(ShopFactCode.CheckShop, x, next.Item));

        var doubtful = shops.FindAll(i => questions.ContainsKey(i.Id));
        foreach (var offer in offers)
        {
            var item = offer.Item;
            var facts = new List<ShopFact>();
            // Ayran is sold by the litre in a kind that is compared by the kilo.
            var unitPrice = item.Unit == middle?.Unit ? item.UnitPrice : null;
            var checkSize = ShopSize.IsProbablyFor100Grams(item)
                || (middle is { Count: >= FewestForWrongSize } && (unitPrice < WrongSize * middle.Price || unitPrice > WrongSizeAbove * middle.Price));
            if (questions.GetValueOrDefault(item.Id) is var question && (question is not null || IsOther(item, items)))
            {
                if (question is not null)
                    facts.Add(question);
                AddSaid(facts, item, items);
                result[item.Id] = new(ShopVerdict.CheckFirst, facts, checkSize, QuestionRank);
                continue;
            }
            var verdict = VerdictOf(item, [.. main.Select(o => o.Item).Where(i => i.ShopCode != item.ShopCode)], usual[item.Id], goodPct, facts);
            if (verdict == ShopVerdict.TooEarly && UsualPrice.LowestSeen(offer.Periods) is var (seen, seenDays) && item.Price <= (1 - goodPct / 100m) * seen)
            {
                facts.Add(new(ShopFactCode.LowestSeen, seen, Below(item.Price, seen), seenDays));
                verdict = ShopVerdict.LowestSeen;
            }
            var goodBy = verdict == ShopVerdict.GoodPrice ? facts.Max(f => f.Percent) : null;
            AddHistory(facts, offer, usual[item.Id], verdict);
            facts.AddRange(doubtful.Where(d => d.ShopCode != item.ShopCode && d.Price < item.Price).Select(d => new ShopFact(ShopFactCode.DoubtfulOther, d.Price, Shop: d.ShopCode)));
            if (main.Count >= 2 && main[0].Item == item && main[1].Item.Price > item.Price)
                facts.Add(AtShop(ShopFactCode.CheapestOf, item, main[1].Item) with { Count = main.Count });
            if (unitPrice is { } perUnit && !checkSize && middle is { Count: >= FewestForKind } && perUnit <= CheapUnit * middle.Price)
                facts.Add(new(ShopFactCode.UnitBelowKind, middle.Price, Below(perUnit, middle.Price), middle.Count));
            AddFall(facts, offer, usual[item.Id], today);
            AddSaid(facts, item, items);

            // A fall counts only so far as it goes below the usual price: it can have been raised for some days before.
            var belowUsual = usual[item.Id] is { } known ? Below(item.Price, known.Price) : (decimal?)null;
            var (rank, pct) = goodBy is { } good ? (1, good)
                : Percent(facts, ShopFactCode.SawFall, ShopFactCode.EarlierOnPricechek) is { } fall && belowUsual is null or > 0 ? (2, Math.Min(fall, belowUsual ?? fall))
                : Percent(facts, ShopFactCode.CheapestOf) is { } cheapest ? (3, cheapest)
                : Percent(facts, ShopFactCode.UnitBelowKind) is { } unit ? (4, unit)
                : (RestRank, 0m);
            result[item.Id] = new(verdict, facts, checkSize, (short)rank, pct);
        }
    }

    /// <summary>Two sites have the same code, and the shop says that its price was that of the other one. So only the fall is large.</summary>
    private static bool IsSurelySame(ShopItem item, ShopItem next) =>
        ((item.Barcode is not null && item.Barcode == next.Barcode)
            || (ShopIdentity.CodeKey(item.Brand, item.MakerCode) is { } code && code == ShopIdentity.CodeKey(next.Brand, next.MakerCode)))
        && ShopQueries.BelievableOld(item.Price, item.OldPrice) is { } old && Math.Abs(old - next.Price) <= Near * next.Price;

    /// <summary>"Far from other laptops (middle price 2,412 ₾)": 883,530 ₾ is no bargain. It stays visible, and is never the cheapest or a reference.</summary>
    internal static ShopFact? FarFromKind(ShopItem item, KindMiddle? pieces) =>
        item.PriceFor == PriceFor.Piece && pieces is { Count: >= FewestForFar } p && (item.Price > FarTimes * p.Price || item.Price * FarTimes < p.Price)
            ? new(ShopFactCode.FarFromKind, p.Price, Count: p.Count) : null;

    private static ShopFact? AgainstItself(ShopOffer offer, UsualPrice? usual, List<ShopItem> all, List<ShopItem> asked)
    {
        var item = offer.Item;
        // pricechek.ge has put several shops together, and this one is not far below the next of them. So it is the same thing.
        var next = asked.Where(i => i.ReadOn == SourceCodes.Pricechek && i.ShopCode != item.ShopCode).Min(i => (decimal?)i.Price);
        return Earlier(item, all) is { } earlier && item.Price < Question * earlier && !(item.Price >= Question * next)
                ? new(ShopFactCode.CheckEarlier, earlier, Below(item.Price, earlier))
            : usual is { } u && item.Price < Question * u.Price && offer.Periods[^1].LookDays < LooksAgainstQuestion
                ? new(ShopFactCode.CheckUsual, u.Price, Below(item.Price, u.Price), u.Days)
            : null;
    }

    /// <param name="others">One for each other shop, the cheapest first.</param>
    private static ShopVerdict VerdictOf(ShopItem item, List<ShopItem> others, UsualPrice? usual, int goodPct, List<ShopFact> facts)
    {
        if (others.Count > 0 && others[0].Price <= CheaperElsewhere * item.Price)
        {
            facts.Add(new(ShopFactCode.CheaperAt, others[0].Price, Below(others[0].Price, item.Price), Shop: others[0].ShopCode));
            return ShopVerdict.CheaperElsewhere;
        }
        var good = 1 - goodPct / 100m;
        if (usual is not null && item.Price <= good * usual.Price)
            facts.Add(new(ShopFactCode.BelowUsual, usual.Price, Below(item.Price, usual.Price), usual.Days));
        if (others.Count >= FewestShops && MarketMath.Round(MarketMath.Median([.. others.Select(o => o.Price)])) is var middle && item.Price <= good * middle)
            facts.Add(new(ShopFactCode.BelowShops, middle, Below(item.Price, middle), others.Count));
        return facts.Count > 0 ? ShopVerdict.GoodPrice
            : usual is null ? ShopVerdict.TooEarly
            : item.Price >= AboveUsual * usual.Price ? ShopVerdict.AboveUsual
            : ShopVerdict.Normal;
    }

    private static void AddHistory(List<ShopFact> facts, ShopOffer offer, UsualPrice? usual, ShopVerdict verdict)
    {
        var present = offer.Periods[^1];
        if (usual is not null && !facts.Exists(f => f.Code == ShopFactCode.BelowUsual))
            facts.Add(new(ShopFactCode.Usual, usual.Price, Count: usual.Days));
        if (usual is null && offer.Periods.Count == 1 && present.Reduced && !ShopQueries.OldNotBelieved(present.Price, present.OldPrice))
            facts.Add(new(ShopFactCode.AlreadyReduced, Day: UsualPrice.First(present)));
        else if (usual is { IsPresent: true } || verdict == ShopVerdict.TooEarly)
            facts.Add(new(ShopFactCode.SinceDay, Day: UsualPrice.First(present)));
    }

    /// <summary>Only between two looks that are near to each other, and not for months. Back to the usual price is no fall.</summary>
    private static void AddFall(List<ShopFact> facts, ShopOffer offer, UsualPrice? usual, DateOnly today)
    {
        if (offer.Periods.Count < 2)
            return;
        var (before, present) = (offer.Periods[^2], offer.Periods[^1]);
        var last = UsualPrice.Last(before);
        if (before.IsLike(present) && before.Price > present.Price && last >= UsualPrice.First(present).AddDays(-ShopQueries.CurrentDays)
            && UsualPrice.First(present) >= today.AddDays(-FallDays))
            facts.Add(usual is { IsPresent: false } && present.Price >= usual.Price ? new(ShopFactCode.RaisedBefore, before.Price, Day: last)
                : new(ShopFactCode.SawFall, before.Price, Below(present.Price, before.Price), Day: last));
    }

    private static void AddSaid(List<ShopFact> facts, ShopItem item, List<ShopItem> all)
    {
        if (Earlier(item, all) is { } earlier && !facts.Exists(f => f.Code == ShopFactCode.CheckEarlier))
            facts.Add(new(ShopFactCode.EarlierOnPricechek, earlier, Below(item.Price, earlier)));
        if (item.ReadOn != SourceCodes.Pricechek && ShopQueries.BelievableOld(item.Price, item.OldPrice) is { } old)
            facts.Add(new(ShopFactCode.ShopSays, old, Below(item.Price, old)));
    }

    private static ShopFact AtShop(ShopFactCode code, ShopItem item, ShopItem other) => new(code, other.Price, Below(item.Price, other.Price), Shop: other.ShopCode);

    private static decimal? Percent(List<ShopFact> facts, params ShopFactCode[] codes) => facts.Where(f => codes.Contains(f.Code)).Max(f => f.Percent);

    internal static decimal Below(decimal price, decimal other) => MarketMath.Round(100 * (1 - price / other), 1);
}
