using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// The second-hand price (docs/PLAN_0.9.md, section 5.5), without a database. The numbers have the shape of the real data of 2026-12-06: ads of an
/// iPhone 13 Pro 128GB at yarmarka.ge, shop-used ones at usmobi, gstore and mobilecorner.
/// </summary>
public class SecondHandPriceTests
{
    private static readonly decimal[] Ads = [650, 700, 700, 720, 750, 750, 780, 800, 800, 800, 850, 900];
    private static readonly DateOnly Day = new(2026, 12, 6);
    private const string PhoneTitle = "iPhone 13 Pro 128GB (Sierra Blue)";
    private static readonly ShopProduct Phone = New();

    private static ShopProduct New(string kind = "phones") => new() { KindCode = kind, Condition = ShopCondition.New, Brand = "apple" };

    private static UsedOffer Ad(decimal price, string title = "iPhone 13 Pro 128GB", int id = 0) =>
        new("phones", title, "apple", ShopCondition.Ad, id, new(id, title, price, "Yarmarka", Day));

    private static UsedOffer ShopUsed(decimal price, string shop, int id, string title = "iPhone 13 Pro 128GB (Alpine Green)") =>
        new("phones", title, "apple", ShopCondition.Used, id, new(id, title, price, shop, Day));

    private static UsedOffer[] Pool(IEnumerable<decimal> prices) => [.. prices.Select((p, i) => Ad(p, id: i + 1))];

    private static UsedOffer[] EightShopUsed =>
        [ShopUsed(1_190, "usmobi", 101), ShopUsed(1_190, "usmobi", 102), ShopUsed(1_190, "usmobi", 103), ShopUsed(1_280, "gstore", 104), ShopUsed(1_280, "gstore", 105),
         ShopUsed(1_299, "mobilecorner", 106), ShopUsed(1_299, "mobilecorner", 107), ShopUsed(1_299, "mobilecorner", 108)];

    private static SecondHandDto Of(UsedOffer[] offers, ShopProduct? product = null, string title = PhoneTitle) =>
        SecondHandPrices.For(new UsedGoods(offers), product ?? Phone, title, 5);

    [Fact]
    public void Twelve_ads_close_together_give_a_price()
    {
        var known = SecondHandPrices.Rule(Ads, 5, ["Yarmarka"], null);
        Assert.Equal((SecondHandState.Known, 12, 12), (known.State, known.Count, known.Needed));
        Assert.Equal((715m, 765m, 800m, 679.25m, 5m), (known.Low, known.Middle, known.High, known.Price, known.NegotiationPct));
        Assert.Equal(["Yarmarka"], known.Sources);
        Assert.Equal(11.1m, Math.Round(100 * (known.High!.Value - known.Low!.Value) / known.Middle!.Value, 1));
    }

    [Fact]
    public void Eleven_ads_are_too_few()
    {
        var few = SecondHandPrices.Rule(Ads[..11], 5, ["Yarmarka"], null);
        Assert.Equal((SecondHandState.TooFew, 11, 12), (few.State, few.Count, few.Needed));
        Assert.Equal((null, null, null, null), (few.Low, few.Middle, few.High, few.Price));
    }

    [Fact]
    public void Ads_and_shop_used_ones_are_two_levels()
    {
        // Pooled they spread too widely: this is why they are not pooled.
        var pooled = SecondHandPrices.Rule([.. Ads, 1_190, 1_190, 1_190, 1_280, 1_280, 1_299, 1_299, 1_299], 5, ["Yarmarka"], null);
        Assert.Equal((SecondHandState.Spread, null), (pooled.State, pooled.Price));
        Assert.Equal((750m, 825m, 1_212.5m, 56.1m), (MarketMath.Percentile([.. Ads, 1_190, 1_190, 1_190, 1_280, 1_280, 1_299, 1_299, 1_299], 0.25m), 825m, 1_212.5m,
            Math.Round(100 * (1_212.5m - 750) / 825, 1)));

        var both = Of([.. Pool(Ads), .. EightShopUsed]);
        Assert.Equal((SecondHandState.Known, 12, 715m, 765m, 800m, 679.25m), (both.State, both.Count, both.Low, both.Middle, both.High, both.Price));
        Assert.Equal((1_190m, 8), (both.ShopUsed!.From, both.ShopUsed.Count));
        Assert.Equal(["usmobi", "gstore", "mobilecorner"], both.ShopUsed.Shops);

        var shopsOnly = Of(EightShopUsed);
        Assert.Equal((SecondHandState.TooFew, 0, null), (shopsOnly.State, shopsOnly.Count, shopsOnly.Price));
        Assert.Equal((1_190m, 8), (shopsOnly.ShopUsed!.From, shopsOnly.ShopUsed.Count));
    }

