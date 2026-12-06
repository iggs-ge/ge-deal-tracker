using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Help with typing, and what Enter opens (docs/PLAN_0.8.md, section 5.2).</summary>
public class ShopSuggestTests(TestDatabase database) : ShopTest(database)
{
    private static ShopDraft Goods(string shop, string id, string title, decimal price, string? kind = null, string? brand = null) => new(id, title, price)
    {
        ShopCode = shop, KindCode = kind, Brand = brand, Url = $"https://www.{shop}.ge/product/{id}?utm_source=mail&color=1",
    };

    private async Task ReadShopsAsync()
    {
        await ReadAsync("2nabiji", Goods("2nabiji", "milk", "რძე \"ატენა\" 3,2% 1000მლ", 4), Goods("2nabiji", "coke", "კოკა კოლა 2ლ", 3), Goods("2nabiji", "coke1", "კოკა კოლა 1ლ", 2),
            Goods("2nabiji", "pepsi", "\"პეპსი\" 2,0ლ", 3), Goods("2nabiji", "coffee", "ყავა ნესკაფე კლასიკი 95გრ", 9));
        await ReadAsync("dressup", Goods("dressup", "jacket", "Puma Winter Jacket", 189, "jackets", "Puma"),
            Goods("dressup", "boots", "Timberland boots", 399, "boots", "Timberland") with { Sizes = [new("42", true), new("43", false)] },
            Goods("dressup", "boots2", "Geox Men's Winter", 299, "boots", "Geox") with { Sizes = [new("42", true)] });
        await ReadAsync("gorgia", Goods("gorgia", "tv", "TV Samsung 55 QLED", 1500, "tvs", "Samsung"), Goods("gorgia", "board", "MSI mainboard with fan connector", 400, "computer-parts"),
            Goods("gorgia", "case", "Samsung TV remote case", 20, "phone-accessories"), Goods("gorgia", "protector", "iPhone 15 screen protector", 15, "phone-accessories"),
            Goods("gorgia", "phone", "Apple iPhone 15 128GB", 2500, "phones", "Apple"), Goods("gorgia", "robot", "Robot for floors", 900, "vacuum-cleaners"));
        await ReadAsync("biblusi", Goods("biblusi", "book", "The Jake Tales", 30, "books"),
            Goods("biblusi", "book2", "ჟაკ ლე გოფი - შუა საუკუნეები", 25, "books"));
        await ReadAsync("topsport", Goods("topsport", "shoes", "Nike Pegasus", 300, "shoes", "Nike"), Goods("topsport", "coat", "Nike Windrunner", 200, "jackets", "Nike"), Goods("topsport", "bare", "Nike", 90, "jackets", "Nike"));
    }

    private Task<ShopSuggestDto> SuggestAsync(string? q, ShopSuggestFor wanted = ShopSuggestFor.Search, string? kind = null, ShopAudience? whom = null) =>
        ViewAsync(v => v.SuggestAsync(q, wanted, kind, whom, default));
    private async Task<string?> EnterAsync(string q) => (await ViewAsync(v => v.SearchAsync(q, default))).FirstAnswer;

    [Fact]
    public async Task Enter_opens_only_what_was_typed()
    {
        await ReadShopsAsync();
        foreach (var (question, opens) in new[]
                 {
                     ("samsung tv", "/shops/kind/tvs?brand=Samsung"), ("tv", "/shops/kind/tvs"), ("boots 42", "/shops/kind/boots?size=42"), ("coca cola 2l", "/shops/kind/cola?brand=Coca-Cola&size=2%20l"),
                     ("boots", "/shops/kind/boots"), ("cola 2l", "/shops/kind/cola?size=2%20l"), ("hoover", "/shops/kind/vacuum-cleaners"),
                     ("atena", "/shops/kind/milk?brand=Atena"), ("nike shoes", "/shops/kind/shoes?brand=Nike"), // all that Atena has here is milk
                     // No phone case, no mainboard, no book, and no empty kind.
                     ("iphone 15", null), ("fan", null), ("jaket", null), ("mlik", null), ("boots 43", null), ("laptop", null), ("notebook", null), ("milk for cats", null), ("", null), ("42", null),
                     // A brand with several kinds: none of them was typed.
                     ("nike", null), ("samsung", null), ("nike pegasus", $"/shops/products/{(await ItemAsync("shoes")).ProductId}"),
                 })
            Assert.Equal((question, opens), (question, await EnterAsync(question)));
    }

    [Fact]
    public async Task Enter_takes_no_other_spelling_of_a_word_that_is_near_a_kind()
    {
        await ReadShopsAsync();
        // With a pan and a ჟაკეტი in the shops, "fan" and "jaket" found them through the spellings for Georgian in Latin letters.
        await ReadAsync("domino", Goods("domino", "pan", "Tefal frying pan 24 cm", 60, "pots-pans"), Goods("domino", "cardigan", "ქალის ჟაკეტი", 80, "sweaters"));
        foreach (var (question, opens) in new (string, string?)[] { ("fan", null), ("jaket", null), ("pan", "/shops/kind/pots-pans"), ("cardigan", "/shops/kind/sweaters") })
            Assert.Equal((question, opens), (question, await EnterAsync(question)));
    }

