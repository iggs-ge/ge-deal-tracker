using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Each reader with the cut answers of 4 December 2026 in Fixtures/shops.</summary>
public class ShopConnectorTests
{
    private static string Fixture(string name) => SiteHarness.Fixture($"shops/{name}.html");

    private static IShopConnector Site(string code) => ShopReader.Sites.Single(s => s.SourceCode == code);

    private static ShopList List(string code, string key) => Site(code).Lists.Single(l => l.Key == key);

    private static ShopPage Read(string code, string key, int page, string body) => Site(code).Read(List(code, key), page, body);

    private static string Path(string code, string key, int page) => Uri.UnescapeDataString(Site(code).PathOf(List(code, key), page));

    /// <summary>Records compare lists by their place in memory.</summary>
    private static void Same(ShopDraft expected, ShopDraft actual)
    {
        Assert.Equal(expected.Sizes, actual.Sizes);
        Assert.Equal(expected.Attributes, actual.Attributes);
        Assert.Equal(expected, actual with { Sizes = expected.Sizes, Attributes = expected.Attributes });
    }

    // ---- ekalata ----

    /// <summary>The sample is cut from 734 rows to 9, and a page with another number than its rows is an error.</summary>
    private static string Ekalata(int total = 9) => Fixture("ekalata").Replace("\\\"totalDeals\\\":734", $"\\\"totalDeals\\\":{total}");

    [Fact]
    public void Ekalata_is_read()
    {
        var page = Read(SourceCodes.Ekalata, "ka", 1, Ekalata());
        Assert.Equal((9, 0, false), (page.Drafts.Count, page.Skipped, page.HasNext));
        Same(new("nikora|sop nobati|rdze paster 2.5 930ml btl sop nobati|930|ml", "რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", 3.99m)
        {
            ShopCode = "nikora", Url = "https://ekalata.gov.ge/ka/stores/nikora", OldPrice = 5.30m, OfferFrom = new(2026, 12, 3), OfferUntil = new(2026, 12, 9), SiteKind = "milk",
            Brand = "soplis nobati", SizeAmount = 930, SizeUnit = "ml", Place = ShopPlace.ChainOffer,
        }, page.Drafts[0]);
        // Without a first day, and the same price twice: no offer.
        Assert.Equal((1.10m, 1.10m, null, new DateOnly(2026, 12, 31)), (page.Drafts[2].Price, page.Drafts[2].OldPrice, page.Drafts[2].OfferFrom, page.Drafts[2].OfferUntil));
        // An old offer stands beside it ("base_price_new": 4.15).
        Assert.Equal(4.45m, page.Drafts.Single(d => d.ShopCode == "ori-nabiji").Price);
    }

    [Fact]
    public void Ekalata_with_a_missing_part_is_an_error()
    {
        Assert.Throws<FormatException>(() => Read(SourceCodes.Ekalata, "ka", 1, Ekalata(total: 10)));
        Assert.Throws<FormatException>(() => Read(SourceCodes.Ekalata, "ka", 1, "<html></html>"));
    }

    [Fact]
    public void Two_rows_of_ekalata_with_the_same_words_stay_two()
    {
        // The second row gets the words of the first.
        var row = Ekalata().Split("{\\\"id\\\":1508,")[1].Split("},{")[0];
        string[] Ids(string rows) => [.. Read(SourceCodes.Ekalata, "ka", 1, Ekalata(total: 10).Replace("{\\\"id\\\":1508," + row, rows)).Drafts.Select(d => d.ExternalId)];
        var (one, other) = ($"{{\\\"id\\\":1508,{row}", $"{{\\\"id\\\":7,{row}");
        var ids = Ids($"{other}}},{one}");
        Assert.Equal(10, ids.Distinct().Count());
        Assert.EndsWith("|930|ml|7", ids[0]);
        Assert.EndsWith("|930|ml|1508", ids[1]);
        // In another order each of them is still the same thing.
        Assert.Equal(ids.Order(), Ids($"{one}}},{other}").Order());
    }

    // ---- 2 Nabiji ----

