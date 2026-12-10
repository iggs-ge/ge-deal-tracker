using GeDeals.Core.Abroad;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Valuation.Abroad;

namespace GeDeals.Valuation.Tests;

/// <summary>The landed price in lari, part by part (docs/PLAN_0.11.md, section 5.5, tests 1 to 14). Rate 2.5902, day 2026-12-07, USA2Georgia, Delaware, unless said.</summary>
public class LandedCostTests
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private static readonly UsdRate Rate = new(2.5902m, new DateOnly(2026, 12, 5));
    private static readonly ImportSettings Settings = new();
    private static ForwarderInfo Forwarder(string code) => ImportCatalog.Forwarder(code)!;

    private static LandedDto Of(decimal usd, string kind, LandedUse use, decimal? shipping = 0, LandedParcel? parcel = null, DateOnly? day = null,
        ImportSettings? settings = null, ForwarderInfo? forwarder = null, ImportRules? rules = null, UsdRate? rate = null) =>
        LandedCost.Of(new LandedOffer(usd, shipping), parcel ?? LandedParcel.For(kind, settings ?? Settings), settings ?? Settings, rate ?? Rate, day ?? Day, use, rules, forwarder)!;

    private static LandedPartDto Part(LandedDto landed, LandedPart part) => landed.Parts.Single(p => p.Part == part);

    private static string[] Estimated(LandedDto landed) => [.. landed.Parts.Where(p => p.Estimate).Select(p => p.Part.ToString())];

    // ---- 1 to 3: the examples of section 5.3 and the research ----

    [Fact]
    public void A_LEGO_set_of_49_99_dollars_with_free_shipping()
    {
        var own = Of(49.99m, "construction-sets", LandedUse.Own);
        Assert.Equal([129.48m, 0m, 0m, 25.77m, 2.00m, 0m, 0m, 0m, 0m], own.Parts.Select(p => p.Gel));
        Assert.Equal((155.25m, true, 157.25m), (own.CustomsValueGel, own.Exempt, own.TotalGel));
        Assert.Equal(1, own.Estimates);
        Assert.Equal(["Freight"], Estimated(own));

        var resell = Of(49.99m, "construction-sets", LandedUse.Resell);
        Assert.Equal(
            [LandedPart.Item, LandedPart.UsTax, LandedPart.UsShipping, LandedPart.Freight, LandedPart.Handling, LandedPart.Duty, LandedPart.Vat, LandedPart.StateFee, LandedPart.Clearance],
            resell.Parts.Select(p => p.Part));
        Assert.Equal([129.48m, 0m, 0m, 25.77m, 2.00m, 18.63m, 31.30m, 20.00m, 16.00m], resell.Parts.Select(p => p.Gel));
        Assert.Equal((155.25m, false, 243.18m), (resell.CustomsValueGel, resell.Exempt, resell.TotalGel));
        Assert.Equal(3, resell.Estimates);
        Assert.Equal(["Freight", "Duty", "StateFee"], Estimated(resell));

        Assert.Equal((49.99m, PartFrom.You, "Your price, entered now"), (Part(resell, LandedPart.Item).Usd, Part(resell, LandedPart.Item).From, Part(resell, LandedPart.Item).Why));
        Assert.Equal(PartFrom.Official, Part(resell, LandedPart.UsTax).From);
        Assert.Contains("Delaware has no sales tax", Part(resell, LandedPart.UsTax).Why);
        Assert.Equal((9.95m, PartFrom.Forwarder), (Part(resell, LandedPart.Freight).Usd, Part(resell, LandedPart.Freight).From));
        Assert.Equal("Freight, 1.0 kg × 9.95 $", Part(resell, LandedPart.Freight).Name);
        Assert.Contains("weight of construction sets", Part(resell, LandedPart.Freight).Why);
        Assert.Contains("not checked", Part(resell, LandedPart.Duty).Why);
        Assert.Equal("Import duty 12%", Part(resell, LandedPart.Duty).Name);
        Assert.Equal(PartFrom.Forwarder, Part(resell, LandedPart.Clearance).From);
        Assert.Contains("resale", Part(resell, LandedPart.StateFee).Why);
        Assert.Contains("resell", resell.ExemptWhy);
    }

    /// <summary>The reason above the notes already says why a parcel to resell is taxed below 300 ₾; the notes do not say it a second time.</summary>
    [Fact]
    public void A_parcel_to_resell_says_once_why_it_is_taxed_below_300_lari()
    {
        var resell = Of(39.43m, "headphones", LandedUse.Resell);
        Assert.StartsWith("Bought to resell: duty, VAT and fees are counted also below 300 ₾", resell.ExemptWhy);
        Assert.DoesNotContain(resell.Notes, n => n.Contains("Bought to resell", StringComparison.Ordinal));
        Assert.Contains(resell.Notes, n => n.StartsWith("For your own use a parcel up to 300 ₾ and 30 kg pays none", StringComparison.Ordinal));
    }

    [Fact]
    public void The_same_with_a_checked_duty_of_0_percent()
    {
        var rules = ImportCatalog.Rules with { Duties = [new KindDuty(["construction-sets"], "9503", 0, "test")] };
        var resell = Of(49.99m, "construction-sets", LandedUse.Resell, rules: rules);
        Assert.Equal((0m, 27.95m, 221.20m), (Part(resell, LandedPart.Duty).Gel, Part(resell, LandedPart.Vat).Gel, resell.TotalGel));
        Assert.False(Part(resell, LandedPart.Duty).Estimate);
    }

    [Fact]
    public void A_phone_of_629_dollars_is_taxed_for_both_uses()
    {
        foreach (var use in new[] { LandedUse.Own, LandedUse.Resell })
        {
            var phone = Of(629.00m, "phones", use);
            Assert.Equal([1629.24m, 0m, 0m, 12.89m, 32.58m, 0m, 295.58m, 20m, 16m], phone.Parts.Select(p => p.Gel));
            Assert.Equal((1642.13m, false, 2006.29m), (phone.CustomsValueGel, phone.Exempt, phone.TotalGel));
            Assert.Equal(4.975m, Part(phone, LandedPart.Freight).Usd);
            Assert.False(Part(phone, LandedPart.Duty).Estimate);
            Assert.Contains("above 300", phone.ExemptWhy, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---- 4 to 6: the limit, the end of the VAT exemption, the fee bands ----

    /// <summary>A forwarder of 10 $ a kg, no fees, at a rate of 1: the customs value is the price + 10.</summary>
    private static readonly ForwarderInfo Flat = ImportCatalog.Forwarder("usa2georgia")! with { UsdPerKg = 10, Handling = [new FeeBand(null, 0)] };
    private static readonly UsdRate One = new(1, Day);

    [Theory]
    [InlineData(289.99, 1, true)]
    [InlineData(290.00, 1, true)]
    [InlineData(290.01, 1, false)]
    public void Exactly_300_lari_is_free_for_own_use(decimal usd, decimal kg, bool exempt)
    {
        var own = Of(usd, "phones", LandedUse.Own, parcel: new LandedParcel("phones", kg, null, WeightFrom.You), forwarder: Flat, rate: One);
        Assert.Equal((usd + 10, exempt), (own.CustomsValueGel, own.Exempt));
        if (exempt)
            Assert.Equal((0m, 0m, 0m), (Part(own, LandedPart.Duty).Gel, Part(own, LandedPart.Vat).Gel, Part(own, LandedPart.StateFee).Gel));
        else
            Assert.Equal((54.00m, 20m, false), (Part(own, LandedPart.Vat).Gel, Part(own, LandedPart.StateFee).Gel, Part(own, LandedPart.StateFee).Estimate));
    }

    [Theory]
    [InlineData(30.0, true)]
    [InlineData(30.1, false)]
    public void Over_30_kg_is_not_free(decimal kg, bool exempt)
    {
        var flat = Flat with { UsdPerKg = 0 };
        var own = Of(200, "construction-sets", LandedUse.Own, parcel: new LandedParcel("construction-sets", kg, null, WeightFrom.You), forwarder: flat, rate: One);
        Assert.Equal((200m, exempt), (own.CustomsValueGel, own.Exempt));
        if (!exempt)
            Assert.Contains("over 30 kg", own.ExemptWhy, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Food_is_never_free()
    {
        var own = Of(20, "coffee", LandedUse.Own, parcel: new LandedParcel("coffee", 1, null, WeightFrom.You));
        Assert.False(own.Exempt);
    }

    private const string FoodNote = "Food for own use has its own limit (500 ₾ and 30 kg once a day, Tax Code Art. 199): not counted here.";

    [Fact]
    public void Food_for_own_use_has_its_own_limit_so_its_taxes_are_estimates()
    {
        string[] taxes = ["Duty", "Vat", "StateFee", "Clearance"];
        var coffee = Of(20, "coffee", LandedUse.Own, parcel: new LandedParcel("coffee", 1, null, WeightFrom.You));
        Assert.Equal(taxes, Estimated(coffee).Intersect(taxes));
        Assert.Contains(FoodNote, coffee.Notes);
        Assert.DoesNotContain("resale", Part(coffee, LandedPart.StateFee).Why);

        var protein = Of(60, "protein", LandedUse.Own, parcel: new LandedParcel("protein", 2, null, WeightFrom.You));
        Assert.Equal(taxes, Estimated(protein).Intersect(taxes));

        // Pet food (2309) and drinks (group 22) are not food of that rule; to resell, no limit at all.
        foreach (var other in new[] { Of(20, "dog-food", LandedUse.Own, parcel: new LandedParcel("dog-food", 1, null, WeightFrom.You)),
                     Of(20, "water", LandedUse.Own, parcel: new LandedParcel("water", 1, null, WeightFrom.You)),
                     Of(20, "coffee", LandedUse.Resell, parcel: new LandedParcel("coffee", 1, null, WeightFrom.You)) })
        {
            Assert.DoesNotContain(FoodNote, other.Notes);
            Assert.False(Part(other, LandedPart.Vat).Estimate);
        }
    }

    [Fact]
    public void Only_a_parcel_declared_to_resell_is_named_so_in_the_state_fee()
    {
        var heavy = Of(100, "construction-sets", LandedUse.Own, parcel: new LandedParcel("construction-sets", 31, null, WeightFrom.You), forwarder: Flat with { UsdPerKg = 0 }, rate: One);
        Assert.False(heavy.Exempt);
        Assert.DoesNotContain("resale", Part(heavy, LandedPart.StateFee).Why);
        Assert.Contains("resale", Part(Of(100, "construction-sets", LandedUse.Resell), LandedPart.StateFee).Why);
    }

    private const string NearNote = "Close to 300 ₾: a heavier parcel, other shipping or the rate of the day of the declaration may make it taxed.";

    [Theory]
    [InlineData(290.00, true)] // 300 ₾
    [InlineData(260.00, true)] // 270 ₾, 90% of the limit
    [InlineData(259.99, false)]
    public void Close_to_the_limit_it_says_the_parcel_may_be_taxed(decimal usd, bool near)
    {
        var own = Of(usd, "phones", LandedUse.Own, parcel: new LandedParcel("phones", 1, null, WeightFrom.You), forwarder: Flat, rate: One);
        Assert.True(own.Exempt);
        Assert.Equal(near, own.Notes.Contains(NearNote));
    }

    [Fact]
    public void Every_guess_of_a_parcel_can_be_chosen_from_the_lists()
    {
        Assert.All(ImportCatalog.Weights, w => Assert.Contains(w.Kg, ImportCatalog.KgList));
        Assert.All(ImportCatalog.Weights, w => Assert.True(ImportCatalog.IsBox(w.Box), w.Kind));
    }

    [Fact]
    public void The_VAT_exemption_of_parcels_ends_on_1_January_2028()
    {
        var before = Of(49.99m, "construction-sets", LandedUse.Own, day: new DateOnly(2027, 12, 1));
        Assert.Equal((155.25m, 0m, false), (before.CustomsValueGel, Part(before, LandedPart.Vat).Gel, Part(before, LandedPart.Vat).Estimate));

        // Bought on 31 Dec 2027, it is declared in 2028: VAT is counted, as an estimate.
        var late = Of(49.99m, "construction-sets", LandedUse.Own, day: new DateOnly(2027, 12, 31));
        Assert.Equal(2028, late.Arrives!.To.Year);
        Assert.Equal((27.95m, true), (Part(late, LandedPart.Vat).Gel, Part(late, LandedPart.Vat).Estimate));
        Assert.Contains("The parcel exemption from VAT ends on 1 Jan 2028; what applies after is not settled.", late.Notes);

        var after = Of(49.99m, "construction-sets", LandedUse.Own, day: new DateOnly(2028, 1, 1));
        Assert.Equal((27.95m, true, 0m), (Part(after, LandedPart.Vat).Gel, Part(after, LandedPart.Vat).Estimate, Part(after, LandedPart.Duty).Gel));
        Assert.Contains("The parcel exemption from VAT ends on 1 Jan 2028; what applies after is not settled.", after.Notes);
    }

    [Theory]
    [InlineData(2989.99, 20, false)]
    [InlineData(2990.00, 20, true)] // exactly 3,000: the band is not said
    [InlineData(2990.01, 100, false)]
    [InlineData(9990.01, 300, false)]
    public void State_fee_by_band(decimal usd, decimal fee, bool estimate)
    {
        var resell = Of(usd, "phones", LandedUse.Resell, parcel: new LandedParcel("phones", 1, null, WeightFrom.You), forwarder: Flat, rate: One);
        Assert.Equal((usd + 10, fee, estimate), (resell.CustomsValueGel, Part(resell, LandedPart.StateFee).Gel, Part(resell, LandedPart.StateFee).Estimate));
    }

    // ---- 7, 8, 10: weight charged ----

    [Theory]
    [InlineData("construction-sets", 1.2, 40, 30, 10, 1.2)] // volume 2.0 kg, not over 10
    [InlineData("construction-sets", 8, 60, 50, 40, 20)] // volume 20 kg
    [InlineData("shoes", 8, 60, 50, 40, 8)] // never by volume
    [InlineData("construction-sets", 0.05, 15, 10, 8, 0.1)] // at least 100 g
    public void Camex_charges_volume_only_above_10_kg_and_never_for_shoes(string kind, decimal kg, int? l, int? w, int? h, decimal charged)
    {
        var box = l is null ? null : new decimal[] { l.Value, w!.Value, h!.Value };
        var landed = Of(50, kind, LandedUse.Resell, parcel: new LandedParcel(kind, kg, box, WeightFrom.You), settings: Settings with { Forwarder = "camex" });
        var freight = Part(landed, LandedPart.Freight);
        Assert.Equal(charged * 8.95m, freight.Usd);
        Assert.False(freight.Estimate);
    }

    [Fact]
    public void USA2Georgia_charges_volume_with_a_divisor_it_does_not_publish()
    {
        var landed = Of(50, "construction-sets", LandedUse.Resell, parcel: new LandedParcel("construction-sets", 1.2m, [40, 30, 10], WeightFrom.You));
        var freight = Part(landed, LandedPart.Freight);
        Assert.Equal((2.0m * 9.95m, true), (freight.Usd, freight.Estimate));
        Assert.Contains("divisor not published", freight.Why);
    }

    [Fact]
    public void Best_Buy_weight_and_size_in_pounds_and_inches()
    {
        var parcel = LandedParcel.FromSource("headphones", 2.2m, 10, 8, 3);
        Assert.Equal((1.00m, WeightFrom.Source), (parcel.Kg, parcel.From));
        Assert.Equal([25.4m, 20.3m, 7.6m], parcel.BoxCm!);
        var landed = LandedCost.Of(new LandedOffer(99, 0, "Best Buy"), parcel, Settings, Rate, Day, LandedUse.Resell)!;
        var freight = Part(landed, LandedPart.Freight);
        Assert.Equal((9.95m, false), (freight.Usd, freight.Estimate));
        Assert.Contains("weight from Best Buy", freight.Why);
        Assert.Equal((PartFrom.Source, "From Best Buy"), (Part(landed, LandedPart.Item).From, Part(landed, LandedPart.Item).Why));
    }

    // ---- 9: handling ----

    [Theory]
    [InlineData(77.68, 1, false)]
    [InlineData(100, 1, true)] // exactly 100: the band is not said, the lower is taken
    [InlineData(150, 2, false)]
    [InlineData(250, 3, false)]
    [InlineData(1000, 20.00, false)]
    public void Handling_of_USA2Georgia(decimal itemGel, decimal handling, bool estimate)
    {
        var landed = Of(itemGel, "phones", LandedUse.Resell, rate: One);
        Assert.Equal((itemGel, handling, estimate), (Part(landed, LandedPart.Item).Gel, Part(landed, LandedPart.Handling).Gel, Part(landed, LandedPart.Handling).Estimate));
    }

    // ---- 11, 12: what stops a total ----

    [Fact]
    public void A_kind_without_a_weight_has_no_total()
    {
        var landed = Of(49.99m, "board-games", LandedUse.Resell);
        Assert.Equal((null, null, "Weight not known: choose it"), (landed.TotalGel, landed.CustomsValueGel, landed.Missing));
        Assert.Contains(landed.Parts, p => p.Part == LandedPart.Freight && p.Why.Contains("Weight not known: choose it", StringComparison.Ordinal));
    }

    [Fact]
    public void The_weight_of_the_owner_wins_over_our_guess()
    {
        var mine = Settings with { Weights = new Dictionary<string, ParcelSize> { ["construction-sets"] = new(2, null) } };
        var parcel = LandedParcel.For("construction-sets", mine);
        Assert.Equal((2m, WeightFrom.You), (parcel.Kg, parcel.From));
        Assert.Equal((1.5m, WeightFrom.You), (LandedParcel.For("construction-sets", mine, 1.5m).Kg, LandedParcel.For("construction-sets", mine, 1.5m).From));
        Assert.Equal((1.3m, WeightFrom.Kind), (LandedParcel.For("sneakers", Settings).Kg, LandedParcel.For("sneakers", Settings).From)); // from shoes, above it
        Assert.Null(LandedParcel.For("board-games", Settings).Kg);
    }

    [Fact]
    public void An_old_rate_says_its_age_and_no_rate_gives_no_price()
    {
        var old = Of(49.99m, "construction-sets", LandedUse.Resell, rate: new UsdRate(2.5902m, new DateOnly(2026, 12, 4)));
        Assert.Equal(3, old.RateDaysOld);
        Assert.Contains("Rate of 4 Dec, 3 days old.", old.Notes);
        Assert.DoesNotContain(Of(49.99m, "construction-sets", LandedUse.Resell).Notes, n => n.Contains("days old", StringComparison.Ordinal));

        Assert.Null(LandedCost.Of(new LandedOffer(49.99m, 0), LandedParcel.For("construction-sets", Settings), Settings, null, Day, LandedUse.Resell));
    }

    // ---- 13: arrival ----

    [Fact]
    public void Arrival_counts_working_days_without_Georgian_holidays()
    {
        var resell = Of(629, "phones", LandedUse.Resell);
        Assert.Equal((new DateOnly(2027, 1, 4), true), (resell.Arrives!.To, resell.Arrives.HolidaysCounted));

        var noHolidays = Of(629, "phones", LandedUse.Resell, rules: ImportCatalog.Rules with { Holidays = new Dictionary<int, IReadOnlyList<DateOnly>>() });
        Assert.Equal((new DateOnly(2027, 1, 1), false), (noHolidays.Arrives!.To, noHolidays.Arrives.HolidaysCounted));
        Assert.Contains(noHolidays.Notes, n => n.Contains("holidays not counted", StringComparison.Ordinal));

        var camex = Of(629, "phones", LandedUse.Resell, settings: Settings with { Forwarder = "camex" });
        Assert.Equal(new DateOnly(2026, 12, 25), camex.Arrives!.To);
        Assert.True(camex.Arrives.From <= camex.Arrives.To);
    }

    /// <summary>The Easter days of the file are the Orthodox ones (the Julian computus, 13 days to the Gregorian calendar until 2099).</summary>
    [Fact]
    public void The_holiday_list_holds_the_Orthodox_Easter_of_each_year()
    {
        foreach (var (year, days) in ImportCatalog.Rules.Holidays)
        {
            int a = year % 4, b = year % 7, c = year % 19, d = (19 * c + 15) % 30, e = (2 * a + 4 * b - d + 34) % 7;
            var month = (d + e + 114) / 31;
            var easter = new DateOnly(year, month, (d + e + 114) % 31 + 1).AddDays(13);
            Assert.Contains(easter, days);
            Assert.Contains(easter.AddDays(-2), days);
            Assert.Contains(easter.AddDays(1), days);
            Assert.Equal(18, days.Count);
        }
        Assert.Equal([2026, 2027, 2028], ImportCatalog.Rules.Holidays.Keys.Order());
    }

    // ---- 14: words ----

    [Fact]
    public void No_text_suggests_splitting_parcels_or_calls_resale_tax_free()
    {
        var texts = new[] { LandedUse.Own, LandedUse.Resell }
            .SelectMany(use => new[] { Of(49.99m, "construction-sets", use), Of(629, "phones", use), Of(49.99m, "board-games", use), Of(20, "shoes", use, settings: Settings with { Forwarder = "getit" }) })
            .SelectMany(l => l.Parts.SelectMany(p => new[] { p.Name, p.Why }).Concat(l.Notes).Append(l.ExemptWhy))
            .ToList();
        foreach (var word in new[] { "split", "tax free", "tax-free", "save" })
            Assert.DoesNotContain(texts, t => t.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    // ---- every forwarder and every setting gives a price ----

    [Fact]
    public void A_forwarder_that_publishes_little_is_counted_with_estimates()
    {
        var getit = Of(49.99m, "construction-sets", LandedUse.Resell, settings: Settings with { Forwarder = "getit" });
        Assert.True(Part(getit, LandedPart.UsTax).Estimate); // its state is not known
        Assert.True(Part(getit, LandedPart.Clearance).Estimate);
        Assert.Equal(16m, Part(getit, LandedPart.Clearance).Gel);
        Assert.Equal(9.90m, Part(getit, LandedPart.Freight).Usd);

        var other = Of(49.99m, "construction-sets", LandedUse.Resell, settings: Settings with { Forwarder = "other", OtherUsdPerKg = 8.50m, UsState = "other", SalesTaxPct = 6 });
        Assert.Equal((8.50m, PartFrom.Setting), (Part(other, LandedPart.Freight).Usd, Part(other, LandedPart.Freight).From));
        Assert.Equal((2.9994m, 7.77m, PartFrom.Setting), (Part(other, LandedPart.UsTax).Usd, Part(other, LandedPart.UsTax).Gel, Part(other, LandedPart.UsTax).From));
    }

    [Fact]
    public void Shipping_the_shop_does_not_name_and_insurance_come_from_the_settings()
    {
        var landed = Of(49.99m, "construction-sets", LandedUse.Own, shipping: null, settings: Settings with { InsurancePct = 2 });
        var shipping = Part(landed, LandedPart.UsShipping);
        Assert.Equal((7m, 18.13m, PartFrom.Setting, true), (shipping.Usd, shipping.Gel, shipping.From, shipping.Estimate));
        Assert.Equal((2.59m, PartFrom.Setting), (Part(landed, LandedPart.Insurance).Gel, Part(landed, LandedPart.Insurance).From));
        Assert.Equal(129.48m + 18.13m + 25.77m + 2.59m, landed.CustomsValueGel);
    }
}
