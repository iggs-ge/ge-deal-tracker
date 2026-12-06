using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Which prices belong to one product (docs/TECHNICAL_SHOPS.md, section 5).</summary>
public class ShopIdentityTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private async Task<long[]> ProductsAsync(string readOn, params ShopDraft[] drafts)
    {
        await ReadAsync(readOn, Day, drafts);
        var items = await ItemsAsync();
        return [.. drafts.Select(d => items.Single(i => i.ExternalId == d.ExternalId).ProductId)];
    }

    private static ShopDraft Ekalata(string id, string shop, string title, decimal price, string? brand = null, string kind = "milk") =>
        new(id, title, price) { ShopCode = shop, SiteKind = kind, Brand = brand, Place = ShopPlace.ChainOffer };

    [Fact]
    public async Task A_barcode_joins_two_shops_whatever_their_titles_say()
    {
        var own = await ProductsAsync(SourceCodes.Nabiji, new ShopDraft("a", "რძე \"სოფლის ნობათი\" პასტერიზებული 3,2% 900მლ", 3.99m) { ShopCode = "2nabiji", Barcode = "4860008432342" });
        var other = await ProductsAsync(SourceCodes.Zgapari, new ShopDraft("b", "რძე/სოფლის ნობათი 3.2% 900მლ პეტი", 4.5m) { ShopCode = "zgapari", Barcode = "4860008432342" });
        Assert.Equal(own, other);
        Assert.Equal("Milk, Soplis Nobati, 3.2%, 900 ml", ShopNames.Of((await ItemsAsync())[0].Product!, "რძე"));
    }

    [Fact]
    public async Task The_same_barcode_with_two_sizes_stays_two()
    {
        var first = await ProductsAsync(SourceCodes.Nabiji, new ShopDraft("a", "Cola 1 l", 2) { ShopCode = "2nabiji", Barcode = "4860008432342" });
        var second = await ProductsAsync(SourceCodes.Zgapari, new ShopDraft("b", "Cola 2 l", 3) { ShopCode = "zgapari", Barcode = "4860008432342" });
        Assert.NotEqual(first, second);
        // Without a size it is the same barcode and nothing speaks against it.
        Assert.Equal(first, await ProductsAsync(SourceCodes.Domino, new ShopDraft("c", "Cola", 3) { ShopCode = "domino", Barcode = "4860008432342" }));
    }

    private async Task<long> TypeAsync(string title, decimal price, string? barcode, long? product = null)
    {
        await using var db = Db();
        return (await new ShopIngestor(db).TypeAsync(
            new("", title, price) { ShopName = "Bazari", KindCode = "cola", Barcode = barcode, Place = ShopPlace.Typed }, product, ShopData.At(Day), default))!.Value.Item.ProductId;
    }

    [Fact]
    public async Task A_typed_price_with_a_wrong_size_does_not_keep_shops_apart()
    {
        var typed = await TypeAsync("Pepsi 1 l", 2, "4860001880034");
        ShopDraft Pepsi(string shop, decimal price) => new(shop, "\"პეპსი\" 2,0ლ", price) { ShopCode = shop, Barcode = "4860001880034" };
        Assert.Equal([typed], await ProductsAsync(SourceCodes.Nabiji, Pepsi("2nabiji", 3)));
        Assert.Equal([typed], await ProductsAsync(SourceCodes.Zgapari, Pepsi("zgapari", 2.5m)));
        // The name of the product is that of the shops too, so a bottle of 1 l without a barcode does not come to those of 2 l.
        Assert.NotEqual([typed], await ProductsAsync(SourceCodes.Ekalata, Ekalata("1", "nikora", "\"პეპსი\" 1ლ", 1.5m, kind: "other")));
        Assert.Equal([typed], await ProductsAsync(SourceCodes.Ekalata, Ekalata("2", "nikora", "\"პეპსი\" 2ლ", 2.9m, kind: "other")));
    }

    [Fact]
    public async Task A_thing_that_leaves_a_typed_barcode_does_not_take_it_along()
    {
        var typed = await TypeAsync("Pepsi 2 l", 2, "4860001880034");
        var pepsi = new ShopDraft("a", "\"პეპსი\" 2,0ლ", 3) { ShopCode = "2nabiji" };
        Assert.Equal([typed], await ProductsAsync(SourceCodes.Nabiji, pepsi)); // by its name
        Assert.NotEqual([typed], await ProductsAsync(SourceCodes.Nabiji, pepsi with { Barcode = "4860112001076" }));
        Assert.Equal([typed], await ProductsAsync(SourceCodes.Zgapari, new ShopDraft("b", "Pepsi", 3) { ShopCode = "zgapari", Barcode = "4860001880034" }));
    }

    [Fact]
    public async Task The_number_that_a_shop_gave_itself_joins_nothing()
    {
        var ids = await ProductsAsync(SourceCodes.Nabiji, new ShopDraft("a", "კიტრი (იმპ) 1კგ", 2) { ShopCode = "2nabiji", Barcode = "2102285000008" });
        Assert.NotEqual(ids, await ProductsAsync(SourceCodes.Zgapari, new ShopDraft("b", "კიტრი 1კგ", 2) { ShopCode = "zgapari", Barcode = "2102285000008" }));
    }

    [Fact]
    public async Task The_same_name_in_two_chains_is_one_product_and_two_rows_of_one_chain_are_two()
    {
        var ids = await ProductsAsync(SourceCodes.Ekalata,
            Ekalata("1", "nikora", "რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", 3.99m),
            Ekalata("2", "spar", "რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", 4.29m),
            Ekalata("3", "spar", "რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", 4.39m),
            Ekalata("4", "spar", "რძე პასტერ 3.2% 930მლ ბთლ სოფ ნობათი", 4.49m));
        Assert.Equal(ids[0], ids[1]);
        Assert.Equal(4, ids.Append(-1).Distinct().Count());
    }

    [Fact]
    public async Task Cola_and_black_cola_are_two()
    {
        var ids = await ProductsAsync(SourceCodes.Nabiji,
            new ShopDraft("1", "გამაგრილებელი სასმელი \"პეპსი\" ბლექი 2,0ლ", 3) { ShopCode = "2nabiji" },
            new ShopDraft("2", "\"პეპსი\" 2,0ლ", 3) { ShopCode = "2nabiji" });
        Assert.NotEqual(ids[0], ids[1]);
        // The same with and without the words that every cola can have.
        Assert.Equal(ids[1], (await ProductsAsync(SourceCodes.Zgapari, new ShopDraft("3", "გაზ.სასმელი /პეპსი კოლა/ 2ლ", 3.1m) { ShopCode = "zgapari" }))[0]);
        Assert.Equal(["Cola, Pepsi, black, 2 l", "Cola, Pepsi, 2 l", "Cola, Pepsi, 2 l"], (await ItemsAsync()).Select(i => ShopNames.Of(i.Product!, i.Title)));
    }

    [Fact]
    public async Task Without_a_brand_or_a_size_a_name_joins_nothing()
    {
        var ids = await ProductsAsync(SourceCodes.Ekalata,
            Ekalata("1", "nikora", "რძე 2.5% 1ლ", 3), Ekalata("2", "spar", "რძე 2.5% 1ლ", 3),
            Ekalata("3", "nikora", "რძე სოფ ნობათი", 3), Ekalata("4", "spar", "რძე სოფ ნობათი", 3));
        Assert.Equal(4, ids.Distinct().Count());
    }

    [Fact]
    public async Task Colours_of_one_model_share_the_model_and_not_the_product()
    {
        var ids = await ProductsAsync(SourceCodes.Dressup,
            new ShopDraft("1", "Coat", 159.95m) { ShopCode = "dressup", Brand = "VERO MODA", MakerCode = "10349777 Light Grey", SiteKind = "პალტო" },
            new ShopDraft("2", "Coat", 159.95m) { ShopCode = "dressup", Brand = "VERO MODA", MakerCode = "10349777 Black", SiteKind = "პალტო" },
            new ShopDraft("3", "Coat", 159.95m) { ShopCode = "dressup", Brand = "VERO MODA", MakerCode = "10341111 Black", SiteKind = "პალტო" });
        Assert.Equal(3, ids.Distinct().Count());
        var products = (await ItemsAsync()).ConvertAll(i => i.Product!);
        Assert.Equal(products[0].ModelKey, products[1].ModelKey);
        Assert.NotEqual(products[0].ModelKey, products[2].ModelKey);
        Assert.Equal("Light Grey", products[0].Colour);
        // The same code with the same brand is the same thing in another shop.
        Assert.Equal(ids[1], (await ProductsAsync(SourceCodes.Topsport, new ShopDraft("9", "Vero Moda coat", 150) { ShopCode = "topsport", Brand = "Vero Moda", MakerCode = "10349777-BLACK" }))[0]);
    }

    [Fact]
    public async Task Pricechek_has_put_its_shops_together_already()
    {
        ShopDraft Row(string id, string name, string shop, decimal price) =>
            new(id, name, price) { ShopName = shop, SiteKind = "Computers", Place = ShopPlace.SeenOnPricechek };
        var ids = await ProductsAsync(SourceCodes.Pricechek,
            Row("v1|alta", "Apple MacBook Air 13, 256GB", "Alta", 2999), Row("v1|zoommer", "Apple MacBook Air 13, 256GB", "Zoommer", 3099),
            Row("v2|alta", "Apple MacBook Air 13, 256GB", "Alta", 3499));
        Assert.Equal(ids[0], ids[1]);
        Assert.NotEqual(ids[0], ids[2]);
        Assert.Equal(["alta", "zoommer", "alta"], (await ItemsAsync()).Select(i => i.ShopCode));
    }

    [Fact]
    public async Task A_barcode_that_comes_later_separates_what_only_had_the_same_name()
    {
        ShopDraft Cola(string id, string shop, string? barcode) => new(id, "\"iCola\" 2,0ლ", 2) { ShopCode = shop, Barcode = barcode };
        var one = await ProductsAsync(SourceCodes.Nabiji, Cola("a", "2nabiji", null));
        Assert.Equal(one, await ProductsAsync(SourceCodes.Zgapari, Cola("b", "zgapari", null)));
        Assert.Equal(one, await ProductsAsync(SourceCodes.Nabiji, Cola("a", "2nabiji", "4860112001076")));
        Assert.NotEqual(one, await ProductsAsync(SourceCodes.Zgapari, Cola("b", "zgapari", "4860001880034")));
        await using var db = Db();
        Assert.Equal(2, await db.ShopProducts.CountAsync(p => p.Items.Any()));
    }
}