    [Fact]
    public async Task A_maker_or_model_word_is_kept()
    {
        await ReadShopsAsync();
        await ReadAsync("alta", Goods("alta", "ps", "Sony PlayStation 5 Slim console", 1800, "game-consoles"), Goods("alta", "horse", "კონსტრუქტორი ცხენი ბორბლებით", 40, "construction-sets"),
            Goods("alta", "recorder", "TP-Link VIGI 8 Channel Video Recorder", 380, "tech"));
        // Enter opens no whole kind for a word that names one maker or model.
        foreach (var question in new[] { "xbox", "lego", "iphone", "playstation" })
            Assert.Equal((question, (string?)null), (question, await EnterAsync(question)));
        // A brand is no other word that begins alike, and no word near it.
        var chanel = await SuggestAsync("chanel");
        Assert.Equal((null, 0), (chanel.DidYouMean, chanel.Products.Count));
        Assert.Empty((await ViewAsync(v => v.SearchAsync("chanel", default))).Products);
        // Words split by a space are the joined one.
        Assert.Equal("laptops", (await SuggestAsync("mac book")).Kinds[0].Code);
        Assert.Equal("Apple iPhone 15 128GB", (await SuggestAsync("i phone")).Products[0].Title);
        Assert.Equal("game-consoles", (await SuggestAsync("play station")).Kinds[0].Code);
    }

    [Theory]
    [InlineData("mlik", "milk", "milk")]
    [InlineData("cofee", "coffee", "coffee")]
    [InlineData("jaket", "jacket", "jackets")]
    [InlineData("vacum cleaner", "vacuum cleaner", "vacuum-cleaners")]
    [InlineData("telivision", "television", "tvs")]
    [InlineData("ქურთიკი", "ქურთუკი", "jackets")]
    public async Task A_wrong_letter_is_seen(string typed, string meant, string kind)
    {
        await ReadShopsAsync();
        var found = await SuggestAsync(typed);
        Assert.Equal(meant, found.DidYouMean);
        Assert.Contains(kind, ShopKinds.WithDescendants(found.Kinds[0].Code));
    }

    [Theory]
    [InlineData("milk")]
    [InlineData("jack")] // the beginning of a word
    [InlineData("რძის")]
    [InlineData("qwertyuiop")]
    [InlineData("tvv")] // too short for a guess
    [InlineData("iphone 15")]
    [InlineData("qurtuki")] // Georgian in other Latin letters
    [InlineData("gofi")]
    public async Task What_is_known_or_like_nothing_is_not_corrected(string typed)
    {
        await ReadShopsAsync();
        Assert.Null((await SuggestAsync(typed)).DidYouMean);
    }

    [Theory]
    [InlineData("milk", "milk", 0)]
    [InlineData("mlik", "milk", 1)]
    [InlineData("mil", "milk", 1)]
    [InlineData("miilk", "milk", 1)]
    [InlineData("malk", "milk", 1)]
    [InlineData("makl", "milk", 2)]
    public void Wrong_letters_are_counted(string a, string b, int distance) => Assert.Equal(distance, ShopSuggest.Distance(a, b));

    [Fact]
    public async Task An_accessory_comes_behind_the_thing_itself()
    {
        await ReadShopsAsync();
        Assert.Equal(["Apple iPhone 15 128GB", "iPhone 15 screen protector"], (await SuggestAsync("iphone 15")).Products.Select(p => p.Title));
        Assert.Equal(["TV Samsung 55 QLED", "Samsung TV remote case"], (await SuggestAsync("samsung tv")).Products.Select(p => p.Title));
        Assert.Equal("Samsung TV remote case", Assert.Single((await SuggestAsync("samsung case")).Products).Title);
        Assert.Equal(("tvs", 1, "Samsung"), (await SuggestAsync("samsung tv")).Kinds[0] is var kind ? (kind.Code, kind.PriceCount, kind.Brand) : default);
    }

    [Fact]
    public async Task What_was_understood_is_shown_as_filters()
    {
        await ReadShopsAsync();
        Assert.Equal(new("cola", "Cola", "Coca-Cola", "2 l", 1, "/shops/kind/cola?brand=Coca-Cola&size=2%20l"), (await SuggestAsync("coca cola 2l")).Understood);
        Assert.Equal(("boots", "42", 2), (await SuggestAsync("boots 42")).Understood is { } boots ? (boots.KindCode, boots.Size, boots.PriceCount) : default);
        Assert.Null((await SuggestAsync("iphone 15")).Understood);
    }

