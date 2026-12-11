using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

/// <summary>What goes to the phone (docs/PLAN_0.13.md, section 7.4, tests 5 to 8): only chosen kinds, nothing old, the sites once a day, the limit of the day.</summary>
public class PhoneTests(TestDatabase database) : DatabaseTest(database)
{
    private Task<List<Alert>> Alerts() => ReadAsync(db => db.Alerts.AsNoTracking().OrderBy(a => a.Id).ToListAsync());

    private async Task PhoneAsync(DateTimeOffset since, int perDay = 20, params PhoneKind[] kinds)
    {
        Telegram.Configured = true;
        await using var db = NewContext();
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with { TelegramMaxPerRun = 365, Phone = new PhoneSettings { Kinds = kinds, PerDay = perDay, OnSince = since } };
        await db.SaveChangesAsync();
    }

    private async Task DispatchAsync(params Alert[] alerts)
    {
        await using var db = NewContext();
        var limit = (await db.Settings.AsNoTracking().SingleAsync()).Data.TelegramMaxPerRun;
        await new AlertDispatcher(db, Telegram, Clock).SaveAndSendAsync(alerts, limit, default);
    }

    private Alert Chance(int n) => new() { Kind = AlertKind.ShopPrice, Code = GeDeals.Valuation.Shops.ChanceService.Code, CreatedAt = Clock.GetUtcNow(), Text = $"in app {n}", PhoneText = $"phone {n}" };

    [Fact]
    public async Task Nothing_old_and_nothing_of_another_kind_is_sent()
    {
        var old = Clock.GetUtcNow();
        await SaveAsync(Enumerable.Range(0, 114).Select(i => new Alert
        {
            Kind = i < 102 ? AlertKind.Health : AlertKind.ShopPrice, Code = i < 102 ? "failed" : GeDeals.Valuation.Shops.ChanceService.Code, CreatedAt = old.AddDays(-1), Text = "old",
            Status = AlertStatus.NotSent, StatusDetail = "telegram_not_connected",
        }));
        Clock.Advance(TimeSpan.FromHours(1));
        await PhoneAsync(Clock.GetUtcNow(), kinds: [PhoneKind.Chances]);
        var before = new Alert { Kind = AlertKind.ShopPrice, Code = GeDeals.Valuation.Shops.ChanceService.Code, CreatedAt = old, Text = "made before" };
        var brief = new Alert { Kind = AlertKind.ShopPrice, Code = GeDeals.Valuation.Shops.BriefService.Code, CreatedAt = Clock.GetUtcNow(), Text = "brief" };
        await DispatchAsync(Chance(1), before, brief, Chance(2));

        Assert.Equal(["phone 1", "phone 2"], Telegram.Sent);
        var made = (await Alerts()).Skip(114).ToList();
        Assert.Equal([null, "not_chosen", "not_chosen", null], made.Select(a => a.StatusDetail));
        Assert.Equal(114, (await Alerts()).Take(114).Count(a => a.Status == AlertStatus.NotSent));
    }

    [Fact]
    public async Task Without_a_chosen_kind_nothing_is_sent_even_when_linked()
    {
        Telegram.Configured = true;
        await DispatchAsync(Chance(1));
        Assert.Empty(Telegram.Sent);
        Assert.Equal("not_chosen", Assert.Single(await Alerts()).StatusDetail);
    }

    [Fact]
    public async Task Sites_go_as_one_silent_line_a_day_and_never_one_by_one()
    {
        await PhoneAsync(Clock.GetUtcNow().AddHours(-1), kinds: [PhoneKind.Sites, PhoneKind.Chances]);
        var runs = Enumerable.Range(0, 36).Select(i => new CollectionRun { SourceCode = $"site{i}", Kind = RunKind.Focus, Status = RunStatus.Failed, PagesFetched = 1, StartedAt = Clock.GetUtcNow() }).ToArray();
        await SaveAsync(runs);
        await CheckHealthAsync(runs);
        Assert.Equal(36, (await Alerts()).Count);
        Assert.Empty(Telegram.Sent);

        await using (var db = NewContext())
        {
            var service = new AlertService(db, Telegram, new AlertDispatcher(db, Telegram, Clock), Clock);
            await service.TellSitesAsync([], default);
            Assert.Empty(Telegram.Sent);
            await service.TellSitesAsync(["Mydepo", "Zoommer", "Alta"], default);
            await service.TellSitesAsync(["Mydepo"], default); // once a day
        }
        Assert.Equal("3 sites stopped since yesterday: Mydepo, Zoommer, Alta. Open Data health on your PC.", Assert.Single(Telegram.Sent));
        Assert.True(Assert.Single(Telegram.Silent));
        var line = (await Alerts())[^1];
        Assert.Equal((AlertKind.Health, "healthDay", AlertStatus.Sent), (line.Kind, line.Code, line.Status));
    }

