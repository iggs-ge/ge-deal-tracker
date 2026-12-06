using GeDeals.Api.Endpoints;
using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GeDeals.Api.Tests;

/// <summary>The shared base of v0.5: category tree, search, history that is never lost, the upgrade of an older database.</summary>
public class MarketDataTests(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    public async Task InitializeAsync()
    {
        await using var db = database.NewContext();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE listings, rules, focus_targets, sources, settings, cost_profiles, category_nodes CASCADE");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Listing Item(string id, Action<Listing>? change = null)
    {
        var item = new Listing
        {
            SourceCode = SourceCodes.SsGe, ExternalId = id, Url = "https://example.test/" + id, Title = "იყიდება 2 ოთახიანი ბინა ვაკეში",
            Category = Categories.RealEstate, City = "თბილისი", AreaM2 = 62.5m, SellerType = SellerType.Private, PriceGel = 260000, PriceUsd = 100000,
            Price = 100000, Currency = "USD", FirstSeen = Now, LastSeen = Now,
            Attributes = new() { PropertyType = "flat", District = "ვაკე", Rooms = 2, Floor = 3, TotalFloors = 9, BuildingStatus = "new" },
        };
        change?.Invoke(item);
        item.SearchText = SearchText.Of(item);
        return item;
    }

    [Theory]
    [InlineData("ვაკე", "vake")]
    [InlineData("  iPhone\t14   Pro ", "iphone 14 pro")]
    [InlineData("ჭავჭავაძის ღირს ძველი წიგნი ჟანრი ხე ცა შუქი ჰაერი", "chavchavadzis ghirs dzveli tsigni zhanri khe tsa shuki haeri")]
    public void Georgian_and_Latin_letters_have_one_spelling(string text, string expected) => Assert.Equal(expected, SearchText.Normalize(text));

    [Theory]
    [InlineData("დიდი დიღომი", "Didi Dighomi")]
    [InlineData("Toyota ფარი", "Toyota Pari")]
    [InlineData("გერმანია", "Germany")] // countries of myauto.ge, and not "Germania"
    [InlineData("გზაში საქ.-სკენ", "On the way to Georgia")]
    [InlineData("ფოთის გეზ-ი", "Poti free zone")]
    [InlineData("ვაკე, სხვა", "Vake, Other")]
    [InlineData(null, "")]
    public void Georgian_names_are_shown_in_Latin_letters(string? text, string expected) => Assert.Equal(expected, SearchText.Romanize(text));

    [Theory]
    [InlineData("cars", "cars", "ტოიოტა პრიუსი", "Toyota Prius 2016")]
    [InlineData("electronics", "phones", "იყიდება აიფონი", "Mobile phones, Toyota Prius 2016")]
    [InlineData("general", "chairs", "იყიდება სკამი", "Chairs, Toyota Prius 2016")]
    [InlineData("general", null, "Продаю стул", "Other goods, Toyota Prius 2016")]
    [InlineData("general", "chairs", "Wooden chair, 4 pcs", "Wooden chair, 4 pcs")]
    public void A_listing_is_named_in_English(string category, string? place, string title, string expected) =>
        Assert.Equal(expected, ListingName.Of(new Listing
        {
            SourceCode = "x", ExternalId = "1", Url = "x", Title = title, Category = category, CategoryCode = place,
            Attributes = new() { Make = "Toyota", Model = "Prius", Year = 2016 },
        }));

    /// <summary>The same cases are in web/tests/logic.test.ts.</summary>
    [Theory]
    [InlineData("chairs", "იყიდება სკამი", "Chairs")]
    [InlineData("furniture", "იყიდება სკამები", "Chairs")]
    [InlineData("furniture", "საწოლი მატრასით", "Beds and mattresses")]
    [InlineData("furniture", "სავარძელი", "Sofas and armchairs")] // the plural is "სავარძლები"
    [InlineData("furniture", "ავეჯი დასამზადებლად", "Furniture")]
    [InlineData("furniture", "სარკე", "Something in Furniture")]
    // Several things, or a set, are not the first thing that is named.
    [InlineData("furniture", "იუგოსლავიის რბილი ავეჯი სამეული-ოთხეული: დივანი, ორი (2) სავარძელი, ჟურნალის მაგიდა ყავის მაგიდა", "Furniture")]
    [InlineData("furniture", "ორი (2) სავარძელი და ჟურნალის მაგიდა", "Something in Furniture")]
    [InlineData("furniture", "საძინებელი გარნიტური კომპლექტი პუფი რბილი სკამი", "Something in Furniture")]
    [InlineData("appliances", "მაცივარი Samsung", "Fridges and freezers")]
    [InlineData("washing-machines", "ფილტრი", "Something in Washing machines and dryers")]
    [InlineData("chairs", "Продаю стул", "Something in Chairs")]
    [InlineData("other", "სარკე", "Other goods")]
    [InlineData(null, "სარკე", "Other goods")]
    public void Goods_without_a_brand_are_named_by_what_the_title_says(string? place, string title, string expected) =>
        Assert.Equal(expected, ListingName.Of(new Listing { SourceCode = "x", ExternalId = "1", Url = "x", Title = title, Category = "general", CategoryCode = place }));

    [Fact]
    public void A_home_is_named_by_its_size_and_place()
    {
        Listing Home(string type, int? rooms, decimal? area, string? district) => new()
        {
            SourceCode = "x", ExternalId = "1", Url = "x", Title = "იყიდება", Category = Categories.RealEstate, CategoryCode = "land", City = "ბათუმი", AreaM2 = area,
            Attributes = new() { PropertyType = type, Rooms = rooms, District = district },
        };
        Assert.Equal("2-room flat, 61.5 m², Vake", ListingName.Of(Home("flat", 2, 61.5m, "ვაკე")));
        Assert.Equal("Land, 1,200 m², Batumi", ListingName.Of(Home("land", null, 1200, null)));
        Assert.Equal("Land", ListingName.Of(Home("land", null, null, null)));
    }

    [Fact]
    public void Tree_file_is_consistent()
    {
        var nodes = CategorySeed.Flatten().ToList();
        Assert.Equal(nodes.Count, nodes.Select(n => n.Node.Code).Distinct().Count());
        Assert.All(nodes, n => Assert.Contains(n.Node.Category, CategoryCatalog.All.Select(c => c.Code)));
        Assert.All(nodes, n => Assert.True(n.Seed.Ka.Any(c => c is >= 'ა' and <= 'ჰ'), n.Seed.Code));
        var places = nodes.SelectMany(n => (n.Seed.Sites ?? []).SelectMany(s => s.Value.Select(id => (s.Key, id)))).ToList();
        Assert.Equal(places.Count, places.Distinct().Count());
        // Every site of real estate has its six types, so that each can be read and watched alone.
        Assert.All(CategoryCatalog.Get(Categories.RealEstate).SourceCodes, site => Assert.Equal(CategoryTree.PropertyTypes.Values.Order(),
            nodes.Where(n => n.Seed.Sites?.ContainsKey(site) == true).Select(n => n.Seed.Code).Order()));

        string?[] kinds = [null, "flat", "house", "cottage", "land", "commercial", "hotel"];
        var defaults = kinds.Select(k => CategoryTree.DefaultCode(Categories.RealEstate, new() { PropertyType = k }))
            .Concat(CategoryCatalog.All.Select(c => CategoryTree.DefaultCode(c.Code, new())));
        Assert.All(defaults, code => Assert.Contains(code, nodes.Select(n => n.Node.Code)));
    }

    [Fact]
    public void Tree_finds_descendants_and_a_switch_above_counts()
    {
        CategoryNode Node(string code, string? parent, bool on = true) =>
            new() { Code = code, ParentCode = parent, Category = Categories.General, LabelKa = code, LabelEn = code, RotationEnabled = on };
        var tree = new CategoryTree([Node("home", null, false), Node("furniture", "home"), Node("chairs", "furniture"), Node("sport", null)]);
        Assert.Equal(["home", "furniture", "chairs"], tree.WithDescendants("home"));
        Assert.Equal((false, true), (tree.RotationEnabled("chairs"), tree.RotationEnabled("sport")));
        Assert.Equal(["home", "sport"], tree.Children(null).Select(n => n.Code));
    }

    [Fact]
    public async Task Seeder_keeps_the_choices_of_the_user_and_gives_old_listings_a_place()
    {
        await using (var db = database.NewContext())
        {
            db.AddRange(Item("flat"), Item("house", x => x.Attributes = x.Attributes with { PropertyType = "house" }));
            await db.SaveChangesAsync();
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            (await db.CategoryNodes.SingleAsync(n => n.Code == "flats")).RotationEnabled = false;
            (await db.CategoryNodes.SingleAsync(n => n.Code == "houses")).LabelEn = "Old name";
            await db.SaveChangesAsync();
        }
        await using (var db = database.NewContext())
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);

        await using var check = database.NewContext();
        var tree = await CategoryTree.LoadAsync(check, default);
        Assert.False(tree.RotationEnabled("flats"));
        Assert.Equal("Houses", tree.Find("houses")!.LabelEn);
        Assert.Equal(["flats", "houses"], await check.Listings.OrderBy(l => l.Id).Select(l => l.CategoryCode).ToListAsync());
        Assert.Equal("flats", (await check.SourceCategories.SingleAsync(s => s.SourceCode == SourceCodes.SsGe && s.ExternalId == "bina")).CategoryCode);
        Assert.Single(await check.Rules.Where(r => r.IsDefault).ToListAsync());
    }

    [Fact]
    public async Task A_new_site_is_added_once_to_the_targets_that_watch_all_sites_of_their_kind()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        // As in a database from before the two sites.
        FocusTarget Target(string name, string category, string[] sources, params (string Key, FilterValue Value)[] filters)
        {
            var target = new FocusTarget { Name = name, Category = category, SourceCodes = sources, Filters = filters.ToDictionary(f => f.Key, f => f.Value) };
            db.Add(target);
            return target;
        }
        await db.Sources.Where(s => s.Code == SourceCodes.AutoPapa || s.Code == SourceCodes.Gancxadebebi).ExecuteDeleteAsync();
        db.ChangeTracker.Clear();
        var cars = Target("cars", Categories.Cars, [SourceCodes.MyAuto], ("make", new() { In = ["Toyota"] }));
        var phones = Target("phones", Categories.Electronics, [SourceCodes.MyMarket], ("brand", new() { In = ["Apple"] })); // gancxadebebi.ge says no brand
        var cheap = Target("cheap", Categories.Electronics, [SourceCodes.MyMarket], ("price", new() { Max = 100 }));
        var flats = Target("flats", Categories.RealEstate, [SourceCodes.SsGe]); // the user left out myhome.ge
        await db.SaveChangesAsync();

        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        Assert.Equal([SourceCodes.MyAuto, SourceCodes.AutoPapa], cars.SourceCodes);
        Assert.Equal([SourceCodes.MyMarket], phones.SourceCodes);
        Assert.Equal([SourceCodes.MyMarket, SourceCodes.Gancxadebebi], cheap.SourceCodes);
        Assert.Equal([SourceCodes.SsGe], flats.SourceCodes);

        cars.SourceCodes = [SourceCodes.MyAuto]; // the user does not want it
        await db.SaveChangesAsync();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        Assert.Equal([SourceCodes.MyAuto], cars.SourceCodes);
        db.RemoveRange(cars, phones, cheap, flats);
        await db.SaveChangesAsync();
    }

    [Theory]
    [InlineData("vehicles", "categoryCode")] // cars have other fields than boats
    [InlineData("nothing", "categoryCode")]
    [InlineData("flats", "filters.make")]
    [InlineData("cars", null)]
    public void A_choice_needs_one_kind_of_product(string code, string? field)
    {
        var check = new Validation();
        FocusEndpoints.CheckQuery(check, new CategoryTree(CategorySeed.Flatten().Select(n => n.Node)),
            new(code, new Dictionary<string, FilterValue> { ["make"] = new() { In = ["Toyota"] } }));
        Assert.Equal(field is not null, check.Failed);
        if (field is not null)
            Assert.Equal([field], Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult>(check.Problem()).ProblemDetails
                is Microsoft.AspNetCore.Http.HttpValidationProblemDetails problem ? problem.Errors.Keys : []);
    }

    public static TheoryData<string, FilterValue> Filters => new()
    {
        { "propertyType", new() { In = ["flat", "House"] } },
        { "city", new() { In = ["თბილისი"] } },
        { "city", new() { In = ["Tbilisi", "batumi"] } },
        { "city", new() { In = ["Abgdevztiklmnopzhrstupkghqshchtsdztschkhjh"] } },
        { "district", new() { In = ["საბურთალო"] } },
        { "rooms", new() { Min = 2, Max = 2 } },
        { "area", new() { Max = 62.5m } },
        { "floor", new() { Min = 3 } },
        { "price", new() { Max = 100000, Currency = "USD" } },
        { "price", new() { Min = 250000, Currency = "GEL" } },
        { "sellerType", new() { In = ["private"] } },
        { "title", new() { Contains = "ვაკე bina" } },
        { "title", new() { Contains = "100% '; drop table listings; --" } },
        { "rooms", new() },
    };

    [Theory]
    [MemberData(nameof(Filters))]
    public async Task Database_search_gives_the_same_listings_as_the_filters(string key, FilterValue filter)
    {
        var filters = new Dictionary<string, FilterValue> { [key] = filter };
        Listing[] items =
        [
            Item("1"),
            Item("2", x => (x.PriceUsd, x.PriceGel, x.AreaM2) = (120000, 312000, 80)),
            Item("3", x => x.Attributes = x.Attributes with { PropertyType = "house", Rooms = null, Floor = null }),
            Item("4", x => (x.Attributes, x.Title) = (x.Attributes with { District = "საბურთალო", Rooms = 3 }, "House 100% new")),
            Item("5", x => (x.City, x.AreaM2, x.PriceGel, x.PriceUsd, x.SellerType) = (null, null, null, null, SellerType.Dealer)),
            Item("7", x => x.City = "აბგდევზთიკლმნოპჟრსტუფქღყშჩცძწჭხჯჰ"),
        ];
        await using var db = database.NewContext();
        db.AddRange(items);
        db.Add(Item("6", x => x.Category = Categories.General));
        await db.SaveChangesAsync();

        var found = await db.SearchListings(Categories.RealEstate, null, filters).OrderBy(l => l.ExternalId).Select(l => l.ExternalId).ToListAsync();
        Assert.Equal(items.Where(x => FocusFilters.Matches(x, filters)).Select(x => x.ExternalId), found);
    }

    [Fact]
    public async Task Database_search_can_be_limited_to_a_part_of_the_tree()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        db.AddRange(Item("1", x => x.CategoryCode = "flats"), Item("2", x => x.CategoryCode = "houses"));
        await db.SaveChangesAsync();
        Assert.Equal("1", Assert.Single(await db.SearchListings(Categories.RealEstate, ["flats"], new Dictionary<string, FilterValue>()).ToListAsync()).ExternalId);
    }

    [Fact]
    public void Live_check_reads_similar_listings_and_not_only_the_cheap_ones()
    {
        var filters = new Dictionary<string, FilterValue>
        {
            ["make"] = new() { In = ["Toyota"] }, ["year"] = new() { Min = 2016, Max = 2018 }, ["price"] = new() { Max = 5000 },
            ["city"] = new() { In = ["თბილისი"] }, ["sellerType"] = new() { In = ["private"] },
        };
        var cars = FocusFilters.Similar(Categories.Cars, filters);
        Assert.Equal(["make", "year"], cars.Keys.Order());
        Assert.Equal((2015m, 2019m), (cars["year"].Min!.Value, cars["year"].Max!.Value));
        Assert.Equal(filters["year"], FocusFilters.ForPrice(Categories.Cars, filters)["year"]); // a normal price is for the years that were chosen
        Assert.Equal(["city"], FocusFilters.Similar(Categories.RealEstate, new Dictionary<string, FilterValue> { ["city"] = filters["city"] }).Keys);
    }

    [Fact]
    public async Task Following_the_same_choice_twice_gives_one_target_with_the_default_rule()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        ProductQuery Query(string district) => new("flats", new Dictionary<string, FilterValue> { ["district"] = new() { In = [district] }, ["rooms"] = new() });
        var first = await Follows.AddAsync(db, Query("ვაკე"), "Vake", 60, true, Now, default);
        await db.SaveChangesAsync();
        var again = await Follows.AddAsync(db, Query("ვაკე"), "Other name", 120, false, Now, default);
        await db.SaveChangesAsync();

        Assert.Same(first, again);
        Assert.Equal(("Vake", 120, false, Categories.RealEstate), (again.Name, again.RefreshMinutes, again.AlertsEnabled, again.Category));
        Assert.True(Assert.Single(again.Rules).IsDefault);
        Assert.Null(await Follows.FindAsync(db, Query("საბურთალო"), default));
    }

    /// <summary>The target from before the tree existed is found, so "Watch this" does not make a second one, and ss.ge reads flats only.</summary>
    [Fact]
    public async Task Following_a_choice_that_an_old_target_has_changes_that_target()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        var old = await db.FocusTargets.SingleAsync(t => t.Name == "2-room flats in Vake");
        Assert.Null((await db.FocusTargets.SingleAsync(t => t.Name == "Apple phones")).CategoryCode); // one node would be narrower than what it watches
        var query = new ProductQuery("flats", new Dictionary<string, FilterValue>
        {
            ["city"] = new() { In = ["თბილისი"] }, ["district"] = new() { In = ["ვაკე"] }, ["rooms"] = new() { Min = 2, Max = 2 },
        });
        Assert.Equal(old.Id, (await Follows.FindAsync(db, query, default))?.Id);

        var houses = await Follows.AddAsync(db, query with { CategoryCode = "houses" }, "Houses", 60, true, Now, default);
        Assert.Equal(["house"], houses.Filters["propertyType"].In!);
    }

    [Fact]
    public async Task Prices_and_deals_cannot_be_deleted_with_their_listing()
    {
        await using var db = database.NewContext();
        var item = Item("1", x => x.Snapshots.Add(new() { SeenAt = Now, PriceGel = 1 }));
        db.Add(item);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Listings.Where(l => l.Id == item.Id).ExecuteDeleteAsync());
    }

    /// <summary>Goes back to the version before and up again, so it checks both directions with rows in the tables.</summary>
    [Fact]
    public async Task Upgrade_keeps_the_data_and_fills_the_history()
    {
        const string allLetters = "აბგდევზთიკლმნოპჟრსტუფქღყშჩცძწჭხჯჰ Toyota 2016";
        await using var db = database.NewContext();
        await db.GetService<IMigrator>().MigrateAsync("20261202185939_AddLastMissedOn");
        var rows = $$"""
            insert into sources (code, name, base_url, connector_level, enabled, min_seconds_between_requests, blocked_at, blocked_reason) values
                ('ssge', 'ss.ge', 'x', 2, true, 3, '2026-12-02T20:24:31Z', 'The page says that the site is limiting requests.'),
                ('myauto', 'myauto.ge', 'x', 1, true, 3, '2026-12-02T20:14:00Z', 'Challenge page (HTTP 403).');
            insert into settings (id, data, starter_data_created) values (1, '{"minComparables": 8, "suspiciousBelowPct": 45, "heartbeatHours": 12}', true);
            insert into listings (id, source_code, external_id, url, title, category, deal_type, seller_type, city, area_m2, attributes, first_seen, last_seen,
                                  status, missed_sweeps, price, currency, price_gel, price_usd, promoted)
            values (1, 'ssge', '77', 'x', '{{allLetters}}', 'real_estate', 'Sale', 'Private', 'თბილისი', 50, '{"propertyType": "flat", "district": "ვაკე"}',
                    '2026-12-01T21:00:00Z', '2026-12-02T21:00:00Z', 'Active', 0, 100000, 'USD', 260000, 100000, false);
            insert into listing_snapshots (listing_id, seen_at, reason, status, price, currency, price_gel, price_usd, promoted) values
                (1, '2026-12-01T21:00:00Z', 'First', 'Active', 110000, 'USD', 286000, 110000, false),
                (1, '2026-12-02T21:00:00Z', 'Change', 'Active', 100000, 'USD', 260000, 100000, false);
            insert into collection_runs (kind, source_code, started_at, status, pages_fetched, items_seen, new_count, changed_count, removed_count, complete) values
                ('Focus', 'ssge', '2026-12-02T18:00:00Z', 'Ok', 5, 0, 0, 0, 0, false), ('Focus', 'ssge', '2026-12-02T20:30:00Z', 'Ok', 2, 0, 0, 0, 0, false),
                ('Sweep', 'ssge', '2026-12-02T20:40:00Z', 'Ok', 4, 0, 0, 0, 0, false);
            insert into focus_targets (id, name, category, source_codes, filters, refresh_minutes, alerts_enabled, active, created_at, updated_at)
            values (901, 'Flats', 'real_estate', '{ssge}', '{"propertyType": {"in": ["flat"]} }', 60, true, true, '2026-12-01T20:00:00Z', '2026-12-01T20:00:00Z');
            insert into rules (id, name, match, conditions, channel, enabled, created_at) values (901, 'Old rule', 'All', '[]', 'App', true, '2026-12-01T20:00:00Z');
            insert into deals (listing_id, focus_target_id, rule_id, fired_at, reasons, price, currency, price_gel, status) values
                (1, 901, 901, '2026-12-01T21:00:00Z', '[]', 110000, 'USD', 286000, 'Seen'), (1, 901, 901, '2026-12-02T21:00:00Z', '[]', 100000, 'USD', 260000, 'New');
            insert into product_groups (id, category, key, family_key, ordinal, name, key_attributes) values (1, 'real_estate', 'old', 'old', 0, 'Old group', '{}');
            update listings set group_id = 1;
            insert into listing_valuations (listing_id, verdict, confidence, comparables, market_price_gel, costs_set, net_profit_gel, max_buy_gel, score, warnings, computed_at)
            values (1, 'Buy', 'Low', 13, 1771900, false, 748694, 1771900, 45, '[]', '2026-12-02T21:00:00Z');
            """;
        await db.Database.ExecuteSqlRawAsync(rows.Replace("{", "{{").Replace("}", "}}"));
        await db.Database.MigrateAsync();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        db.ChangeTracker.Clear();

        var item = await db.Listings.Include(l => l.Snapshots).Include(l => l.Versions).SingleAsync();
        Assert.Equal((260000m, 2, "flats"), (item.PriceGel!.Value, item.Snapshots.Count, item.CategoryCode));
        Assert.Equal(SearchText.Of(item), item.SearchText);
        var version = Assert.Single(item.Versions);
        Assert.Equal((allLetters, "flats", item.FirstSeen), (version.Title, version.CategoryCode, version.SeenAt));

        var sources = await db.Sources.ToDictionaryAsync(s => s.Code);
        Assert.Equal((StopKind.RateLimited, true, 10, 60m),
            (sources["ssge"].BlockedKind!.Value, sources["ssge"].RetryAfter > sources["ssge"].BlockedAt, sources["ssge"].DailyPageLimit, sources["ssge"].MinSecondsBetweenRequests));
        Assert.Equal((StopKind.Refused, null, 30, 3m),
            (sources["myauto"].BlockedKind!.Value, sources["myauto"].RetryAfter, sources["myauto"].DailyPageLimit, sources["myauto"].MinSecondsBetweenRequests));
        var settings = (await db.Settings.SingleAsync()).Data;
        Assert.Equal((12, 45m, 12), (settings.MinComparables, settings.SuspiciousBelowPct, settings.HeartbeatHours)); // only the old default is replaced
        Assert.Equal([(2, RunKind.Focus, 5), (3, RunKind.Focus, 2), (3, RunKind.Sweep, 4)], // 00:30 in Tbilisi is the next day
            (await db.SourceUsage.OrderBy(u => u.Day).ThenBy(u => u.Kind).ToListAsync()).Select(u => (u.Day.Day, u.Kind, u.Pages)));

        // What the old rules found is kept, but the customer is not led to it, and the first look with the new rules is silent.
        Assert.Equal([DealStatus.Dismissed, DealStatus.Dismissed], await db.Deals.Select(d => d.Status).ToListAsync());
        Assert.Null((await db.FocusTargets.SingleAsync(t => t.Name == "Flats")).LastEvaluatedAt);

        // No screen may show a profit or a maximum of the old rules, not even until the first calculation. The old advice stays in its history.
        Assert.Equal((0, null), (await db.ListingValuations.CountAsync(), item.GroupId));
        var old = await db.AdviceHistory.SingleAsync();
        Assert.Equal((1, Verdict.Buy, 748694m, 1771900m), (old.RuleVersion, old.Verdict, old.NetProfitGel!.Value, old.MaxBuyGel!.Value));

        var life = await db.Database.SqlQueryRaw<Life>(
            "select first_price_gel, last_price_gel, price_drops, snapshots, days_on_site from analytics.listing_lifetimes").SingleAsync();
        Assert.Equal(new Life { FirstPriceGel = 286000, LastPriceGel = 260000, PriceDrops = 1, Snapshots = 2, DaysOnSite = 1 }, life);
#pragma warning disable EF1002 // names from our own list
        foreach (var view in AnalyticsViews.DayColumns)
            Assert.True(await db.Database.SqlQueryRaw<long>($"select count({view.Value}) as \"Value\" from analytics.{view.Key}").SingleAsync() >= 0);
#pragma warning restore EF1002
    }

    /// <summary>The words are the same as in TitleValues.DealOf. What was stored as an offer is corrected, and the history says so.</summary>
    [Fact]
    public async Task Upgrade_takes_services_and_rentals_out_of_the_offers()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        string[] titles =
        [
            "ცენტრალური გათბობის ქვაბის შეკეთება", "გასაჭიმი ჭერი • ბარისოლის მონტაჟი • საუკეთესო ფასი", "Ремонт холодильников", "ქირავდება ბინა ბათუმში",
            "საწოლი", "შეკეთებული მაცივარი", "კონდიციონერი + მონტაჟი", "კონდიციონერი უფასო მონტაჟი", "Холодильник под ремонт", "იყიდება ან ქირავდება ხარაჩო",
        ];
        Listing Ad(string source, string title) => new()
        {
            SourceCode = source, ExternalId = title, Url = "x", Title = title, Category = Categories.General, CategoryCode = "appliances", DealType = DealType.Sale,
            FirstSeen = Now, LastSeen = Now, Price = 40, Currency = "GEL", PriceGel = 40,
            Versions = [new() { SeenAt = Now, Title = title, Category = Categories.General, CategoryCode = "appliances", DealType = DealType.Sale }],
            Valuation = new() { Verdict = Verdict.NotValued, ComputedAt = Now },
        };
        db.AddRange(titles.Select(t => Ad(SourceCodes.Gancxadebebi, t)).Append(Ad(SourceCodes.MyMarket, titles[0]))); // that site has a field for it
        await db.SaveChangesAsync();
        await db.GetService<IMigrator>().MigrateAsync("20261202210344_WholeMarket");
        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        var after = await db.Listings.Include(l => l.Versions).OrderBy(l => l.Id).ToListAsync();
        Assert.Equal([DealType.Unknown, DealType.Unknown, DealType.Unknown, DealType.Rent, .. Enumerable.Repeat(DealType.Sale, 7)], after.Select(l => l.DealType));
        Assert.All(after, l => Assert.Equal(l.DealType, l.Versions.MaxBy(v => v.Id)!.DealType));
        Assert.Equal([2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1], after.Select(l => l.Versions.Count));
        Assert.Equal(0, await db.ListingValuations.CountAsync()); // so the app calculates with the new rules before it opens
    }

    /// <summary>Until this version only the app read lists, so every listing was last seen in one that nobody had sorted by price.</summary>
    [Fact]
    public async Task Upgrade_for_saved_pages_changes_no_listing()
    {
        await using var db = database.NewContext();
        await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
        db.AddRange(Item("1", x => x.LastSeen = Now.AddDays(-40)), Item("2", x => { x.LastSeen = Now.AddDays(-1); x.Status = ListingStatus.Removed; }));
        await db.SaveChangesAsync();
        Task<List<string>> RowsAsync() => db.Database.SqlQueryRaw<string>("select (to_jsonb(l) - 'saved_at' - 'market_seen_at' - 'market_seen_before')::text as \"Value\" from listings l order by id").ToListAsync();
        var before = await RowsAsync();
        await db.GetService<IMigrator>().MigrateAsync("20261203043802_GoodsAndServices");
        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(before, await RowsAsync());
        var after = await db.Listings.OrderBy(l => l.Id).ToListAsync();
        Assert.Equal([Now.AddDays(-40), Now.AddDays(-1)], after.Select(l => l.MarketSeenAt!.Value));
        Assert.All(after, l => Assert.Equal((null, 0), (l.SavedAt, l.MarketSeenBefore.Length)));
    }

    private sealed record Life
    {
        public decimal FirstPriceGel { get; init; }
        public decimal LastPriceGel { get; init; }
        public long PriceDrops { get; init; }
        public long Snapshots { get; init; }
        public decimal DaysOnSite { get; init; }
    }
}
