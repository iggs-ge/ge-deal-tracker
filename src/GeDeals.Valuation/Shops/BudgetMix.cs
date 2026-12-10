using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Shops;

/// <summary>An idea that the budget may take, with what one piece costs to hold.</summary>
/// <param name="Reference">What the reason says another shop asks, or what it cost before. Never above what a shop asks now.</param>
/// <param name="Sure">The reason is another shop, and both items carry the barcode or maker code themselves (<see cref="ShopRow.Sure"/>).</param>
/// <param name="PctApart">From the reference down to the price, in percent.</param>
/// <param name="CostsEach">The saved costs of one piece.</param>
/// <param name="NegotiationPct">"Careful" sells for so much less than the reference.</param>
/// <param name="SecondHand">What used ones of it are asked for, where that is known (docs/PLAN_0.9.md, section 5). Null: we cannot say.</param>
/// <param name="PriceOf">Bought abroad: what so many pieces cost in Tbilisi as one parcel, which pays one state fee and one clearance (docs/PLAN_0.11.md,
/// section 8.2). <paramref name="Price"/> is one piece. Null: so many times <paramref name="Price"/>.</param>
/// <param name="Arrives">Bought abroad: the latest day it is in Tbilisi if bought today. Null: it can be bought here.</param>
/// <param name="OfferId">Bought abroad: the offer of the source (<paramref name="ItemId"/> is 0).</param>
internal sealed record BudgetCandidate(
    long ProductId, long ItemId, string Name, string Shop, string Kind, decimal Price, decimal Reference, ResellReason Reason, bool Sure, decimal PctApart,
    ShopStock Stock, int? StockCount, decimal CostsEach, decimal FeePct, decimal NegotiationPct, decimal? SecondHand = null,
    Func<int, decimal?>? PriceOf = null, DateOnly? Arrives = null, long? OfferId = null);

/// <param name="OneKind">"Kinds I know" holds one kind only: then a limit per kind could only leave money unplaced.</param>
/// <param name="SmallestGel">Each piece must leave at least so much.</param>
/// <param name="LatestArrival">A good bought abroad is placed only when it arrives by this day. Null: no day.</param>
internal sealed record BudgetLimits(decimal Money, NicheRisk Risk, int MostPieces, int MostKindPct, int MostShopPct, bool OneKind, decimal SmallestGel, DateOnly? LatestArrival = null)
{
    /// <summary>What comes from abroad must be here so many days before the day to sell by (docs/PLAN_0.11.md, section 8.2).</summary>
    public const int ArriveBeforeDays = 7;

    /// <param name="today">With it, goods from abroad must arrive <see cref="ArriveBeforeDays"/> before the day to sell by.</param>
    public static BudgetLimits Of(NicheChoices choices, decimal smallestGel, DateOnly? today = null) =>
        new(choices.Money, choices.Risk, choices.MostPieces, choices.MostKindPct, choices.MostShopPct, choices.Kinds.Length == 1, smallestGel,
            today?.AddDays(choices.Days - ArriveBeforeDays));
}

/// <param name="Sell">For one piece.</param>
/// <param name="SellLessPct">Less than the reference or the second-hand price, in percent.</param>
/// <param name="FromSecondHand">The second-hand price was lower and decides.</param>
/// <param name="Ratio">Left over of what is tied up, in percent.</param>
internal sealed record BudgetPick(BudgetCandidate Candidate, int Pieces, decimal TiedUp, decimal CostsGel, decimal Sell, decimal SellLessPct, bool FromSecondHand, decimal BreakEven, decimal LeftOver, decimal Ratio);

internal sealed record BudgetResult(List<BudgetPick> Picks, decimal TiedUp, decimal LeftOver, decimal NotPlaced, List<BudgetWhyDto> Why);

/// <summary>
/// "Spend my budget" (docs/PLAN_0.9.md, sections 4.2 to 4.4): the most left over for each lari first, within the limits of the customer. A simple greedy
/// choice, explained on the page in one line. Pure: candidates in, mix out. All sums by <see cref="ResaleMath"/>.
/// </summary>
internal static class BudgetMix
{
    /// <summary>More apart than this may be another thing.</summary>
    public const decimal FarApartPct = 40;

    public static decimal SmallestRatio(NicheRisk risk) => risk switch { NicheRisk.Careful => 15, NicheRisk.Normal => 10, _ => 5 };

    /// <summary>The reason may make a line with this risk. What a shop says alone never does (0.8).</summary>
    public static bool ReasonFits(BudgetCandidate c, NicheRisk risk) => risk == NicheRisk.Careful
        ? ((c.Reason == ResellReason.OtherShop && c.Sure) || c.Reason == ResellReason.OwnHistory) && c.PctApart <= FarApartPct
        : c.Reason is ResellReason.OtherShop or ResellReason.OwnHistory or ResellReason.SeenBefore;

