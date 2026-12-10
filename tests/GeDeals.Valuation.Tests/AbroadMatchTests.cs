using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;

namespace GeDeals.Valuation.Tests;

/// <summary>
/// Which US offer belongs to which Georgian product (docs/PLAN_0.11.md, sections 7.1 and 7.2): by codes that a shop prints, else proposed to the owner, and
/// never when the titles or the models say otherwise. Pure: no database.
/// </summary>
public class AbroadMatchTests
{
    private static PairSide Product(string title, string kind = "construction-sets", string? barcode = null, string? modelKey = null, string? brand = null,
        decimal? price = 300, ShopCondition condition = ShopCondition.New, long id = 1) =>
        new(id, kind, brand ?? ShopBrands.Of(null, title, ShopKinds.Get(kind)), condition, modelKey, condition == ShopCondition.New ? ShopModels.Of(kind, brand, title)?.Key : null,
            barcode is null ? new HashSet<string>() : [barcode], [title], price);

    private static PairOffer BestBuy(string title, string? gtin = null, string? makerKey = null, string kind = "construction-sets", AbroadCondition condition = AbroadCondition.New) =>
        new("Best Buy", true, title, condition, kind, AbroadMatch.BrandOf(title, kind), ShopModels.Of(kind, null, title)?.Key, gtin, makerKey, gtin is null ? "bestbuy:6500001" : "gtin:" + gtin, "bestbuy:6500001", 250);

    private static PairOffer Ebay(string title, string kind = "construction-sets", string? gtin = null, decimal? landed = 250, AbroadCondition condition = AbroadCondition.New,
        string usKey = "ebay-epid:123", string? ownKey = null) =>
        new("eBay", false, title, condition, kind, AbroadMatch.BrandOf(title, kind), ShopModels.Of(kind, null, title)?.Key, gtin, null, gtin is null ? usKey : "gtin:" + gtin, ownKey ?? usKey, landed);

    // ---- 1: barcodes of a shop ----

    [Fact]
    public void A_UPC_of_Best_Buy_is_the_Georgian_barcode_with_a_0_in_front()
    {
        Assert.Equal(PairWay.Barcode, AbroadMatch.ByCode(BestBuy("LEGO 43240", gtin: "0194253401234"), Product("LEGO 43240", barcode: "0194253401234")));
        // A Georgian barcode of 13 digits that does not begin with 0 is no UPC.
        Assert.Null(AbroadMatch.ByCode(BestBuy("Juice", gtin: "0600699506577"), Product("Juice", barcode: "4600699506577")));
    }

    [Fact]
    public void Only_a_source_whose_codes_are_printed_by_a_shop_pairs_by_itself()
    {
        Assert.Null(AbroadMatch.ByCode(Ebay("LEGO 43240", gtin: "0194253401234"), Product("LEGO 43240", barcode: "0194253401234")));
        // and a source that pairs by its codes is never proposed: Best Buy's copy is for display only (section 6.3)
        Assert.Null(AbroadMatch.Propose(BestBuy("LEGO Disney Maleficent's Dragon Form 43240"), Product("LEGO Disney Maleficent's Dragon Form 43240", modelKey: "lego:43240")));
    }

    // ---- 2: maker codes and LEGO set numbers ----

    [Fact]
    public void Maker_and_model_number_of_Best_Buy_are_the_Georgian_maker_code()
    {
        Assert.Equal(PairWay.MakerCode, AbroadMatch.ByCode(BestBuy("LEGO - Maleficent's Dragon Form 43240", makerKey: "lego:43240"), Product("ლეგო 43240", modelKey: "lego:43240")));
        Assert.Null(AbroadMatch.ByCode(BestBuy("LEGO - Castle 43241", makerKey: "lego:43241"), Product("ლეგო 43240", modelKey: "lego:43240")));
    }

