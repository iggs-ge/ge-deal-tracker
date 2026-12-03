using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Tests;

public class FlipResultsTests
{
    private static readonly DateOnly Today = new(2027, 3, 10);

    private static Flip Flip(int id, decimal buy, decimal? sell, decimal? market = null, decimal? expected = null, string category = Categories.Cars) => new()
    {
        Id = id, Title = "Sample", Category = category, BuyPriceGel = buy, BoughtAt = Today.AddDays(-10 - id),
        ActualCosts = [new() { Name = "Transport", AmountGel = 300 }, new() { Name = "Repair", AmountGel = 200 }],
        SellPriceGel = sell, SoldAt = sell is null ? null : Today.AddDays(-10), MarketPriceAtBuyGel = market, ExpectedProfitGel = expected,
    };

    [Fact]
    public void Sold_flip_shows_the_real_profit()
    {
        var dto = FlipResults.ToDto(Flip(20, 10000, 12600), Today);
        Assert.Equal((500m, 2100m, 20m, 20), (dto.TotalCostsGel, dto.RealProfitGel!.Value, dto.RoiPct!.Value, dto.DaysHeld)); // 2,100 / 10,500
    }

    [Fact]
    public void Open_flip_has_no_profit_yet_and_counts_days_to_today()
    {
        var dto = FlipResults.ToDto(Flip(5, 10000, null), Today);
        Assert.Equal((null, null, 15), (dto.RealProfitGel, dto.RoiPct, dto.DaysHeld));
    }

    [Fact]
    public void Summary_compares_real_and_expected_results()
    {
        var dto = FlipResults.ToDto(
        [
            Flip(1, 10000, 11000, market: 12500, expected: 1000), // real 500, 12% under market
            Flip(2, 10000, 11400, market: 12000, expected: 1000), // real 900, 5%
            Flip(3, 10000, 9000, market: 10000, expected: 500), // real -1,500, 10%
            Flip(4, 10000, null, market: 10000, expected: 5000),
            Flip(5, 1000, 2000, category: Categories.Electronics), // real 500, no estimate
            Flip(6, 1000, 1800, market: 2000, expected: 300, category: Categories.Parts),
        ], Today);
        var s = dto.Summary;
        Assert.Equal((1, 5), (s.OpenCount, s.SoldCount));
        Assert.Equal(10500, s.InvestedOpenGel);
        Assert.Equal(500 + 900 - 1500 + 500 + 300, s.RealProfitGel);
        Assert.Equal(3.4m, s.AverageDaysHeld); // (1 + 2 + 3 + 5 + 6) / 5
        Assert.Equal(1, dto.Items[0].Id);
        Assert.Equal([Categories.Cars, Categories.Parts], s.Accuracy.Select(a => a.Category));
        Assert.Equal((3, 2500m, -100m, 10m), (s.Accuracy[0].Count, s.Accuracy[0].ExpectedProfitGel, s.Accuracy[0].RealProfitGel, s.Accuracy[0].MeasuredNegotiationPct!.Value));
        Assert.Null(s.Accuracy[1].MeasuredNegotiationPct); // one flip is not enough
    }

    [Fact]
    public void Empty_list()
    {
        var s = FlipResults.ToDto([], Today).Summary;
        Assert.Equal((0, 0, 0m, null), (s.OpenCount, s.SoldCount, s.RealProfitGel, s.AverageDaysHeld));
    }
}
