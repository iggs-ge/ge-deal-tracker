using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>
/// "Help me sell" (docs/PLAN_0.13.md, section 9.4), without a database: the range, the ad text and the order of the sites. Bought for 1,050 ₾ with 40 ₾ of
/// costs and a fee of 5%, one piece: break-even 1,147.37 ₾, 1,148 ₾ for the range.
/// </summary>
public class SellHelperTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private static readonly SellShopDto Zoommer = new(1_299, "Zoommer", Now.AddHours(-2), true);

    private static SecondHandDto Used(SecondHandState state, int count, decimal? middle = null) =>
        new(state, count, SecondHandPrices.Needed, ["gancxadebebi.ge"], middle - 50, middle, middle + 50, middle - 100, 5, null);

    private static SellPriceDto Price(SellCondition condition, SellShopDto? shop = null, SecondHandDto? used = null, decimal? hoped = null) =>
        SellHelper.Price(condition, 1_050, 40, 1, 5, hoped, shop, used, null, null, 5);

    private static SellFactsDto Facts(SellCondition condition = SellCondition.NewOpened, string? note = null, bool georgian = false) =>
        SellHelper.Start with
        {
            Condition = condition, WithBox = true, Warranty = SellWarranty.Shop, WarrantyUntil = "2027-05", Included = ["charger", "cable", "case"], City = SellCity.Tbilisi,
            CanTalk = true, Georgian = georgian, Note = note,
        };

    [Fact]
    public void The_break_even_is_the_bottom_rounded_up_and_a_new_one_starts_at_the_shop_price()
    {
        var price = Price(SellCondition.NewSealed, Zoommer);
        Assert.Equal((1_147.37m, 1_148m, 1_299m, 1_299m, SellBasis.Shop, false), (price.BreakEven, price.Bottom, price.Top, price.Start, price.Basis, price.Below));
        Assert.Equal(5m, price.FirstOfferPct);
        // Opened is new too: the same top.
        Assert.Equal(1_299m, Price(SellCondition.NewOpened, Zoommer).Top);
    }

    [Fact]
    public void A_shop_price_older_than_7_days_is_shown_but_not_used()
    {
        var old = Price(SellCondition.NewSealed, Zoommer with { SeenAt = Now.AddDays(-8), Current = false });
        Assert.Equal((null, null, SellBasis.None, false), (old.Top, old.Start, old.Basis, old.Below));
        Assert.False(old.Shop!.Current);
        Assert.Equal(1_148m, old.Bottom);
    }

    [Fact]
    public void A_used_one_starts_at_the_middle_of_the_used_ads()
    {
        var price = Price(SellCondition.UsedLikeNew, Zoommer, Used(SecondHandState.Known, 14, 1_180));
        Assert.Equal((1_148m, 1_180m, 1_180m, SellBasis.Used), (price.Bottom, price.Top, price.Start, price.Basis));
        // A new one never takes the used price.
        Assert.Equal((1_299m, SellBasis.Shop), (Price(SellCondition.NewSealed, Zoommer, Used(SecondHandState.Known, 14, 1_180)) is var n ? (n.Top, n.Basis) : default));
    }

    [Theory]
    [InlineData(SellHelperTests.TooFew)]
    [InlineData(SellHelperTests.Spread)]
    [InlineData(SellHelperTests.NotComparable)]
    public void Without_a_used_price_a_used_one_takes_the_shop_price(string what)
    {
        var used = what switch
        {
            TooFew => Used(SecondHandState.TooFew, 4),
            Spread => Used(SecondHandState.Spread, 12),
            _ => Used(SecondHandState.NotComparable, 0),
        };
        var price = Price(SellCondition.UsedWorn, Zoommer, used);
        Assert.Equal((1_299m, SellBasis.Shop, used.State), (price.Top, price.Basis, price.Used!.State));
    }

    private const string TooFew = "too few", Spread = "spread", NotComparable = "not comparable";

    [Fact]
    public void Below_the_break_even_there_is_no_range()
    {
        var price = Price(SellCondition.NewSealed, Zoommer with { Price = 1_100 });
        Assert.Equal((1_100m, 1_148m, null, true), (price.Top, price.Bottom, price.Start, price.Below));
    }

    [Fact]
    public void With_no_price_at_all_only_the_break_even_and_his_hope_are_left()
    {
        var price = Price(SellCondition.UsedLikeNew, hoped: 1_250);
        Assert.Equal((null, null, SellBasis.None, false, 1_250m, 1_148m), (price.Top, price.Start, price.Basis, price.Below, price.Hoped, price.Bottom));
    }

    [Fact]
    public void Several_pieces_count_per_piece()
    {
        var price = SellHelper.Price(SellCondition.NewSealed, 2_100, 80, 2, 5, null, Zoommer, null, null, null, 5);
        Assert.Equal((1_147.37m, 1_148m, 1_299m), (price.BreakEven, price.Bottom, price.Top));
    }

    [Fact]
    public void The_english_text_is_made_of_his_choices_and_the_name()
    {
        var text = SellHelper.Text(Facts(note: "Bought in December, used twice."), "Samsung Galaxy S24, 128 GB", "phones", 1_240);
        Assert.Equal(
            "Samsung Galaxy S24, 128 GB, new, box opened\n" +
            "Condition: new, box opened. With box. Shop warranty until May 2027.\n" +
            "Included: charger, cable, case.\n" +
            "Price: 1,240 ₾ (can be talked over). Tbilisi.\n" +
            "Bought in December, used twice.", text.En);
        Assert.Equal((null, 1_240m, false), (text.Ka, text.Price, text.RemovedPhone));
    }

    [Fact]
    public void Other_choices_change_the_lines_and_no_price_leaves_out_the_price_line()
    {
        var facts = SellHelper.Start with { Condition = SellCondition.UsedWorn, WithBox = false, City = SellCity.Other, CanTalk = false };
        var text = SellHelper.Text(facts, "Lenovo IdeaPad 5, 16/512", "laptops", 900.5m);
        Assert.Equal("Lenovo IdeaPad 5, 16/512, used, signs of wear\nCondition: used, signs of wear. Without box. No warranty.\nPrice: 900.50 ₾ (fixed price).", text.En);
        Assert.Equal("Lenovo IdeaPad 5, 16/512, used, signs of wear\nCondition: used, signs of wear. Without box. No warranty.", SellHelper.Text(facts, "Lenovo IdeaPad 5, 16/512", "laptops", null).En);
        Assert.Contains("Maker warranty until Jan 2028.", SellHelper.Text(facts with { Warranty = SellWarranty.Maker, WarrantyUntil = "2028-01" }, "X", null, null).En);
    }

    [Fact]
    public void A_phone_number_in_his_note_comes_out()
    {
        var text = SellHelper.Text(Facts(note: "call 555 12 34 56 after six"), "Samsung Galaxy S24, 128 GB", "phones", 1_240);
        Assert.True(text.RemovedPhone);
        Assert.EndsWith("\ncall after six", text.En);
        Assert.DoesNotContain("555", text.En);
        Assert.Equal(("call after six", true), (SellHelper.CleanNote("call +995 555 123 456 after six", out var removed), removed));
        Assert.Equal((null, false), (SellHelper.CleanNote("   ", out var none), none));
        // No space is left before the comma where the number was.
        Assert.Equal("Battery 91%, call me, screen perfect", SellHelper.CleanNote("Battery 91%, call me 555 12 34 56, screen perfect", out _));
    }

    [Fact]
    public void With_more_than_one_piece_left_the_price_is_for_each()
    {
        var text = SellHelper.Text(Facts(georgian: true), "Samsung Galaxy S24, 128 GB", "phones", 1_240, piecesLeft: 2);
        Assert.Contains("\nPrice: 1,240 ₾ each (can be talked over). Tbilisi.", text.En);
        Assert.Contains("\nერთი ცალის ფასი: 1,240 ₾ (შესაძლებელია შეთანხმება). თბილისი.", text.Ka);
    }

    [Fact]
    public void The_georgian_text_uses_the_georgian_name_of_the_kind_and_fixed_phrases()
    {
        var text = SellHelper.Text(Facts(georgian: true), "Samsung Galaxy S24, 128 GB", "phones", 1_240);
        Assert.Equal(
            "ტელეფონი Samsung Galaxy S24, 128 GB, ახალი, ყუთი გახსნილია\n" +
            "მდგომარეობა: ახალი, ყუთი გახსნილია. ყუთით. მაღაზიის გარანტია 05.2027-მდე.\n" +
            "კომპლექტში: დამტენი, კაბელი, ქეისი.\n" +
            "ფასი: 1,240 ₾ (შესაძლებელია შეთანხმება). თბილისი.", text.Ka);
        Assert.Equal("ლეპტოპი", SellHelper.KindKa("laptops"));
        Assert.Null(SellHelper.KindKa(null));
    }

    [Fact]
    public void Without_a_model_the_georgian_line_names_the_kind_once()
    {
        // ShopNames.Display falls back to "Mobile phones, Qari, 128 GB": the Georgian line takes the Georgian kind word in place of the English one.
        var text = SellHelper.Text(Facts(georgian: true), "Mobile phones, Qari, 128 GB", "phones", 1_240);
        Assert.StartsWith("Mobile phones, Qari, 128 GB, new, box opened\n", text.En);
        Assert.StartsWith("ტელეფონი Qari, 128 GB, ახალი, ყუთი გახსნილია\n", text.Ka);
    }

    [Fact]
    public void A_car_starts_used_without_a_box_and_only_papers_and_other_things_are_included()
    {
        Assert.Equal(SellHelper.Start with { Condition = SellCondition.UsedLikeNew, WithBox = false }, SellHelper.StartFor(Categories.Cars));
        Assert.Equal(SellHelper.Start, SellHelper.StartFor(Categories.Electronics));
        Assert.Equal(SellHelper.Start, SellHelper.StartFor(Categories.General));
        Assert.All([Categories.Cars, Categories.Parts, Categories.RealEstate], c => Assert.False(SellHelper.Boxed(c)));
        Assert.Equal(["papers", "other"], SellHelper.IncludedFor(null, Categories.Cars));
        Assert.Equal(SellHelper.IncludedFor("phones"), SellHelper.IncludedFor("phones", Categories.Electronics));
        // His saved "with box" of a car says nothing in the text.
        var text = SellHelper.Text(SellHelper.StartFor(Categories.Cars) with { WithBox = true, Georgian = true }, "Toyota Prius 2015", null, 30_000, boxed: false);
        Assert.Equal("Toyota Prius 2015, used, like new\nCondition: used, like new. No warranty.\nPrice: 30,000 ₾ (can be talked over). Tbilisi.", text.En);
        Assert.DoesNotContain("ყუთ", text.Ka);
    }

    [Fact]
    public void The_chips_of_included_go_by_kind()
    {
        Assert.Equal(["charger", "cable", "case", "earphones", "papers", "other"], SellHelper.IncludedFor("phones"));
        Assert.Equal(["charger", "bag", "mouse", "papers", "other"], SellHelper.IncludedFor("laptops"));
        Assert.Equal(["charger", "cable", "case", "papers", "earphones", "remote", "other"], SellHelper.IncludedFor("chairs"));
        Assert.Equal(SellHelper.IncludedFor(null), SellHelper.IncludedFor("chairs"));
        Assert.All(SellHelper.IncludedFor("tvs"), c => Assert.Contains(c, SellHelper.AllIncluded));
    }

    [Fact]
    public void The_place_of_a_kind_is_the_top_of_its_branch_of_the_tree()
    {
        Assert.Equal(("computers", "Computers"), SellHelper.PlaceOf("laptops"));
        Assert.Equal("phones-tablets", SellHelper.PlaceOf("phones")!.Value.Code);
        Assert.Null(SellHelper.PlaceOf("bread"));
        Assert.Null(SellHelper.PlaceOf(null));
    }

    [Fact]
    public void Sites_with_most_ads_come_first_and_sites_we_cannot_read_last()
    {
        SellSiteDto Site(string code, int ads, bool canRead) => new(code, code, $"https://{code}", ads, ads == 0 ? null : Now, canRead);
        var sites = SellHelper.Order([Site("ssge", 239, false), Site("mymarket", 0, true), Site("gancxadebebi", 120, true)]);
        Assert.Equal(["gancxadebebi", "mymarket", "ssge"], sites.Select(s => s.Code));
    }
}
