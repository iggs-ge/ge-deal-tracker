using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Device model keys from titles (docs/PLAN_0.10.md, sections 9.1 and 9.5). They only propose pairs: nothing is joined by them.</summary>
public class ShopModelTests
{
    /// <summary>The kind as a reading gives it from the title alone, at the price of a device.</summary>
    private static ShopDeviceKey? Key(string title, string? brand = null, string? kind = null) =>
        ShopModels.Of(kind ?? ShopKinds.Of(null, null, title, price: 2000).Code, brand, title);

    [Fact]
    public void The_same_phone_in_three_shops_has_one_key_and_a_name()
    {
        var keys = new[] { Key("Apple iPhone 15 128GB Black", "Apple"), Key("iPhone 15 128 GB (Blue)"), Key("Smartphone Apple iPhone 15 128GB Dual SIM") };
        Assert.All(keys, Assert.NotNull);
        Assert.Single(keys.Select(k => k!.Key).Distinct());
        Assert.Equal("Apple iPhone 15, 128 GB", keys[1]!.Shown);
    }

    [Theory]
    [InlineData("Apple iPhone 15 Pro 1TB", "Apple iPhone 15 Pro, 1 TB")]
    [InlineData("Apple iPhone 15 Pro 1024GB", "Apple iPhone 15 Pro, 1 TB")]
    [InlineData("Apple iPhone 15 Pro 512GB", "Apple iPhone 15 Pro, 512 GB")]
    public void A_memory_of_a_terabyte_or_more_is_named_in_tb(string title, string shown) => Assert.Equal(shown, Key(title)!.Shown);

    [Theory]
    [InlineData("iPhone 15 Plus 128GB")]
    [InlineData("iPhone 15 Pro 128GB")]
    [InlineData("iPhone 15 256GB")]
    public void Other_models_and_memories_have_other_keys(string title)
    {
        var other = Key(title);
        Assert.NotNull(other);
        Assert.NotEqual(Key("iPhone 15 128GB")!.Key, other.Key);
    }

    [Fact]
    public void Three_iphones_have_three_keys()
    {
        var keys = new[] { "iPhone 15 Plus 128GB", "iPhone 15 Pro 128GB", "iPhone 15 256GB" }.Select(t => Key(t)!.Key).ToList();
        Assert.Equal(3, keys.Distinct().Count());
    }

    [Theory]
    [InlineData("iPhone 15")] // no memory
    [InlineData("iPhone 15 Black")]
    [InlineData("Case for iPhone 15 128GB")] // a case
    [InlineData("Apple iPhone 15 128GB + AirPods")] // a set
    public void No_key(string title) => Assert.Null(Key(title));

    [Fact]
    public void A_samsung_with_its_ram_is_the_same_and_other_models_are_not()
    {
        var plain = Key("Samsung Galaxy S24 256GB")!;
        Assert.Equal(plain.Key, Key("Samsung Galaxy S24 8/256GB")!.Key);
        Assert.Equal("Samsung Galaxy S24, 256 GB", plain.Shown);
        var others = new[] { "Galaxy S24+ 256GB", "Galaxy S24 FE 256GB", "Galaxy S24 Ultra 256GB" }.Select(t => Key(t)!.Key).Append(plain.Key).ToList();
        Assert.Equal(4, others.Distinct().Count());
    }

    [Fact]
    public void Consoles_by_their_names_and_synonyms()
    {
        const string Consoles = "game-consoles";
        var digital = Key("Sony PlayStation 5 Slim Digital", kind: Consoles)!;
        Assert.Equal(digital.Key, Key("PS5 Slim Digital Edition", kind: Consoles)!.Key);
        Assert.Equal("Sony PlayStation 5 Slim Digital", digital.Shown);
        Assert.NotEqual(digital.Key, Key("PS5 Slim Disc", kind: Consoles)!.Key);
        Assert.NotEqual(digital.Key, Key("PlayStation 5 Pro", kind: Consoles)!.Key);
    }

    [Fact]
    public void A_watch_needs_its_case()
    {
        const string Watches = "smart-watches";
        Assert.Equal(Key("Apple Watch Series 10 46mm Jet Black", kind: Watches)!.Key, Key("Apple Watch Series 10 46 mm Silver", kind: Watches)!.Key);
        Assert.NotEqual(Key("Apple Watch Series 10 42mm", kind: Watches)!.Key, Key("Apple Watch Series 10 46mm", kind: Watches)!.Key);
        Assert.Null(Key("Apple Watch Series 10", kind: Watches));
    }

    [Theory]
    [InlineData("laptops", "Apple MacBook Air 13 M2 8/256GB")] // laptops join by the maker code only
    [InlineData("phone-cases", "iPhone 15 128GB Silicone Case")]
    public void Other_kinds_have_none(string kind, string title) => Assert.Null(Key(title, kind: kind));

    [Fact]
    public void Tablets_have_keys_too()
    {
        var one = Key("Apple iPad 10.9 (10th generation) Wi-Fi 64GB Silver", kind: "tablets");
        Assert.NotNull(one);
        Assert.StartsWith("apple|tablets|", one.Key, StringComparison.Ordinal);
    }
}
