using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Mistakes that were seen in the first reading of all shops, 4 December 2026 (docs/PLAN_0.8.md, section 3).</summary>
public class ShopBugTests(TestDatabase database) : ShopDatabaseTest(database)
{
    [Theory]
    // A number below 1 with the small unit is in the large one.
    [InlineData("ნალექიანი ყავა 'ლავაცა' ROSSA 0.250გ", 0.25, "kg")]
    [InlineData("ლობიო წითელი 0.800გრ რიჩმონდი", 0.8, "kg")]
    [InlineData("AGROS ნატურალური წვენი 100% 0.25მლ", 0.25, "l")]
    [InlineData("სიდრი / ალუბალი / ზაქარა / 0,375 მლ", 0.375, "l")]
    // So many portions of so much. The box of the supplier is still none.
    [InlineData("ჩაი მწვანე 10ც*2გრ", 0.02, "kg")]
    [InlineData("შაქარი 1კგ*10ც", 1, "kg")]
    [InlineData("კანფეტი 10ც*500გრ", 0.5, "kg")]
    public void A_size_is_read_as_it_is_meant(string title, double amount, string unit) => Assert.Equal(new ShopAmount((decimal)amount, unit), ShopSize.Parse(title));

    [Theory]
    [InlineData("ღვინო 'თელიანი ველი' ტვიში 750ლ", "wine", 0.75, "l")]
    [InlineData("ჭურჭლის სარეცხი სითხე \"ვატანი\" ლიმნის 750 ლ", "dishwashing", 0.75, "l")]
    [InlineData("ნაღები/STERILGARDA/ კულინარული 23% / 12*500ლ", "dairy", 0.5, "l")]
    [InlineData("გირლანდა საახალწლო micro cluster 750l white spool", "christmas-lights", null, null)]
    [InlineData("Jack Wolfskin - ICECAPE 2L DOWN INS JKT W RDS", "jackets", null, null)]
    [InlineData("კბილის პასტა 100მლ", "toothpaste", 0.1, "l")]
    [InlineData("სველი საკვები კატის 85გრ", "pets", 0.085, "kg")]
    [InlineData("ნაძვის ხის სათამაშო 24 ცალი", "christmas-decoration", 24.0, "piece")]
    public async Task A_size_fits_to_the_kind(string title, string kind, double? amount, string? unit)
    {
        await ReadAsync(SourceCodes.Gorgia, Day, new ShopDraft("1", title, 30) { ShopCode = "gorgia", KindCode = kind });
        var item = await ItemAsync("1");
        Assert.Equal(((decimal?)amount, unit), (item.SizeAmount, item.SizeUnit));
    }

    [Theory]
    [InlineData("ყველი Danablue 2*3.2 კგ", "cheese", 5, null)]
    [InlineData("სალიამი 1.7 კგ", "sausage", 4, null)]
    [InlineData("ყველი იმერული 1კგ", "cheese", 14, 14.0)]
    [InlineData("ქათამი 1.2კგ", "chicken", 4, 3.3333)] // only cheese and sausage are cut at the shop
    public async Task Cheese_for_less_than_4_GEL_a_kilo_has_no_price_for_a_kilo(string title, string kind, double price, double? unitPrice)
    {
        await ReadAsync(SourceCodes.Europroduct, Day, new ShopDraft("1", title, (decimal)price) { ShopCode = "europroduct", KindCode = kind });
        Assert.Equal((decimal?)unitPrice, (await ItemAsync("1")).UnitPrice);
    }

