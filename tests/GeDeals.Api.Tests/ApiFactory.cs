using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GeDeals.Api.Worker;
using GeDeals.Collectors;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.TestSupport;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GeDeals.Api.Tests;

/// <summary>
/// The real app on its own test database. The clock and the network to the sites are replaced, the background worker (unless
/// <see cref="WithWorker"/>) and Telegram are off. A request to a site that a test does not expect fails.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>22:00 in Tbilisi.</summary>
    public static readonly DateTimeOffset Start = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

    /// <summary>As strict as the contract: every member must be there, and null only where the contract says so.</summary>
    private static readonly JsonSerializerOptions Strict = new(JsonDefaults.Api) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ge-deals-tests", Guid.NewGuid().ToString("N"));

    /// <summary>A folder of this test, deleted at the end.</summary>
    protected string Folder => _folder;
    /// <summary>The app makes its own KeyStore (server mode makes it in Paths:Data). Without it the tests' secrets file stands in.</summary>
    public bool AppKeyStore { get; set; }

    public bool WithWorker { get; set; }
    /// <summary>Services a test puts in place of the app's, after all others.</summary>
    public Action<IServiceCollection>? MoreServices { get; set; }
    /// <summary>The plan for the shops too. Without it nothing of a shop is ever due.</summary>
    public bool WithShops { get; set; }
    public string PgDump { get; set; } = Backup.PgDump;
    public string Backups => Path.Combine(_folder, "backups");
    /// <summary>The secrets file of the tests (docs/PLAN_0.11.md, section 4.6): never the real one.</summary>
    public string SecretsFile => Path.Combine(_folder, "appsettings.Local.json");
    public const string SecretsBefore = """{"ConnectionStrings":{"Default":"x"},"Telegram":{"BotToken":"t"}}""";
    /// <summary>Every line that the app logged.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> Logs { get; } = new();
    public TestDatabase Database { get; } = new();
    internal JumpClock Clock { get; } = new(Start);
    internal FakeSites Sites { get; } = new();
    /// <summary>Stands for api.telegram.org: recorded answers only. A request that a test does not expect fails, so no real bot is ever called.</summary>
    internal FakeSites TelegramApi { get; } = new();
    /// <summary>The drives of this PC: none but the one of the backups, with room enough, until a test says otherwise.</summary>
    internal FakeDisks Disks { get; } = new();
    internal JobQueue Queue => Services.GetRequiredService<JobQueue>();
    internal JobRunner Runner => Services.GetRequiredService<JobRunner>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "web"));
        File.WriteAllText(Path.Combine(_folder, "web", "index.html"), "<!doctype html><title>test page</title>");
        File.WriteAllText(Path.Combine(_folder, "web", "app.js"), "// test script");
        if (!File.Exists(SecretsFile))
            File.WriteAllText(SecretsFile, SecretsBefore);

        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestDatabase.Guard(Database.ConnectionString),
            ["Telegram:BotToken"] = "",
            ["Telegram:ChatId"] = "",
            ["WebDist"] = Path.Combine(_folder, "web"),
        }));
        builder.ConfigureTestServices(services =>
        {
            if (!WithWorker)
                services.Remove(services.Single(s => s.ImplementationType == typeof(CollectionWorker)));
            if (!WithShops)
                services.RemoveAll<IShopConnector>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton(new RawStore(Path.Combine(_folder, "raw")));
            services.AddSingleton(new Backup(Backups, PgDump, Database.ConnectionString));
            services.AddSingleton<IDisks>(Disks);
            // Never the real folders of receipts.
            services.AddSingleton(new GeDeals.Api.Books.ReceiptStore(Path.Combine(_folder, "receipts"), Path.Combine(Backups, "receipts")));
            services.AddHttpClient(SiteClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Sites);
            services.AddHttpClient(GeDeals.Valuation.TelegramBot.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => TelegramApi);
            if (!AppKeyStore)
                services.AddSingleton(provider => new KeyStore(SecretsFile, AppHost.IsCopy(provider.GetRequiredService<IConfiguration>())));
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(new ListLogger(Logs));
            MoreServices?.Invoke(services);
        });
    }

    public AppDbContext Db() => Database.NewContext();

    public async Task SaveAsync(params object[] entities)
    {
        await using var db = Db();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    public async Task<T> GetAsync<T>(string path)
    {
        var response = await CreateClient().GetAsync("/api" + path);
        return await ReadAsync<T>(response, HttpStatusCode.OK);
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null) =>
        CreateClient().SendAsync(new HttpRequestMessage(method, "/api" + path)
        {
            Content = body is null ? null : JsonContent.Create(body, options: JsonDefaults.Api),
        });

    public async Task<T> SendAsync<T>(HttpMethod method, string path, object body, HttpStatusCode expected = HttpStatusCode.OK) =>
        await ReadAsync<T>(await SendAsync(method, path, body), expected);

    /// <summary>Expects a 400 and returns the fields with a problem.</summary>
    public async Task<string[]> RefusedAsync(HttpMethod method, string path, object body)
    {
        var response = await SendAsync(method, path, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. problem.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name)];
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<T>(text, Strict)!;
    }

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        _ = Services; // starts the app, which creates the configuration
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await Database.DisposeAsync();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }
}

/// <summary>Drives as a test wants them. A drive is a folder of the test.</summary>
internal sealed class FakeDisks : IDisks
{
    public List<GeDeals.Core.Dtos.DriveDto> List { get; } = [];
    public long Free { get; set; } = 1L << 50;
    public IReadOnlyList<GeDeals.Core.Dtos.DriveDto> Drives(string backups) => List;
    public long FreeBytes(string folder) => Free;
    public bool IsReady(string root) => Directory.Exists(root);
}

/// <summary>Stands between the app and the internet.</summary>
internal sealed class FakeSites : HttpMessageHandler
{
    public List<string> Requests { get; } = [];
    public Func<string, HttpResponseMessage> Answer { get; set; } = url => throw new InvalidOperationException($"Unexpected request to {url}");

    public static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    /// <summary>Each request with its headers and body, for a test that must see what was sent besides the address.</summary>
    public List<(string Url, string Headers, string? Body)> Sent { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!.ToString();
        Requests.Add(url);
        Sent.Add((url, request.Headers.ToString(), request.Content is null ? null : await request.Content.ReadAsStringAsync(ct)));
        return Answer(url);
    }
}

/// <summary>Keeps every log line with its values, so a test can see that no key is in one.</summary>
internal sealed class ListLogger(System.Collections.Concurrent.ConcurrentQueue<string> lines) : Microsoft.Extensions.Logging.ILoggerProvider, Microsoft.Extensions.Logging.ILogger
{
    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => this;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        lines.Enqueue(formatter(state, exception) + " " + exception);
    public void Dispose() { }
}
