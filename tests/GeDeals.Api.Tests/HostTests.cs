using System.Net;
using System.Net.Http.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Shops;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

public class HostTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>With a real server on a free port. The other tests run without one.</summary>
    [Fact]
    public async Task Settings_cannot_add_another_address()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kestrel:Endpoints:Extra:Url"] = "http://127.0.0.1:0", ["urls"] = "http://127.0.0.1:0;http://127.0.0.1:0",
        });
        builder.WebHost.ConfigureKestrel(kestrel => LocalOnly.Listen(kestrel, 0));
        await using var app = builder.Build();
        await app.StartAsync();
        Assert.StartsWith("http://127.0.0.1:", Assert.Single(app.Urls));
    }

    /// <summary>"data/" in .gitignore once hid src/GeDeals.Core/Data.</summary>
    [Fact]
    public void No_source_file_is_ignored_by_git()
    {
        var git = new System.Diagnostics.ProcessStartInfo("git", "ls-files -o -i --exclude-standard -- src tests extension web/src web/tests web/dev")
        {
            WorkingDirectory = ProjectPaths.Root, RedirectStandardOutput = true,
        };
        using var process = System.Diagnostics.Process.Start(git)!;
        var ignored = process.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        Assert.DoesNotContain(ignored, path => !path.Contains("/bin/") && !path.Contains("/obj/"));
    }

    [Fact]
    public async Task App_under_test_uses_the_test_database()
    {
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/api/health")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(factory.Database.Name, db.Database.GetDbConnection().Database);
        Assert.Equal(23 + ShopSites.All.Count + GeDeals.Core.Abroad.AbroadCatalog.Sources.Count + UsShops.Research.Count(r => r.Shopify), await db.Sources.CountAsync());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Unknown_api_path_is_404_and_not_the_web_page(string method)
    {
        var response = await factory.SendAsync(new HttpMethod(method), "/nothing");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("test page", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("https://evil.example", HttpStatusCode.Forbidden)]
    [InlineData("null", HttpStatusCode.Forbidden)] // a sandboxed frame or a local file
    [InlineData("http://127.0.0.1:3000", HttpStatusCode.Forbidden)] // another program on this PC
    [InlineData("http://127.0.0.1:5080", HttpStatusCode.NotFound)]
    [InlineData("http://localhost:5080", HttpStatusCode.NotFound)]
    public async Task Changes_from_other_websites_are_refused(string origin, HttpStatusCode expected)
    {
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            var request = new HttpRequestMessage(method, "/api/nothing") { Content = JsonContent.Create(new { }) };
            request.Headers.Add("Origin", origin);
            Assert.Equal(expected, (await factory.CreateClient().SendAsync(request)).StatusCode);
        }
    }

    [Fact]
    public async Task A_refused_change_changes_nothing()
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/sources/ssge") { Content = JsonContent.Create(new { enabled = false, minSecondsBetweenRequests = 3 }) };
        request.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.CreateClient().SendAsync(request)).StatusCode);
        await using var db = factory.Db();
        Assert.True((await db.Sources.SingleAsync(s => s.Code == "ssge")).Enabled);
    }

    [Theory]
    [InlineData("evil.example:5080", HttpStatusCode.BadRequest)]
    [InlineData("127.0.0.1.evil.example", HttpStatusCode.BadRequest)]
    [InlineData("127.0.0.1:5080", HttpStatusCode.OK)]
    [InlineData("localhost:5080", HttpStatusCode.OK)]
    public async Task Other_host_names_are_refused(string host, HttpStatusCode expected)
    {
        foreach (var path in new[] { "/api/status", "/" })
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = host;
            Assert.Equal(expected, (await factory.CreateClient().SendAsync(request)).StatusCode);
        }
    }

    [Fact]
    public async Task Answers_allow_no_other_origin_and_no_frame()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/status");
        request.Headers.Add("Origin", "https://evil.example");
        var response = await factory.CreateClient().SendAsync(request);
        Assert.DoesNotContain(response.Headers, h => h.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task The_vite_development_server_is_allowed_in_development_only()
    {
        async Task<HttpStatusCode> SendAsync(WebApplicationFactory<Program> app)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/nothing");
            request.Headers.Add("Origin", "http://127.0.0.1:5173");
            return (await app.CreateClient().SendAsync(request)).StatusCode;
        }
        await using var production = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        await using var development = factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.NotFound), (await SendAsync(production), await SendAsync(development)));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/products")]
    [InlineData("/flips")]
    public async Task Addresses_of_the_web_app_return_its_page(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("test page", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl!.NoCache); // a new build must show at once
    }

    [Fact]
    public async Task Files_of_the_web_app_are_served_and_missing_ones_are_404()
    {
        Assert.Contains("test script", await factory.CreateClient().GetStringAsync("/app.js"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/missing.js")).StatusCode);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{}")]
    [InlineData("""{ "name": null, "match": "all", "conditions": [], "channel": "app", "enabled": true }""")]
    [InlineData("""{ "name": "x", "match": "some", "conditions": [], "channel": "app", "enabled": true }""")]
    public async Task An_unreadable_body_is_a_400_in_every_environment(string body)
    {
        var response = await factory.CreateClient().PostAsync("/api/rules", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
