using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>
/// The sample on the real web (docs/PLAN_0.14.md, section 12, part 2). Started by hand only, with US_SAMPLE set to a file of hosts and US_SAMPLE_OUT to the
/// file for the results; never in a normal run. It goes through the one US door with the honest name, into a test database ge_deals_test_* only: robots.txt,
/// /meta.json and one page of /products.json a host, at most. The build may ask at most 60 US shops in all.
/// </summary>
public class UsListSampleTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const int MostHosts = 55; // 5 were asked by the sample of USREAD

    [Fact]
    public async Task The_check_on_a_small_sample_of_real_hosts()
    {
        if (Environment.GetEnvironmentVariable("US_SAMPLE") is not { } file || Environment.GetEnvironmentVariable("US_SAMPLE_OUT") is not { } output)
            return;
        var hosts = (await File.ReadAllLinesAsync(file)).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        Assert.InRange(hosts.Count, 1, MostHosts);
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).AddScoped(_ => database.NewContext()).AddGeDealsCollectors().BuildServiceProvider();
        await using (var db = database.NewContext())
        {
            await DatabaseSeeder.EnsureAsync(db, TimeProvider.System);
            await db.Database.ExecuteSqlRawAsync("delete from us_shops; delete from sources where reader = 'shopify-us'");
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { Markets = [MarketCodes.Usa], UsShops = row.Data.UsShops with { On = true } };
            await db.SaveChangesAsync();
            var result = await GeDeals.Core.Shops.UsImport.AddAsync(db, new StringReader(string.Join('\n', hosts)), "sample.txt", false, DateTimeOffset.UtcNow, default);
            Assert.Equal(hosts.Count, result.Kept);
        }
        for (var step = 0; step < 3 * MostHosts; step++)
        {
            await using var scope = services.CreateAsyncScope();
            if (!await scope.ServiceProvider.GetRequiredService<IUsListService>().NextAsync(default))
                break;
        }
        await using var check = database.NewContext();
        var shops = await check.UsShops.AsNoTracking().OrderBy(s => s.Rank).ThenBy(s => s.Id).ToListAsync();
        var hours = await check.UsHours.AsNoTracking().ToListAsync();
        var lines = shops.Select(s => string.Join('\t', s.Host, s.State, s.Reason ?? "", s.GroupCode ?? "", s.Currency ?? "", s.ProductsCount?.ToString() ?? "",
            s.GramsShare?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "", s.SellsUsed ? "sells used" : "")).Prepend("host\tstate\treason\tgroup\tcurrency\tproducts\tgrams share\tused")
            .Append($"requests\t{hours.Sum(h => h.Requests)}\tchecks\t{hours.Sum(h => h.Checks)}\tbytes\t{hours.Sum(h => h.Bytes)}")
            .Append($"limited (429 or 430)\t{shops.Count(s => s.Reason?.Contains("too many requests", StringComparison.Ordinal) == true)}");
        await File.WriteAllLinesAsync(output, lines);
    }
}
