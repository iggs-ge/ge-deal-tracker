using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// "Spend my budget", the mix alone (docs/PLAN_0.9.md, section 4.9). All goods with a fixed cost of 10 GEL a piece, a fee of 5% and a negotiation of 5%;
/// money 2,000, 40% in one kind, 50% in one shop, at most 2 pieces.
/// </summary>
public class BudgetMixTests
{
    private static readonly decimal[] Steps = [50, 100, 200, 500, 1_000, 2_000, 5_000, 10_000, 20_000];

    private static BudgetCandidate Good(long id, string name, decimal price, string shop, decimal reference, string kind, bool sure = true, ResellReason reason = ResellReason.OtherShop,
        ShopStock stock = ShopStock.InStock, int? count = null, decimal? secondHand = null) =>
        new(id, id * 10, name, shop, kind, price, reference, reason, sure, Math.Round(100 * (reference - price) / reference, 2), stock, count, 10, 5, 5, secondHand);

    private static readonly BudgetCandidate A = Good(1, "LEGO Icons", 300, "Brickline", 400, "construction-sets");
    private static readonly BudgetCandidate B = Good(2, "LEGO Botanical", 150, "Brickline", 200, "construction-sets");
    private static readonly BudgetCandidate C = Good(3, "LEGO Friends", 100, "Brickline", 125, "construction-sets");
    private static readonly BudgetCandidate D = Good(4, "Monitor", 500, "Megasmart", 640, "monitors");
    private static readonly BudgetCandidate E = Good(5, "Vacuum", 900, "Megasmart", 1_100, "vacuum-cleaners");
    private static readonly BudgetCandidate H = Good(7, "Kettle", 40, "KLG", 60, "kettles");
    private static readonly BudgetCandidate G = Good(8, "Phone", 1_299, "Apollo", 1_599, "phones", secondHand: 679.25m);
    private static readonly BudgetCandidate[] All = [A, B, C, D, E, H];

    private static BudgetLimits Limits(NicheRisk risk = NicheRisk.Normal, decimal money = 2_000, int pieces = 2, int kindPct = 40, int shopPct = 50, bool oneKind = false) =>
        new(money, risk, pieces, kindPct, shopPct, oneKind, 10);

    private static string Lines(BudgetResult mix) => string.Join(", ", mix.Picks.Select(p => $"{p.Pieces}x{p.Candidate.Name}"));

