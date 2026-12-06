using System.Globalization;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Docs/PLAN_0.8.md, section 4.5. The medians are those of the official file of Geostat, 2011 to 2026.</summary>
public class ShopSeasonTests(TestDatabase database) : ShopTest(database)
{
    private const string Shoes = "95.8 93.7 96.0 99.7 99.8 99.7 99.0 99.4 100.7 116.5 101.5 97.2";

    private static List<decimal> Numbers(string text) => [.. text.Split(' ').Select(n => decimal.Parse(n, CultureInfo.InvariantCulture))];

    [Theory]
    [InlineData(Shoes, "94 88 85 84 84 84 84 83 84 98 100 97", 19.9, 8, true)]
    [InlineData("99.5 100 100 98.8 98.8 99.2 99.3 99.5 99.4 99.9 100.1 98.6", "99 99 100 99 99 99 98 98 98 99 100 99", 1.6, null, false)]
    public void Levels_of_the_months(string medians, string levels, double pct, int? lowest, bool clear)
    {
        var season = ShopSeasons.Of(Numbers(medians));
        Assert.Equal((levels, (decimal)pct, clear), (string.Join(' ', season.Levels), season.Pct, season.Clear));
        Assert.True(lowest is null || lowest == season.Lowest);
    }

    private static Dictionary<string, string> Years(int count) => Enumerable.Range(2011, count)
        .SelectMany(year => Shoes.Split(' ').Select((change, month) => ($"{year}-{month + 1:00}", change))).ToDictionary(x => x.Item1, x => x.change);

    [Fact]
    public void Nine_years_give_no_season()
    {
        Assert.Null(ShopSeasons.Of(Years(9)));
        var season = ShopSeasons.Of(Years(10));
        Assert.Equal((19.9m, 8, 11, 10), (season!.Value.Season.Pct, season.Value.Season.Lowest, season.Value.Season.Highest, season.Value.Years));
    }

    [Fact]
    public async Task The_newest_numbers_of_a_kind_are_shown_and_without_numbers_nothing()
    {
        Assert.Equal((null, 0), await ResellAsync(s => s.GetSeasonsAsync(default)) is var none ? (none.Month, none.Seasons.Count) : default);
        ExternalFact Fact(string name, string period, int years) => new()
        {
            SourceCode = SourceCodes.Geostat, Key = ExternalFact.PriceChanges + name, Period = period, Values = Years(years), Url = "https://www.geostat.ge", FetchedAt = Time.GetUtcNow(),
        };
        await SaveAsync(Fact("Man's winter shoes", "2026-10", 15), Fact("Man's winter shoes", "2026-11", 16), Fact("Nobody's goods", "2026-11", 16), Fact("Egg", "2026-11", 16)); // eggs do not keep
        var seasons = await ResellAsync(s => s.GetSeasonsAsync(default));
        Assert.Equal(("2026-12", "boots", "Man's winter shoes", 16, true), Assert.Single(seasons.Seasons) is var one ? (seasons.Month, one.KindCode, one.Name, one.Years, one.Clear) : default);
    }

    [Fact]
    public async Task The_average_of_the_country_stands_next_to_a_price_in_the_same_unit()
    {
        ExternalFact Fact(string month, decimal milk) => new()
        {
            SourceCode = SourceCodes.Geostat, Key = ExternalFact.AveragePrices, Period = month, Url = "https://www.geostat.ge", FetchedAt = Time.GetUtcNow(),
            Values = new() { ["Manufactured milk|1 litre"] = milk.ToString(CultureInfo.InvariantCulture), ["Egg|10 piece"] = "5.6158" },
        };
        await SellAsync("2nabiji", 5);
        await ReadAsync("2nabiji", new ShopDraft("e", "კვერცხი 10 ცალი", 6) { ShopCode = "2nabiji", KindCode = "eggs" }, new ShopDraft("f", "კვერცხი", 6) { ShopCode = "2nabiji", KindCode = "eggs" });
        async Task<string> AveragesAsync(string id) => string.Join(';', (await ViewAsync(async v => await v.GetProductAsync((await ItemAsync(id)).ProductId, default)))!.Averages.Select(a => $"{a.Name} {a.Price:0.##} {a.Unit} {a.Month}"));
        Assert.Equal("", await AveragesAsync("e"));
        await SaveAsync(Fact("2026-10", 4), Fact("2026-11", 5.0048m));
        Assert.Equal("Manufactured milk 5 l 2026-11", await AveragesAsync("2nabiji-milk-1"));
        Assert.Equal("Egg 0.56 piece 2026-11", await AveragesAsync("e"));
        Assert.Equal("", await AveragesAsync("f")); // how many is not known
    }
}