    [Fact]
    public void Nabiji_is_read()
    {
        var page = Read(SourceCodes.Nabiji, "kola", 1, Fixture("2nabiji-kola"));
        Assert.Equal((5, 0, false, false), (page.Drafts.Count, page.Skipped, page.HasNext, page.Cut));
        // The price with points of the card (1.99) is not its price.
        Same(new("6250b0ee9ef82324556b035a", "გამაგრილებელი სასმელი \"პეპსი\" ბლექი 2,0ლ", 3.95m)
        {
            ShopCode = "2nabiji", Url = "https://2nabiji.ge/ge/product/gamagrilebeli-sasmeli-pepsi-bleqi", SiteKind = "kola", Brand = "პეპსი", Barcode = "4860001882410", Stock = ShopStock.InStock,
        }, page.Drafts[0]);
        // 8 December, 20:00 UTC, is midnight in Tbilisi: the 8th is the last day.
        Assert.Equal((1.99m, 2.95m, new DateOnly(2026, 12, 8), ShopPlace.Online), (page.Drafts[1].Price, page.Drafts[1].OldPrice, page.Drafts[1].OfferUntil, page.Drafts[1].Place));
        Assert.Equal(ShopStock.SoldOut, page.Drafts[4].Stock); // -4 pieces
        Assert.Equal(new DateOnly(2026, 12, 30), Read(SourceCodes.Nabiji, "skhva-rdzis-natsarmi", 1, Fixture("2nabiji-milk")).Drafts[2].OfferUntil);
        Assert.Equal("2102285000008", Read(SourceCodes.Nabiji, "bostneuli", 1, Fixture("2nabiji-vegetables")).Drafts[0].Barcode);
        Assert.Equal(ShopPlace.OnlineOnly, Read(SourceCodes.Nabiji, "kola", 1, Fixture("2nabiji-kola").Replace("\"isOnlineOnly\":false", "\"isOnlineOnly\":true")).Drafts[1].Place);
    }

    [Fact]
    public void Nabiji_teaches_its_smallest_categories()
    {
        var page = Read(SourceCodes.Nabiji, "kola", 1, Fixture("2nabiji-kola"));
        Assert.Contains(page.NewLists, l => l is { Key: "kola", Kind: "cola" });
        Assert.Contains(page.NewLists, l => l.Key == "thethri-39");
        Assert.DoesNotContain(page.NewLists, l => l.Key is "sasmeli" or "ghvino"); // they have others below them
        // Tobacco is left out, and the same category twice is one.
        static string Category(string id, string slug, string? parent, string children = "") =>
            $$"""{"_id":"{{id}}","nameSlug":"{{slug}}","parent":{{(parent is null ? "null" : $"\"{parent}\"")}},"children":[{{children}}]}""";
        var body = $$$$"""
            <script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{"products":[],"categories":[
            {{{{Category("1", "a", null, Category("2", "b", "1"))}}}},{{{{Category("2", "b", "1")}}}},{{{{Category("3", "thuthuni", null)}}}},{{{{Category("4", "c", null)}}}},{{{{Category("5", "d", "4")}}}}]}}}</script>
            """;
        Assert.Equal(["b", "d"], Read(SourceCodes.Nabiji, "kola", 1, body).NewLists.Select(l => l.Key));
    }

