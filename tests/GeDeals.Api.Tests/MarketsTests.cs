using System.Net;
using GeDeals.Api.Worker;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>Markets switched on and off, the lane of the sources abroad and what it asks (docs/PLAN_0.11.md, section 4.6, tests 4, 5, 8 and 9).</summary>
public class MarketsTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    public Task InitializeAsync() => ResetAsync(factory);
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<SourceDto> CardAsync(string code) => (await factory.GetAsync<List<SourceDto>>("/sources?market=US")).Single(s => s.Code == code);

    private async Task SetAsync(Func<AppSettings, AppSettings> change)
    {
        await using var db = factory.Db();
        var settings = await db.Settings.SingleAsync();
        settings.Data = change(settings.Data);
        await db.SaveChangesAsync();
    }

    // ---- 4: the lane reads only what is all set ----

    [Fact]
    public async Task The_lane_asks_only_when_market_source_rules_approval_and_key_are_all_set()
    {
        await ReadyAsync(factory, Ebay, "app-lane");
        await SearchAsync(factory);

        await SetAsync(s => s with { Markets = [MarketCodes.Georgia] });
        Assert.False(await NextAsync(factory));
        Assert.Equal(KeyWait.MarketOff, (await CardAsync(Ebay)).Abroad!.Key.Waits);
        await SetAsync(s => s with { Markets = [MarketCodes.Georgia, MarketCodes.Usa] });

        await using (var db = factory.Db())
            await db.Sources.Where(s => s.Code == Ebay).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, false));
        Assert.False(await NextAsync(factory));
        await using (var db = factory.Db())
            await db.Sources.Where(s => s.Code == Ebay).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true).SetProperty(s => s.RulesAnswer, (RulesAnswer?)null));
        Assert.False(await NextAsync(factory));
        Assert.Equal(KeyWait.Rules, (await CardAsync(Ebay)).Abroad!.Key.Waits);

        foreach (var state in new[] { ApprovalState.NotApplied, ApprovalState.Waiting })
        {
            await AnswerRulesAsync(factory, Ebay, state);
            Assert.False(await NextAsync(factory));
            var card = await CardAsync(Ebay);
            Assert.Equal((KeyWait.Approval, state), (card.Abroad!.Key.Waits, card.Abroad.Approval!.State));
        }
        await AnswerRulesAsync(factory, Ebay, ApprovalState.Approved);

        await factory.Keys().RemoveAsync(Ebay, default);
        Assert.False(await NextAsync(factory));
        Assert.False((await CardAsync(Ebay)).Abroad!.Key.Set);
        Assert.Empty(factory.Sites.Requests);

        await factory.Keys().SetAsync(Ebay, new Dictionary<string, string> { ["AppId"] = "app-lane", ["CertId"] = "cert-lane" }, default);
        Assert.True(await NextAsync(factory));
        Assert.Single(factory.Calls());
        Assert.False(await NextAsync(factory)); // read: it waits its hours
        await using (var db = factory.Db())
        {
            var run = await db.CollectionRuns.SingleAsync(r => r.SourceCode == Ebay);
            Assert.Equal((RunKind.Api, RunStatus.Ok, 2), (run.Kind, run.Status, run.ItemsSeen));
            Assert.Contains(Ebay, (await db.AbroadSearches.SingleAsync()).ReadAt.Keys);
        }
    }

    /// <summary>Without a key the card says what comes first: the rules, then eBay's approval; only then the key fields (section 4.1).</summary>
    [Fact]
    public async Task Without_a_key_the_card_says_what_comes_before_it()
    {
        Assert.Equal((false, KeyWait.Rules), ((await CardAsync(Ebay)).Abroad!.Key.Set, (await CardAsync(Ebay)).Abroad!.Key.Waits));
        Assert.Equal(KeyWait.Rules, (await CardAsync(BestBuy)).Abroad!.Key.Waits);
        foreach (var state in new[] { ApprovalState.NotApplied, ApprovalState.Waiting })
        {
            await AnswerRulesAsync(factory, Ebay, state);
            var card = await CardAsync(Ebay);
            Assert.Equal((false, KeyWait.Approval), (card.Abroad!.Key.Set, card.Abroad.Key.Waits));
        }
        await AnswerRulesAsync(factory, Ebay, ApprovalState.Approved);
        await AnswerRulesAsync(factory, BestBuy, null);
        Assert.Null((await CardAsync(Ebay)).Abroad!.Key.Waits);
        Assert.Null((await CardAsync(BestBuy)).Abroad!.Key.Waits);

        await SetAsync(s => s with { Markets = [MarketCodes.Georgia] });
        Assert.Equal(KeyWait.MarketOff, (await CardAsync(BestBuy)).Abroad!.Key.Waits);
    }

    /// <summary>The lane of the app reads a line that is due, one call, and then has nothing to do until its hours have passed (docs/PLAN_0.11.md, section 6.2).</summary>
    [Fact]
    public async Task The_lane_of_the_app_reads_a_due_line_once()
    {
        await ReadyAsync(factory, Ebay, "app-kept");
        await SearchAsync(factory);
        var board = new ShopBoard();
        board.SetReady();
        using var lanes = new ShopLanes(factory.Services.GetRequiredService<IServiceScopeFactory>(), board, new JobQueue(), new AbroadIdeas(factory.Clock), factory.Clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ShopLanes>.Instance);
        Assert.True(await lanes.AbroadNextAsync(default));
        Assert.False(await lanes.AbroadNextAsync(default));
        Assert.Single(factory.Calls());
        await using var db = factory.Db();
        Assert.Equal(2, await db.AbroadOffers.CountAsync());
    }

    [Fact]
    public async Task Answering_the_rules_of_a_source_abroad_leaves_it_off()
    {
        var card = await factory.SendAsync<SourceDto>(HttpMethod.Post, "/sources/bestbuy/rules", new RulesAnswerDto(RulesAnswer.Read));
        Assert.False(card.Enabled);
        Assert.Equal((SourceGroup.Abroad, MarketCodes.Usa), (card.Group, card.Market));
        Assert.Equal(["enabled"], await factory.RefusedAsync(HttpMethod.Put, "/sources/bestbuy",
            new SourceUpdateDto(true, card.MinSecondsBetweenRequests, card.DailyPageLimit, null)));
    }

    // ---- 5: Georgia off ----

    [Fact]
    public async Task With_Georgia_off_no_Georgian_site_is_read_and_on_again_it_is()
    {
        await SetAsync(s => s with { Markets = [MarketCodes.Usa] });
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var client = scope.ServiceProvider.GetRequiredService<SiteClient>();
            await using (var db = factory.Db())
                await db.Sources.Where(s => s.Code == SourceCodes.MyAuto).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true).SetProperty(s => s.BlockedAt, (DateTimeOffset?)null));
            await Assert.ThrowsAsync<SourceOffException>(() => client.SendAsync(SourceCodes.MyAuto, RunKind.Focus, () => new HttpRequestMessage(HttpMethod.Get, "https://api2.myauto.ge/x"), default));
            Assert.DoesNotContain(SourceCodes.MyAuto, (await scope.ServiceProvider.GetRequiredService<GeDeals.Collectors.PageReader>().UsableSourcesAsync(default)).Keys);
            Assert.Null(await scope.ServiceProvider.GetRequiredService<IShopLookService>().NextAsync(default));
            Assert.Null(await scope.ServiceProvider.GetRequiredService<IShopReader>().NextAsync([], default));
        }
        // The rate and the official facts are no market: they are still read (section 4.2).
        string[] official = [SourceCodes.Nbg, SourceCodes.Nhtsa, SourceCodes.Geostat];
        await using (var db = factory.Db())
            await db.Sources.Where(s => official.Contains(s.Code)).ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, true).SetProperty(s => s.BlockedAt, (DateTimeOffset?)null));
        await using (var db = factory.Db())
        {
            var plan = await ReadingPlan.LoadAsync(db, factory.Clock.GetUtcNow(), default);
            Assert.False(plan.GeorgiaOn);
            Assert.False(plan.Usable(SourceCodes.MyAuto));
            Assert.All(official, code => Assert.True(plan.Usable(code), code));
        }
        Assert.Empty(factory.Sites.Requests);
        factory.Sites.Answer = url => url.EndsWith("/robots.txt", StringComparison.Ordinal) ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new Uri(url).Host == "nbg.gov.ge" ? FakeSites.Ok(FakeSites.Fixture("nbg.json")) : throw new InvalidOperationException("Unexpected request to " + url);
        await using (var db = factory.Db())
        {
            var rates = await db.ExchangeRates.AsNoTracking().Select(r => new { r.Currency, r.ValidFrom }).ToListAsync();
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<IRateService>().RefreshAsync(default);
            Assert.Single(factory.Sites.Requests, u => new Uri(u).Host == "nbg.gov.ge" && !u.EndsWith("/robots.txt", StringComparison.Ordinal));
            Assert.Equal(RunStatus.Ok, (await db.CollectionRuns.AsNoTracking().SingleAsync(r => r.SourceCode == SourceCodes.Nbg)).Status);
            db.RemoveRange((await db.ExchangeRates.ToListAsync()).Where(r => !rates.Contains(new { r.Currency, r.ValidFrom }))); // the other tests keep their rates
            await db.SaveChangesAsync();
        }
        factory.Sites.Requests.Clear();
        var markets = await factory.GetAsync<List<MarketDto>>("/markets");
        Assert.Equal([(MarketCodes.Georgia, false, true), (MarketCodes.Usa, true, false)], markets.Select(m => (m.Code, m.On, m.Home)));

        await SetAsync(s => s with { Markets = [MarketCodes.Georgia, MarketCodes.Usa] });
        await using (var db = factory.Db())
        {
            var plan = await ReadingPlan.LoadAsync(db, factory.Clock.GetUtcNow(), default);
            Assert.True(plan.GeorgiaOn);
            Assert.True(plan.Usable(SourceCodes.MyAuto));
        }
    }

    [Fact]
    public async Task Markets_and_approvals_are_chosen_from_lists()
    {
        var settings = await factory.GetAsync<AppSettings>("/settings");
        Assert.Equal(["markets"], await factory.RefusedAsync(HttpMethod.Put, "/settings", settings with { Markets = ["GE", "XX"] }));
        Assert.Equal(["abroadIdeaProducts"], await factory.RefusedAsync(HttpMethod.Put, "/settings", settings with { AbroadIdeaProducts = 30 }));
        Assert.Equal(["approvals"], await factory.RefusedAsync(HttpMethod.Put, "/settings",
            settings with { Approvals = new Dictionary<string, SourceApproval> { [BestBuy] = new(ApprovalState.Approved, new(2026, 12, 1)) } }));
        Assert.Equal(["approvals"], await factory.RefusedAsync(HttpMethod.Put, "/settings",
            settings with { Approvals = new Dictionary<string, SourceApproval> { [Ebay] = new(ApprovalState.Approved, new(2027, 1, 1)) } }));

        // eBay approved, and later "waiting" again: it is switched off.
        await ReadyAsync(factory, Ebay, "app-settings");
        var waiting = settings with { Approvals = new Dictionary<string, SourceApproval> { [Ebay] = new(ApprovalState.Waiting) } };
        await factory.SendAsync<AppSettings>(HttpMethod.Put, "/settings", waiting);
        Assert.False((await SourceAsync(factory, Ebay)).Enabled);
        Assert.Equal([MarketCodes.Georgia, MarketCodes.Usa], (await factory.GetAsync<AppSettings>("/settings")).Markets);
    }

    // ---- 8: the calls of a day ----

    [Fact]
    public async Task When_the_calls_of_the_day_are_used_a_search_waits_for_tomorrow()
    {
        await ReadyAsync(factory, Ebay, "app-limit");
        var search = await SearchAsync(factory);
        var source = await SourceAsync(factory, Ebay);
        var today = TbilisiTime.Today(factory.Clock);
        await factory.SaveAsync(new SourceUsage { SourceCode = Ebay, Day = today, Kind = RunKind.Api, Pages = source.DailyPageLimit });
        Assert.Equal(400, source.DailyPageLimit);

        Assert.False(await NextAsync(factory));
        Assert.Empty(factory.Sites.Requests);
        var response = await factory.SendAsync(HttpMethod.Post, $"/abroad/searches/{search.Id}/now");
        Assert.Equal("noCalls", await ConflictAsync(response));
        Assert.Contains(today.AddDays(1).ToString("yyyy-MM-dd"), await response.Content.ReadAsStringAsync());
    }

    // ---- 9: what is asked ----

    private async Task<long> ProductAsync(string? barcode = null, string? modelKey = null, string? brand = null)
    {
        var product = new ShopProduct { KindCode = "toys", Barcode = barcode, ModelKey = modelKey, Brand = brand, CreatedAt = factory.Clock.GetUtcNow() };
        await factory.SaveAsync(product);
        return product.Id;
    }

    private async Task<List<string>> AskBothAsync(long product)
    {
        await ReadyAsync(factory, Ebay, "app-ask");
        await ReadyAsync(factory, BestBuy, "key-ask");
        var added = await factory.SendAsync<AbroadSearchDto>(HttpMethod.Post, "/abroad/searches", new AbroadSearchInputDto(product, null, null, null, null, null, null), HttpStatusCode.Created);
        Assert.Equal((SearchMadeBy.Product, 2), (added.MadeBy, added.Reads.Count));
        Assert.True(await NextAsync(factory));
        Assert.True(await NextAsync(factory));
        Assert.False(await NextAsync(factory));
        return [.. factory.Calls().Select(Uri.UnescapeDataString)];
    }

    [Fact]
    public async Task A_barcode_is_asked_as_a_GTIN_of_eBay_and_a_UPC_of_Best_Buy()
    {
        var calls = await AskBothAsync(await ProductAsync(barcode: "0194253401234"));
        Assert.Single(calls, c => c.Contains("api.ebay.com/buy/browse/v1/item_summary/search?gtin=0194253401234&"));
        Assert.Single(calls, c => c.Contains("api.bestbuy.com/v1/products(upc=194253401234)?"));
    }

    [Fact]
    public async Task A_maker_code_is_asked_as_words_of_eBay_and_a_model_number_of_Best_Buy()
    {
        var calls = await AskBothAsync(await ProductAsync(modelKey: "lego:43240", brand: "LEGO"));
        Assert.Single(calls, c => c.Contains("item_summary/search?q=LEGO 43240&"));
        Assert.Single(calls, c => c.Contains("/v1/products(modelNumber=43240&manufacturer=LEGO)?"));
        var searches = await factory.GetAsync<AbroadSearchesDto>("/abroad/searches?market=US");
        Assert.Equal([BestBuy, Ebay], searches.Readable);
        var reads = Assert.Single(searches.Searches).Reads;
        Assert.All(reads, r => Assert.NotNull(r.ReadAt));
        Assert.Equal(["LEGO 43240", "model 43240 by LEGO"], reads.OrderBy(r => r.Source == BestBuy).Select(r => r.Asks));
    }

    [Fact]
    public async Task A_search_is_one_of_three_ways_and_a_line_of_the_ideas_is_paused_not_removed()
    {
        Assert.Equal(["productId"], await factory.RefusedAsync(HttpMethod.Post, "/abroad/searches", new AbroadSearchInputDto(null, "headphones", null, "sony", null, null, null)));
        Assert.Equal(["kind"], await factory.RefusedAsync(HttpMethod.Post, "/abroad/searches", new AbroadSearchInputDto(null, "no-such-kind", null, null, null, null, null)));
        var line = await factory.SendAsync<AbroadSearchDto>(HttpMethod.Post, "/abroad/searches",
            new AbroadSearchInputDto(null, null, null, "lego dragon", [AbroadCondition.New, AbroadCondition.Opened], 80, null), HttpStatusCode.Created);
        Assert.Equal((SearchMadeBy.Words, "lego dragon", 80m), (line.MadeBy, line.Title, line.MaxUsd));
        Assert.Equal("exists", await ConflictAsync(await factory.SendAsync(HttpMethod.Post, "/abroad/searches", new AbroadSearchInputDto(null, null, null, "LEGO dragon", null, null, null))));

        var idea = new AbroadSearch { Market = MarketCodes.Usa, ProductId = await ProductAsync(barcode: "0194253409998"), MadeBy = SearchMadeBy.Ideas, CreatedAt = factory.Clock.GetUtcNow() };
        await factory.SaveAsync(idea);
        Assert.Equal("fromIdeas", await ConflictAsync(await factory.SendAsync(HttpMethod.Delete, $"/abroad/searches/{idea.Id}")));
        Assert.True((await factory.SendAsync<AbroadSearchDto>(HttpMethod.Put, $"/abroad/searches/{idea.Id}", new AbroadSearchUpdateDto(true))).Paused);
        Assert.Equal(HttpStatusCode.NoContent, (await factory.SendAsync(HttpMethod.Delete, $"/abroad/searches/{line.Id}")).StatusCode);
        Assert.Empty(factory.Sites.Requests);
    }

    /// <summary>Georgian ideas that the fake gives in pages of its own order; it counts how often it was asked.</summary>
    private sealed class PagedIdeas(IReadOnlyList<(long Product, decimal Price)> lines) : IResellService
    {
        public List<ResellQuery> Asked { get; } = [];

        private static ResellIdeaDto Idea(long product, decimal price) => new(
            new ShopLineDto(product, "x", "x", false, "toys", "Toys", null, null, null, null, null, 1, default,
                new ShopPriceDto(product, "s", "S", false, price, default, null, null, false, null, null, null, null, default, null, true, default, default, default, [], null, [], null, default, null, null, []),
                1, null, default, [], false, null, null, null, null),
            0, 0, 0, 0, [], [], "general", false);

        public Task<ResellIdeasDto> GetIdeasAsync(ResellQuery query, CancellationToken ct)
        {
            Asked.Add(query);
            var page = lines.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(l => Idea(l.Product, l.Price)).ToList();
            return Task.FromResult(new ResellIdeasDto(page, lines.Count, query.Page, query.PageSize, [], null, null, 0, 0, null, false));
        }

        public Task<SeasonsDto> GetSeasonsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<ResaleSumDto> CalculateAsync(ResaleSumInputDto input, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<long, ShopNowDto>> ShopsNowAsync(IReadOnlyCollection<long> productIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<SecondHandDto?> SecondHandAsync(long productId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<long, SecondHandDto>> SecondHandsAsync(IReadOnlyCollection<long> productIds, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>The ideas are worked out once, not page by page, and "the dearest first" is of all ideas, not of the pages that were read.</summary>
    [Fact]
    public async Task The_products_of_the_ideas_are_the_dearest_of_all_ideas_from_one_answer()
    {
        List<(long Product, decimal Price)> lines = [];
        for (var i = 0; i < 25; i++)
            lines.Add((await ProductAsync(), 100 + i)); // the dearest are on the second page of 20
        var ideas = new PagedIdeas(lines);
        await using var db = factory.Db();
        var chosen = await new AbroadIdeas(factory.Clock).SyncAsync(db, ideas, 3, default);
        Assert.Single(ideas.Asked);
        Assert.Equal(lines.OrderByDescending(l => l.Price).Take(3).Select(l => l.Product), chosen);
    }
}
