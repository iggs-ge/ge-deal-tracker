using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// Messages on the phone through Telegram (docs/PLAN_0.13.md, section 7.3). The token is never in an answer.

public enum TelegramTokenOutcome { Works, Form, Refused, Unreachable }

public enum TelegramLinkState { Waiting, Linked, Expired, Webhook, Refused }

/// <param name="TokenSet">A token is saved in Keys:telegram.</param>
/// <param name="BotName">The username of the bot, from getMe. Null without a token.</param>
/// <param name="ChatLinked">The chat is linked by the /start code.</param>
/// <param name="OldPlaceSet">The part "Telegram" of the secrets file holds a token too; the app cannot remove it.</param>
/// <param name="HeldToday">Alerts of today that the limit of the day held back.</param>
/// <param name="LastError">The error of the last message that failed, when it came after the last one sent.</param>
public sealed record TelegramDto(
    bool TokenSet, string? BotName, bool ChatLinked, bool OldPlaceSet, IReadOnlyList<PhoneKind> Kinds, int PerDay, int HeldToday, DateTimeOffset? OnSince, bool IsCopy,
    DateTimeOffset? LastSent, string? LastError);

public sealed record TelegramTokenInputDto(string Token);

public sealed record TelegramBotDto(string BotName);

/// <param name="Link">https://t.me/bot?start=code</param>
public sealed record TelegramLinkDto(string Link, DateTimeOffset Until);

public sealed record TelegramLinkStateDto(TelegramLinkState State, int SecondsLeft);

/// <param name="PerDay">10, 20 or 50.</param>
public sealed record TelegramKindsDto(IReadOnlyList<PhoneKind> Kinds, int PerDay);

public sealed record TelegramTestDto(bool Sent, string? Error);
