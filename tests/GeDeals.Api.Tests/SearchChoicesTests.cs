using System.Text.Json;
using GeDeals.Collectors;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Api.Tests;

/// <summary>The first thing a customer does is to type a name. It must lead somewhere before a single listing of it is stored.</summary>
public class SearchChoicesTests
{
    private static readonly CategoryTree Tree = new(CategorySeed.Flatten().Select(n => n.Node));

    private static CatalogOption Option(string category, string field, string value, string parent = "") =>
        new() { SourceCode = "x", Category = category, Field = field, Value = value, SourceValue = value, ParentValue = parent };

    private static readonly CatalogOption[] Options =
    [
        Option(Categories.Cars, "make", "Toyota"), Option(Categories.Cars, "make", "Mazda"), Option(Categories.Cars, "make", "MAZ"),
        Option(Categories.Cars, "make", "Mercedes-Benz"), Option(Categories.Cars, "make", "Land Rover"),
        Option(Categories.Parts, "make", "Toyota"), Option(Categories.Parts, "make", "BMW"), Option(Categories.Cars, "make", "BMW"),
        Option(Categories.RealEstate, "city", "თბილისი"), Option(Categories.RealEstate, "district", "ვაკე", "თბილისი"),
        Option(Categories.RealEstate, "district", "დიდი დიღომი", "თბილისი"),
    ];

    private static string Show(ProductQuery q) => q.CategoryCode + string.Concat(q.Filters.OrderBy(f => f.Key)
        .Select(f => $" {f.Key}={(f.Value.In is { } values ? string.Join(',', values) : f.Value.Contains ?? $"{f.Value.Min}-{f.Value.Max}")}"));

