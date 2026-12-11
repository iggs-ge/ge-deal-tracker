using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

public interface IIdeaMarkService
{
    /// <summary>Writes down the ideas of today, at most one a day for each kind and thing. Returns how many were added.</summary>
    Task<int> WriteAsync(CancellationToken ct);
    /// <summary>Judges every mark whose day + 7, + 30 or + 90 has come and that has no outcome for it, the oldest first. Returns how many were added.</summary>
    Task<int> JudgeAsync(CancellationToken ct);
    /// <param name="kind">One of <see cref="IdeaKinds"/>, or null for all.</param>
    Task<IdeasResultsDto> ResultsAsync(int after, string? kind, CancellationToken ct);
    Task<IdeaRowsDto> RowsAsync(string? kind, int page, CancellationToken ct);
}

/// <summary>
/// How ideas turned out (docs/PLAN_0.13.md, section 6). The job <c>Marks</c> writes down the ideas of the day and judges the old ones on asking prices;
/// the page counts them. Reads no site. Both tables only grow.
/// </summary>
public sealed class IdeaMarkService(AppDbContext db, TimeProvider clock) : IIdeaMarkService
{
    public const int PageSize = 20;
    /// <summary>Marks judged in one go.</summary>
    private const int Batch = 500;
    /// <summary>A price counts on a day when it was seen at most so many days before it.</summary>
    private const int FreshDays = 7;
    /// <summary>
    /// A chance, a budget line or a good price of the same item and price, an idea from the USA of the same product, and a held purchase with the same
    /// advice, is written down again only after so
    /// many days (as the messages of chances): else the same few goods would be counted as many cases.
    /// </summary>
    private const int AgainAfterDays = 14;

    private DateOnly Today => TbilisiTime.Today(clock);

    private static string Code<T>(T value) where T : Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    // ---- writing down ----

