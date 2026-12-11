using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// How ideas turned out, the rules alone (docs/PLAN_0.13.md, section 6.2). Pure: prices in, a result out. Only asking prices, so "held" means the gap
/// was still there, never that anyone earned it.
/// </summary>
internal static class IdeaJudge
{
    /// <summary>The looks, in days after the idea was written down.</summary>
    public static readonly int[] Windows = [7, 30, 90];
    /// <summary>A share and a bar need so many judged cases of a kind and window with a price (unknown ones measured nothing).</summary>
    public const int Needed = 10;
    /// <summary>Good prices written down a day, the largest gap first.</summary>
    public const int MostGoodADay = 200;
    /// <summary>A price this much the other way breaks a good price or an advice.</summary>
    private const decimal Move = 0.03m;

    public sealed record Judged(string Result, decimal? ReferenceNow = null, decimal? LowestNow = null, decimal? ChangePct = null);

    /// <summary>
    /// A chance, a budget line or an idea from the USA: held while at least half of the gap is left. With no gap then (the compared-to shop asked no more
    /// than the price), there is nothing to keep: unknown.
    /// </summary>
    public static Judged Gap(decimal price, decimal reference, decimal? referenceNow)
    {
        if (referenceNow is not { } now || reference <= price)
            return new(IdeaResults.Unknown);
        var (then, left) = (reference - price, now - price);
        var result = left <= 0 ? IdeaResults.Gone : 2 * left >= then ? IdeaResults.Held : IdeaResults.Shrank;
        return new(result, now, ChangePct: Change(reference, now));
    }

    /// <summary>A good price: broken when a like-for-like asking price of the product went more than 3% below it in the window.</summary>
    /// <param name="lowest">The lowest like-for-like price of the product seen in the window. Null: not read.</param>
    public static Judged Good(decimal price, decimal? lowest) =>
        lowest is not { } low ? new(IdeaResults.Unknown)
            : new(low < (1 - Move) * price ? IdeaResults.Gone : IdeaResults.Held, LowestNow: low, ChangePct: Change(price, low));

    /// <summary>Hold: the cheapest shop is not more than 3% lower. Sell: not more than 3% higher.</summary>
    public static Judged Hold(string advice, decimal cheapest, decimal? now)
    {
        if (now is not { } n)
            return new(IdeaResults.Unknown);
        var held = advice == HoldAdvice.Sell ? n <= (1 + Move) * cheapest : n >= (1 - Move) * cheapest;
        return new(held ? IdeaResults.Held : IdeaResults.Gone, LowestNow: n, ChangePct: Change(cheapest, n));
    }

    /// <summary>A niche: still shown with the same group, with another, or not at all.</summary>
    public static Judged Niche(string? then, string? now) =>
        new(now is null ? IdeaResults.Gone : now == then ? IdeaResults.Held : IdeaResults.Shrank);

    private static decimal? Change(decimal then, decimal now) => then <= 0 ? null : Math.Round((now / then - 1) * 100, 2);

    /// <summary>Ideas for the counts: their kind, the first day, what the look of the window found (null: not looked at yet), and how many they are.</summary>
    public sealed record Case(string Kind, DateOnly Day, string? Result, decimal? ChangePct, int Count = 1);

    /// <summary>Per kind of idea, in the fixed order of <see cref="IdeaKinds.All"/>; only kinds with an idea written down.</summary>
    public static List<IdeaKindResultDto> Kinds(IEnumerable<Case> cases, int after, DateOnly today) =>
        [.. cases.GroupBy(c => c.Kind).OrderBy(g => Array.IndexOf(IdeaKinds.All, g.Key)).Select(g => Kind(g.Key, [.. g], after, today))];

    private static IdeaKindResultDto Kind(string kind, List<Case> cases, int after, DateOnly today)
    {
        var judged = cases.FindAll(c => c.Result is not null);
        int Count(string result) => judged.Where(c => c.Result == result).Sum(c => c.Count);
        // A look whose day came but that is not done yet (before 07:00, or after the job failed) is done tomorrow at the earliest.
        var waiting = cases.Where(c => c.Result is null).Select(c => c.Day.AddDays(after)).DefaultIfEmpty().Min();
        var changes = Changes(judged);
        return new(kind, cases.Sum(c => c.Count), judged.Sum(c => c.Count), Count(IdeaResults.Held), Count(IdeaResults.Shrank), Count(IdeaResults.Gone), Count(IdeaResults.Unknown),
            Median(changes.Cast<decimal?>()), changes.Count, waiting == default ? null : waiting > today ? waiting : today.AddDays(1),
            judged.Sum(c => c.Count) - Count(IdeaResults.Unknown) >= Needed);
    }

    /// <summary>The known changes of the cases, each as many times as its cases.</summary>
    public static List<decimal> Changes(IEnumerable<Case> cases) => [.. cases.SelectMany(c => c.ChangePct is { } pct ? Enumerable.Repeat(pct, c.Count) : [])];

    public static decimal? Median(IEnumerable<decimal?> values)
    {
        var known = values.OfType<decimal>().Order().ToList();
        return known.Count == 0 ? null : Math.Round(MarketMath.Median(known), 2);
    }

    /// <summary>The first so many by the largest value, ties by the order given.</summary>
    public static List<T> Largest<T>(IEnumerable<T> items, Func<T, decimal> value, int most) => [.. items.OrderByDescending(value).Take(most)];
}