    [Theory]
    [InlineData("toyota", "cars make=Toyota|car-parts make=Toyota")]
    [InlineData("prius", "cars title=prius")]
    [InlineData("Toyota Prius 2016", "cars make=Toyota title=prius year=2016-2016")]
    [InlineData("პრიუსი 2015-2018", "cars title=prius year=2015-2018")]
    [InlineData("ტოიოტა კოროლა", "cars make=Toyota title=corolla")]
    [InlineData("mazda", "cars make=Mazda")]
    [InlineData("mercedes", "cars make=Mercedes-Benz")]
    [InlineData("land rover 2012", "cars make=Land Rover year=2012-2012")]
    [InlineData("iphone 13", "phones title=iphone 13")]
    [InlineData("აიფონი 13", "phones title=iphone 13")]
    [InlineData("macbook air", "laptops title=macbook air")]
    [InlineData("ვაკე 2 ოთახი", "flats city=თბილისი district=ვაკე rooms=2-2")]
    [InlineData("2 ოთახიანი ბინა ვაკეში", "flats city=თბილისი district=ვაკე rooms=2-2")]
    [InlineData("house didi dighomi", "houses city=თბილისი district=დიდი დიღომი")]
    [InlineData("საოფისე სკამი ikea", "chairs title=ikea")]
    [InlineData("bmw headlight", "car-parts make=BMW title=ფარი")]
    [InlineData("იაფი ბინა ვაკეში", "flats city=თბილისი district=ვაკე")]
    [InlineData("I want to buy a cheap Prius", "cars title=prius")]
    [InlineData("land cruiser 2012", "cars title=land cruiser year=2012-2012")]
    [InlineData("motorcycle yamaha", "motorcycles title=yamaha")]
    [InlineData("ბინა ვაკეზე", "flats city=თბილისი district=ვაკე")]
    [InlineData("toyota manqana", "cars make=Toyota")] // as many write it in Latin letters
    [InlineData("chair", "")] // the category itself is enough
    [InlineData("2016", "")]
    [InlineData("qwxyz", "")]
    [InlineData("", "")]
    public void Words_lead_to_a_kind_of_product_with_its_filters(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', SearchChoices.Of(text, Tree, Options, 2026).Select(Show)));

    [Theory]
    [InlineData("flat under 300,000", "flat", 300000, "GEL")]
    [InlineData("2 room flat up to $120k in vake", "2 room flat in vake", 120000, "USD")]
    [InlineData("prius below 9 500 usd", "prius", 9500, "USD")]
    [InlineData("iphone less than 900 lari", "iphone", 900, "GEL")]
    [InlineData("iphone max 900 gel", "iphone", 900, "GEL")]
    [InlineData("ბინა 300000-მდე ვაკეში", "ბინა ვაკეში", 300000, "GEL")]
    [InlineData("ბინა 100 000 დოლარამდე", "ბინა", 100000, "USD")]
    [InlineData("სკამი 50 ლარამდე", "სკამი", 50, "GEL")]
    [InlineData("under 500", "", 500, "GEL")]
    [InlineData("iphone 13 pro max 256", "iphone 13 pro max 256", null, null)]
    [InlineData("flat up to 3 rooms", "flat up to 3 rooms", null, null)]
    [InlineData("prius under 150 000 km", "prius under 150 000 km", null, null)]
    [InlineData("under 256gb", "under 256gb", null, null)]
    [InlineData("under 99999999999999999999999999999999", "under 99999999999999999999999999999999", null, null)]
    [InlineData("flat under", "flat under", null, null)]
    [InlineData(null, "", null, null)]
    public void A_highest_price_is_read_from_the_words(string? text, string rest, int? max, string? currency)
    {
        var (product, price) = SearchChoices.HighestPrice(text);
        Assert.Equal((rest, max, currency), (product, (int?)price?.Max, price?.Currency));
    }

    [Theory]
    [InlineData("flat under 300,000", "flats price=-300000")]
    [InlineData("2 room flat vake up to 300k", "flats city=თბილისი district=ვაკე price=-300000 rooms=2-2")]
    public void A_highest_price_is_a_filter_and_no_word_of_the_title(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', SearchChoices.Of(text, Tree, Options, 2026).Select(Show)));

    private static readonly CatalogOption[] RealCars = [.. AutoPapaData.Options.Select(o => Option(Categories.Cars, o.Field, o.Value, o.Make))];

    /// <summary>The 625 models of autopapa.ge are choices as soon as the site is there. Many of them are ordinary words or numbers.</summary>
    [Theory]
    [InlineData("prius", "cars make=Toyota model=Prius")]
    [InlineData("Toyota Prius 2016", "cars make=Toyota model=Prius year=2016-2016")]
    [InlineData("rav4", "cars make=Toyota model=RAV 4")]
    [InlineData("toyota rav 4 2018", "cars make=Toyota model=RAV 4 year=2018-2018")]
    [InlineData("mazda 6", "cars make=Mazda model=6")]
    [InlineData("iphone 6", "phones title=iphone 6")]
    [InlineData("galaxy note 10", "phones title=galaxy note 10")]
    [InlineData("chair 200", "chairs title=200")]
    [InlineData("michelin 205/55 r16", "tires title=michelin 205/55 r16")]
    [InlineData("macbook air", "laptops title=macbook air")]
    public void Models_of_cars_do_not_catch_other_goods(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', SearchChoices.Of(text, Tree, RealCars, 2026).Select(Show)));

    /// <summary>Before the first reading there are no makes in the database either.</summary>
    [Theory]
    [InlineData("toyota", "cars title=toyota")]
    [InlineData("prius", "cars title=prius")]
    [InlineData("iphone 13", "phones title=iphone 13")]
    public void Well_known_names_work_in_an_empty_database(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', SearchChoices.Of(text, Tree, [], 2026).Select(Show)));

    [Theory]
    [InlineData("iphone 13", "phones")]
    [InlineData("michelin 205/55 r16", "tires")]
    [InlineData("საბურავი", "tires")]
    [InlineData("მაცივარი samsung", "fridges")]
    [InlineData("ბინა ვაკე", "flats")]
    [InlineData("gaming chair", "chairs")]
    [InlineData("land", "land")]
    [InlineData("ბორბლები", "tires")]
    [InlineData("macivari", "fridges")]
    [InlineData("motorcycle", "motorcycles")]
    public void The_category_with_the_most_matching_words_is_first(string text, string expected) =>
        Assert.Equal(expected, SearchChoices.Categories(text, Tree)[0].Code);

    [Fact]
    public void A_place_is_first_for_its_own_name() =>
        Assert.All(Tree.Nodes.Values.SelectMany(n => new[] { n.LabelKa, n.LabelEn }), name =>
        {
            var first = SearchChoices.Categories(name, Tree)[0];
            Assert.Contains(name, new[] { first.LabelKa, first.LabelEn });
        });

    [Fact]
    public void Wheels_are_tires_and_rims() =>
        Assert.Equal(["wheels-parts", "tires", "rims"], SearchChoices.Categories("wheels", Tree).Take(3).Select(c => c.Code));

    [Fact]
    public void A_choice_can_be_opened_and_watched_as_it_is()
    {
        Assert.All(new[] { "toyota 2016", "iphone 13", "ვაკე 2 ოთახი" }.SelectMany(t => SearchChoices.Of(t, Tree, Options, 2026)), choice =>
        {
            Assert.False(Tree.IsMixed(choice.CategoryCode));
            var known = CategoryCatalog.Get(Tree.Find(choice.CategoryCode)!.Category).Fields.Select(f => f.Key);
            Assert.All(choice.Filters.Keys, key => Assert.Contains(key, known));
            Assert.NotEqual("{}", JsonSerializer.Serialize(choice, JsonDefaults.Storage));
        });
    }

    [Fact]
    public void Nodes_with_different_kinds_below_them_are_known()
    {
        Assert.Equal(["vehicles", "wheels-parts", "phones-tablets", "electronics"], Tree.Nodes.Keys.Where(Tree.IsMixed));
        Assert.DoesNotContain(SearchChoices.Of("ტრანსპორტი toyota", Tree, Options, 2026), c => Tree.IsMixed(c.CategoryCode));
    }
}