    public async Task<int> WriteAsync(CancellationToken ct)
    {
        var (today, now) = (Today, clock.GetUtcNow());
        var shops = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var marks = new List<IdeaMark>();
        IdeaMark New(string kind) => new() { Kind = kind, Day = today, WrittenAt = now };

        // Chances: lines the budget would take alone, new since yesterday.
        var since = TbilisiTime.StartOfDayUtc(today.AddDays(-1)) - ChanceService.Behind;
        var (chances, _) = await ChanceService.NewSinceAsync(db, clock, shops.Niches, shops.Chances.SmallestLeftGel, since, ct);
        var recent = today.AddDays(-AgainAfterDays);
        var told = (await db.IdeaMarks.AsNoTracking().Where(m => (m.Kind == IdeaKinds.Chance || m.Kind == IdeaKinds.Budget || m.Kind == IdeaKinds.Good) && m.Day > recent && m.ItemId != null)
            .Select(m => new { m.Kind, m.ItemId, m.Price }).ToListAsync(ct)).Select(m => (m.Kind, m.ItemId!.Value, m.Price)).ToHashSet();
        // The compared-to price is what the judge looks at later: the cheapest other shop, like for like, not the careful selling price.
        foreach (var c in chances.Select(x => x.Pick).Where(p => told.Add((IdeaKinds.Chance, p.Candidate.ItemId, (decimal?)p.Candidate.Price))))
        {
            var mark = New(IdeaKinds.Chance);
            (mark.ItemId, mark.ProductId, mark.KindCode, mark.Price, mark.Reason, mark.SourceCode) =
                (c.Candidate.ItemId, c.Candidate.ProductId, c.Candidate.Kind, c.Candidate.Price, Code(c.Candidate.Reason), c.Candidate.Shop);
            marks.Add(mark);
        }

        // Budget lines at the saved choice.
        var budget = await new BudgetService(db, clock).GetAsync(shops.Niches, [], ct);
        foreach (var line in budget.Lines)
        {
            var price = line.Idea.Line.Price;
            if (!told.Add((IdeaKinds.Budget, price.ItemId, (decimal?)price.Price)))
                continue;
            var mark = New(IdeaKinds.Budget);
            (mark.ItemId, mark.ProductId, mark.KindCode, mark.Price, mark.Reason, mark.SourceCode, mark.PriceSeenAt) =
                (price.ItemId, line.Idea.Line.ProductId, line.Idea.Line.Kind, price.Price, Code(line.SellFrom.Code), price.ShopCode, price.SeenAt);
            marks.Add(mark);
        }
        var compared = marks.FindAll(m => m.Kind is IdeaKinds.Chance or IdeaKinds.Budget);
        if (compared.Count > 0)
        {
            var (likes, periods) = await PricesAsync(compared, today, today, ct);
            foreach (var mark in compared)
                if (LowestPeriod(periods, likes, mark, today, p => p.ShopCode != mark.SourceCode) is { } lowest)
                    (mark.Reference, mark.ReferenceSeenAt) = (lowest.Price, lowest.LastAt);
        }

        // Niches on the day they are first shown (one missed day is caught up).
        var hidden = await db.NicheMarks.AsNoTracking().Where(m => m.Hidden).Select(m => m.Key).ToListAsync(ct);
        var from = today.AddDays(-1);
        foreach (var niche in await db.Niches.AsNoTracking().Where(n => n.FirstShownOn >= from && !hidden.Contains(n.Key)).OrderBy(n => n.Key).ToListAsync(ct))
        {
            var mark = New(IdeaKinds.Niche);
            (mark.Day, mark.NicheKey, mark.KindCode, mark.Reason) = (niche.FirstShownOn, niche.Key, niche.KindCode, Code(niche.State));
            marks.Add(mark);
        }

        // Good prices whose price began since yesterday, at most 200, the largest gap first.
        var began = TbilisiTime.StartOfDayUtc(today.AddDays(-1));
        var goods = await db.ShopItems.AsNoTracking()
            .Where(i => i.Verdict == ShopVerdict.GoodPrice && i.GoneOn == null && !i.PriceFrom && i.AskedIn == null && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved
                && i.Prices.Any(p => p.FirstSeenAt >= began && p.Price == i.Price))
            .Select(i => new { i.Id, i.ProductId, i.KindCode, i.ShopCode, i.Price, i.Facts, i.SeenAt }).ToListAsync(ct);
        var found = goods.Select(g => (g, Reference: g.Facts.Find(f => f.Code == ShopFactCode.BelowUsual)?.Price ?? g.Facts.Find(f => f.Code == ShopFactCode.BelowShops)?.Price))
            .Where(x => x.Reference > x.g.Price && !told.Contains((IdeaKinds.Good, x.g.Id, (decimal?)x.g.Price))).OrderBy(x => x.g.Id).ToList();
        foreach (var (g, reference) in IdeaJudge.Largest(found, x => x.Reference!.Value - x.g.Price, IdeaJudge.MostGoodADay))
        {
            var mark = New(IdeaKinds.Good);
            (mark.ItemId, mark.ProductId, mark.KindCode, mark.Price, mark.Reference, mark.SourceCode, mark.PriceSeenAt) = (g.Id, g.ProductId, g.KindCode, g.Price, reference, g.ShopCode, g.SeenAt);
            marks.Add(mark);
        }

        // From the USA, only while it is on: the landed cost to resell against the cheapest Georgian shop. A product is written again only after 14 days, as a
        // chance: its landed cost moves with the rate every day, so a price in the key would count one long offer many times.
        var abroad = await AbroadPairing.NowAsync(db, clock, ct);
        var usa = (await db.IdeaMarks.AsNoTracking().Where(m => m.Kind == IdeaKinds.Usa && m.Day > recent && m.ProductId != null).Select(m => m.ProductId!.Value).ToListAsync(ct)).ToHashSet();
        if (abroad.Markets.Count > 0)
            foreach (var product in (await ImportIdeas.FindAsync(db, abroad, shops, shops.Niches.SellAt, ct)).Products)
                if (ImportIdeas.Pick(product, shops.Niches.Risk, shops.SmallestDifferenceGel, shops.Niches.Large, out _) is { } picked
                    && picked.Choice.Landed?.TotalGel is { } landed && product.Limit is { } limit && usa.Add(product.Row.Product.Id))
                {
                    var mark = New(IdeaKinds.Usa);
                    (mark.ProductId, mark.KindCode, mark.Price, mark.Reference, mark.Reason, mark.PriceSeenAt, mark.ReferenceSeenAt) =
                        (product.Row.Product.Id, product.Row.Product.KindCode, landed, limit.Price, Code(picked.Verdict.SellFrom), picked.Choice.Offer.Row.ReadAt, limit.SeenAt);
                    marks.Add(mark);
                }

        // Hold or sell: the cheapest shop now of each held purchase, and where the facts point.
        var held = (await db.IdeaMarks.AsNoTracking().Where(m => m.Kind == IdeaKinds.Hold && m.Day > recent && m.FlipId != null)
            .Select(m => new { m.FlipId, m.Reason }).ToListAsync(ct)).Select(m => (m.FlipId!.Value, m.Reason)).ToHashSet();
        foreach (var flip in await FlipService.ToSellAsync(db, today, ct))
            if (flip is { ShopNow: { } shopNow, Hold: { } hold }
                && (hold.DaysLeft < 0 || hold.BelowLine || hold.Direction == HoldDirection.Falling) is var sell && held.Add((flip.Id, sell ? HoldAdvice.Sell : HoldAdvice.Hold)))
            {
                var mark = New(IdeaKinds.Hold);
                (mark.FlipId, mark.ProductId, mark.Price, mark.Reference, mark.Reason, mark.PriceSeenAt) =
                    (flip.Id, flip.ShopProductId, shopNow.Price, flip.BreakEvenGel, sell ? HoldAdvice.Sell : HoldAdvice.Hold, TbilisiTime.StartOfDayUtc(shopNow.SeenOn));
                marks.Add(mark);
            }

        // When the price was seen, for the marks that do not say.
        var items = marks.Where(m => m.PriceSeenAt is null && m.ItemId is not null).Select(m => m.ItemId!.Value).Distinct().ToList();
        var seen = await db.ShopItems.AsNoTracking().Where(i => items.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.SeenAt, ct);
        foreach (var mark in marks.Where(m => m.PriceSeenAt is null && m.ItemId is not null))
            mark.PriceSeenAt = seen.GetValueOrDefault(mark.ItemId!.Value);
        var products = marks.Where(m => m.KindCode is null && m.ProductId is not null).Select(m => m.ProductId!.Value).Distinct().ToList();
        var kinds = await db.ShopProducts.AsNoTracking().Where(p => products.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.KindCode, ct);
        foreach (var mark in marks.Where(m => m.KindCode is null && m.ProductId is not null))
            mark.KindCode = kinds.GetValueOrDefault(mark.ProductId!.Value);
        return await AddAsync(db, marks, ct);
    }

