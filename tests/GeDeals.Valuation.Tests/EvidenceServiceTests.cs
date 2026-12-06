using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class EvidenceServiceTests(TestDatabase database) : DatabaseTest(database)
{
    private const string Vin = "JTDKN3DU5A0123456";

    private async Task<EvidenceDto> Of(Listing x, string code) =>
        (await EvidenceAsync(e => e.ForListingAsync(x.Id, default))).Single(e => e.Code == code);
    private async Task<string[]> Codes(Listing x) => [.. (await EvidenceAsync(e => e.ForListingAsync(x.Id, default))).Select(e => e.Code)];
    private static ExternalFact Fact(string key, string period, params (string, string)[] values) => new()
    {
        SourceCode = key.StartsWith("rppi") ? "geostat" : "nhtsa", Key = key, Period = period, Url = "https://example.test/fact", FetchedAt = Now.AddDays(-3),
        Values = values.ToDictionary(v => v.Item1, v => v.Item2),
    };

    [Fact]
    public async Task What_was_not_looked_up_is_never_fine()
    {
        var car = Car(1, change: x => x.Vin = Vin);
        var flat = Flat(1);
        var land = Property("land", 1, 600);
        var phone = Phone(1);
        await SaveAsync(car, flat, land, phone);
        Assert.Equal(["usdRate", "vinDecoded", "carRecords"], await Codes(car));
        Assert.Equal(["usdRate", "tbilisiPriceIndex", "registry"], await Codes(flat));
        Assert.Equal(["usdRate", "tbilisiPriceIndex", "registry", "landUse"], await Codes(land));
        Assert.Empty(await Codes(phone));
        foreach (var x in new[] { car, land })
            Assert.All((await EvidenceAsync(e => e.ForListingAsync(x.Id, default))).Where(e => e.Code != "usdRate"),
                e => Assert.Equal((EvidenceState.NotChecked, EvidenceEffect.Info, null, 0), (e.State, e.Effect, e.Date, e.Values.Count)));
        Assert.Empty(await EvidenceAsync(e => e.ForListingAsync(-1, default)));
    }

    [Fact]
    public async Task The_dollar_rate_has_its_change_over_30_days()
    {
        var flat = Flat(1);
        await SaveAsync(flat, new ExchangeRate { Currency = "USD", ValidFrom = new(2027, 3, 9), GelPerUnit = 2.6m });
        var rate = await Of(flat, "usdRate");
        Assert.Equal((EvidenceState.Found, EvidenceEffect.Info, new DateOnly(2027, 3, 9)), (rate.State, rate.Effect, rate.Date!.Value));
        Assert.Equal(("2.6", "2027-03-09", "4"), (rate.Values["rate"], rate.Values["date"], rate.Values["changePct30"])); // 2.5 before
    }

    [Theory]
    [InlineData(16000, EvidenceEffect.For)]
    [InlineData(17000, EvidenceEffect.Info)]
    [InlineData(21000, EvidenceEffect.Against)]
    public async Task The_estimate_of_the_site(int asking, EvidenceEffect effect)
    {
        var car = Car(asking, change: x => (x.SiteEstimateMinGel, x.SiteEstimateGel, x.SiteEstimateMaxGel) = (17000, 18500, 20000));
        await SaveAsync(car);
        var estimate = await Of(car, "siteEstimate");
        Assert.Equal((effect, "17000", "20000", asking.ToString()), (estimate.Effect, estimate.Values["min"], estimate.Values["max"], estimate.Values["asking"]));
    }

    [Theory]
    [InlineData("3", EvidenceEffect.For)]
    [InlineData("2.9", EvidenceEffect.Info)]
    [InlineData("-3", EvidenceEffect.Against)]
    public async Task The_price_index_is_for_tbilisi_only(string yearPct, EvidenceEffect effect)
    {
        var flat = Flat(1);
        var batumi = Flat(1, change: x => x.City = "ბათუმი");
        await SaveAsync(flat, batumi, Fact("rppi:tbilisi", "2026-Q3", ("changeYearPct", "50")), Fact("rppi:tbilisi", "2026-Q4", ("changeYearPct", yearPct), ("changeQuarterPct", "1")));
        var index = await Of(flat, "tbilisiPriceIndex");
        Assert.Equal((effect, "2026-Q4", "https://example.test/fact"), (index.Effect, index.Values["period"], index.SourceUrl));
        Assert.DoesNotContain("tbilisiPriceIndex", await Codes(batumi));
        var product = await EvidenceAsync(e => e.ForProductAsync(new ProductQuery("flats", new Dictionary<string, FilterValue> { ["city"] = new() { In = ["თბილისი"] } }), default));
        Assert.Equal(["usdRate", "tbilisiPriceIndex"], product.Select(e => e.Code));
        Assert.Equal(["usdRate"], (await EvidenceAsync(e => e.ForProductAsync(new ProductQuery("flats", new Dictionary<string, FilterValue>()), default))).Select(e => e.Code));
        Assert.Empty(await EvidenceAsync(e => e.ForProductAsync(new ProductQuery("chairs", new Dictionary<string, FilterValue>()), default)));
    }

    /// <summary>Now is March 2027. The second quarter should have been replaced long ago.</summary>
    [Fact]
    public async Task An_old_price_index_is_shown_but_speaks_for_nothing()
    {
        var flat = Flat(1);
        await SaveAsync(flat, Fact("rppi:tbilisi", "2026-Q2", ("changeYearPct", "8")));
        var index = await Of(flat, "tbilisiPriceIndex");
        Assert.Equal((EvidenceState.Found, EvidenceEffect.Info, "2026-Q2"), (index.State, index.Effect, index.Values["period"]));
    }

    [Theory]
    [InlineData("TOYOTA", "2016", EvidenceEffect.For)]
    [InlineData("TOYOTA", "2012", EvidenceEffect.Against)]
    [InlineData("HONDA", "2016", EvidenceEffect.Against)]
    [InlineData("TOYOTA", "2017", EvidenceEffect.Info)] // the year of the model begins in the autumn before
    [InlineData("TOYOTA", null, EvidenceEffect.Info)]
    public async Task What_the_vin_says_about_the_car(string make, string? year, EvidenceEffect effect)
    {
        var car = Car(1, change: x => x.Vin = Vin);
        await SaveAsync(car, Fact("vin:JTDKN3DU5A0", "2027-03-07", [("make", make), ("model", "Prius"), .. year is null ? [] : new[] { ("year", year) }]));
        Assert.Equal((EvidenceState.Found, effect, new DateOnly(2027, 3, 7)), (await Of(car, "vinDecoded") is var e ? (e.State, e.Effect, e.Date!.Value) : default));
        Assert.Equal(year is not null, (await Codes(car)).Contains("recalls"));
    }

    [Fact]
    public async Task A_vin_that_nobody_knows_is_not_checked_and_recalls_are_counted()
    {
        var unknown = Car(1, change: x => x.Vin = "WDB9634031L123456");
        var known = Car(1, change: x => x.Vin = Vin);
        await SaveAsync(unknown, known, Fact("vin:WDB9634031L", "2027-03-07"), Fact("vin:JTDKN3DU5A0", "2027-03-07", ("make", "TOYOTA"), ("model", "Prius"), ("year", "2016")),
            Fact("recalls:toyota:prius:2016", "2027-03-07", ("count", "2")));
        Assert.Equal(EvidenceState.NotChecked, (await Of(unknown, "vinDecoded")).State);
        Assert.Equal((EvidenceState.Found, EvidenceEffect.Info, "2"), (await Of(known, "recalls") is var e ? (e.State, e.Effect, e.Values["count"]) : default));
    }

    [Fact]
    public async Task Ticks_of_the_customer_become_evidence()
    {
        var flat = Flat(1);
        await SaveAsync(flat);
        ChecklistTick Tick(string code, ChecklistResult result = ChecklistResult.Ok) => new() { ListingId = flat.Id, Code = code, Result = result, CheckedAt = Now.AddDays(-1) };
        await SaveAsync(Tick("owner"), Tick("mortgage"), Tick("shared"));
        Assert.Equal(EvidenceState.NotChecked, (await Of(flat, "registry")).State); // the area is open
        var items = await EvidenceAsync(e => e.ChecklistAsync(flat.Id, null, default));
        Assert.Equal((ChecklistResult.Ok, Now.AddDays(-1)), (items.Single(i => i.Code == "owner").Result!.Value, items.Single(i => i.Code == "owner").CheckedAt!.Value));
        Assert.Null(items.Single(i => i.Code == "area").Result);
        await SaveAsync(Tick("area", ChecklistResult.Problem));
        Assert.Equal((EvidenceState.Found, EvidenceEffect.Against, new DateOnly(2027, 3, 9)), (await Of(flat, "registry") is var e ? (e.State, e.Effect, e.Date!.Value) : default));
        Assert.Empty(await EvidenceAsync(e => e.ChecklistAsync(-1, null, default)));
    }

    [Fact]
    public async Task All_ticks_fine_is_good_evidence_also_for_an_item_the_customer_found()
    {
        var check = new DealCheck { CategoryCode = "land", Input = new("land", "მიწა", new() { PropertyType = "land" }, "თბილისი", 600, 1000, "GEL", null, null, null), CreatedAt = Now, UpdatedAt = Now };
        await SaveAsync(check);
        await SaveAsync(new[] { "owner", "mortgage", "shared", "area", "use" }.Select(code => new ChecklistTick { DealCheckId = check.Id, Code = code, Result = ChecklistResult.Ok, CheckedAt = Now }));
        var evidence = await EvidenceAsync(e => e.ForDealCheckAsync(check.Id, default));
        Assert.Equal([("registry", EvidenceEffect.For), ("landUse", EvidenceEffect.For)], evidence.TakeLast(2).Select(e => (e.Code, e.Effect)));
        Assert.Equal(5, (await EvidenceAsync(e => e.ChecklistAsync(null, check.Id, default))).Count(i => i.Result == ChecklistResult.Ok));
    }
}
