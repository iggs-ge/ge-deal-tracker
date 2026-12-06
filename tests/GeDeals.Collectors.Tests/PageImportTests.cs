using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests;

/// <summary>
/// "Save this page" (docs/TECHNICAL.md, section 4.15). The bodies are what the extension really sends for the page fixtures; their cards and all
/// other values here are made up. The network of the harness fails every request, so each test also shows that no site is asked.
/// </summary>
public class PageImportTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Flats = "https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba", Cars = "https://www.myauto.ge/ka/s/iyideba-manqanebi";

    private static Task<PageImportResult> ImportAsync(SiteHarness site, PageImportInputDto input) => site.UseAsync<IPageImportService, PageImportResult>(s => s.ImportAsync(input, default));

    private static async Task<PageImportDto> SaveAsync(SiteHarness site, PageImportInputDto input)
    {
        var page = (await ImportAsync(site, input)).Page!;
        Assert.Empty(site.Sent);
        return page;
    }

    private static PageImportAmountDto Amount(decimal? amount, string currency = "USD", PageImportPer? per = null) => new(amount, currency, per);

    private static PageImportInputDto Page(string url, params PageImportItemDto[] items) => new(url, true, false, items);

    private static PageImportItemDto Flat(int id, decimal price, params PageImportAmountDto[] shown)
    {
        var data = (JsonObject)PageImportBodies.Read("ssge").Items[0].Data!.DeepClone();
        (data["applicationId"], data["price"]!["priceUsd"], data["detailUrl"]) = (id, price, $"bina-{id}");
        return new($"{id}", shown.Length > 0 ? shown : [Amount(price)], data, null);
    }

    private static PageImportItemDto Card(string title, params PageImportAmountDto[] shown) => Card("1", title, new(null, 2016, null, null, null, null, null, null), shown);

    private static PageImportItemDto Card(string id, string title, PageImportFactsDto facts, params PageImportAmountDto[] shown) =>
        new(id, shown.Length > 0 ? shown : [Amount(12000)], null, facts with { Title = title });

    private static async Task<Listing> ListingAsync(SiteHarness site, string id)
    {
        await using var db = site.Db();
        return await db.Listings.Include(l => l.Snapshots.OrderBy(s => s.Id)).Include(l => l.Versions).SingleAsync(l => l.ExternalId == id);
    }

    /// <summary>Every row of every table.</summary>
    private static async Task<SortedDictionary<string, string>> EverythingAsync(SiteHarness site)
    {
        await using var db = site.Db();
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in await db.Database.SqlQueryRaw<string>("select tablename::text as \"Value\" from pg_tables where schemaname = 'public'").ToListAsync())
#pragma warning disable EF1002 // a name from the database itself
            result[table] = (await db.Database.SqlQueryRaw<string>($"select coalesce(string_agg(t::text, E'\\n' order by t::text), '') as \"Value\" from \"{table}\" t").ToListAsync())[0];
