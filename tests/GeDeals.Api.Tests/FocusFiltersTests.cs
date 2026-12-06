using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Api.Tests;

public class FocusFiltersTests
{
    private static Listing Car() => new()
    {
        SourceCode = SourceCodes.MyAuto, ExternalId = "1", Url = "https://example.test/1", Title = "Toyota Prius",
        Category = Categories.Cars, City = "თბილისი", SellerType = SellerType.Private, PriceGel = 26000, PriceUsd = 10000,
        Attributes = new() { Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, CustomsCleared = true },
    };

    public static TheoryData<string, FilterValue, bool> Cases => new()
    {
        { "make", new() { In = ["toyota", "Lexus"] }, true },
        { "make", new() { In = ["Lexus"] }, false },
        { "make", new() { In = [] }, true },
        { "year", new() { Min = 2016, Max = 2016 }, true },
        { "year", new() { Min = 2017 }, false },
        { "engine", new() { Min = 1.8m }, true },
        { "mileage", new() { Max = 100000 }, false }, // unknown mileage does not match
        { "price", new() { Max = 10000, Currency = "USD" }, true },
        { "price", new() { Max = 10000, Currency = "GEL" }, false },
        { "customsCleared", new() { Is = true }, true },
        { "customsCleared", new() { Is = false }, false },
        { "city", new() { In = ["თბილისი"] }, true },
        { "city", new() { In = ["Tbilisi"] }, true }, // as a customer of the English app types it
        { "city", new() { In = ["Batumi"] }, false },
        { "sellerType", new() { In = ["dealer"] }, false },
        { "title", new() { Contains = "prius" }, true },
        { "fuel", new() { In = ["hybrid"] }, false }, // unknown fuel does not match
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_each_field_type(string key, FilterValue filter, bool expected) =>
        Assert.Equal(expected, FocusFilters.Matches(Car(), new Dictionary<string, FilterValue> { [key] = filter }));

    [Fact]
    public void Segment_keeps_make_and_drops_price_and_year()
    {
        var segment = FocusFilters.Segment(Categories.Cars, new Dictionary<string, FilterValue>
        {
            ["make"] = new() { In = ["Toyota"] }, ["year"] = new() { Min = 2018 }, ["price"] = new() { Max = 5 },
        });
        Assert.Equal(["make"], segment.Keys);
    }

    [Fact]
    public void Key_ignores_order()
    {
        var a = new Dictionary<string, FilterValue> { ["make"] = new() { In = ["A", "B"] }, ["model"] = new() { In = ["C"] } };
        var b = new Dictionary<string, FilterValue> { ["model"] = new() { In = ["C"] }, ["make"] = new() { In = ["B", "A"] } };
        Assert.Equal(FocusFilters.Key(a), FocusFilters.Key(b));
    }

    /// <summary>Every filter key must be a real attribute or one of the listing columns the matcher knows.</summary>
    [Fact]
    public void Every_catalog_field_exists_on_the_listing()
    {
        string[] columns = ["price", "city", "area", "sellerType", "title"];
        var attributes = typeof(ListingAttributes).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]);
        Assert.All(CategoryCatalog.All.SelectMany(c => c.Fields), f => Assert.Contains(f.Key, columns.Concat(attributes)));
    }
}
