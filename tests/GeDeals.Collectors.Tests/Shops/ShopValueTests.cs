using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Single values in the forms that the records of the shops have (docs/PLAN_MARKET.md, section 3.3).</summary>
public class ShopValueTests
{
    [Theory]
    [InlineData("1.999 ₾", 1999, "GEL", false)]
    [InlineData("1,999", 1999, null, false)]
    [InlineData("9.90", 9.9, null, false)]
    [InlineData("1 250,00 ₾", 1250, "GEL", false)]
    [InlineData("145 ₾", 145, "GEL", false)]
    [InlineData("43 €", 43, "EUR", false)]
    [InlineData("100 $", 100, "USD", false)]
    [InlineData("From 110 ₾", 110, "GEL", true)]
    [InlineData("110 ₾ - 200 ₾", 110, "GEL", true)]
    [InlineData("110 ₾ – 110 ₾", 110, "GEL", false)]
    public void An_amount_is_read(string text, decimal amount, string? currency, bool from) =>
        Assert.Equal((amount, currency, from), Money.Parse(text) is { } m ? (m.Amount, m.Currency, m.From) : default);

    [Theory]
    [InlineData("by agreement")]
    [InlineData("36 ₾ 26 ₾")] // which of them counts?
    [InlineData("145 ₾ - 50 $")]
    [InlineData(null)]
    public void What_is_not_clear_is_no_amount(string? text) => Assert.Null(Money.Parse(text));

    private static ShopDraft Read(ShopRow row, string body)
    {
        var site = new ShopSystemConnector(ShopSites.Complete(row));
        return Assert.Single(site.Read(site.Lists[0], 1, new SiteAnswer(HttpStatusCode.OK, body)).Drafts);
    }

    private static ShopRow Row(string system) => new() { Host = "made-up.ge", Name = "Made up", System = system, Group = "toys", Lists = [new("/goods?page={n}")], Id = "a@href", Title = "a", Link = "a@href", Price = ".new", Old = ".old", Currency = "GEL" };

    [Theory]
    [InlineData("9<sup>.90</sup>", 9.9)]
    [InlineData("500<sup>00</sup>", 500)]
    [InlineData("1.250<sup>00</sup>", 1250)]
    [InlineData("198<sup>00</sup>", 198)]
    public void Small_digits_behind_a_price_are_tetri(string price, decimal expected) =>
        Assert.Equal(expected, Read(Row("html") with { Card = ".card" }, $"<div class=\"card\"><a href=\"/p/1\">Thing</a><b class=\"new\">{price}</b></div>").Price);

    [Fact]
    public void The_price_is_never_the_crossed_out_one()
    {
        var read = Read(Row("html") with { Card = ".card" }, "<div class=\"card\"><a href=\"/p/1\">Lamp</a><b class=\"old\">36 ₾</b><b class=\"new\">26 ₾</b></div>");
        Assert.Equal((26m, 36m), (read.Price, read.OldPrice!.Value));
    }

    [Theory]
    [InlineData("\"price\":130,\"salePrice\":100", 100, 130)]
    [InlineData("\"price\":130,\"salePrice\":null", 130, null)]
    public void The_lower_price_counts_only_when_it_is_there(string prices, decimal price, int? old)
    {
        var read = Read(Row("json") with { Data = "json", Goods = "list", Id = "id", Title = "name", Link = "/p/{id}", Price = "salePrice ?? price", Old = "price" }, $$"""{"list":[{"id":7,"name":"Rod",{{prices}}}]}""");
        Assert.Equal((price, (decimal?)old), (read.Price, read.OldPrice));
    }

    [Theory]
    [InlineData(0, 145)]
    [InlineData(1, 14.5)]
    [InlineData(2, 1.45)]
    public void WooCommerce_says_how_many_digits_are_tetri(int minor, decimal expected)
    {
        var site = new ShopSystemConnector(ShopSites.Find("kubiki.ge")!);
        var body = $$$"""[{"id":1,"name":"Set","permalink":"https://kubiki.ge/p/1","prices":{"price":"145","regular_price":"145","currency_code":"GEL","currency_minor_unit":{{{minor}}}},"is_in_stock":true}]""";
        Assert.Equal(expected, Assert.Single(site.Read(site.Lists[0], 1, new SiteAnswer(HttpStatusCode.OK, body)).Drafts).Price);
    }

    [Fact]
    public void What_React_calls_undefined_is_no_value()
    {
        var row = Row("json") with { Data = "json", Id = "id", Title = "name", Link = null, Price = "price", Old = null, Brand = "brand", SoldOut = "out", FromAt = "from" };
        var draft = Read(row, """[{"id":1,"name":"Car","price":390,"brand":"$undefined","out":"$undefined","from":"$undefined"}]""");
        Assert.Equal((null, ShopStock.Unknown, false), (draft.Brand, draft.Stock, draft.PriceFrom));
    }

    /// <summary>One of its sizes is enough.</summary>
    [Theory]
    [InlineData("false", "true", ShopStock.InStock)]
    [InlineData("false", "false", ShopStock.SoldOut)]
    public void A_thing_is_sold_out_when_all_its_variants_are(string first, string second, ShopStock expected)
    {
        var row = new ShopRow { Host = "made-up.ge", Name = "Made up", System = "shopify", Group = "toys" };
        var draft = Read(row, $$"""{"products":[{"id":1,"title":"Boots","handle":"boots","variants":[{"price":"120.00","compare_at_price":"150.00","available":{{first}}},{"price":"90.00","compare_at_price":null,"available":{{second}}}]}]}""");
        Assert.Equal((90, true, expected), (draft.Price, draft.PriceFrom, draft.Stock));
    }

