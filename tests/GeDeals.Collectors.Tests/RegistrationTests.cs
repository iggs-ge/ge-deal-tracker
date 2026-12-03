using GeDeals.Core.Contracts;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Collectors.Tests;

public class RegistrationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public void Services_resolve()
    {
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System)
            .AddScoped(_ => database.NewContext()).AddGeDealsCollectors();
        using var scope = services.BuildServiceProvider().CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ICollectionService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IRateService>());
    }

    [Fact]
    public async Task Test_database_is_migrated()
    {
        await using var db = database.NewContext();
        Assert.Equal(0, await db.Listings.CountAsync());
    }
}
