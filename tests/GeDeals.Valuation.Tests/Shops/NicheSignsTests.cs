using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>The examples of docs/PLAN_MARKET.md, section 8.2, with exactly these numbers, and the rules of section 8.3.</summary>
public class NicheSignsTests
{
    private static readonly DateOnly Aug15 = new(2027, 8, 15), Dec5 = new(2026, 12, 5);

    private static NicheTwoShops Two(int id, decimal cheapest, decimal next, bool passes, bool sure = false) => new(id, cheapest, next, id % 2 == 0 ? "sunline.ge" : "ee.ge", sure, passes);

    [Fact]
    public void Other_shops_ask_more_with_4_of_9()
    {
        List<NicheTwoShops> goods =
        [
            Two(1, 1049, 1199, true), Two(2, 870, 1000, true), Two(3, 990, 1100, true), Two(4, 855, 950, true),
            Two(5, 100, 102, false), Two(6, 200, 201, false), Two(7, 300, 305, false), Two(8, 400, 410, false), Two(9, 500, 503, false),
        ];
        var sign = NicheSigns.OtherShops(goods)!;
        Assert.Equal((true, 4, 9, 120m), (sign.Met, sign.Count, sign.Of, sign.Amount));
        Assert.Equal([1, 2, 3, 4], sign.Goods); // the largest difference first
        // With "Careful" only barcodes and codes of the maker count, and none of these has one.
        Assert.False(sign.MetCareful);
        Assert.True(NicheSigns.OtherShops([.. goods.Select((g, i) => g with { Sure = i < 5 })])!.MetCareful);
        // 3 of 16 is less than 20%.
        Assert.Null(NicheSigns.OtherShops([.. goods.Skip(1), .. goods.Skip(1).Select(g => g with { Id = g.Id + 100, Passes = false })]));
    }

    [Theory]
    [InlineData(2, 11, true)] // left-handed guitars: 2 of 11 music sellers
    [InlineData(3, 11, true)]
    [InlineData(1, 11, false)] // one seller is no proof of a market
    [InlineData(4, 11, false)]
    [InlineData(2, 7, false)]
    public void Few_sellers(int inStock, int ofKind, bool met) =>
        Assert.Equal(met, NicheSigns.FewSellers([.. Enumerable.Range(1, inStock).Select(i => $"shop{i}")], ofKind) is { Met: true, Count: var c, Of: var o } && (c, o) == (inStock, ofKind));

    [Fact]
    public void Sold_out_in_several_shops_after_two_weeks()
    {
        var first = Dec5.AddDays(-14);
        List<NicheInShops> lego = [.. Enumerable.Range(1, 22).Select(i => new NicheInShops(i, i <= 4, first))];
        var sign = NicheSigns.SoldOut(lego, Dec5)!;
        Assert.Equal((true, 4, 22, 18.2m), (sign.Met, sign.Count, sign.Of, sign.Percent));
        Assert.Null(NicheSigns.SoldOut([.. lego.Select(g => g with { Out = g.Id <= 2 })], Dec5)); // fewer than 3
        // One day too early it says the right day.
        var early = NicheSigns.SoldOut(lego, Dec5.AddDays(-1))!;
        Assert.Equal((false, (DateOnly?)Dec5), (early.Met, early.From));
    }

    [Theory]
    [InlineData(new[] { 9, 7, 7, 12, 10 }, 4)] // gardenshop: the rise to 12 is a delivery
    [InlineData(new[] { 30, 5 }, 0)] // more than half and more than 10: a correction
    [InlineData(new[] { 12, 5 }, 7)] // more than half, but not more than 10
    [InlineData(new[] { 7, 12 }, 0)]
    public void Pieces_that_went(int[] counts, int fall) => Assert.Equal(fall, NicheSigns.Fall([.. counts.Select(c => (int?)c)]));

    [Fact]
    public void From_no_number_to_2_is_no_fall() => Assert.Equal(0, NicheSigns.Fall([null, 2, null, 1]));

    [Fact]
    public void Stock_falls_13_of_41_pieces_at_6_of_9_goods()
    {
        var first = Dec5.AddDays(-20);
        NicheCounts Good(int id, params int[] counts) => new(id, "gardenshop.ge", [.. counts.Select(c => (int?)c)], first);
        List<NicheCounts> goods = [Good(1, 9, 7, 7, 12, 10), Good(2, 5, 3), Good(3, 6, 4), Good(4, 4, 2), Good(5, 3, 2), Good(6, 8, 6), Good(7, 2), Good(8, 2, 2), Good(9, 2, 5)];
        var sign = NicheSigns.StockFalls(goods, Dec5)!;
        Assert.Equal((true, 6, 9, 13m, 31.7m), (sign.Met, sign.Count, sign.Of, sign.Amount, sign.Percent));
    }

