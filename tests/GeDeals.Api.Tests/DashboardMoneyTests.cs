using System.Net;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Api.Tests;

/// <summary>GET /api/dashboards/money (docs/PLAN_0.12.md, sections 10 and 15.2). The numbers themselves: MoneyBoardTests in GeDeals.Valuation.Tests.</summary>
public class DashboardMoneyTests : IAsyncLifetime
{
    /// <summary>The clock of the app says 2 December, 22:00 in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 2);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    [Fact]
    public async Task An_empty_database_gives_zeros_against_the_default_budget_choice()
    {
        var money = await _app.GetAsync<DashboardMoneyDto>("/dashboards/money");
        Assert.Equal((2_000m, 0m, 2_000m, 0m, (decimal?)null), (money.Given, money.TiedUp, money.RestOfChoice, money.Result, money.Waiting));
        Assert.Empty(money.Holdings);
        Assert.Empty(money.Points);
    }

    [Fact]
    public async Task The_same_numbers_as_my_purchases_with_holdings_and_plans_apart()
    {
        await _app.SaveAsync(
            new Flip
            {
                Title = "Kettle", Category = Categories.General, BuyPriceGel = 338, Pieces = 2, BoughtAt = Today.AddDays(-3), HopedPriceGel = 283, SellBy = Today.AddDays(4),
                ActualCosts = [new() { Name = "Transport", AmountGel = 20 }], Sales = [new(Today, 1, 273, null)],
            },
            new Flip { Title = "Drone", Category = Categories.General, BuyPriceGel = 500, Planned = true, BoughtAt = Today });

        var money = await _app.GetAsync<DashboardMoneyDto>("/dashboards/money?days=30");
        var flips = await _app.GetAsync<FlipsDto>("/flips");
        Assert.Equal((179m, 94m, 500m, 1_821m, 104m, true), (money.TiedUp, money.Result, money.InPlans, money.RestOfChoice, money.Waiting, money.CostsSet));
        Assert.Equal((flips.Summary.InvestedOpenGel, flips.Summary.RealProfitGel), (money.TiedUp, money.Result));
        Assert.Equal((30, Today.AddDays(-30)), (money.Days!.Value, money.From!.Value));
        var held = Assert.Single(money.Holdings);
        var kettle = flips.Items.Single(x => x.Title == "Kettle");
        Assert.Equal((kettle.Id, 179m, 4, 3, kettle.Hold!.Direction), (held.FlipId, held.TiedUpLeft, held.DaysLeft!.Value, held.DaysHeld, held.Direction));
    }

    [Fact]
    public async Task The_money_given_to_spend_my_budget_is_read_from_its_choices()
    {
        await using (var db = _app.Db())
        {
            var settings = db.Settings.Single();
            settings.Shops = settings.Shops with { Niches = settings.Shops.Niches with { Money = 5_000 } };
            await db.SaveChangesAsync();
        }
        Assert.Equal(5_000m, (await _app.GetAsync<DashboardMoneyDto>("/dashboards/money")).Given);
    }

    [Fact]
    public async Task A_wrong_period_is_refused_with_its_field()
    {
        var answer = await _app.CreateClient().GetAsync("/api/dashboards/money?days=7");
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("\"days\"", await answer.Content.ReadAsStringAsync());
    }
}
