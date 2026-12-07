using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace GeDeals.Api.Tests;

/// <summary>A copy of the app beside the real one: its own port and database, and never ge_deals (docs/PLAN_0.10.md, sections 8.4 and 8.6, tests 6 to 8).</summary>
public class CopyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Secrets = "Host=127.0.0.1;Port=5433;Username=someone;Password=secret-word;Database=ge_deals";

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    // ---- 6: port ----

    [Fact]
    public void Without_a_setting_the_port_is_5080()
    {
        Assert.Equal(5080, AppHost.Port(Config()));
        Assert.False(AppHost.IsCopy(Config()));
        Assert.Equal(5081, AppHost.Port(Config(("App:Port", "5081"))));
        Assert.True(AppHost.IsCopy(Config(("App:Port", "5081"))));
        Assert.Throws<InvalidOperationException>(() => AppHost.Port(Config(("App:Port", "eighty"))));
    }

    [Fact]
    public async Task Kestrel_listens_on_the_port_of_the_setting()
    {
        int port;
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            port = ((IPEndPoint)free.LocalEndpoint).Port;
        }
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = port.ToString() });
        builder.WebHost.ConfigureKestrel(kestrel => LocalOnly.Listen(kestrel, AppHost.Port(builder.Configuration)));
        await using var app = builder.Build();
        await app.StartAsync();
        Assert.Equal($"http://127.0.0.1:{port}", Assert.Single(app.Urls));
    }

    [Theory]
    [InlineData(null, "http://127.0.0.1:5080", HttpStatusCode.NotFound)]
    [InlineData(null, "http://127.0.0.1:5081", HttpStatusCode.Forbidden)]
    [InlineData("5081", "http://127.0.0.1:5081", HttpStatusCode.NotFound)]
    [InlineData("5081", "http://localhost:5081", HttpStatusCode.NotFound)]
    [InlineData("5081", "http://127.0.0.1:5080", HttpStatusCode.Forbidden)]
    public async Task Only_the_own_port_may_change_something(string? port, string origin, HttpStatusCode expected)
    {
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = port })));
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/nothing") { Content = JsonContent.Create(new { }) };
        request.Headers.Add("Origin", origin);
        Assert.Equal(expected, (await app.CreateClient().SendAsync(request)).StatusCode);
    }

    // ---- 7: database of a copy ----

    [Fact]
    public void The_database_of_a_copy_replaces_only_the_name()
    {
        var copy = new NpgsqlConnectionStringBuilder(AppHost.ConnectionString(Config(("ConnectionStrings:Default", Secrets), ("App:Database", "ge_deals_copy"))));
        var secrets = new NpgsqlConnectionStringBuilder(Secrets);
        Assert.Equal(("ge_deals_copy", secrets.Host, secrets.Port, secrets.Username, secrets.Password), (copy.Database, copy.Host, copy.Port, copy.Username, copy.Password));
        Assert.Equal(Path.Combine(ProjectPaths.DailyBackups, "ge_deals_copy"), Backup.FolderOf(copy.ConnectionString));

        Assert.Equal(Secrets, AppHost.ConnectionString(Config(("ConnectionStrings:Default", Secrets))));
        Assert.Equal(Secrets, AppHost.ConnectionString(Config(("ConnectionStrings:Default", Secrets), ("App:Database", ""))));
        Assert.Equal(ProjectPaths.DailyBackups, Backup.FolderOf(Secrets));
    }

    [Theory]
    [InlineData("GE_DEALS")]
    [InlineData("ge deals")]
    [InlineData("x;Host=evil")]
    public void A_name_that_is_no_plain_name_is_refused(string name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => AppHost.ConnectionString(Config(("ConnectionStrings:Default", Secrets), ("App:Database", name))));
        Assert.DoesNotContain("secret-word", error.Message);
    }

    // ---- 8: start guard ----

    [Theory]
    [InlineData("ge_deals", 5081, false)]
    [InlineData("ge_deals", 5080, true)]
    [InlineData("ge_deals_copy", 5081, true)]
    [InlineData("ge_deals_copy", 5080, true)]
    [InlineData("ge_deals_test_0123456789abcdef", 5081, true)]
    [InlineData("ge_deals_test_0123456789abcdef", 5080, true)]
    public void Ge_deals_belongs_to_port_5080(string database, int port, bool allowed)
    {
        var refusal = AppHost.Refusal(new NpgsqlConnectionStringBuilder(Secrets) { Database = database }.ConnectionString, port);
        Assert.Equal(allowed, refusal is null);
        if (!allowed)
            Assert.Equal("ge_deals belongs to the app on port 5080; set App__Database for a copy", refusal);
    }

    /// <summary>
    /// The guard comes before the dump, the migrations and the repair. The connection string names ge_deals but a port where nothing listens, so that even a
    /// broken guard could never reach the real database: then the error would be one of the connection, and pg_dump would have been started.
    /// </summary>
    [Fact]
    public async Task A_copy_on_ge_deals_does_not_start_and_touches_nothing()
    {
        var unreachable = new NpgsqlConnectionStringBuilder(factory.Database.ConnectionString) { Port = 1, Database = AppHost.RealDatabase, Timeout = 1 }.ConnectionString;
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:Port"] = "5081", ["ConnectionStrings:Default"] = unreachable,
        })));
        var error = Assert.ThrowsAny<Exception>(() => app.Services);
        Assert.Contains("ge_deals belongs to the app on port 5080; set App__Database for a copy", error.ToString());
        Assert.False(Directory.Exists(factory.Backups) && Directory.EnumerateFiles(factory.Backups).Any());
    }
}
