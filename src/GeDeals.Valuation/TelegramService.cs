using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>The Settings card "Messages on your phone (Telegram)" (docs/PLAN_0.13.md, sections 7.1 to 7.3).</summary>
internal sealed partial class TelegramService(AppDbContext db, TelegramBot bot, TelegramPlace place, TelegramLinker linker, ITelegramSender sender, TimeProvider clock)
    : ITelegramService
{
    public const string TestText = "Test from GE Deal Tracker. Messages work.";

    /// <summary>Digits, a colon, then at least 30 letters, digits, _ or -. So nothing pasted can change the path of the request.</summary>
    [GeneratedRegex(@"^\d+:[A-Za-z0-9_-]{30,}$")]
    private static partial Regex TokenForm();

    public async Task<TelegramDto> GetAsync(CancellationToken ct)
    {
        var phone = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.Phone;
        var saved = place.Saved;
        var start = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        var held = await db.Alerts.CountAsync(a => a.StatusDetail == AlertDispatcher.LimitReached && a.CreatedAt >= start, ct);
        var lastSent = await db.Alerts.Where(a => a.Channel == AlertChannel.Telegram).MaxAsync(a => a.SentAt, ct);
        var failed = await db.Alerts.AsNoTracking().Where(a => a.Status == AlertStatus.Failed && a.Channel == AlertChannel.Telegram && (lastSent == null || a.CreatedAt > lastSent))
            .OrderByDescending(a => a.Id).Select(a => a.StatusDetail).FirstOrDefaultAsync(ct);
        return new(
            saved?.ContainsKey(TelegramPlace.TokenField) == true, saved?.GetValueOrDefault(TelegramPlace.NameField), place.Current() is { Token: not null, Chat: not null },
            place.OldPlaceSet, phone.Kinds, phone.PerDay, held, phone.OnSince, place.IsCopy, lastSent, failed);
    }

    public async Task<(TelegramTokenOutcome Outcome, string? BotName)> SaveTokenAsync(string token, CancellationToken ct)
    {
        token = token.Trim();
        if (!TokenForm().IsMatch(token))
            return (TelegramTokenOutcome.Form, null);
        var (outcome, name) = await bot.GetMeAsync(token, ct);
        if (outcome != TelegramTokenOutcome.Works)
            return (outcome, null);
        var fields = new Dictionary<string, string> { [TelegramPlace.TokenField] = token, [TelegramPlace.NameField] = name! };
        // The same bot keeps its chat; another bot needs its own link.
        if (place.Saved is { } saved && saved.GetValueOrDefault(TelegramPlace.TokenField) == token && saved.GetValueOrDefault(TelegramPlace.ChatField) is { } chat)
            fields[TelegramPlace.ChatField] = chat;
        else
            linker.Stop();
        await place.SaveAsync(fields, ct);
        return (outcome, name);
    }

    public TelegramLinkDto? StartLink() =>
        place.Saved is { } saved && saved.GetValueOrDefault(TelegramPlace.TokenField) is { } token && saved.GetValueOrDefault(TelegramPlace.NameField) is { } name
            ? linker.Start(token, name) : null;

    public TelegramLinkStateDto LinkState() => linker.State();

    public async Task<bool> WebhookOffAsync(CancellationToken ct) =>
        place.Saved?.GetValueOrDefault(TelegramPlace.TokenField) is { } token && await bot.DeleteWebhookAsync(token, ct);

    public async Task<bool> SetKindsAsync(TelegramKindsDto kinds, CancellationToken ct)
    {
        if (!sender.Configured)
            return false;
        var row = await db.Settings.SingleAsync(ct);
        var phone = row.Data.Phone;
        var chosen = kinds.Kinds.Distinct().Order().ToList();
        row.Data = row.Data with
        {
            Phone = phone with { Kinds = chosen, PerDay = kinds.PerDay, OnSince = phone.OnSince ?? (chosen.Count > 0 ? clock.GetUtcNow() : null) },
        };
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<string?> TestAsync(CancellationToken ct) =>
        sender.Configured ? sender.SendAsync(TestText, false, ct) : Task.FromResult<string?>("telegram_not_connected");

    public async Task RemoveAsync(CancellationToken ct)
    {
        linker.Stop();
        await place.RemoveAsync(ct);
        var row = await db.Settings.SingleAsync(ct);
        row.Data = row.Data with { Phone = row.Data.Phone with { Kinds = [], OnSince = null } };
        await db.SaveChangesAsync(ct);
    }
}
