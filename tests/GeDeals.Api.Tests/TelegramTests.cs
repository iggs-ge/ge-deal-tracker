using System.Net;
using System.Text;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>
/// Messages on the phone through the owner's own bot (docs/PLAN_0.13.md, section 7.4, tests 1 to 4 and 8 to 14). Telegram is a stub with recorded answers:
/// any request it was not given fails the call, so no real bot is ever reached.
/// </summary>
public class TelegramTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string Token = "123456789:AAH-recorded_answer_only_not_a_real_token_x";
    private const string BotName = "owner_deals_bot";
    /// <summary>More than an int holds: a chat id must stay a string.</summary>
    private const string ChatId = "123456789012345";

    private static string? _realBefore;

    public async Task InitializeAsync()
    {
        _realBefore ??= File.Exists(ProjectPaths.SecretsFile) ? Hash(ProjectPaths.SecretsFile) : "none";
        File.WriteAllText(factory.SecretsFile, ApiFactory.SecretsBefore);
        factory.TelegramApi.Requests.Clear();
        factory.TelegramApi.Sent.Clear();
        factory.TelegramApi.Answer = url => throw new InvalidOperationException($"Unexpected request to Telegram: {url}");
        await using var db = factory.Db();
        await db.Alerts.ExecuteDeleteAsync();
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with { Phone = new PhoneSettings() };
        await db.SaveChangesAsync();
        factory.Services.GetRequiredService<TelegramLinker>().Stop();
    }

    public Task DisposeAsync()
    {
        // 13: the real secrets file is never written by this class.
        Assert.Equal(_realBefore, File.Exists(ProjectPaths.SecretsFile) ? Hash(ProjectPaths.SecretsFile) : "none");
        return Task.CompletedTask;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpResponseMessage Me() => Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"id":123456789,"is_bot":true,"first_name":"Deals","username":"{{{BotName}}}"}}""");
    private static HttpResponseMessage SentOk() => Json(HttpStatusCode.OK, """{"ok":true,"result":{"message_id":1}}""");
    private static HttpResponseMessage Updates(params string[] updates) => Json(HttpStatusCode.OK, $$"""{"ok":true,"result":[{{string.Join(',', updates)}}]}""");

    private static string Update(long id, string chatType, string text, string chat = ChatId) =>
        $$$"""{"update_id":{{{id}}},"message":{"message_id":5,"from":{"id":{{{chat}}},"is_bot":false,"first_name":"Giorgi","username":"giorgi_t"},"chat":{"id":{{{chat}}},"type":"{{{chatType}}}","first_name":"Giorgi"},"date":1765000000,"text":"{{{text}}}"}}""";

    private static string Method(string url) => url.Split('?')[0].Split('/')[^1];

    private Task<HttpResponseMessage> PutTokenAsync(string token) => factory.SendAsync(HttpMethod.Put, "/telegram/token", new TelegramTokenInputDto(token));

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(text);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    private IReadOnlyDictionary<string, string>? Saved() => factory.Keys().Get("telegram");

    /// <summary>Token saved through the API, and the chat in the file, as after a link.</summary>
    private async Task LinkedAsync(params PhoneKind[] kinds)
    {
        await factory.Keys().SetAsync("telegram", new Dictionary<string, string> { ["botToken"] = Token, ["botName"] = BotName, ["chatId"] = ChatId }, default);
        if (kinds.Length > 0)
            await factory.SendAsync<TelegramDto>(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto(kinds, 20));
    }

    private async Task<TelegramLinkStateDto> WaitLinkAsync()
    {
        var until = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var state = await factory.GetAsync<TelegramLinkStateDto>("/telegram/link");
            if (state.State != TelegramLinkState.Waiting || DateTime.UtcNow > until)
                return state;
            await Task.Delay(20);
        }
    }

    // ---- 1: the token ----

    [Fact]
    public async Task A_token_that_works_is_saved_and_never_given_back()
    {
        factory.TelegramApi.Answer = url => Method(url) == "getMe" ? Me() : throw new InvalidOperationException(url);
        var response = await PutTokenAsync($"  {Token}  ");
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($$"""{"botName":"{{BotName}}"}""", text);
        Assert.Equal($"https://api.telegram.org/bot{Token}/getMe", Assert.Single(factory.TelegramApi.Requests));
        Assert.Equal(Token, Saved()!["botToken"]);
        Assert.Equal(BotName, Saved()!["botName"]);

        var state = await factory.GetAsync<TelegramDto>("/telegram");
        Assert.Equal((true, BotName, false, false, 20, false), (state.TokenSet, state.BotName, state.ChatLinked, state.OldPlaceSet, state.PerDay, state.IsCopy));
        Assert.Empty(state.Kinds);
        Assert.DoesNotContain(Token, await (await factory.CreateClient().GetAsync("/api/telegram")).Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task A_token_that_Telegram_refuses_is_not_saved(HttpStatusCode status)
    {
        factory.TelegramApi.Answer = _ => Json(status, """{"ok":false,"error_code":401,"description":"Unauthorized"}""");
        var response = await PutTokenAsync(Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("refused", await CodeAsync(response));
        Assert.Null(Saved());
    }

    [Fact]
    public async Task Without_Telegram_nothing_is_saved()
    {
        factory.TelegramApi.Answer = _ => throw new HttpRequestException("no network");
        var response = await PutTokenAsync(Token);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("unreachable", await CodeAsync(response));
        Assert.Null(Saved());
    }

    [Theory]
    [InlineData("123:abc/../sendMessage")]
    [InlineData("123456789:AAH-recorded_answer_only_not_a_real?x=1")]
    [InlineData("123456789:AAH-recorded_answer_only_not_a_real#token")]
    [InlineData("123456789:AAH-recorded answer_only_not_a_real_token")]
    [InlineData("abc")]
    [InlineData("123456789:short")]
    public async Task A_text_that_is_no_token_makes_no_call(string token)
    {
        var response = await PutTokenAsync(token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("form", await CodeAsync(response));
        Assert.Empty(factory.TelegramApi.Requests);
        Assert.Null(Saved());
    }

    // ---- 2 and 3: the link ----

    [Fact]
    public void A_poll_ends_well_before_the_client_gives_up()
    {
        var client = factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(TelegramBot.HttpClientName);
        Assert.True(TimeSpan.FromSeconds(TelegramBot.LinkPollSeconds + 5) <= client.Timeout, $"{client.Timeout}");
        Assert.Equal(10, TelegramBot.LinkPollSeconds);
    }

    [Fact]
    public async Task Only_the_right_code_in_a_private_chat_links_and_only_its_number_is_kept()
    {
        await factory.Keys().SetAsync("telegram", new Dictionary<string, string> { ["botToken"] = Token, ["botName"] = BotName }, default);
        string? code = null;
        var polls = 0;
        factory.TelegramApi.Answer = url =>
        {
            if (Method(url) != "getUpdates")
                throw new InvalidOperationException(url);
            if (code is null)
            {
                Thread.Sleep(10);
                return Updates();
            }
            return ++polls switch
            {
                1 => Updates(Update(700, "group", $"/start {code}", "-100200300"), Update(701, "private", "/start WRONGCODE00000000", "555")),
                2 => Updates(Update(702, "private", $"/start {code}")),
                _ => Updates(),
            };
        };
        var link = await factory.SendAsync<TelegramLinkDto>(HttpMethod.Post, "/telegram/link", new { });
        Assert.Matches($"^https://t.me/{BotName}\\?start=[A-Z0-9]{{16}}$", link.Link);
        Assert.Equal(TimeSpan.FromMinutes(5), link.Until - factory.Clock.GetUtcNow());
        code = link.Link.Split('=')[1];

        Assert.Equal(TelegramLinkState.Linked, (await WaitLinkAsync()).State);
        Assert.Equal(ChatId, Saved()!["chatId"]);
        var file = File.ReadAllText(factory.SecretsFile);
        Assert.Contains($"\"chatId\": \"{ChatId}\"", file);
        Assert.DoesNotContain("Giorgi", file);
        Assert.DoesNotContain("giorgi_t", file);
        var gets = factory.TelegramApi.Requests.Where(r => Method(r) == "getUpdates").ToList();
        Assert.All(gets.SkipLast(1), r => Assert.Contains("timeout=10", r));
        Assert.EndsWith("offset=703", gets[^1]); // read up to the last one
        Assert.True((await factory.GetAsync<StatusDto>("/status")).TelegramConnected); // 10: at once, without a new host
        Assert.True((await factory.GetAsync<TelegramDto>("/telegram")).ChatLinked);
    }

    [Fact]
    public async Task The_right_code_after_5_minutes_is_expired()
    {
        await factory.Keys().SetAsync("telegram", new Dictionary<string, string> { ["botToken"] = Token, ["botName"] = BotName }, default);
        string? code = null;
        factory.TelegramApi.Answer = url =>
        {
            if (code is null)
            {
                Thread.Sleep(10);
                return Updates();
            }
            factory.Clock.Advance(TimeSpan.FromMinutes(6));
            return Updates(Update(900, "private", $"/start {code}"));
        };
        code = (await factory.SendAsync<TelegramLinkDto>(HttpMethod.Post, "/telegram/link", new { })).Link.Split('=')[1];
        var state = await WaitLinkAsync();
        Assert.Equal((TelegramLinkState.Expired, 0), (state.State, state.SecondsLeft));
        Assert.False(Saved()!.ContainsKey("chatId"));
    }

    [Fact]
    public async Task A_webhook_is_switched_off_only_by_the_button()
    {
        await factory.Keys().SetAsync("telegram", new Dictionary<string, string> { ["botToken"] = Token, ["botName"] = BotName }, default);
        factory.TelegramApi.Answer = url => Method(url) switch
        {
            "getUpdates" => Json(HttpStatusCode.Conflict, """{"ok":false,"error_code":409,"description":"Conflict: can't use getUpdates method while webhook is active"}"""),
            "deleteWebhook" => Json(HttpStatusCode.OK, """{"ok":true,"result":true}"""),
            _ => throw new InvalidOperationException(url),
        };
        await factory.SendAsync<TelegramLinkDto>(HttpMethod.Post, "/telegram/link", new { });
        Assert.Equal(TelegramLinkState.Webhook, (await WaitLinkAsync()).State);
        Assert.DoesNotContain(factory.TelegramApi.Requests, r => Method(r) == "deleteWebhook");
        Assert.Equal(HttpStatusCode.NoContent, (await factory.SendAsync(HttpMethod.Post, "/telegram/webhook-off", new { })).StatusCode);
        Assert.Single(factory.TelegramApi.Requests, r => Method(r) == "deleteWebhook");
    }

    // ---- 4: sending ----

    [Fact]
    public async Task Sending_waits_once_when_asked_for_little_and_fails_plainly_otherwise()
    {
        await LinkedAsync();
        var answers = new Queue<HttpResponseMessage>([
            SentOk(),
            Json(HttpStatusCode.TooManyRequests, """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 3","parameters":{"retry_after":3}}"""), SentOk(),
            Json(HttpStatusCode.TooManyRequests, """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 60","parameters":{"retry_after":60}}"""),
            Json(HttpStatusCode.Forbidden, """{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}"""),
        ]);
        var times = new List<DateTimeOffset>();
        factory.TelegramApi.Answer = url =>
        {
            Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", url);
            times.Add(factory.Clock.GetUtcNow());
            return answers.Dequeue();
        };
        async Task<TelegramTestDto> TestAsync() => await factory.SendAsync<TelegramTestDto>(HttpMethod.Post, "/telegram/test", new { });

        Assert.Equal(new TelegramTestDto(true, null), await TestAsync());
        Assert.Equal($$"""{"chat_id":"{{ChatId}}","text":"{{TelegramService.TestText}}"}""", factory.TelegramApi.Sent[0].Body);
        Assert.Equal(new TelegramTestDto(true, null), await TestAsync()); // waited 3 s once
        Assert.True(times[2] - times[1] >= TimeSpan.FromSeconds(3));
        Assert.Equal(new TelegramTestDto(false, "Telegram asked to wait"), await TestAsync());
        Assert.Equal(new TelegramTestDto(false, "Telegram refused: the bot was blocked or the token is wrong"), await TestAsync());
        Assert.Empty(answers);
        // 8: one message a second.
        Assert.All(times.Zip(times.Skip(1)), pair => Assert.True(pair.Second - pair.First >= TimeSpan.FromSeconds(1), $"{pair.First} {pair.Second}"));
    }

    // ---- kinds and the day ----

    [Fact]
    public async Task Kinds_need_a_linked_chat_and_start_counting_from_the_first_one()
    {
        var refused = await factory.SendAsync(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto([PhoneKind.Drops], 20));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("notLinked", await CodeAsync(refused));

        await LinkedAsync();
        Assert.Equal(["perDay"], await factory.RefusedAsync(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto([PhoneKind.Drops], 30)));
        var first = await factory.SendAsync<TelegramDto>(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto([PhoneKind.Sites, PhoneKind.Drops], 50));
        Assert.Equal([PhoneKind.Drops, PhoneKind.Sites], first.Kinds);
        Assert.Equal((50, factory.Clock.GetUtcNow()), (first.PerDay, first.OnSince));
        factory.Clock.Advance(TimeSpan.FromHours(1));
        var later = await factory.SendAsync<TelegramDto>(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto([PhoneKind.Brief], 10));
        Assert.Equal(first.OnSince, later.OnSince);

        // The settings page cannot change them.
        var settings = await factory.GetAsync<AppSettings>("/settings");
        await factory.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { Phone = new PhoneSettings() });
        Assert.Equal([PhoneKind.Brief], (await factory.GetAsync<TelegramDto>("/telegram")).Kinds);
    }

    [Fact]
    public async Task Held_back_today_is_counted_and_starts_again_the_next_day()
    {
        var now = factory.Clock.GetUtcNow();
        await factory.SaveAsync(
            new Alert { Kind = AlertKind.ShopPrice, Code = "chance", CreatedAt = now, Text = "a", Status = AlertStatus.NotSent, StatusDetail = "limit_reached" },
            new Alert { Kind = AlertKind.ShopPrice, Code = "chance", CreatedAt = now, Text = "b", Status = AlertStatus.NotSent, StatusDetail = "limit_reached" },
            new Alert { Kind = AlertKind.ShopPrice, Code = "chance", CreatedAt = now, Text = "c", Status = AlertStatus.NotSent, StatusDetail = "not_chosen" },
            // Only in the app (the daily copy could not be saved): no message went to the phone.
            new Alert { Kind = AlertKind.Health, Code = "failed", Channel = AlertChannel.App, Status = AlertStatus.Sent, CreatedAt = now, SentAt = now, Text = "d" });
        var card = await factory.GetAsync<TelegramDto>("/telegram");
        Assert.Equal((2, (DateTimeOffset?)null), (card.HeldToday, card.LastSent));
        factory.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, (await factory.GetAsync<TelegramDto>("/telegram")).HeldToday);
    }

    [Fact]
    public async Task Remove_takes_the_token_and_chat_away_and_switches_every_kind_off()
    {
        await LinkedAsync(PhoneKind.Drops, PhoneKind.Hold);
        Assert.Equal(HttpStatusCode.NoContent, (await factory.SendAsync(HttpMethod.Delete, "/telegram")).StatusCode);
        Assert.Null(Saved());
        var state = await factory.GetAsync<TelegramDto>("/telegram");
        Assert.Equal((false, false, null), (state.TokenSet, state.ChatLinked, state.OnSince));
        Assert.Empty(state.Kinds);
        Assert.Contains("\"BotToken\":\"t\"", File.ReadAllText(factory.SecretsFile).Replace(" ", "")); // only Keys is written
    }

    // ---- 9: the token is never shown ----

    [Fact]
    public async Task The_token_is_in_no_log_answer_or_row()
    {
        factory.TelegramApi.Answer = url => Method(url) switch
        {
            "getMe" => Me(),
            "sendMessage" => Json(HttpStatusCode.Forbidden, $$"""{"ok":false,"description":"bot{{Token}} was blocked"}"""),
            _ => throw new InvalidOperationException(url),
        };
        var answers = new List<string> { await (await PutTokenAsync(Token)).Content.ReadAsStringAsync() };
        await factory.Keys().SetAsync("telegram", new Dictionary<string, string> { ["botToken"] = Token, ["botName"] = BotName, ["chatId"] = ChatId }, default);
        answers.Add(await (await factory.SendAsync(HttpMethod.Put, "/telegram/kinds", new TelegramKindsDto([PhoneKind.Sites], 20))).Content.ReadAsStringAsync());
        answers.Add(await (await factory.SendAsync(HttpMethod.Post, "/telegram/test", new { })).Content.ReadAsStringAsync());
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<GeDeals.Core.Contracts.IAlertService>().TellSitesAsync(["Mydepo"], default);
        answers.Add(await (await factory.CreateClient().GetAsync("/api/telegram")).Content.ReadAsStringAsync());
        answers.Add(await (await factory.CreateClient().GetAsync("/api/alerts")).Content.ReadAsStringAsync());
        answers.Add(await (await factory.CreateClient().GetAsync("/api/status")).Content.ReadAsStringAsync());

        Assert.All(answers, a => Assert.DoesNotContain(Token, a));
        Assert.DoesNotContain(factory.Logs, l => l.Contains(Token) || l.Contains("123456789:AAH"));
        await using var db = factory.Db();
        var alert = await db.Alerts.SingleAsync();
        Assert.Equal((AlertStatus.Failed, "Telegram refused: the bot was blocked or the token is wrong"), (alert.Status, alert.StatusDetail));
        Assert.DoesNotContain(Token, alert.Text);
        Assert.Equal("Telegram refused: the bot was blocked or the token is wrong", (await factory.GetAsync<TelegramDto>("/telegram")).LastError);
    }

    // ---- 11: the old place ----

    [Fact]
    public async Task The_old_part_Telegram_still_sends_and_is_named()
    {
        await using var old = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotToken"] = Token, ["Telegram:ChatId"] = "42",
        })));
        factory.TelegramApi.Answer = url => Method(url) == "sendMessage" ? SentOk() : throw new InvalidOperationException(url);
        var state = JsonSerializer.Deserialize<TelegramDto>(await old.CreateClient().GetStringAsync("/api/telegram"), JsonDefaults.Api)!;
        Assert.Equal((false, true, true), (state.TokenSet, state.OldPlaceSet, state.ChatLinked));
        var sent = await old.CreateClient().PostAsync("/api/telegram/test", null);
        Assert.Contains("\"sent\":true", await sent.Content.ReadAsStringAsync());
        Assert.Contains("\"chat_id\":\"42\"", factory.TelegramApi.Sent[^1].Body);
    }

    // ---- 12: a copy ----

    [Fact]
    public async Task A_copy_changes_nothing()
    {
        await LinkedAsync();
        var before = Hash(factory.SecretsFile);
        await using var copy = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = "5081" })));
        var client = copy.CreateClient();
        HttpRequestMessage Request(HttpMethod method, string path, object? body = null) =>
            new(method, "/api/telegram" + path) { Content = body is null ? null : System.Net.Http.Json.JsonContent.Create(body, options: JsonDefaults.Api) };
        foreach (var request in new[]
                 {
                     Request(HttpMethod.Put, "/token", new TelegramTokenInputDto(Token)), Request(HttpMethod.Post, "/link"), Request(HttpMethod.Post, "/webhook-off"),
                     Request(HttpMethod.Put, "/kinds", new TelegramKindsDto([PhoneKind.Drops], 20)), Request(HttpMethod.Post, "/test"), Request(HttpMethod.Delete, ""),
                 })
            Assert.Equal("copy", await ConflictAsync(await client.SendAsync(request)));
        Assert.True(JsonSerializer.Deserialize<TelegramDto>(await client.GetStringAsync("/api/telegram"), JsonDefaults.Api)!.IsCopy);
        Assert.Equal(before, Hash(factory.SecretsFile));
        Assert.Empty(factory.TelegramApi.Requests);
    }

    // ---- 14: no real call ----

    [Fact]
    public async Task A_call_the_test_did_not_record_fails_and_reaches_nothing()
    {
        await LinkedAsync();
        Assert.Equal(new TelegramTestDto(false, "Telegram could not be reached"), await factory.SendAsync<TelegramTestDto>(HttpMethod.Post, "/telegram/test", new { }));
        Assert.Single(factory.TelegramApi.Requests);
    }
}
