using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>"Save this page" with the product pages of real shops, cut on 4 December 2026.</summary>
public partial class StandardProductTests
{
    private static readonly Dictionary<string, string> NoMeta = [];

    private static ShopShownDto Shown(decimal amount, decimal letters = 20, bool crossedOut = false) => new(amount, false, crossedOut, letters);
    private static ShopShownDto Rate(decimal amount) => new(amount, true, false, 30);

    /// <param name="shown">The price, then the old one.</param>
    private static (StandardProduct? Product, string? Problem) Page(string fixture, string url, params decimal[] shown)
    {
        var html = SiteHarness.Fixture($"shops/{fixture}.html");
        var items = Script().Matches(html).Select(m => JsonNode.Parse(m.Groups[1].Value)!).SelectMany(n => n is JsonArray a ? a.Select(i => i!.AsObject()) : [n.AsObject()]).ToList();
        var meta = Meta().Matches(html).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        return StandardProduct.Read(new Uri(url), items, meta, [.. shown.Select((s, i) => Shown(s, crossedOut: i > 0))]);
    }

    private static (StandardProduct? Product, string? Problem) Read(string product, params ShopShownDto[] shown) =>
        StandardProduct.Read(new Uri("https://shop.ge/p/1"), [JsonNode.Parse(product)!.AsObject()], NoMeta, shown);

    private static string Product(string offers, string more = "") => $$"""{"@type":"Product","name":"Jacket"{{more}},"offers":{{offers}}}""";
    private static string Offer(string price, string more = "") => $$"""{"@type":"Offer","price":{{price}},"priceCurrency":"GEL"{{more}}}""";

    [Fact]
    public void Reads_the_product_pages_that_were_seen()
    {
        // A bare number, and the shop means one square metre: the customer is asked.
        Assert.Equal(new("ლამინატი Kaindl ET HG მუხა Uptown 1383x159x8 AC4/32", 40, "Kaindl", null, null, null, ShopStock.InStock),
            Page("product-domino", "https://www.domino.com.ge/products/x/", 40).Product);
        // The brand there is the company that brings it to Georgia.
        Assert.Equal(new("დეოდორანტი / სპრეი / აქსი ნოიტრონი / ლეზერ ქუქი / 150 მლ x 24", 8.29m, null, null, null, null, ShopStock.Unknown),
            Page("product-europroduct", "https://europroduct.ge/products/product/00558A8A0E", 8.29m, 13.90m).Product);
        Assert.Equal(new("ETAM - DESINVOLTE W24 - SHORTY", 49, "Etam", null, null, null, ShopStock.InStock), Page("product-dressup", "https://dressup.ge/ka/x.html", 49).Product);
        // A list with one product, and the title of the page as its name.
        Assert.Equal(new("Adidas მამაკაცის შარვალი Essentials Tapered Joggers", 50, "adidas", null, null, null, ShopStock.InStock),
            Page("product-topsport", "https://topsport.ge/ka/product/x", 50, 168).Product);
        Assert.Equal(new("კაპიუშონიანი ქალის დუტის ქურთუკი", 54, "LCW VISION", "8685003966489", null, "ქალი დუტის ქურთუკი", ShopStock.InStock),
            Page("product-lcwaikiki", "https://www.lcwaikiki.ge/x-o-5400406", 54).Product);
        // Without JSON-LD, only with the tags of OpenGraph.
        Assert.Equal(new("Bata ჩანთა", 99, "Bata", null, null, null, ShopStock.InStock), Page("product-icr", "https://icrshop.ge/product/bata-bag", 99).Product);
    }

    [Fact]
    public void A_page_with_many_prices_and_one_without_are_refused()
    {
        Assert.Equal(StandardProduct.SeveralPrices, Page("pricechek-product", "https://pricechek.ge/en/p/x", 1049).Problem);
        Assert.Equal(StandardProduct.NoProduct, Page("pricechek-discounts", "https://pricechek.ge/en/c/discounts", 399).Problem);
        Assert.Equal(StandardProduct.NoProduct, Page("gorgia-sale", "https://gorgia.ge/ka/sales/", 8.90m).Problem);
        Assert.Equal(StandardProduct.SeveralProducts,
            Read($$"""{"@graph":[{{Product(Offer("5"))}},{{Product(Offer("5")).Replace("Jacket", "Hat")}}]}""", Shown(5)).Problem);
    }

    [Fact]
    public void The_price_must_stand_on_the_page_and_a_rate_is_none()
    {
        var product = Product(Offer("599"));
        Assert.Equal(599, Read(product, Rate(50), Shown(599)).Product!.Price);
        Assert.Equal(StandardProduct.NotVisible, Read(product).Problem);
        Assert.Equal(StandardProduct.NotVisible, Read(product, Shown(699)).Problem);
        Assert.Equal(StandardProduct.NotVisible, Read(Product(Offer("50")), Rate(50), Shown(599)).Problem);
    }