    [Fact]
    public async Task Each_field_has_its_own_suggestions()
    {
        await ReadShopsAsync();
        Assert.Equal(["2nabiji", "gorgia"], (await SuggestAsync("", ShopSuggestFor.Shop)).Shops.Take(2).Select(s => s.Value).Order());
        Assert.Equal(("2nabiji", "2 Nabiji", 5), Assert.Single((await SuggestAsync("ორი", ShopSuggestFor.Shop)).Shops) is var shop ? (shop.Value, shop.Name, shop.Count) : default);
        Assert.Equal("gorgia", Assert.Single((await SuggestAsync("gorg", ShopSuggestFor.Shop)).Shops).Value);
        Assert.Equal(["Geox", "Timberland"], (await SuggestAsync("", ShopSuggestFor.Brand, "boots")).Brands.Select(b => b.Name).Order());
        Assert.Equal("Timberland", Assert.Single((await SuggestAsync("timb", ShopSuggestFor.Brand)).Brands).Name);
        Assert.Equal([new("42", "42", 2)], (await SuggestAsync(null, ShopSuggestFor.Size, "boots")).Sizes); // 43 is sold out
        // Sizes of children are not those of women.
        await ReadAsync("topsport", Goods("topsport", "kids", "Nike kids shoes", 120, "shoes", "Nike") with { ForWhom = ShopAudience.Children, Sizes = [new("30", true)] },
            Goods("topsport", "women", "Nike women shoes", 220, "shoes", "Nike") with { ForWhom = ShopAudience.Women, Sizes = [new("38", true)] },
            Goods("topsport", "both", "Nike unisex shoes", 200, "shoes", "Nike") with { ForWhom = ShopAudience.Unisex, Sizes = [new("40", true)] });
        Assert.Equal(["30"], (await SuggestAsync(null, ShopSuggestFor.Size, "shoes", ShopAudience.Children)).Sizes.Select(s => s.Value));
        Assert.Equal(["38", "40"], (await SuggestAsync(null, ShopSuggestFor.Size, "shoes", ShopAudience.Women)).Sizes.Select(s => s.Value).Order());
        Assert.Equal(("boots", 0), (await SuggestAsync("boots", ShopSuggestFor.Kind)) is var kinds ? (kinds.Kinds[0].Code, kinds.Brands.Count) : default);
        Assert.Contains((await SuggestAsync("")).Kinds, k => k.PriceCount > 0); // examples that have something
        var empty = await SuggestAsync("laptop");
        Assert.Equal(("laptops", 0), (empty.Kinds[0].Code, empty.Kinds[0].PriceCount));
    }

    [Fact]
    public async Task A_pasted_address_is_looked_up_and_never_asked()
    {
        await ReadShopsAsync();
        var id = (await ItemAsync("boots")).ProductId;
        foreach (var link in new[] { "https://www.dressup.ge/product/boots?utm_source=mail&color=1", "https://dressup.ge/product/boots/?color=1&fbclid=abc#photos", "http://dressup.ge/product/boots?color=1",
                     "https://dressup.ge/product/boots?color=1&utm_campaign=" + new string('x', 1400) })
        {
            Assert.Equal((true, id, id), await SuggestAsync(link) is var found ? (found.IsLink, found.Link, Assert.Single(found.Products).ProductId) : default); // a field can offer it
            Assert.Equal($"/shops/products/{id}", await EnterAsync(link));
            Assert.Equal(id, Assert.Single((await PricesAsync(new(Q: link))).Lines).ProductId);
        }
        const string Unknown = "https://dressup.ge/product/other";
        Assert.Equal((true, null, 0), await SuggestAsync(Unknown) is var none ? (none.IsLink, none.Link, none.Products.Count) : default);
        Assert.Null(await EnterAsync(Unknown));
        Assert.Empty((await PricesAsync(new(Q: Unknown))).Lines);
    }

    [Fact]
    public async Task New_goods_are_known_at_once_and_old_ones_stay_by_day()
    {
        await using var db = NewContext();
        var words = new ShopWords();
        await ReadAsync("2nabiji", Goods("2nabiji", "milk", "რძე 1ლ", 4));
        Assert.Same(await words.GetAsync(db, Today, default), await words.GetAsync(db, Today, default));
        Assert.Equal(1, (await (await words.GetAsync(db, Today, default)).FindAsync(db, "milk", ShopSuggestFor.Search, null, null, default)).Kinds[0].PriceCount);
        await ReadAsync("2nabiji", Goods("2nabiji", "milk2", "რძე 2ლ", 7));
        Assert.Equal(2, (await (await words.GetAsync(db, Today, default)).FindAsync(db, "milk", ShopSuggestFor.Search, null, null, default)).Kinds[0].PriceCount);
        Assert.Equal(0, (await (await words.GetAsync(db, Today.AddDays(9), default)).FindAsync(db, "milk", ShopSuggestFor.Search, null, null, default)).Kinds[0].PriceCount);
    }
}
