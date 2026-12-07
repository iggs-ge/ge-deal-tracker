using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Every row of docs/PRODUCT_SHOPS.md, section 4.1. Days are counted from the first look.</summary>
public class ShopVerdictTests
{
    private static readonly DateOnly First = new(2026, 12, 4);
    private long _id;

    private static ShopPrice Period(decimal price, int from, int to, bool reduced = false, int? looks = null, int? until = null, PriceFor unit = PriceFor.Piece) => new()
    {
        Price = price, PriceFor = unit, Reduced = reduced, FirstSeenAt = ShopData.At(First.AddDays(from)), LastSeenAt = ShopData.At(First.AddDays(to)),
        LookDays = looks ?? to - from + 1, FirstOfferUntil = until is { } day ? First.AddDays(day) : null,
    };

    private ShopOffer Offer(string shop, params ShopPrice[] periods) => Offer(shop, shop, periods);

    private ShopOffer Offer(string shop, string readOn, params ShopPrice[] periods)
    {
        var newest = periods[^1];
        return new(new ShopItem
        {
            Id = ++_id, ShopCode = shop, ReadOn = readOn, ExternalId = "", Title = "", KindCode = "milk", Stock = ShopStock.InStock, Price = newest.Price, PriceFor = newest.PriceFor,
            OldPrice = newest.Reduced ? newest.Price * 2 : null, SeenOn = UsualPrice.Last(newest),
        }, shop == readOn, periods);
    }

    private static ShopJudgement[] Judge(int day, int goodPct, KindMiddle? middle, params ShopOffer[] offers)
    {
        var judged = ShopVerdicts.Judge(offers, First.AddDays(day), goodPct, middle);
        return [.. offers.Select(o => judged[o.Item.Id])];
    }

    private static ShopJudgement[] Judge(int day, params ShopOffer[] offers) => Judge(day, 10, null, offers);
    private static ShopVerdict[] Verdicts(int day, params ShopOffer[] offers) => [.. Judge(day, offers).Select(j => j.Verdict)];
    private static bool Has(ShopJudgement judged, ShopFactCode code) => judged.Facts.Exists(f => f.Code == code);
    private static UsualPrice? Usual(params ShopPrice[] periods) => UsualPrice.Of(periods);

    // ---- the usual price ----

    [Fact]
    public void The_usual_price_needs_14_days_and_3_looks()
    {
        Assert.Null(Usual(Period(5, 0, 12)));
        Assert.Null(Usual(Period(5, 0, 20, looks: 2)));
        Assert.Equal((5, 14, true), Parts(Usual(Period(5, 0, 13, looks: 3))));
        Assert.Equal((5, 14, false), Parts(Usual(Period(5, 0, 13), Period(4, 14, 14))));
        Assert.Null(Usual(Period(5, 0, 12), Period(4, 13, 14)));
    }

    [Fact]
    public void It_is_the_middle_of_the_days_of_the_last_60()
    {
        Assert.Equal((6, 20, false), Parts(Usual(Period(5, 0, 5), Period(6, 6, 19), Period(4, 20, 20))));
        // Only the 10 last days of the price of 9 are near enough.
        Assert.Equal((5, 60, false), Parts(Usual(Period(9, 0, 49), Period(5, 50, 99), Period(4, 100, 100))));
    }

    [Fact]
    public void The_days_of_an_offer_do_not_count_before_30_days_and_its_first_last_day()
    {
        Assert.Null(Usual(Period(4, 0, 29, reduced: true)));
        Assert.Equal((4, 31, true), Parts(Usual(Period(4, 0, 30, reduced: true))));
        Assert.Null(Usual(Period(4, 0, 40, reduced: true, until: 60)));
        Assert.Equal((4, 62, true), Parts(Usual(Period(4, 0, 61, reduced: true, until: 60))));
        Assert.Null(Usual(Period(4, 0, 20, reduced: true), Period(5, 21, 21)));
        Assert.Equal((4, 35, false), Parts(Usual(Period(4, 0, 34, reduced: true), Period(5, 35, 35))));
    }