    [Fact]
    public void A_LEGO_set_number_in_an_eBay_title_is_proposed()
    {
        var product = Product("LEGO Disney Maleficent's Dragon Form 43240", modelKey: "lego:43240");
        var proposal = AbroadMatch.Propose(Ebay("LEGO 43240 Maleficent's Dragon Form NEW SEALED", usKey: "ebay-epid:777"), product);
        Assert.Equal((PairReason.LegoSet, "ebay-epid:777", "Same LEGO set number 43240"), (proposal!.Reason, proposal.AnswerKey, proposal.Why));
        Assert.Equal(["43240"], AbroadMatch.LegoNumbers("LEGO 43240 Maleficent's Dragon Form NEW SEALED"));
        Assert.Empty(AbroadMatch.LegoNumbers("Mega Bloks 43240 dragon"));

        foreach (var title in new[] { "LEGO 43240 minifigure only", "Compatible with LEGO 43240", "LEGO 43240 instructions only", "LEGO 43240 Maleficent - no box" })
            Assert.True(AbroadMatch.Never(Ebay(title), product) is not null, title);
        Assert.Null(AbroadMatch.Propose(Ebay("LEGO 43241 Castle"), product));
    }

    [Fact]
    public void A_LEGO_set_number_or_words_are_answered_for_the_offer_itself_never_for_its_barcode_or_whole_model()
    {
        // eBay found it by another barcode: "Same" on the set number holds for this offer only.
        var lego = AbroadMatch.Propose(Ebay("LEGO 43240 Maleficent's Dragon Form", gtin: "0673419999999", ownKey: "ebay-us:v1"),
            Product("LEGO Disney Maleficent's Dragon Form 43240", modelKey: "lego:43240"))!;
        Assert.Equal((PairReason.LegoSet, "ebay-us:v1"), (lego.Reason, lego.AnswerKey));

        // An offer with a model key, a Georgian product without one: words, for this offer only.
        var offer = Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 1000, ownKey: "ebay-us:h1") with
            { DeviceKey = "sony|headphones|wh-1000xm5|", UsKey = "device:sony|headphones|wh-1000xm5|" };
        var product = Product("Sony WH-1000XM5 wireless headphones black", kind: "headphones", brand: "Sony", price: 1000);
        Assert.Null(product.DeviceKey);
        var words = AbroadMatch.Propose(offer, product)!;
        Assert.Equal((PairReason.Words, "ebay-us:h1"), (words.Reason, words.AnswerKey));
        Assert.True(AbroadMatch.Applies("ebay-us:h1", offer));
        Assert.False(AbroadMatch.Applies("ebay-us:h1", offer with { OwnKey = "ebay-us:h2" }));
    }

    [Fact]
    public void A_word_against_it_counts_only_when_the_Georgian_title_does_not_have_it()
    {
        var phoneCase = Product("Spigen case for iPhone 15", kind: "phone-cases", barcode: "0194253401234");
        Assert.Null(AbroadMatch.Never(BestBuy("Spigen - Case for Apple iPhone 15", gtin: "0194253401234", kind: "phone-cases"), phoneCase));
        Assert.NotNull(AbroadMatch.Never(BestBuy("Spigen - Case for Apple iPhone 15", gtin: "0194253401234", kind: "phone-cases"), Product("Apple iPhone 15 128 GB", kind: "phones")));
    }

    [Fact]
    public void The_case_of_an_Apple_Watch_is_part_of_its_name()
    {
        // US titles name the watch by its case; Georgian shops leave it out. The offer's kind was judged at its price: a watch, not something for one.
        var watch = Product("Apple Watch Series 11 GPS 42mm Jet Black", kind: "smart-watches", barcode: "0195950123456", price: 1300);
        const string title = "Apple Watch Series 11 GPS 42mm Jet Black Aluminum Case with Black Sport Band - M/L";
        Assert.Equal("smart-watches", ShopKinds.Judge("ebay-us", null, title, price: 1080).Kind.Code); // 399 $ in lari, as the reader judges it
        Assert.NotEqual("smart-watches", ShopKinds.Judge("ebay-us", null, "Apple Watch Series 11 42mm Case Cover Screen Protector", price: 25).Kind.Code);
        var ebay = Ebay(title, kind: "smart-watches");
        Assert.Null(AbroadMatch.Never(ebay, watch));
        Assert.Equal(PairReason.Model, AbroadMatch.Propose(ebay, watch)?.Reason);
        var bestBuy = BestBuy("Apple - Apple Watch Series 11 (GPS) 42mm Jet Black Aluminum Case with Black Sport Band - M/L", gtin: "0195950123456", kind: "smart-watches");
        Assert.Null(AbroadMatch.Never(bestBuy, watch));
        Assert.Equal(PairWay.Barcode, AbroadMatch.ByCode(bestBuy, watch));
        // A case judged as a case is still no watch.
        Assert.NotNull(AbroadMatch.Never(Ebay("Apple Watch Series 11 42mm Case Cover Screen Protector", kind: "phone-cases"), watch));
    }

    [Fact]
    public void A_barcode_of_the_product_says_what_the_item_is_but_not_its_state()
    {
        // AirPods with their charging case, found by the Georgian barcode; the Georgian title leaves the case out.
        var airPods = Product("Apple AirPods Pro 2", kind: "headphones", barcode: "0195949052484", brand: "Apple", price: 750);
        var proposal = AbroadMatch.Propose(Ebay("Apple AirPods Pro 2 Wireless Earbuds with MagSafe Charging Case (USB-C)", kind: "other", gtin: "0195949052484"), airPods);
        Assert.Equal(PairReason.Gtin, proposal?.Reason);
        Assert.Equal(PairWay.Barcode, AbroadMatch.ByCode(BestBuy("Apple - AirPods Pro 2, Wireless Active Noise Cancelling Earbuds with Charging Case", gtin: "0195949052484", kind: "other"), airPods));
        Assert.Null(AbroadMatch.Never(BestBuy("Apple - AirPods Pro 2 with Charging Case", gtin: "0195949052484", kind: "other"), airPods));
        // A word of its state still counts: the same barcode is printed on a refurbished one.
        Assert.NotNull(AbroadMatch.Never(Ebay("Apple AirPods Pro 2 Refurbished", kind: "other", gtin: "0195949052484"), airPods));
    }

    // ---- 3: the same model by the titles ----

    [Fact]
    public void The_same_device_model_is_proposed_for_the_whole_model()
    {
        var product = Product("Apple iPhone 15 128 GB", kind: "phones", price: 2400);
        var offer = Ebay("Apple iPhone 15 128GB Unlocked", kind: "phones");
        Assert.NotNull(offer.DeviceKey);
        var proposal = AbroadMatch.Propose(offer, product)!;
        Assert.Equal((PairReason.Model, "device:" + product.DeviceKey, "Apple iPhone 15, 128 GB"), (proposal.Reason, proposal.AnswerKey, proposal.Model));
        Assert.Equal("Same model by the titles: Apple iPhone 15, 128 GB", proposal.Why);

        // The owner's "Same" for the model holds for every new offer of it, not for a refurbished or used one.
        Assert.True(AbroadMatch.Applies(proposal.AnswerKey, Ebay("Apple iPhone 15 128GB Black", kind: "phones", usKey: "ebay-us:2")));
        Assert.False(AbroadMatch.Applies(proposal.AnswerKey, Ebay("Apple iPhone 15 128GB", kind: "phones", condition: AbroadCondition.Used)));
        Assert.NotNull(AbroadMatch.Never(Ebay("Apple iPhone 15 128GB Refurbished", kind: "phones"), product));
    }

    [Fact]
    public void Two_models_are_never_one()
    {
        var product = Product("Apple iPhone 15 128 GB", kind: "phones", price: 2400);
        Assert.Equal("Another model.", AbroadMatch.Never(Ebay("Apple iPhone 15 256GB Unlocked", kind: "phones"), product));
        Assert.Null(AbroadMatch.Propose(Ebay("Apple iPhone 15 256GB Unlocked", kind: "phones"), product));
    }

    [Fact]
    public void Only_new_offers_are_paired_with_new_products()
    {
        var product = Product("LEGO Disney Maleficent's Dragon Form 43240", modelKey: "lego:43240");
        Assert.NotNull(AbroadMatch.Never(Ebay("LEGO 43240 Maleficent's Dragon Form", condition: AbroadCondition.Opened), product));
        Assert.NotNull(AbroadMatch.Never(BestBuy("LEGO 43240", makerKey: "lego:43240", condition: AbroadCondition.Opened), product));
        Assert.NotNull(AbroadMatch.Never(Ebay("LEGO 43240 Maleficent's Dragon Form"), Product("LEGO 43240", modelKey: "lego:43240", condition: ShopCondition.Used)));
    }

    // ---- barcodes that eBay was asked for, and words ----

    [Fact]
    public void eBay_offers_found_by_a_barcode_are_proposed_and_answered_for_that_barcode()
    {
        var proposal = AbroadMatch.Propose(Ebay("Maleficent dragon set", gtin: "0194253401234"), Product("LEGO 43240", barcode: "0194253401234"))!;
        Assert.Equal((PairReason.Gtin, "gtin:0194253401234", "eBay says this barcode: 0194253401234"), (proposal.Reason, proposal.AnswerKey, proposal.Why));
        Assert.True(AbroadMatch.Applies("gtin:0194253401234", Ebay("Another listing", gtin: "0194253401234", usKey: "x")));
        Assert.False(AbroadMatch.Applies("gtin:0194253401234", Ebay("Another listing", gtin: "0194253409999")));
    }

    [Fact]
    public void Nearly_the_same_words_of_one_brand_and_kind_within_one_and_a_half_times_after_landed_cost()
    {
        var product = Product("Sony WH-1000XM5 wireless headphones black", kind: "headphones", brand: "Sony", price: 1000);
        var proposal = AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 1400), product)!;
        Assert.Equal(PairReason.Words, proposal.Reason);
        Assert.StartsWith("Nearly the same words", proposal.Why);
        Assert.NotNull(AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 1500), product)); // 1.5 times exactly
        Assert.Null(AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 1500.01m), product)); // just above
        Assert.Null(AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 1600), product)); // 1.6 times
        Assert.Null(AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: 600), product)); // 1.67 times the other way
        Assert.Null(AbroadMatch.Propose(Ebay("Sony WH-1000XM5 Wireless Headphones", kind: "headphones", landed: null), product)); // no landed price, no comparison
        Assert.Null(AbroadMatch.Propose(Ebay("Sony WH-CH720N Headphones", kind: "headphones", landed: 1000), product)); // other words
        Assert.Null(AbroadMatch.Propose(Ebay("Bose QuietComfort Ultra Headphones", kind: "headphones", landed: 1000), product)); // other brand
    }

    [Fact]
    public void Words_of_another_size_are_never_proposed()
    {
        var product = Product("Philips Airfryer XL 6.2L", kind: "air-fryers", brand: "Philips", price: 300);
        Assert.Equal(PairReason.Words, AbroadMatch.Propose(Ebay("Philips Airfryer XL 6.2L", kind: "air-fryers", landed: 300), product)?.Reason);
        Assert.Null(AbroadMatch.Propose(Ebay("Philips Airfryer XL 7.3L", kind: "air-fryers", landed: 300), product));
    }

    [Fact]
    public void An_answer_holds_for_its_US_identity_only()
    {
        Assert.True(AbroadMatch.Applies("ebay-epid:123", Ebay("LEGO 43240")));
        Assert.False(AbroadMatch.Applies("ebay-epid:124", Ebay("LEGO 43240")));
        Assert.False(AbroadMatch.Applies("device:apple|phones|15|memory=128", Ebay("LEGO 43240")));
    }
}
