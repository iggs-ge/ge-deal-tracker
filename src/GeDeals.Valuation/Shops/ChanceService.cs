using System.Globalization;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// "New chances" (docs/PLAN_0.9.md, section 7): a message when a new idea fits the saved choices of the budget. A chance is a line that the budget would take
/// alone (<see cref="BudgetMix.Chance"/>), and new: the price of the item to buy began after the last check, or the item of the other shop was first seen
/// after it. One message per item in 14 days, at most so many a day, the largest left-over first. Facts of asked prices, never a promise.
/// </summary>
internal sealed class ChanceService(AppDbContext db, AlertDispatcher dispatcher, TimeProvider clock) : IChanceService
{
    public const string Code = "chance";
    private const int OnceInDays = 14;
    private const int EarlyDays = 14;
    private static readonly TimeSpan Every = TimeSpan.FromHours(1);
    /// <summary>A lane stamps a price when it fetches the page and makes it an idea only after the whole reading of the site (at most about 15 minutes so far),
    /// so a check also looks this far behind the last one. The 14 days on the alerts keep it from telling twice.</summary>
    internal static readonly TimeSpan Behind = TimeSpan.FromHours(2);

    public async Task TellAsync(CancellationToken ct)
    {
        var shops = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        var chances = shops.Chances;
        var now = clock.GetUtcNow();
        if (!chances.On || (chances.CheckedAt is { } last && now - last < Every))
            return;
        var since = chances.CheckedAt is { } checkedAt ? checkedAt - Behind : now;
        if (chances.OnSince > since)
            since = chances.OnSince.Value; // nothing from before switching on
        var choices = shops.Niches;
        var (fit, found) = await NewSinceAsync(db, clock, choices, chances.SmallestLeftGel, since, ct);

        var alerts = new List<Alert>();
        if (fit.Count > 0)
        {
            var items = fit.ConvertAll(x => x.Pick.Candidate.ItemId);
            var recent = now.AddDays(-OnceInDays);
            var told = (await db.Alerts.AsNoTracking().Where(a => a.Code == Code && a.ShopItemId != null && items.Contains(a.ShopItemId.Value) && a.CreatedAt > recent)
                .Select(a => a.ShopItemId!.Value).ToListAsync(ct)).ToHashSet();
            var today = TbilisiTime.Today(clock);
            var start = TbilisiTime.StartOfDayUtc(today);
            var left = chances.MostADay - await db.Alerts.CountAsync(a => a.Code == Code && a.CreatedAt >= start, ct);
            var pages = await db.ShopItems.AsNoTracking().Where(i => items.Contains(i.Id)).Select(i => new { i.Id, i.SeenAt, i.Url }).ToDictionaryAsync(i => i.Id, ct);
            alerts.AddRange(fit
                .Where(x => !told.Contains(x.Pick.Candidate.ItemId))
                .Take(Math.Max(0, left))
                .Select(x => new Alert
                {
                    Kind = AlertKind.ShopPrice, Code = Code, ShopItemId = x.Pick.Candidate.ItemId, CreatedAt = now,
                    Text = Text(x.Idea, x.Pick, choices.Money, found.Profiles.GetValueOrDefault(x.Idea.Category)?.CostsSet == true, JudgeOn(x.Idea, x.FirstSeen, today)),
                    PhoneText = Phone(x.Idea, x.Pick, pages.GetValueOrDefault(x.Pick.Candidate.ItemId)?.SeenAt, pages.GetValueOrDefault(x.Pick.Candidate.ItemId)?.Url, now),
                }));
        }

        // Read again: the customer may have changed other settings meanwhile.
        var row = await db.Settings.SingleAsync(ct);
        row.Shops = row.Shops with { Chances = row.Shops.Chances with { CheckedAt = now } };
        await db.SaveChangesAsync(ct);
        if (alerts.Count > 0)
            await dispatcher.SaveAndSendAsync(alerts, row.Data.TelegramMaxPerRun, ct);
    }

    internal sealed record Fit(ResellIdeaDto Idea, DateOnly FirstSeen, BudgetPick Pick);

