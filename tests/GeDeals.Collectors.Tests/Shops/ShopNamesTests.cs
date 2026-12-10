using GeDeals.Core.Entities;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>The name a person reads: brand, model and memory when they are known (docs/PLAN_0.12.md, section 6, finding 7).</summary>
public class ShopNamesTests
{
    private const string Title = "ლეპტოპი Ekrani Book 15 16GB/512GB";

    private static ShopProduct Laptop(string? model, Dictionary<string, object>? facts = null) =>
        new() { KindCode = "laptops", Brand = "Ekrani", ModelCode = model, Facts = facts ?? [] };

    [Fact]
    public void Brand_model_and_memory_make_the_name()
    {
        Assert.Equal("Ekrani Book 15, 16/512", ShopNames.Display(Laptop("Book 15", new() { ["laptop-ram"] = 16m, ["drive"] = 512m }), Title));
    }

    [Fact]
    public void Two_laptops_of_one_brand_get_different_names()
    {
        var one = ShopNames.Display(Laptop("Book 15", new() { ["laptop-ram"] = 16m, ["drive"] = 512m }), Title);
        var other = ShopNames.Display(Laptop("Book 14", new() { ["laptop-ram"] = 8m, ["drive"] = 256m }), Title);
        Assert.Equal("Laptops, Ekrani, Book 15", ShopNames.Of(Laptop("Book 15"), Title)); // today both started with "Laptops, Ekrani"
        Assert.NotEqual(one, other);
    }

    [Fact]
    public void Without_a_model_the_name_stays_as_it_was()
    {
        // A title with no model word after the brand (one with them: A_georgian_title_names_the_model_by_the_latin_words_after_the_brand).
        const string Plain = "ლეპტოპი Ekrani 16GB/512GB";
        var product = Laptop(null, new() { ["laptop-ram"] = 16m, ["drive"] = 512m });
        Assert.Equal(ShopNames.Of(product, Plain), ShopNames.Display(product, Plain));
        var milk = new ShopProduct { KindCode = "milk", Brand = "Atena", Detail = "3.2%", SizeAmount = 1, SizeUnit = "l" };
        Assert.Equal("Milk, Atena, 3.2%, 1 l", ShopNames.Display(milk, "რძე"));
    }

    [Fact]
    public void Memory_alone_is_written_with_its_unit_and_a_model_that_names_its_brand_says_it_once()
    {
        var phone = new ShopProduct { KindCode = "phones", Brand = "Apple", ModelCode = "Apple iPhone 15", Facts = new() { ["memory"] = 128m } };
        Assert.Equal("Apple iPhone 15, 128 GB", ShopNames.Display(phone, "Apple iPhone 15 128GB"));
    }

    /// <summary>The model code is mostly the shop's article code (review, round 2): it names nothing, so the name stays as in 0.11.</summary>
    [Theory]
    [InlineData("sneakers", "Nike", "DV3337-200", "NIKE - AIR MAX DN")]
    [InlineData("shoes", "VANS", "VN000D5R17P", "VANS - Skate Old Skool 36 + GREEN/GUM")]
    [InlineData("other", "Xiaomi", "12116", "Xiaomi Smart Band 9 Black")]
    [InlineData("other", "Xiaomi", "15930", "ჭკვიანი სასწორი Xiaomi")]
    [InlineData("furniture", "Kave Home", "D00345NW11", "Lira ბეტონის ქოთანი, Ø40 სმ.")]
    [InlineData("other", "Canon", "8524B002AA", "Canon PG-545 Black")]
    public void A_maker_code_is_no_model_and_the_name_stays_as_it_was(string kind, string brand, string code, string title)
    {
        var product = new ShopProduct { KindCode = kind, Brand = brand, ModelCode = code };
        Assert.Equal(ShopNames.Of(product, title), ShopNames.Display(product, title));
    }

    /// <summary>
    /// The task test of 0.12: a Georgian title with an article code as model code ("EB15-512") kept "Laptops, Ekrani" for two different laptops. The
    /// Latin words after the brand in the title name it, up to a word that is no model word ("16/512").
    /// </summary>
    [Theory]
    [InlineData("ლეპტოპი Ekrani Book 15 16/512", "EB15-512", "Ekrani Book 15, 16/512")]
    [InlineData("ლეპტოპი Ekrani Pro 16 32GB/1TB", "EP16-1T", "Ekrani Pro 16, 16/512")]
    [InlineData("ლეპტოპი Ekrani Book 15 16/512", null, "Ekrani Book 15, 16/512")]
    public void A_georgian_title_names_the_model_by_the_latin_words_after_the_brand(string title, string? code, string name)
    {
        Assert.Equal(name, ShopNames.Display(Laptop(code, new() { ["laptop-ram"] = 16m, ["drive"] = 512m }), title));
    }

    [Theory]
    [InlineData("ლეპტოპი Ekrani 16/512")]
    [InlineData("ლეპტოპი 16/512")]
    [InlineData("ლეპტოპი EKRANI BOOK 15")]
    public void Without_model_words_after_the_brand_the_name_stays_as_it_was(string title)
    {
        var product = Laptop("EB15-512");
        Assert.Equal(ShopNames.Of(product, title), ShopNames.Display(product, title));
    }

    [Fact]
    public void A_latin_title_with_a_maker_code_keeps_its_title()
    {
        var shoe = new ShopProduct { KindCode = "sneakers", Brand = "Nike", ModelCode = "DV3337-200" };
        Assert.Equal("NIKE - AIR MAX DN", ShopNames.Display(shoe, "NIKE - AIR MAX DN"));
    }

    [Fact]
    public void A_phone_is_named_by_the_model_in_its_title_not_by_its_code()
    {
        var phone = new ShopProduct { KindCode = "phones", Brand = "Samsung", ModelCode = "SM-S921BZKG", Facts = new() { ["ram"] = 8m, ["memory"] = 256m } };
        Assert.Equal("Samsung Galaxy S24, 8/256", ShopNames.Display(phone, "Samsung Galaxy S24 8/256GB Onyx Black"));
    }

    [Fact]
    public void A_watch_keeps_its_case_size()
    {
        var watch = new ShopProduct { KindCode = "smart-watches", Brand = "Apple", ModelCode = "MXLR3" };
        Assert.Equal("Apple Watch Series 10, 46 mm", ShopNames.Display(watch, "Apple Watch Series 10 46mm Jet Black"));
    }
}