    [Theory]
    // Two Georgian letters share one Latin letter: "ჭირი" is the plague, "ჩირი" is dried fruit.
    [InlineData(SourceCodes.Biblusi, "შავი ჭირი", "books", "books")]
    // What the shop does not sell is not found by a word of a title.
    [InlineData(SourceCodes.Dressup, "TOMMY HILFIGER TH PLATE", "shoes", "shoes")]
    [InlineData(SourceCodes.Topsport, "Nike phone case", "bags", "bags")]
    [InlineData(SourceCodes.Biblusi, "მასტერი და მარგარიტა ვაშლი", "presents", "presents")]
    // The list is better than nothing.
    [InlineData(SourceCodes.Dressup, "REGENT 2", "boots", "boots")]
    // The others stay as they were.
    [InlineData(SourceCodes.Dressup, "სანთელი oak", "christmas-decoration", "candles")]
    [InlineData(SourceCodes.Dressup, "LED garland", "toys", "christmas-lights")]
    [InlineData(SourceCodes.Topsport, "Puma პირსახოცი", "shoes", "towels")]
    [InlineData(SourceCodes.Biblusi, "ბარბის ოცნების სახლი", "presents", "dolls")]
    // Used goods come only from a list of them, never from words of a title.
    [InlineData(SourceCodes.Pricechek, "Used iPhone 15 128GB", "tech", "phones")]
    [InlineData(SourceCodes.Alta, "Refurbished laptop Lenovo T14", "laptops", "laptops")]
    public void The_kind_fits_to_the_shop_and_its_list(string source, string title, string list, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(source, null, title, list).Code);

    [Fact]
    public async Task A_code_of_the_maker_with_8_digits_is_no_barcode()
    {
        await ReadAsync(SourceCodes.Dressup, Day, new ShopDraft("1", "Puma shoes", 200) { ShopCode = "dressup", Brand = "Puma", MakerCode = "68838782" });
        Assert.Null((await ItemAsync("1")).Barcode);
        await ReadAsync(SourceCodes.Domino, Day, new ShopDraft("2", "Puma shoes", 200) { ShopCode = "domino", MakerCode = "4860008432342" });
        Assert.Equal("4860008432342", (await ItemAsync("2")).Barcode);
        await ReadAsync(SourceCodes.Zgapari, Day, new ShopDraft("3", "წვენი/ჰეფი დეი ვაშლი 1ლ", 4) { ShopCode = "zgapari", Barcode = "90087011" });
        Assert.Equal("90087011", (await ItemAsync("3")).Barcode); // one that a site calls so
    }

    [Theory]
    [InlineData("TVC Series for Samsung Galaxy S25 Ultra Magnetic Phone Case", null)]
    [InlineData("Strap compatible with Samsung Watch", null)]
    [InlineData("Samsung Galaxy S25 Ultra", "Samsung")]
    [InlineData("Samsung case for Samsung Galaxy", "Samsung")]
    public async Task A_maker_after_for_is_no_brand(string title, string? brand)
    {
        await ReadAsync(SourceCodes.Pricechek, Day, new ShopDraft("1|alta", title, 50) { ShopName = "Alta" });
        Assert.Equal(brand, (await ItemAsync("1|alta")).Brand);
    }

    [Theory]
    [InlineData("Soflis Nobati", "Soplis Nobati")]
    [InlineData("ბელაკტი", "Belakt")]
    [InlineData("Nistimo", "Nostimo")]
    [InlineData("Prem Pishi", "Premfish")]
    [InlineData("Iakobsi", "Jacobs")]
    [InlineData("Mak Kope", "MacCoffee")]
    [InlineData("NESCAFÉ", "Nescafe")]
    [InlineData("\"Saamo\" 15%", "Saamo")]
    public void One_brand_has_one_spelling(string seen, string brand) => Assert.Equal(brand, ShopBrands.Name(seen));

    [Fact]
    public async Task A_brand_between_slashes_counts_when_another_site_names_it()
    {
        ShopDraft Milk(string id, string title) => new(id, title, 4.95m) { ShopCode = "zgapari" };
        await ReadAsync(SourceCodes.Zgapari, Day, Milk("a", "რძე/სანტე 2.5%/1ლ"));
        Assert.Null((await ItemAsync("a")).Brand);
        await ReadAsync(SourceCodes.Ekalata, Day, new ShopDraft("1", "რძე სანტე 2.5% 1ლ", 5) { ShopCode = "nikora", Brand = "Sante", SiteKind = "milk" });
        await ReadAsync(SourceCodes.Zgapari, Day, Milk("a", "რძე/სანტე 2.5%/1ლ"), Milk("b", "რძე/ნატურალური/1ლ"));
        Assert.Equal(("Sante", null), ((await ItemAsync("a")).Brand, (await ItemAsync("b")).Brand));
        Assert.Equal((await ItemAsync("1")).ProductId, (await ItemAsync("a")).ProductId);
    }