    /// <summary>
    /// The chances that are new after <paramref name="since"/>: a line that the budget would take alone, whose price of the item to buy began after it, or
    /// whose other shop was first seen after it. The largest left-over first. Also used by the money brief, whatever the switch says.
    /// </summary>
    internal static async Task<(List<Fit> New, BudgetService.Found Found)> NewSinceAsync(AppDbContext db, TimeProvider clock, NicheChoices choices, decimal smallestLeft, DateTimeOffset since, CancellationToken ct)
    {
        var found = await new BudgetService(db, clock).FindAsync(choices, ct);
        var limits = BudgetLimits.Of(choices, found.Settings.SmallestDifferenceGel);
        var fit = found.Ideas.Select(x => (x.Idea, x.FirstSeen, x.OtherSeenAt, Pick: BudgetMix.Chance(x.Candidate, limits, smallestLeft)))
            .Where(x => x.Pick is not null).Select(x => (x.Idea, x.FirstSeen, x.OtherSeenAt, Pick: x.Pick!)).ToList();
        if (fit.Count == 0)
            return ([], found);
        var items = fit.ConvertAll(x => x.Pick.Candidate.ItemId);
        var began = await db.ShopPrices.AsNoTracking().Where(p => items.Contains(p.ItemId)).GroupBy(p => p.ItemId)
            .Select(g => new { g.Key, At = g.Max(p => p.FirstSeenAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        return ([.. fit.Where(x => (began.TryGetValue(x.Pick.Candidate.ItemId, out var at) && at > since) || x.OtherSeenAt > since)
            .OrderByDescending(x => x.Pick.LeftOver).ThenBy(x => x.Pick.Candidate.ProductId).Select(x => new Fit(x.Idea, x.FirstSeen, x.Pick))], found);
    }

    /// <summary>As the Budget page: the verdict is of this price at this shop, so the day is of it too. A day that is past would be a promise not kept.</summary>
    private static DateOnly? JudgeOn(ResellIdeaDto idea, DateOnly firstSeen, DateOnly today) =>
        idea.Line.Price.Verdict == ShopVerdict.TooEarly && firstSeen.AddDays(EarlyDays) is var day && day > today ? day : null;

    /// <summary>The name first, as all messages of shops. The selling price names its source.</summary>
    internal static string Text(ResellIdeaDto idea, BudgetPick pick, decimal money, bool costsSet, DateOnly? judgeOn)
    {
        var shop = idea.Line.Price.ShopName;
        var from = BudgetMix.SellFrom(idea.Evidence[0], idea.Reference, pick.FromSecondHand ? pick.Candidate.SecondHand : null);
        var less = pick.SellLessPct > 0 ? $" ({pick.SellLessPct.ToString("0.##", CultureInfo.InvariantCulture)}% less)" : "";
        var lines = new List<string>
        {
            idea.Line.Name,
            $"New within {Lari(money)}: {Lari(pick.Candidate.Price)} at {shop}.",
            $"{Source(from, idea.SecondHand)} Left over {Lari(pick.LeftOver)} {(costsSet ? "after your costs and fee" : "before costs (no costs set)")} if it sells for {Lari(pick.Sell)}{less}.",
        };
        if (judgeOn is { } day)
            lines.Add($"Own price history: too early to say, judge on {day.ToString("d MMMM", CultureInfo.InvariantCulture)}.");
        if (idea.Against.Any(a => a.Code == ResellDoubt.BuyerCanToo))
            lines.Add($"A buyer can buy at {shop} too.");
        lines.Add("We see prices and stock, not sales.");
        return string.Join('\n', lines);
    }

    /// <summary>The phone text (docs/PLAN_0.13.md, section 7.1): the price, the shop, its age and what it is compared with; never his budget or what is left over.</summary>
    internal static string Phone(ResellIdeaDto idea, BudgetPick pick, DateTimeOffset? seen, string? url, DateTimeOffset now) =>
        PhoneText.Chance(idea.Line.Name, pick.Candidate.Price, idea.Line.Price.ShopName, seen,
            Source(BudgetMix.SellFrom(idea.Evidence[0], idea.Reference, pick.FromSecondHand ? pick.Candidate.SecondHand : null), idea.SecondHand).Replace(" GEL", " ₾"), url, now);

    /// <param name="secondHand">How a price of private ads is made: the lower quarter less the negotiation (SecondHandPrices.Rule), not a usual asking price.</param>
    private static string Source(ResellEvidence from, SecondHandDto? secondHand)
    {
        var amount = Lari(from.AmountGel ?? 0);
        return from.Code switch
        {
            ResellReason.Used => $"The lower quarter of {secondHand?.Count} private ads, less {secondHand?.NegotiationPct.ToString("0.##", CultureInfo.InvariantCulture)}%: {amount}.",
            ResellReason.OtherShop when from.Source is { } source => $"{source} asks {amount} now.",
            ResellReason.OtherShop => $"Another shop asks {amount} now.",
            ResellReason.OwnHistory => $"It cost {amount} at {from.Source} before.",
            _ => $"{from.Source} saw it for {amount} before.",
        };
    }

    private static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture) + " GEL";
}
