using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>
/// Records alerts and sends to the phone those the owner chose (docs/PLAN_0.13.md, section 7.2): only of a chosen kind, only made after the first kind was
/// switched on, at most so many a run and a day, with the phone text (never his own money). Health alerts go out only as the daily line.
/// </summary>
internal sealed class AlertDispatcher(AppDbContext db, ITelegramSender telegram, TimeProvider clock)
{
    public const string NotConnected = "telegram_not_connected", LimitReached = "limit_reached", NotChosen = "not_chosen", DailyLine = "daily_line";

    /// <summary>
    /// Saves the alerts together with everything else that is waiting in the context, then sends the first <paramref name="limit"/> of those that may go.
    /// Saving comes first, so an interrupted run cannot send the same deal again.
    /// </summary>
    public async Task SaveAndSendAsync(IReadOnlyList<Alert> alerts, int limit, CancellationToken ct)
    {
        var configured = telegram.Configured;
        var phone = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data.Phone ?? new PhoneSettings();
        var start = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        var sentToday = configured ? await db.Alerts.CountAsync(a => a.Channel == AlertChannel.Telegram && a.Status == AlertStatus.Sent && a.SentAt >= start, ct) : 0;
        var room = Math.Max(0, Math.Min(limit, phone.PerDay - sentToday));
        var going = new List<Alert>();
        foreach (var alert in alerts)
        {
            if (alert.CreatedAt == default)
                alert.CreatedAt = clock.GetUtcNow();
            alert.Channel = AlertChannel.Telegram;
            alert.Status = AlertStatus.NotSent;
            var kind = PhoneKinds.Of(alert);
            alert.StatusDetail =
                !configured ? NotConnected
                : alert.Kind == AlertKind.Health && kind is null && phone.Kinds.Contains(PhoneKind.Sites) ? DailyLine
                : kind is not { } chosen || !phone.Kinds.Contains(chosen) || phone.OnSince is not { } since || alert.CreatedAt < since ? NotChosen
                : going.Count >= room ? LimitReached
                : "interrupted";
            if (alert.StatusDetail == "interrupted")
                going.Add(alert);
        }
        db.Alerts.AddRange(alerts);
        await db.SaveChangesAsync(ct);

        foreach (var (index, alert) in going.Index())
        {
            var text = alert.PhoneText ?? alert.Text;
            // How many more come today is not known yet; this one is the last that may.
            if (sentToday + index + 1 == phone.PerDay)
                text += $"\n\nThis is the last message today (limit {phone.PerDay}). The rest are in the app on your PC.";
            var error = await telegram.SendAsync(text, silent: alert.Kind == AlertKind.Health, ct);
            alert.Status = error is null ? AlertStatus.Sent : AlertStatus.Failed;
            alert.StatusDetail = error;
            alert.SentAt = error is null ? clock.GetUtcNow() : null;
            await db.SaveChangesAsync(CancellationToken.None); // the message is out, so this must be recorded
        }
    }
}

/// <summary>Which switch of the phone an alert belongs to: told by the fields it has, no new alert kind (docs/PLAN_0.13.md, section 7.2).</summary>
internal static class PhoneKinds
{
    public const string SavedSearch = "savedSearch", HealthDay = "healthDay";

    /// <summary>Null: it never goes to the phone.</summary>
    public static PhoneKind? Of(Alert alert) => alert.Kind switch
    {
        AlertKind.Health => alert.Code == HealthDay ? PhoneKind.Sites : null,
        AlertKind.Deal => PhoneKind.Chances,
        _ when alert.ShopTargetId is not null || alert.Code == SavedSearch => PhoneKind.Drops,
        _ when alert.FlipId is not null => PhoneKind.Hold,
        _ when alert.Code == Shops.BriefService.Code => PhoneKind.Brief,
        _ when alert.Code is Shops.ChanceService.Code or Shops.NicheFinder.Message => PhoneKind.Chances,
        _ => null,
    };
}