    [Fact]
    public void Ads_that_spread_too_widely_give_no_price()
    {
        decimal[] wide = [450, 700, 700, 750, 800, 850, 900, 1_400, 1_450, 1_500, 1_520, 1_550];
        var spread = SecondHandPrices.Rule(wide, 5, ["Yarmarka"], null);
        Assert.Equal((SecondHandState.Spread, 12, null, null), (spread.State, spread.Count, spread.Middle, spread.Price));
        Assert.Equal((737.5m, 875m, 1_462.5m), (MarketMath.Percentile(wide, 0.25m), MarketMath.Percentile(wide, 0.5m), MarketMath.Percentile(wide, 0.75m)));
        Assert.Equal(82.9m, Math.Round(100 * (1_462.5m - 737.5m) / 875, 1));
    }

    [Theory]
    [InlineData("iPhone 15 128GB", "IPhone 15", false)] // the memory is not written, so it is not guessed
    [InlineData("iPhone 15 128GB", "iPhone 15 128 ГБ", true)]
    [InlineData("iPhone 15 128GB", "iPhone 15 128Гб", true)]
    [InlineData("iPhone 15 128GB", "Iphone 15 128гб", true)]
    [InlineData("iPhone 15 128GB", "iPhone 15 128 GB", true)]
    [InlineData("iPhone 15 1TB", "iPhone 15 1 ТБ", true)]
    [InlineData("Apple iPhone 15 | 128GB Blue", "IPhone 15 128gb Green", true)] // colour words are no part of the model
    [InlineData("iPhone 13 Pro 128GB (Sierra Blue)", "iPhone 13 Pro 128GB (Alpine Green)", true)]
    [InlineData("iPhone 15 Pro Max 256GB Natural Titanium", "Apple iPhone 15 Pro Max 256 GB", true)]
    [InlineData("iPhone 15 128GB", "iPhone 15 Pro 128GB", false)] // a model word
    [InlineData("iPhone 15 Pro 128GB", "iPhone 15 128GB", false)]
    [InlineData("iPhone 15 128GB", "iPhone 15 256GB", false)]
    [InlineData("iPhone 15 128GB", "Чехлы на Iphone 15 и XS", false)]
    [InlineData("iPhone 15 Pro Max 256GB", "IPHONE 15 PROMAX", false)]
    public void The_same_model(string newTitle, string adTitle, bool same)
    {
        Assert.Equal(same ? 1 : 0, new UsedGoods([Ad(750, adTitle)]).Ads(New(), newTitle).Count);
    }

    [Fact]
    public void A_new_one_without_memory_takes_ads_without_memory()
    {
        var watch = New("smart-watches");
        Assert.Single(new UsedGoods([new UsedOffer("smart-watches", "Apple Watch Series 9 45mm", "apple", ShopCondition.Ad, 1, new(1, "Apple Watch Series 9 45mm", 600, "Yarmarka", Day))])
            .Ads(watch, "Apple Watch Series 9 45mm Midnight"));
    }

    [Theory]
    [InlineData("Apple Watch Series 9 45mm Stainless Steel Silver", "Apple Watch Series 9 45mm", false)] // stainless is the dearer tier, not a colour
    [InlineData("Apple Watch Series 9 45mm Midnight Aluminium", "Apple Watch Series 9 45mm Stainless", false)]
    [InlineData("Apple Watch Series 9 45mm Stainless Steel Silver", "Apple Watch Series 9 45mm Stainless Steel", true)]
    [InlineData("Apple Watch Series 9 45mm Space Gray", "Apple Watch Series 9 45mm", true)]
    public void A_stainless_watch_is_another_model(string newTitle, string adTitle, bool same)
    {
        var ad = new UsedOffer("smart-watches", adTitle, "apple", ShopCondition.Ad, 1, new(1, adTitle, 600, "Yarmarka", Day));
        Assert.Equal(same ? 1 : 0, new UsedGoods([ad]).Ads(New("smart-watches"), newTitle).Count);
    }

