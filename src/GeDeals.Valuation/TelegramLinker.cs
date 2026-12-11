using System.Security.Cryptography;
using GeDeals.Core.Dtos;

namespace GeDeals.Valuation;

/// <summary>
/// Links the owner's chat with a one-time code (docs/PLAN_0.13.md, section 7.2): he opens t.me/bot?start=CODE and presses Start; the app asks getUpdates
/// again and again for at most 5 minutes and takes the chat of the first private message that is exactly "/start CODE". Only the chat number is kept,
/// never a name. One wait at a time: a new one ends the one before. The code is not secret, but it is not logged either.
/// </summary>
internal sealed class TelegramLinker(TelegramBot bot, TelegramPlace place, TimeProvider clock)
{
    public static readonly TimeSpan Longest = TimeSpan.FromMinutes(5);
    private const int CodeLength = 16;
    private static readonly TimeSpan AfterNoAnswer = TimeSpan.FromSeconds(3);

    private readonly Lock _lock = new();
    private CancellationTokenSource? _stop;
    private int _round;
    private TelegramLinkState _state = TelegramLinkState.Expired;
    private DateTimeOffset _until;

    public static string NewCode() => RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", CodeLength);

    public TelegramLinkDto Start(string token, string botName)
    {
        int round;
        string code;
        CancellationToken stop;
        lock (_lock)
        {
            _stop?.Cancel();
            _stop = new CancellationTokenSource();
            stop = _stop.Token;
            round = ++_round;
            code = NewCode();
            _until = clock.GetUtcNow() + Longest;
            _state = TelegramLinkState.Waiting;
        }
        var until = _until;
        _ = Task.Run(() => WaitAsync(token, code, until, round, stop), CancellationToken.None);
        return new($"https://t.me/{botName}?start={code}", until);
    }

    public TelegramLinkStateDto State()
    {
        lock (_lock)
            return new(_state, _state == TelegramLinkState.Waiting ? Math.Max(0, (int)Math.Ceiling((_until - clock.GetUtcNow()).TotalSeconds)) : 0);
    }

    public void Stop()
    {
        lock (_lock)
        {
            _stop?.Cancel();
            _round++;
            _state = TelegramLinkState.Expired;
        }
    }

    private void End(int round, TelegramLinkState state)
    {
        lock (_lock)
            if (round == _round)
                _state = state;
    }

    private async Task WaitAsync(string token, string code, DateTimeOffset until, int round, CancellationToken stop)
    {
        try
        {
            long? offset = null;
            while (clock.GetUtcNow() < until && !stop.IsCancellationRequested)
            {
                var (reply, updates) = await bot.GetUpdatesAsync(token, offset, TelegramBot.LinkPollSeconds, stop);
                if (reply == TelegramBot.Reply.Webhook || reply == TelegramBot.Reply.Refused)
                {
                    End(round, reply == TelegramBot.Reply.Webhook ? TelegramLinkState.Webhook : TelegramLinkState.Refused);
                    return;
                }
                if (reply == TelegramBot.Reply.Unreachable)
                {
                    await Task.Delay(AfterNoAnswer, clock, stop);
                    continue;
                }
                foreach (var update in updates)
                {
                    offset = Math.Max(offset ?? 0, update.Id + 1);
                    // A group, a wrong code or a code that came too late is not him.
                    if (update is { ChatType: "private", ChatId: { } chat } && update.Text == $"/start {code}" && clock.GetUtcNow() <= until)
                    {
                        lock (_lock)
                            if (round != _round)
                                return;
                        var fields = new Dictionary<string, string>(place.Saved ?? new Dictionary<string, string>()) { [TelegramPlace.ChatField] = chat };
                        if (!fields.ContainsKey(TelegramPlace.TokenField))
                            return; // removed meanwhile
                        await place.SaveAsync(fields, CancellationToken.None);
                        // Tells Telegram that the updates up to this one are read, so the code is not seen again.
                        await bot.GetUpdatesAsync(token, offset, 0, CancellationToken.None);
                        End(round, TelegramLinkState.Linked);
                        return;
                    }
                }
            }
            End(round, TelegramLinkState.Expired);
        }
        catch (OperationCanceledException)
        {
            // stopped by a new wait or by Remove
        }
        catch (Exception)
        {
            End(round, TelegramLinkState.Expired); // never its text: it may hold the URL with the token
        }
    }
}
