using System.Diagnostics;
using System.Text.Json;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class ShopFactsTests
{
    private static Dictionary<string, object> Facts(string kind, string title, Dictionary<string, string>? fields = null, string? brand = null, string? source = null) =>
        ShopFacts.Read(kind, title, fields, brand, source).Facts;

    private static string? Fact(string kind, string title, string name, string? brand = null) => Facts(kind, title, brand: brand).TryGetValue(name, out var value) ? ShopFacts.Plain(value) : null;

    [Fact]
    public void The_file_fits_together()
    {
        Assert.All(ShopFacts.Kinds, k =>
        {
            Assert.NotNull(ShopKinds.Find(k.Key));
            Assert.All(k.Value.Facts, f => Assert.True(ShopFacts.All.ContainsKey(f), $"{k.Key}: {f}"));
            Assert.All(k.Value.Same ?? [], s => Assert.True(s is ShopFacts.Number or ShopFacts.Part || k.Value.Facts.Contains(s), $"{k.Key}: {s}"));
        });
        Assert.All(ShopFacts.All, f =>
        {
            Assert.Contains(ShopFacts.Kinds.Values, k => k.Facts.Contains(f.Key));
            Assert.NotEmpty(f.Value.Examples!);
        });
        // At least 40 kinds in 14 large groups, as the plan demands.
        static string Top(ShopKind kind) => kind.Parent is { } parent ? Top(ShopKinds.Get(parent)) : kind.Code;
        Assert.InRange(ShopFacts.Kinds.Count, 100, 1000);
        Assert.InRange(ShopFacts.Kinds.Keys.Select(k => Top(ShopKinds.Get(k))).Distinct().Count(), 14, 100);
    }

    public static TheoryData<string, string, string?> Examples()
    {
        var data = new TheoryData<string, string, string?>();
        foreach (var (name, fact) in ShopFacts.All)
            foreach (var example in fact.Examples!)
                data.Add(name, example[0].GetString()!, example[1].ValueKind == JsonValueKind.Null ? null : ShopFacts.Plain(example[1]));
        return data;
    }

    /// <summary>Titles of real shops, and the traps among them.</summary>
    [Theory]
    [MemberData(nameof(Examples))]
    public void Each_fact_finds_its_examples(string name, string title, string? value)
    {
        var kind = ShopFacts.Kinds.First(k => k.Value.Facts.Contains(name)).Key;
        Assert.Equal(value, Fact(kind, title, name, name == ShopFacts.Model ? ShopBrands.Of(null, title, ShopKinds.Get(kind)) : null));
    }

    /// <summary>Only facts of the kind that the thing has.</summary>
    [Fact]
    public void A_number_of_another_kind_is_no_fact()
    {
        Assert.False(Facts("engine-oil", "Motor Oil Rolf 5W – 40").ContainsKey("watts"));
        Assert.Empty(Facts("sunglasses", "Ray-Ban RX2223V 2144 54 W"));
        Assert.DoesNotContain("volt", string.Join(' ', Facts("tires", "Michelin 205/50 R17 93V").Keys));
        Assert.Null(Fact("tires", "Bicycle tyre 28x1.5", "tyre"));
    }

    [Fact]
    public void Two_values_are_not_known()
    {
        Assert.Null(Fact("perfume", "Natural Spray 30ml • 50ml • 100ml", "perfume-ml"));
        Assert.Null(Fact("sneakers", "Nike Black/White", "colour"));
        Assert.Equal("black", Fact("sneakers", "Nike შავი", "colour")); // of all shoes
    }

    /// <summary>The field of the shop is asked first, and its words are no model.</summary>
    [Fact]
    public void A_field_of_the_shop_wins()
    {
        Assert.Equal(512m, Facts("phones", "iPhone 15 256GB", new() { ["pa_storage"] = "512GB" })["memory"]);
        Assert.Equal(256m, Facts("phones", "iPhone 15", new() { ["Storage"] = "256" })["memory"]);
        Assert.Equal("black", Facts("phones", "iPhone 15", new() { ["ფერი"] = "შავი" })["colour"]);
        Assert.Equal(256m, Facts("phones", "iPhone 15 256GB", new() { ["Storage"] = "see below" })["memory"]);
    }

    [Fact]
    public void A_shop_can_fill_all_its_bottles()
    {
        Assert.Equal("filled by the shop", Facts("perfume", "Dior Sauvage 10 მლ", source: "surneli.ge")["bottle"]);
        Assert.Equal("full bottle", Facts("perfume", "Dior Sauvage 100 მლ სრული ფლაკონი", source: "surneli.ge")["bottle"]);
        Assert.False(Facts("perfume", "Dior Sauvage 100 ml", source: "velfrance.ge").ContainsKey("bottle"));
    }

    [Fact]
    public void Items_that_disagree_say_nothing()
    {
        var merged = ShopFacts.Merge([new Dictionary<string, object> { ["memory"] = 256m, ["colour"] = "black" }, new Dictionary<string, object> { ["memory"] = JsonSerializer.SerializeToElement(256), ["colour"] = "red" }]);
        Assert.Equal(["memory"], merged.Keys);
    }

    public static (string? Key, Dictionary<string, object> Facts) KeyOf(string kindCode, string title)
    {
        var source = title[0] == '@' ? title[1..title.IndexOf(' ')] : null;
        title = source is null ? title : title[(source.Length + 2)..];
        var kind = ShopKinds.Get(kindCode);
        var brand = ShopBrands.Of(null, title, kind);
        var read = ShopFacts.Read(kindCode, title, null, brand, source);
        return (ShopIdentity.FactKey(kind, brand, read, PriceFor.Piece, title), read.Facts);
    }

    /// <summary>70 pairs, half of them traps. A wrong one would say "cheapest" about another thing. One that is missed is allowed, and here none is.</summary>
    [Fact]
    public void The_same_thing_is_found_and_another_one_never()
    {
        var pairs = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "kinds", "pairs.txt")).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split(" | ")).ToList();
        Assert.Equal(70, pairs.Count);
        var wrong = pairs.Where(p =>
        {
            var (one, other) = (KeyOf(p[1], p[2]), KeyOf(p[1], p[3]));
            return (p[0] == "same") != (one.Key is not null && one.Key == other.Key && !ShopFacts.Differ(one.Facts, other.Facts));
        }).Select(p => $"{p[0]} {p[2]}: {KeyOf(p[1], p[2]).Key} <> {KeyOf(p[1], p[3]).Key}");
        Assert.True(!wrong.Any(), string.Join(Environment.NewLine, wrong));
    }

    /// <summary>A "+" between spaces joins two things and is no "plus" of the model.</summary>
    [Fact]
    public void A_watch_with_gps_and_cellular_has_its_model()
    {
        var (key, facts) = KeyOf("smart-watches", "Apple Watch Series 10 GPS + Cellular 46mm Black");
        Assert.Equal("watch series 10", facts[ShopFacts.Model]);
        Assert.Null(key);
        Assert.Equal("watch series 10", KeyOf("smart-watches", "Apple Watch Series 10 GPS 46mm Black").Facts[ShopFacts.Model]);
    }

    /// <summary>A kind without a list of what is the same never gets a key from its title.</summary>
    [Fact]
    public void A_kind_that_names_nothing_is_never_joined()
    {
        foreach (var kind in ShopKinds.All.Where(k => ShopFacts.Of(k.Code)?.Same is null))
            Assert.Null(KeyOf(kind.Code, "Samsung WAN28K92BY 5 kg 100 ml 256GB black").Key);
    }

    [Theory]
    [InlineData("Bosch WAN28K92BY 8 kg", false, "wan28k92by")]
    [InlineData("Asus 27 180Hz 3200mt 125cc 105Ah 900x800 SPF50+ LGA1155 20-Core 13-inch 2-in-1 IP67", false, null)]
    [InlineData("HP i9-14900HX RTX5070 275HX", false, null)]
    [InlineData("Intel Core 14900K", false, null)]
    [InlineData("Samsung AB123C and DE456F", false, null)] // nobody knows which
    [InlineData("Lenovo 15IWC11", true, null)]
    [InlineData("Asus B760-PLUS", true, null)]
    [InlineData("Asus FX610JH-TU083W", true, "fx610jhtu083w")]
    public void Finds_the_model_number(string title, bool full, string? number) => Assert.Equal(number, ShopFacts.NumberOf(title, full));

    /// <summary>Nobody waits for a title, whatever stands in it.</summary>
    [Fact]
    public void No_pattern_takes_long()
    {
        string[] nasty = [new('1', 300), string.Concat(Enumerable.Repeat("1x", 150)), string.Concat(Enumerable.Repeat("12 ", 100)), string.Concat(Enumerable.Repeat("gb/", 100)), string.Concat(Enumerable.Repeat("a1-", 100)), new(' ', 300)];
        foreach (var title in nasty)
            foreach (var kind in ShopFacts.Kinds.Keys)
            {
                var watch = Stopwatch.StartNew();
                ShopFacts.Read(kind, title);
                Assert.True(watch.ElapsedMilliseconds < 1000, $"{kind}: {watch.ElapsedMilliseconds} ms for {title}");
            }
    }
}