    [Fact]
    public void The_wide_group_cups_does_not_pass()
    {
        // 300 goods with 2,400 pieces, 45 of them fell by 70 pieces: 3% and 15%.
        var first = Dec5.AddDays(-20);
        var goods = Enumerable.Range(1, 300).Select(i => new NicheCounts(i, "miniso.ge", i <= 25 ? [8, 6] : i <= 45 ? [8, 7] : [8], first)).ToList();
        Assert.Equal(70, goods.Sum(g => NicheSigns.Fall(g.Counts)));
        Assert.Null(NicheSigns.StockFalls(goods, Dec5));
    }

    [Fact]
    public void Used_ones_keep_75_percent()
    {
        List<(long, decimal, string)> used = [(1, 1450, "gstore"), (2, 1490, "breezy"), (3, 1500, "mobilecorner"), (4, 1550, "gstore"), (5, 1600, "breezy")];
        var sign = NicheSigns.UsedKeeps(used, 1999)!;
        Assert.Equal((true, 5, 3, 1500m, 75m), (sign.Met, sign.Count, sign.Of, sign.Amount, sign.Percent));
        Assert.Null(NicheSigns.UsedKeeps([.. used.Take(4)], 1999)); // fewer than 5 prices
        Assert.Null(NicheSigns.UsedKeeps([.. used.Select(u => u with { Item3 = "gstore" })], 1999)); // one seller
        Assert.Null(NicheSigns.UsedKeeps(used, 2200)); // 68%
        Assert.Null(NicheSigns.UsedKeeps(used, null));
    }

    [Fact]
    public void Season_of_mens_winter_shoes()
    {
        // Geostat: August 83, October 98. 98 / 83 - 1 is 18%.
        int[] levels = [100, 97, 92, 88, 85, 84, 83, 83, 85, 98, 99, 100];
        var season = new SeasonDto("boots", "Boots", "Men's winter shoes", levels, 7, 1, 20.5m, 15, true);
        var sign = NicheSigns.Season(season, Aug15)!;
        Assert.Equal((18.1m, 47), (sign.Percent, sign.Days)); // October begins in 47 days
        // With two months it is met, with one it is not.
        NicheSign[] signs = [sign, new(NicheSignCode.StockFalls, true, true, 6, 9, 13, 31.7m, 14, null, [], [])];
        Assert.True(NicheView.Enough(signs, new NicheChoices { Days = 60 }));
        Assert.False(NicheView.Enough(signs, new NicheChoices { Days = 30 }));
        // In December nothing is higher later.
        Assert.Null(NicheSigns.Season(season, Dec5));
    }

    private static NicheSign Sign(NicheSignCode code, bool careful = true, int count = 3) => new(code, true, careful, count, 10, null, null, null, null, [], []);

    [Theory]
    // Careful: 2 signs, one of them strong; G only with barcodes.
    [InlineData(NicheRisk.Careful, "UsedKeeps FewSellers", true)]
    [InlineData(NicheRisk.Careful, "StockFalls", false)]
    [InlineData(NicheRisk.Careful, "FewSellers SoldOut Season", false)]
    [InlineData(NicheRisk.Careful, "OtherShops:title FewSellers", false)]
    [InlineData(NicheRisk.Careful, "OtherShops FewSellers", true)]
    // Normal: a strong one and any second, or G alone with 5 goods.
    [InlineData(NicheRisk.Normal, "OtherShops:title FewSellers", true)]
    [InlineData(NicheRisk.Normal, "OtherShops:title", false)]
    [InlineData(NicheRisk.Normal, "OtherShops:5", true)]
    // Open: one strong sign.
    [InlineData(NicheRisk.Open, "StockFalls", true)]
    [InlineData(NicheRisk.Open, "FewSellers SoldOut Season", false)]
    public void Enough_signs_by_risk(NicheRisk risk, string signs, bool enough)
    {
        var list = signs.Split(' ').Select(s => s.Split(':') switch
        {
            [var code, "title"] => Sign(Enum.Parse<NicheSignCode>(code), careful: false),
            [var code, var count] => Sign(Enum.Parse<NicheSignCode>(code), count: int.Parse(count)),
            [var code] => Sign(Enum.Parse<NicheSignCode>(code)),
            _ => throw new ArgumentException(s),
        }).ToList();
        Assert.Equal(enough, NicheView.Enough(list, new NicheChoices { Risk = risk }));
    }