    [Fact]
    public async Task The_site_of_a_shop_and_ekalata_show_one_thing()
    {
        ShopDraft Beer(string id, string title, string? barcode = null) => new(id, title, 12.7m) { ShopCode = "zgapari", Barcode = barcode };
        await ReadAsync(SourceCodes.Ekalata, Day, Beer("1", "ლუდი უცნობი - პეტის ბოთლი 2.5 ლ") with { SiteKind = "beer", Brand = "Ucnobi" }, Beer("2", "ლუდი სხვა 2.5 ლ") with { SiteKind = "beer" });
        await ReadAsync(SourceCodes.Zgapari, Day, Beer("a", "ლუდი უცნობი - პეტის ბოთლი 2.5 ლ", "4860008432342"), Beer("b", "ლუდი უცნობი ბოთლი 2.5 ლ"));
        Assert.Equal((await ItemAsync("1")).ProductId, (await ItemAsync("a")).ProductId);
        Assert.Equal(3, (await ItemsAsync()).Select(i => i.ProductId).Distinct().Count());
    }

    [Fact]
    public async Task Two_numbers_of_one_shop_with_one_name_stay_two_also_next_to_ekalata()
    {
        ShopDraft Beer(string id, decimal price) => new(id, "ლუდი უცნობი - პეტის ბოთლი 2.5 ლ", price) { ShopCode = "zgapari", SiteKind = id == "1" ? "beer" : null };
        for (var day = 0; day < 3; day++)
        {
            await ReadAsync(SourceCodes.Zgapari, Day.AddDays(day), Beer("a", 4), Beer("b", 5));
            await ReadAsync(SourceCodes.Ekalata, Day.AddDays(day), Beer("1", 4));
        }
        var products = (await ItemsAsync()).ConvertAll(i => i.ProductId);
        Assert.Equal(3, products.Distinct().Count()); // which of the two ekalata means, nobody knows
        await ReadAsync(SourceCodes.Zgapari, Day.AddDays(3), Beer("a", 4), Beer("b", 5));
        await ReadAsync(SourceCodes.Ekalata, Day.AddDays(3), Beer("1", 4));
        Assert.Equal(products, (await ItemsAsync()).ConvertAll(i => i.ProductId)); // and nobody changes places from day to day
    }

    [Fact]
    public async Task Two_toothbrushes_with_nothing_but_their_kind_are_two()
    {
        ShopDraft Brush(string id, string shop) => new(id, "კბილის ჯაგრისი", 2.5m) { ShopCode = shop, SiteKind = "toothbrush", Brand = "Aquafresh", SizeAmount = 1, SizeUnit = "pcs" };
        await ReadAsync(SourceCodes.Ekalata, Day, Brush("1", "magniti"), Brush("2", "daily"));
        Assert.NotEqual((await ItemAsync("1")).ProductId, (await ItemAsync("2")).ProductId);
    }

    private async Task LookAsync(string id, int day, decimal? price, ShopStock stock = ShopStock.InStock)
    {
        var item = await ItemAsync(id);
        await using var db = Db();
        Assert.NotNull(await new ShopIngestor(db).LookAsync(item.Id, price, stock, ShopData.At(Day.AddDays(day)), default));
    }

    [Fact]
    public async Task A_page_without_an_old_price_makes_no_sale_price_normal()
    {
        ShopDraft Shoe(decimal price, decimal? old) => new("1", "Puma shoes", price) { ShopCode = "dressup", OldPrice = old, KindCode = "shoes", Brand = "Puma", Sizes = [new("42", true)] };
        await ReadAsync(SourceCodes.Dressup, Day, Shoe(100, 150));
        foreach (var day in new[] { 3, 8, 13, 18, 23 })
            await LookAsync("1", day, 80);
        var item = await ItemAsync("1");
        Assert.Equal([(100m, true, 1), (80m, true, 5)], item.Prices.Select(p => (p.Price, p.Reduced, p.LookDays)));
        // What it is stays as it was.
        Assert.Equal(("Puma shoes", "shoes", "Puma", "42", (decimal?)null), (item.Title, item.KindCode, item.Brand, item.Sizes[0].Name, item.OldPrice));
        await LookAsync("1", 24, 150);
        Assert.Equal((150m, false), (await ItemAsync("1")).Prices[^1] is var normal ? (normal.Price, normal.Reduced) : default);
    }

