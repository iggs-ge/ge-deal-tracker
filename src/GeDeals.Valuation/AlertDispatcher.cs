using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>Records alerts and sends them by Telegram when it is connected.</summary>
internal sealed class AlertDispatcher(AppDbContext db, ITelegramSender telegram, TimeProvider clock)
{
    /// <summary>
    /// Saves the alerts together with everything else that is waiting in the context, then sends the first
    /// <paramref name="limit"/> of them. Saving comes first, so an interrupted run cannot send the same deal again.
    /// </summary>
    public async Task SaveAndSendAsync(IReadOnlyList<Alert> alerts, int limit, CancellationToken ct)
    {
        foreach (var (index, alert) in alerts.Index())
        {
            alert.Channel = AlertChannel.Telegram;
            alert.Status = AlertStatus.NotSent;
            alert.StatusDetail = !telegram.Configured ? "telegram_not_connected" : index >= limit ? "limit_reached" : "interrupted";
        }
        db.Alerts.AddRange(alerts);
        await db.SaveChangesAsync(ct);

        if (!telegram.Configured)
            return;
        foreach (var alert in alerts.Take(limit))
        {
            var error = await telegram.SendAsync(alert.Text, ct);
            alert.Status = error is null ? AlertStatus.Sent : AlertStatus.Failed;
            alert.StatusDetail = error;
            alert.SentAt = error is null ? clock.GetUtcNow() : null;
            await db.SaveChangesAsync(CancellationToken.None); // the message is out, so this must be recorded
        }
    }
}