    [Fact]
    public void A_sign_that_waits_is_not_met()
    {
        NicheSign[] signs = [Sign(NicheSignCode.FewSellers), new(NicheSignCode.StockFalls, false, false, 0, 9, null, null, 14, Dec5, [], [])];
        Assert.False(NicheView.Enough(signs, new NicheChoices { Risk = NicheRisk.Open }));
    }

    [Fact]
    public void A_key_is_written_and_read()
    {
        var key = NicheKey.Parse("phones|brand=apple|memory=128|model=15|used")!;
        Assert.Equal((ShopCondition.Used, "apple", 2), (key.Condition, key.Brand, key.Facts.Count));
        Assert.Equal("phones|brand=apple|memory=128|model=15", key.NewText);
        Assert.Null(NicheKey.Parse("phones|colour=black")); // no main fact
        Assert.Null(NicheKey.Parse("jewellery|brand=pandora")); // never resold
        Assert.Null(NicheKey.Parse("medicines"));
        Assert.Null(NicheKey.Parse("phones|model=15|brand=apple")); // another order is another text
        // With and without the brand, with none, one or two facts.
        Assert.Equal(8, NicheKey.Of("phones", ShopCondition.New, "Apple", new Dictionary<string, string> { ["model"] = "15", ["memory"] = "128" }).Count());
        Assert.True(key.IsBelow(NicheKey.Parse("phones|brand=apple|used")!));
        Assert.False(key.IsBelow(NicheKey.Parse("phones|brand=apple")!));
    }

    [Fact]
    public void A_narrow_niche_needs_a_quarter_more_or_a_sign_more()
    {
        NicheDto Niche(string key, decimal middle, params NicheSign[] more) =>
            new(key, key, "construction-sets", ShopCondition.New, null, new Dictionary<string, string>(), 10, 3,
                [new(NicheSignCode.OtherShops, true, true, 5, 10, middle, null, null, null, [], []), .. more], [], null, 0, null, null, null, null, null, [], [], false, false, null, Dec5, Dec5);
        var choices = new NicheChoices { Risk = NicheRisk.Open };
        var wide = Niche("construction-sets", 100);
        Assert.Equal(["construction-sets"], NicheView.Narrow([wide, Niche("construction-sets|brand=lego", 120)], choices).Select(n => n.Key));
        Assert.Equal(["construction-sets|brand=lego"], NicheView.Narrow([wide, Niche("construction-sets|brand=lego", 125)], choices).Select(n => n.Key));
        Assert.Equal(["construction-sets|brand=lego"], NicheView.Narrow([wide, Niche("construction-sets|brand=lego", 100, Sign(NicheSignCode.FewSellers))], choices).Select(n => n.Key));
    }

    // ---- I: cheaper to bring from the USA (docs/PLAN_0.11.md, section 8.3) ----

    [Fact]
    public void Cheaper_from_the_USA_with_3_of_4_paired_goods()
    {
        List<NicheImport> goods = [new(1, true), new(2, true), new(3, true), new(4, false)];
        var sign = NicheSigns.FromUsa(goods)!;
        Assert.Equal((NicheSignCode.FromUsa, true, false, 3, 4), (sign.Code, sign.Met, sign.MetCareful, sign.Count, sign.Of));
        Assert.Equal([1, 2, 3], sign.Goods);
        // A niche is stored and backed up: it holds no US offer, title or price, and nothing worked out from US prices (section 6.3). The page asks them live.
        Assert.Equal((null, null, 0), (sign.Amount, sign.Percent, sign.Sources.Count));
        Assert.Null(NicheSigns.FromUsa([.. goods.Take(2), goods[3]])); // 2 ideas
        Assert.Null(NicheSigns.FromUsa([.. goods.Take(3), .. Enumerable.Range(10, 13).Select(i => new NicheImport(i, false))])); // 3 of 16 is less than 20%
        Assert.Null(NicheSigns.FromUsa([]));

        // Strong for Normal and Open, never in Careful, and it never makes a niche alone there.
        Assert.Contains(NicheSignCode.FromUsa, NicheSigns.Strong);
        Assert.True(NicheView.Enough([sign], new NicheChoices { Risk = NicheRisk.Open }));
        Assert.True(NicheView.Enough([sign, Sign(NicheSignCode.FewSellers)], new NicheChoices { Risk = NicheRisk.Normal }));
        Assert.False(NicheView.Enough([sign, Sign(NicheSignCode.FewSellers)], new NicheChoices { Risk = NicheRisk.Careful }));
    }
}
