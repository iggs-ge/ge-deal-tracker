using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

internal sealed class AlertService(AppDbContext db, ITelegramSender telegram, AlertDispatcher dispatcher, TimeProvider clock) : IAlertService
{
    public bool TelegramConnected => telegram is not CopyTelegram && telegram.Configured;

    public async Task CheckHealthAsync(IReadOnlyList<int> runIds, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var yesterday = now.AddHours(-24);
        var alerts = new List<Alert>();
        var names = await db.Sources.ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        foreach (var run in await db.CollectionRuns.AsNoTracking().Where(r => runIds.Contains(r.Id)).OrderBy(r => r.Id).ToListAsync(ct))
        {
            // Pages that the limit of the day did not allow are no problem of the site.
            var code = run.Status switch
            {
                RunStatus.Blocked => await db.Sources.Where(s => s.Code == run.SourceCode).Select(s => s.BlockedKind).SingleOrDefaultAsync(ct) switch
                {
                    StopKind.RateLimited => "rateLimited",
                    StopKind.Forbidden => "forbidden",
                    _ => "refused",
                },
                RunStatus.Failed => "failed",
                _ when await SuddenlyEmptyAsync(run, ct) => "empty",
                _ => null,
            };
            if (code is null || alerts.Any(a => (a.SourceCode, a.Code) == (run.SourceCode, code))
                || await db.Alerts.AnyAsync(a => a.Kind == AlertKind.Health && a.SourceCode == run.SourceCode && a.CreatedAt > yesterday && a.Code == code, ct))
                continue;
            alerts.Add(new Alert
            {
                Kind = AlertKind.Health, SourceCode = run.SourceCode, Code = code, CreatedAt = now, Text = AlertTexts.Health(names.GetValueOrDefault(run.SourceCode, run.SourceCode), code, run.Error),
            });
        }
        await dispatcher.SaveAndSendAsync(alerts, alerts.Count, ct);
    }

    public async Task TellSitesAsync(IReadOnlyList<string> newProblemSites, CancellationToken ct)
    {
        if (newProblemSites.Count == 0)
            return;
        var start = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        if (await db.Alerts.AnyAsync(a => a.Kind == AlertKind.Health && a.Code == PhoneKinds.HealthDay && a.CreatedAt >= start, ct))
            return;
        var text = PhoneText.Sites(newProblemSites);
        await dispatcher.SaveAndSendAsync([new Alert { Kind = AlertKind.Health, Code = PhoneKinds.HealthDay, CreatedAt = clock.GetUtcNow(), Text = text }], 1, ct);
    }

    private async Task<bool> SuddenlyEmptyAsync(CollectionRun run, CancellationToken ct) =>
        run is { Kind: RunKind.Focus, ItemsSeen: 0, PagesFetched: > 0, Status: RunStatus.Ok or RunStatus.Partial }
        && await db.CollectionRuns.AnyAsync(r => r.Id < run.Id && r.Kind == RunKind.Focus && r.SourceCode == run.SourceCode
                                                 && r.FocusTargetId == run.FocusTargetId && r.ItemsSeen > 0, ct);
}