    /// <summary>"/product", "/product/index/18", "/product/index/36".</summary>
    [Fact]
    public void A_list_that_counts_its_goods_has_pages_too()
    {
        var site = new ShopSystemConnector(ShopSites.Complete(Row("html") with { Card = ".card", Size = 2, Lists = [new("/product/index/{start}") { First = "/product" }] }));
        var (list, card) = (site.Lists[0], """<div class="card"><a href="/p/1">Thing</a><b class="new">5</b></div>""");
        Assert.Equal(("/product", "/product/index/2", true), (site.PathOf(list, 1), site.PathOf(list, 2), list.LastPage > 1));
        Assert.True(site.Read(list, 1, card + card).HasNext);
        Assert.False(site.Read(list, 2, card).HasNext);
    }

    /// <summary>Nobody says if it is the price of one tile, of a box or of a square metre. A cup of porcelain is a piece.</summary>
    [Theory]
    [InlineData("პორცელანი 60X120 MARBLE", true)]
    [InlineData("Marble 600 x 1200 მმ, პორცელანი", true)]
    [InlineData("კერამოგრანიტი 60x120", true)]
    [InlineData("პორცელანის ჭიქა 250 მლ", false)]
    [InlineData("პორცელანის თეფში 20x20 სმ", false)]
    [InlineData("სარკე 60x120", false)]
    public void Tiles_have_no_price_for_a_piece(string title, bool expected) => Assert.Equal(expected, Money.NeedsUnit(title, null));

    // ---- new, used, copy ----

    private static ShopCondition Condition(string title, string? said = null, string? categories = null, string? code = null, ShopRowCondition? shop = null, ShopRowCopy? copy = null, Dictionary<string, string>? attributes = null) =>
        ShopConditions.Of(attributes ?? [], title, categories, said, code, shop, copy);

    [Theory]
    [InlineData("MSI Radeon RX 5500 XT", "მეორადი", ShopCondition.Used)]
    [InlineData("Fender T-Bucket", "მეორადი/კარგი", ShopCondition.Used)]
    [InlineData("iPhone 13", "USED (A)", ShopCondition.Used)]
    [InlineData("HP OmniBook", "OPEN BOX", ShopCondition.Opened)]
    [InlineData("HP OmniBook", "New", ShopCondition.New)]
    [InlineData("HP OmniBook", "like a dream", ShopCondition.NotSaid)]
    [InlineData("ელექტრო გიტარა YAMAHA BL (copy)", null, ShopCondition.Copy)]
    [InlineData("Copy paper A4, 500", null, ShopCondition.New)]
    [InlineData("Wall outlet, white", null, ShopCondition.New)]
    [InlineData("Intel Core i5-12400F Tray", null, ShopCondition.Opened)]
    [InlineData("Oven tray 40 cm", null, ShopCondition.New)]
    public void The_condition_of_a_thing(string title, string? said, ShopCondition expected) => Assert.Equal(expected, Condition(title, said));

    [Theory]
    [InlineData("მეორადი, ახალი", ShopCondition.Used)]
    [InlineData("რეპლიკა სუნამოები, New Arrivals", ShopCondition.Copy)]
    [InlineData("აუთლეტი, ახალი", ShopCondition.Opened)]
    [InlineData("ტელეფონები, ახალი და მეორადი", ShopCondition.New)]
    public void Each_category_speaks_for_itself(string categories, ShopCondition expected) => Assert.Equal(expected, Condition("iPhone 13", categories: categories));

    [Fact]
    public void What_a_shop_says_of_all_its_goods()
    {
        Assert.Equal(ShopCondition.NotSaid, Condition("Acer Aspire 16", shop: ShopRowCondition.NotSaid));
        Assert.Equal(ShopCondition.Used, Condition("iPhone 13", shop: ShopRowCondition.Used));
        Assert.Equal(ShopCondition.Opened, Condition("LG 55UQ", code: "LG-55-RMA2"));
        Assert.Equal(ShopCondition.Ad, Condition("მეორადი საბურავი", shop: ShopRowCondition.Ad));
        var perfume = ShopSites.Find("ciel.ge")!.Copy;
        Assert.Equal((ShopCondition.Copy, ShopCondition.New), (Condition("Bianco Latte", categories: "რეპლიკა სუნამოები", copy: perfume), Condition("Le Labo", categories: "სუნამოები", copy: perfume)));
        var cards = ShopSites.Find("corners.ge")!.Copy!;
        ShopCondition Cards(string? quality) => Condition("Yu-Gi-Oh!", copy: cards, attributes: quality is null ? [] : new() { [cards.Attribute!] = quality });
        Assert.Equal((ShopCondition.New, ShopCondition.Copy, ShopCondition.NotSaid), (Cards("ორიგინალი"), Cards("რეპლიკა"), Cards(null)));
        Assert.Equal(ShopCondition.New, Condition("AGV K1 Rossi replica", copy: ShopSites.Find("dreamride.ge")!.Copy)); // a design
    }
}
