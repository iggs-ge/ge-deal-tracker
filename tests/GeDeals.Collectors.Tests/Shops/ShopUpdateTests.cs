using System.Net;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>"Update now" with the real services, a real database and a made-up network (docs/PLAN_0.10.md, section 7.6).</summary>
public class ShopUpdateTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    /// <summary>A page is "number price, number price|next|of 10". With product pages, an item has its own page at /p/number.</summary>
    private sealed class Made(string code, bool productPages, params ShopList[] lists) : IShopConnector
    {
        public string SourceCode => code;
        public IReadOnlyList<ShopList> Lists => lists;
        public ShopRow? Row { get; init; }
        public ShopList? ListOf(string url) => productPages && url.Contains("/p/") ? new("p/" + url.Split("/p/")[1], null, 50, OfProduct: true) : null;
        public string PathOf(ShopList list, int page) => list.OfProduct ? "/" + list.Key : $"/{list.Key}?page={page}";

        public ShopPage Read(ShopList list, int page, string body)
        {
            var parts = body.Split('|');
            var cards = parts[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(c => c.Split(' ')).ToList();
            return new([.. cards.Select(c => Draft(code, c[0], decimal.Parse(c[1])))], parts.Contains("next"),
                Array.Find(parts, p => p.StartsWith("of ")) is { } all ? int.Parse(all[3..]) : null);
        }
    }

    private static ShopDraft Draft(string code, string id, decimal price) =>
        new(id, $"თოჯინა {id}", price) { ShopCode = code, ShopName = code, Url = $"https://shop.ge/p/{id}", Stock = ShopStock.InStock };

    private const string A = SourceCodes.Domino, B = SourceCodes.Gorgia, C = SourceCodes.Dressup;
    private static readonly DateOnly Today = TbilisiTime.DayOf(SiteHarness.Start);

    private static Made Site(string code, bool productPages = false, int pages = 10) => new(code, productPages, new ShopList("a", null, 1, pages));

    private static async Task<SiteHarness> HarnessAsync(TestDatabase database, params Made[] sites)
    {
        var h = await SiteHarness.CreateAsync(database, withRates: false, sites);
        await h.OnlyAsync([.. sites.Select(s => s.SourceCode)]);
        foreach (var site in sites)
            await h.LimitAsync(site.SourceCode, 40);
        return h;
    }

    private static HttpResponseMessage Html(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    private static HttpResponseMessage Status(int status) => new((HttpStatusCode)status) { Content = new StringContent("") };
    private static bool IsRobots(SentRequest r) => r.Url.EndsWith("/robots.txt");

    /// <summary>No rules, and these pages by the path, on any site. Other pages are empty.</summary>
    private static Func<SentRequest, HttpResponseMessage> Pages(Dictionary<string, string> pages) =>
        r => IsRobots(r) ? Status(404) : Html(pages.GetValueOrDefault(new Uri(r.Url).PathAndQuery, ""));

    private static async Task<string> HostAsync(SiteHarness h, string code)
    {
        await using var db = h.Db();
        return new Uri(await db.Sources.Where(s => s.Code == code).Select(s => s.BaseUrl).SingleAsync()).Host;
    }

    /// <summary>Pages asked of one site, without robots.txt.</summary>
    private static async Task<List<string>> PathsAsync(SiteHarness h, string code)
    {
        var host = await HostAsync(h, code);
        return [.. h.Sent.Where(r => !IsRobots(r) && new Uri(r.Url).Host == host).Select(r => new Uri(r.Url).PathAndQuery)];
    }

    /// <summary>Stores goods as a page of a list does, outside of any round.</summary>
    /// <param name="page">Null: the page is not known.</param>
    private static async Task PutAsync(SiteHarness h, string code, int? page, params int[] ids)
    {
        await using var db = h.Db();
        await new ShopIngestor(db).ApplyAsync(code, "a", [.. ids.Select(id => Draft(code, $"{id}", 5))], h.Clock.GetUtcNow(), default, null, page);
    }

    private static async Task<ShopItem> ItemAsync(SiteHarness h, string code, int id)
    {
        await using var db = h.Db();
        return await db.ShopItems.AsNoTracking().Include(i => i.Prices).SingleAsync(i => i.ReadOn == code && i.ExternalId == $"{id}");
    }

    /// <summary>One product of these items, as if they were joined.</summary>
    private static async Task<long> JoinAsync(SiteHarness h, params (string Code, int Id)[] items)
    {
        await using var db = h.Db();
        var ids = new List<long>();
        foreach (var (code, id) in items)
            ids.Add((await ItemAsync(h, code, id)).Id);
        var product = (await ItemAsync(h, items[0].Code, items[0].Id)).ProductId;
        await db.ShopItems.Where(i => ids.Contains(i.Id)).ExecuteUpdateAsync(s => s.SetProperty(i => i.ProductId, product));
        return product;
    }

    private static async Task UsedAsync(SiteHarness h, string code, int pages)
    {
        await using var db = h.Db();
        var today = TbilisiTime.Today(h.Clock);
        await db.SourceUsage.Where(u => u.SourceCode == code && u.Day == today && u.Kind == RunKind.Shop).ExecuteDeleteAsync();
        db.SourceUsage.Add(new SourceUsage { SourceCode = code, Day = today, Kind = RunKind.Shop, Pages = pages });
        await db.SaveChangesAsync();
    }

    private static async Task<int> UsageAsync(SiteHarness h, string code)
    {
        await using var db = h.Db();
        var today = TbilisiTime.Today(h.Clock);
        return await db.SourceUsage.Where(u => u.SourceCode == code && u.Day == today && u.Kind == RunKind.Shop).SumAsync(u => u.Pages);
    }

    private static UpdateAsk Product(long id) => new(UpdateScope.Product, [id], null, null, null, "Doll");

    private static Task<T> UpdatesAsync<T>(SiteHarness h, Func<IShopUpdateService, Task<T>> work) => h.UseAsync(work);

    private static Task<UpdatePlanDto> EstimateAsync(SiteHarness h, UpdateAsk ask) => UpdatesAsync(h, s => s.EstimateAsync(ask, default));

    private static async Task<UpdateDto> AskAsync(SiteHarness h, UpdateAsk ask, bool tomorrow = false)
    {
        var (update, refused) = await UpdatesAsync(h, s => s.AskAsync(ask, tomorrow, default));
        Assert.Null(refused);
        return update!;
    }

    private static async Task<UpdateDto> GetAsync(SiteHarness h, int id) => (await UpdatesAsync(h, s => s.GetAsync(id, default)))!;

    /// <summary>As the lanes do it, while the update is open.</summary>
    private static async Task<UpdateDto> LanesAsync(SiteHarness h, int id)
    {
        for (var runs = 0; (await GetAsync(h, id)).State is UpdateState.Waiting or UpdateState.Reading; runs++)
        {
            Assert.True(runs < 50, "It never ends.");
            var site = await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default));
            if (site is null)
                break;
            await h.UseAsync<IShopReader, int?>(r => r.ReadAsync(site, new HashSet<long>(), default));
        }
        return await GetAsync(h, id);
    }

    /// <summary>As the worker does it, until nothing of the round is due.</summary>
    private static async Task RoundAsync(SiteHarness h)
    {
        for (var runs = 0; await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)) is { } site; runs++)
        {
            Assert.True(runs < 100, "It never ends.");
            await h.UseAsync<IShopReader, int?>(r => r.ReadAsync(site, new HashSet<long>(), default));
        }
    }

    /// <summary>A: item 7 on page 3 of its list, 34 of 40 pages used. B: item 8 with its own page, 10 used. C: item 9, stopped since 3 days.</summary>
    private static async Task<(SiteHarness H, long Product)> ThreeShopsAsync(TestDatabase database)
    {
        var h = await HarnessAsync(database, Site(A), Site(B, productPages: true), Site(C));
        await PutAsync(h, A, 3, 7);
        await PutAsync(h, B, 1, 8);
        await PutAsync(h, C, 1, 9);
        var product = await JoinAsync(h, (A, 7), (B, 8), (C, 9));
        await UsedAsync(h, A, 34);
        await UsedAsync(h, B, 10);
        await using var db = h.Db();
        DateTimeOffset? stopped = SiteHarness.Start.AddDays(-3);
        await db.Sources.Where(s => s.Code == C).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, stopped).SetProperty(x => x.BlockedKind, StopKind.Refused));
        return (h, product);
    }

    // ---- 1. the estimate ----

    [Fact]
    public async Task The_estimate_names_the_pages_of_each_shop_and_why_one_is_not_read()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        var plan = await EstimateAsync(h, Product(product));

        Assert.Equal([A, B], plan.Sites.Select(s => s.Source));
        Assert.Equal((1, 6, 2, 40), plan.Sites[0] is var a ? (a.Pages, a.Free, a.Reserved, a.Limit) : default);
        Assert.Equal((1, 30, 2), plan.Sites[1] is var b ? (b.Pages, b.Free, b.Reserved) : default);
        var stopped = Assert.Single(plan.NotNow);
        Assert.Equal((C, UpdateReason.Refused, Today.AddDays(-3)), (stopped.Source, stopped.Reason, stopped.Day));
        Assert.Equal((2, 1), (plan.Pages, plan.Goods));
        Assert.InRange(plan.Seconds, 1, 60);
        Assert.Empty(h.Sent); // an estimate asks no site
    }

    // ---- 2. and 8. reading it ----

    [Fact]
    public async Task An_update_reads_the_list_page_of_one_shop_and_the_own_page_of_the_other()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        h.Answer = Pages(new() { ["/a?page=3"] = "6 5, 7 9|next|of 5", ["/p/8"] = "8 6" });
        var asked = h.Clock.GetUtcNow();
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        Assert.Equal(UpdateState.Done, update.State);
        Assert.Equal(["/a?page=3"], await PathsAsync(h, A));
        Assert.Equal(["/p/8"], await PathsAsync(h, B));
        Assert.Equal((35, 11), (await UsageAsync(h, A), await UsageAsync(h, B)));
        var (seven, eight, nine) = (await ItemAsync(h, A, 7), await ItemAsync(h, B, 8), await ItemAsync(h, C, 9));
        Assert.All(new[] { seven, eight }, i => Assert.True(i.SeenAt > asked));
        Assert.True(nine.SeenAt <= asked); // a shop that was not read keeps its old age
        Assert.Equal([5m, 9m], seven.Prices.OrderBy(p => p.FirstSeenAt).Select(p => p.Price));
        Assert.Equal((short?)3, seven.ListPage);
        await using var db = h.Db();
        Assert.Equal(0, await db.ShopLists.CountAsync()); // the round is left alone
        Assert.All(await db.CollectionRuns.ToListAsync(), r => Assert.Equal(update.Id, r.UpdateId));
    }

    // ---- 3. not on its page any more ----

    [Fact]
    public async Task What_is_not_on_its_page_is_looked_for_on_the_next_one_once_and_is_not_marked_gone()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        h.Answer = Pages(new() { ["/a?page=3"] = "1 5, 2 5|next", ["/a?page=4"] = "3 5|next", ["/p/8"] = "8 5" });
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        Assert.Equal(["/a?page=3", "/a?page=4"], await PathsAsync(h, A));
        var a = update.Sites.Single(s => s.Source == A);
        Assert.Equal((UpdateReason.NotThere, 2), (a.Reason!.Value, a.Read));
        Assert.NotNull(a.Day);
        Assert.Null((await ItemAsync(h, A, 7)).GoneOn);
    }

    [Fact]
    public async Task What_moved_to_the_next_page_is_found_there()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        h.Answer = Pages(new() { ["/a?page=3"] = "1 5|next", ["/a?page=4"] = "7 4|next", ["/p/8"] = "8 5" });
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        Assert.Null(update.Sites.Single(s => s.Source == A).Reason);
        Assert.Equal((4m, (short?)4), await ItemAsync(h, A, 7) is var seven ? (seven.Price, seven.ListPage) : default);
    }

    // ---- 4. the reserve ----

    [Theory]
    [InlineData(19, 39, 0, 1)] // the round leaves the last 2 of 40 pages until 20:00
    [InlineData(19, 38, 0, 2)]
    [InlineData(19, 37, 1, 3)]
    [InlineData(20, 39, 1, 1)] // from 20:00 the round may take them
    [InlineData(19, 15, 0, 0, 15)] // a site with fewer than 20 pages a day keeps none
    public void The_round_leaves_pages_for_updates_until_eight_in_the_evening(int hour, int used, int round, int update, int limit = 40)
    {
        var now = TbilisiTime.StartOfDayUtc(Today).AddHours(hour).AddMinutes(hour < 20 ? 59 : 0);
        var usage = new Dictionary<RunKind, int> { [RunKind.Shop] = used };
        Assert.Equal(round, DailyPages.Free(A, limit, usage, RunKind.Shop, now));
        Assert.Equal(update, DailyPages.Free(A, limit, usage, RunKind.Shop, now, atOnce: true));
    }

    [Fact]
    public async Task The_round_stops_before_the_reserve_and_the_update_takes_it()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        await UsedAsync(h, A, 38);
        await UsedAsync(h, B, 40);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default))); // the round of A would take page 39
        h.Answer = Pages(new() { ["/a?page=3"] = "7 5" });
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);
        Assert.Equal(["/a?page=3"], await PathsAsync(h, A));
        Assert.Equal(39, await UsageAsync(h, A));
        Assert.Equal(UpdateReason.NoPages, Assert.Single(update.NotNow, n => n.Source == B).Reason);
    }

    // ---- 5. nothing free today ----

    [Fact]
    public async Task With_no_page_left_it_waits_for_midnight_and_is_read_before_the_round()
    {
        await using var h = await HarnessAsync(database, Site(A));
        await PutAsync(h, A, 3, 7);
        var product = (await ItemAsync(h, A, 7)).ProductId;
        await UsedAsync(h, A, 40);

        var plan = await EstimateAsync(h, Product(product));
        Assert.Empty(plan.Sites);
        Assert.Equal((UpdateReason.NoPages, Today.AddDays(1)), Assert.Single(plan.NotNow) is var n ? (n.Reason, n.Day) : default);
        Assert.Equal(UpdateRefusal.Nothing, (await UpdatesAsync(h, s => s.AskAsync(Product(product), false, default))).Refused!.Problem);

        var waiting = await AskAsync(h, Product(product), tomorrow: true);
        Assert.Equal((UpdateState.Waiting, TbilisiTime.StartOfDayUtc(Today.AddDays(1))), (waiting.State, waiting.NotBefore!.Value));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));

        h.Clock.Advance(TbilisiTime.StartOfDayUtc(Today.AddDays(1)) - h.Clock.GetUtcNow());
        h.Answer = Pages(new() { ["/a?page=3"] = "7 5|next|of 3", ["/a?page=1"] = "1 5|next|of 3" });
        Assert.Equal(A, await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
        await h.UseAsync<IShopReader, int?>(r => r.ReadAsync(A, new HashSet<long>(), default));
        Assert.Equal("/a?page=3", (await PathsAsync(h, A))[0]);
        Assert.Equal(UpdateState.Done, (await GetAsync(h, waiting.Id)).State);
    }

    // ---- 6. a search ----

    private static readonly string[] Twelve =
        [SourceCodes.Domino, SourceCodes.Alta, SourceCodes.Babyhouse, SourceCodes.Biblusi, SourceCodes.Breezy, SourceCodes.Dressup, SourceCodes.Ekalata,
         SourceCodes.Europroduct, SourceCodes.Gorgia, SourceCodes.Nabiji, SourceCodes.Topsport, SourceCodes.Zgapari];

    [Fact]
    public async Task A_search_reads_the_first_twenty_goods_at_three_pages_a_site_and_ten_sites()
    {
        await using var h = await HarnessAsync(database, [.. Twelve.Select(c => Site(c))]);
        var d = Twelve[0];
        // D: goods 1 to 9 on pages 1 to 5. Then goods 10 to 19 at one site each, 20 at the 10th of them, 21 to 25 at the last site.
        foreach (var (page, ids) in new (int Page, int[] Ids)[] { (1, [1, 2, 3]), (2, [4, 5]), (3, [6, 7]), (4, [8]), (5, [9]) })
            await PutAsync(h, d, page, ids);
        for (var i = 0; i < 10; i++)
            await PutAsync(h, Twelve[i + 1], 1, i == 9 ? [19, 20] : [10 + i]);
        await PutAsync(h, Twelve[11], 1, 21, 22, 23, 24, 25);
        await using var db = h.Db();
        var products = new List<long>();
        foreach (var id in Enumerable.Range(1, 25))
            products.Add(await db.ShopItems.Where(i => i.ExternalId == $"{id}").Select(i => i.ProductId).SingleAsync());
        Assert.Equal(25, products.Distinct().Count());

        var plan = await EstimateAsync(h, new(UpdateScope.Search, products, "q=doll", null, null, "doll"));

        Assert.Equal(10, plan.Sites.Count);
        Assert.Equal((d, 3), (plan.Sites[0].Source, plan.Sites[0].Pages));
        Assert.Equal(Twelve[10], plan.Sites[1].Source); // 2 goods
        Assert.DoesNotContain(plan.Sites, s => s.Source == Twelve[11]); // its goods are not among the first 20
        Assert.DoesNotContain(plan.NotNow, n => n.Source == Twelve[11]);
        Assert.Contains(plan.NotNow, n => n.Source == d && n.Reason == UpdateReason.Limit && n.Items.Count == 2); // pages 4 and 5
        Assert.Single(plan.NotNow, n => n.Source != d && n.Reason == UpdateReason.Limit); // the 11th site
        Assert.Equal(7 + 2 + 8, plan.Goods);
        Assert.Equal(3 + 9, plan.Pages);
    }

    // ---- 7. and 8. a site ----

    [Fact]
    public async Task A_site_reads_what_the_round_would_read_next_within_the_free_pages_and_the_pause_and_the_round_does_not_move()
    {
        await using var h = await HarnessAsync(database, new Made(A, false, new ShopList("a", null, 1, 10), new ShopList("b", null, 2, 10)));
        await using (var db = h.Db())
        {
            db.ShopLists.Add(new ShopListState { SourceCode = A, Key = "a", NextPage = 6, TotalPages = 10, RoundBeganAt = SiteHarness.Start.AddHours(-2), RoundCards = 50 });
            await db.SaveChangesAsync();
        }
        await UsedAsync(h, A, 28);
        var pages = Enumerable.Range(1, 10).SelectMany(p => new[] { ($"/a?page={p}", $"{100 + p} 5{(p < 10 ? "|next" : "")}"), ($"/b?page={p}", $"{200 + p} 5|next") })
            .ToDictionary(x => x.Item1, x => x.Item2);
        h.Answer = Pages(pages);
        var ask = new UpdateAsk(UpdateScope.Site, [], null, A, null, "domino");

        var plan = await EstimateAsync(h, ask);
        Assert.Equal((12, 12), (plan.Pages, Assert.Single(plan.Sites).Free));
        var update = await LanesAsync(h, (await AskAsync(h, ask)).Id);

        Assert.Equal(UpdateState.Done, update.State);
        Assert.Equal([.. Enumerable.Range(6, 5).Select(p => $"/a?page={p}"), .. Enumerable.Range(1, 7).Select(p => $"/b?page={p}")], await PathsAsync(h, A));
        await using (var db = h.Db())
        {
            var a = await db.ShopLists.AsNoTracking().SingleAsync();
            Assert.Equal((6, 10, 50), (a.NextPage, a.TotalPages, a.RoundCards));
            Assert.Equal(12, await db.ShopItems.CountAsync());
            // 8. Two pages of a site are at least its pause apart.
            var pause = TimeSpan.FromSeconds((double)await db.Sources.Where(s => s.Code == A).Select(s => s.MinSecondsBetweenRequests).SingleAsync());
            var times = h.Sent.Where(r => !IsRobots(r)).Select(r => r.At).ToList();
            Assert.All(times.Zip(times.Skip(1)), t => Assert.True(t.Second - t.First >= pause));
        }
    }

    [Fact]
    public async Task A_site_can_be_read_for_one_kind_and_offers_the_kinds_of_its_lists()
    {
        await using var h = await HarnessAsync(database, new Made(A, false, new ShopList("a", "toys", 1, 2), new ShopList("b", "milk", 2, 2)));
        var plan = await EstimateAsync(h, new(UpdateScope.Site, [], null, A, "milk", "domino"));
        Assert.Equal(2, plan.Pages);
        Assert.Equal(["milk", "toys"], plan.Kinds.Select(k => k.Value).Order());
    }

    // ---- 9. how many, and not twice ----

    [Fact]
    public async Task At_most_five_wait_and_the_same_is_not_asked_again_within_ten_minutes()
    {
        await using var h = await HarnessAsync(database, Site(A));
        await PutAsync(h, A, 1, 1, 2, 3, 4, 5, 6);
        var products = new List<long>();
        foreach (var id in Enumerable.Range(1, 6))
            products.Add((await ItemAsync(h, A, id)).ProductId);
        var first = await AskAsync(h, Product(products[0]));
        foreach (var product in products.Skip(1).Take(4))
            await AskAsync(h, Product(product));
        Assert.Equal(UpdateRefusal.Full, (await UpdatesAsync(h, s => s.AskAsync(Product(products[5]), false, default))).Refused!.Problem);

        h.Clock.Advance(TimeSpan.FromMinutes(4));
        var same = (await UpdatesAsync(h, s => s.AskAsync(Product(products[0]), false, default))).Refused!;
        Assert.Equal((UpdateRefusal.Same, first.Id, first.AskedAt), (same.Problem, same.Id!.Value, same.AskedAt!.Value));

        foreach (var open in (await UpdatesAsync(h, s => s.ActiveAsync(default))).Skip(1))
            await UpdatesAsync(h, s => s.StopAsync(open.Id, default));
        h.Clock.Advance(TimeSpan.FromMinutes(7));
        Assert.NotEqual(first.Id, (await AskAsync(h, Product(products[0]))).Id);
    }

    // ---- 10. what the app does not read ----

    [Fact]
    public async Task A_typed_price_is_not_read_and_an_item_without_its_page_waits_for_the_round()
    {
        await using var h = await HarnessAsync(database, Site(A));
        await PutAsync(h, A, null, 11);
        var item = await ItemAsync(h, A, 11);
        await using (var db = h.Db())
            await new ShopIngestor(db).TypeAsync(new ShopDraft("", "თოჯინა 11", 4) { ShopName = "Corner shop" }, item.ProductId, h.Clock.GetUtcNow(), default);

        var plan = await EstimateAsync(h, Product(item.ProductId));
        Assert.Empty(plan.Sites);
        Assert.Contains(plan.NotNow, n => n is { Source: null, Reason: UpdateReason.NotRead });
        Assert.Contains(plan.NotNow, n => n.Source == A && n.Reason == UpdateReason.NotLearned && n.Day == Today);
    }

    [Fact]
    public async Task An_item_without_its_page_names_the_day_the_round_reaches_its_list_not_the_next_day_of_the_site()
    {
        // 40 pages a day: list "a" takes two days, "b" comes after it.
        await using var h = await HarnessAsync(database, new Made(A, false, new ShopList("a", null, 1, 80), new ShopList("b", null, 2, 10)));
        await using (var db = h.Db())
            await new ShopIngestor(db).ApplyAsync(A, "b", [Draft(A, "11", 5)], h.Clock.GetUtcNow(), default, null, null);

        var plan = await EstimateAsync(h, Product((await ItemAsync(h, A, 11)).ProductId));
        Assert.Contains(plan.NotNow, n => n.Source == A && n.Reason == UpdateReason.NotLearned && n.Day == Today.AddDays(2));
    }

    // ---- 11. robots.txt ----

    [Fact]
    public async Task A_page_that_robots_txt_forbids_is_not_asked_and_the_site_is_not_stopped()
    {
        var (h, product) = await ThreeShopsAsync(database);
        await using var _ = h;
        var host = await HostAsync(h, A);
        h.Answer = r => IsRobots(r) ? new Uri(r.Url).Host == host ? Html("User-agent: *\nDisallow: /a") : Status(404) : Html("8 5");
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        Assert.Empty(await PathsAsync(h, A));
        var a = update.Sites.Single(s => s.Source == A);
        Assert.Equal((UpdateState.Nothing, UpdateReason.NotAllowed, 0), (a.State, a.Reason!.Value, a.Read));
        await using var db = h.Db();
        Assert.Null(await db.Sources.Where(s => s.Code == A).Select(s => s.BlockedAt).SingleAsync());
        Assert.Contains((await EstimateAsync(h, Product(product))).NotNow, n => n.Source == A && n.Reason == UpdateReason.NotAllowed);
    }

    // ---- 12. stop ----

    [Fact]
    public async Task Stopped_while_it_reads_it_keeps_what_it_read()
    {
        await using var h = await HarnessAsync(database, Site(A));
        var ask = new UpdateAsk(UpdateScope.Site, [], null, A, null, "domino");
        var id = (await AskAsync(h, ask)).Id;
        h.Answer = r =>
        {
            if (IsRobots(r))
                return Status(404);
            UpdatesAsync(h, s => s.StopAsync(id, default)).GetAwaiter().GetResult();
            return Html("1 5, 2 5|next|of 10");
        };
        var update = await LanesAsync(h, id);

        Assert.Equal(["/a?page=1"], await PathsAsync(h, A));
        Assert.Equal(UpdateState.Partly, update.State);
        var a = Assert.Single(update.Sites);
        Assert.Equal((1, UpdateReason.Stopped, UpdateState.Partly), (a.Read, a.Reason!.Value, a.State));
        Assert.NotNull(update.FinishedAt);
        await using var db = h.Db();
        Assert.Equal(2, await db.ShopItems.CountAsync());
    }

    [Fact]
    public async Task Stopped_before_the_first_page_of_a_site_it_read_nothing()
    {
        await using var h = await HarnessAsync(database, Site(A));
        var id = (await AskAsync(h, new UpdateAsk(UpdateScope.Site, [], null, A, null, "domino"))).Id;
        await using (var db = h.Db()) // a lane has begun the site, and asked nothing yet
        {
            var row = await db.ShopUpdates.SingleAsync(u => u.Id == id);
            (row.State, row.Plan.Sites[0].State) = (UpdateState.Reading, UpdateState.Reading);
            await db.SaveChangesAsync();
        }
        Assert.Equal(UpdateState.Nothing, (await UpdatesAsync(h, s => s.StopAsync(id, default)))!.State);
    }

    // ---- 12b. cut off: the lanes close for the daily copy at 00:00, or the app stops ----

    [Fact]
    public async Task Cut_off_after_a_page_it_keeps_what_it_read_and_ends()
    {
        await using var h = await HarnessAsync(database, Site(A));
        var id = (await AskAsync(h, new UpdateAsk(UpdateScope.Site, [], null, A, null, "domino"))).Id;
        using var closing = new CancellationTokenSource();
        h.Answer = r =>
        {
            if (IsRobots(r))
                return Status(404);
            if (r.Url.EndsWith("page=2"))
                closing.Cancel();
            return Html("1 5, 2 5|next|of 10");
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.UseAsync<IShopReader, int?>(r => r.ReadAsync(A, new HashSet<long>(), closing.Token)));

        var update = await GetAsync(h, id);
        var a = Assert.Single(update.Sites);
        Assert.Equal((UpdateState.Partly, UpdateReason.Interrupted, 1), (a.State, a.Reason!.Value, a.Read));
        Assert.Equal(UpdateState.Partly, update.State);
        Assert.NotNull(update.FinishedAt);
        Assert.Empty(await UpdatesAsync(h, s => s.ActiveAsync(default))); // it does not count among the 5 open ones
    }

    [Fact]
    public async Task Cut_off_before_its_first_page_it_is_read_again_when_the_lanes_open()
    {
        await using var h = await HarnessAsync(database, Site(A));
        var id = (await AskAsync(h, new UpdateAsk(UpdateScope.Site, [], null, A, null, "domino"))).Id;
        using var closing = new CancellationTokenSource();
        h.Answer = r =>
        {
            closing.Cancel();
            return Status(404);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.UseAsync<IShopReader, int?>(r => r.ReadAsync(A, new HashSet<long>(), closing.Token)));
        var cut = await GetAsync(h, id);
        Assert.Equal((UpdateState.Reading, UpdateState.Waiting, 0), (cut.State, cut.Sites[0].State, cut.Sites[0].Read));

        h.Answer = r => IsRobots(r) ? Status(404) : Html("1 5, 2 5|next|of 10");
        var update = await LanesAsync(h, id);
        Assert.Equal(UpdateState.Done, update.State);
        Assert.Equal(update.Sites[0].Pages, update.Sites[0].Read);
    }

    // ---- 14. each item for itself ----

    [Fact]
    public async Task Each_item_says_whether_its_page_had_it()
    {
        await using var h = await HarnessAsync(database, Site(A));
        await PutAsync(h, A, 3, 7, 70);
        var product = await JoinAsync(h, (A, 7), (A, 70));
        h.Answer = Pages(new() { ["/a?page=3"] = "7 4, 1 5|next", ["/a?page=4"] = "2 5|next" });
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        var a = Assert.Single(update.Sites);
        Assert.Equal(UpdateReason.NotThere, a.Reason);
        Assert.Equal([(await ItemAsync(h, A, 7)).Id], a.Found);
        Assert.Equal(2, a.Items.Count);
    }

    // ---- 14b. redirects, as the round sees them ----

    private static HttpResponseMessage Moved(int status, string to) => new((HttpStatusCode)status) { Headers = { Location = new Uri(to, UriKind.Relative) }, Content = new StringContent("") };

    [Fact]
    public async Task A_page_sent_to_another_list_has_nothing_and_its_goods_stay_with_their_own_list()
    {
        await using var h = await HarnessAsync(database, new Made(A, false, new ShopList("a", null, 1, 10), new ShopList("b", null, 2, 10)));
        await PutAsync(h, A, 2, 7);
        h.Answer = r => IsRobots(r) ? Status(404) : new Uri(r.Url).PathAndQuery switch
        {
            "/a?page=2" => Moved(302, "/b?page=1"),
            "/b?page=1" => Html("21 5, 22 5"),
            _ => Html(""),
        };
        var update = await LanesAsync(h, (await AskAsync(h, Product((await ItemAsync(h, A, 7)).ProductId))).Id);

        Assert.Equal(UpdateReason.NotThere, Assert.Single(update.Sites).Reason);
        await using var db = h.Db();
        Assert.False(await db.ShopItems.AnyAsync(i => i.ExternalId == "21")); // the round reads them as goods of "b"
        var seven = await ItemAsync(h, A, 7);
        Assert.Equal(("a", (short?)2), (seven.ListKey, seven.ListPage));
    }

    [Fact]
    public async Task A_list_that_moved_on_its_site_is_checked_against_robots_txt_at_its_new_address()
    {
        await using var h = await HarnessAsync(database, Site(A));
        await PutAsync(h, A, 2, 7);
        var host = await HostAsync(h, A);
        await using (var db = h.Db())
        {
            db.ShopLists.Add(new ShopListState { SourceCode = A, Key = "a", MovedTo = $"https://{host}/new?page=1", MovedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        h.Answer = r => IsRobots(r) ? Html("User-agent: *\nDisallow: /new") : Html("7 5");
        var product = (await ItemAsync(h, A, 7)).ProductId;
        var update = await LanesAsync(h, (await AskAsync(h, Product(product))).Id);

        Assert.Empty(await PathsAsync(h, A));
        var a = Assert.Single(update.Sites);
        Assert.Equal((UpdateState.Nothing, UpdateReason.NotAllowed), (a.State, a.Reason!.Value));
        await using (var db = h.Db())
            Assert.Null(await db.Sources.Where(s => s.Code == A).Select(s => s.BlockedAt).SingleAsync()); // forbidden in an update stops nothing (7.2)
        Assert.Contains((await EstimateAsync(h, Product(product))).NotNow, n => n.Source == A && n.Reason == UpdateReason.NotAllowed);
    }

    // ---- 15. a site read every second day ----

    [Fact]
    public async Task An_update_on_a_day_without_the_round_does_not_move_the_days_of_the_round()
    {
        await using var h = await HarnessAsync(database, Site(A, pages: 2));
        await using (var db = h.Db())
            await db.Sources.Where(s => s.Code == A).ExecuteUpdateAsync(s => s.SetProperty(x => x.ReadEveryDays, 2));
        h.Answer = r => IsRobots(r) ? Status(404) : Html("7 5, 8 5|next|of 2");
        await RoundAsync(h);
        Assert.NotEmpty(await PathsAsync(h, A));

        h.Clock.Advance(TimeSpan.FromDays(1));
        var product = (await ItemAsync(h, A, 7)).ProductId;
        Assert.Equal(UpdateState.Done, (await LanesAsync(h, (await AskAsync(h, Product(product))).Id)).State);
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default))); // a day between

        h.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(A, await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
    }

    // ---- 13. the round is left alone ----

    /// <summary>Page p of 10 has the goods 6p-5 to 6p.</summary>
    private static string Page(int page, bool count, int cards = 6) =>
        string.Join(", ", Enumerable.Range(6 * page - 5, cards).Select(i => $"{i} 5")) + (page < 10 ? "|next" : "") + (count ? "|of 10" : "");

    private static Func<SentRequest, HttpResponseMessage> Round(bool count, Dictionary<int, string>? other = null) =>
        r => IsRobots(r) ? Status(404) : Html(other?.GetValueOrDefault(SiteHarness.PageOf(r, "page=")) ?? Page(SiteHarness.PageOf(r, "page="), count));

    private sealed record ListState(int NextPage, int? TotalPages, DateOnly? RoundDoneOn, DateOnly? Whole, DateOnly? Proof, int RoundCards, int? WholeCards, bool Cut, int LeftOut, bool Failed);

    private static async Task<(ShopListState Row, ListState State, string Gone, SiteTrouble? Trouble)> ListAsync(SiteHarness h)
    {
        await using var db = h.Db();
        var row = await db.ShopLists.AsNoTracking().SingleAsync(l => l.SourceCode == A);
        var gone = string.Join(' ', (await db.ShopItems.Where(i => i.GoneOn != null).Select(i => i.ExternalId).ToListAsync()).Order());
        var state = new ListState(row.NextPage, row.TotalPages, row.RoundDoneOn, row.WholeBeganAt is { } w ? TbilisiTime.DayOf(w) : null,
            row.ProofBeganAt is { } p ? TbilisiTime.DayOf(p) : null, row.RoundCards, row.WholeCards, row.Cut, row.LeftOut, row.FailedAt is not null);
        return (row, state, gone, await db.Sources.Where(s => s.Code == A).Select(s => s.Trouble).SingleAsync());
    }

    /// <summary>
    /// A whole round on the first day. On the second the round reads pages 1 to 5 and stops before the reserve; an update may then read some pages; then the
    /// round goes on to the end.
    /// </summary>
    private static async Task<(ListState State, string Gone, SiteTrouble? Trouble)> SecondRoundAsync(TestDatabase database, bool count, int[] updated, Dictionary<int, string> update)
    {
        var site = new Made(A, false, new ShopList("a", null, 1, 10)) { Row = count ? null : new ShopRow { Host = "domino.ge", Name = A, System = "woo", Lists = [] } };
        await using var h = await HarnessAsync(database, site);
        h.Answer = Round(count);
        await RoundAsync(h);
        Assert.Equal(10, (await ListAsync(h)).Row.TotalPages);

        h.Clock.Advance(TimeSpan.FromDays(1));
        await UsedAsync(h, A, 33);
        await RoundAsync(h);
        var before = await ListAsync(h);
        Assert.Equal(6, before.Row.NextPage);
        if (updated.Length > 0)
        {
            h.Sent.Clear();
            h.Answer = Round(count, update);
            await using (var db = h.Db())
            {
                var products = new List<long>();
                foreach (var id in updated)
                    products.Add(await db.ShopItems.Where(i => i.ExternalId == $"{id}").Select(i => i.ProductId).SingleAsync());
                var asked = await AskAsync(h, new(UpdateScope.Search, products, "q=doll", null, null, "doll"));
                Assert.Equal(UpdateState.Done, (await LanesAsync(h, asked.Id)).State);
            }
            Assert.Equal(updated.Select(id => $"/a?page={(id + 5) / 6}"), await PathsAsync(h, A));
            Assert.Equivalent(before.Row, (await ListAsync(h)).Row, strict: true); // every field as before
        }

        h.Sent.Clear();
        h.Answer = Round(count);
        await using (var db = h.Db())
            await db.SourceUsage.Where(u => u.SourceCode == A && u.Kind == RunKind.Shop).ExecuteDeleteAsync();
        await RoundAsync(h);
        Assert.Equal(Enumerable.Range(6, 5).Select(p => $"/a?page={p}"), await PathsAsync(h, A)); // none left out
        if (updated.Length > 0 && !count) // ahead of the round: the round read them last
            await using (var db = h.Db())
                foreach (var id in updated)
                    Assert.Equal(await db.ShopItems.Where(i => i.ExternalId == $"{id}").Select(i => (DateTimeOffset?)i.SeenAt).SingleAsync(),
                        await db.ShopItems.Where(i => i.ExternalId == $"{id}").Select(i => i.RoundSeenAt).SingleAsync());
        var after = await ListAsync(h);
        return (after.State, after.Gone, after.Trouble);
    }

    [Fact]
    public async Task An_update_behind_the_round_changes_nothing_that_the_round_proves()
    {
        // The update reads pages 1 and 3 of the list. Its page 3 has 5 cards fewer than in the round.
        var without = await SecondRoundAsync(database, count: true, [], []);
        var with = await SecondRoundAsync(database, count: true, [1, 13], new() { [3] = "13 5|next|of 10" });
        Assert.Equal(without, with);
        Assert.Equal(("", (SiteTrouble?)null, 10), (with.Gone, with.Trouble, with.State.TotalPages!.Value));
    }

    [Fact]
    public async Task An_update_ahead_of_the_round_is_no_repeat_on_a_site_without_a_page_count()
    {
        // The update reads pages 7 and 8, then the round reads 6 to 10 again: none is taken for a repeat, nothing is gone.
        var without = await SecondRoundAsync(database, count: false, [], []);
        var with = await SecondRoundAsync(database, count: false, [37, 43], []);
        Assert.Equal(without, with);
        Assert.Equal(("", (SiteTrouble?)null, 10), (with.Gone, with.Trouble, with.State.TotalPages!.Value));
    }

    [Fact]
    public async Task One_good_read_ahead_of_the_round_is_no_repeat_either()
    {
        var with = await SecondRoundAsync(database, count: false, [43], []);
        Assert.Equal(("", (SiteTrouble?)null, 10), (with.Gone, with.Trouble, with.State.TotalPages!.Value));
    }
}