    [Fact]
    public void The_data_can_still_have_the_price_of_before()
    {
        ShopShownDto price = Shown(99.95m, 28), old = Shown(159.95m, 16), other = Shown(20, 16), basket = Shown(0, 30);
        string data = Product(Offer("99.95")), late = Product(Offer("159.95"));
        Assert.Equal(99.95m, Read(data, old, price, other, basket, price).Product!.Price);
        Assert.Equal(99.95m, Read(data, price, old with { CrossedOut = true, LetterSize = 28 }).Product!.Price);
        // Crossed out, or only smaller than another one.
        Assert.Equal(StandardProduct.NotVisible, Read(late, old with { CrossedOut = true }).Problem);
        Assert.Equal(StandardProduct.NotVisible, Read(late, old with { CrossedOut = true, LetterSize = 28 }, price).Problem);
        Assert.Equal(StandardProduct.NotVisible, Read(late, old, price).Problem);
        // Two that look the same: nobody knows which one is right.
        Assert.Equal(StandardProduct.SeveralPrices, Read(data, price, old with { LetterSize = 28 }).Problem);
    }

    [Theory]
    [InlineData("""{"price":100,"priceCurrency":"USD"}""", StandardProduct.OtherCurrency)]
    [InlineData("""{"price":100,"itemCondition":"https://schema.org/UsedCondition"}""", StandardProduct.Used)]
    [InlineData("""{"price":100,"itemCondition":"RefurbishedCondition"}""", StandardProduct.Used)]
    [InlineData("""[{"price":100},{"price":120}]""", StandardProduct.SeveralPrices)]
    [InlineData("""{"lowPrice":100,"highPrice":120}""", StandardProduct.SeveralPrices)]
    [InlineData("""{"availability":"InStock"}""", StandardProduct.NoPrice)]
    [InlineData("""{"price":100,"itemCondition":"used"}""", StandardProduct.Used)]
    [InlineData("""{"price":"on request"}""", StandardProduct.NoPrice)]
    [InlineData("""{"price":"1,299"}""", StandardProduct.NoPrice)]
    [InlineData("null", StandardProduct.NoPrice)]
    public void Doubt_means_no(string offers, string problem) => Assert.Equal(problem, Read(Product(offers), Shown(100)).Problem);

    [Theory]
    [InlineData("""{"lowPrice":"100.00","highPrice":100}""")]
    [InlineData("""[{"price":100,"sku":"A-S"},{"price":100,"sku":"A-M"}]""")] // every size is an offer
    [InlineData("""{"@type":"AggregateOffer","offers":[{"price":100},{"price":100}]}""")]
    [InlineData("""{"priceSpecification":{"price":100,"priceCurrency":"GEL"}}""")]
    public void One_price_in_any_form_is_one(string offers) => Assert.Equal(100, Read(Product(offers), Shown(100)).Product!.Price);

    [Theory]
    [InlineData("""{"price":"1,299.00","priceCurrency":"gel","itemCondition":"new"}""")]
    [InlineData("""{"price":"1299,00","itemCondition":"New"}""")]
    [InlineData("""{"price":"1299.00","itemCondition":"http://schema.org/NewCondition"}""")]
    public void Usual_ways_to_write_it_are_understood(string offers)
    {
        Assert.Equal(1299, Read(Product(offers), Shown(1299)).Product!.Price);
        var tags = new Dictionary<string, string> { ["og:title"] = "TV", ["product:price:amount"] = "1,299.00", ["product:price:currency"] = "gel", ["product:condition"] = "New" };
        Assert.Equal(1299, StandardProduct.Read(new Uri("https://shop.ge/p/1"), [], tags, [Shown(1299)]).Product!.Price);
    }

    [Theory]
    [InlineData("\"Nike\"", "Nike")]
    [InlineData("""{"@type":"Brand","name":"Nike"}""", "Nike")]
    [InlineData("""[{"name":"Nike"}]""", "Nike")]
    [InlineData("\"Shop\"", null)] // the site itself
    [InlineData("\"shop.ge\"", null)]
    [InlineData("\"Best Seller\"", null)]
    [InlineData("\"Import Plus LLC\"", null)]
    [InlineData("\"Alltdoor\"", "Alltdoor")]
    public void A_seller_is_no_brand(string brand, string? expected) =>
        Assert.Equal(expected, Read(Product(Offer("5", ""","seller":{"name":"Best Seller"}"""), $",\"brand\":{brand}"), Shown(5)).Product!.Brand);

    [Fact]
    public void Only_the_code_of_the_maker_is_one()
    {
        var product = Read(Product(Offer("5"), ""","sku":"GK9224-S","mpn":"GK9224","@id":"x","gtin13":"4860001880034" """), Shown(5)).Product!;
        Assert.Equal(("GK9224", "4860001880034"), (product.MakerCode, product.Barcode));
        Assert.Null(Read(Product(Offer("5"), ",\"sku\":\"GK9224-S\""), Shown(5)).Product!.MakerCode);
    }

    [GeneratedRegex("""<script type="application/ld\+json"[^>]*>(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex Script();

    [GeneratedRegex("""<meta property="([^"]+)" content="([^"]*)">""")]
    private static partial Regex Meta();
}
