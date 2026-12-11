using System.Net;
using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>
/// Data health of the sources abroad (docs/PLAN_0.11.md, section 9): Data today's line of the USA and one row per US source with its one action. Offers are
/// stored as a reader would store them, or read through the made-up APIs with the saved answers; no request leaves the test.
/// </summary>
public class AbroadHealthTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string Key = "SECRET-123";
    private static readonly string LegoBarcode = ShopData.RealBarcode(19425340123);

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate market_pairs, shop_products, source_days restart identity cascade");
        await db.Sources.ExecuteUpdateAsync(x => x.SetProperty(s => s.OffersDeleted, 0).SetProperty(s => s.OffersDeletedOn, (DateOnly?)null));
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = Today.AddDays(-2), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private DateTimeOffset Now => factory.Clock.GetUtcNow();
    private DateOnly Today => TbilisiTime.DayOf(Now);

    private async Task<MarketHealthDto> UsaAsync() => Assert.Single((await factory.GetAsync<DataHealthDto>("/data/health")).Markets, m => m.Code == MarketCodes.Usa);

    private async Task<AbroadSourceHealthDto> RowAsync(string code) => Assert.Single((await UsaAsync()).Sources, s => s.Code == code);

    /// <summary>An offer as the reader keeps it. Not shown: read longer ago than its source allows, held until its deletion.</summary>
    private async Task<AbroadOffer> OfferAsync(string source, string id, bool shown = true, string title = "LEGO 43240 Maleficent's Dragon", string? usKey = null)
    {
        var info = AbroadCatalog.Find(source)!;
        var read = shown ? Now.AddHours(-1) : Now.AddHours(-info.ShownHours - 1);
        var offer = new AbroadOffer
        {
            SourceCode = source, ExternalId = id, Market = MarketCodes.Usa, Title = title, Price = 47.99m, Currency = "USD", Shipping = 0, Url = $"https://example.com/{source}/{id}",
            KindCode = "construction-sets", UsKey = usKey ?? $"{source}:{id}", WeightKg = 1, ReadAt = read, ShowUntil = read.AddHours(info.ShownHours), DeleteAt = read.AddHours(info.KeptHours),
        };
        await factory.SaveAsync(offer);
        return offer;
    }

    // ---- the rules, without the database ----

    private static Source Bare(string code, Action<Source>? change = null)
    {
        var source = new Source { Code = code, Name = code, BaseUrl = "https://api.example.com", Market = MarketCodes.Usa, Enabled = false };
        change?.Invoke(source);
        return source;
    }

    private static readonly AppSettings UsaOn = new() { Markets = [MarketCodes.Georgia, MarketCodes.Usa] };
    private static readonly AppSettings EbayApproved = UsaOn with { Approvals = new Dictionary<string, SourceApproval> { [Ebay] = new(ApprovalState.Approved, new DateOnly(2026, 12, 1)) } };

    [Fact]
    public void Each_source_has_one_action_in_the_order_that_it_needs_them()
    {
        // Approval, rules, key, switch (section 4.1); the market before all.
        Assert.Equal(AbroadAction.MarketOff, AbroadHealthRules.Action(Bare(BestBuy), new AppSettings { Markets = [MarketCodes.Georgia] }, keySet: true));
        Assert.Equal(AbroadAction.ReadRules, AbroadHealthRules.Action(Bare(BestBuy), UsaOn, keySet: false));
        Assert.Equal(AbroadAction.ReadRules, AbroadHealthRules.Action(Bare(BestBuy, s => s.RulesAnswer = RulesAnswer.NotSure), UsaOn, keySet: false));
        Assert.Equal(AbroadAction.RulesForbid, AbroadHealthRules.Action(Bare(BestBuy, s => s.RulesAnswer = RulesAnswer.Forbidden), UsaOn, keySet: true));
        Assert.Equal(AbroadAction.Approval, AbroadHealthRules.Action(Bare(Ebay, s => s.RulesAnswer = RulesAnswer.Read), UsaOn, keySet: false));
        Assert.Equal(AbroadAction.Robots, AbroadHealthRules.Action(Bare(BestBuy, s => (s.RulesAnswer, s.Trouble) = (RulesAnswer.Read, SiteTrouble.NoRobots)), UsaOn, keySet: true));
        Assert.Equal(AbroadAction.AddKey, AbroadHealthRules.Action(Bare(BestBuy, s => s.RulesAnswer = RulesAnswer.Read), UsaOn, keySet: false));
        Assert.Equal(AbroadAction.AddKey, AbroadHealthRules.Action(Bare(Ebay, s => s.RulesAnswer = RulesAnswer.Read), EbayApproved, keySet: false));
        Assert.Equal(AbroadAction.SwitchOn, AbroadHealthRules.Action(Bare(BestBuy, s => s.RulesAnswer = RulesAnswer.Read), UsaOn, keySet: true));
        Assert.Equal(AbroadAction.Nothing, AbroadHealthRules.Action(Bare(BestBuy, s => (s.RulesAnswer, s.Enabled) = (RulesAnswer.Read, true)), UsaOn, keySet: true));
        // Stopped: a refused key wants a new key, any other stop wants Continue reading.
        var refused = Bare(BestBuy, s => (s.RulesAnswer, s.Enabled, s.BlockedAt, s.Trouble, s.KeyError) = (RulesAnswer.Read, true, DateTimeOffset.UnixEpoch, SiteTrouble.KeyRefused, "HTTP 403"));
        Assert.Equal(AbroadAction.AddKey, AbroadHealthRules.Action(refused, UsaOn, keySet: true));
        var limited = Bare(BestBuy, s => (s.RulesAnswer, s.Enabled, s.BlockedAt, s.BlockedKind) = (RulesAnswer.Read, true, DateTimeOffset.UnixEpoch, StopKind.RateLimited));
        Assert.Equal(AbroadAction.Resume, AbroadHealthRules.Action(limited, UsaOn, keySet: true));
    }

    [Fact]
    public void After_Continue_reading_a_refused_key_is_read_again_with_the_saved_key()
    {
        // POST /sources/{code}/resume clears the stop and the trouble KeyRefused but keeps the API's word until an OK answer: the lane reads it.
        var resumed = Bare(BestBuy, s => (s.RulesAnswer, s.Enabled, s.KeyError) = (RulesAnswer.Read, true, "HTTP 403"));
        Assert.Equal(AbroadAction.Nothing, AbroadHealthRules.Action(resumed, UsaOn, keySet: true));
    }

    [Fact]
    public void After_No_about_its_robots_txt_it_is_not_asked_again_until_it_is_switched_on()
    {
        // The answer No leaves the trouble and switches it off (POST /sources/{code}/no-robots); switching it on asks again.
        var said = Bare(BestBuy, s => (s.RulesAnswer, s.Trouble, s.NoRobotsAnswer) = (RulesAnswer.Read, SiteTrouble.NoRobots, NoRobotsAnswer.No));
        Assert.Equal(AbroadAction.SwitchOn, AbroadHealthRules.Action(said, UsaOn, keySet: true));
        Assert.Equal(AbroadAction.AddKey, AbroadHealthRules.Action(said, UsaOn, keySet: false));
    }

    [Fact]
    public void A_source_that_used_all_calls_of_today_waits_for_00_00()
    {
        var on = Bare(BestBuy, s => (s.RulesAnswer, s.Enabled, s.DailyPageLimit) = (RulesAnswer.Read, true, 300));
        Assert.Equal(AbroadAction.Nothing, AbroadHealthRules.Action(on, UsaOn, keySet: true, callsToday: 299));
        Assert.Equal(AbroadAction.CallsUsed, AbroadHealthRules.Action(on, UsaOn, keySet: true, callsToday: 300));
    }

    [Fact]
    public void A_search_is_due_after_its_hours_and_overdue_after_twice_them()
    {
        var now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        var info = AbroadCatalog.Find(BestBuy)!; // every 24 hours
        AbroadSearch Line(int id, double? readHoursAgo, bool paused = false, string? source = null, string market = MarketCodes.Usa) => new()
        {
            Id = id, Market = market, SourceCode = source, Words = "lego", MadeBy = SearchMadeBy.Words, Paused = paused, CreatedAt = now.AddHours(-100),
            ReadAt = readHoursAgo is { } h ? new() { [BestBuy] = now.AddHours(-h) } : [],
        };
        var lines = new[]
        {
            Line(1, 2), Line(2, 24), Line(3, 47.9), Line(4, 48), Line(5, null), Line(6, 30, paused: true), Line(7, 30, source: Ebay), Line(8, 30, source: BestBuy),
        };
        // Due: 2, 3, 4, 5 (never read, made 100 hours ago) and 8. Overdue: 4 and 5. Paused and eBay's own line are not Best Buy's.
        Assert.Equal((5, 2), AbroadHealthRules.Due(lines, Bare(BestBuy), info, now));
        // A line never read is due at once, and overdue one round after it was made.
        var fresh = new AbroadSearch { Id = 9, Market = MarketCodes.Usa, Words = "lego", MadeBy = SearchMadeBy.Words, CreatedAt = now.AddHours(-3) };
        Assert.Equal((1, 0), AbroadHealthRules.Due([fresh], Bare(BestBuy), info, now));
    }

    [Fact]
    public void Ages_in_days_and_a_tariff_older_than_90_days()
    {
        var today = new DateOnly(2026, 12, 8);
        Assert.Equal((0, 3), (AbroadHealthRules.DaysOld(today, today), AbroadHealthRules.DaysOld(today.AddDays(-3), today)));
        Assert.Equal(0, AbroadHealthRules.DaysOld(today.AddDays(1), today)); // never below 0
        Assert.False(AbroadHealthRules.TariffOld(today.AddDays(-90), today));
        Assert.True(AbroadHealthRules.TariffOld(today.AddDays(-91), today));
        Assert.False(AbroadHealthRules.TariffOld(null, today)); // the forwarder "other": the owner's own price, no day
    }

    // ---- section 9 tests ----

    [Fact]
    public async Task Three_offers_that_may_be_shown_and_two_that_may_not_are_five_held_and_three_shown()
    {
        await ReadyAsync(factory, BestBuy, Key);
        foreach (var id in new[] { "1", "2", "3" })
            await OfferAsync(BestBuy, id);
        await OfferAsync(BestBuy, "4", shown: false);
        await OfferAsync(BestBuy, "5", shown: false);

        var row = await RowAsync(BestBuy);
        Assert.Equal((5, 3, 0, (int?)null), (row.Held, row.Shown, row.DeletedToday, row.Paired)); // Best Buy's copy is for display only: never paired
        var usa = await UsaAsync();
        Assert.Equal((true, 5, 3), (usa.On, usa.Held, usa.Shown));
        Assert.Equal((AbroadAction.Nothing, true), (row.Action, row.Reads));
    }

    [Fact]
    public async Task A_source_without_a_key_says_add_your_key_and_is_not_read()
    {
        await AnswerRulesAsync(factory, BestBuy, ebay: null);
        var row = await RowAsync(BestBuy);
        Assert.Equal((AbroadAction.AddKey, false, false, RulesAnswer.Read, (DateOnly?)new DateOnly(2026, 12, 1)), (row.Action, row.Reads, row.Key.Set, row.Rules, row.RulesOn));
        Assert.Equal(AbroadAction.ReadRules, (await RowAsync(Ebay)).Action);
        Assert.Equal(0, (await UsaAsync()).Sources.Count(s => s.Reads));
    }

    [Fact]
    public async Task A_rate_valid_from_three_days_ago_is_three_days_old()
    {
        await using (var db = factory.Db())
        {
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
            db.Add(new ExchangeRate { Currency = "USD", ValidFrom = Today.AddDays(-3), GelPerUnit = 2.6m });
            await db.SaveChangesAsync();
        }
        var usa = await UsaAsync();
        Assert.Equal((Today.AddDays(-3), (int?)3), (usa.RateDay, usa.RateDaysOld));
        Assert.Equal((int?)3, (await factory.GetAsync<StatusDto>("/status")).UsdRateDaysOld);

        await using (var db = factory.Db())
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        usa = await UsaAsync();
        Assert.Equal((null, null), (usa.RateDay, usa.RateDaysOld));
        Assert.Null((await factory.GetAsync<StatusDto>("/status")).UsdRateDaysOld);
    }

    [Fact]
    public async Task Calls_of_today_count_searches_and_key_tests_but_not_tokens_or_robots_txt()
    {
        await factory.SaveAsync(
            new SourceUsage { SourceCode = BestBuy, Day = Today, Kind = RunKind.Api, Pages = 41 },
            new SourceUsage { SourceCode = BestBuy, Day = Today, Kind = RunKind.Robots, Pages = 1 },
            new SourceUsage { SourceCode = BestBuy, Day = Today.AddDays(-1), Kind = RunKind.Api, Pages = 290 },
            new SourceUsage { SourceCode = Ebay, Day = Today, Kind = RunKind.Api, Pages = 23 },
            new SourceUsage { SourceCode = Ebay, Day = Today, Kind = RunKind.ApiToken, Pages = 4 });
        var (bestBuy, ebay) = (await RowAsync(BestBuy), await RowAsync(Ebay));
        Assert.Equal((41, 300, 50_000), (bestBuy.CallsToday, bestBuy.Limit, bestBuy.QuotaPerDay));
        Assert.Equal((23, 400, 5_000), (ebay.CallsToday, ebay.Limit, ebay.QuotaPerDay));
    }

    [Fact]
    public async Task A_ready_source_with_all_calls_of_today_used_is_not_read_until_00_00()
    {
        await ReadyAsync(factory, BestBuy, Key);
        await factory.SaveAsync(new SourceUsage { SourceCode = BestBuy, Day = Today, Kind = RunKind.Api, Pages = 300 });
        Assert.Equal((AbroadAction.CallsUsed, false, 300), (await RowAsync(BestBuy)) is var b ? (b.Action, b.Reads, b.CallsToday) : default);
    }

    [Fact]
    public async Task Offers_deleted_by_their_licence_are_counted_for_the_day_of_their_source()
    {
        // Read 30 hours ago: eBay's are past their 24 hours, Best Buy's are held for 48.
        foreach (var (source, id) in new[] { (Ebay, "e1"), (Ebay, "e2"), (BestBuy, "b1") })
        {
            var read = Now.AddHours(-30);
            var info = AbroadCatalog.Find(source)!;
            await factory.SaveAsync(new AbroadOffer
            {
                SourceCode = source, ExternalId = id, Market = MarketCodes.Usa, Title = "LEGO", Price = 10, Currency = "USD", Url = "https://example.com/" + id, UsKey = $"{source}:{id}",
                ReadAt = read, ShowUntil = read.AddHours(info.ShownHours), DeleteAt = read.AddHours(info.KeptHours),
            });
        }
        await CleanAsync();
        await CleanAsync(); // nothing more to delete: nothing more counted
        Assert.Equal((2, 0, 0), (await RowAsync(Ebay)) is var e ? (e.DeletedToday, e.Held, e.Shown) : default);
        Assert.Equal((0, 1), (await RowAsync(BestBuy)) is var b ? (b.DeletedToday, b.Held) : default);
        Assert.Equal(2, (await UsaAsync()).DeletedToday);

        // The next day starts again from 0; Best Buy's goes then, on its own day.
        factory.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, (await RowAsync(Ebay)).DeletedToday);
        await CleanAsync();
        Assert.Equal((0, 1, 0), ((await RowAsync(Ebay)).DeletedToday, (await RowAsync(BestBuy)).DeletedToday, (await RowAsync(BestBuy)).Held));
    }

    private async Task CleanAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAbroadReader>().CleanAsync(default);
    }

    [Fact]
    public async Task Only_eBay_offers_that_may_be_shown_and_that_the_owner_said_are_the_same_count_as_paired()
    {
        long lego;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GeDeals.Core.Data.AppDbContext>();
            var draft = new ShopDraft("lego-43240", "LEGO Disney Maleficent's Dragon Form 43240", 299)
                { ShopCode = "brickline.ge", Barcode = LegoBarcode, Brand = "LEGO", MakerCode = "43240", KindCode = "construction-sets", Stock = ShopStock.InStock, Url = "https://brickline.ge/1" };
            var stored = await new ShopIngestor(db).ApplyAsync("brickline.ge", null, [draft], Now, default);
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
            lego = stored.ProductIds.Single();
        }
        await OfferAsync(Ebay, "e1", title: "LEGO 43240 Maleficent's Dragon Form NEW SEALED");
        await OfferAsync(Ebay, "e2", shown: false, title: "LEGO 43240 Maleficent's Dragon Form sealed");
        await OfferAsync(Ebay, "e3", title: "LEGO 43240 Maleficent's Dragon Form boxed");
        await OfferAsync(BestBuy, "b1", usKey: "gtin:" + LegoBarcode);
        await factory.SaveAsync(
            new MarketPair { ProductId = lego, UsKey = "ebay-us:e1", Answer = PairAnswer.Same, SaidAt = Now, Reason = nameof(PairReason.LegoSet) },
            new MarketPair { ProductId = lego, UsKey = "ebay-us:e2", Answer = PairAnswer.Same, SaidAt = Now, Reason = nameof(PairReason.LegoSet) },
            new MarketPair { ProductId = lego, UsKey = "ebay-us:e3", Answer = PairAnswer.NotSame, SaidAt = Now, Reason = nameof(PairReason.LegoSet) });

        var (ebay, bestBuy) = (await RowAsync(Ebay), await RowAsync(BestBuy));
        Assert.Equal(((int?)1, (int?)null), (ebay.Paired, bestBuy.Paired)); // e2 may not be shown, e3 is not the same; Best Buy is for display only
        Assert.Equal(1, (await UsaAsync()).Paired);
    }

    [Fact]
    public async Task With_the_USA_off_its_line_says_so_and_each_source_asks_to_switch_it_on()
    {
        await ResetAsync(factory, MarketCodes.Georgia);
        await ReadyAsync(factory, BestBuy, Key);
        await OfferAsync(BestBuy, "1");
        var usa = await UsaAsync();
        Assert.False(usa.On);
        Assert.Equal((AbroadAction.MarketOff, false, 1, 0), (await RowAsync(BestBuy)) is var b ? (b.Action, b.Reads, b.Held, b.Shown) : default);
        // Georgia is not a market abroad: its line is the one of 0.10.
        Assert.DoesNotContain((await factory.GetAsync<DataHealthDto>("/data/health")).Markets, m => m.Code == MarketCodes.Georgia);
    }

    [Fact]
    public async Task A_search_read_with_the_saved_answer_shows_its_call_its_offers_and_its_success_and_never_the_key()
    {
        await ReadyAsync(factory, BestBuy, Key);
        await SearchAsync(factory);
        await SearchAsync(factory, "lego castle");
        Assert.Equal((2, 0), (await RowAsync(BestBuy)) is var before ? (before.Due, before.Overdue) : default);

        Assert.True(await NextAsync(factory));
        var row = await RowAsync(BestBuy);
        Assert.Equal((1, 2, 2), (row.CallsToday, row.Held, row.Shown)); // the saved answer has 2 offers and a game that is never kept
        Assert.Equal((1, AbroadAction.Nothing, true), (row.Due, row.Action, row.Reads));
        Assert.NotNull(row.LastSuccessAt);
        Assert.Null(row.LastFailureAt);
        Assert.Equal("Best Buy", Assert.Single((await UsaAsync()).Sources, s => s.Reads).Name);

        // A 403 after a call that worked today stops it (Best Buy gives one answer for a wrong key and for used calls): Continue reading, and nothing shows the key.
        factory.Sites.Answer = Answer(HttpStatusCode.Forbidden);
        Assert.True(await NextAsync(factory));
        row = await RowAsync(BestBuy);
        Assert.Equal((AbroadAction.Resume, false, (DateOnly?)null), (row.Action, row.Reads, row.KeyRefusedOn));
        Assert.NotNull(row.LastFailureAt);
        Assert.False(string.IsNullOrEmpty(row.LastError));
        var text = await (await factory.SendAsync(HttpMethod.Get, "/data/health")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(Key, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_403_on_the_first_call_of_the_day_is_a_refused_key_and_asks_for_a_new_one()
    {
        await ReadyAsync(factory, BestBuy, Key);
        await SearchAsync(factory);
        factory.Sites.Answer = Answer(HttpStatusCode.Forbidden);
        Assert.True(await NextAsync(factory));
        var row = await RowAsync(BestBuy);
        Assert.Equal((AbroadAction.AddKey, false, "HTTP 403", (DateOnly?)Today), (row.Action, row.Reads, row.Key.LastError, row.KeyRefusedOn));
        Assert.Equal((0, 0), (row.Held, row.Shown));
        Assert.DoesNotContain(Key, await (await factory.SendAsync(HttpMethod.Get, "/data/health")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_day_row_of_a_US_source_holds_its_offers_and_the_ones_that_may_be_shown()
    {
        await OfferAsync(BestBuy, "1");
        await OfferAsync(BestBuy, "2");
        await OfferAsync(BestBuy, "3", shown: false);
        await factory.SaveAsync(
            new SourceUsage { SourceCode = BestBuy, Day = Today.AddDays(-1), Kind = RunKind.Api, Pages = 12 },
            new SourceUsage { SourceCode = Ebay, Day = Today.AddDays(-1), Kind = RunKind.ApiToken, Pages = 3 });
        await using var db = factory.Db();
        Assert.True(await SourceDays.WriteAsync(db, Now, default) > 0);
        var days = await db.SourceDays.AsNoTracking().Where(d => d.Day == Today && (d.SourceCode == BestBuy || d.SourceCode == Ebay)).ToDictionaryAsync(d => d.SourceCode);
        Assert.Equal((3, 3, 2, 2, 12), (days[BestBuy].Goods, days[BestBuy].AllGoods, days[BestBuy].Seen2d, days[BestBuy].Seen7d, days[BestBuy].Pages));
        Assert.Equal((0, 0), (days[Ebay].Goods, days[Ebay].Pages)); // a token is no call
    }

    [Fact]
    public async Task The_line_names_the_forwarder_and_the_day_of_its_tariff()
    {
        var usa = await UsaAsync();
        var forwarder = ImportCatalog.Forwarder(new ImportSettings().Forwarder)!;
        Assert.Equal((forwarder.Name, forwarder.AsOf), (usa.Forwarder, usa.TariffAsOf));
        Assert.Equal(AbroadHealthRules.TariffOld(forwarder.AsOf, Today), usa.TariffOld);
    }
}
