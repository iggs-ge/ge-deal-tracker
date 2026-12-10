using GeDeals.Core.Abroad;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation.Abroad;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests;

/// <summary>
/// Ideas from the USA (docs/PLAN_0.11.md, section 8.1), the rules alone: the landed cost to resell is the buying price, the cheapest current Georgian shop
/// the limit. No costs set, a negotiation of 5% and a smallest difference of 10 ₾ unless said. The US prices are made up, as in the plan.
/// </summary>
public class ImportJudgeTests
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private static readonly UsdRate Rate = new(2.5902m, new DateOnly(2026, 12, 5));

    private static ImportFacts Facts(decimal? landed, decimal? limit, AbroadCondition condition = AbroadCondition.New, bool byShopCode = false, bool dutyChecked = true,
        decimal? secondHand = null, string kind = "phones", bool large = false, bool neverIdea = false) =>
        new(1, kind, condition, byShopCode, dutyChecked, landed, limit, secondHand, 5, 0, 0, large, neverIdea, AbroadShown.Ebay);

    private static ImportVerdict Judge(ImportFacts facts, NicheRisk risk = NicheRisk.Normal, bool large = false) => ImportJudge.Judge(facts, risk, 10, large);

    private static decimal Landed(decimal usd, string kind, int pieces = 1)
    {
        var parcel = AbroadShown.Times(LandedParcel.For(kind, new ImportSettings()), pieces);
        return LandedCost.Of(new LandedOffer(usd * pieces, 0), parcel, new ImportSettings(), Rate, Day, LandedUse.Resell)!.TotalGel!.Value;
    }

    [Fact]
    public void The_LEGO_of_the_plan_is_no_idea_because_a_Georgian_shop_sells_it_for_less()
    {
        Assert.Equal(243.18m, Landed(49.99m, "construction-sets"));
        Assert.Equal(ImportFell.LimitBelow, Judge(Facts(243.18m, 179, kind: "construction-sets")).Fell);
        // At 29.99 $ it is 5.29 ₾ below the shop: less than the smallest difference of 10 ₾.
        Assert.Equal(173.71m, Landed(29.99m, "construction-sets"));
        var cheaper = Judge(Facts(173.71m, 179, kind: "construction-sets"));
        Assert.Equal((ImportFell.TooLittle, (BudgetPick?)null), (cheaper.Fell, cheaper.One));
    }

    [Fact]
    public void The_phone_of_the_plan_is_an_idea_with_Normal_and_not_with_Careful()
    {
        Assert.Equal(2006.29m, Landed(629m, "phones"));
        var normal = Judge(Facts(2006.29m, 2899));
        Assert.Null(normal.Fell);
        Assert.Equal((2899m, 892.71m, 44.50m, ImportSellFrom.Shop), (normal.One!.Sell, normal.One.LeftOver, normal.One.Ratio, normal.SellFrom));
        Assert.Equal((AbroadShown.Ebay, 2006.29m, 2899m), (normal.Candidate!.Shop, normal.Candidate.Price, normal.Candidate.Reference));
        // Careful takes only pairs by a shop's code, with a checked duty: the owner's "Same" is no code.
        Assert.Equal(ImportFell.NotCareful, Judge(Facts(2006.29m, 2899), NicheRisk.Careful).Fell);
        Assert.Equal(ImportFell.NotCareful, Judge(Facts(2006.29m, 2899, byShopCode: true, dutyChecked: false), NicheRisk.Careful).Fell);
        var careful = Judge(Facts(2006.29m, 2899, byShopCode: true), NicheRisk.Careful);
        Assert.Equal((2754.05m, 5m), (careful.One!.Sell, careful.One.SellLessPct));
    }

    [Fact]
    public void Careful_sells_for_the_second_hand_price_when_it_is_lower()
    {
        var careful = Judge(Facts(2006.29m, 2899, byShopCode: true, secondHand: 2500), NicheRisk.Careful);
        Assert.Equal((2500m, ImportSellFrom.SecondHand), (careful.One!.Sell, careful.SellFrom));
        Assert.Equal((2899m, ImportSellFrom.Shop), (Judge(Facts(2006.29m, 2899, secondHand: 2500)).One!.Sell, Judge(Facts(2006.29m, 2899, secondHand: 2500)).SellFrom));
    }

    [Theory]
    [InlineData(AbroadCondition.Used)]
    [InlineData(AbroadCondition.Opened)]
    [InlineData(AbroadCondition.Refurbished)]
    public void A_US_offer_that_is_not_new_sells_only_for_the_Georgian_second_hand_price(AbroadCondition condition)
    {
        var used = Judge(Facts(1000, 2899, condition, secondHand: 1450));
        Assert.Equal((1450m, 450m, ImportSellFrom.SecondHand), (used.One!.Sell, used.One.LeftOver, used.SellFrom));
        // The second-hand price is already the lower quarter of the ads less the negotiation: it is not lowered twice.
        Assert.Equal(1450m, Judge(Facts(1000, 2899, condition, byShopCode: true, secondHand: 1450), NicheRisk.Careful).One!.Sell);
        Assert.Equal(ImportFell.CannotSay, Judge(Facts(1000, 2899, condition)).Fell);
    }

    [Fact]
    public void What_is_never_an_idea()
    {
        Assert.Equal(ImportFell.NoLimit, Judge(Facts(2006.29m, null)).Fell);
        Assert.Equal(ImportFell.NoWeight, Judge(Facts(null, 2899)).Fell);
        Assert.Equal(ImportFell.Kind, Judge(Facts(10, 2899, neverIdea: true)).Fell);
        Assert.Equal(ImportFell.Large, Judge(Facts(1000, 2899, kind: "tvs", large: true)).Fell);
        Assert.Null(Judge(Facts(1000, 2899, kind: "tvs", large: true), large: true).Fell);
    }

    [Fact]
    public void The_smallest_left_over_is_10_lari_and_a_share_by_risk()
    {
        // 15% Careful, 10% Normal, 5% Open of what is tied up.
        Assert.Equal(ImportFell.TooLittle, Judge(Facts(1000, 1099)).Fell); // 9.9%
        Assert.Null(Judge(Facts(1000, 1100)).Fell);
        Assert.Null(Judge(Facts(1000, 1050), NicheRisk.Open).Fell);
        Assert.Equal(ImportFell.TooLittle, Judge(Facts(1000, 1049), NicheRisk.Open).Fell);
    }

    [Fact]
    public void Two_pieces_of_one_line_are_one_parcel_with_one_state_fee_and_one_clearance()
    {
        var parcel = AbroadShown.Times(LandedParcel.For("construction-sets", new ImportSettings()), 2);
        var two = LandedCost.Of(new LandedOffer(2 * 49.99m, 0), parcel, new ImportSettings(), Rate, Day, LandedUse.Resell)!;
        Assert.Equal((2m, 310.51m, 20m, 16m), (two.Kg, two.CustomsValueGel, two.Parts.Single(p => p.Part == LandedPart.StateFee).Gel, two.Parts.Single(p => p.Part == LandedPart.Clearance).Gel));
        Assert.Equal(449.37m, two.TotalGel);
        Assert.Equal(486.36m, 2 * Landed(49.99m, "construction-sets"));

        // The line of the budget counts the parcel of its pieces, not pieces times one parcel.
        var verdict = Judge(Facts(243.18m, 400, kind: "construction-sets") with { LandedOf = n => Landed(49.99m, "construction-sets", n) });
        var line = BudgetMix.Line(verdict.Candidate!, 2, NicheRisk.Normal);
        Assert.Equal(two.TotalGel, line.TiedUp);
    }

    [Fact]
    public void The_box_of_several_pieces_is_as_many_times_as_high()
    {
        var parcel = new LandedParcel("laptops", 2.5m, [45m, 32m, 9m], WeightFrom.Kind);
        Assert.Equal(7.5m, AbroadShown.Times(parcel, 3).Kg);
        Assert.Equal([45m, 32m, 27m], AbroadShown.Times(parcel, 3).BoxCm!);
        Assert.Same(parcel, AbroadShown.Times(parcel, 1));
    }

    [Fact]
    public void The_words_against_an_idea_never_promise_or_suggest_splitting()
    {
        var against = ImportJudge.Against(3, ["US iPhones since the 14 have no SIM tray (eSIM only)"], new ArrivalDto(Day.AddDays(20), new DateOnly(2027, 1, 4), true), true);
        Assert.Equal(
            ["Costs carry 3 estimates", "No Georgian warranty", "US iPhones since the 14 have no SIM tray (eSIM only)",
             "The Georgian price is of today; your parcel arrives about 4 Jan", "Customs may add up parcels of the same shop on the same flight"],
            against);
        foreach (var word in new[] { "split", "tax free", "save", "will sell", "profit" })
            Assert.DoesNotContain(against, a => a.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
