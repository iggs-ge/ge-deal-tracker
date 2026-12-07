using System.Net.Http.Json;
using GeDeals.Core.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GeDeals.Valuation;

internal interface ITelegramSender
{
    /// <summary>True when a bot token and chat id are configured.</summary>
    bool Configured { get; }

    /// <summary>Null when the message was sent, otherwise a short error. The error never contains the bot token.</summary>
    Task<string?> SendAsync(string text, CancellationToken ct);
}

internal sealed class TelegramSender(HttpClient http, IConfiguration configuration) : ITelegramSender
{
    /// <summary>Telegram refuses longer messages.</summary>
    private const int MaxLength = 4096;

    private string? Token => configuration["Telegram:BotToken"];
    private string? ChatId => configuration["Telegram:ChatId"];

    public bool Configured => !string.IsNullOrWhiteSpace(Token) && !string.IsNullOrWhiteSpace(ChatId);

    public async Task<string?> SendAsync(string text, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(
                $"https://api.telegram.org/bot{Token}/sendMessage",
                new { chat_id = ChatId, text = text.Length > MaxLength ? text[..MaxLength] : text }, ct);
            return response.IsSuccessStatusCode ? null : $"Telegram answered HTTP {(int)response.StatusCode}";
        }
        // Exception texts are not used: they can contain the URL, and the bot token is part of it.
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return "Telegram did not answer in time";
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or InvalidOperationException)
        {
            return "Telegram could not be reached";
        }
    }
}

/// <summary>
/// A copy of the app on another port (App:Port) sends no message: the owner would get it twice, or messages of old data. It writes the message to the log
/// instead, and the alert is stored as not sent (docs/PLAN_0.10.md, section 8.4).
/// </summary>
internal sealed class CopyTelegram(IConfiguration configuration, ILogger<CopyTelegram> logger) : ITelegramSender
{
    public bool Configured => true;

    public Task<string?> SendAsync(string text, CancellationToken ct)
    {
        var port = AppHost.Port(configuration);
        logger.LogInformation("A copy of the app on port {Port} sends no Telegram message. It would have sent: {Text}", port, text);
        return Task.FromResult<string?>($"Not sent: this is a copy of the app on port {port}");
    }
}
