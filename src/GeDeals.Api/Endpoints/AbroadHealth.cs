using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// Data today and Data health of the markets abroad (docs/PLAN_0.11.md, section 9): per source its key, calls of the day, offers held and shown, deleted and
/// paired, and its one action; per market the dollar rate and the forwarder's tariff with their age. Reads only our own rows: no source is asked.
/// </summary>
internal static class AbroadHealth
{
    public static async Task<List<MarketHealthDto>> MarketsAsync(AppDbContext db, KeyStore keys, TimeProvider clock, CancellationToken ct)
    {
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        var (settings, at, today) = (now.Settings, now.At, now.Day);
        var codes = AbroadCatalog.Sources.Select(s => s.Code).ToList();
        var sources = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToListAsync(ct);
        var calls = await db.SourceUsage.Where(u => codes.Contains(u.SourceCode) && u.Day == today && u.Kind != RunKind.Robots && u.Kind != RunKind.ApiToken)
            .GroupBy(u => u.SourceCode).Select(g => new { g.Key, Calls = g.Sum(u => u.Pages) }).ToDictionaryAsync(x => x.Key, x => x.Calls, ct);
        var runs = db.CollectionRuns.Where(r => codes.Contains(r.SourceCode));
        var successes = await runs.Where(r => r.Status == RunStatus.Ok).GroupBy(r => r.SourceCode)
            .Select(g => new { g.Key, At = g.Max(r => r.FinishedAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var lastFailed = await runs.Where(r => r.Status == RunStatus.Failed || r.Status == RunStatus.Blocked).GroupBy(r => r.SourceCode).Select(g => g.Max(r => r.Id)).ToListAsync(ct);
        var failures = await db.CollectionRuns.AsNoTracking().Where(r => lastFailed.Contains(r.Id)).ToDictionaryAsync(r => r.SourceCode, r => (r.StartedAt, r.Error), ct);
        var offers = await db.AbroadOffers.GroupBy(o => o.SourceCode)
            .Select(g => new { g.Key, Held = g.Count(), Shown = g.Count(o => o.ShowUntil > at && (o.EndsAt == null || o.EndsAt > at)) })
            .ToDictionaryAsync(x => x.Key, x => (x.Held, x.Shown), ct);
        var searches = await db.AbroadSearches.AsNoTracking().ToListAsync(ct);
        var paired = await AbroadPairing.PairedAsync(db, now, ct);
        var forwarder = ImportCatalog.Forwarder(settings.Import.Forwarder);

        var rows = sources.ConvertAll(source =>
        {
            var info = AbroadCatalog.Find(source.Code)!;
            var keySet = keys.IsSet(source.Code);
            var action = AbroadHealthRules.Action(source, settings, keySet, calls.GetValueOrDefault(source.Code));
            var (due, overdue) = AbroadHealthRules.Due(searches, source, info, at);
            var (held, shown) = offers.GetValueOrDefault(source.Code);
            var failure = failures.TryGetValue(source.Code, out var failed) ? failed : ((DateTimeOffset StartedAt, string? Error)?)null;
            return (source.Market, Row: new AbroadSourceHealthDto(
                source.Code, info.Name, source.Enabled, action == AbroadAction.Nothing, action, AbroadCatalog.KeyState(source, settings, keySet),
                source.Trouble == SiteTrouble.KeyRefused ? source.TroubleSince : null, source.RulesAnswer, source.RulesAnsweredOn,
                calls.GetValueOrDefault(source.Code), source.DailyPageLimit, info.QuotaPerDay, info.Quota,
                successes.GetValueOrDefault(source.Code), failure?.StartedAt, failure?.Error,
                due, overdue, held, AbroadCatalog.MarketOn(source, settings) ? shown : 0, source.OffersDeletedOn == today ? source.OffersDeleted : 0,
                info.PairsByCodes ? null : paired.GetValueOrDefault(source.Code)));
        });
        return [.. AbroadCatalog.Markets.Where(m => !m.Home).Select(market =>
        {
            List<AbroadSourceHealthDto> mine = [.. rows.Where(r => r.Market == market.Code).Select(r => r.Row).OrderBy(r => codes.IndexOf(r.Code))];
            return new MarketHealthDto(
                market.Code, market.Name, settings.Markets.Contains(market.Code), mine,
                mine.Sum(r => r.Held), mine.Sum(r => r.Shown), mine.Sum(r => r.DeletedToday), mine.Sum(r => r.Paired ?? 0),
                now.Rate?.ValidFrom, now.Rate is { } rate ? AbroadHealthRules.DaysOld(rate.ValidFrom, today) : null,
                forwarder?.Name ?? settings.Import.Forwarder, forwarder?.AsOf, forwarder?.AsOf is { } asOf ? AbroadHealthRules.DaysOld(asOf, today) : null,
                AbroadHealthRules.TariffOld(forwarder?.AsOf, today));
        })];
    }
}
