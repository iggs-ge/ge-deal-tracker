using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

internal sealed record PastDeal(int RuleId, long ListingId, string? DuplicateKey, decimal Price, string Currency, decimal PriceGel, DateTimeOffset FiredAt);

/// <summary>What a target already reported: the last deal of every rule for each listing and for each item.</summary>
internal sealed class PastDeals
{
    private readonly Dictionary<(int RuleId, long ListingId), PastDeal> _byListing = [];
    private readonly Dictionary<(int RuleId, string DuplicateKey), PastDeal> _byItem = [];

    public PastDeals(IEnumerable<PastDeal> deals)
    {
        foreach (var deal in deals)
            Add(deal);
    }

    public void Add(PastDeal deal)
    {
        Keep(_byListing, (deal.RuleId, deal.ListingId), deal);
        if (deal.DuplicateKey is not null)
            Keep(_byItem, (deal.RuleId, deal.DuplicateKey), deal);
    }

    /// <summary>The last deal of this rule for the listing, or for another post of the same item.</summary>
    public PastDeal? Latest(int ruleId, long listingId, string? duplicateKey)
    {
        var own = _byListing.GetValueOrDefault((ruleId, listingId));
        var other = duplicateKey is null ? null : _byItem.GetValueOrDefault((ruleId, duplicateKey));
        return own is null || other?.FiredAt > own.FiredAt ? other : own;
    }

    private static void Keep<TKey>(Dictionary<TKey, PastDeal> last, TKey key, PastDeal deal) where TKey : notnull
    {
        if (!last.TryGetValue(key, out var known) || deal.FiredAt > known.FiredAt)
            last[key] = deal;
    }
}