#pragma warning restore EF1002
        return result;
    }

    // ---- each site, with what the extension sends ----

    [Theory]
    [InlineData("ssge", "930001", "notInList:1 reload:1")]
    [InlineData("myhome", "940002", "notForSale:1")]
    [InlineData("autopapa", "900001 900002 900003", "noPrice:1")]
    [InlineData("mymarket", "910001 910002", "")]
    [InlineData("myparts", "920001 920002", "")]
    [InlineData("myauto", "950001 950002", "noPrice:1 rate:1 severalPrices:1 unclearPrice:1 unknownModel:1")]
    public async Task What_the_extension_sends_is_stored(string source, string stored, string skipped)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var input = PageImportBodies.Read(source);
        var page = await SaveAsync(site, input);
        Assert.Equal((source, true, stored, skipped), (page.SourceCode, page.Stored,
            string.Join(' ', page.Listings.Select(l => l.ExternalId).Order()), string.Join(' ', page.Skipped.Select(s => $"{s.Key}:{s.Value}"))));
        await using var db = site.Db();
        var listings = await db.Listings.Include(l => l.Snapshots).Include(l => l.Versions).OrderBy(l => l.ExternalId).ToListAsync();
        Assert.Equal(page.Listings.OrderBy(l => l.ExternalId).Select(l => (l.Id!.Value, l.Title, l.Price, l.Currency)), listings.Select(l => (l.Id, l.Title, l.Price!.Value, l.Currency!)));
        Assert.All(listings, l =>
        {
            Assert.Equal((DealType.Sale, ListingStatus.Active, 1, 1), (l.DealType, l.Status, l.Snapshots.Count, l.Versions.Count));
            Assert.Equal((site.Clock.GetUtcNow(), site.Clock.GetUtcNow(), site.Clock.GetUtcNow()), (l.LastSeen, l.SavedAt, l.MarketSeenAt));
            Assert.Contains(input.Items.Single(i => i.Id == l.ExternalId).Shown, a => (a.Amount, a.Currency, a.Per) == (l.Price, l.Currency, null));
        });
    }

    [Fact]
    public async Task Values_of_the_page_are_the_ones_of_the_listing()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await SaveAsync(site, PageImportBodies.Read("ssge"));
        var flat = await ListingAsync(site, "930001");
        Assert.Equal((95000m, "USD", 237500m, 92m, "თბილისი", "flats"), (flat.Price, flat.Currency, flat.PriceGel, flat.AreaM2, flat.City, flat.CategoryCode));
        Assert.Equal("https://home.ss.ge/ka/udzravi-qoneba/iyideba-4-otaxiani-bina-navtlughshi-930001", flat.Url);

        await SaveAsync(site, PageImportBodies.Read("autopapa"));
        var nissan = await ListingAsync(site, "900002");
        Assert.Equal(("Nissan", "Note", 2005, true, true), (nissan.Attributes.Make, nissan.Attributes.Model, nissan.Attributes.Year, nissan.Attributes.CustomsCleared, nissan.Attributes.RightHandDrive));

        var cars = await SaveAsync(site, PageImportBodies.Read("myauto"));
        var prius = await ListingAsync(site, "950001");
        Assert.Equal("Toyota Prius 2016", cars.Listings.Single(l => l.ExternalId == "950001").Name);
        Assert.Equal(("Toyota Prius 2016", "cars", 31500m, "GEL"), (prius.Title, prius.CategoryCode, prius.Price, prius.Currency));
        Assert.Equal(new ListingAttributes
        {
            Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", Mileage = 150000, CustomsCleared = true, RightHandDrive = false,
        }, prius.Attributes);
    }

    // ---- the price ----

    [Theory]
    [InlineData(95000.0, "USD", null, "")]
    [InlineData(95000.4, "USD", null, "")]
    [InlineData(95001.0, "USD", null, "reload")]
    [InlineData(null, "USD", null, "reload")]
    [InlineData(95000.0, "USD", PageImportPer.M2, "reload")]
    [InlineData(95000.0, "USD", PageImportPer.Time, "reload")]
    [InlineData(240000.0, "GEL", null, "")] // 237,500 at the rate of the test: the site has its own
    [InlineData(250000.0, "GEL", null, "reload")]
    public async Task The_visible_card_must_show_the_price_of_the_data(double? shown, string currency, PageImportPer? per, string reason)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var page = await SaveAsync(site, Page(Flats, Flat(1, 95000, Amount((decimal?)shown, currency, per), Amount(1030, per: PageImportPer.M2))));
        Assert.Equal(reason, string.Join(' ', page.Skipped.Keys));
        Assert.Equal(reason == "" ? 95000 : null, page.Listings.SingleOrDefault()?.Price); // the price of the data, never the converted one
    }

    [Fact]
    public async Task A_changed_price_on_the_card_beside_old_data_is_not_stored()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await SaveAsync(site, Page(Flats, Flat(1, 95000)));
        site.Clock.Advance(TimeSpan.FromHours(1));
        var page = await SaveAsync(site, Page(Flats, Flat(1, 95000, Amount(90000))));
        Assert.Equal((false, 1), (page.Stored, page.Skipped["reload"]));
        Assert.Equal((95000m, SiteHarness.Start), ((await ListingAsync(site, "1")).Price!.Value, (await ListingAsync(site, "1")).LastSeen));
    }

    /// <summary>The data is from before a discount. The card shows the new price, and the old one crossed out.</summary>
    [Theory]
    [InlineData(95000, "USD", "")]
    [InlineData(99000, "USD", "reload")]
    [InlineData(99000, "GEL", "reload")]
    public async Task The_old_price_on_a_card_does_not_confirm_old_data(int inData, string shownIn, string reason)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var rate = shownIn == "GEL" ? 2.5m : 1;
        var page = await SaveAsync(site, Page(Flats, Flat(1, inData, Amount(95000 * rate, shownIn), Amount(99000 * rate, shownIn), Amount(1030, per: PageImportPer.M2), Amount(300, per: PageImportPer.Time))));
        Assert.Equal(reason, string.Join(' ', page.Skipped.Keys));
    }

    [Fact]
    public async Task A_card_without_data_on_a_site_that_has_data_needs_a_reload()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var page = await SaveAsync(site, Page(Flats, Flat(1, 95000) with { Data = null }, Flat(2, 95000) with { Data = null, Facts = new("Toyota Prius 2016", 2016, null, null, null, null, null, null) }));
        Assert.Equal((0, 2), (page.Listings.Count, page.Skipped["reload"]));
    }

    [Fact]
    public async Task A_card_without_data_beside_one_that_fits_is_an_advertisement()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var page = await SaveAsync(site, Page(Flats, Flat(1, 95000), Flat(2, 160) with { Data = null }));
        Assert.Equal(("1", "notInList:1"), (string.Join(' ', page.Listings.Select(l => l.ExternalId)), string.Join(' ', page.Skipped.Select(x => $"{x.Key}:{x.Value}"))));
    }

    public static TheoryData<string, PageImportAmountDto[]> UnclearCards() => new()
    {
        { "noPrice", [Amount(1)] },
        { "noPrice", [Amount(950, per: PageImportPer.M2)] },
        { "unclearPrice", [Amount(null)] },
        { "unclearPrice", [Amount(12000), Amount(null)] },
        { "rate", [Amount(12000), Amount(250, "GEL", PageImportPer.Time)] },
        { "severalPrices", [Amount(12000), Amount(11000)] },
        { "severalPrices", [Amount(12000), Amount(30000, "GEL")] },
    };

    [Theory]
    [MemberData(nameof(UnclearCards))]
    public async Task A_card_alone_must_show_exactly_one_price(string reason, PageImportAmountDto[] shown)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var page = await SaveAsync(site, Page(Cars, Card("Toyota Prius 2016", shown)));
        Assert.Equal((0, reason), (page.Listings.Count, Assert.Single(page.Skipped).Key));
    }

    [Fact]
    public async Task A_car_must_have_a_known_model_and_one_year()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await using (var db = site.Db())
        {
            db.AddRange(new CatalogOption { SourceCode = SourceCodes.MyAuto, Category = Categories.Cars, Field = "model", SourceValue = "1", Value = "2008", ParentValue = "Peugeot" },
                new CatalogOption { SourceCode = SourceCodes.MyAuto, Category = Categories.Cars, Field = "model", SourceValue = "2", Value = "Prius", ParentValue = "Toyota" });
            await db.SaveChangesAsync();
        }
        async Task<string> ReadAsync(string title, int? year = null)
        {
            var page = (await ImportAsync(site, new(Cars, false, null, [Card("1", title, new(null, year, null, null, null, null, null, null))]))).Page!;
            return page.Listings.Count == 1 ? page.Listings[0].Title : Assert.Single(page.Skipped).Key;
        }
        Assert.Equal("Toyota Prius 2016", await ReadAsync("Toyota Prius 2016"));
        Assert.Equal("Toyota Prius 2016", await ReadAsync("2016 TOYOTA prius", 2016));
        Assert.Equal("Toyota Prius 2016", await ReadAsync("Toyota Prius", 2016));
        Assert.Equal("Peugeot 2008 2016", await ReadAsync("Peugeot 2008", 2016)); // the model, not the year
        Assert.Equal("Peugeot 2008 2019", await ReadAsync("Peugeot 2008 2019"));
        Assert.Equal("unknownModel", await ReadAsync("Toyota Prius Plus 2016"));
        Assert.Equal("unknownModel", await ReadAsync("Prius", 2016));
        Assert.Equal("unknownModel", await ReadAsync("", 2016));
        Assert.Equal("unreadable", await ReadAsync("Toyota Prius"));
        Assert.Equal("unreadable", await ReadAsync("Toyota Prius 2016", 2017));
        Assert.Equal("unreadable", await ReadAsync("Toyota Prius 2028"));
    }

    // ---- history ----

    [Fact]
    public async Task Saving_the_same_page_again_continues_the_history()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        async Task<PageImportListingDto> SaveAtAsync(double hours, decimal price)
        {
            site.Clock.Advance(SiteHarness.Start.AddHours(hours) - site.Clock.GetUtcNow());
            return Assert.Single((await SaveAsync(site, Page(Flats, Flat(1, price)))).Listings);
        }
        var first = await SaveAtAsync(0, 95000);
        Assert.Equal((PageImportState.New, null), (first.State, first.OldPrice));
        Assert.Equal(first with { State = PageImportState.Unchanged, Counts = new("1", true, SiteHarness.Start.AddHours(1)) }, await SaveAtAsync(1, 95000));
        Assert.Single((await ListingAsync(site, "1")).Snapshots);
        Assert.Equal(SiteHarness.Start.AddHours(1), (await ListingAsync(site, "1")).LastSeen);
        Assert.Equal(first with { State = PageImportState.Changed, Price = 90000, OldPrice = 95000, OldCurrency = "USD", Counts = new("1", true, SiteHarness.Start.AddHours(2)) }, await SaveAtAsync(2, 90000));
        await SaveAtAsync(27, 90000);
        var listing = await ListingAsync(site, "1");
        Assert.Equal([SnapshotReason.First, SnapshotReason.Change, SnapshotReason.Heartbeat], listing.Snapshots.Select(s => s.Reason));
        Assert.Equal((SiteHarness.Start, SiteHarness.Start.AddHours(27), 1), (listing.FirstSeen, listing.LastSeen, listing.Versions.Count));
    }

    [Fact]
    public async Task One_listing_twice_in_a_body_is_stored_once()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        Assert.Equal(95000, Assert.Single((await SaveAsync(site, Page(Flats, Flat(1, 95000), Flat(1, 80000)))).Listings).Price);
    }

    [Fact]
    public async Task A_collected_car_continues_and_a_card_empties_nothing()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        site.Answer = _ => SiteHarness.Ok(SiteHarness.CarPage(1, 1, 1, new Car(950001, 12000)));
        await site.FocusAsync(await site.ToyotaAsync());
        var before = await ListingAsync(site, "950001");
        site.Sent.Clear();
        site.Answer = _ => throw new InvalidOperationException("No request expected.");
        site.Clock.Advance(TimeSpan.FromHours(1));

        // The card has another currency, and nothing but the year.
        var page = await SaveAsync(site, Page(Cars, Card("950001", $"{before.Attributes.Make} {before.Attributes.Model}", new(null, before.Attributes.Year, null, null, null, null, null, null), Amount(30200, "GEL"))));
        Assert.Equal((before.Id, PageImportState.Unchanged, 12000m, "USD"), (page.Listings[0].Id, page.Listings[0].State, page.Listings[0].Price, page.Listings[0].Currency));
        var after = await ListingAsync(site, "950001");
        Assert.Equal((before.Attributes, before.Title, before.City, before.SellerType, before.Views, before.Url, before.SitePostedDate, before.SiteOrderDate),
            (after.Attributes, after.Title, after.City, after.SellerType, after.Views, after.Url, after.SitePostedDate, after.SiteOrderDate));
        Assert.Equal((1, 1, SiteHarness.Start.AddHours(1)), (after.Versions.Count, after.Snapshots.Count, after.SavedAt));

        Assert.Equal(PageImportState.Changed, (await SaveAsync(site, Page(Cars, Card("950001", "Toyota Prius", new(null, before.Attributes.Year, null, null, null, null, null, null), Amount(28000, "GEL"))))).Listings[0].State);
    }

    [Fact]
    public async Task Only_the_first_look_changes_nothing()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await SaveAsync(site, Page(Flats, Flat(930001, 99000)));
        foreach (var source in new[] { "ssge", "myhome", "autopapa", "mymarket", "myparts", "myauto" })
        {
            var before = await EverythingAsync(site);
            var look = await SaveAsync(site, PageImportBodies.Read(source, store: false, pricePage: null));
            Assert.False(look.Stored);
            Assert.Equal(before, await EverythingAsync(site));
            var saved = await SaveAsync(site, PageImportBodies.Read(source));
            Assert.All(look.Listings, l => Assert.Equal(l.State != PageImportState.New, l.Counts.Counts)); // as it is before the save
            Assert.Equal(look.Listings.Select(l => l with { Counts = null! }), saved.Listings.Select(l => l with { Id = l.State == PageImportState.New ? null : l.Id, Counts = null! })); // what was shown is what is stored
            Assert.Equal(look.Skipped, saved.Skipped);
        }
    }

    [Fact]
    public async Task Other_listings_and_the_reading_of_the_site_are_not_touched()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await using (var db = site.Db())
        {
            await db.Sources.ExecuteUpdateAsync(x => x.SetProperty(s => s.BlockedAt, SiteHarness.Start.AddDays(-1)).SetProperty(s => s.BlockedReason, "Challenge page (HTTP 403)."));
            db.Add(new Listing
            {
                SourceCode = SourceCodes.SsGe, ExternalId = "7", Url = "x", Title = "x", Category = Categories.RealEstate, CategoryCode = "flats", DealType = DealType.Sale,
                MissedSweeps = 1, FirstSeen = SiteHarness.Start.AddDays(-9), LastSeen = SiteHarness.Start.AddDays(-9),
            });
            await db.SaveChangesAsync();
        }
        var before = await EverythingAsync(site);
        await SaveAsync(site, Page(Flats, Flat(1, 95000)));
        await SaveAsync(site, Page(Flats, Flat(1, 95000)));
        var after = await EverythingAsync(site);
        Assert.Equal(["catalog_options", "collection_runs", "listing_snapshots", "listing_versions", "listings"], after.Keys.Where(t => after[t] != before[t]).Except(["source_categories"]));
        Assert.Contains(before["listings"], after["listings"].Split('\n')); // the other one, to the last letter
        Assert.All(await site.RunsAsync(), r => Assert.Equal((RunKind.Import, RunStatus.Ok, 0, 1, false), (r.Kind, r.Status, r.PagesFetched, r.ItemsSeen, r.Complete)));
    }

    // ---- a page that was sorted by price ----

    [Fact]
    public async Task A_page_by_price_says_nothing_about_the_normal_price()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        await SaveAsync(site, Page(Flats, Flat(1, 95000)));
        site.Clock.Advance(TimeSpan.FromDays(1));
        await SaveAsync(site, Page(Flats, Flat(1, 95000), Flat(2, 90000)) with { PricePage = true });
        Assert.Equal((SiteHarness.Start, SiteHarness.Start.AddDays(1)), ((await ListingAsync(site, "1")).MarketSeenAt, (await ListingAsync(site, "1")).SavedAt));
        Assert.Null((await ListingAsync(site, "2")).MarketSeenAt);
    }

    private static Task<PageImportTakenBack> TakeBackAsync(SiteHarness site, params IEnumerable<PageImportCountDto> counts) => site.UseAsync<IPageImportService, PageImportTakenBack>(s =>
        s.TakeBackAsync(new(Flats, [.. counts.Where(c => c.SavedAt is not null).Select(c => new PageImportTakeBackItemDto(c.ExternalId, c.SavedAt!.Value))]), default));

    [Fact]
    public async Task A_wrong_no_can_be_taken_back_save_by_save()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        async Task<IReadOnlyList<PageImportCountDto>> SaveNowAsync(bool pricePage, params int[] ids)
        {
            site.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromTicks(7)); // a clock is finer than the database
            return [.. (await SaveAsync(site, Page(Flats, [.. ids.Select(id => Flat(id, 95000))]) with { PricePage = pricePage })).Listings.Select(l => l.Counts)];
        }
        var first = (await SaveNowAsync(false, 1)).Single();
        Assert.True(first.Counts);
        var wrong = await SaveNowAsync(false, 1, 2);
        var again = await SaveNowAsync(false, 1, 2);
        var other = (await SaveNowAsync(false, 3)).Single();

        // "Yes" changes nothing about the saves before, and says so.
        var yes = await SaveNowAsync(true, 1, 2, 3, 4);
        Assert.Equal([.. again, other, new("4", false, null)], yes);

        var one = await TakeBackAsync(site, again);
        Assert.Equal(wrong.OrderBy(c => c.ExternalId), one.Counts.OrderBy(c => c.ExternalId));
        Assert.Equal("real_estate", Assert.Single(one.Categories));
        Assert.Empty((await TakeBackAsync(site, again)).Categories); // twice is once
        var two = await TakeBackAsync(site, wrong);
        Assert.Equal([first, new("2", false, null)], two.Counts.OrderBy(c => c.ExternalId));
        Assert.Null((await ListingAsync(site, "2")).MarketSeenAt);
        Assert.Equal(other.SavedAt, (await ListingAsync(site, "3")).MarketSeenAt);
        Assert.Single((await ListingAsync(site, "2")).Snapshots); // the listing and its history stay
    }

    [Fact]
    public async Task What_the_app_saw_later_by_itself_is_not_taken_back()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var saved = (await SaveAsync(site, Page(Flats, Flat(1, 95000)))).Listings.Single().Counts;
        var later = SiteHarness.Start.AddDays(1);
        await using (var db = site.Db())
        {
            ListingIngestor.MarkSeen(await db.Listings.SingleAsync(), later);
            await db.SaveChangesAsync();
        }
        var answer = await TakeBackAsync(site, saved, saved with { SavedAt = later });
        Assert.Empty(answer.Categories);
        Assert.Equal([new("1", true, null)], answer.Counts);
        Assert.Equal(later, (await ListingAsync(site, "1")).MarketSeenAt);
    }

    /// <summary>The only protection on a site whose address of a sorted page is unknown.</summary>
    [Fact]
    public async Task Rising_prices_are_seen_although_the_customer_said_no()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var page = await SaveAsync(site, Page(Flats, [.. Enumerable.Range(1, 7).Select(i => Flat(i, 90000 + 1000 * i))]));
        Assert.Equal((7, true, true), (page.Listings.Count, page.PricePage, page.PricePageDetected));
        await using var db = site.Db();
        Assert.All(await db.Listings.ToListAsync(), l => Assert.Null(l.MarketSeenAt));
    }

    [Fact]
    public async Task The_customer_must_answer_unless_the_app_saw_it()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var ordinary = Page(Flats, Flat(1, 95000)) with { PricePage = null };
        Assert.Equal(PageImportProblem.NotAnswered, (await ImportAsync(site, ordinary)).Problem);
        // A "no" does not help against what the app sees.
        foreach (var answer in new bool?[] { null, false })
        {
            var page = await SaveAsync(site, ordinary with { Url = Flats + "?priceTo=50000", PricePage = answer });
            Assert.Equal((true, true), (page.PricePage, page.PricePageDetected));
        }
        Assert.Null((await ListingAsync(site, "1")).MarketSeenAt);
    }

    [Theory]
    [InlineData("?priceTo=50000", true)]
    [InlineData("?PriceFrom=&PriceTo=", false)]
    [InlineData("?sort=price_asc", true)]
    [InlineData("?order=price", true)]
    [InlineData("?order=date_desc&page=2", false)]
    [InlineData("?SortID=3", true)]
    [InlineData("?SortID=1", false)]
    [InlineData("?cityIdList=95&order=1", false)]
    [InlineData("?discount=1", true)]
    [InlineData("?a&&=&%", false)]
    [InlineData("", false)]
    public void The_address_can_say_it(string query, bool expected) => Assert.Equal(expected, PageImporter.IsPriceAddress(Flats + query));

    [Fact]
    public void The_order_of_the_prices_can_say_it()
    {
        Assert.True(PageImporter.IsPriceOrder([1, 2, 3, 3, 4, 5, 6]));
        Assert.True(PageImporter.IsPriceOrder([6, 5, 4, 3, 2, 1]));
        Assert.True(PageImporter.IsPriceOrder([90, 1, 2, 3, 4, 5, 6])); // a paid ad first
        Assert.False(PageImporter.IsPriceOrder([1, 2, 3, 4, 5])); // too few to say
        Assert.False(PageImporter.IsPriceOrder([7, 7, 7, 7, 7, 7, 7, 7]));
        Assert.False(PageImporter.IsPriceOrder([5, 3, 8, 2, 9, 4, 7]));
        Assert.False(PageImporter.IsPriceOrder([]));
        var random = new Random(1);
        Assert.InRange(Enumerable.Range(0, 1000).Count(_ => PageImporter.IsPriceOrder([.. Enumerable.Range(0, 20).Select(_ => (decimal)random.Next(1000, 100000))])), 0, 10);
    }

    // ---- hostile and personal content ----

    /// <summary>The extension does not send these. The app removes them as if it did.</summary>
    [Fact]
    public async Task Personal_data_in_a_body_is_kept_nowhere()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        foreach (var source in new[] { "ssge", "myhome", "autopapa", "mymarket", "myparts", "myauto" })
        {
            var input = PageImportBodies.Read(source);
            foreach (var item in input.Items.Where(i => i.Data is not null))
                Poison(item.Data!);
            var items = input.Items.Select(i => i.Facts is null ? i : i with { Facts = i.Facts with { Title = i.Facts.Title + " 599 00 11 22" } }).Concat(input.Items);
            await SaveAsync(site, input with { Items = [.. source == "myauto" ? items : input.Items] });
        }
        var everything = string.Join('\n', (await EverythingAsync(site)).Values);
        foreach (var secret in new[] { "SECRET", "599 00", "599001122", "598", "@" })
            Assert.DoesNotContain(secret, everything);
        Assert.False(Directory.Exists(site.RawFolder) && Directory.EnumerateFiles(site.RawFolder, "*", SearchOption.AllDirectories).Any());

        static void Poison(JsonNode node)
        {
            if (node is JsonArray list)
                foreach (var child in list.OfType<JsonNode>())
                    Poison(child);
            if (node is not JsonObject item)
                return;
            foreach (var name in item.Select(p => p.Key).ToList())
                if (name.Contains("title", StringComparison.OrdinalIgnoreCase) && item[name] is JsonValue text)
                    item[name] = text + " 599 00 11 22";
                else if (item[name] is { } child and not JsonValue)
                    Poison(child);
            foreach (var name in new[] { "userName", "client_name", "phone", "phones", "description", "descr", "image", "_sellerType", "_slug", "street", "owner" })
                item[name] = new JsonArray("SECRET 598-76-54-32 secret@example.test");
        }
    }

    [Fact]
    public async Task Data_that_does_not_fit_is_left_out_and_the_rest_is_stored()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        PageImportItemDto Changed(int id, Action<JsonObject> change)
        {
            var flat = Flat(id, 95000);
            change(flat.Data!);
            return flat;
        }
        var page = await SaveAsync(site, Page(Flats, Flat(1, 95000),
            Changed(2, d => d["applicationId"] = 1), // the data of another listing
            Changed(3, d => d["price"] = "x"),
            Changed(4, d => d["address"] = new JsonArray()),
            Changed(5, d => d["orderDate"] = "never"),
            Changed(6, d => d["price"]!["priceUsd"] = 1e28),
            Changed(7, d => { foreach (var name in d.Select(p => p.Key).ToList()) d[name] = null; }),
            Changed(8, d => d["dealType"] = 1),
            Changed(9, d => d["address"]!["cityTitle"] = "Tbilisi")));
        Assert.Contains(page.Listings, l => l.ExternalId == "1");
        Assert.Equal(9, page.Listings.Count + page.Skipped.Values.Sum());
        Assert.DoesNotContain(page.Listings, l => l.ExternalId is "2" or "3" or "6" or "7" or "8");
        Assert.All(page.Listings, l => Assert.Equal((95000m, "USD"), (l.Price, l.Currency)));
    }

    [Fact]
    public async Task A_page_in_another_language_is_not_stored()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var flat = Flat(1, 95000);
        foreach (var name in new[] { "cityTitle", "districtTitle", "subdistrictTitle" })
            flat.Data!["address"]![name] = "Tbilisi";
        Assert.Equal("otherLanguage", Assert.Single((await SaveAsync(site, Page(Flats, flat))).Skipped).Key);
    }

    [Theory]
    [InlineData("https://evil.example/ge/toyota/4runner/900001")]
    [InlineData("https://autopapa.ge.evil.example/900001")]
    [InlineData("https://autopapa.ge/ge/x/1#/900001")]
    [InlineData("https://autopapa.ge/../../900001?x=/900001")]
    [InlineData("javascript:alert(1)//900001")]
    [InlineData("https://autopapa.ge/ge/toyota/4runner/900002")]
    public async Task A_link_to_another_place_is_not_stored(string url)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        var item = PageImportBodies.Read("autopapa").Items[0];
        item.Data!["url"] = url;
        var page = await SaveAsync(site, Page("https://autopapa.ge/ge/usd/search", item));
        Assert.Equal("unreadable", Assert.Single(page.Skipped).Key);
    }

    [Theory]
    [InlineData("https://home.ss.ge/ka", "ssge")]
    [InlineData("https://ss.ge/ka", "ssge")]
    [InlineData("https://www.myauto.ge", "myauto")]
    [InlineData("https://WWW.MYHOME.GE/", "myhome")]
    [InlineData("http://home.ss.ge/ka", null)]
    [InlineData("https://home.ss.ge:8443/ka", null)]
    [InlineData("https://notss.ge/", null)]
    [InlineData("https://ss.ge.evil.example/", null)]
    [InlineData("https://ss.ge@evil.example/", null)]
    [InlineData("https://gancxadebebi.ge/", null)] // the app reads it by itself
    [InlineData("/ka", null)]
    [InlineData("", null)]
    public async Task The_address_decides_the_site(string url, string? source)
    {
        await using var site = await SiteHarness.CreateAsync(database);
        Assert.Equal(source, await site.UseAsync<IPageImportService, string?>(s => Task.FromResult(s.SourceOf(url))));
    }

    [Fact]
    public async Task Without_a_rate_nothing_is_stored()
    {
        await using var site = await SiteHarness.CreateAsync(database, withRates: false);
        Assert.Equal(PageImportProblem.NoRate, (await ImportAsync(site, PageImportBodies.Read("ssge"))).Problem);
        Assert.Empty(await site.RunsAsync());
    }

    /// <summary>One of them stores, the other one says "try again" or continues its history. Never two listings.</summary>
    [Fact]
    public async Task Two_saves_at_once_store_one_listing()
    {
        await using var site = await SiteHarness.CreateAsync(database);
        for (var i = 1; i <= 5; i++)
        {
            var id = i;
            var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => ImportAsync(site, Page(Flats, Flat(id, 95000))))));
            Assert.Contains(results, r => r.Page is not null);
            Assert.All(results, r => Assert.True(r.Page is not null || r.Problem == PageImportProblem.Busy));
            Assert.Single((await ListingAsync(site, $"{id}")).Snapshots);
        }
    }
}
