using GeDeals.Core.Catalog;
using GeDeals.Core.Model;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Reading and normalizing the recorded answer of every site (personal values and texts in the fixtures are made up).</summary>
public class ConnectorTests
{
    private static Dictionary<string, ListingDraft> Read(ISiteConnector connector, string fixture, SiteCatalog? catalog = null) =>
        connector.ReadList(Fixture(fixture)).Items.Select(i => connector.Normalize(i, catalog ?? new SiteCatalog()))
            .OfType<ListingDraft>().ToDictionary(d => d.ExternalId);

    private static SiteCatalog CatalogOf(ISiteConnector connector)
    {
        var catalog = new SiteCatalog();
        foreach (var option in connector.BuiltInOptions)
            catalog.AddBuiltIn(option);
        return catalog;
    }

    private static string Url(ISiteConnector connector, string category, Dictionary<string, FilterValue> filters, int page = 1) =>
        connector.ListRequest(new ListQuery(category, filters, page, CatalogOf(connector))).RequestUri!.ToString();

    private static FilterValue In(params string[] values) => new() { In = values };

    [Fact]
    public void Myauto_listings_are_read()
    {
        var page = new MyAutoConnector().ReadList(Fixture("myauto-list.json"));
        Assert.Equal((7, 1, 7), (page.Items.Count, page.TotalPages, page.TotalCount));

        var cars = Read(new MyAutoConnector(), "myauto-list.json");
        Assert.Equal(6, cars.Count); // the van is not a car (vehicle_type 1)
        var car = cars["900001"];
        Assert.Equal("Mercedes-Benz G 400 2022", car.Title);
        Assert.Equal((132000m, "USD", DealType.Sale, SellerType.Private, "თბილისი"), (car.Price, car.Currency, car.DealType, car.SellerType, car.City));
        Assert.Equal(new ListingAttributes
        {
            Make = "Mercedes-Benz", Model = "G 400", Year = 2022, Engine = 3.0m, Fuel = "diesel", Gearbox = "tiptronic", Mileage = 3750, CustomsCleared = true, RightHandDrive = false,
        }, car.Attributes);
        Assert.Equal("WDB00000000000001", car.Vin);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 16, 48, 58, TimeSpan.Zero), car.SiteOrderDate); // Tbilisi is UTC+4
        Assert.Equal(4103, car.Views);
        Assert.Equal(72531.2m, car.EstimateGel);
        Assert.Contains(new SiteOption(Categories.Cars, "model", "G 400", "675", "Mercedes-Benz"), car.Options);
        Assert.False(car.Promoted);

        Assert.True(cars["900005"].Promoted);
        Assert.Equal(SellerType.Dealer, cars["900005"].SellerType);
        Assert.Null(cars["900006"].EstimateGel); // no range: the site shows no estimate
        Assert.Equal(("hybrid", "automatic", false), (cars["900007"].Attributes.Fuel, cars["900007"].Attributes.Gearbox, cars["900007"].Attributes.CustomsCleared));
    }

    [Fact]
    public void Car_rentals_are_not_sales()
    {
        var rental = Read(new MyAutoConnector(), "myauto-list.json")["900003"];
        Assert.Equal((DealType.Rent, 100m, "GEL"), (rental.DealType, rental.Price, rental.Currency));
    }

    [Fact]
    public void Price_0_and_1_mean_no_price()
    {
        var cars = Read(new MyAutoConnector(), "myauto-list.json");
        Assert.Equal((null, null), (cars["900004"].Price, cars["900004"].Currency)); // 0
        Assert.Equal((null, null), (cars["900007"].Price, cars["900007"].Currency)); // 1 USD
        Assert.Null(Read(new MyMarketConnector(), "mymarket-list.json")["910004"].Price); // "1.00"
        Assert.Null(Read(new MyPartsConnector(), "myparts-list.json")["920005"].Price); // 1 GEL = 0.39 USD
        Assert.Equal(2m, SiteValues.Price(2));
        Assert.Null(SiteValues.Price(-5));
        Assert.Null(SiteValues.Price(99_999_999_999m));
        Assert.Null(SiteValues.Price(1_000_000_000m));
    }

    /// <summary>A filter that a site can never satisfy would be a target without results.</summary>
    [Fact]
    public void The_catalog_says_which_sites_do_not_give_a_seller_or_a_building_status()
    {
        var read = new (ISiteConnector Connector, string Category, string Fixture)[]
        {
            (new MyAutoConnector(), Categories.Cars, "myauto-list.json"), (new SsGeConnector(), Categories.RealEstate, "ssge-list.html"),
            (new MyHomeConnector(), Categories.RealEstate, "myhome-list.html"), (new MyPartsConnector(), Categories.Parts, "myparts-list.json"),
        };
        foreach (var (connector, category, fixture) in read)
        {
            var drafts = Read(connector, fixture).Values;
            var fields = CategoryCatalog.Get(category).Fields;
            bool Offered(string key) => fields.SingleOrDefault(f => f.Key == key) is { } field && field.IncompleteOn?.Contains(connector.SourceCode) != true;
            Assert.Equal((connector.SourceCode, drafts.Any(d => d.SellerType == SellerType.Private)), (connector.SourceCode, Offered("sellerType")));
            Assert.Equal((connector.SourceCode, drafts.Any(d => d.Attributes.BuildingStatus is not null)), (connector.SourceCode, Offered("buildingStatus")));
        }
    }

    [Fact]
    public void The_sites_with_direct_checks_are_those_that_can_be_asked()
    {
        ISiteConnector[] all = [new MyAutoConnector(), new MyMarketConnector(), new MyPartsConnector(), new SsGeConnector(), new MyHomeConnector()];
        Assert.Equal(SourceCodes.WithDirectChecks, all.Where(c => c.DetailRequest("1") is not null).Select(c => c.SourceCode));
    }

    [Fact]
    public void Mymarket_listings_are_read()
    {
        var catalog = new SiteCatalog();
        catalog.Learn(new SiteOption(Categories.Electronics, "city", "Testville", "320"));
        var items = Read(new MyMarketConnector(), "mymarket-list.json", catalog);
        Assert.Equal(7, items.Count);

        var phone = items["910003"];
        Assert.Equal((Categories.Electronics, 850m, "GEL", DealType.Sale, SellerType.Private, "Testville", false),
            (phone.Category, phone.Price, phone.Currency, phone.DealType, phone.SellerType, phone.City, phone.Promoted));
        Assert.Equal(new ListingAttributes
        {
            Subcategory = "მობილური ტელეფონები", Brand = "Apple", Model = "iPhone 13 Pro", StorageGb = 128, Condition = "used",
        }, phone.Attributes);
        Assert.True(items["910001"].Promoted);
        Assert.Equal("new", items["910001"].Attributes.Condition);
        Assert.Equal(SellerType.Dealer, items["910004"].SellerType);
        Assert.Equal((Categories.General, DealType.Rent), (items["910005"].Category, items["910005"].DealType));
        Assert.Equal(DealType.Unknown, items["910006"].DealType); // "wanted"
        Assert.Equal((Categories.General, DealType.Sale, 700m, "USD"), (items["910007"].Category, items["910007"].DealType, items["910007"].Price, items["910007"].Currency));
    }

    [Theory]
    [InlineData("iPhone 13 Pro black 128gb battery 88%", 128)]
    [InlineData("iPhone 13 Pro 128", 128)]
    [InlineData("Samsung S24 8/256 გბ", 256)]
    [InlineData("Apple iPhone 16 Pro Max 1TB", 1024)]
    [InlineData("Apple iPhone 18 Pro Max 256/512", null)]
    [InlineData("Galaxy A32", null)]
    [InlineData("iPhone 7", null)]
    public void Storage_is_read_from_the_title(string title, int? expected) => Assert.Equal(expected, MyMarketConnector.StorageGb(title));

    [Fact]
    public void Mymarket_locations_are_read_wherever_they_are()
    {
        var options = MyMarketConnector.ReadLocations("""{"data":[{"loc_id":5,"title":"A","children":[{"loc_id":"6","title":"B"}]}],"x":{"title":"C"}}""").ToList();
        Assert.Equal(["5", "6"], options.Where(o => o.Category == Categories.General).Select(o => o.SiteValue).Order());
        Assert.All(options, o => Assert.Equal("city", o.Field));
    }

    [Fact]
    public void Myparts_listings_are_read()
    {
        var page = new MyPartsConnector().ReadList(Fixture("myparts-list.json"));
        Assert.Equal((5, 1, 5), (page.Items.Count, page.TotalPages, page.TotalCount));
        var parts = Read(new MyPartsConnector(), "myparts-list.json");
        Assert.Equal(4, parts.Count); // one is a service

        var part = parts["920001"];
        Assert.Equal(("Toyota", "Prius", "new"), (part.Attributes.Make, part.Attributes.Model, part.Attributes.Condition));
        Assert.NotNull(part.Attributes.PartType);
        Assert.Equal($"{part.Attributes.PartType} Toyota Prius 2000-2026", part.Title);
        Assert.Equal((150m, "GEL", "თბილისი", true), (part.Price, part.Currency, part.City, part.Promoted));
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 10, 50, 0, TimeSpan.Zero), part.SiteOrderDate);
        Assert.Equal((1800m, "USD"), (parts["920002"].Price, parts["920002"].Currency)); // GEL 4662.72 is only the conversion
        Assert.Null(parts["920003"].Attributes.Make);
        Assert.False(parts["920005"].Promoted);
    }

    [Fact]
    public void Ssge_listings_are_read()
    {
        var page = new SsGeConnector().ReadList(Fixture("ssge-list.html"));
        Assert.Equal((5, 1, 5, false), (page.Items.Count, page.TotalPages, page.TotalCount, page.RateLimited));
        var items = Read(new SsGeConnector(), "ssge-list.html");

        var flat = items["930001"];
        Assert.Equal((95000m, "USD", 92m, "თბილისი", DealType.Sale, true),
            (flat.Price, flat.Currency, flat.AreaM2, flat.City, flat.DealType, flat.Promoted));
        Assert.Equal(new ListingAttributes { PropertyType = "flat", District = "ნავთლუღი", Rooms = 4, Floor = 1, TotalFloors = 5 }, flat.Attributes);
        Assert.Equal("https://home.ss.ge/ka/udzravi-qoneba/iyideba-4-otaxiani-bina-navtlughshi-930001", flat.Url);
        Assert.Equal(new DateTimeOffset(2026, 6, 11, 15, 17, 19, TimeSpan.Zero), flat.SitePostedDate);

        // "Z" and "+04:00" are both the Tbilisi clock
        Assert.Equal(new DateTimeOffset(2026, 10, 18, 18, 0, 49, TimeSpan.Zero), items["930003"].SiteOrderDate);
        Assert.Equal((339000m, "GEL"), (items["930003"].Price, items["930003"].Currency));
        Assert.Equal(SellerType.Dealer, items["930002"].SellerType);
        Assert.Null(items["930002"].Attributes.Floor); // "-2-23"
        Assert.Equal(("land", 800m), (items["930004"].Attributes.PropertyType, items["930004"].AreaM2));
        Assert.Equal(DealType.Rent, items["930005"].DealType);
    }

    [Fact]
    public void Myhome_listings_are_read()
    {
        var page = new MyHomeConnector().ReadList(Fixture("myhome-list.html"));
        Assert.Equal((4, null, null), (page.Items.Count, page.TotalPages, page.TotalCount));
        var items = Read(new MyHomeConnector(), "myhome-list.html");

        Assert.Equal((DealType.Rent, SellerType.Dealer, true), (items["940001"].DealType, items["940001"].SellerType, items["940001"].Promoted)); // daily rent
        var flat = items["940002"];
        Assert.Equal((133000m, "USD", 74m, DealType.Sale, SellerType.Private), (flat.Price, flat.Currency, flat.AreaM2, flat.DealType, flat.SellerType));
        Assert.Equal(new ListingAttributes
        {
            PropertyType = "flat", District = "სან. ზონა", Rooms = 4, Floor = 4, TotalFloors = 8, BuildingStatus = "new",
        }, flat.Attributes);
        Assert.Equal("მახინჯაური", items["940003"].Attributes.District); // no smaller part known
        Assert.False(items["940003"].Promoted);
        Assert.Equal(("land", 15000m), (items["940004"].Attributes.PropertyType, items["940004"].AreaM2)); // 1.5 hectares
    }

    [Fact]
    public void Starter_targets_use_the_tested_site_filters()
    {
        Assert.Equal("https://api2.myauto.ge/ka/products?SortOrder=1&Mans=41&ProdYearFrom=2018&ProdYearTo=2022&CurrencyID=1&PriceTo=25000&Page=2",
            Url(new MyAutoConnector(), Categories.Cars, new()
            {
                ["make"] = In("Toyota"), ["fuel"] = In("hybrid"), ["year"] = new() { Min = 2018, Max = 2022 },
                ["price"] = new() { Max = 25000, Currency = "USD" }, ["customsCleared"] = new() { Is = true },
            }, page: 2));

        var flats = new Dictionary<string, FilterValue>
        {
            ["propertyType"] = In("flat"), ["city"] = In("თბილისი"), ["district"] = In("ვაკე"), ["rooms"] = new() { Min = 2, Max = 2 },
        };
        Assert.Equal("https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba?cityIdList=95&subdistrictIds=47&rooms=2&order=1&page=1",
            Url(new SsGeConnector(), Categories.RealEstate, flats));
        Assert.Equal("https://www.myhome.ge/udzravi-qoneba/?deal_types=1&real_estate_types=1&cities=1&order_by=create_date&sequence=desc&page=1",
            Url(new MyHomeConnector(), Categories.RealEstate, flats));
        Assert.Equal("https://api.myparts.ge/api/ka/search/results/?per_page=20&page=1&path=nawilebi/manqana/toyota",
            Url(new MyPartsConnector(), Categories.Parts, new() { ["make"] = In("toyota") }));
    }

    [Fact]
    public void Filters_the_site_does_not_know_are_not_sent()
    {
        Assert.Equal("https://api2.myauto.ge/ka/products?SortOrder=1&Page=1",
            Url(new MyAutoConnector(), Categories.Cars, new() { ["make"] = In("Nobody"), ["price"] = new() { Max = 9000, Currency = "GEL" } }));
        Assert.Equal("https://home.ss.ge/ka/udzravi-qoneba/l/iyideba?cityIdList=95&order=1&page=1",
            Url(new SsGeConnector(), Categories.RealEstate, new()
            {
                ["propertyType"] = In("flat", "house"), ["city"] = In("თბილისი"), ["district"] = In("ვაკე", "unknown"), ["rooms"] = new() { Min = 1, Max = 3 },
            }));
    }

    [Fact]
    public async Task Mymarket_sends_the_category_in_the_body()
    {
        var connector = new MyMarketConnector();
        var query = new ListQuery(Categories.Electronics, new Dictionary<string, FilterValue> { ["subcategory"] = In(MyMarketConnector.Phones) }, 3, CatalogOf(connector));
        var request = connector.ListRequest(query);
        Assert.Equal((HttpMethod.Post, "https://api.mymarket.ge/api/ka/products"), (request.Method, request.RequestUri!.ToString()));
        Assert.Equal("""{"Page":3,"Limit":28,"SortID":1,"CatID":69}""", await request.Content!.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("<html>something else</html>")]
    [InlineData("""<script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{}}}</script>""")]
    public void A_changed_page_format_is_an_error(string html)
    {
        Assert.Throws<FormatException>(() => new SsGeConnector().ReadList(html));
        Assert.Throws<FormatException>(() => new MyHomeConnector().ReadList(html));
    }

    [Fact]
    public void One_text_with_two_site_ids_is_never_sent_as_a_filter()
    {
        var catalog = new SiteCatalog();
        Assert.Equal(OptionChange.New, catalog.Learn(new("c", "subcategory", "Other", "5")));
        Assert.Equal(OptionChange.None, catalog.Learn(new("c", "subcategory", "OTHER", "5")));
        Assert.Equal("5", catalog.SiteValue("c", "subcategory", "other"));
        Assert.Equal(OptionChange.Ambiguous, catalog.Learn(new("c", "subcategory", "Other", "6")));
        Assert.Null(catalog.SiteValue("c", "subcategory", "Other"));
        Assert.Equal("Other", catalog.Name("subcategory", "6"));
    }
}