    [Fact]
    public void Normal_takes_the_most_left_over_for_each_lari_within_the_limits()
    {
        var mix = BudgetMix.Make(All, Limits());
        // A second monitor would put 1,020 into Megasmart, a second Botanical 940 into LEGO.
        Assert.Equal("2xLEGO Icons, 1xMonitor, 1xLEGO Botanical", Lines(mix));
        Assert.Equal((1_290m, 268m, 710m), (mix.TiedUp, mix.LeftOver, mix.NotPlaced));
        Assert.Equal([326.32m, 536.85m, 168.43m], mix.Picks.Select(p => p.BreakEven));
        Assert.Equal([140m, 98m, 30m], mix.Picks.Select(p => p.LeftOver));
        Assert.Equal([22.58m, 19.22m, 18.75m], mix.Picks.Select(p => p.Ratio));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Money, 1, 910)], mix.Why); // the vacuum
    }

    [Fact]
    public void Careful_sells_for_less_than_the_other_shop_and_wants_more_left_over()
    {
        var mix = BudgetMix.Make(All, Limits(NicheRisk.Careful));
        var a = Assert.Single(mix.Picks);
        Assert.Equal(("LEGO Icons", 2, 380m, 5m, 620m, 102m, 16.45m), (a.Candidate.Name, a.Pieces, a.Sell, a.SellLessPct, a.TiedUp, a.LeftOver, a.Ratio));
        Assert.Equal(1_380m, mix.NotPlaced);
        Assert.Empty(mix.Why); // no more ideas pass Careful: nothing was held back
        // Joined by title only: no line with Careful, three with Normal.
        BudgetCandidate[] byTitle = [A with { Sure = false }, B, D, E];
        Assert.Empty(BudgetMix.Make(byTitle, Limits(NicheRisk.Careful)).Picks);
        Assert.Equal(3, BudgetMix.Make(byTitle, Limits()).Picks.Count);
    }

    [Fact]
    public void A_second_hand_price_below_the_shop_decides_with_careful()
    {
        var careful = BudgetMix.One(G, Limits(NicheRisk.Careful, kindPct: 100, shopPct: 100, oneKind: true));
        Assert.Null(careful);
        var line = BudgetMix.Line(G, 1, NicheRisk.Careful);
        Assert.Equal((679.25m, true, -663.71m), (line.Sell, line.FromSecondHand, line.LeftOver));

        var normal = BudgetMix.Make([G], Limits(kindPct: 100, shopPct: 100, oneKind: true));
        var g = Assert.Single(normal.Picks);
        Assert.Equal((1, 1_599m, 210.05m, 16.05m, 691m), (g.Pieces, g.Sell, g.LeftOver, g.Ratio, normal.NotPlaced));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.MorePieces, 1, 1_309)], normal.Why);
    }

    [Fact]
    public void The_kind_limit_holds_back_and_says_so()
    {
        BudgetCandidate Lego(long id, decimal reference) => Good(id, "LEGO " + id, 300, "Brickline", reference, "construction-sets");
        // Ratios 25%, 24% and 23% of 310 tied up.
        var mix = BudgetMix.Make([Lego(1, 408.43m), Lego(2, 405.27m), Lego(3, 402.11m)], Limits(pieces: 1));
        Assert.Equal("1xLEGO 1, 1xLEGO 2", Lines(mix));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Kind, 1, 310)], mix.Why);
    }

    [Fact]
    public void One_chosen_kind_has_no_kind_limit()
    {
        var mix = BudgetMix.Make([A, B, C], Limits(oneKind: true));
        Assert.Equal("2xLEGO Icons, 2xLEGO Botanical", Lines(mix));
        Assert.Equal((940m, 200m), (mix.TiedUp, mix.LeftOver));
        Assert.Equal("2xLEGO Icons, 1xLEGO Botanical", Lines(BudgetMix.Make([A, B, C], Limits())));
    }

    [Fact]
    public void The_first_piece_of_the_first_line_is_never_held_back()
    {
        var alone = BudgetMix.Make([G], Limits());
        Assert.Equal(("1xPhone", 691m), (Lines(alone), alone.NotPlaced));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.MorePieces, 1, 1_309)], alone.Why); // a second phone: the phone is a line already

        var withA = BudgetMix.Make([G, A], Limits());
        Assert.Equal(("2xLEGO Icons", 1_380m), (Lines(withA), withA.NotPlaced));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Kind, 1, 1_309)], withA.Why);
        Assert.Equal("2xLEGO Icons, 1xPhone", Lines(BudgetMix.Make([G, A], Limits(kindPct: 100, shopPct: 100))));

        var small = BudgetMix.Make([A, B], Limits(money: 500));
        Assert.Equal(("1xLEGO Icons", 190m), (Lines(small), small.NotPlaced));
        // A second piece of A is no idea that was left, so it is not said with "the ideas left cost more".
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Kind, 1, 160), new BudgetWhyDto(BudgetLimit.MorePieces, 1, 310)], small.Why);
    }

    [Fact]
    public void More_counts_the_goods_that_are_new()
    {
        // Normal takes two ideas that Careful cannot, and the money left is too little for A: one line more, but two new goods.
        var (x, y) = (Good(10, "X", 190, "Xshop", 300, "monitors", sure: false), Good(11, "Y", 190, "Yshop", 290, "kettles", sure: false));
        var limits = Limits(NicheRisk.Careful, money: 500, pieces: 1);
        var careful = BudgetMix.Make([A, x, y], limits);
        var normal = BudgetMix.Make([A, x, y], limits with { Risk = NicheRisk.Normal });
        Assert.Equal(("1xLEGO Icons", "1xX, 1xY"), (Lines(careful), Lines(normal)));
        Assert.Equal(["X", "Y"], BudgetMix.Added(careful, normal).Select(p => p.Candidate.Name));
    }

    [Fact]
    public void The_selling_price_names_where_it_comes_from()
    {
        var kubiki = new ResellEvidence(ResellReason.OtherShop, 400, "Kubiki", new(2026, 12, 2));
        Assert.Equal(kubiki, BudgetMix.SellFrom(kubiki, 400, null));
        Assert.Equal(new ResellEvidence(ResellReason.Used, 679.25m, null, null), BudgetMix.SellFrom(kubiki, 400, 679.25m));
        // A cheaper shop that is not current lowers the reference: the line does not say that Kubiki asks it.
        Assert.Equal(new ResellEvidence(ResellReason.OtherShop, 380, null, null), BudgetMix.SellFrom(kubiki, 380, null));
        Assert.Equal(new ResellEvidence(ResellReason.OtherShop, 350, null, null), BudgetMix.SellFrom(new(ResellReason.OwnHistory, 420, "Brickline", null), 350, null));
    }

    [Fact]
    public void The_shop_limit_counts_all_kinds_of_one_shop()
    {
        var mix = BudgetMix.Make([D, E], Limits(shopPct: 50, kindPct: 100));
        Assert.Equal("1xMonitor", Lines(mix)); // the vacuum would put 1,420 into Megasmart
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Shop, 1, 910)], mix.Why);
    }

    [Theory]
    [InlineData(ShopStock.Low, null, 1)]
    [InlineData(ShopStock.InStock, 1, 1)]
    [InlineData(ShopStock.Unknown, null, 2)]
    [InlineData(ShopStock.SoldOut, null, 0)]
    [InlineData(ShopStock.InStock, 0, 0)]
    public void Stock_limits_the_pieces(ShopStock stock, int? count, int pieces) =>
        Assert.Equal(pieces, BudgetMix.Make([A with { Stock = stock, StockCount = count }], Limits()).Picks.Sum(p => p.Pieces));

    [Fact]
    public void Too_little_money_names_the_next_amount_and_nothing_weaker()
    {
        var mix = BudgetMix.Make(All, Limits(money: 50));
        Assert.Empty(mix.Picks);
        Assert.Equal(new ResellNextDto(200, 1), BudgetMix.Next(All, Limits(money: 50), Steps)); // the Botanical, 160 tied up
        // Below the risk: no line, and no weaker one in its place.
        Assert.Empty(BudgetMix.Make([B, C, D, E, H], Limits(NicheRisk.Careful)).Picks);
        Assert.Null(BudgetMix.Next([C, H], Limits(), Steps));
    }

    [Fact]
    public void Small_differences_are_no_line()
    {
        Assert.Null(BudgetMix.One(C, Limits(NicheRisk.Open))); // 8.75 left over
        Assert.Null(BudgetMix.One(H, Limits(NicheRisk.Open))); // 7
    }

    [Fact]
    public void More_than_40_percent_apart_is_no_line_with_careful()
    {
        var far = Good(9, "Far", 550, "Brickline", 1_000, "toys"); // 45% apart
        Assert.Null(BudgetMix.One(far, Limits(NicheRisk.Careful)));
        Assert.NotNull(BudgetMix.One(far, Limits()));
        Assert.NotNull(BudgetMix.One(far, Limits(NicheRisk.Open)));
    }

    [Fact]
    public void Own_history_says_that_the_same_shop_sells_it_now_and_cheaper_used_ones_speak_against()
    {
        ResellDoubtDto[] oneShop = [new(ResellDoubt.OneShop)];
        var own = BudgetMix.Line(A with { Reason = ResellReason.OwnHistory }, 1, NicheRisk.Careful);
        Assert.Equal([ResellDoubt.SameShopNow, ResellDoubt.OneShop], BudgetMix.Doubts(own, oneShop, []).Select(d => d.Code));
        // A sale that is on says the same already.
        Assert.Equal([ResellDoubt.SaleIsOn], BudgetMix.Doubts(own, [new(ResellDoubt.SaleIsOn)], []).Select(d => d.Code));

        // Normal sells the phone for what the other shop asks, while private ads ask far less.
        var phone = BudgetMix.Line(G, 1, NicheRisk.Normal);
        ResellDoubtDto[] buyer = [new(ResellDoubt.BuyerCanToo), new(ResellDoubt.NewerComes)];
        Assert.Equal([ResellDoubt.BuyerCanToo, ResellDoubt.UsedBelow, ResellDoubt.NewerComes], BudgetMix.Doubts(phone, buyer, []).Select(d => d.Code));
        // Careful sells it for the second-hand price: then that price is no doubt.
        Assert.Equal([ResellDoubt.BuyerCanToo, ResellDoubt.NewerComes], BudgetMix.Doubts(BudgetMix.Line(G, 1, NicheRisk.Careful), buyer, []).Select(d => d.Code));
        // A shop's used one below the selling price speaks against; one above it does not.
        var lego = BudgetMix.Line(A, 1, NicheRisk.Normal);
        Assert.Equal([ResellDoubt.BuyerCanToo, ResellDoubt.UsedBelow], BudgetMix.Doubts(lego, [new(ResellDoubt.BuyerCanToo)], [new(ResellReason.Used, 350, "Meore Xeli", null)]).Select(d => d.Code));
        Assert.Equal([ResellDoubt.BuyerCanToo], BudgetMix.Doubts(lego, [new(ResellDoubt.BuyerCanToo)], [new(ResellReason.Used, 450, "Meore Xeli", null)]).Select(d => d.Code));
    }

    [Fact]
    public void More_than_40_percent_apart_comes_after_the_others()
    {
        // The widest gap has the largest ratio, and is the most likely to be a stale price or another thing.
        var far = Good(9, "Far", 85, "Brickline", 180, "toys"); // 53% apart
        Assert.Equal("1xLEGO Icons, 1xMonitor, 1xFar", Lines(BudgetMix.Make([far, A, D], Limits(pieces: 1))));
        Assert.Equal("1xLEGO Icons, 1xMonitor, 1xFar", Lines(BudgetMix.Make([far, A, D], Limits(NicheRisk.Open, pieces: 1))));
    }

    [Theory]
    [InlineData(ResellReason.OwnHistory, false, true, true)]
    [InlineData(ResellReason.SeenBefore, false, false, true)]
    [InlineData(ResellReason.ShopSays, false, false, false)]
    [InlineData(ResellReason.Used, false, false, false)]
    public void Which_reason_may_make_a_line(ResellReason reason, bool sure, bool careful, bool normal)
    {
        var c = A with { Reason = reason, Sure = sure };
        Assert.Equal((careful, normal, normal), (BudgetMix.ReasonFits(c, NicheRisk.Careful), BudgetMix.ReasonFits(c, NicheRisk.Normal), BudgetMix.ReasonFits(c, NicheRisk.Open)));
    }

    [Fact]
    public void Costs_not_set_count_as_none()
    {
        var line = BudgetMix.Line(A with { CostsEach = 0, FeePct = 0 }, 2, NicheRisk.Normal);
        Assert.Equal((600m, 200m, 300m), (line.TiedUp, line.LeftOver, line.BreakEven));
    }

    [Fact]
    public void A_chance_is_one_piece_that_the_budget_would_take_alone()
    {
        // docs/PLAN_0.9.md, section 7.2: with its risk and limits, without the exception of the first line, and with the smallest left-over chosen.
        Assert.Equal((98m, 640m, 1), BudgetMix.Chance(D, Limits(), 30) is { } d ? (d.LeftOver, d.Sell, d.Pieces) : default);
        Assert.Null(BudgetMix.Chance(D, Limits(), 100)); // 98 left over
        Assert.Null(BudgetMix.Chance(H, Limits(), 0)); // 7 GEL, below the smallest difference of the settings
        Assert.Null(BudgetMix.Chance(D, Limits(money: 500), 30)); // 510 tied up
        Assert.Null(BudgetMix.Chance(A with { Sure = false }, Limits(NicheRisk.Careful), 30));
        Assert.Equal(51m, BudgetMix.Chance(A, Limits(NicheRisk.Careful), 30)!.LeftOver);

        var dear = Good(9, "Monitor 4K", 1_200, "Megasmart", 1_450, "monitors");
        Assert.Null(BudgetMix.Chance(dear, Limits(), 30)); // 1,210 is more than 40% of 2,000 in one kind, although the budget would take it as its first line
        Assert.Null(BudgetMix.Chance(dear, Limits(kindPct: 100), 30)); // and more than 50% in one shop
        Assert.Null(BudgetMix.Chance(dear, Limits(oneKind: true), 30));
        Assert.NotNull(BudgetMix.Chance(dear, Limits(shopPct: 100, oneKind: true), 30)); // one kind chosen: no limit per kind
        Assert.Equal(167.50m, BudgetMix.Chance(dear, Limits(kindPct: 100, shopPct: 100), 30)!.LeftOver);
    }

    // ---- Include the USA (docs/PLAN_0.11.md, section 8.2) ----

    [Fact]
    public void A_US_line_is_placed_only_when_it_arrives_a_week_before_the_sell_by_day()
    {
        // Bought on 7 Dec 2026, it arrives about 4 Jan 2027 (USA2Georgia, not free).
        var us = G with { Shop = "ebay-us", Arrives = new DateOnly(2027, 1, 4), OfferId = 77 };
        var today = new DateOnly(2026, 12, 7);
        var month = BudgetMix.Make([us], Limits(kindPct: 100, shopPct: 100) with { LatestArrival = today.AddDays(30 - 7) });
        Assert.Empty(month.Picks);
        Assert.Equal((BudgetLimit.ArrivesLate, 1), (Assert.Single(month.Why).Code, month.Why[0].Count));
        Assert.True(BudgetMix.Late(us, Limits() with { LatestArrival = today.AddDays(30 - 7) }));

        var twoMonths = BudgetMix.Make([us], Limits(kindPct: 100, shopPct: 100) with { LatestArrival = today.AddDays(60 - 7) });
        Assert.Equal(1, Assert.Single(twoMonths.Picks).Pieces);
        Assert.False(BudgetMix.Late(us, Limits()));
        Assert.Equal(today.AddDays(23), BudgetLimits.Of(new NicheChoices { Days = 30 }, 10, today).LatestArrival);
        Assert.Null(BudgetLimits.Of(new NicheChoices { Days = 30 }, 10).LatestArrival);
    }

    [Fact]
    public void A_product_keeps_its_Georgian_line_when_its_better_US_offer_is_late_or_held_back()
    {
        // The same phone at 900 on eBay leaves more for each lari than at Apollo, but arrives after the latest day.
        var today = new DateOnly(2026, 12, 7);
        var us = G with { ItemId = 0, Shop = "ebay-us", Price = 900, Arrives = new DateOnly(2027, 1, 4), OfferId = 77 };
        var late = BudgetMix.Make([G, us], Limits(kindPct: 100, shopPct: 100) with { LatestArrival = today.AddDays(23) });
        Assert.Equal(("Apollo", 1), (Assert.Single(late.Picks).Candidate.Shop, late.Picks[0].Pieces));
        Assert.DoesNotContain(late.Why, w => w.Code == BudgetLimit.ArrivesLate); // it is placed, as a Georgian line

        // Another eBay line takes most of eBay's 50%: the phone's eBay offer gets no piece, so its Georgian line is tried.
        var other = G with { ProductId = 20, ItemId = 0, Shop = "ebay-us", Price = 800, OfferId = 78 };
        var held = BudgetMix.Make([G, us with { Arrives = null }, other], Limits(money: 3_000, kindPct: 100, shopPct: 50));
        Assert.Equal(["ebay-us:20", "Apollo:8"], held.Picks.Select(p => $"{p.Candidate.Shop}:{p.Candidate.ProductId}"));
        Assert.Equal(BudgetLimit.MorePieces, Assert.Single(held.Why).Code); // a second phone costs more than is left; the phone is no "held by one shop"
    }

    [Fact]
    public void All_of_one_source_abroad_is_one_shop()
    {
        var x = G with { ProductId = 20, Shop = "ebay-us", Kind = "tablets", OfferId = 1 };
        var y = G with { ProductId = 21, Shop = "ebay-us", Kind = "laptops", OfferId = 2 };
        var mix = BudgetMix.Make([x, y], Limits(money: 5_000, pieces: 1, kindPct: 100, shopPct: 50));
        Assert.Single(mix.Picks);
        Assert.Equal(BudgetLimit.Shop, Assert.Single(mix.Why).Code);
    }
}
