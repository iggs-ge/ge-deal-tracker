using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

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