    [Fact]
    public async Task A_health_alert_is_said_to_be_in_the_daily_line_only_when_sites_are_chosen()
    {
        Alert Failed() => new() { Kind = AlertKind.Health, Code = "failed", CreatedAt = Clock.GetUtcNow(), Text = "biblusi could not be read" };
        await PhoneAsync(Clock.GetUtcNow().AddHours(-1), kinds: [PhoneKind.Chances]);
        await DispatchAsync(Failed());
        await PhoneAsync(Clock.GetUtcNow().AddHours(-1), kinds: [PhoneKind.Sites]);
        await DispatchAsync(Failed());

        Assert.Empty(Telegram.Sent);
        Assert.Equal(["not_chosen", "daily_line"], (await Alerts()).Select(a => a.StatusDetail));
    }

    [Fact]
    public async Task An_alert_only_in_the_app_does_not_use_up_the_messages_of_the_day()
    {
        await PhoneAsync(Clock.GetUtcNow().AddHours(-1), perDay: 2, kinds: [PhoneKind.Chances]);
        var now = Clock.GetUtcNow();
        await SaveAsync(new Alert { Kind = AlertKind.Health, Code = "failed", Channel = AlertChannel.App, Status = AlertStatus.Sent, CreatedAt = now, SentAt = now, Text = "copy" });
        await DispatchAsync(Chance(1), Chance(2));

        Assert.Equal(["phone 1", "phone 2\n\nThis is the last message today (limit 2). The rest are in the app on your PC."], Telegram.Sent);
    }

    [Fact]
    public void A_followed_niche_tells_the_phone_a_lower_price_without_the_price_it_cannot_date()
    {
        var told = new GeDeals.Valuation.Shops.NicheTold(new DateOnly(2026, 12, 4), [], 1_400);
        Assert.Contains("1,234.00 ₾ now", GeDeals.Valuation.Shops.NicheView.Change(told, [], 1_234));
        Assert.Equal("One of its goods has a lower price than all since you follow it. Open it on your PC to see the price and when it was seen.",
            GeDeals.Valuation.Shops.NicheView.Change(told, [], 1_234, phone: true));
    }

    [Fact]
    public async Task The_twentieth_message_says_it_is_the_last_and_the_rest_wait_in_the_app()
    {
        await PhoneAsync(Clock.GetUtcNow().AddHours(-1), perDay: 20, kinds: [PhoneKind.Chances]);
        await DispatchAsync([.. Enumerable.Range(1, 15).Select(Chance)]);
        await DispatchAsync([.. Enumerable.Range(16, 7).Select(Chance)]);

        Assert.Equal(20, Telegram.Sent.Count);
        Assert.DoesNotContain("This is the last message today", Telegram.Sent[18]);
        Assert.Equal("phone 20\n\nThis is the last message today (limit 20). The rest are in the app on your PC.", Telegram.Sent[19]);
        var alerts = await Alerts();
        Assert.Equal(["limit_reached", "limit_reached"], alerts.Skip(20).Select(a => a.StatusDetail));
        Assert.All(alerts.Take(20), a => Assert.Equal(AlertStatus.Sent, a.Status));

        Clock.Advance(TimeSpan.FromDays(1));
        await DispatchAsync(Chance(23));
        Assert.Equal("phone 23", Telegram.Sent[^1]);
    }

    [Fact]
    public void Phone_texts_hold_the_price_its_age_and_the_link_but_never_his_own_numbers()
    {
        var item = new ShopItem
        {
            ExternalId = "tv", KindCode = "tvs", ReadOn = "list", ShopCode = "zoommer", Shop = new Shop { Code = "zoommer", Name = "Zoommer" }, Title = "TV", Price = 1_299, SeenAt = Now.AddHours(-2),
            Url = "https://zoommer.ge/tv",
        };
        Assert.Equal("TV Samsung 55\": 1,299 ₾ at Zoommer (was 1,449 ₾), seen 2 h ago. https://zoommer.ge/tv", PhoneText.MyList("TV Samsung 55\"", item, 1_449, Now));
        Assert.Equal("Hold or sell: Shops now ask 820 ₾ for iPhone 13 128GB (seen today), below what you need. Your numbers are in the app.",
            PhoneText.HoldBelow("iPhone 13 128GB", 820, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10)));
        Assert.Equal("Your brief of 11 Dec is ready: 3 chances, 2 purchases need you. Open it on your PC.", PhoneText.Brief(new DateOnly(2026, 12, 11), 3, 2));
        Assert.Equal("seen just now", PhoneText.Seen(Now, Now));
        Assert.Equal("seen 5 min ago", PhoneText.Seen(Now.AddMinutes(-5), Now));
        Assert.Equal("seen 3 days ago", PhoneText.Seen(Now.AddDays(-3), Now));
    }
}
