using System.Net;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Daily limits, site categories and their places, and the slow reading of the whole market (docs/TECHNICAL.md, 4.1 and 4.7 to 4.12).</summary>
public class WholeMarketTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly (string, string) Electronics = ("1064", "ელექტრონიკა"), Furniture = ("50", "ავეჯი");
    private static readonly (string, string) Chairs = ("51", "სკამები"), Sofas = ("52", "დივნები"), Laptops = ("70", "ნოუთბუქები");

    private static int _id = 5000;

    /// <summary>Goods with new numbers, as many as asked.</summary>
    private static Goods[] New(int count, params (string, string)[] path) =>
        [.. Enumerable.Range(0, count).Select(_ => new Goods(Interlocked.Increment(ref _id), "test", path))];

    private static async Task<Dictionary<RunKind, int>> UsageAsync(SiteHarness harness, string source)
    {
        await using var db = harness.Db();
        return await db.SourceUsage.Where(u => u.SourceCode == source).GroupBy(u => u.Kind).ToDictionaryAsync(g => g.Key, g => g.Sum(u => u.Pages));
    }

    private static async Task<Listing> ListingAsync(SiteHarness harness, int id)
    {
        await using var db = harness.Db();
        return await db.Listings.SingleAsync(l => l.ExternalId == id.ToString());
    }

    // ---- daily limits ----

    [Fact]
    public async Task Every_request_counts_for_its_kind_also_a_failed_one()
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.ToyotaAsync();
        harness.Answer = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        await harness.FocusAsync(target); // two tries
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        await harness.SweepAsync(target);
        Assert.Equal(new Dictionary<RunKind, int> { [RunKind.Focus] = 2, [RunKind.Sweep] = 1 }, await UsageAsync(harness, SourceCodes.MyAuto));
        await using var db = harness.Db();
        Assert.All(await db.SourceUsage.ToListAsync(), u => Assert.Equal(new DateOnly(2026, 12, 2), u.Day));
    }

    [Fact]
    public async Task A_run_ends_well_when_the_pages_of_the_day_are_used_up_and_the_next_one_waits()
    {
        await using var harness = await CreateAsync(database);
        await harness.LimitAsync(SourceCodes.MyAuto, 10); // 3 for watched products, 2 of them until noon
        var target = await harness.ToyotaAsync();
        harness.Answer = r => Ok(CarPage(PageOf(r), 9, 99, new Car(PageOf(r))));
        var run = await harness.FocusAsync(target);
        Assert.Equal((RunStatus.Ok, StopReason.DailyLimit, 2, null), (run.Status, run.StopReason, run.PagesFetched, run.Error));
        Assert.Empty((await harness.CallAsync(s => s.RunFocusTargetAsync(target, false, default))).RunIds);
        Assert.Equal(2, harness.Sent.Count);

        Assert.Single((await harness.CallAsync(s => s.RunFocusTargetAsync(target, true, default))).RunIds); // "Run now" does not wait for the evening
        Assert.Equal(3, harness.Sent.Count);
        Assert.Empty((await harness.CallAsync(s => s.RunFocusTargetAsync(target, true, default))).RunIds);

        harness.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(2, (await harness.FocusAsync(target)).PagesFetched);
    }

    [Fact]
    public async Task A_page_that_is_missing_because_of_the_limit_makes_the_run_partial()
    {
        await using var harness = await CreateAsync(database);
        await harness.LimitAsync(SourceCodes.MyAuto, 10);
        harness.Answer = r => PageOf(r) == 1 ? Ok(CarPage(1, 9, 99, new Car(1))) : new HttpResponseMessage(HttpStatusCode.BadGateway);
        var run = await harness.FocusAsync(await harness.ToyotaAsync());
        Assert.Equal((RunStatus.Partial, StopReason.DailyLimit, 1), (run.Status, run.StopReason, run.PagesFetched));
        Assert.Equal(2, harness.Sent.Count); // no second try of page 2
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_kind_of_stop_is_stored(bool limited)
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => limited ? Ok(SsGePage(1600, [1], rateLimited: true)) : new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        await harness.FocusAsync(await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]));
        await using var db = harness.Db();
        var source = await db.Sources.SingleAsync(s => s.Code == SourceCodes.SsGe);
        Assert.Equal(limited ? (StopKind.RateLimited, source.BlockedAt!.Value.AddDays(1)) : (StopKind.Refused, null), (source.BlockedKind, source.RetryAfter));
    }

    [Fact]
    public async Task A_stopped_site_takes_no_share_of_the_sweep_pages()
    {
        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { SweepPagesPerDay = 4 });
        await harness.OnlyAsync(SourceCodes.SsGe);
        harness.Answer = r => Ok(SsGePage(1600, Enumerable.Range(PageOf(r, "page=") * 100, 16)));
        var target = await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome, SourceCodes.SsGe]);
        Assert.Equal(4, (await harness.SweepAsync(target)).PagesFetched);
    }

    // ---- which category of a site is read ----

    [Theory]
    [InlineData("laptops")]
    [InlineData("chairs")]
    [InlineData("tires")]
    [InlineData("motorcycles")]
    public async Task Nothing_is_asked_while_the_category_of_the_site_is_not_known(string code)
    {
        await using var harness = await CreateAsync(database);
        var target = await harness.NodeTargetAsync(code);
        Assert.Empty((await harness.CallAsync(s => s.RunFocusTargetAsync(target, true, default))).RunIds);
        Assert.Empty((await harness.CallAsync(s => s.SweepFocusTargetAsync(target, default))).RunIds);
        Assert.Empty(harness.Sent);
    }

    [Fact]
    public async Task A_watched_product_reads_its_own_category()
    {
        await using var harness = await CreateAsync(database);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("70", "laptops"));
        harness.Answer = _ => Ok(GoodsPage(1, New(2, Electronics, Laptops)));
        var run = await harness.FocusAsync(await harness.NodeTargetAsync("laptops"));
        Assert.Equal((70, "laptops"), (CatId(harness.Sent.Single()), run.CategoryCode));

        await harness.SweepAsync(await harness.NodeTargetAsync("laptops"));
        Assert.Equal(70, CatId(harness.Sent[1]));
        await using var db = harness.Db();
        Assert.Contains("70", (await db.SweepStates.SingleAsync()).ScopeKey);
    }

    [Fact]
    public async Task Flats_are_read_from_their_own_page_on_both_sites()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => Ok(r.Url.Contains("ss.ge") ? SsGePage(1, [1]) : MyHomePage([2]));
        await harness.CallAsync(async s => await s.RunFocusTargetAsync(await harness.NodeTargetAsync("flats"), true, default));
        Assert.Contains(harness.Sent, r => r.Url.Contains("/l/bina/iyideba?"));
        Assert.Contains(harness.Sent, r => r.Url.Contains("&real_estate_types=1&"));
        Assert.All(await harness.RunsAsync(), r => Assert.Equal("flats", r.CategoryCode));
    }

    [Fact]
    public async Task Several_categories_of_a_site_take_turns_and_are_not_swept()
    {
        await using var harness = await CreateAsync(database);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("51", "chairs"), ("52", "sofas"));
        harness.Answer = r => Ok(GoodsPage(1, New(1, Furniture, CatId(r) == 51 ? Chairs : Sofas)));
        var target = await harness.NodeTargetAsync("furniture");
        for (var i = 0; i < 3; i++)
            await harness.FocusAsync(target);
        Assert.Equal([51, 52, 51], harness.Sent.Select(CatId));
        Assert.Equal(["chairs", "sofas", "chairs"], (await harness.RunsAsync()).Select(r => r.CategoryCode));
        Assert.Empty((await harness.CallAsync(s => s.SweepFocusTargetAsync(target, default))).RunIds);
    }

    [Fact]
    public async Task A_complete_sweep_of_chairs_says_nothing_about_sofas()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("51", "chairs"), ("52", "sofas"));
        harness.Answer = _ => Ok(GoodsPage(1, new Goods(1, "test", Furniture, Sofas), new Goods(2, "test", Furniture, Chairs)));
        await harness.RotateAsync();

        var chairs = await harness.NodeTargetAsync("chairs");
        for (var day = 0; day < 2; day++)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            harness.Answer = _ => Ok(GoodsPage(1, Enumerable.Range(10, 28).Select(i => new Goods(i, "test", Furniture, Chairs)).ToArray()));
            Assert.True((await harness.SweepAsync(chairs)).Complete);
        }
        Assert.Equal(ListingStatus.Active, (await ListingAsync(harness, 1)).Status);
        Assert.Equal(ListingStatus.Removed, (await ListingAsync(harness, 2)).Status);
    }

    [Fact]
    public async Task A_target_without_a_place_keeps_the_phones()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(GoodsPage(1, New(1, Electronics, ("69", MyMarketConnector.Phones))));
        var run = await harness.FocusAsync(await harness.TargetAsync(Categories.Electronics, [SourceCodes.MyMarket]));
        Assert.Equal((69, "phones"), (CatId(harness.Sent.Single()), run.CategoryCode));
    }

    // ---- places ----

    [Fact]
    public async Task New_categories_of_a_site_get_their_place()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        harness.Answer = _ => Ok(GoodsPage(1,
            new Goods(1, "test", Furniture, ("51", " სკამი ")),       // another name of a node
            new Goods(2, "test", Furniture, ("53", "ჰამაკები")),      // no node: its own one below its parent
            new Goods(3, "test", ("90", "სხვადასხვა"), ("91", "რაღაც")), // nothing known: below "other"
            new Goods(4, "test", ("60", "ავტო"), ("61", "ავტონაწილები")),  // car parts are goods here
            new Goods(5, "test", ("1038", "გაქირავება"), ("1039", "სკამები"))));
        await harness.RotateAsync();

        await using var db = harness.Db();
        var places = await db.SourceCategories.Where(c => c.SourceCode == SourceCodes.MyMarket).ToDictionaryAsync(c => c.ExternalId);
        Assert.Equal(("furniture", false), (places["50"].CategoryCode, places["50"].Readable)); // its children are read
        Assert.Equal(("chairs", true, "50"), (places["51"].CategoryCode, places["51"].Readable, places["51"].ParentExternalId));
        Assert.Equal(("mymarket-53", true), (places["53"].CategoryCode, places["53"].Readable));
        Assert.Equal("mymarket-61", places["61"].CategoryCode);
        Assert.Equal((false, false), (places["1038"].Readable, places["1039"].Readable)); // for rent

        var hammocks = await db.CategoryNodes.SingleAsync(n => n.Code == "mymarket-53");
        Assert.Equal(("furniture", Categories.General, "ჰამაკები", "ჰამაკები", ItemSize.Large),
            (hammocks.ParentCode, hammocks.Category, hammocks.LabelKa, hammocks.LabelEn, hammocks.Size));
        Assert.Equal("other", (await db.CategoryNodes.SingleAsync(n => n.Code == "mymarket-90")).ParentCode);
        Assert.Equal("mymarket-90", (await db.CategoryNodes.SingleAsync(n => n.Code == "mymarket-91")).ParentCode);
        Assert.Equal(["chairs", "mymarket-53", "mymarket-91", "mymarket-61"],
            (await db.Listings.OrderBy(l => l.ExternalId).Take(4).ToListAsync()).Select(l => l.CategoryCode));
    }

    [Fact]
    public async Task The_kind_follows_the_place_also_at_the_next_sighting()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        var accessory = new Goods(1, "ქეისი iPhone 13 128", Electronics, ("80", "ტელეფონის აქსესუარები"));
        harness.Answer = _ => Ok(GoodsPage(1, accessory));
        await harness.RotateAsync();
        for (var i = 0; i < 3; i++)
        {
            var listing = await ListingAsync(harness, 1);
            Assert.Equal(("phone-accessories", Categories.General), (listing.CategoryCode, listing.Category));
            harness.Clock.Advance(TimeSpan.FromDays(1));
            if (i == 1)
                harness.Answer = _ => Ok(GoodsPage(1, accessory with { Path = [] })); // says no category this time
            await harness.RotateAsync();
        }
        await using var db = harness.Db();
        Assert.Equal(1, await db.ListingVersions.CountAsync()); // nothing about it changed
        Assert.Equal(Categories.General, (await db.CatalogOptions.SingleAsync(o => o.Value == "ტელეფონის აქსესუარები")).Category);
    }

    [Fact]
    public async Task The_place_of_a_property_follows_its_type()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = _ => Ok(Fixture("ssge-list.html"));
        await harness.FocusAsync(await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]));
        await using var db = harness.Db();
        Assert.All(await db.Listings.ToListAsync(), l =>
            Assert.Equal(Core.Catalog.CategoryTree.DefaultCode(l.Category, l.Attributes), l.CategoryCode));
    }

    [Theory]
    [InlineData("საბურავები 205/55 R16 4 ცალი", "205/55 R16", 4)]
    [InlineData("Michelin 205/55/16", "205/55 R16", null)]
    [InlineData("Michelin 205-55-16", "205/55 R16", null)]
    [InlineData("Michelin 205 55 16 4 ცალი", "205/55 R16", 4)]
    [InlineData("Michelin 205/55 16", "205/55 R16", null)]
    [InlineData("Michelin 205/55R16", "205/55 R16", null)]
    [InlineData("599 12 18 20", null, null)] // a telephone
    [InlineData("555 12 34 56", null, null)]
    [InlineData("Michelin 275/55/რ17", "275/55 R17", null)]
    [InlineData("Шины 195/65R15, 4 шт", "195/65 R15", 4)]
    [InlineData("კომპლექტი 4 დისკი", null, 4)]
    [InlineData("Rims, set of 4", null, 4)]
    [InlineData("მატრასი 160x200", "160x200", null)]
    [InlineData("საწოლი 160 х 200 სმ", "160x200", null)] // a Cyrillic letter
    [InlineData("კარადა 60x60x80", null, null)]
    [InlineData("205/55 R16 და 225/45 R17", null, null)]
    [InlineData("2 ცალი ან 4 ცალი", null, null)]
    [InlineData("ტელევიზორი 1920x1080", null, null)]
    [InlineData("iPhone 13 128", null, null)]
    public void Size_and_pieces_come_from_the_title(string title, string? size, int? pieces) =>
        Assert.Equal((size, pieces), (TitleValues.Size(title), TitleValues.Quantity(title)));

    [Fact]
    public async Task Goods_get_size_and_pieces_and_never_the_number_the_site_calls_quantity()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        harness.Answer = _ => Ok(GoodsPage(1, new Goods(1, "საბურავები 205/55 R16 4 ცალი", ("55", "საბურავები")), new Goods(2, "სკამი", Furniture, Chairs)));
        await harness.RotateAsync();
        var tires = (await ListingAsync(harness, 1)).Attributes;
        Assert.Equal(("205/55 R16", 4), (tires.Size, tires.Quantity));
        Assert.Null((await ListingAsync(harness, 2)).Attributes.Quantity);
    }

    // ---- category list ----

    [Fact]
    public async Task The_category_list_of_a_site_is_stored_and_read_afterwards()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => Ok(r.Url.EndsWith("/categories")
            ? """{"data":[{"cat_id":50,"title":"ავეჯი","children":[{"cat_id":51,"title":"სკამები"},{"cat_id":52,"title":"დივნები"}]},{"cat_id":160,"title":"მომსახურება","children":[{"cat_id":161,"title":"რემონტი"}]}]}"""
            : "{}");
        for (var i = 0; i < 2; i++)
            await harness.CallAsync(s => s.RefreshCatalogAsync(default));
        Assert.Equal((true, "chairs"), (await Chair()).Pick());
        await using var db = harness.Db();
        Assert.False((await db.SourceCategories.SingleAsync(c => c.ExternalId == "161")).Readable); // services
        Assert.Contains(harness.Sent, r => r.Url == "https://api.mymarket.ge/api/ka/categories");

        async Task<SourceCategory> Chair() => await harness.CategoryAsync(SourceCodes.MyMarket, "51");
    }

    [Fact]
    public async Task Without_a_category_list_one_page_of_the_whole_site_a_day_brings_the_categories()
    {
        await using var harness = await CreateAsync(database);
        harness.Answer = r => r.Body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : Ok(GoodsPage(9, New(2, Furniture, Chairs)));
        for (var i = 0; i < 2; i++)
            await harness.CallAsync(s => s.RefreshCatalogAsync(default));
        var page = Assert.Single(harness.Sent, r => r.Body is not null);
        Assert.Null(CatId(page));
        Assert.Equal("chairs", (await harness.CategoryAsync(SourceCodes.MyMarket, "51")).CategoryCode);
        var run = Assert.Single(await harness.RunsAsync());
        Assert.Equal((RunKind.Catalog, RunStatus.Ok, 1, 2), (run.Kind, run.Status, run.PagesFetched, run.NewCount));

        harness.Clock.Advance(TimeSpan.FromDays(1));
        await harness.OnlyAsync(SourceCodes.MyMarket);
        await harness.CallAsync(s => s.RotateAsync(default));
        Assert.Equal(2, (await harness.RunsAsync()).Count(r => r.Kind == RunKind.Catalog)); // the slow reading does it every day
    }

    // ---- rotation ----

    [Fact]
    public async Task Rotation_goes_on_where_it_stopped_and_reads_the_newest_page_once_a_day()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyAuto);
        harness.Answer = r => Ok(CarPage(PageOf(r), 8, 8, new Car(PageOf(r))));
        var run = await harness.RotateAsync();
        Assert.Equal((RunKind.Rotation, RunStatus.Ok, StopReason.PageCap, "cars", 5), (run.Kind, run.Status, run.StopReason, run.CategoryCode, run.PagesFetched));
        Assert.Equal([1, 2, 3, 4, 5], harness.Sent.Select(r => PageOf(r)));
        var cars = await harness.CategoryAsync(SourceCodes.MyAuto, "cars");
        Assert.Equal((6, 8, 8, new DateOnly(2026, 12, 2)), (cars.NextPage, cars.TotalPages, cars.TotalCount, cars.NewestReadOn));
        Assert.NotNull(cars.PassStartedAt);

        harness.Clock.Advance(TimeSpan.FromDays(1));
        harness.Sent.Clear();
        run = await harness.RotateAsync();
        Assert.Equal(StopReason.EndOfResults, run.StopReason);
        Assert.Equal([1, 6, 7, 8], harness.Sent.Select(r => PageOf(r)));
        cars = await harness.CategoryAsync(SourceCodes.MyAuto, "cars");
        Assert.Equal(1, cars.NextPage);
        Assert.True(cars.LastFullPassAt >= cars.PassStartedAt);
    }

    [Fact]
    public async Task With_one_page_a_day_rotation_only_goes_on()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyAuto);
        await harness.LimitAsync(SourceCodes.MyAuto, 5); // one page for the slow reading
        harness.Answer = r => Ok(CarPage(PageOf(r), 8, 8, new Car(PageOf(r))));
        for (var day = 0; day < 3; day++)
        {
            await harness.RotateAsync();
            Assert.Empty((await harness.CallAsync(s => s.RotateAsync(default))).RunIds);
            harness.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.Equal([1, 2, 3], harness.Sent.Select(r => PageOf(r)));
    }

    [Fact]
    public async Task The_category_that_waits_longest_is_next_and_the_switches_of_the_nodes_count()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("51", "chairs"), ("52", "sofas"), ("55", "tires"));
        await using (var db = harness.Db())
            await db.CategoryNodes.Where(n => n.Code == "furniture").ExecuteUpdateAsync(s => s.SetProperty(n => n.RotationEnabled, false));
        harness.Answer = _ => Ok(GoodsPage(1, New(1)));
        for (var i = 0; i < 3; i++)
            await harness.RotateAsync();
        Assert.Equal([55, 69, 55], harness.Sent.Where(r => CatId(r) is not null).Select(CatId));

        await harness.SettingsAsync(new AppSettings { RotationEnabled = false });
        Assert.Empty((await harness.CallAsync(s => s.RotateAsync(default))).RunIds);
    }

    [Fact]
    public async Task After_an_error_the_position_stays_and_the_other_categories_go_on()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyMarket);
        await harness.CategoriesAsync(SourceCodes.MyMarket, ("51", "chairs"));
        await using (var db = harness.Db())
            await db.SourceCategories.Where(c => c.ExternalId == "51").ExecuteUpdateAsync(s => s.SetProperty(c => c.NextPage, 7).SetProperty(c => c.TotalPages, 20));
        harness.Answer = r => CatId(r) == 51 ? new HttpResponseMessage(HttpStatusCode.BadGateway) : Ok(GoodsPage(1, New(1)));
        Assert.Equal(RunStatus.Failed, (await harness.RotateAsync()).Status);
        Assert.Equal(7, (await harness.CategoryAsync(SourceCodes.MyMarket, "51")).NextPage);
        Assert.Equal("phones", (await harness.RotateAsync()).CategoryCode);
    }

    [Fact]
    public async Task An_empty_page_before_the_end_is_no_full_pass_and_does_not_hold_up_the_rotation_for_ever()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyAuto);
        harness.Answer = r => Ok(CarPage(PageOf(r), 20, 20, PageOf(r) < 3 ? [new Car(PageOf(r))] : []));
        Assert.Equal((RunStatus.Partial, 3), ((await harness.RotateAsync()).Status, (await harness.CategoryAsync(SourceCodes.MyAuto, "cars")).NextPage));
        harness.Clock.Advance(TimeSpan.FromDays(1));
        await harness.RotateAsync(); // the same page again, after the newest one
        var cars = await harness.CategoryAsync(SourceCodes.MyAuto, "cars");
        Assert.Equal((1, null), (cars.NextPage, cars.LastFullPassAt));
    }

    [Fact]
    public async Task Rotation_never_removes_anything_and_asks_no_stopped_site()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.MyAuto);
        harness.Answer = _ => Ok(CarPage(1, 1, 2, new Car(1), new Car(2)));
        await harness.RotateAsync();
        harness.Answer = _ => Ok(CarPage(1, 1, 1, new Car(1)));
        for (var day = 0; day < 4; day++)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            await harness.RotateAsync();
        }
        Assert.Equal((ListingStatus.Active, 0), ((await ListingAsync(harness, 2)).Status, (await ListingAsync(harness, 2)).MissedSweeps));

        harness.Answer = _ => new HttpResponseMessage(HttpStatusCode.Forbidden);
        Assert.Equal(RunStatus.Blocked, (await harness.RotateAsync()).Status);
        var sent = harness.Sent.Count;
        Assert.Empty((await harness.CallAsync(s => s.RotateAsync(default))).RunIds);
        Assert.Equal(sent, harness.Sent.Count);
    }
}

internal static class SourceCategoryExtensions
{
    public static (bool, string) Pick(this SourceCategory c) => (c.Readable, c.CategoryCode);
}
