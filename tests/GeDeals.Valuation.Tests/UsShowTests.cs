using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;

namespace GeDeals.Valuation.Tests;

/// <summary>
/// US shop items next to Georgian products (docs/PLAN_0.14.md, section 7.7): no barcode, so LEGO set numbers, maker codes and models are only proposals; never
/// a pair by itself, never Careful; a thing for a set is never proposed; the landed cost takes the shop's grams, else the weight of its kind as an estimate.
/// Pure: no database.
/// </summary>
public class UsShowTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 11);
    private static readonly UsdRate Rate = new(2.588m, Day);

    /// <summary>As the US reader keeps it: the facts of its words worked out by the ingestor.</summary>
    private static UsItem Item(string title, string? vendor, string? sku = null, decimal price = 50, int? grams = null, long id = 1, string source = "shop-a.com",
        IReadOnlyList<string>? tags = null, bool sellsUsed = false, bool from = false)
    {
        var draft = new UsDraft(id.ToString(System.Globalization.CultureInfo.InvariantCulture), title, "h" + id, price, null, from, true, grams, sku, vendor, null, tags ?? []);
        var facts = UsShopIngestor.Read(draft, sellsUsed, Rate.GelPerUnit);
        return new UsItem
        {
            Id = id, SourceCode = source, ExternalId = draft.ExternalId, Url = $"https://{source}/products/h{id}", Title = title, Brand = facts.Brand, KindCode = facts.Kind.Code,
            Sku = sku, DeviceKey = facts.DeviceKey, MakerKey = facts.MakerKey, LegoSet = facts.LegoSet, Condition = facts.Condition, Grams = grams, PriceUsd = price,
            PriceFrom = from, InStock = true, FirstSeenAt = Now, SeenAt = Now, SeenOn = Day,
        };
    }

    private static HeldOffer Held(UsItem item) => UsShopOffers.Held(item, "Shop A", new ImportSettings(), Rate, Day);

    private static PairSide Product(string title, string kind, string? modelKey = null, string? brand = null, decimal price = 400) =>
        new(1, kind, brand ?? ShopBrands.Of(null, title, ShopKinds.Get(kind)), ShopCondition.New, modelKey, ShopModels.Of(kind, brand, title)?.Key, new HashSet<string>(), [title], price);

    private static AbroadLineDto? Match(UsItem item, PairSide product, params MarketPair[] answers) => AbroadPairing.Match(Held(item), product, answers, Day);

    private static MarketPair Said(string key, PairAnswer answer = PairAnswer.Same) => new() { ProductId = 1, UsKey = key, Answer = answer, SaidAt = Now };

    private static readonly PairSide Venator = new(1, "construction-sets", "LEGO", ShopCondition.New, "lego:75367", null, new HashSet<string>(),
        ["LEGO Star Wars Venator-Class Republic Attack Cruiser 75367"], 1900);

    // ---- 7.2: landed cost with grams ----

    [Fact]
    public void Grams_of_the_shop_are_the_weight_of_the_parcel_and_none_are_the_weight_of_the_kind_an_estimate()
    {
        var withGrams = Item("LEGO Star Wars Venator 75367", "LEGO", grams: 450);
        Assert.Equal((0.45m, WeightFrom.Source), UsShopOffers.Parcel(withGrams, new ImportSettings()) is var p ? (p.Kg, p.From) : default);

        var without = Item("LEGO Star Wars Venator 75367", "LEGO");
        var parcel = UsShopOffers.Parcel(without, new ImportSettings());
        Assert.Equal(WeightFrom.Kind, parcel.From);
        var landed = LandedCost.Of(UsShopOffers.Offer(without, "Shop A"), parcel, new ImportSettings(), Rate, Day, LandedUse.Resell)!;
        Assert.Contains(landed.Parts, x => x.Part == LandedPart.Freight && x.Estimate && x.Why.Contains("estimate: weight of", StringComparison.Ordinal));
        // US shipping is never said by a shop: the setting counts, as an estimate.
        Assert.Contains(landed.Parts, x => x.Part == LandedPart.UsShipping && x.Estimate);
    }

    [Fact]
    public void A_line_says_from_its_grams_its_shop_and_its_age()
    {
        var item = Item("LEGO Star Wars Venator 75367", "LEGO", price: 649.99m, grams: 7300, from: true);
        var line = Held(item).Dto;
        Assert.Equal(("Shop A", 649.99m, (decimal?)null, Now), (line.SourceName, line.PriceUsd, line.ShippingUsd, line.SeenAt));
        Assert.Equal(new UsShopFactsDto(true, null, 7300, true, 1, null), line.Shop);
        Assert.NotNull(line.LandedResellGel);
        Assert.True(line.Estimates >= 1);
    }

    // ---- 7.1: proposals, never a pair by itself ----

    [Fact]
    public void A_LEGO_set_number_with_LEGO_as_the_vendor_is_only_proposed_and_never_Careful()
    {
        var item = Item("Star Wars Venator-Class Republic Attack Cruiser", "LEGO", sku: "75367");
        Assert.Equal("75367", item.LegoSet);
        var line = Match(item, Venator)!;
        Assert.Equal((PairWay.Proposed, PairReason.LegoSet, "Same LEGO set number 75367", "shop-a.com:1"), (line.Way, line.Reason, line.Why, line.UsKey));
        Assert.Null(AbroadMatch.ByCode(Held(item).Pair, Venator));
    }

    [Fact]
    public void After_Same_for_one_item_it_is_paired_and_another_shops_item_of_the_number_is_still_a_proposal()
    {
        var mine = Item("LEGO 75367 Venator", "LEGO");
        var other = Item("LEGO 75367 Venator", "LEGO", id: 2, source: "shop-b.com");
        Assert.Equal(PairWay.Said, Match(mine, Venator, Said("shop-a.com:1"))!.Way);
        Assert.Equal(PairWay.Proposed, Match(other, Venator, Said("shop-a.com:1"))!.Way);
        // "Not the same" for the item's key hides it.
        Assert.Null(Match(mine, Venator, Said("shop-a.com:1", PairAnswer.NotSame)));
    }

    [Theory]
    [InlineData("LED Light Kit for LEGO 75367 Venator")]
    [InlineData("Display case for LEGO 75367 Venator")]
    [InlineData("Acrylic stand for LEGO 75367")]
    [InlineData("LEGO 75367 Venator sticker sheet")]
    public void A_thing_for_a_set_is_never_proposed(string title) => Assert.Null(Match(Item(title, "Brickfans"), Venator));

    [Fact]
    public void A_maker_code_is_proposed_only_where_the_shop_vendor_is_the_brand()
    {
        const string kind = "drills";
        var product = Product("Makita XFD131 18V LXT drill driver kit", kind, modelKey: ShopIdentity.ModelKey("Makita", "XFD131"), brand: "Makita");
        var byMaker = Item("Makita 18V LXT Brushless Cordless Driver-Drill Kit", "Makita", sku: "XFD131", price: 199);
        Assert.NotNull(byMaker.MakerKey);
        var line = Match(byMaker, product with { KindCode = byMaker.KindCode })!;
        Assert.Equal((PairWay.Proposed, PairReason.MakerCode, "Same maker code XFD131"), (line.Way, line.Reason, line.Why));

        var reseller = Item("Makita 18V LXT Brushless Cordless Driver-Drill Kit", "Tool Barn", sku: "XFD131", price: 189, id: 2);
        // A reseller is no maker: its own name is the brand it gives, so the code is not the maker's.
        Assert.NotEqual(product.ModelKey, reseller.MakerKey);
        Assert.Null(Match(reseller, product with { KindCode = reseller.KindCode }));
    }

    [Fact]
    public void The_same_model_by_the_titles_is_only_proposed()
    {
        var item = Item("Apple iPhone 15 128GB Black", "Apple", price: 699);
        var product = Product("Apple iPhone 15 128GB", item.KindCode, brand: "Apple", price: 2600);
        Assert.NotNull(item.DeviceKey);
        var line = Match(item, product)!;
        Assert.Equal((PairWay.Proposed, PairReason.Model), (line.Way, line.Reason));
    }

    [Fact]
    public void Words_of_a_US_shop_never_propose_a_pair()
    {
        var item = Item("Philips Sonicare 4100 toothbrush", "Philips", price: 49.99m);
        var product = Product("Philips Sonicare 4100 toothbrush", item.KindCode, brand: "Philips", price: 150);
        Assert.Null(Match(item, product));
    }

    [Theory]
    [InlineData("LEGO 75367 Venator Refurbished", false)]
    [InlineData("LEGO 75367 Venator, pre-owned", false)]
    [InlineData("LEGO 75367 Venator", true)]
    public void A_refurbished_or_pre_owned_item_is_never_proposed(string title, bool proposed)
    {
        var item = Item(title, "LEGO");
        Assert.Equal(proposed, Match(item, Venator) is not null);
        Assert.Equal(proposed, item.Condition == AbroadCondition.New);
    }

    [Fact]
    public void A_shop_that_sells_used_goods_has_no_new_item_unless_the_title_says_so()
    {
        Assert.Null(Match(Item("LEGO 75367 Venator", "LEGO", sellsUsed: true), Venator));
        Assert.NotNull(Match(Item("LEGO 75367 Venator new sealed", "LEGO", sellsUsed: true), Venator));
    }

    [Fact]
    public void The_key_of_a_US_shop_item_is_its_source_and_its_Shopify_id()
    {
        Assert.Equal(("kith.com", "7012345"), UsShopOffers.Split("kith.com:7012345"));
        Assert.Null(UsShopOffers.Split("device:apple|phones|15|"));
        Assert.Null(UsShopOffers.Split("gtin:"));
    }
}