    [Fact]
    public async Task A_look_at_the_same_price_moves_only_its_end_and_brings_it_back()
    {
        await ReadAsync(SourceCodes.Dressup, Day, new ShopDraft("1", "Puma shoes", 100) { ShopCode = "dressup", OldPrice = 150 });
        await using (var db = Db())
            await db.ShopItems.ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, Day.AddDays(1)).SetProperty(i => i.ListKey, "a"));
        await LookAsync("1", 2, null);
        var item = await ItemAsync("1");
        Assert.Equal((null, null, 150m, Day.AddDays(2)), (item.GoneOn, item.ListKey, item.OldPrice, item.SeenOn));
        Assert.Equal((100m, true, 2), Assert.Single(item.Prices) is var only ? (only.Price, only.Reduced, only.LookDays) : default);
        await LookAsync("1", 3, null, ShopStock.SoldOut);
        Assert.Equal((ShopState.SoldOut, 2), await ItemAsync("1") is var sold ? (sold.StateOf(Day.AddDays(3)), Assert.Single(sold.Prices).LookDays) : default);
    }

    [Fact]
    public async Task The_same_as_before_closes_the_time_between_two_looks()
    {
        await ReadAsync(SourceCodes.Dressup, Day, new ShopDraft("1", "Puma shoes", 100) { ShopCode = "dressup", OldPrice = 150 });
        await LookAsync("1", 8, null);
        await LookAsync("1", 22, null);
        Assert.Equal((100m, 150m, 3), Assert.Single((await ItemAsync("1")).Prices) is var only ? (only.Price, only.OldPrice, only.LookDays) : default);
        await LookAsync("1", 30, 100); // a price that was read says nothing about the 8 days before
        await LookAsync("1", 52, null); // and after so long nobody remembers
        Assert.Equal([3, 1, 1], (await ItemAsync("1")).Prices.Select(p => p.LookDays));
    }

    [Fact]
    public async Task What_a_shop_calls_reduced_elsewhere_is_reduced_without_its_word_for_it()
    {
        await ReadAsync(SourceCodes.Pricechek, Day, new ShopDraft("1|alta", "Dreame Styler", 50) { ShopName = "Alta", Reduced = true, SaysNoOldPrice = true });
        Assert.Equal((true, null), await ItemAsync("1|alta") is var item ? (item.Prices[0].Reduced, item.OldPrice) : default);
    }

    [Fact]
    public async Task The_number_of_the_shop_on_pricechek_joins_before_everything_else()
    {
        await ReadAsync(SourceCodes.Pricechek, Day, new ShopDraft("1|alta", "Dreame Styler", 399) { ShopName = "Alta", ShopRef = "alta:49161" });
        await ReadAsync("alta", Day, new ShopDraft("49161", "Styler, quite another title", 399) { ShopCode = "alta", Barcode = "4860008432342" }, new ShopDraft("49162", "Dreame Styler", 399) { ShopCode = "alta" });
        Assert.Equal((await ItemAsync("1|alta")).ProductId, (await ItemAsync("49161")).ProductId);
        Assert.NotEqual((await ItemAsync("1|alta")).ProductId, (await ItemAsync("49162")).ProductId);
    }

    [Fact]
    public async Task The_category_of_the_site_is_kept()
    {
        await ReadAsync(SourceCodes.Ekalata, Day, new ShopDraft("1", "პური", 1) { ShopCode = "nikora", SiteKind = "white_bread" });
        Assert.Equal("white_bread", (await ItemAsync("1")).SiteKind);
    }
}