internal sealed class RuleService(AppDbContext db, AlertDispatcher alerts, TimeProvider clock) : IRuleService
{
    public async Task<int> EvaluateAsync(int focusTargetId, CancellationToken ct)
    {
        var target = await db.FocusTargets.AsNoTracking().Include(t => t.Rules).SingleOrDefaultAsync(t => t.Id == focusTargetId, ct);
        if (target is null)
            return 0;
        var now = clock.GetUtcNow();
        var settings = await db.GetSettingsAsync(ct);

        // The customer has just seen what is there now: it is recorded, but it is nothing new. Later finds are.
        var first = target.LastEvaluatedAt is null;

        var codes = target.CategoryCode is null ? null : (await CategoryTree.LoadAsync(db, ct)).WithDescendants(target.CategoryCode);
        var matches = db.SearchListings(target.Category, codes, target.Filters).AsNoTracking()
            .Where(x => target.SourceCodes.Contains(x.SourceCode) && x.Status == ListingStatus.Active && x.DealType == DealType.Sale);
        await RefreshMatchesAsync(target.Id, await matches.Select(x => x.Id).ToListAsync(ct), now, ct);

        var rules = target.Active ? target.Rules.Where(r => r.Enabled).OrderBy(r => r.Id).ToList() : [];
        var fired = new List<(Listing Listing, List<Deal> Deals)>();
        if (rules.Count > 0)
        {
            // Not seen for some days: probably gone. Cheapest first: of two posts of one item that one fires.
            var seenSince = now.AddDays(-settings.DirectCheckAfterDays);
            var candidates = (await matches.Include(x => x.Group).Include(x => x.Valuation).Where(x => x.PriceGel > 0 && x.LastSeen >= seenSince).ToListAsync(ct))
                .Where(x => x.Valuation?.Warnings.Contains(WarningCode.OldAd) != true).OrderBy(x => x.PriceGel).ThenBy(x => x.Id).ToList();
            fired = await FindDealsAsync(target, rules, candidates, now, ct);
            var deals = fired.SelectMany(f => f.Deals).ToList();
            if (first)
                deals.ForEach(d => d.Status = DealStatus.Seen);
            db.Deals.AddRange(deals);
        }

        var channels = rules.ToDictionary(r => r.Id, r => r.Channel);
        var newAlerts = fired
            .Select(f => (f.Listing, Deals: f.Deals.Where(d => channels[d.RuleId] == AlertChannel.Telegram).ToList()))
            .Where(f => target.AlertsEnabled && !first && f.Deals.Count > 0)
            .Select(f => (f.Listing, Reasons: f.Deals.SelectMany(d => d.Reasons).DistinctBy(r => r.Text).ToList()))
            // The best ones first: more than the limit are not sent.
            .OrderBy(f => f.Listing.Valuation?.Warnings.Contains(WarningCode.SuspiciousPrice) == true)
            .ThenByDescending(f => f.Listing.Valuation?.Score ?? -1).ThenByDescending(f => f.Listing.Valuation?.BelowMarketPct ?? decimal.MinValue)
            .Select(f => new Alert
            {
                Kind = AlertKind.Deal, ListingId = f.Listing.Id, SourceCode = f.Listing.SourceCode, CreatedAt = now, Reasons = f.Reasons,
                Text = AlertTexts.Deal(target.Name, f.Listing, f.Reasons),
                PhoneText = PhoneText.Deal(f.Listing, now),
            }).ToList();
        await alerts.SaveAndSendAsync(newAlerts, settings.TelegramMaxPerRun, ct);
        if (rules.Count > 0)
            await db.FocusTargets.Where(t => t.Id == target.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.LastEvaluatedAt, now), ct);
        return fired.Sum(f => f.Deals.Count);
    }

    private async Task RefreshMatchesAsync(int targetId, List<long> matches, DateTimeOffset now, CancellationToken ct)
    {
        var stored = await db.FocusMatches.Where(m => m.FocusTargetId == targetId).ToListAsync(ct);
        var current = matches.ToHashSet();
        db.FocusMatches.RemoveRange(stored.Where(m => !current.Contains(m.ListingId)));
        current.ExceptWith(stored.Select(m => m.ListingId));
        db.FocusMatches.AddRange(current.Select(id => new FocusMatch { FocusTargetId = targetId, ListingId = id, MatchedAt = now }));
    }

    private async Task<List<(Listing, List<Deal>)>> FindDealsAsync(
        FocusTarget target, List<Rule> rules, List<Listing> candidates, DateTimeOffset now, CancellationToken ct)
    {
        var ids = candidates.Select(x => x.Id).ToList();
        var snapshots = (await db.ListingSnapshots.AsNoTracking()
                .Where(s => ids.Contains(s.ListingId) && s.Reason != SnapshotReason.Heartbeat)
                .OrderBy(s => s.SeenAt).ThenBy(s => s.Id).ToListAsync(ct))
            .ToLookup(s => s.ListingId);
        var groupIds = candidates.Where(x => x.GroupId is not null).Select(x => x.GroupId!.Value).Distinct().ToList();
        var markets = await db.LatestMarketPrices(db.ProductGroups.Where(g => groupIds.Contains(g.Id))).ToDictionaryAsync(m => m.GroupId, ct);
        var past = new PastDeals(await db.Deals.AsNoTracking().Where(d => d.FocusTargetId == target.Id)
            .Select(d => new PastDeal(d.RuleId, d.ListingId, d.Listing!.DuplicateKey, d.Price, d.Currency, d.PriceGel, d.FiredAt))
            .ToListAsync(ct));
        var dollarRates = await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == "USD")
            .OrderByDescending(r => r.ValidFrom).ToListAsync(ct);

        decimal? DollarsThen(PastDeal deal) =>
            deal.PriceGel / dollarRates.FirstOrDefault(r => r.ValidFrom <= TbilisiTime.DayOf(deal.FiredAt))?.GelPerUnit;

        // Same listing, or the same item posted again, at about the same price: the user already knows.
        bool AlreadyFired(Rule rule, Listing x) =>
            past.Latest(rule.Id, x.Id, x.DuplicateKey) is { } last
            && !(RuleSignals.FallPct(last.Price, last.Currency, DollarsThen(last), x.Price, x.Currency, x.PriceUsd) >= RuleSignals.MinDropPct);

        var fired = new List<(Listing, List<Deal>)>();
        foreach (var x in candidates)
        {
            var facts = new RuleFacts(x, x.Valuation, x.GroupId is null ? null : markets.GetValueOrDefault(x.GroupId.Value), [.. snapshots[x.Id]], now);
            var deals = new List<Deal>();
            foreach (var rule in rules)
            {
                if (RuleSignals.Evaluate(rule, facts) is not { } reasons || AlreadyFired(rule, x))
                    continue;
                var deal = new Deal
                {
                    ListingId = x.Id, FocusTargetId = target.Id, RuleId = rule.Id, FiredAt = now,
                    Price = x.Price!.Value, Currency = x.Currency!, PriceGel = x.PriceGel!.Value, Reasons = reasons,
                };
                deals.Add(deal);
                past.Add(new PastDeal(rule.Id, x.Id, x.DuplicateKey, deal.Price, deal.Currency, deal.PriceGel, now));
            }
            if (deals.Count > 0)
                fired.Add((x, deals));
        }
        return fired;
    }
}
