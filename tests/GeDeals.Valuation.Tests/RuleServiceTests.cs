using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class RuleServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private static readonly RuleCondition BelowMarket = new() { Signal = RuleSignal.BelowMarketPct, Value = 12 };
    private static readonly RuleCondition Private = new() { Signal = RuleSignal.SellerType, Seller = SellerType.Private };

    private static IEnumerable<Listing> MarketAt20000() => Enumerable.Range(0, 16).Select(_ => Car(20000, change: x => x.SellerType = SellerType.Dealer));
    private Task<List<Deal>> Deals() => ReadAsync(db => db.Deals.OrderBy(d => d.Id).ToListAsync());
    private Task<List<Alert>> Alerts() => ReadAsync(db => db.Alerts.OrderBy(a => a.Id).ToListAsync());
    private Task SetPrice(Listing x, decimal price, string currency = "GEL") => ReadAsync(db => db.Listings.Where(l => l.Id == x.Id).ExecuteUpdateAsync(s => s
        .SetProperty(l => l.Price, price).SetProperty(l => l.Currency, currency)
        .SetProperty(l => l.PriceGel, currency == "USD" ? price * Rate : price).SetProperty(l => l.PriceUsd, currency == "USD" ? price : price / Rate)));

    [Fact]
    public async Task A_deal_and_one_alert_for_all_rules_that_fired()
    {
        var cheap = Car(15000);
        var target = Target(Categories.Cars, AlertChannel.Telegram, BelowMarket, Private);
        await SaveAsync([.. MarketAt20000(), cheap, target]);
        await RecomputeAsync();
        Assert.Equal(2, await EvaluateAsync(target));

        var deals = await Deals();
        Assert.Equal(2, deals.Count);
        Assert.All(deals, d => Assert.Equal((cheap.Id, 15000m, "GEL", DealStatus.New), (d.ListingId, d.Price, d.Currency, d.Status)));
        Assert.Equal(25, deals.Single(d => d.Reasons[0].Signal == RuleSignal.BelowMarketPct).Reasons[0].Value);
        var alert = Assert.Single(await Alerts());
        Assert.Equal((AlertKind.Deal, AlertStatus.NotSent, "telegram_not_connected", cheap.Id), (alert.Kind, alert.Status, alert.StatusDetail, alert.ListingId!.Value));
        Assert.Empty(Telegram.Sent);
        Assert.Equal([RuleSignal.BelowMarketPct, RuleSignal.SellerType], alert.Reasons.Select(r => r.Signal));
        Assert.Equal($"""
            კარგი შეთავაზება
            {cheap.Title}
            25%-ით იაფია, ვიდრე 16 მსგავსი. ისინი ითხოვენ 20,000 GEL
            ყიდის კერძო პირი
            ფასი: 15,000 GEL · თბილისი
            მაქსიმუმ გადაიხადე 15,000 GEL, დაიწყე 14,250 GEL-ით
            სია: Sample target
            {cheap.Url}
            """.ReplaceLineEndings("\n"), alert.Text);
    }

    [Fact]
    public async Task English_text_has_the_profit_only_with_costs()
    {
        var cheap = Car(15000);
        var target = Target(Categories.Cars, AlertChannel.Telegram, new RuleCondition { Signal = RuleSignal.GoodDeal });
        await SettingsAsync(Settings with { MessageLanguage = "en" });
        await SaveAsync([.. Enumerable.Range(0, 16).Select(i => Car(i < 8 ? 19000 : 21000)), cheap, target,
            new CostProfile { Category = Categories.Cars, CostsSet = true, NegotiationPct = 5, Costs = [Fixed(500)] }]);
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target));
        // 19,000 x 0.95 = 18,050, minus 500 and 15,000
        Assert.Equal($"""
            Good deal
            {cheap.Title}
            25% below 16 similar ones, they ask 19,000-21,000 GEL
            Price: 15,000 GEL · თბილისი
            Do not pay more than 15,000 GEL, first offer 14,250 GEL
            About 2,550 GEL stay for you after costs
            Watch list: Sample target
            {cheap.Url}
            """.ReplaceLineEndings("\n"), Assert.Single(await Alerts()).Text);
    }

    [Theory]
    [InlineData("flat", "არ ვიცით, რა მდგომარეობაშია შენობა", "თუ იმავე მდგომარეობაშია, როგორშიც სხვები: მაქსიმუმ გადაიხადე 150,000 GEL, დაიწყე 142,500 GEL-ით. რემონტის ფასი გამოაკელი")]
    [InlineData("land", "არ ვიცით, რისი აშენება შეიძლება იქ", "თუ იქ იმავეს აშენება შეიძლება: მაქსიმუმ გადაიხადე 150,000 GEL, დაიწყე 142,500 GEL-ით")]
    [InlineData("commercial", "არ ვიცით, რა მდგომარეობაშია", "თუ იმავე მდგომარეობაშია, როგორშიც სხვები: მაქსიმუმ გადაიხადე 150,000 GEL, დაიწყე 142,500 GEL-ით. რემონტის ფასი გამოაკელი")]
    public async Task A_cheap_home_with_an_unknown_building_is_reported_with_its_doubt(string type, string doubt, string most)
    {
        Listing Home(decimal price) => type == "flat" ? SsGeFlat(price) : Property(type, price, 50);
        var cheap = Home(150_000);
        var target = Target(Categories.RealEstate, AlertChannel.Telegram, new RuleCondition { Signal = RuleSignal.GoodDeal });
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => Home(200_000)), cheap, target]);
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target));
        var text = Assert.Single(await Alerts()).Text;
        Assert.StartsWith($"იაფია, ჯერ შეამოწმე: {doubt}\n", text);
        Assert.Contains($"\n{most}\n", text);
        Assert.DoesNotContain("კარგი შეთავაზება", text);
        Assert.Equal("Cheap, check it first", Assert.Single(await Deals()).Reasons[0].Text);
    }

    [Fact]
    public async Task For_a_normal_price_the_most_to_pay_is_for_selling_it_again()
    {
        var car = Car(20000);
        await SettingsAsync(Settings with { MessageLanguage = "en" });
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        await SaveAsync([.. Enumerable.Range(0, 16).Select(_ => Car(20000, change: x => x.SellerType = SellerType.Dealer)), car, target]);
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Contains("\nTo sell it again, do not pay more than 17,250 GEL\n", Assert.Single(await Alerts()).Text); // 19,000 / 1.1 = 17,272
    }

    [Fact]
    public async Task What_is_there_when_watching_begins_is_nothing_new()
    {
        Telegram.Configured = true;
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        target.LastEvaluatedAt = null;
        await SaveAsync(Car(15000), target);
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Equal(DealStatus.Seen, Assert.Single(await Deals()).Status);
        Assert.Empty(await Alerts());
        Assert.Equal(Now, (await ReadAsync(db => db.FocusTargets.SingleAsync())).LastEvaluatedAt);

        await SaveAsync(Car(16000));
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Equal([DealStatus.Seen, DealStatus.New], (await Deals()).Select(d => d.Status));
        Assert.Single(Telegram.Sent);
    }

    [Fact]
    public async Task Only_the_chosen_place_of_the_tree_matches()
    {
        var chair = Goods("chairs", "a", 10);
        var target = Target(Categories.General, AlertChannel.App, Private);
        target.CategoryCode = "furniture";
        await SaveAsync(chair, Goods("tires", "b", 10), target);
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Equal(chair.Id, Assert.Single(await Deals()).ListingId);
    }

    [Fact]
    public async Task An_old_ad_is_no_news_before_its_price_drops()
    {
        var old = Car(15000, change: x => x.FirstSeen = Now.AddDays(-200));
        var target = Target(Categories.Cars, AlertChannel.App, Private);
        await SaveAsync(old, target);
        await RecomputeAsync();
        Assert.Equal(0, await EvaluateAsync(target));
        ListingSnapshot Snap(int daysAgo, decimal price) => new() { ListingId = old.Id, SeenAt = Now.AddDays(-daysAgo), Price = price, Currency = "GEL", PriceGel = price, Reason = SnapshotReason.Change };
        await SaveAsync(Snap(200, 17000), Snap(1, 15000));
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target));
    }

    [Fact]
    public async Task The_same_deal_is_reported_again_only_after_a_real_price_cut()
    {
        var cheap = Car(15000);
        var target = Target(Categories.Cars, AlertChannel.Telegram, BelowMarket);
        await SaveAsync([.. MarketAt20000(), cheap, target]);
        async Task<int> Again()
        {
            await RecomputeAsync();
            Clock.Advance(TimeSpan.FromHours(1));
            return await EvaluateAsync(target);
        }
        Assert.Equal(1, await Again());
        Assert.Equal(0, await Again());
        await SetPrice(cheap, 14900); // 0.7%
        Assert.Equal(0, await Again());
        await SetPrice(cheap, 5960, "USD"); // 14,900 GEL: only the currency changed
        Assert.Equal(0, await Again());
        await SetPrice(cheap, 16000);
        Assert.Equal(0, await Again());
        await SetPrice(cheap, 14850); // 1% below the last deal
        Assert.Equal(1, await Again());
        await SetPrice(cheap, 5700, "USD"); // 14,250 GEL
        Assert.Equal(1, await Again());
        Assert.Equal([15000m, 14850m, 5700m], (await Deals()).Select(d => d.Price));
    }

    [Fact]
    public async Task A_repost_of_the_same_car_is_not_a_new_deal()
    {
        Action<Listing> vin = x => x.Vin = "JTDKN3DU5A0123456";
        var target = Target(Categories.Cars, AlertChannel.Telegram, BelowMarket);
        var first = Car(15000, change: vin);
        await SaveAsync([.. MarketAt20000(), first, Car(15500, change: vin), target]);
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target)); // two posts in one evaluation: the cheaper one
        Assert.Equal(first.Id, Assert.Single(await Deals()).ListingId);

        await SaveAsync(Car(15000, change: vin));
        await RecomputeAsync();
        Assert.Equal(0, await EvaluateAsync(target));
        await SaveAsync(Car(14500, change: vin));
        await RecomputeAsync();
        Assert.Equal(1, await EvaluateAsync(target));
    }

    [Fact]
    public void Finding_past_deals_does_not_get_slow_with_many_of_them()
    {
        PastDeal Deal(int id, int hour, string? item = null) => new(1, id, item, 100, "GEL", 100, Now.AddHours(hour));
        var past = new PastDeals([.. Enumerable.Range(0, 60_000).Select(i => Deal(i, 0, $"vin:{i}")), Deal(5, 2, "vin:7"), Deal(6, 1)]);
        Assert.Equal(Now.AddHours(2), past.Latest(1, 5, null)!.FiredAt);
        Assert.Equal((5L, Now.AddHours(2)), (past.Latest(1, 7, "vin:7")!.ListingId, past.Latest(1, 7, "vin:7")!.FiredAt)); // the same item, posted again
        Assert.Equal(Now, past.Latest(1, 7, null)!.FiredAt);
        Assert.Null(past.Latest(2, 5, "vin:5"));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(60_000, Enumerable.Range(0, 60_000).Count(i => past.Latest(1, i, $"vin:{i}") is not null));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"60,000 lookups took {watch.Elapsed}"); // a scan of the list for each one takes far longer
    }

    [Fact]
    public async Task Matches_follow_the_filters()
    {
        var fits = Car(15000);
        var expensive = Car(30000);
        var target = Target(Categories.Cars, AlertChannel.App, Private);
        target.Filters["price"] = new FilterValue { Max = 20000, Currency = "GEL" };
        await SaveAsync(fits, expensive, Car(15000, change: x => x.DealType = DealType.Rent), Car(15000, change: Removed(3)), Car(null), target);
        Assert.Equal(1, await EvaluateAsync(target)); // no market price needed for this rule
        Assert.Equal([fits.Id], await ReadAsync(db => db.FocusMatches.Select(m => m.ListingId).ToListAsync()));
        Assert.Empty(await Alerts()); // channel App: the deal alone

        Clock.Advance(TimeSpan.FromHours(1));
        await SetPrice(fits, 25000);
        await SetPrice(expensive, 19000);
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Equal([expensive.Id], await ReadAsync(db => db.FocusMatches.Select(m => m.ListingId).ToListAsync()));
    }

    [Fact]
    public async Task Paused_target_disabled_rule_and_alerts_off()
    {
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        target.Active = false;
        target.AlertsEnabled = false;
        await SaveAsync(Car(15000), target);
        Assert.Equal(0, await EvaluateAsync(target));
        Assert.Equal(1, await ReadAsync(db => db.FocusMatches.CountAsync()));

        await ReadAsync(db => db.FocusTargets.ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, true)));
        await ReadAsync(db => db.Rules.ExecuteUpdateAsync(s => s.SetProperty(r => r.Enabled, false)));
        Assert.Equal(0, await EvaluateAsync(target));

        await ReadAsync(db => db.Rules.ExecuteUpdateAsync(s => s.SetProperty(r => r.Enabled, true)));
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Empty(await Alerts());
        Assert.Equal(0, await EvaluateAsync(new FocusTarget { Id = -1, Name = "gone", Category = Categories.Cars }));
    }

    [Fact]
    public async Task Listings_not_seen_for_some_days_give_no_deal()
    {
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        await SaveAsync(Car(15000, change: x => x.LastSeen = Now.AddDays(-3.1)), Car(15000, change: x => x.LastSeen = Now.AddDays(-2.9)), target);
        Assert.Equal(1, await EvaluateAsync(target));
    }

    [Fact]
    public async Task Price_drops_come_from_the_stored_history()
    {
        var car = Car(17000);
        var target = Target(Categories.Cars, AlertChannel.Telegram, new RuleCondition { Signal = RuleSignal.PriceDropCount, Value = 2, Days = 14 });
        await SaveAsync(car, Car(17000), target);
        ListingSnapshot Snap(int daysAgo, decimal price, SnapshotReason reason = SnapshotReason.Change) =>
            new() { ListingId = car.Id, SeenAt = Now.AddDays(-daysAgo), Price = price, Currency = "GEL", PriceGel = price, Reason = reason };
        await SaveAsync(Snap(20, 19000, SnapshotReason.First), Snap(11, 19000, SnapshotReason.Heartbeat), Snap(10, 18000), Snap(1, 17000));
        Assert.Equal(1, await EvaluateAsync(target));
        Assert.Equal("Price dropped 2 times in 14 days", Assert.Single(await Deals()).Reasons.Single().Text);
    }

    [Fact]
    public async Task Best_score_is_sent_first_suspicious_last_and_the_rest_is_not_sent()
    {
        Telegram.Configured = true;
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        await SettingsAsync(Settings with { TelegramMaxPerRun = 2, MessageLanguage = "en" });
        await SaveAsync([.. MarketAt20000(), Car(16000), Car(15000), Car(4000), target]);
        await RecomputeAsync();
        Assert.Equal(3, await EvaluateAsync(target));
        Assert.Equal(2, Telegram.Sent.Count);
        Assert.Contains("Price: 15,000 GEL", Telegram.Sent[0]);
        Assert.Contains("Price: 16,000 GEL", Telegram.Sent[1]);
        var alerts = await Alerts();
        Assert.Equal([AlertStatus.Sent, AlertStatus.Sent, AlertStatus.NotSent], alerts.Select(a => a.Status));
        Assert.Equal([null, null, "limit_reached"], alerts.Select(a => a.StatusDetail));
        Assert.Equal(Now, alerts[0].SentAt);
        Assert.StartsWith("Cheap, check it first: the price is suspiciously low", alerts[2].Text);
        Assert.DoesNotContain("pay more", alerts[2].Text);
    }

    [Fact]
    public async Task A_failed_message_is_recorded_and_not_repeated()
    {
        Telegram.Configured = true;
        Telegram.Error = "Telegram answered HTTP 400";
        var target = Target(Categories.Cars, AlertChannel.Telegram, Private);
        await SaveAsync(Car(15000), target);
        await EvaluateAsync(target);
        await EvaluateAsync(target);
        var alert = Assert.Single(await Alerts());
        Assert.Equal((AlertStatus.Failed, "Telegram answered HTTP 400", null), (alert.Status, alert.StatusDetail, alert.SentAt));
        Assert.StartsWith("Sample ", alert.Text); // no verdict: no advice before the title
    }
}