    [Fact]
    public void Every_low_price_is_normal_after_30_days()
    {
        Assert.Equal(5, Usual(Period(5, 0, 29), Period(4, 30, 59))?.Price);
        Assert.Equal((4, 31, true), Parts(Usual(Period(5, 0, 29), Period(4, 30, 60))));
    }

    private static (decimal, int, bool)? Parts(UsualPrice? u) => u is null ? null : (u.Price, u.Days, u.IsPresent);

    // ---- one shop ----

    [Fact]
    public void The_milk_of_the_product_document()
    {
        var offer = Period(3.99m, 0, 14, reduced: true, until: 26);
        var judged = Judge(14, Offer("2nabiji", offer))[0];
        Assert.Equal(ShopVerdict.TooEarly, judged.Verdict);
        Assert.Contains(judged.Facts, f => f.Code == ShopFactCode.AlreadyReduced && f.Day == First);

        offer = Period(3.99m, 0, 26, reduced: true, until: 26);
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(27, Offer("2nabiji", offer, Period(5.15m, 27, 27))));
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(39, Offer("2nabiji", offer, Period(5.15m, 27, 39))));
        Assert.Equal([ShopVerdict.Normal], Verdicts(40, Offer("2nabiji", offer, Period(5.15m, 27, 40))));
    }

    [Fact]
    public void An_offer_since_the_first_look_is_too_early_on_day_20_and_normal_on_day_31()
    {
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(19, Offer("dressup", Period(99, 0, 19, reduced: true))));
        var judged = Judge(30, Offer("dressup", Period(99, 0, 30, reduced: true)))[0];
        Assert.Equal(ShopVerdict.Normal, judged.Verdict);
        Assert.True(Has(judged, ShopFactCode.SinceDay) && Has(judged, ShopFactCode.ShopSays));
    }

    [Fact]
    public void Good_normal_and_above_its_usual_price()
    {
        ShopOffer Now(decimal price) => Offer("2nabiji", Period(10, 0, 19), Period(price, 20, 20));
        Assert.Equal(ShopVerdict.GoodPrice, Judge(20, Now(9))[0].Verdict);
        Assert.Equal(ShopVerdict.Normal, Judge(20, Now(9.01m))[0].Verdict);
        Assert.Equal(ShopVerdict.Normal, Judge(20, Now(10.99m))[0].Verdict);
        Assert.Equal(ShopVerdict.AboveUsual, Judge(20, Now(11))[0].Verdict);
        // The setting.
        Assert.Equal(ShopVerdict.Normal, Judge(20, 20, null, Now(8.5m))[0].Verdict);
        Assert.Equal(ShopVerdict.GoodPrice, Judge(20, 20, null, Now(8))[0].Verdict);
        var good = Judge(20, Now(8))[0];
        Assert.Equal((1, 20m), (good.Rank, good.RankPct));
        Assert.Contains(good.Facts, f => f is { Code: ShopFactCode.BelowUsual, Price: 10, Percent: 20, Count: 20 });
        Assert.Contains(good.Facts, f => f is { Code: ShopFactCode.SawFall, Price: 10, Percent: 20 });
    }

    [Theory]
    [InlineData(11.5, ShopVerdict.AboveUsual, ShopVerdicts.RestRank, 0)]
    [InlineData(10, ShopVerdict.Normal, ShopVerdicts.RestRank, 0)]
    [InlineData(9.5, ShopVerdict.Normal, 2, 5)] // 5% below the usual price, not 36.7% below the raised one
    public void Raised_for_some_days_and_then_reduced_is_not_good(double price, ShopVerdict verdict, int rank, double pct)
    {
        var judged = Judge(26, Offer("2nabiji", Period(10, 0, 19), Period(15, 20, 24), Period((decimal)price, 25, 26, reduced: true)))[0];
        Assert.Equal((verdict, (short)rank, (decimal)pct), (judged.Verdict, judged.Rank, judged.RankPct));
        // Back at the usual price, or still above it, it did not fall.
        Assert.Equal(price < 10 ? (true, false) : (false, true), (Has(judged, ShopFactCode.SawFall), Has(judged, ShopFactCode.RaisedBefore)));
        Assert.Equal((15, First.AddDays(24)), judged.Facts.Single(f => f.Code is ShopFactCode.SawFall or ShopFactCode.RaisedBefore) is var fact ? (fact.Price, fact.Day) : default);
    }

    [Fact]
    public void Half_price_is_a_question_until_the_next_day()
    {
        var judged = Judge(20, Offer("2nabiji", Period(10, 0, 19), Period(5, 20, 20)))[0];
        Assert.Equal((ShopVerdict.CheckFirst, ShopVerdicts.QuestionRank), (judged.Verdict, judged.Rank));
        Assert.True(Has(judged, ShopFactCode.CheckUsual));
        Assert.Equal([ShopVerdict.GoodPrice], Verdicts(21, Offer("2nabiji", Period(10, 0, 19), Period(5, 20, 21))));
    }

    // ---- several shops ----

    [Fact]
    public void Cheaper_elsewhere_from_5_percent()
    {
        var judged = Judge(0, Offer("a", Period(9.5m, 0, 0)), Offer("b", Period(10, 0, 0)), Offer("c", Period(9.9m, 0, 0)));
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.CheaperElsewhere, ShopVerdict.TooEarly], judged.Select(j => j.Verdict));
        Assert.Contains(judged[1].Facts, f => f is { Code: ShopFactCode.CheaperAt, Price: 9.5m, Shop: "a" });
        Assert.Contains(judged[0].Facts, f => f is { Code: ShopFactCode.CheapestOf, Price: 9.9m, Count: 3, Shop: "c" });
        Assert.Equal(3, judged[0].Rank);
    }

    [Fact]
    public void Below_the_middle_of_two_others_is_good_without_a_history()
    {
        Assert.Equal(ShopVerdict.GoodPrice, Judge(0, Offer("a", Period(9, 0, 0)), Offer("b", Period(10, 0, 0)), Offer("c", Period(10, 0, 0)))[0].Verdict);
        Assert.Equal(ShopVerdict.TooEarly, Judge(0, Offer("a", Period(9, 0, 0)), Offer("b", Period(10, 0, 0)))[0].Verdict); // one is not enough
    }

    [Fact]
    public void One_and_two_lari_are_a_question_and_the_other_is_not_cheaper_elsewhere()
    {
        var judged = Judge(1, Offer("a", Period(1, 0, 1)), Offer("b", Period(2, 0, 1)), Offer("c", Period(2.05m, 0, 1)));
        Assert.Equal([ShopVerdict.CheckFirst, ShopVerdict.TooEarly, ShopVerdict.TooEarly], judged.Select(j => j.Verdict)); // a second day proves nothing here
        Assert.Contains(judged[0].Facts, f => f is { Code: ShopFactCode.CheckShop, Price: 2, Shop: "b" });
        Assert.Contains(judged[1].Facts, f => f is { Code: ShopFactCode.DoubtfulOther, Price: 1, Shop: "a" });
        Assert.Contains(judged[1].Facts, f => f is { Code: ShopFactCode.CheapestOf, Count: 2 });
    }

    /// <summary>Whatever makes a low price a question, the dearer shop names it. Else nobody would see it: it is not the price of the line.</summary>
    [Fact]
    public void A_dearer_shop_names_every_lower_price_that_is_a_question()
    {
        var half = Offer("2nabiji", Period(25.9m, 0, 25), Period(11.9m, 26, 26));
        var judged = Judge(26, half, Offer("zgapari", Period(24.5m, 0, 26)), Offer("cheap", ShopItem.Typed, Period(9, 26, 26)));
        Assert.Equal([ShopVerdict.CheckFirst, ShopVerdict.Normal], judged.Take(2).Select(j => j.Verdict));
        Assert.Equal((11.9m, "2nabiji"), judged[1].Facts.Single(f => f.Code == ShopFactCode.DoubtfulOther) is var fact ? (fact.Price, fact.Shop) : default);
        // A question about a price that is not lower helps nobody.
        judged = Judge(26, Offer("2nabiji", Period(50, 0, 25), Period(25, 26, 26)), Offer("zgapari", Period(24.5m, 0, 26)));
        Assert.False(Has(judged[1], ShopFactCode.DoubtfulOther));
    }

    [Fact]
    public void The_earlier_price_of_pricechek_is_a_fact_and_can_be_a_question()
    {
        ShopOffer At(decimal price, decimal earlier)
        {
            var offer = Offer("alta", SourceCodes.Pricechek, Period(price, 0, 3, reduced: true));
            offer.Item.OldPrice = earlier;
            return offer;
        }
        var fine = Judge(3, At(700, 829))[0];
        Assert.Equal((ShopVerdict.TooEarly, (short)2), (fine.Verdict, fine.Rank));
        Assert.True(Has(fine, ShopFactCode.EarlierOnPricechek) && !Has(fine, ShopFactCode.ShopSays));
        Assert.True(Has(Judge(3, At(400, 829))[0], ShopFactCode.CheckEarlier));
    }

    [Fact]
    public void The_claim_of_a_shop_changes_no_verdict_and_no_order()
    {
        var judged = Judge(0, Offer("dressup", Period(50, 0, 0, reduced: true)))[0];
        Assert.Equal((ShopVerdict.TooEarly, ShopVerdicts.RestRank), (judged.Verdict, judged.Rank));
        Assert.True(Has(judged, ShopFactCode.ShopSays));
    }

    [Fact]
    public void Goods_that_are_always_on_sale_can_have_the_lowest_price_that_we_saw()
    {
        var lower = Judge(16, Offer("a", Period(100, 0, 15, reduced: true), Period(90, 16, 16, reduced: true)))[0];
        Assert.Equal(ShopVerdict.LowestSeen, lower.Verdict);
        Assert.Contains(lower.Facts, f => f is { Code: ShopFactCode.LowestSeen, Price: 100, Percent: 10, Count: 16 });
        Assert.False(Has(lower, ShopFactCode.BelowUsual));
        // Less than 10%, too few days, too few looks, and not the lowest.
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(16, Offer("a", Period(100, 0, 15, reduced: true), Period(91, 16, 16, reduced: true))));
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(13, Offer("a", Period(100, 0, 12, reduced: true), Period(90, 13, 13, reduced: true))));
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(16, Offer("a", Period(100, 0, 15, reduced: true, looks: 2), Period(90, 16, 16, reduced: true))));
        Assert.Equal([ShopVerdict.TooEarly], Verdicts(20, Offer("a", Period(100, 0, 15, reduced: true), Period(89, 16, 19, reduced: true), Period(90, 20, 20, reduced: true))));
        // With a normal price there is a usual one, as before.
        Assert.Equal([ShopVerdict.GoodPrice], Verdicts(16, Offer("a", Period(100, 0, 15), Period(90, 16, 16, reduced: true))));
    }

    // ---- ways out of "Check it first" ----

    private ShopOffer Coded(string shop, decimal price, decimal? old, string? barcode = "4860008432342", string? maker = null)
    {
        var offer = Offer(shop, Period(price, 0, 0));
        (offer.Item.OldPrice, offer.Item.Barcode, offer.Item.Brand, offer.Item.MakerCode) = (old, barcode, "Nike", maker);
        return offer;
    }

    [Fact]
    public void The_same_code_and_the_same_old_price_are_the_same_thing()
    {
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.CheaperElsewhere], Verdicts(0, Coded("a", 50, 105), Coded("b", 100, null)));
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.CheaperElsewhere], Verdicts(0, Coded("a", 50, 91, null, "CW6157-010"), Coded("b", 100, null, null, "cw6157 010")));
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, Coded("a", 50, 150), Coded("b", 100, null))[0]); // it was never sold at the price of the other one
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, Coded("a", 50, null), Coded("b", 100, null))[0]);
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, Coded("a", 50, 105, null), Coded("b", 100, null, null))[0]);
        // An old price more than 5 times this one is not believed (docs/PLAN_0.10.md, section 5.2), so it answers nothing.
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, Coded("a", 10, 60), Coded("b", 60, null))[0]);
    }

    [Fact]
    public void The_other_shops_of_pricechek_answer_the_question_about_the_fall()
    {
        ShopOffer At(string shop, decimal price, decimal? earlier, int day = 0)
        {
            var offer = Offer(shop, SourceCodes.Pricechek, Period(price, day, day));
            offer.Item.OldPrice = earlier;
            return offer;
        }
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, At("iplus", 1049, 1999))[0]);
        Assert.Equal(ShopVerdict.TooEarly, Verdicts(0, At("iplus", 1049, 1999), At("mistore", 1199, null))[0]);
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(0, At("iplus", 1049, 1999), At("mistore", 1800, null))[0]);
        // The page is read again after 14 days, and the answer holds until then.
        Assert.Equal(ShopVerdict.TooEarly, Verdicts(14, At("iplus", 1049, 1999, 14), At("mistore", 1199, null))[0]);
        Assert.Equal(ShopVerdict.CheckFirst, Verdicts(22, At("iplus", 1049, 1999, 22), At("mistore", 1199, null))[0]);
    }

    [Fact]
    public void The_answer_of_the_customer_is_about_one_price()
    {
        ShopOffer Cheap(decimal price, bool other)
        {
            var offer = Offer("a", Period(price, 0, 0));
            (offer.Item.CheckedPrice, offer.Item.LeftOut) = (50, other);
            return offer;
        }
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.CheaperElsewhere], Verdicts(0, Cheap(50, false), Offer("b", Period(100, 0, 0))));
        // Something else is judged by nobody, and judges nothing.
        Assert.Equal([ShopVerdict.CheckFirst, ShopVerdict.TooEarly], Verdicts(0, Cheap(50, true), Offer("b", Period(100, 0, 0))));
        Assert.Equal([ShopVerdict.CheckFirst, ShopVerdict.TooEarly], Verdicts(0, Cheap(45, false), Offer("b", Period(100, 0, 0))));
    }

    [Fact]
    public void A_square_metre_is_never_compared_with_a_piece() =>
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.TooEarly],
            Verdicts(0, Offer("domino", Period(30, 0, 0, unit: PriceFor.M2)), Offer("gorgia", Period(60, 0, 0))));

    [Fact]
    public void The_own_site_of_a_shop_wins_over_what_another_site_says_about_it()
    {
        var judged = Judge(0, Offer("2nabiji", Period(3, 0, 0)), Offer("2nabiji", SourceCodes.Ekalata, Period(2, 0, 0)), Offer("nikora", SourceCodes.Ekalata, Period(3.1m, 0, 0)));
        Assert.Contains(judged[0].Facts, f => f is { Code: ShopFactCode.CheapestOf, Count: 2 });
        Assert.Equal(ShopVerdict.TooEarly, judged[2].Verdict); // not "cheaper elsewhere" because of the 2.00
    }

    [Fact]
    public void A_typed_price_is_judged_and_judges_nothing()
    {
        var judged = Judge(0, Offer("a", Period(3, 0, 0)), Offer("bazari", ShopItem.Typed, Period(2, 0, 0)), Offer("corner", ShopItem.Typed, Period(3.5m, 0, 0)));
        Assert.Equal([ShopVerdict.TooEarly, ShopVerdict.TooEarly, ShopVerdict.CheaperElsewhere], judged.Select(j => j.Verdict));
        Assert.False(Has(judged[0], ShopFactCode.CheapestOf));
    }

    [Fact]
    public void Old_ended_and_sold_out_prices_count_for_nothing()
    {
        var ended = Offer("a", Period(1.9m, 0, 8, reduced: true));
        ended.Item.OfferUntil = First.AddDays(8);
        var soldOut = Offer("b", Period(1.8m, 0, 9));
        soldOut.Item.Stock = ShopStock.SoldOut;
        var judged = Judge(9, Offer("c", Period(2, 0, 9)), Offer("d", Period(1.7m, 0, 1)), ended, soldOut);
        Assert.All(judged, j => Assert.Equal((ShopVerdict.TooEarly, ShopVerdicts.RestRank), (j.Verdict, j.Rank)));
        Assert.Contains(judged[2].Facts, f => f.Code == ShopFactCode.OfferEnded && f.Day == First.AddDays(8));
    }

    [Fact]
    public void A_price_per_unit_is_compared_with_the_middle_of_its_kind()
    {
        ShopOffer Per(decimal unitPrice)
        {
            var offer = Offer("a", Period(3, 0, 0));
            (offer.Item.UnitPrice, offer.Item.Unit) = (unitPrice, "l");
            return offer;
        }
        var cheap = Judge(0, 10, new(4, "l", 8), Per(3))[0];
        Assert.Contains(cheap.Facts, f => f is { Code: ShopFactCode.UnitBelowKind, Price: 4, Percent: 25, Count: 8 });
        Assert.Equal((4, 25m, false), (cheap.Rank, cheap.RankPct, cheap.CheckSize));
        Assert.False(Has(Judge(0, 10, new(4, "l", 7), Per(3))[0], ShopFactCode.UnitBelowKind));
        Assert.False(Has(Judge(0, 10, new(4, "l", 8), Per(3.9m))[0], ShopFactCode.UnitBelowKind));
        // Far below or far above the middle the size is wrong, and the price is no news. A sale of 75% is still one.
        Assert.Equal((false, 4), Judge(0, 10, new(4, "l", 8), Per(0.9m))[0] is var sale ? (sale.CheckSize, sale.Rank) : default);
        Assert.True(Judge(0, 10, new(4, "l", 8), Per(81))[0].CheckSize);
        var wrong = Judge(0, 10, new(4, "l", 8), Per(0.31m))[0];
        Assert.Equal((true, ShopVerdicts.RestRank), (wrong.CheckSize, wrong.Rank));
        Assert.False(Judge(0, 10, new(4, "l", 4), Per(0.31m))[0].CheckSize);
    }

    [Fact]
    public void A_fall_is_news_only_between_two_near_looks_and_for_30_days()
    {
        ShopJudgement At(int day, int gap) => Judge(day, Offer("a", Period(10, 0, 5), Period(9.5m, 5 + gap, day)))[0];
        Assert.True(Has(At(20, 7), ShopFactCode.SawFall));
        Assert.False(Has(At(20, 8), ShopFactCode.SawFall));
        Assert.False(Has(At(60, 2), ShopFactCode.SawFall));
    }

    // ---- far from its kind (docs/PLAN_0.10.md, section 5.2) ----

    private ShopOffer Priced(decimal price, string shop = "a", decimal? unitPrice = null, string? unit = null)
    {
        var offer = Offer(shop, Period(price, 0, 0));
        (offer.Item.UnitPrice, offer.Item.Unit) = (unitPrice, unit);
        return offer;
    }

    private static ShopJudgement Far(KindMiddle? middle, KindMiddle? pieces, ShopOffer offer) => ShopVerdicts.Judge([offer], First, 10, middle, pieces)[offer.Item.Id];

    /// <summary>100 times, not 30: at 30 and at 50 times too many real goods were flagged on real data (docs/TECHNICAL_SHOPS.md, section 28).</summary>
    [Fact]
    public void A_piece_price_100_times_from_the_middle_of_its_kind_is_a_question()
    {
        var laptops = new KindMiddle(2412, "piece", 40);
        var dear = Far(null, laptops, Priced(883_530));
        Assert.Equal((ShopVerdict.CheckFirst, ShopVerdicts.QuestionRank), (dear.Verdict, dear.Rank));
        Assert.Contains(dear.Facts, f => f is { Code: ShopFactCode.FarFromKind, Price: 2412, Count: 40, Unit: null });
        Assert.Equal(ShopVerdict.CheckFirst, Far(null, laptops, Priced(24)).Verdict); // below 24.12
        Assert.Equal(ShopVerdict.TooEarly, Far(null, laptops, Priced(24.12m)).Verdict);
        Assert.Equal(ShopVerdict.TooEarly, Far(null, laptops, Priced(80)).Verdict);
        Assert.Equal(ShopVerdict.TooEarly, Far(null, laptops, Priced(241_200)).Verdict);
        Assert.Equal(ShopVerdict.CheckFirst, Far(null, laptops, Priced(241_201)).Verdict);
        Assert.Equal(ShopVerdict.TooEarly, Far(null, laptops with { Count = 29 }, Priced(883_530)).Verdict);
    }

    /// <summary>The unit band was dropped: on real data its cheap side was nearly all real goods, plain flour and shampoo (docs/TECHNICAL_SHOPS.md, section 28).</summary>
    [Fact]
    public void A_unit_price_far_from_the_middle_of_its_kind_is_no_question()
    {
        var milk = new KindMiddle(5.75m, "l", 25);
        foreach (var perLitre in new[] { 0.05m, 575m })
            Assert.False(Has(Far(milk, null, Priced(perLitre, unitPrice: perLitre, unit: "l")), ShopFactCode.FarFromKind), perLitre.ToString());
    }

    /// <summary>It is never the cheapest, and another shop is not compared with it.</summary>
    [Fact]
    public void A_far_price_is_no_reference_for_another_shop()
    {
        var laptops = new KindMiddle(2412, "piece", 40);
        var (far, other) = (Priced(20, "a"), Priced(2400, "b"));
        var judged = ShopVerdicts.Judge([far, other], First, 10, null, laptops);
        Assert.False(Has(judged[far.Item.Id], ShopFactCode.CheapestOf));
        Assert.False(Has(judged[other.Item.Id], ShopFactCode.CheaperAt));
        Assert.NotEqual(ShopVerdict.CheaperElsewhere, judged[other.Item.Id].Verdict);
    }

    /// <summary>The customer looked and said it is right.</summary>
    [Fact]
    public void A_far_price_that_the_customer_called_right_is_no_question()
    {
        var offer = Priced(883_530);
        (offer.Item.CheckedPrice, offer.Item.LeftOut) = (883_530, false);
        Assert.NotEqual(ShopVerdict.CheckFirst, Far(null, new(2412, "piece", 40), offer).Verdict);
    }

    [Fact]
    public void An_old_price_of_the_shop_more_than_5_times_this_one_is_not_said()
    {
        ShopOffer Says(decimal price, decimal old)
        {
            var offer = Priced(price);
            offer.Item.OldPrice = old;
            return offer;
        }
        Assert.False(Has(Judge(0, Says(179, 899))[0], ShopFactCode.ShopSays));
        Assert.True(Has(Judge(0, Says(110, 549))[0], ShopFactCode.ShopSays));

        // Nor was a sale on when we began.
        ShopOffer Reduced(decimal price, decimal old)
        {
            var period = Period(price, 0, 0, reduced: true);
            period.OldPrice = old;
            var offer = Offer("a", period);
            offer.Item.OldPrice = old;
            return offer;
        }
        Assert.False(Has(Judge(0, Reduced(179, 899))[0], ShopFactCode.AlreadyReduced));
        Assert.True(Has(Judge(0, Reduced(110, 549))[0], ShopFactCode.AlreadyReduced));
    }
}