    /// <summary>For one piece. Careful: the lower of the reference less the negotiation and the second-hand price.</summary>
    public static (decimal Sell, decimal LessPct, bool FromSecondHand) Sell(BudgetCandidate c, NicheRisk risk)
    {
        if (risk != NicheRisk.Careful)
            return (c.Reference, 0, false);
        var shop = MarketMath.Round(c.Reference * (1 - c.NegotiationPct / 100));
        return c.SecondHand is { } used && used < shop ? (used, 0, true) : (shop, c.NegotiationPct, false);
    }

    /// <summary>Of one piece, with this risk. Null: it is no line with this risk.</summary>
    public static BudgetPick? One(BudgetCandidate c, BudgetLimits limits) =>
        ReasonFits(c, limits.Risk) && c.Stock != ShopStock.SoldOut && c.StockCount is not <= 0 && Line(c, 1, limits.Risk) is var one
            && one.LeftOver >= limits.SmallestGel && one.Ratio >= SmallestRatio(limits.Risk) ? one : null;

    /// <summary>
    /// A new chance (docs/PLAN_0.9.md, section 7.2): one piece that the budget would take alone, with its risk and limits, but without the exception of
    /// the first line, so a chance never names a good that the page of the budget then refuses. Null: no chance.
    /// </summary>
    /// <param name="smallestLeft">The chosen smallest left-over of one piece.</param>
    public static BudgetPick? Chance(BudgetCandidate c, BudgetLimits limits, decimal smallestLeft) =>
        One(c, limits) is { } one && one.LeftOver >= smallestLeft && one.TiedUp <= limits.Money
            && (limits.OneKind || one.TiedUp <= limits.Money * limits.MostKindPct / 100) && one.TiedUp <= limits.Money * limits.MostShopPct / 100 ? one : null;

    public static BudgetPick Line(BudgetCandidate c, int pieces, NicheRisk risk)
    {
        var (sell, less, used) = Sell(c, risk);
        var costs = MarketMath.Round(c.CostsEach * pieces);
        var tiedUp = c.PriceOf?.Invoke(pieces) is { } parcel ? parcel + costs : ResaleMath.TiedUp(pieces, c.Price, costs);
        var left = ResaleMath.Result(pieces * sell, pieces, pieces, tiedUp, c.FeePct);
        return new(c, pieces, tiedUp, costs, sell, less, used, ResaleMath.BreakEven(pieces, tiedUp, c.FeePct), left, tiedUp == 0 ? 0 : Math.Round(100 * left / tiedUp, 2));
    }

    public static BudgetResult Make(IEnumerable<BudgetCandidate> candidates, BudgetLimits limits)
    {
        // More than 40% apart comes last: the widest gaps are the most likely to be a stale price or another thing.
        var order = candidates.Select(c => One(c, limits)).OfType<BudgetPick>()
            .OrderBy(p => p.Candidate.PctApart > FarApartPct).ThenByDescending(p => p.Ratio).ThenByDescending(p => p.LeftOver).ThenBy(p => p.Candidate.ProductId).ToList();
        var (kindMost, shopMost) = (limits.Money * limits.MostKindPct / 100, limits.Money * limits.MostShopPct / 100);
        var (kinds, shops) = (new Dictionary<string, decimal>(), new Dictionary<string, decimal>());
        var picks = new List<BudgetPick>();
        var held = new List<(BudgetLimit Code, decimal One)>();
        // A product is placed once. Its next candidate (bought here or abroad) is tried when one arrives too late or gets no piece; only an unplaced product says why.
        var heldOf = new Dictionary<long, (BudgetLimit Code, decimal One)>();
        var left = limits.Money;
        foreach (var one in order)
        {
            var c = one.Candidate;
            if (picks.Exists(p => p.Candidate.ProductId == c.ProductId))
                continue;
            if (Late(c, limits))
            {
                heldOf.TryAdd(c.ProductId, (BudgetLimit.ArrivesLate, one.TiedUp));
                continue;
            }
            var most = Math.Min(limits.MostPieces, c.Stock == ShopStock.Low ? 1 : c.StockCount ?? int.MaxValue);
            var (pieces, spent) = (0, 0m);
            BudgetLimit? stop = null;
            var more = 0m;
            while (pieces < most)
            {
                // The limits never hold back the first piece of the first line: at 500 GEL, 40% is 200, and a limit that stops the only thing bought protects nothing.
                var first = picks.Count == 0 && pieces == 0;
                var next = more = Line(c, pieces + 1, limits.Risk).TiedUp - spent;
                stop = next > left ? BudgetLimit.Money
                    : !first && !limits.OneKind && kinds.GetValueOrDefault(c.Kind) + next > kindMost ? BudgetLimit.Kind
                    : !first && shops.GetValueOrDefault(c.Shop) + next > shopMost ? BudgetLimit.Shop
                    : null;
                if (stop is not null)
                    break;
                (pieces, spent, left) = (pieces + 1, spent + next, left - next);
                kinds[c.Kind] = kinds.GetValueOrDefault(c.Kind) + next;
                shops[c.Shop] = shops.GetValueOrDefault(c.Shop) + next;
            }
            if (pieces > 0)
                picks.Add(Line(c, pieces, limits.Risk));
            // A good held back by a limit is never hidden without a word. One that took its pieces already says only that one more piece costs more than is left.
            if (stop is { } code && pieces == 0)
                heldOf.TryAdd(c.ProductId, (code, one.TiedUp));
            else if (stop == BudgetLimit.Money)
                held.Add((BudgetLimit.MorePieces, more));
        }
        held.AddRange(heldOf.Where(h => !picks.Exists(p => p.Candidate.ProductId == h.Key)).Select(h => h.Value));
        var why = held.GroupBy(h => h.Code).OrderBy(g => g.Key).Select(g => new BudgetWhyDto(g.Key, g.Count(), g.Min(h => h.One))).ToList();
        var tiedUp = picks.Sum(p => p.TiedUp);
        return new(picks, tiedUp, picks.Sum(p => p.LeftOver), limits.Money - tiedUp, why);
    }