    /// <summary>Adds what is not written down yet: one a day for each kind and thing.</summary>
    public static async Task<int> AddAsync(AppDbContext db, IReadOnlyCollection<IdeaMark> marks, CancellationToken ct)
    {
        if (marks.Count == 0)
            return 0;
        var days = marks.Select(m => m.Day).Distinct().ToList();
        var there = (await db.IdeaMarks.AsNoTracking().Where(m => days.Contains(m.Day)).Select(m => new { m.Kind, m.Day, m.ItemId, m.ProductId, m.NicheKey, m.FlipId }).ToListAsync(ct))
            .Select(m => (m.Kind, m.Day, m.ItemId, m.ProductId, m.NicheKey, m.FlipId)).ToHashSet();
        var added = 0;
        foreach (var mark in marks)
            if (there.Add((mark.Kind, mark.Day, mark.ItemId, mark.ProductId, mark.NicheKey, mark.FlipId)))
            {
                db.IdeaMarks.Add(mark);
                added++;
            }
        await db.SaveChangesAsync(ct);
        return added;
    }

    // ---- judging ----

    public async Task<int> JudgeAsync(CancellationToken ct)
    {
        var today = Today;
        var added = 0;
        long after = 0;
        // The windows are judged in their order, so a mark has as many outcomes as windows that came, until it is judged.
        var (by7, by30, by90) = (today.AddDays(-7), today.AddDays(-30), today.AddDays(-90));
        while (true)
        {
            // Marks with a window that has come and no outcome for it, by id.
            var marks = await db.IdeaMarks.AsNoTracking().Where(m => m.Id > after && m.Day <= by7)
                .Where(m => db.IdeaOutcomes.Count(o => o.MarkId == m.Id) < (m.Day <= by90 ? 3 : m.Day <= by30 ? 2 : 1))
                .OrderBy(m => m.Id).Take(Batch).ToListAsync(ct);
            if (marks.Count == 0)
                return added;
            after = marks[^1].Id;
            var outcomes = await JudgeAsync(marks, today, ct);
            db.IdeaOutcomes.AddRange(outcomes);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            added += outcomes.Count;
        }
    }

