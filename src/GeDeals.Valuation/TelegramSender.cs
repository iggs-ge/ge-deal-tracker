using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GeDeals.Valuation;

internal interface ITelegramSender
{
    /// <summary>True when a bot token and chat id are there, in Keys:telegram or in the old part "Telegram". Read at every call.</summary>
    bool Configured { get; }

    /// <summary>Null when the message was sent, otherwise a short error. The error never contains the bot token.</summary>
    /// <param name="silent">Telegram shows it without a sound (disable_notification).</param>
    Task<string?> SendAsync(string text, bool silent, CancellationToken ct);
}

/// <summary>
/// Where the token and the chat are (docs/PLAN_0.13.md, section 7.2): the part "Keys", source "telegram", of the secrets file, read at every call, so a
/// token saved from the screen works at once; else the old part "Telegram" of the configuration. Only "Keys" is ever written. Never log a value of it.
/// </summary>
internal sealed class TelegramPlace(KeyStore? keys, IConfiguration configuration)
{
    public const string Source = "telegram";
    public const string TokenField = "botToken", ChatField = "chatId", NameField = "botName";

    public bool IsCopy => AppHost.IsCopy(configuration);

    /// <summary>The fields of Keys:telegram. Null: none, or a copy.</summary>
    public IReadOnlyDictionary<string, string>? Saved => keys?.Get(Source);

    public bool OldPlaceSet => !string.IsNullOrWhiteSpace(configuration["Telegram:BotToken"]);

    /// <summary>The token and chat in use: those of Keys:telegram when it has a token, else the old ones.</summary>
    public (string? Token, string? Chat) Current()
    {
        if (Saved is { } saved && saved.TryGetValue(TokenField, out var token))
            return (token, saved.GetValueOrDefault(ChatField));
        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
        return (Text(configuration["Telegram:BotToken"]), Text(configuration["Telegram:ChatId"]));
    }

    public Task SaveAsync(IReadOnlyDictionary<string, string> fields, CancellationToken ct) =>
        (keys ?? throw new InvalidOperationException("No secrets file.")).SetAsync(Source, fields, ct);

    public Task RemoveAsync(CancellationToken ct) => (keys ?? throw new InvalidOperationException("No secrets file.")).RemoveAsync(Source, ct);
}

/// <summary>One message a second for the whole app (docs/PLAN_0.13.md, section 7.2).</summary>
internal sealed class TelegramPace
{
    public SemaphoreSlim Gate { get; } = new(1);
    public DateTimeOffset? LastAt { get; set; }
}

/// <summary>
/// The calls of the Telegram Bot API that the app makes: getMe, getUpdates, deleteWebhook and sendMessage, plain text only. The token is part of the URL,
/// so its HttpClient has no loggers and no exception text is ever used.
/// </summary>
internal sealed class TelegramBot(IHttpClientFactory factory, TimeProvider clock, TelegramPace pace)
{
    public const string HttpClientName = nameof(ITelegramSender);

    /// <summary>A long poll of getUpdates. Telegram holds it open this long, so it must end well before the 15 s of the HttpClient.</summary>
    public const int LinkPollSeconds = 10;

    /// <summary>Telegram refuses longer messages.</summary>
    private const int MaxLength = 4096;
    private const int LongestWait = 30;
    private static readonly TimeSpan OneMessage = TimeSpan.FromSeconds(1);
    private static readonly JsonSerializerOptions Body = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public const string Refused = "Telegram refused: the bot was blocked or the token is wrong";
    public const string AskedToWait = "Telegram asked to wait";
    public const string NoAnswer = "Telegram did not answer in time";
    public const string NotReached = "Telegram could not be reached";

    private HttpClient Http => factory.CreateClient(HttpClientName);

    private static string Url(string token, string method) => $"https://api.telegram.org/bot{token}/{method}";

    public enum Reply { Ok, Webhook, Refused, Unreachable }

    /// <summary>One update of getUpdates: only what the link needs. The name of the sender is never read.</summary>
    /// <param name="ChatId">The id as Telegram wrote it: up to 52 significant bits, so a string, never an int.</param>
    public sealed record Update(long Id, string? ChatId, string? ChatType, string? Text);