    /// <summary>
    /// What speaks against a line, the most important first: where a buyer can buy it too, then used ones that cost less than its selling price, then a gap
    /// of more than 40%, then the doubts of the idea.
    /// </summary>
    /// <param name="evidence">Of the idea. A shop-used one below the selling price argues against the line, not for it.</param>
    public static List<ResellDoubtDto> Doubts(BudgetPick p, IEnumerable<ResellDoubtDto> against, IEnumerable<ResellEvidence> evidence)
    {
        var doubts = against.ToList();
        // Own history: the same shop sells it for this price now, to everybody.
        if (p.Candidate.Reason == ResellReason.OwnHistory && !doubts.Exists(d => d.Code == ResellDoubt.SaleIsOn))
            doubts.Insert(0, new(ResellDoubt.SameShopNow));
        var at = doubts.Count > 0 && doubts[0].Code is ResellDoubt.BuyerCanToo or ResellDoubt.SaleIsOn or ResellDoubt.SameShopNow ? 1 : 0;
        if (p.Candidate.PctApart > FarApartPct)
            doubts.Insert(at, new(ResellDoubt.FarApart));
        if (p.Candidate.SecondHand < p.Sell || evidence.Any(e => e.Code == ResellReason.Used && e.AmountGel < p.Sell))
            doubts.Insert(at, new(ResellDoubt.UsedBelow));
        return doubts;
    }

    /// <summary>Bought abroad, it would arrive after the latest day of the limits.</summary>
    public static bool Late(BudgetCandidate c, BudgetLimits limits) => c.Arrives > limits.LatestArrival;

    /// <summary>The goods of <paramref name="then"/> that <paramref name="now"/> has not, in their order.</summary>
    public static List<BudgetPick> Added(BudgetResult now, BudgetResult then) =>
        then.Picks.FindAll(p => !now.Picks.Exists(m => m.Candidate.ProductId == p.Candidate.ProductId));

    /// <summary>
    /// Where the selling price of a line comes from. When a cheaper shop lowered the reference below the reason (<see cref="ResellReasons.Limit"/>, also an offer
    /// that is not current), the reason does not ask that price: then no shop is named.
    /// </summary>
    /// <param name="secondHand">The second-hand price decides.</param>
    public static ResellEvidence SellFrom(ResellEvidence reason, decimal reference, decimal? secondHand) =>
        secondHand is { } used ? new(ResellReason.Used, used, null, null)
        : reference < reason.AmountGel ? new(ResellReason.OtherShop, reference, null, null)
        : reason with { AmountGel = reference };

    /// <summary>With no line: the next amount of the list that would place something, and how many ideas fit it.</summary>
    public static ResellNextDto? Next(IEnumerable<BudgetCandidate> candidates, BudgetLimits limits, IReadOnlyList<decimal> steps)
    {
        var fit = candidates.Select(c => One(c, limits)).OfType<BudgetPick>().ToList();
        if (fit.Count == 0)
            return null;
        var least = fit.Min(p => p.TiedUp);
        var step = steps.Where(s => s > limits.Money).Append(least).FirstOrDefault(s => s >= least);
        return new(step, fit.Count(p => p.TiedUp <= step));
    }
}
