using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Sources found for v0.5 (docs/research/new-sources.md). The fixtures keep the structure of real pages; ids, phones and descriptions are made up.</summary>
public class NewSourceTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly GancxadebebiConnector Gancxadebebi = new(new JumpClock(Start));

    private static Dictionary<string, ListingDraft> Read(ISiteConnector connector, string fixture) =>
        connector.ReadList(Fixture(fixture)).Items.Select(i => connector.Normalize(i, new SiteCatalog())).OfType<ListingDraft>().ToDictionary(d => d.ExternalId);

    private static string Url(ISiteConnector connector, string? category, int page) =>
        connector.ListRequest(new ListQuery(Categories.General, new Dictionary<string, FilterValue>(), page, new SiteCatalog(), category)).RequestUri!.AbsoluteUri;

    private static string CarUrl(Dictionary<string, FilterValue> filters)
    {
        var connector = new AutoPapaConnector();
        var catalog = new SiteCatalog();
        foreach (var option in connector.BuiltInOptions)
            catalog.AddBuiltIn(option);
        return Uri.UnescapeDataString(connector.ListRequest(new ListQuery(Categories.Cars, filters, 1, catalog, "cars")).RequestUri!.AbsoluteUri);
    }

    private static FilterValue In(params string[] values) => new() { In = values };

    /// <summary>Only this site, after the first start.</summary>
    private static async Task UseAsync(SiteHarness harness, string code)
    {
        await harness.OnlyAsync(code);
        await harness.CallAsync(async s => { await s.RefreshCatalogAsync(default); return new CollectionResult([], 0, 0, 0); });
    }

    [Fact]
    public void Autopapa_cars_are_read()
    {
        var page = new AutoPapaConnector().ReadList(Fixture("autopapa-list.html"));
        Assert.Equal((4, 1611, 16106), (page.Items.Count, page.TotalPages, page.TotalCount));
        var cars = Read(new AutoPapaConnector(), "autopapa-list.html");
        var car = cars["900001"];
        Assert.Equal(("Toyota 4runner 2023", "https://autopapa.ge/ge/toyota/4runner/900001", Categories.Cars, DealType.Sale, "რუსთავი"),
            (car.Title, car.Url, car.Category, car.DealType, car.City));
        Assert.Equal((38000m, "USD", SellerType.Unknown, false), (car.Price, car.Currency, car.SellerType, car.Promoted));
        Assert.Equal(new ListingAttributes
        {
            Make = "Toyota", Model = "4runner", Year = 2023, Engine = 4m, Fuel = "petrol", Gearbox = "automatic", Mileage = 12800, CustomsCleared = false, RightHandDrive = false,
        }, car.Attributes);
        Assert.False(cars["900003"].Attributes.CustomsCleared);
        Assert.Equal("hybrid", cars["900003"].Attributes.Fuel);
        Assert.Equal((null, null, true), (cars["900004"].Price, cars["900004"].Currency, cars["900004"].Promoted)); // the price is negotiable; "TOP 20"
        Assert.Equal("https://autopapa.ge/ge/usd/search?order=date_desc&page=3&s%5Bcountry_id%5D=2", Url(new AutoPapaConnector(), "cars", 3));
    }

    /// <summary>Right-hand cars usually sell for less, so the side is a part of the kind (GroupingTests).</summary>
    [Fact]
    public void The_side_of_the_steering_wheel_is_always_known()
    {
        var connector = new AutoPapaConnector();
        var items = connector.ReadList(Fixture("autopapa-list.html")).Items;
        Assert.Equal([false, true, false, false], items.Select(i => connector.Normalize(i, new SiteCatalog())!.Attributes.RightHandDrive));
        var cleared = connector.ReadList(Fixture("autopapa-list.html").Replace("მარჯვენა", "მარცხენა")).Items[1];
        Assert.True(connector.Normalize(cleared, new SiteCatalog())!.Attributes.CustomsCleared);
        // A page that no longer says the side is an error, and not a page of left-hand cars.
        Assert.All(connector.ReadList(Fixture("autopapa-list.html").Replace("title=\"საჭე\"", "")).Items,
            i => Assert.Throws<FormatException>(() => connector.Normalize(i, new SiteCatalog())));

        var myauto = new MyAutoConnector();
        var car = (JsonObject)myauto.ReadList(CarPage(1, 1, 1, new Car(1))).Items.Single().DeepClone();
        Assert.False(myauto.Normalize(car, new SiteCatalog())!.Attributes.RightHandDrive);
        car["right_wheel"] = true;
        Assert.True(myauto.Normalize(car, new SiteCatalog())!.Attributes.RightHandDrive);
        car.Remove("right_wheel");
        Assert.Throws<FormatException>(() => myauto.Normalize(car, new SiteCatalog()));
    }

    [Fact]
    public void A_car_that_is_twice_on_a_page_is_read_once()
    {
        var html = Fixture("autopapa-list.html");
        var card = Regex.Match(html, "<article.*?</article>", RegexOptions.Singleline).Value;
        Assert.Equal(4, new AutoPapaConnector().ReadList(html.Replace(card, card + card)).Items.Count);
    }

    /// <summary>The address was tried on 2026-12-03: 19 cars, all of them a Toyota Prius of these years.</summary>
    [Fact]
    public void Autopapa_is_asked_for_the_chosen_car()
    {
        const string all = "https://autopapa.ge/ge/usd/search?order=date_desc&page=1&s[country_id]=2", toyota = all + "&s[brand_id][]=69";
        Assert.Equal(all, CarUrl([]));
        Assert.Equal(toyota, CarUrl(new() { ["make"] = In("Toyota") }));
        Assert.Equal(toyota + "&s[model_id][]=1590&s[year_from]=2015&s[year_to]=2018",
            CarUrl(new() { ["make"] = In("Toyota"), ["model"] = In("Prius"), ["year"] = new() { Min = 2015, Max = 2018 } }));
        Assert.Equal(toyota + "&s[model_id][]=1595&s[year_from]=2015&s[year_to]=0", // 0 is "any" in the form of the site
            CarUrl(new() { ["make"] = In("Toyota"), ["model"] = In("RAV 4"), ["year"] = new() { Min = 2015 } }));
        // Only one value was tried. More than one, or one without a known id, is left to our own filter.
        Assert.Equal(toyota, CarUrl(new() { ["make"] = In("Toyota"), ["model"] = In("Prius", "Aqua") }));
        Assert.Equal(toyota, CarUrl(new() { ["make"] = In("Toyota"), ["model"] = In("Nobody") }));
        Assert.Equal(all, CarUrl(new() { ["make"] = In("Toyota", "Lexus") }));
        Assert.Equal(all, CarUrl(new() { ["make"] = In("Nobody") }));
    }

    [Fact]
    public async Task A_live_check_of_one_model_reads_that_model_until_the_end()
    {
        await using var harness = await CreateAsync(database);
        await UseAsync(harness, SourceCodes.AutoPapa);
        // A made-up site of 2 pages with the Prius and 1,611 with everything else, like the real one.
        harness.Answer = r =>
        {
            var prius = Uri.UnescapeDataString(r.Url).Contains("s[brand_id][]=69&s[model_id][]=1590&s[year_from]=2014&s[year_to]=2019");
            var page = int.Parse(Regex.Match(r.Url, @"[?&]page=(\d+)").Groups[1].Value);
            var html = Fixture("autopapa-list.html").Replace("90000", (9000 + page).ToString()).Replace("მარჯვენა", "მარცხენა");
            return Ok(prius ? Regex.Replace(html, "4runner|Note|Highlander", "Prius").Replace("Nissan", "Toyota").Replace("\"2005\"", "\"2016\"")
                .Replace("\"2021\"", "\"2016\"").Replace("\"2023\"", "\"2016\"").Replace("\"2025\"", "\"2016\"").Replace("1611", "2").Replace(">3<", ">2<") : html);
        };
        var filters = new Dictionary<string, FilterValue> { ["make"] = In("Toyota"), ["model"] = In("Prius"), ["year"] = new() { Min = 2015, Max = 2018 } };
        int id;
        await using (var db = harness.Db())
        {
            var check = new LiveCheck
            {
                Name = "test", CategoryCode = "cars", Filters = filters, Keep = KeepMode.Once, Status = LiveCheckStatus.Queued,
                SourceCodes = [SourceCodes.AutoPapa], PagesPlanned = 10, CreatedAt = Start,
            };
            db.Add(check);
            await db.SaveChangesAsync();
            id = check.Id;
        }
        await harness.UseAsync<ILiveCheckService, CollectionResult>(s => s.RunAsync(id, default));
        await using var after = harness.Db();
        var done = await after.LiveChecks.SingleAsync();
        Assert.Equal((LiveCheckStatus.Done, null, 2, 8), (done.Status, done.Problem, done.PagesRead, done.ListingsRead));
        Assert.All(await after.LiveCheckListings.ToListAsync(), l => Assert.Equal("Prius", l.Data!.Attributes.Model));
    }

    [Fact]
    public void Gancxadebebi_goods_are_read_and_old_ones_are_not()
    {
        var goods = Read(Gancxadebebi, "gancxadebebi-list.html");
        Assert.Equal(["900001", "900002", "900003", "900005"], goods.Keys.Order()); // 900004 is from May 2025: no market price
        var phone = goods["900001"];
        Assert.Equal(("iPhone 14 Pro 256GB", 1900m, "GEL", null), (phone.Title, phone.Price, phone.Currency, phone.City));
        Assert.EndsWith("/iPhone-14-Pro-256GB-GEO900001", phone.Url);
        Assert.Equal(new DateTimeOffset(2026, 11, 18, 20, 0, 0, TimeSpan.Zero), phone.SiteOrderDate);
        Assert.Null(phone.Attributes.Condition); // the list does not say it, so it is never mixed with used goods
        Assert.Equal((600m, "USD", "თბილისი"), (goods["900002"].Price, goods["900002"].Currency, goods["900002"].City)); // what the seller typed, not the converted amount
        Assert.Null(goods["900003"].Price); // "1"
        Assert.Null(goods["900003"].City); // a region
        Assert.Null(goods["900005"].Price);
    }

    /// <summary>The site has services and rentals among its goods. Titles with a place in the list were seen there on 2026-12-03.</summary>
    [Theory]
    [InlineData("ცენტრალური გათბობის ქვაბის შეკეთება", DealType.Unknown)]
    [InlineData("გათბობის ქვაბების ჩაბარება [...]", DealType.Unknown)]
    [InlineData("გასაჭიმი ჭერი • ბარისოლის მონტაჟი • საუკეთესო ფასი", DealType.Unknown)]
    [InlineData("სარეცხის მანქანის და საშრობის შეკეთება", DealType.Unknown)]
    [InlineData("ქირავდება ბინა ბათუმში", DealType.Rent)]
    [InlineData("Ремонт холодильников", DealType.Unknown)]
    [InlineData("Сдается мастерская", DealType.Rent)]
    [InlineData("საწოლი", DealType.Sale)]
    [InlineData("იყიდება საყოფაცხოვრებო ტექნიკა", DealType.Sale)]
    [InlineData("საძინებელი გარნიტური • დამზადებულია იტალიაში", DealType.Sale)]
    [InlineData("შეკეთებული მაცივარი", DealType.Sale)]
    [InlineData("კონდიციონერი უფასო მონტაჟი", DealType.Sale)] // a thing with a service
    [InlineData("კონდიციონერი + მონტაჟი", DealType.Sale)]
    [InlineData("იყიდება ან ქირავდება ხარაჩო", DealType.Sale)]
    [InlineData("Холодильник под ремонт", DealType.Sale)]
    public void Gancxadebebi_services_and_rentals_are_no_offers(string title, DealType expected)
    {
        var page = Gancxadebebi.ReadList(Fixture("gancxadebebi-list.html").Replace("iPhone 14 Pro 256GB", title));
        Assert.Equal(expected, Gancxadebebi.Normalize(page.Items[0], new SiteCatalog())!.DealType);
    }

    [Fact]
    public void Nothing_personal_is_kept()
    {
        var autopapa = JsonSerializer.Serialize(new AutoPapaConnector().ReadList(Fixture("autopapa-list.html")).Items);
        Assert.DoesNotContain("500000001", autopapa);
        Assert.DoesNotContain("500 00", autopapa);
        var html = Fixture("gancxadebebi-list.html").Replace("iPhone 14 Pro 256GB", "iPhone 599 00 00 02").Replace("iPhone-14-Pro-256GB", "iPhone-599-00-00-02");
        var page = Gancxadebebi.ReadList(html);
        Assert.DoesNotContain("made-up", JsonSerializer.Serialize(page.Items));
        var draft = Gancxadebebi.Normalize(page.Items[0], new SiteCatalog())!;
        Assert.Equal("iPhone [...]", draft.Title);
        Assert.DoesNotContain("599", draft.Url);
        Assert.EndsWith("GEO900001", draft.Url);
        Assert.DoesNotContain("599", JsonSerializer.Serialize(page.Items));
    }

    [Fact]
    public void Gancxadebebi_ends_at_the_page_where_the_ads_are_old()
    {
        var html = Fixture("gancxadebebi-list.html");
        Assert.Equal((3, 65), (Gancxadebebi.ReadList(html).TotalPages, Gancxadebebi.ReadList(html).TotalCount));
        var old = html.Replace("დეკემბერი 01, 2026", "დეკემბერი 01, 2025").Replace("განცხადებები 1 - 30", "განცხადებები 31 - 60");
        Assert.Equal(2, Gancxadebebi.ReadList(old).TotalPages);
    }

    [Fact]
    public void Pages_that_look_different_are_an_error_and_not_an_empty_result()
    {
        Assert.ThrowsAny<FormatException>(() => new AutoPapaConnector().ReadList("<html>something else</html>"));
        Assert.ThrowsAny<FormatException>(() => Gancxadebebi.ReadList("<html>something else</html>"));
    }

    [Fact]
    public void Categories_have_a_place_and_the_address_of_the_site()
    {
        var categories = Gancxadebebi.BuiltInCategories.ToList();
        var nodes = CategorySeed.Flatten().Select(n => (string?)n.Seed.Code).ToHashSet();
        Assert.All(categories, c => Assert.Contains(c.Place, nodes));
        Assert.Equal(categories.Count, categories.DistinctBy(c => c.Id).Count());
        Assert.Equal("furniture", categories.Single(c => c.Id == "104").Place);
        Assert.DoesNotContain(categories, c => c.Place is "cars" or "flats"); // the list has no year and no area
        Assert.DoesNotContain(categories, c => c.Id == "112"); // "I buy"
        const string furniture = "https://gancxadebebi.ge/ka/განცხადებები/სახლი-ბაღი-8/ავეჯი-104";
        Assert.Equal(furniture, Uri.UnescapeDataString(Url(Gancxadebebi, "104", 1)));
        Assert.Equal(furniture + "?page=2", Uri.UnescapeDataString(Url(Gancxadebebi, "104", 2)));
    }

    [Fact]
    public async Task They_say_honestly_who_reads_and_are_read_category_by_category()
    {
        await using var harness = await CreateAsync(database);
        await UseAsync(harness, SourceCodes.Gancxadebebi);
        harness.Answer = _ => Ok(Fixture("gancxadebebi-list.html").Replace("სულ 65", "სულ 5"));
        var run = await harness.RotateAsync();
        Assert.Equal((RunStatus.Ok, 1, 4), (run.Status, run.PagesFetched, run.NewCount));
        Assert.Equal("PersonalPriceReader/1.0", harness.Sent[0].Message.Headers.UserAgent.ToString());
        await using var db = harness.Db();
        Assert.All(await db.Listings.ToListAsync(), l => Assert.Equal(run.CategoryCode, l.CategoryCode));
        await harness.RotateAsync();
        Assert.NotEqual(harness.Sent[0].Url, harness.Sent[1].Url);
    }

    [Fact]
    public async Task Autopapa_is_stored_as_cars()
    {
        await using var harness = await CreateAsync(database);
        await UseAsync(harness, SourceCodes.AutoPapa);
        harness.Answer = _ => Ok(Fixture("autopapa-list.html").Replace(">1611<", ">1<").Replace("page=1611", "page=1").Replace("page=3", "page=1").Replace(">3<", ">1<"));
        var run = await harness.RotateAsync();
        Assert.Equal((RunStatus.Ok, 4, "cars"), (run.Status, run.NewCount, run.CategoryCode));
        Assert.Equal("PersonalPriceReader/1.0", harness.Sent[0].Message.Headers.UserAgent.ToString());
        await using var db = harness.Db();
        var cars = await db.Listings.Where(l => l.Category == Categories.Cars && l.SourceCode == SourceCodes.AutoPapa).ToListAsync();
        Assert.Equal((4, "Nissan"), (cars.Count, Assert.Single(cars, c => c.Attributes.RightHandDrive is true).Attributes.Make));
    }

    /// <summary>"Apple phones" from before the common tree.</summary>
    [Fact]
    public async Task An_old_target_without_a_place_reads_the_category_it_means()
    {
        await using var harness = await CreateAsync(database);
        await UseAsync(harness, SourceCodes.Gancxadebebi);
        harness.Answer = _ => Ok(Fixture("gancxadebebi-list.html").Replace("სულ 65", "სულ 5"));
        var run = await harness.FocusAsync(await harness.TargetAsync(Categories.Electronics, [SourceCodes.Gancxadebebi], new() { ["brand"] = In("Apple") }));
        Assert.Equal((RunStatus.Ok, null, "phones"), (run.Status, run.Error, run.CategoryCode));
        Assert.Equal(Url(Gancxadebebi, Gancxadebebi.BuiltInCategories.Single(c => c.Place == "phones").Id, 1), new Uri(harness.Sent.Single().Url).AbsoluteUri);
    }

    [Fact]
    public async Task Without_a_source_row_they_do_nothing()
    {
        await using var harness = await CreateAsync(database);
        await using (var old = harness.Db())
            await old.Sources.Where(s => s.Code == SourceCodes.Gancxadebebi || s.Code == SourceCodes.AutoPapa).ExecuteDeleteAsync();
        await harness.OnlyAsync();
        await harness.CallAsync(async s => { await s.RefreshCatalogAsync(default); return await s.RotateAsync(default); });
        Assert.Empty(harness.Sent);
        await using var db = harness.Db();
        Assert.False(await db.SourceCategories.AnyAsync(c => c.SourceCode == SourceCodes.Gancxadebebi));
    }
}