    [Fact]
    public void A_full_category_of_nabiji_is_cut()
    {
        var one = """{"_id":"ID","title":"რძე 1ლ","stock":{"price":3}}""";
        string Page(int count) => $$$$"""<script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{"products":[{{{{string.Join(',', Enumerable.Range(0, count).Select(i => one.Replace("ID", "x" + i)))}}}}]}}}</script>""";
        Assert.True(Read(SourceCodes.Nabiji, "kola", 1, Page(24)).Cut);
        Assert.False(Read(SourceCodes.Nabiji, "kola", 1, Page(23)).Cut);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Nabiji, "kola", 1, "<html></html>"));
    }

    // ---- Dressup ----

    private const string Coats = "22-ქურთუკი-პალტო";

    [Fact]
    public void Dressup_is_read()
    {
        var page = Read(SourceCodes.Dressup, Coats, 1, Fixture("dressup-coats"));
        Assert.Equal((4, 0, true, 9, false), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages, page.NoFilter));
        var first = page.Drafts[0];
        Assert.StartsWith("https://dressup.ge/ka/%E1%83%A5", first.Url);
        Same(new("980782", "Vero Moda - VMFORTUNEADELYN SHORT JACKET", 99.95m)
        {
            ShopCode = "dressup", Url = first.Url, OldPrice = 159.95m, SiteKind = "ქურთუკი ნაჭრის", Brand = "Vero Moda", MakerCode = "10349777 Light Grey", Stock = ShopStock.InStock,
            ForWhom = ShopAudience.Women, Sizes = [new("XS", false), new("S", true), new("M", true), new("L", true), new("XL", true)],
        }, first);
        Assert.Equal((989.95m, null), (Read(SourceCodes.Dressup, Coats, 2, Fixture("dressup-page-2")).Drafts[0].Price, Read(SourceCodes.Dressup, Coats, 2, Fixture("dressup-page-2")).Drafts[0].OldPrice));
    }

    [Fact]
    public void Dressup_without_a_filter_says_so_and_without_sizes_is_sold_out()
    {
        // Page 2 of the same category without the filter: no card has an old price.
        Assert.True(Read(SourceCodes.Dressup, Coats, 1, Fixture("dressup-page-2")).NoFilter);
        Assert.False(Site(SourceCodes.Dressup).Read(List(SourceCodes.Dressup, Coats) with { Key = Coats + ":all" }, 1, Fixture("dressup-page-2")).NoFilter);
        Assert.Equal(ShopStock.SoldOut, Read(SourceCodes.Dressup, Coats, 1, Fixture("dressup-coats").Replace("<span >", "<span class=\"unavailable-size\">")).Drafts[0].Stock);
        var one = Read(SourceCodes.Dressup, Coats, 1, Fixture("dressup-coats").Replace("<span >S</span>", "<span >ერთი ზომა</span>")).Drafts[0];
        Assert.DoesNotContain(one.Sizes, s => s.Name == "ერთი ზომა");
        Assert.Throws<FormatException>(() => Read(SourceCodes.Dressup, Coats, 1, "<html></html>"));
        Assert.Empty(Read(SourceCodes.Dressup, Coats, 3, "<html></html>").Drafts);
    }

    // ---- Europroduct, Zgapari ----

    [Fact]
    public void Europroduct_is_read()
    {
        var page = Read(SourceCodes.Europroduct, "Promo=1", 1, Fixture("europroduct-offers"));
        Assert.Equal((4, 0, true, 50), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        Same(new("00558A8A0E", "დეოდორანტი / სპრეი / აქსი ნოიტრონი / ლეზერ ქუქი / 150 მლ x 24", 8.29m)
        {
            ShopCode = "europroduct", Url = "https://europroduct.ge/products/product/00558A8A0E", OldPrice = 13.90m, Barcode = "8690637981487",
        }, page.Drafts[0]);
        page = Read(SourceCodes.Europroduct, "pcat_idIn=139", 2, Fixture("europroduct-139-page-2"));
        Assert.Equal((6, true, 29, 10.95m, null, "139"), (page.Drafts.Count, page.HasNext, page.TotalPages, page.Drafts[5].Price, page.Drafts[5].OldPrice, page.Drafts[5].SiteKind));
        // Some pictures have a long name before the number, or no number at all.
        var other = Fixture("europroduct-offers").Replace("/8690637981487.png", "/0123456789abcdef0123456789abcdef_8690637981487.png").Replace("/4860006691710.jpg", "/8.jpg");
        page = Read(SourceCodes.Europroduct, "Promo=1", 1, other);
        Assert.Equal(["8690637981487", null], page.Drafts.Take(2).Select(d => d.Barcode));
        // A second picture has its number behind the barcode.
        page = Read(SourceCodes.Europroduct, "Promo=1", 1, Fixture("europroduct-offers").Replace("/8690637981487.png", "/86906379814871.png"));
        Assert.Equal("8690637981487", page.Drafts[0].Barcode);
    }

    [Fact]
    public void Zgapari_is_read()
    {
        var page = Read(SourceCodes.Zgapari, "Promo=1", 1, Fixture("zgapari-offers"));
        Assert.Equal((3, 0, true, 7), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        Same(new("0282A9D9F1", "მაკარონი არიგი/სპაგეტი/500გრ", 3.30m)
        {
            ShopCode = "zgapari", Url = "https://online.zgapari.ge/products/product/0282A9D9F1", OldPrice = 4.10m, Barcode = "8003740005054",
        }, page.Drafts[0]);
        var drinks = Read(SourceCodes.Zgapari, "pcat_idIn=145,146,147,148,149,150,151,152,153,154,373,375", 2, Fixture("zgapari-drinks-page-2"));
        Assert.Equal((6, 13), (drinks.Drafts.Count, drinks.TotalPages));
        Assert.Equal(("წვენი/ჰეფი დეი ვაშლი 1ლ", "90087011"), (drinks.Drafts[4].Title, drinks.Drafts[4].Barcode));
        // The last page has no link to a higher one.
        Assert.False(Read(SourceCodes.Zgapari, "Promo=1", 7, Fixture("zgapari-offers")).HasNext);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Zgapari, "Promo=1", 1, "<ul></ul>"));
    }

    // ---- Domino, Gorgia ----

    private const string NewYearOfDomino = "products/ახალი-წელი-2026-ka", FestiveOfGorgia = "sayofacxovrebo/sadgesaswaulo-nivtebi";

    [Fact]
    public void Domino_is_read()
    {
        var page = Read(SourceCodes.Domino, "products.on_sale", 2, Fixture("domino-sale-page-2"));
        Assert.Equal((4, 0, true, 17), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        var (corner, panel, cooler) = (page.Drafts[0], page.Drafts[1], page.Drafts[3]);
        Assert.StartsWith("https://www.domino.com.ge/products/floor-coverings/", corner.Url);
        Same(new("143566", "შიდა კუთხე ფილის Salag PVC 9/2500 მმ ყავა", 1)
        {
            ShopCode = "domino", Url = corner.Url, OldPrice = 1.95m, SiteKind = "შიდა კუთხე", Brand = "SALAG", Stock = ShopStock.InStock,
        }, corner);
        Assert.Equal((PriceFor.M2, 44m, 79.50m), (panel.PriceFor, panel.Price, panel.OldPrice));
        Assert.NotNull(panel.Url); // Georgian letters make a long address
        Assert.Equal((999m, 1649m, "Midea"), (cooler.Price, cooler.OldPrice, cooler.Brand));

        page = Read(SourceCodes.Domino, NewYearOfDomino, 1, Fixture("domino-new-year"));
        Assert.Equal((4, 16), (page.Drafts.Count, page.TotalPages));
        Assert.Equal((0.80m, null, "დეკორი"), (page.Drafts[0].Price, page.Drafts[0].Brand, page.Drafts[0].SiteKind)); // "Domino" is no maker
        Assert.Equal((PriceFor.Set, 8.20m), (page.Drafts[1].PriceFor, page.Drafts[1].Price));
    }

    [Fact]
    public void A_unit_that_nobody_knows_is_left_out()
    {
        var page = Read(SourceCodes.Domino, "products.on_sale", 2, Fixture("domino-sale-page-2").Replace("&nbsp;/ც<", "&nbsp;/კგ<"));
        Assert.Equal((2, 2), (page.Drafts.Count, page.Skipped));
        Assert.All(page.Drafts, d => Assert.Equal(PriceFor.M2, d.PriceFor));
    }

    [Fact]
    public void Gorgia_is_read()
    {
        var page = Read(SourceCodes.Gorgia, "sales", 1, Fixture("gorgia-sale"));
        Assert.Equal((2, 0, true, null), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        Same(new("118031", "ნაძვის ხის სათამაშო ბურთი 6სმ წითელი 24 ცალი", 8.90m)
        {
            ShopCode = "gorgia", Url = page.Drafts[0].Url, OldPrice = 39, Stock = ShopStock.Low,
        }, page.Drafts[0]);
        page = Read(SourceCodes.Gorgia, FestiveOfGorgia, 1, Fixture("gorgia-festive"));
        Assert.Equal([ShopPlace.Online, ShopPlace.BranchOnly, ShopPlace.Online], page.Drafts.Select(d => d.Place));
        // Floors and tiles have their price for a square metre, and the cards do not say it.
        page = Read(SourceCodes.Gorgia, "sales", 1, Fixture("gorgia-sale").Replace(">რატანის ", ">ლამინირებული იატაკი "));
        Assert.Equal((1, 0), (page.Drafts.Count, page.Skipped));
        Assert.Equal(2, Read(SourceCodes.Gorgia, "sales", 1, Fixture("gorgia-sale").Replace(">რატანის ", ">პროფილაქტიკური ")).Drafts.Count);
        // The last page.
        Assert.False(Read(SourceCodes.Gorgia, "sales", 4, Fixture("gorgia-sale").Replace("rel=\"next\"", "").Replace("ty-pagination__next", "")).HasNext);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Gorgia, "sales", 1, "<html></html>"));
    }

    // ---- pricechek ----

    [Fact]
    public void Pricechek_is_read()
    {
        var page = Read(SourceCodes.Pricechek, "c/discounts", 1, Fixture("pricechek-discounts"));
        Assert.Equal((12, 0), (page.Drafts.Count, page.Skipped));
        Same(new("v641645284315|Alta", "Technics EAH-AZ60M2GK II TWS Earbuds Black", 399)
        {
            ShopName = "Alta", Url = "https://pricechek.ge/en/p/qursasmeni-technics-eah-az60m2gk-ii-tws-earbuds-black-v641645284315", OldPrice = 829, Place = ShopPlace.SeenOnPricechek, Stock = ShopStock.InStock,
        }, page.Drafts[0]);
        Assert.Equal((1541m, 2206m, "PC components"), (page.Drafts[9].Price, page.Drafts[9].OldPrice, page.Drafts[9].SiteKind)); // "1,541 ₾"
        Assert.Equal("Phones & gadgets", page.Drafts[3].SiteKind);
        // Some cards have no name.
        page = Read(SourceCodes.Pricechek, "c/discounts", 1, Fixture("pricechek-discounts").Replace("<h3 class=\"card-title\">Samsung NK24C5070GS/UR</h3>", ""));
        Assert.Equal((11, 1), (page.Drafts.Count, page.Skipped));
    }

    [Fact]
    public void Pricechek_names_the_section_of_what_stands_in_two()
    {
        var card = "<a class=\"card\" href=\"/en/p/x-v0123456789ab\"><span class=\"store-name\">Alta</span><h3 class=\"card-title\">A</h3><span class=\"price\">5 ₾</span></a>";
        var page = Read(SourceCodes.Pricechek, "c/discounts", 1, $"<section><h2>Biggest discounts</h2>{card}</section><section><h2>Gaming: discounts</h2>{card}</section>");
        Assert.Equal("Gaming", Assert.Single(page.Drafts).SiteKind);
    }

    [Fact]
    public void A_watched_product_of_pricechek_has_all_its_shops()
    {
        var site = Site(SourceCodes.Pricechek);
        var list = site.ListOf("https://pricechek.ge/en/p/tmis-sakhvevi-dreame-airstyle-pro-hi-rose-pink-ams01a-v2b74031aecfa")!;
        Assert.Equal("/en/p/tmis-sakhvevi-dreame-airstyle-pro-hi-rose-pink-ams01a-v2b74031aecfa", site.PathOf(list, 1));
        var page = site.Read(list, 1, Fixture("pricechek-product"));
        Assert.Equal((6, 0), (page.Drafts.Count, page.Skipped));
        Assert.Equal(("v2b74031aecfa|Kontakt Home", 1199.99m, "Dreame", "Beauty & health"),
            (page.Drafts[4].ExternalId, page.Drafts[4].Price, page.Drafts[4].Brand, page.Drafts[4].SiteKind));
        Assert.StartsWith("https://kontakt.ge/", page.ShopLinks!["Kontakt Home"]);
        // Only the cheapest has a crossed-out price, and its amount is a word of the shop. The address at Alta ends with the number of Alta.
        Assert.Equal([("iPlus", true, null, null), ("Alta", false, null, "alta:49161")],
            page.Drafts.Where(d => d.Reduced || d.ShopRef is not null).Select(d => (d.ShopName, d.Reduced, d.OldPrice, d.ShopRef)));
        Assert.Null(site.ListOf("https://pricechek.ge/en/c/laptops"));
    }

    // ---- Topsport ----

    [Fact]
    public void Topsport_is_read()
    {
        var page = Read(SourceCodes.Topsport, "sale", 1, Fixture("topsport-sale"));
        Assert.Equal((4, 0, false, false), (page.Drafts.Count, page.Skipped, page.HasNext, page.Cut));
        Same(new("21", "Adidas მამაკაცის შარვალი Essentials Tapered Joggers", 50)
        {
            ShopCode = "topsport", Url = "https://topsport.ge/ka/product/adidas-mamakatsis-sharvali-m-sl-sj-to-pt-1", OldPrice = 168, Brand = "Adidas", MakerCode = "GK9224", ForWhom = ShopAudience.Men,
        }, page.Drafts[0]);
        Assert.Equal(ShopAudience.Women, page.Drafts[2].ForWhom);
        page = Read(SourceCodes.Topsport, "mamakatsis-qurtuki", 1, Fixture("topsport-jackets").Replace("<span>599,00", "<span>4\u00A0599,00"));
        Assert.Equal([(399m, "IO1058-010"), (4599m, "FV7317-010")], page.Drafts.Select(d => (d.Price, d.MakerCode!)));
    }

    [Fact]
    public void Topsport_teaches_its_categories_and_never_with_a_question_mark()
    {
        const string Home = """<a href="https://topsport.ge/ka/products/chusti">x</a><a href="/ka/products/sale">x</a><a href="/ka/products?brand=nike">x</a><a href="https://topsport.ge/ka/product/a-1">x</a><a href="/ka/products/qudi?page=2">x</a>""";
        Assert.Equal(["chusti", "sale"], Read(SourceCodes.Topsport, "/", 1, Home).NewLists.Select(l => l.Key));
        Assert.Throws<FormatException>(() => Read(SourceCodes.Topsport, "/", 1, "<html></html>"));
        Assert.All(Site(SourceCodes.Topsport).Lists, l => Assert.DoesNotContain('?', Site(SourceCodes.Topsport).PathOf(l, 1)));
        // A category can be empty, also one that is in the code (seen on 4 December 2026), and the page says it.
        Assert.Empty(Read(SourceCodes.Topsport, "qalis-tbili-qurtuki", 1, """<div wire:key="products-grid"><p wire:key="no-products-message">პროდუქტები არ მოიძებნა</p></div>""").Drafts);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Topsport, "sale", 1, "<html></html>"));
    }

    // ---- Biblusi ----

    [Fact]
    public void Biblusi_is_read()
    {
        var page = Read(SourceCodes.Biblusi, "newest", 1, Fixture("biblusi"));
        Assert.Equal((3, 0, true, 67), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        Same(new("28675", "ბარბის ოცნების სახლი", 749.98m) { ShopCode = "biblusi", Url = "https://biblusi.ge/products/28675", OldPrice = 1499.95m }, page.Drafts[0]);
        var book = Read(SourceCodes.Biblusi, "newest", 1, Fixture("biblusi").Replace("acronym title=\"ბარბის ოცნების სახლი\"", "acronym title=\"უცნობი სათაური\"")).Drafts[0];
        Assert.Equal("presents", ShopKinds.Of(SourceCodes.Biblusi, book.SiteKind, book.Title, "presents").Code);
        Assert.False(Read(SourceCodes.Biblusi, "rest", 67, Fixture("biblusi")).HasNext);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Biblusi, "newest", 1, "<html></html>"));
    }

    [Fact]
    public void One_broken_card_does_not_lose_the_page()
    {
        var (drafts, skipped) = Cards.Read(["1", "broken", "3"], 24, card => new(card, "Toy", decimal.Parse(card)));
        Assert.Equal((2, 1), (drafts.Count, skipped));
    }

    // ---- Alta ----

    private const string Tvs = "televizorebi-da-audio-sistemebi/televizori-c88s";

    [Fact]
    public void Alta_is_read()
    {
        var page = Read(SourceCodes.Alta, Tvs, 1, Fixture("alta-tvs"));
        Assert.Equal((6, 0, false, true), (page.Drafts.Count, page.Skipped, page.HasNext, page.Cut)); // 6 of 142
        // "barCode":"171163" is a number of the shop.
        Same(new("46666", "Toshiba 85M450RE", 3599)
        {
            ShopCode = "alta", Url = "https://alta.ge/televizori/toshiba-85m450re-p46666", OldPrice = 4999, SiteKind = "ტელევიზორი", Brand = "Toshiba", Stock = ShopStock.InStock,
        }, page.Drafts[0]);
        Assert.Equal("tvs", ShopKinds.Of(SourceCodes.Alta, page.Drafts[0].SiteKind, page.Drafts[0].Title, "tvs").Code);
        var promotions = Read(SourceCodes.Alta, "promotions/1", 1, Fixture("alta-promotions"));
        Assert.Equal((4, true, 6499m, 6999m, null), (promotions.Drafts.Count, promotions.Cut, promotions.Drafts[0].Price, promotions.Drafts[0].OldPrice, promotions.Drafts[0].Brand));
        Assert.Equal("dishwashers", ShopKinds.Of(SourceCodes.Alta, promotions.Drafts[1].SiteKind, promotions.Drafts[1].Title, "tech").Code);
        Assert.Equal(ShopStock.SoldOut, Read(SourceCodes.Alta, Tvs, 1, Fixture("alta-tvs").Replace("\"disableBuyButton\":false", "\"disableBuyButton\":true")).Drafts[0].Stock);
    }

    [Fact]
    public void An_empty_list_of_alta_is_normal_and_a_missing_one_is_not()
    {
        Assert.Equal((0, 0, false), Read(SourceCodes.Alta, Tvs, 1, Fixture("alta-empty")) is var page ? (page.Drafts.Count, page.Skipped, page.Cut) : default);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Alta, Tvs, 1, Fixture("alta-empty").Replace("\"productsCount\":0", "\"productsCount\":7")));
        Assert.Throws<FormatException>(() => Read(SourceCodes.Alta, Tvs, 1, Fixture("alta-empty").Replace("initialListingData", "listing")));
        Assert.Throws<FormatException>(() => Read(SourceCodes.Alta, "promotions/1", 1, Fixture("alta-tvs")));
    }

    /// <summary>What a list mostly brings must be a kind, and no list can stand there twice.</summary>
    [Fact]
    public void Alta_has_at_most_140_lists_of_known_kinds()
    {
        var lists = Site(SourceCodes.Alta).Lists;
        Assert.InRange(lists.Count, 90, 140);
        Assert.Equal(lists.Count, lists.Select(l => l.Key).Distinct().Count());
        Assert.All(lists, l => Assert.NotNull(ShopKinds.Find(l.Kind)));
    }

    // ---- Babyhouse ----

    [Fact]
    public void Babyhouse_is_read()
    {
        var page = Read(SourceCodes.Babyhouse, "lego", 1, Fixture("babyhouse-lego"));
        Assert.Equal((4, 0, true, 63), (page.Drafts.Count, page.Skipped, page.HasNext, page.TotalPages));
        Same(new("chicken-jockey-desert-attack-21592", "LEGO Minecraft Chicken Jockey — უდაბნოს თავდასხმა 21592", 100)
        {
            ShopCode = "babyhouse", Url = "https://babyhouse.ge/products/chicken-jockey-desert-attack-21592", Brand = "LEGO", MakerCode = "21592", Stock = ShopStock.InStock,
        }, page.Drafts[3]);
        Assert.Equal((false, 63), Read(SourceCodes.Babyhouse, "lego", 63, Fixture("babyhouse-lego")) is var last ? (last.HasNext, last.TotalPages!.Value) : default);
        var newYear = Read(SourceCodes.Babyhouse, "saaxalwlo", 1, Fixture("babyhouse-new-year"));
        Assert.Equal((false, 1), (newYear.HasNext, newYear.TotalPages));
        Assert.Contains(newYear.Drafts, d => d is { OldPrice: 145.99m, Brand: null, MakerCode: null } && d.Price < 145.99m);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Babyhouse, "lego", 1, "<html></html>"));
    }

    // ---- Breezy ----

    [Fact]
    public void Breezy_has_one_thing_for_a_model_with_its_memory_and_a_grade()
    {
        var page = Read(SourceCodes.Breezy, "smartphone/vendor=apple/series=iphone-15", 1, Fixture("breezy-iphone-15"));
        Assert.Equal((0, false, false), (page.Skipped, page.HasNext, page.Cut));
        // Green costs 1,549 too. "old_price" is no earlier price.
        Same(new("iphone-15-128-gb|A", "Apple iPhone 15 128 GB, used, grade A", 1549)
        {
            ShopCode = "breezy", Url = "https://breezy.ge/en/smartphone/apple-iphone-15-128-gb-pink-mtp13", SiteKind = "smartphone", Brand = "apple", Stock = ShopStock.InStock, Condition = ShopCondition.Used,
        }, page.Drafts.Single(d => d.ExternalId == "iphone-15-128-gb|A"));
        Assert.Equal(["iphone-15-128-gb|A", "iphone-15-128-gb|B", "iphone-15-128-gb|C", "iphone-15-256-gb|C"], page.Drafts.Select(d => d.ExternalId).Order(StringComparer.Ordinal));
        Assert.All(page.Drafts, d => Assert.Equal("phones", ShopKinds.Of(SourceCodes.Breezy, d.SiteKind, d.Title, "phones").Code));
    }

    [Fact]
    public void Breezy_leaves_out_new_devices_and_those_without_a_price()
    {
        var page = Read(SourceCodes.Breezy, "laptop/vendor=apple", 1, Fixture("breezy-laptops"));
        // "Apple MacBook Pro" and "MacBook Pro" are one model.
        Assert.Equal([
            ("macbook-pro-16.2-apple-m1-pro-10c-cpu-16c-gpu-16-gb-512-gb|Q", 2969m), ("macbook-pro-14.2-apple-m1-pro-8c-cpu-14c-gpu-16-gb-512-gb|B", 2519m),
            ("macbook-pro-16.2-apple-m1-pro-10c-cpu-16c-gpu-16-gb-512-gb|B", 2679m), ("macbook-pro-14.2-apple-m1-pro-10c-cpu-16c-gpu-16-gb-1-tb|C", 2479m),
        ], page.Drafts.Select(d => (d.ExternalId, d.Price)));
        Assert.Equal("Apple MacBook Pro 16.2\" Apple M1 Pro (10C CPU/16C GPU), 16 GB, 512 GB, used, grade Q", page.Drafts[0].Title);
        Assert.All(page.Drafts, d => Assert.Equal(ShopCondition.Used, d.Condition)); // only used ones are read, and the title says it
        Assert.Equal((0, false), (page.Skipped, page.Cut)); // 55 there, but what has a price comes first, and the last card has none
        Assert.True(Read(SourceCodes.Breezy, "laptop/vendor=apple", 1, Fixture("breezy-laptops").Replace("class=\"product_not_available\"", "class=\"x\"")).Cut);
        Assert.Throws<FormatException>(() => Read(SourceCodes.Breezy, "laptop/vendor=apple", 1, "<html></html>"));
    }

    [Fact]
    public void No_list_of_breezy_has_a_question_mark_or_the_models_of_another_one()
    {
        var lists = Site(SourceCodes.Breezy).Lists;
        Assert.All(lists, l => Assert.DoesNotContain('?', Site(SourceCodes.Breezy).PathOf(l, 1)));
        Assert.DoesNotContain(lists, l => lists.Any(other => other != l && other.Key.StartsWith(l.Key + "/")));
    }

    // ---- the page of one product ----

    /// <summary>Cut answers of 4 December 2026. The address is the one that the list of the same site has.</summary>
    [Theory]
    [InlineData(SourceCodes.Dressup, "product-dressup", "https://dressup.ge/ka/%E1%83%99%E1%83%9A%E1%83%90%E1%83%A1%E1%83%98%E1%83%99%E1%83%A3%E1%83%A0%E1%83%98-%E1%83%A1%E1%83%90%E1%83%AA%E1%83%95%E1%83%90%E1%83%9A%E1%83%98/154199-etam-desinvolte-w24-shorty.html", 49, ShopStock.InStock)]
    [InlineData(SourceCodes.Topsport, "product-topsport", "https://topsport.ge/ka/product/adidas-mamakatsis-sharvali-m-sl-sj-to-pt-1", 50, ShopStock.InStock)]
    [InlineData(SourceCodes.Gorgia, "product-gorgia", "https://gorgia.ge/ka/remonti/iataki/laminirebuli-iataki/ლამინირებული-იატაკი-xr7118-7-1220x200x7მმ-33-კლასი/", 19.3, ShopStock.InStock)]
    [InlineData(SourceCodes.Domino, "product-domino", "https://www.domino.com.ge/products/floor-coverings/laminate-flooring/laminate/ლამინატი-kaindl-et-hg-მუხა-uptown-1383x159x8-ac4-32/", 40, ShopStock.InStock)]
    [InlineData(SourceCodes.Europroduct, "product-europroduct", "https://europroduct.ge/products/product/00558A8A0E", 8.29, ShopStock.Unknown)]
    public void The_page_of_a_product_gives_its_price_and_proves_that_it_is_the_same(string site, string fixture, string url, double price, ShopStock stock)
    {
        var list = Site(site).ListOf(url)!;
        Assert.True(list is { OfProduct: true, OnlyPrice: true });
        Assert.Equal(Uri.UnescapeDataString(new Uri(url).AbsolutePath), Uri.UnescapeDataString(ProductPage.PathOf(list)));
        Assert.Equal(((decimal)price, stock), Assert.Single(ProductPage.Read(list, Fixture(fixture)).Drafts) is var draft ? (draft.Price, draft.Stock) : default);
        // Another product, two prices, dollars, no product.
        Assert.Throws<FormatException>(() => ProductPage.Read(Site(site).ListOf(url.Replace("pt-1", "pt-2").Replace("154199", "154198").Replace("xr7118", "xr7119").Replace("uptown", "uptowm").Replace("00558A8A0E", "00558A8A0F"))!, Fixture(fixture)));
        Assert.Throws<FormatException>(() => ProductPage.Read(list, Fixture(fixture).Replace("GEL", "USD")));
        Assert.Throws<FormatException>(() => ProductPage.Read(list, Fixture(fixture) + Fixture(fixture)));
        Assert.Throws<FormatException>(() => ProductPage.Read(list, "<html></html>"));
    }

    [Fact]
    public void Some_sites_have_no_page_that_proves_anything()
    {
        foreach (var site in new[] { SourceCodes.Nabiji, SourceCodes.Zgapari, SourceCodes.Biblusi, SourceCodes.Ekalata, SourceCodes.Alta, SourceCodes.Babyhouse, SourceCodes.Breezy })
            Assert.Null(Site(site).ListOf("https://example.ge/p/1"));
        Assert.Null(Site(SourceCodes.Dressup).ListOf("https://example.ge/ka/1-x.html")); // the address of a saved page can be anywhere
    }

    // ---- all ----

    [Theory]
    [InlineData(SourceCodes.Ekalata, "ka", 1, "/ka")]
    [InlineData(SourceCodes.Nabiji, "kola", 1, "/ge/category/kola")]
    [InlineData(SourceCodes.Dressup, Coats, 1, "/ka/22-ქურთუკი-პალტო?ფასდაკლებული=1")]
    [InlineData(SourceCodes.Dressup, Coats, 3, "/ka/22-ქურთუკი-პალტო?ფასდაკლებული=1&page=3")]
    [InlineData(SourceCodes.Dressup, "30328-ახალი-წელი:all", 1, "/ka/30328-ახალი-წელი")]
    [InlineData(SourceCodes.Dressup, "30328-ახალი-წელი:all", 2, "/ka/30328-ახალი-წელი?page=2")]
    [InlineData(SourceCodes.Europroduct, "Promo=1", 2, "/products/page-2?Promo=1")]
    [InlineData(SourceCodes.Zgapari, "Promo=1", 1, "/products?Promo=1")]
    [InlineData(SourceCodes.Zgapari, "pcat_idIn=157,171,172,173,175", 2, "/products/page-2/?pcat_idIn=157,171,172,173,175")]
    [InlineData(SourceCodes.Domino, "products.on_sale", 2, "/index.php?dispatch=products.on_sale&items_per_page=128&page=2")]
    [InlineData(SourceCodes.Domino, NewYearOfDomino, 1, "/products/ახალი-წელი-2026-ka/")]
    [InlineData(SourceCodes.Domino, NewYearOfDomino, 2, "/products/ახალი-წელი-2026-ka/page-2/")]
    [InlineData(SourceCodes.Gorgia, "sales", 2, "/ka/sales/?page=2")]
    [InlineData(SourceCodes.Gorgia, FestiveOfGorgia, 2, "/ka/sayofacxovrebo/sadgesaswaulo-nivtebi/page-2/")]
    [InlineData(SourceCodes.Topsport, "sale", 1, "/ka/products/sale")]
    [InlineData(SourceCodes.Biblusi, "rest", 6, "/discounts?page=6")]
    [InlineData(SourceCodes.Alta, Tvs, 1, "/televizorebi-da-audio-sistemebi/televizori-c88s")]
    [InlineData(SourceCodes.Alta, "promotions/1", 1, "/promotions/1")]
    [InlineData(SourceCodes.Babyhouse, "lego", 1, "/categories/lego")]
    [InlineData(SourceCodes.Babyhouse, "lego", 2, "/categories/lego?page=2")]
    [InlineData(SourceCodes.Breezy, "smartphone/vendor=apple/series=iphone-15", 1, "/en/smartphone/vendor=apple/series=iphone-15")]
    public void Asks_for_the_addresses_that_were_seen(string site, string list, int page, string path) => Assert.Equal(path, Path(site, list, page));

    /// <summary>Addresses, names and words of pictures, sellers and people that stand in the samples have no way into a draft.</summary>
    [Fact]
    public void A_draft_has_no_place_for_pictures_and_people() =>
        Assert.DoesNotContain(typeof(ShopDraft).GetProperties().Select(p => p.Name.ToLowerInvariant()),
            n => new[] { "image", "picture", "description", "seller", "phone", "author", "review" }.Any(n.Contains));
}