    private sealed record Period(long ItemId, long ProductId, string ShopCode, decimal Price, PriceFor PriceFor, ShopCondition Condition, DateOnly First, DateOnly Last, DateTimeOffset LastAt);

    /// <summary>The like key of each item mark, and the prices of their products from 7 days before <paramref name="first"/> to <paramref name="last"/>.</summary>
    private async Task<(Dictionary<long, (PriceFor, ShopCondition)> Likes, ILookup<long, Period> Periods)> PricesAsync(
        IReadOnlyCollection<IdeaMark> marks, DateOnly first, DateOnly last, CancellationToken ct)
    {
        var itemIds = marks.Select(m => m.ItemId).OfType<long>().Distinct().ToList();
        var likes = (await db.ShopItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).Select(i => new { i.Id, i.PriceFor, i.Condition }).ToListAsync(ct))
            .ToDictionary(i => i.Id, i => (i.PriceFor, i.Condition));
        var productIds = marks.Select(m => m.ProductId).OfType<long>().Distinct().ToList();
        var (fromUtc, toUtc) = (TbilisiTime.StartOfDayUtc(first.AddDays(-FreshDays)), TbilisiTime.StartOfDayUtc(last.AddDays(1)));
        var periods = (await db.ShopPrices.AsNoTracking()
                .Where(p => productIds.Contains(p.Item!.ProductId) && p.LastSeenAt >= fromUtc && p.FirstSeenAt < toUtc && p.Currency == ShopMoney.Gel && !p.PriceFrom
                    && p.Item.ReadOn != ShopItem.Typed && p.Item.ReadOn != ShopItem.Saved && !p.Item.LeftOut)
                .Select(p => new { p.ItemId, p.Item!.ProductId, p.Item.ShopCode, p.Price, p.PriceFor, p.Condition, p.FirstSeenAt, p.LastSeenAt }).ToListAsync(ct))
            .Select(p => new Period(p.ItemId, p.ProductId, p.ShopCode, p.Price, p.PriceFor, p.Condition, TbilisiTime.DayOf(p.FirstSeenAt), TbilisiTime.DayOf(p.LastSeenAt), p.LastSeenAt))
            .ToLookup(p => p.ProductId);
        return (likes, periods);
    }

    private static (PriceFor, ShopCondition) Like(Dictionary<long, (PriceFor, ShopCondition)> likes, IdeaMark m) =>
        m.ItemId is { } id && likes.TryGetValue(id, out var like) ? like : (PriceFor.Piece, ShopCondition.New);

    /// <summary>The lowest price of each item on that day: the newest period begun by then and seen at most 7 days before it. The same on writing and judging.</summary>
    private static decimal? LowestOn(ILookup<long, Period> periods, Dictionary<long, (PriceFor, ShopCondition)> likes, IdeaMark m, DateOnly day, Func<Period, bool> counts) =>
        LowestPeriod(periods, likes, m, day, counts)?.Price;

    /// <summary>The period of <see cref="LowestOn"/>: its price, and when it was last seen.</summary>
    private static Period? LowestPeriod(ILookup<long, Period> periods, Dictionary<long, (PriceFor, ShopCondition)> likes, IdeaMark m, DateOnly day, Func<Period, bool> counts) =>
        m.ProductId is not { } product ? null
            : periods[product].Where(p => counts(p) && (p.PriceFor, p.Condition) == Like(likes, m) && p.First <= day && p.Last >= day.AddDays(-FreshDays))
                .GroupBy(p => p.ItemId).Select(g => g.MaxBy(p => p.First)!).Where(p => p.Price > 0).MinBy(p => p.Price);

    private async Task<List<IdeaOutcome>> JudgeAsync(List<IdeaMark> marks, DateOnly today, CancellationToken ct)
    {
        var ids = marks.ConvertAll(m => m.Id);
        var done = (await db.IdeaOutcomes.AsNoTracking().Where(o => ids.Contains(o.MarkId)).Select(o => new { o.MarkId, o.AfterDays }).ToListAsync(ct))
            .Select(o => (o.MarkId, (int)o.AfterDays)).ToHashSet();
        var due = marks.SelectMany(m => IdeaJudge.Windows.Where(w => m.Day.AddDays(w) <= today && !done.Contains((m.Id, w))).Select(w => (Mark: m, After: w))).ToList();

        var (first, last) = (due.Count == 0 ? today : due.Min(d => d.Mark.Day), due.Count == 0 ? today : due.Max(d => d.Mark.Day.AddDays(d.After)));
        var (likes, periods) = await PricesAsync(marks, first, last, ct);
        var niches = marks.Any(m => m.Kind == IdeaKinds.Niche)
            ? await db.Niches.AsNoTracking().Where(n => !db.NicheMarks.Any(k => k.Key == n.Key && k.Hidden)).ToDictionaryAsync(n => n.Key, n => Code(n.State), ct)
            : [];

        (PriceFor, ShopCondition) Like(IdeaMark m) => IdeaMarkService.Like(likes, m);
        decimal? LowestOn(IdeaMark m, DateOnly day, Func<Period, bool> counts) => IdeaMarkService.LowestOn(periods, likes, m, day, counts);

        var now = clock.GetUtcNow();
        var outcomes = new List<IdeaOutcome>();
        foreach (var (m, w) in due)
        {
            var on = m.Day.AddDays(w);
            var lost = m.Kind switch
            {
                IdeaKinds.Niche => m.NicheKey is null,
                IdeaKinds.Hold => m.FlipId is null || m.ProductId is null,
                IdeaKinds.Usa => m.ProductId is null,
                _ => m.ItemId is null || m.ProductId is null,
            } || (m.Kind != IdeaKinds.Niche && (m.Price is null || m.Reference is null));
            var judged = lost ? new IdeaJudge.Judged(IdeaResults.Unknown) : m.Kind switch
            {
                IdeaKinds.Niche => IdeaJudge.Niche(m.Reason, niches.GetValueOrDefault(m.NicheKey!)),
                IdeaKinds.Good => IdeaJudge.Good(m.Price!.Value,
                    // Any like-for-like price of the product seen after the day it was written down, until the look.
                    periods[m.ProductId!.Value].Where(p => (p.PriceFor, p.Condition) == Like(m) && p.Last > m.Day && p.First <= on).Select(p => (decimal?)p.Price).Min()),
                IdeaKinds.Hold => IdeaJudge.Hold(m.Reason ?? HoldAdvice.Hold, m.Price!.Value, LowestOn(m, on, _ => true)),
                // The compared-to shops: the others than the shop of the item to buy; from the USA any Georgian shop.
                _ => IdeaJudge.Gap(m.Price!.Value, m.Reference!.Value, LowestOn(m, on, p => p.ShopCode != m.SourceCode)),
            };
            outcomes.Add(new IdeaOutcome
            {
                MarkId = m.Id, AfterDays = (short)w, JudgedOn = on, Result = judged.Result, ReferenceNow = judged.ReferenceNow, LowestNow = judged.LowestNow,
                ChangePct = judged.ChangePct, WrittenAt = now,
            });
        }
        return outcomes;
    }

    // ---- the page ----

    public async Task<IdeasResultsDto> ResultsAsync(int after, string? kind, CancellationToken ct)
    {
        var today = Today;
        // Counted in the database (about 90,000 marks a year): the judged ones by kind, result and change, the others by kind, each with its first day.
        var marks = db.IdeaMarks.AsNoTracking().Where(m => kind == null || m.Kind == kind);
        var outcomes = db.IdeaOutcomes.AsNoTracking().Where(o => o.AfterDays == after);
        var judgedGroups = await marks.Join(outcomes, m => m.Id, o => o.MarkId, (m, o) => new { m.Kind, m.Day, o.Result, o.ChangePct })
            .GroupBy(x => new { x.Kind, x.Result, x.ChangePct }).Select(g => new { g.Key.Kind, g.Key.Result, g.Key.ChangePct, Day = g.Min(x => x.Day), Count = g.Count() })
            .ToListAsync(ct);
        var waitingGroups = await marks.Where(m => !outcomes.Any(o => o.MarkId == m.Id)).GroupBy(m => m.Kind)
            .Select(g => new { Kind = g.Key, Day = g.Min(m => m.Day), Count = g.Count() }).ToListAsync(ct);
        var cases = judgedGroups.ConvertAll(g => new IdeaJudge.Case(g.Kind, g.Day, g.Result, g.ChangePct, g.Count))
            .Concat(waitingGroups.Select(g => new IdeaJudge.Case(g.Kind, g.Day, null, null, g.Count))).ToList();
        var kinds = IdeaJudge.Kinds(cases, after, today);
        var judged = cases.FindAll(c => c.Result is not null);
        var flips = await db.Flips.AsNoTracking().ToListAsync(ct);
        // Good prices compare the lowest price seen later with their own price, not a compared-to price: alone they keep their own middle change.
        var changes = IdeaJudge.Changes(judged.Where(c => kind is not null || c.Kind != IdeaKinds.Good));
        return new(clock.GetUtcNow(), after, kind, cases.Sum(c => c.Count), cases.Count == 0 ? null : cases.Min(c => c.Day), judged.Sum(c => c.Count),
            judged.Where(c => c.Result == IdeaResults.Held).Sum(c => c.Count), judged.Where(c => c.Result == IdeaResults.Unknown).Sum(c => c.Count),
            IdeaJudge.Median(changes.Cast<decimal?>()), changes.Count,
            judged.Count == 0 ? kinds.Select(k => k.TooEarlyFrom).Min() : null, IdeaJudge.Needed, kinds,
            FlipResults.ToDto(flips, today).Summary);
    }

    public async Task<IdeaRowsDto> RowsAsync(string? kind, int page, CancellationToken ct)
    {
        var query = db.IdeaMarks.AsNoTracking().Where(m => kind == null || m.Kind == kind);
        var total = await query.CountAsync(ct);
        var marks = await query.OrderByDescending(m => m.Day).ThenByDescending(m => m.Id).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        var ids = marks.ConvertAll(m => m.Id);
        var outcomes = (await db.IdeaOutcomes.AsNoTracking().Where(o => ids.Contains(o.MarkId)).ToListAsync(ct)).ToLookup(o => o.MarkId);
        var itemIds = marks.Select(m => m.ItemId).OfType<long>().ToList();
        var items = await db.ShopItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).Select(i => new { i.Id, i.Title, i.GoneOn }).ToDictionaryAsync(i => i.Id, ct);
        var productIds = marks.Select(m => m.ProductId).OfType<long>().ToList();
        var products = await db.ShopProducts.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        // A product without its own item in the mark is named by the title of one of its items.
        var titles = (await db.ShopItems.AsNoTracking().Where(i => productIds.Contains(i.ProductId)).Select(i => new { i.ProductId, i.Id, i.Title }).ToListAsync(ct))
            .GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.MinBy(i => i.Id)!.Title);
        var keys = marks.Select(m => m.NicheKey).OfType<string>().ToList();
        var niches = await db.Niches.AsNoTracking().Where(n => keys.Contains(n.Key)).ToDictionaryAsync(n => n.Key, n => n.Facts, ct);
        var flipIds = marks.Select(m => m.FlipId).OfType<int>().ToList();
        var flips = await db.Flips.AsNoTracking().Where(f => flipIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Title, ct);

        string? Name(IdeaMark m)
        {
            if (m.NicheKey is { } key)
                return NicheKey.Parse(key) is { } parsed ? NicheView.Name(parsed, niches.GetValueOrDefault(key)) : key;
            if (m.FlipId is { } flip)
                return flips.GetValueOrDefault(flip);
            if (m.ProductId is not { } id || !products.TryGetValue(id, out var product))
                return null;
            var title = m.ItemId is { } item && items.TryGetValue(item, out var i) ? i.Title : titles.GetValueOrDefault(id);
            return title is null ? ShopKinds.Get(product.KindCode).Name : ShopNames.Display(product, title);
        }

        return new([.. marks.Select(m => new IdeaRowDto(m.Id, m.Day, m.Kind, m.ProductId, Name(m), m.Price, m.PriceSeenAt, m.Reference, m.ReferenceSeenAt, m.Reason,
            m.ItemId is { } item && items.TryGetValue(item, out var i) ? i.GoneOn : null,
            [.. IdeaJudge.Windows.Select(w => outcomes[m.Id].FirstOrDefault(o => o.AfterDays == w) is { } o
                ? new IdeaLookDto(w, o.JudgedOn, o.Result, o.ReferenceNow, o.LowestNow, o.ChangePct)
                : new IdeaLookDto(w, m.Day.AddDays(w), null, null, null, null))]))], total, page, PageSize);
    }
}
