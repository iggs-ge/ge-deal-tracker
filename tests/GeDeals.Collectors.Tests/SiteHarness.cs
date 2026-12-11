using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GeDeals.Collectors.Tests;

/// <summary>Addresses by host; a host not in it has none.</summary>
internal sealed class FakeDns : IDnsLookup
{
    public Dictionary<string, string[]> Addresses { get; } = [];
    public List<string> Asked { get; } = [];
    /// <summary>Hosts whose lookup fails with this error.</summary>
    public Dictionary<string, System.Net.Sockets.SocketError> Errors { get; } = [];

    public Task<IPAddress[]> AddressesAsync(string host, CancellationToken ct)
    {
        lock (Asked)
            Asked.Add(host);
        if (Errors.TryGetValue(host, out var error))
            throw new System.Net.Sockets.SocketException((int)error);
        return Task.FromResult(Addresses.GetValueOrDefault(host, []).Select(IPAddress.Parse).ToArray());
    }
}

internal sealed record SentRequest(string Url, string? Body, DateTimeOffset At, HttpRequestMessage Message);

/// <summary>The real services on a real test database. Only the network, the clock and the raw folder are replaced.</summary>
internal sealed class SiteHarness : HttpMessageHandler, IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private readonly TestDatabase _database;
    private readonly ServiceProvider _services;

    public JumpClock Clock { get; } = new(Start);
    /// <summary>What the services wrote to the log, with the exception.</summary>
    public List<(Microsoft.Extensions.Logging.LogLevel Level, string Text, Exception? Error)> Logs { get; } = [];
    public List<SentRequest> Sent { get; } = [];
    public string RawFolder { get; } = Path.Combine(Path.GetTempPath(), "ge-deals-tests", Guid.NewGuid().ToString("N"));
    /// <summary>On a file of the test, never the real secrets file.</summary>
    public GeDeals.Core.Config.KeyStore Keys { get; }
    public Func<SentRequest, HttpResponseMessage> Answer { get; set; } = _ => throw new InvalidOperationException("No request expected.");
    /// <summary>Made-up DNS answers: no name is looked up for real.</summary>
    public FakeDns Dns { get; } = new();

    /// <param name="shops">Made-up shops instead of the real ones.</param>
    private SiteHarness(TestDatabase database, IShopConnector[]? shops)
    {
        _database = database;
        var services = new ServiceCollection();
        services.AddLogging(b => Microsoft.Extensions.Logging.LoggingBuilderExtensions.AddProvider(b, new ListLogger(Logs))).AddSingleton<TimeProvider>(Clock).AddScoped(_ => database.NewContext()).AddGeDealsCollectors();
        services.AddSingleton(new RawStore(RawFolder));
        Directory.CreateDirectory(RawFolder);
        services.AddSingleton(Keys = new GeDeals.Core.Config.KeyStore(Path.Combine(RawFolder, "appsettings.Local.json"), false));
        services.AddHttpClient(SiteClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => this);
        services.RemoveAll<IDnsLookup>();
        services.AddSingleton<IDnsLookup>(Dns);
        if (shops is not null)
        {
            services.RemoveAll<IShopConnector>();
            foreach (var shop in shops)
                services.AddSingleton(shop);
        }
        _services = services.BuildServiceProvider();
    }

    /// <summary>An empty database with the seeded configuration and rates USD 2.5, EUR 3.</summary>
    public static async Task<SiteHarness> CreateAsync(TestDatabase database, bool withRates = true, IShopConnector[]? shops = null)
    {
        var harness = new SiteHarness(database, shops);
        await using var db = database.NewContext();
        await db.Database.ExecuteSqlRawAsync("""
            truncate listings, listing_snapshots, collection_runs, sweep_states, catalog_options, exchange_rates,
                focus_targets, rules, sources, settings, cost_profiles, flips, source_usage, source_categories, category_nodes,
                live_checks, live_check_listings, external_facts, deal_checks, shop_products, shops, shop_updates restart identity cascade
            """);
        await DatabaseSeeder.EnsureAsync(db, harness.Clock);
        // As after Resume, and with more pages a day than any test reads. The tests of the limits set their own. NewSourceTests switches
        // the two later sites on.
        await db.Sources.ExecuteUpdateAsync(x => x.SetProperty(s => s.BlockedAt, (DateTimeOffset?)null).SetProperty(s => s.DailyPageLimit, 10_000)
            .SetProperty(s => s.Enabled, s => s.Code != SourceCodes.AutoPapa && s.Code != SourceCodes.Gancxadebebi && s.Reader == null && !SourceCodes.Shops.Contains(s.Code) && s.Market == MarketCodes.Georgia));
        if (withRates)
        {
            db.ExchangeRates.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5m });
            db.ExchangeRates.Add(new ExchangeRate { Currency = "EUR", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 3m });
            await db.SaveChangesAsync();
        }
        return harness;
    }

    public AppDbContext Db() => _database.NewContext();

    public async Task<int> TargetAsync(string category, string[] sources, Dictionary<string, FilterValue>? filters = null)
    {
        await using var db = Db();
        var target = new FocusTarget { Name = "test", Category = category, SourceCodes = sources, Filters = filters ?? [] };
        db.Add(target);
        await db.SaveChangesAsync();
        return target.Id;
    }

    /// <summary>A target of "Watch this": with its place in the common tree.</summary>
    public async Task<int> NodeTargetAsync(string code, Dictionary<string, FilterValue>? filters = null)
    {
        await using var db = Db();
        var target = await Follows.AddAsync(db, new ProductQuery(code, filters ?? []), code, 60, true, Clock.GetUtcNow(), default);
        await db.SaveChangesAsync();
        return target.Id;
    }

    /// <summary>Categories of a site whose list was read, each with its place.</summary>
    public async Task CategoriesAsync(string source, params (string Id, string Code)[] categories)
    {
        await using var db = Db();
        db.AddRange(categories.Select(c => new SourceCategory { SourceCode = source, ExternalId = c.Id, Name = c.Code, CategoryCode = c.Code }));
        await db.SaveChangesAsync();
    }

    public async Task LimitAsync(string source, int pages)
    {
        await using var db = Db();
        await db.Sources.Where(s => s.Code == source).ExecuteUpdateAsync(x => x.SetProperty(s => s.DailyPageLimit, pages));
    }

    /// <summary>Only these marketplaces can be read.</summary>
    public async Task OnlyAsync(params string[] sources)
    {
        await using var db = Db();
        await db.Sources.ExecuteUpdateAsync(x => x.SetProperty(s => s.Enabled, s => sources.Contains(s.Code)));
    }

    public async Task<SourceCategory> CategoryAsync(string source, string id)
    {
        await using var db = Db();
        return await db.SourceCategories.SingleAsync(c => c.SourceCode == source && c.ExternalId == id);
    }

    public async Task<List<CollectionRun>> RunsAsync()
    {
        await using var db = Db();
        return await db.CollectionRuns.OrderBy(r => r.Id).ToListAsync();
    }

    public Task<int> ToyotaAsync() =>
        TargetAsync(Categories.Cars, [SourceCodes.MyAuto], new() { ["make"] = new() { In = ["Toyota"] } });

    public async Task SettingsAsync(AppSettings settings)
    {
        await using var db = Db();
        (await db.Settings.SingleAsync()).Data = settings;
        await db.SaveChangesAsync();
    }

    public Task<CollectionRun> FocusAsync(int target) => RunAsync(s => s.RunFocusTargetAsync(target, false, default));
    public Task<CollectionRun> SweepAsync(int target) => RunAsync(s => s.SweepFocusTargetAsync(target, default));

    /// <summary>The slice of the whole market. A site without a category list also reads a page of everything, which is not returned.</summary>
    public async Task<CollectionRun> RotateAsync()
    {
        var ids = (await CallAsync(s => s.RotateAsync(default))).RunIds;
        return Assert.Single(await RunsAsync(), r => ids.Contains(r.Id) && r.Kind == RunKind.Rotation);
    }
    public Task<CollectionRun> CheckAsync() => RunAsync(s => s.CheckMissingListingsAsync(default));

    /// <summary>Returns the only run.</summary>
    private async Task<CollectionRun> RunAsync(Func<ICollectionService, Task<CollectionResult>> work)
    {
        var id = Assert.Single((await CallAsync(work)).RunIds);
        await using var db = Db();
        return await db.CollectionRuns.SingleAsync(r => r.Id == id);
    }

    public async Task<T> CallAsync<T>(Func<ICollectionService, Task<T>> work)
    {
        await using var scope = _services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<ICollectionService>());
    }

    public Task RefreshRatesAsync() => UseAsync<IRateService, bool>(async s => { await s.RefreshAsync(default); return true; });

    public async Task<T> UseAsync<TService, T>(Func<TService, Task<T>> work) where TService : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        var sent = new SentRequest(request.RequestUri!.ToString(), body, Clock.GetUtcNow(), request);
        lock (Sent)
        {
            Sent.Add(sent);
            return Answer(sent);
        }
    }

    public static HttpResponseMessage Ok(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    /// <summary>One page of made-up Toyotas in the format of the recorded answer.</summary>
    public static string CarPage(int page, int lastPage, int total, params Car[] cars)
    {
        var body = JsonNode.Parse(Fixture("myauto-list.json"))!;
        var template = body["data"]!["items"]![0]!;
        var items = new JsonArray();
        foreach (var car in cars)
        {
            var item = template.DeepClone();
            item["car_id"] = car.Id;
            item["price"] = car.Price;
            item["order_date"] = car.Bumped;
            item["prom_color"] = car.Promoted ? 1 : 0;
            item["views"] = car.Views;
            item["man_id"] = 41;
            item["man_name"] = car.Make;
            item["model_name"] = "Prius";
            item["vin"] = "";
            items.Add(item);
        }
        body["data"]!["items"] = items;
        body["data"]!["meta"] = new JsonObject { ["total"] = total, ["per_page"] = 30, ["current_page"] = page, ["last_page"] = lastPage };
        return body.ToJsonString();
    }

    /// <summary>A mymarket.ge page in the format of the recorded answer, with made-up goods.</summary>
    public static string GoodsPage(int lastPage, params Goods[] goods)
    {
        var body = JsonNode.Parse(Fixture("mymarket-list.json"))!;
        var template = body["data"]!["Prs"]![0]!;
        body["data"]!["Prs"] = new JsonArray([.. goods.Select(g =>
        {
            var item = template.DeepClone();
            (item["product_id"], item["title"], item["price"], item["currency_id"], item["vip"], item["color"]) = (g.Id, g.Title, g.Price, 3, 0, 0);
            (item["brand_id"], item["brand_title"], item["model_id"], item["model_title"]) = (null, null, null, null);
            item["category_tree"] = new JsonArray([.. g.Path.Select(p => (JsonNode)new JsonObject { ["cat_id"] = int.Parse(p.Id), ["title"] = p.Name })]);
            return item;
        })]);
        (body["data"]!["pagination"]!["totalPages"], body["data"]!["totalCount"]) = (lastPage, lastPage * 28);
        return body.ToJsonString();
    }

    /// <summary>The site category in the body of a mymarket.ge request. Null: all of mymarket.</summary>
    public static int? CatId(SentRequest request) => (int?)JsonNode.Parse(request.Body!)!["CatID"];

    /// <summary>A myhome.ge page (24 flats when full, never a total) with these made-up ids.</summary>
    public static string MyHomePage(IEnumerable<int> ids) => NextData("myhome-list.html", page =>
    {
        var list = page["dehydratedState"]!["queries"]!.AsArray().Single(q => q!["queryKey"] is JsonArray { Count: > 1 } key && key[1]?.ToString() == "list")!
            ["state"]!["data"]!["data"]!;
        list["data"] = Copies(list["data"]![1]!, "id", ids); // a flat for sale
    });

    /// <summary>An ss.ge page (16 flats when full) with these made-up ids. Null total: the site does not say. Null ids: no list at all.</summary>
    public static string SsGePage(int? total, IEnumerable<int>? ids, bool rateLimited = false) => NextData("ssge-list.html", page =>
    {
        var template = page["applicationList"]!["realStateItemModel"]![0]!;
        page["initialTotalApplicationCount"] = total;
        page["rateLimited"] = rateLimited;
        page["applicationList"] = ids is null ? null : new JsonObject { ["realStateItemModel"] = Copies(template, "applicationId", ids) };
    });

    private static JsonArray Copies(JsonNode template, string idField, IEnumerable<int> ids) => new([.. ids.Select(id =>
    {
        var item = template.DeepClone();
        item[idField] = id;
        return item;
    })]);

    private static string NextData(string fixture, Action<JsonNode> change)
    {
        var data = Json.ParseNextData(Fixture(fixture));
        change(data["props"]!["pageProps"]!);
        return $"""<html><script id="__NEXT_DATA__" type="application/json">{data.ToJsonString()}</script></html>""";
    }

    public static int PageOf(SentRequest request, string key = "Page=") => int.Parse(request.Url.Split(key)[1]);

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        if (Directory.Exists(RawFolder))
            Directory.Delete(RawFolder, true);
    }
}

internal sealed record Car(int Id, decimal Price = 10000, string Bumped = "2026-12-01 10:00:00", bool Promoted = false, int Views = 5, string Make = "Toyota");

internal sealed record Goods(int Id, string Title, params (string Id, string Name)[] Path)
{
    public decimal Price { get; init; } = 100;
}

/// <summary>Keeps every line of the log in a list.</summary>
internal sealed class ListLogger(List<(Microsoft.Extensions.Logging.LogLevel, string, Exception?)> lines) : Microsoft.Extensions.Logging.ILoggerProvider, Microsoft.Extensions.Logging.ILogger
{
    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => this;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (lines)
            lines.Add((logLevel, formatter(state, exception), exception));
    }
    public void Dispose() { }
}