    public async Task<(TelegramTokenOutcome Outcome, string? BotName)> GetMeAsync(string token, CancellationToken ct)
    {
        try
        {
            using var response = await Http.GetAsync(Url(token, "getMe"), ct);
            if (response.StatusCode != HttpStatusCode.OK)
                return (TelegramTokenOutcome.Refused, null);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return json.RootElement.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
                   && json.RootElement.TryGetProperty("result", out var result) && result.TryGetProperty("username", out var name) && name.GetString() is { Length: > 0 } username
                ? (TelegramTokenOutcome.Works, username)
                : (TelegramTokenOutcome.Refused, null);
        }
        catch (JsonException)
        {
            return (TelegramTokenOutcome.Refused, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (TelegramTokenOutcome.Unreachable, null);
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or InvalidOperationException)
        {
            return (TelegramTokenOutcome.Unreachable, null);
        }
    }

    public async Task<(Reply Reply, List<Update> Updates)> GetUpdatesAsync(string token, long? offset, int timeout, CancellationToken ct)
    {
        try
        {
            using var response = await Http.GetAsync(Url(token, "getUpdates") + $"?timeout={timeout}" + (offset is { } from ? $"&offset={from}" : ""), ct);
            if (response.StatusCode == HttpStatusCode.Conflict)
                return (Reply.Webhook, []);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
                return (Reply.Refused, []);
            if (!response.IsSuccessStatusCode)
                return (Reply.Unreachable, []);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var updates = new List<Update>();
            if (json.RootElement.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Array)
                foreach (var update in result.EnumerateArray())
                {
                    if (!update.TryGetProperty("update_id", out var id) || !id.TryGetInt64(out var updateId))
                        continue;
                    string? chatId = null, chatType = null, text = null;
                    if (update.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
                    {
                        if (message.TryGetProperty("chat", out var chat) && chat.ValueKind == JsonValueKind.Object)
                        {
                            chatId = chat.TryGetProperty("id", out var number) && number.ValueKind == JsonValueKind.Number ? number.GetRawText() : null;
                            chatType = chat.TryGetProperty("type", out var type) ? type.GetString() : null;
                        }
                        text = message.TryGetProperty("text", out var said) && said.ValueKind == JsonValueKind.String ? said.GetString() : null;
                    }
                    updates.Add(new(updateId, chatId, chatType, text));
                }
            return (Reply.Ok, updates);
        }
        catch (JsonException)
        {
            return (Reply.Unreachable, []);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (Reply.Unreachable, []);
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or InvalidOperationException)
        {
            return (Reply.Unreachable, []);
        }
    }

    public async Task<bool> DeleteWebhookAsync(string token, CancellationToken ct)
    {
        try
        {
            using var response = await Http.PostAsync(Url(token, "deleteWebhook"), null, ct);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// One message, at least a second after the one before. On 429 it waits once when Telegram asks for at most 30 s, else it fails. Null: sent.
    /// </summary>
    public async Task<string?> SendAsync(string token, string chat, string text, bool silent, CancellationToken ct)
    {
        await pace.Gate.WaitAsync(ct);
        try
        {
            if (pace.LastAt is { } last && clock.GetUtcNow() - last is var since && since < OneMessage)
                await Task.Delay(OneMessage - since, clock, ct);
            var (error, wait) = await PostAsync(token, chat, text, silent, ct);
            if (wait is { } seconds)
            {
                if (seconds > LongestWait)
                    error = AskedToWait;
                else
                {
                    await Task.Delay(TimeSpan.FromSeconds(seconds), clock, ct);
                    (error, wait) = await PostAsync(token, chat, text, silent, ct);
                    if (wait is not null)
                        error = AskedToWait;
                }
            }
            pace.LastAt = clock.GetUtcNow();
            return error;
        }
        finally
        {
            pace.Gate.Release();
        }
    }

    /// <returns>The error, and the seconds Telegram asked to wait on a 429.</returns>
    private async Task<(string? Error, int? Wait)> PostAsync(string token, string chat, string text, bool silent, CancellationToken ct)
    {
        try
        {
            using var response = await Http.PostAsJsonAsync(Url(token, "sendMessage"),
                new Message(chat, text.Length > MaxLength ? text[..MaxLength] : text, silent ? true : null), Body, ct);
            if (response.IsSuccessStatusCode)
                return (null, null);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return (AskedToWait, await RetryAfterAsync(response, ct) ?? LongestWait + 1);
            // Never Telegram's own description: it is not needed, and it is not ours to show.
            return (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized ? Refused : $"Telegram answered HTTP {(int)response.StatusCode}", null);
        }
        // Exception texts are not used: they can contain the URL, and the bot token is part of it.
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (NoAnswer, null);
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or InvalidOperationException)
        {
            return (NotReached, null);
        }
    }

    private static async Task<int?> RetryAfterAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return json.RootElement.TryGetProperty("parameters", out var parameters) && parameters.TryGetProperty("retry_after", out var after) && after.TryGetInt32(out var seconds)
                ? seconds : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Message(
        [property: JsonPropertyName("chat_id")] string ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("disable_notification")] bool? DisableNotification);
}

internal sealed class TelegramSender(TelegramBot bot, TelegramPlace place) : ITelegramSender
{
    public bool Configured => place.Current() is { Token: not null, Chat: not null };

    public Task<string?> SendAsync(string text, bool silent, CancellationToken ct) =>
        place.Current() is { Token: { } token, Chat: { } chat } ? bot.SendAsync(token, chat, text, silent, ct) : Task.FromResult<string?>("telegram_not_connected");
}

/// <summary>
/// A copy of the app on another port (App:Port) sends no message: the owner would get it twice, or messages of old data. It writes the message to the log
/// instead, and the alert is stored as not sent (docs/PLAN_0.10.md, section 8.4).
/// </summary>
internal sealed class CopyTelegram(IConfiguration configuration, ILogger<CopyTelegram> logger) : ITelegramSender
{
    public bool Configured => true;

    public Task<string?> SendAsync(string text, bool silent, CancellationToken ct)
    {
        var port = AppHost.Port(configuration);
        logger.LogInformation("A copy of the app on port {Port} sends no Telegram message. It would have sent: {Text}", port, text);
        return Task.FromResult<string?>($"Not sent: this is a copy of the app on port {port}");
    }
}
