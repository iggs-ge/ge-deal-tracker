using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>Which sites have a part of the market, what is read there, and how much of it the app sees. One answer for all screens.</summary>
public class CategoryCoverageTests(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);
    private static readonly CategoryTree Tree = new(CategorySeed.Flatten().Select(n => n.Node));
    private int _ids;

    public async Task InitializeAsync()
    {
        await using var db = database.NewContext();
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE listings, collection_runs, rules, focus_targets, sources, source_categories, products, settings, cost_profiles, category_nodes CASCADE");
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, (DateTimeOffset?)null));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SaveAsync(params object[] rows)
    {
        await using var db = database.NewContext();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<CategoryNodeDto>> LoadAsync()
    {
        await using var db = database.NewContext();
        return await CategoryCoverage.LoadAsync(db, await CategoryTree.LoadAsync(db, default), Now, default);
    }

    private async Task<CategoryNodeDto> NodeAsync(string code) => (await LoadAsync()).Single(n => n.Code == code);

    private async Task<CategorySiteDto> SsGeAsync(string code) => (await NodeAsync(code)).Sites.Single(s => s.SourceCode == SourceCodes.SsGe);

    private async Task ChangeAsync(string source, string id, Action<SourceCategory> change)
    {
        await using var db = database.NewContext();
        change(await db.SourceCategories.SingleAsync(s => s.SourceCode == source && s.ExternalId == id));
        await db.SaveChangesAsync();
    }

    private async Task StopAsync(string source)
    {
        await using var db = database.NewContext();
        await db.Sources.Where(s => s.Code == source).ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, Now));
    }

    private Listing Item(string code, double daysAgo, ListingStatus status = ListingStatus.Active) => new()
    {
        SourceCode = SourceCodes.SsGe, ExternalId = $"{++_ids}", Url = "https://example.test/", Title = "x", Category = Categories.RealEstate,
        CategoryCode = code, Status = status, DealType = DealType.Sale, FirstSeen = Now.AddDays(-daysAgo), LastSeen = Now.AddDays(-daysAgo), MarketSeenAt = Now.AddDays(-daysAgo),
    };

    private static CollectionRun Run(
        RunKind kind, double hoursAgo, string? code = null, FocusTarget? target = null, int pages = 1, int items = 16, RunStatus status = RunStatus.Ok) => new()
    {
        Kind = kind, SourceCode = SourceCodes.SsGe, CategoryCode = code, FocusTarget = target, PagesFetched = pages, ItemsSeen = items, Status = status,
        StartedAt = Now.AddHours(-hoursAgo), FinishedAt = Now.AddHours(-hoursAgo),
    };

    private static SourceCategory Place(string id, string code, int? total = null, bool readable = true) =>
        new() { SourceCode = SourceCodes.MyMarket, ExternalId = id, Name = id, CategoryCode = code, TotalCount = total, Readable = readable };

    /// <summary>With what category-tree.json knows today, and more.</summary>
    private static string Read(string code, string source, params SourceCategory[] more)
    {
        var known = CategorySeed.Flatten().SelectMany(n => (n.Seed.Sites ?? []).SelectMany(s => s.Value.Select(id =>
            new SourceCategory { SourceCode = s.Key, ExternalId = id, Name = id, CategoryCode = n.Node.Code })));
        return string.Join(',', Tree.ToRead(code, source, known.Concat(more)).Select(c => c.ExternalId));
    }

    [Theory]
    [InlineData("cars", "autopapa,myauto")]
    [InlineData("motorcycles", "gancxadebebi,mymarket")] // below Vehicles like cars, but another kind of thing
    [InlineData("tires", "gancxadebebi,mymarket")] // next to car parts, but myparts.ge is read for car parts only
    [InlineData("laptops", "gancxadebebi,mymarket")]
    [InlineData("chairs", "gancxadebebi,mymarket")]
    [InlineData("car-parts", "myparts")]
    [InlineData("flats", "myhome,ssge")]
    [InlineData("vehicles", "autopapa,gancxadebebi,myauto,mymarket")]
    public void Sites_of_a_place_are_those_of_its_kind(string code, string expected) =>
        Assert.Equal(expected, string.Join(',', Tree.SourceCodes(code).Order()));

    [Fact]
    public void Only_site_categories_of_the_chosen_place_are_read()
    {
        Assert.Equal("69", Read("phones", "mymarket"));
        Assert.Equal("", Read("laptops", "mymarket")); // not known yet: never the phones instead
        Assert.Equal("", Read("chairs", "mymarket")); // and never all of mymarket
        Assert.Equal("", Read("tires", "mymarket"));
        Assert.Equal("", Read("tires", "myparts"));
        Assert.Equal("1", Read("flats", "myhome"));
        Assert.Equal("bina", Read("flats", "ssge"));
        Assert.Equal(6, Read("real-estate", "ssge").Split(',').Length);
    }

    [Fact]
    public void Everything_below_the_place_is_read_and_nothing_above_it()
    {
        SourceCategory[] list =
        [
            Place("10", "furniture", readable: false), Place("11", "chairs", 900), Place("12", "sofas", 4000), Place("13", "office-furniture"),
            Place("14", "home-garden", 9000),
        ];
        Assert.Equal("12,11,13", Read("furniture", "mymarket", list)); // the largest first, without the group itself
        Assert.Equal("11", Read("chairs", "mymarket", list));
        Assert.Equal("", Read("tables", "mymarket", list));
        Assert.Equal("", Read("plants", "mymarket", list)); // the place above it would bring other things
    }

    [Fact]
    public async Task Every_node_is_there_with_its_sites_also_the_stopped_ones()
    {
        await StopAsync(SourceCodes.MyMarket);
        var nodes = await LoadAsync();
        Assert.Equal(Tree.Nodes.Keys.Order(), nodes.Select(n => n.Code).Order());
        Assert.All(nodes, n => Assert.True(n.ParentCode is null || nodes.TakeWhile(x => x != n).Any(p => p.Code == n.ParentCode), n.Code));
        Assert.Equal(Tree.Nodes.Keys.Where(Tree.IsMixed), nodes.Where(n => n.Mixed).Select(n => n.Code));

        var chairs = nodes.Single(n => n.Code == "chairs");
        Assert.Equal((Categories.General, ItemSize.Medium, MarketSight.NotYet, 0, true), (chairs.Category, chairs.Size, chairs.Sight, chairs.ListingCount, chairs.RotationEnabled));
        Assert.Equal(new CategorySiteDto(SourceCodes.MyMarket, SourceHealth.Blocked, false, 0, null, null, null, null, null, null, null, null), chairs.Sites.Single(s => s.SourceCode == SourceCodes.MyMarket));
        Assert.Equal([SourceCodes.MyMarket, SourceCodes.Gancxadebebi], chairs.Sites.Select(s => s.SourceCode));
        Assert.True(nodes.Single(n => n.Code == "phones").Sites.Single(s => s.SourceCode == SourceCodes.MyMarket).CategoryKnown);
    }

    [Fact]
    public async Task Counts_include_everything_below()
    {
        await SaveAsync(
            Item("flats", 5), Item("flats", 2), Item("flats", 9, ListingStatus.Removed), Item("houses", 1),
            new Product { Category = Categories.RealEstate, CategoryCode = "flats", Key = "a", Name = "a", GoodDealCount = 2, CheckFirstCount = 3 },
            new Product { Category = Categories.RealEstate, CategoryCode = "houses", Key = "b", Name = "b", GoodDealCount = 1 });
        var (flats, all) = (await NodeAsync("flats"), await NodeAsync("real-estate"));
        Assert.Equal((2, 2, 3, Now.AddDays(-2)), (flats.ListingCount, flats.GoodDealCount, flats.CheckFirstCount, flats.LastNewListingAt));
        Assert.Equal((3, 3, 3, Now.AddDays(-1)), (all.ListingCount, all.GoodDealCount, all.CheckFirstCount, all.LastNewListingAt));
    }

    /// <summary>The product page and "All listings" count items too.</summary>
    [Fact]
    public async Task An_item_that_is_posted_more_than_once_counts_once()
    {
        Listing Copy(string code, string key, ListingStatus status = ListingStatus.Active)
        {
            var item = Item(code, 1, status);
            item.DuplicateKey = key;
            return item;
        }
        await SaveAsync(Copy("flats", "a"), Copy("flats", "a"), Copy("houses", "a"), Copy("flats", "b"), Copy("flats", "b", ListingStatus.Removed), Copy("flats", "c"), Item("flats", 1));
        Assert.Equal([4, 1, 4], new[] { await NodeAsync("flats"), await NodeAsync("houses"), await NodeAsync("real-estate") }.Select(n => n.ListingCount));
    }

    /// <summary>gancxadebebi.ge has one category for all furniture: chairs are in there, and the customer is sent there.</summary>
    [Fact]
    public async Task A_place_that_a_site_has_only_together_with_others_says_where()
    {
        SourceCategory Goods(string id, string code, bool readable = true) =>
            new() { SourceCode = SourceCodes.Gancxadebebi, ExternalId = id, Name = id, CategoryCode = code, Readable = readable };
        await SaveAsync(Goods("104", "furniture"), Goods("105", "beds"), Goods("106", "toys"), Goods("107", "sport", readable: false), Goods("108", "wheels-parts"));
        var nodes = await LoadAsync();
        string? Wider(string code, string source = SourceCodes.Gancxadebebi) => nodes.Single(n => n.Code == code).Sites.Single(s => s.SourceCode == source).WiderCode;
        Assert.Equal("furniture", Wider("chairs"));
        Assert.Null(Wider("chairs", SourceCodes.MyMarket));
        Assert.Null(Wider("beds")); // it has its own
        Assert.Null(Wider("furniture"));
        Assert.Null(Wider("strollers")); // only something next to it is known
        Assert.Null(Wider("bicycles")); // a group that cannot be read
        Assert.Null(Wider("tires")); // different kinds are above it: that place has no page
    }

    /// <summary>The stored flats were read by a watched product, before the slow reading existed.</summary>
    [Fact]
    public async Task Last_read_is_the_newest_successful_reading_of_any_kind()
    {
        var target = new FocusTarget { Name = "Deleted", Category = Categories.RealEstate, CategoryCode = "flats", DeletedAt = Now };
        await SaveAsync(
            Run(RunKind.LiveCheck, 12, "flats"),
            Run(RunKind.Focus, 9, target: target),
            Run(RunKind.Focus, 5, target: target, pages: 0, items: 0, status: RunStatus.Blocked),
            Run(RunKind.Focus, 4, target: target, pages: 1, items: 0, status: RunStatus.Blocked),
            Run(RunKind.Rotation, 3, "houses"),
            Run(RunKind.Check, 1));
        Assert.Equal(Now.AddHours(-9), (await SsGeAsync("flats")).LastReadAt);
        Assert.Equal(Now.AddHours(-3), (await SsGeAsync("houses")).LastReadAt);
        Assert.Equal(Now.AddHours(-3), (await SsGeAsync("real-estate")).LastReadAt);
        Assert.Null((await SsGeAsync("land")).LastReadAt);
        Assert.Null((await NodeAsync("flats")).Sites.Single(s => s.SourceCode == SourceCodes.MyHome).LastReadAt);

        await SaveAsync(Run(RunKind.Sweep, 2, "flats", status: RunStatus.Partial));
        Assert.Equal(Now.AddHours(-2), (await SsGeAsync("flats")).LastReadAt);
    }

    [Fact]
    public async Task Progress_is_added_up_over_the_site_categories()
    {
        await ChangeAsync(SourceCodes.SsGe, "bina", c => (c.NextPage, c.TotalPages, c.TotalCount) = (31, 100, 1600));
        await ChangeAsync(SourceCodes.SsGe, "kerdzo-saxli",
            c => (c.TotalPages, c.TotalCount, c.PassStartedAt, c.LastFullPassAt) = (20, 320, Now.AddDays(-9), Now.AddDays(-1)));
        // 2 pages a day, one of them the newest page, and six categories take turns.
        Assert.Equal(new CategorySiteDto(SourceCodes.SsGe, SourceHealth.NeverRun, true, 30, 100, 1600, 30, 600, null, null, null, null), await SsGeAsync("flats"));
        Assert.Equal(new CategorySiteDto(SourceCodes.SsGe, SourceHealth.NeverRun, true, 20, 20, 320, 100, 120, null, null, Now.AddDays(-1), null), await SsGeAsync("houses"));
        // The others were never read, so nobody knows how long everything is.
        Assert.Equal(new CategorySiteDto(SourceCodes.SsGe, SourceHealth.NeverRun, true, 50, null, null, null, null, null, null, null, null), await SsGeAsync("real-estate"));

        await ChangeAsync(SourceCodes.SsGe, "kerdzo-saxli", c => (c.PassStartedAt, c.NextPage) = (Now, 3)); // the next pass
        Assert.Equal((2, 10m), (await SsGeAsync("houses")) is var again ? (again.PagesCovered, again.Percent!.Value) : default);
    }

    [Fact]
    public async Task Days_for_a_full_pass_are_only_given_when_it_goes_on()
    {
        foreach (var id in new[] { "bina", "kerdzo-saxli" })
            await ChangeAsync(SourceCodes.SsGe, id, c => c.TotalPages = 100);
        await using (var db = database.NewContext())
            await db.CategoryNodes.Where(n => n.Code == "houses").ExecuteUpdateAsync(s => s.SetProperty(n => n.RotationEnabled, false));
        Assert.Null((await SsGeAsync("houses")).DaysForFullPass);
        Assert.Equal(500, (await SsGeAsync("flats")).DaysForFullPass); // five categories left
        await StopAsync(SourceCodes.SsGe);
        Assert.Null((await SsGeAsync("flats")).DaysForFullPass);
    }

    [Theory]
    [InlineData(1, 85, null, false, MarketSight.Visible)]
    [InlineData(1, 79, null, false, MarketSight.Partly)]
    [InlineData(8, 85, null, false, MarketSight.Partly)]
    [InlineData(8, 0, 29, false, MarketSight.Visible)]
    [InlineData(8, 0, 31, false, MarketSight.Partly)]
    [InlineData(1, 85, 1, true, MarketSight.Partly)] // the site is stopped now
    public async Task A_category_is_visible_when_a_usable_site_was_read_nearly_whole(
        double seenDaysAgo, int pages, int? passDaysAgo, bool stopped, MarketSight expected)
    {
        await SaveAsync(Item("flats", seenDaysAgo));
        await ChangeAsync(SourceCodes.SsGe, "bina", c =>
            (c.NextPage, c.TotalPages, c.LastFullPassAt, c.PassStartedAt) = (pages + 1, 100, passDaysAgo is { } days ? Now.AddDays(-days) : null, Now));
        if (stopped)
            await StopAsync(SourceCodes.SsGe);
        Assert.Equal(expected, (await NodeAsync("flats")).Sight);
    }
}