    [Fact]
    public void Ads_asked_far_above_the_new_price_are_another_thing()
    {
        // Real on 2026-12-06: a case "Celly COVER IPHONE 18 PRO MAX/17 PRO MAX" of the kind phones has all words of the ads of an iPhone 17 Pro Max.
        var cover = SecondHandPrices.For(new UsedGoods(Pool(Ads)), Phone, "Celly COVER iPhone 13 Pro 128GB/14 Pro 128GB", 5, newPrice: 45);
        Assert.Equal((SecondHandState.NotComparable, null), (cover.State, cover.Price));
        Assert.Equal(SecondHandState.Known, SecondHandPrices.For(new UsedGoods(Pool(Ads)), Phone, PhoneTitle, 5, newPrice: 1_599).State);
        // A new one cheaper than what private sellers ask is the gap he looks for, not another thing.
        Assert.Equal(SecondHandState.Known, SecondHandPrices.For(new UsedGoods(Pool(Ads)), Phone, PhoneTitle, 5, newPrice: 700).State);
        Assert.Equal(SecondHandState.Known, SecondHandPrices.For(new UsedGoods(Pool(Ads)), Phone, PhoneTitle, 5, newPrice: 357.5m).State);
        Assert.Equal(SecondHandState.NotComparable, SecondHandPrices.For(new UsedGoods(Pool(Ads)), Phone, PhoneTitle, 5, newPrice: 357.49m).State);
    }

    [Fact]
    public void Other_kinds_cannot_be_said()
    {
        var fridge = Of(Pool(Ads), New("fridges"), "Samsung fridge RB34");
        Assert.Equal((SecondHandState.NotComparable, 0, null, null), (fridge.State, fridge.Count, fridge.Price, fridge.ShopUsed));
        var used = Of(Pool(Ads), new ShopProduct { KindCode = "phones", Condition = ShopCondition.Used, Brand = "apple" }, "iPhone 13 Pro 128GB");
        Assert.Equal(SecondHandState.NotComparable, used.State);
    }

    [Fact]
    public void The_price_to_ask_and_the_careful_price_of_a_purchase()
    {
        // 1 piece at 600, costs 10, a fee of 5%.
        var ask = SecondHandPrices.Ask(Of(Pool(Ads)), pieces: 1, piecesLeft: 1, tiedUp: 610, feePct: 5)!;
        Assert.Equal((765m, 116.75m, 679.25m, 35.29m), (ask.Ask, ask.AskLeftOver, ask.Careful, ask.CarefulLeftOver));
        Assert.Equal(642.11m, ResaleMath.BreakEven(1, 610, 5));

        var dear = SecondHandPrices.Ask(Of(Pool(Ads)), 1, 1, 1_309, 5)!;
        Assert.Equal(-582.25m, dear.AskLeftOver);

        Assert.Null(SecondHandPrices.Ask(Of(Pool(Ads[..11])), 1, 1, 610, 5));
        Assert.Null(SecondHandPrices.Ask(Of(Pool(Ads)), 1, 0, 610, 5));
    }

    [Fact]
    public void A_board_fee_counts_only_where_he_sells()
    {
        var profile = new CostProfile
        {
            Category = Categories.Electronics, CostsSet = true,
            Costs = [new() { Name = "Transport", Type = CostType.Fixed, Value = 10 }, new() { Name = "Board fee", Type = CostType.Fixed, Value = 20, SellSourceCode = "yarmarka" },
                new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }],
        };
        var (costs, fee, notCounted) = ResaleMath.Saved(profile, 1, 600, "yarmarka");
        var tiedUp = ResaleMath.TiedUp(1, 600, costs.Sum(c => c.AmountGel));
        Assert.Equal((630m, 96.75m), (tiedUp, SecondHandPrices.Ask(Of(Pool(Ads)), 1, 1, tiedUp, fee)!.AskLeftOver));
        Assert.Empty(notCounted);

        var (_, _, notSaid) = ResaleMath.Saved(profile, 1, 600);
        Assert.Equal(["Board fee"], notSaid.Select(c => c.Name));
    }
}
