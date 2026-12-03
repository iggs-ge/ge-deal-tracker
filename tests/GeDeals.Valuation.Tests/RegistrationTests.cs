using GeDeals.Core.Contracts;
using GeDeals.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Valuation.Tests;

public class RegistrationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public void Services_resolve_and_telegram_is_off_without_configuration()
    {
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System)
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddScoped(_ => database.NewContext()).AddGeDealsValuation();
        using var scope = services.BuildServiceProvider().CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IValuationService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAdvisorService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IRuleService>());
        Assert.False(scope.ServiceProvider.GetRequiredService<IAlertService>().TelegramConnected);
    }
}
