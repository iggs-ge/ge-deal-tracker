using GeDeals.Core.Dtos;
using GeDeals.Valuation.Abroad;

namespace GeDeals.Valuation.Tests;

/// <summary>USA vs Georgia (docs/PLAN_0.12.md, section 12): the difference of the landed price against the cheapest Georgian shop, and the tiles.</summary>
public class UsaBoardTests
{
    [Theory]
    [InlineData(2006.29, 2899, -892.71, -30.8)] // the phone of PLAN_0.11.md: cheaper landed from the USA
    [InlineData(240, 179, 61, 34.1)] // the LEGO set: dearer
    [InlineData(100, 100, 0, 0)]
    [InlineData(299.5, 300, -0.5, -0.2)] // one decimal of the percent, half away from zero: 0.1667
    public void The_difference_is_landed_minus_Georgia_in_lari_and_in_percent_of_Georgia(double landed, double georgia, double gel, double pct)
    {
        var (g, p) = UsaBoard.Difference((decimal)landed, (decimal)georgia);
        Assert.Equal(((decimal?)gel, (decimal?)pct), (g, p));
    }

    [Theory]
    [InlineData(null, 100.0)]
    [InlineData(100.0, null)]
    [InlineData(null, null)]
    public void Without_a_landed_total_or_a_Georgian_price_there_is_no_difference(double? landed, double? georgia)
    {
        Assert.Equal(((decimal?)null, (decimal?)null), UsaBoard.Difference((decimal?)landed, (decimal?)georgia));
    }

    [Fact]
    public void The_tiles_count_each_row_once()
    {
        var counts = UsaBoard.Count([(2006.29m, 2899m), (240m, 179m), (100m, 100m), (null, 50m), (80m, null), (null, null)]);
        Assert.Equal(new UsaCountsDto(6, 1, 1, 1, 2, 1), counts);
    }

    [Fact]
    public void No_row_counts_nothing()
    {
        Assert.Equal(new UsaCountsDto(0, 0, 0, 0, 0, 0), UsaBoard.Count([]));
    }
}
