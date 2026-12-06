using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Api.Endpoints;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>"Save this page" (docs/TECHNICAL.md, section 4.15): who may send, what is refused, and what the app shows afterwards. A request to a site fails.</summary>
public class PageImportTests : IAsyncLifetime
{
    private const string Extension = $"chrome-extension://{LocalOnly.ExtensionId}", Path = "/api/page-imports";
    private readonly ApiFactory _app = new();

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        await _app.SaveAsync(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5m }, new ExchangeRate { Currency = "EUR", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 3m });
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static HttpRequestMessage Request(HttpMethod method, string path, string body, string? origin = Extension)
    {
        var request = new HttpRequestMessage(method, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (origin is not null)
            request.Headers.Add("Origin", origin);
        return request;
    }

    private async Task<(HttpStatusCode Status, string Text)> SendAsync(string body, string? origin = Extension)
    {
        var response = await _app.CreateClient().SendAsync(Request(HttpMethod.Post, Path, body, origin));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<PageImportDto> SaveAsync(PageImportInputDto input)
    {
        var (status, text) = await SendAsync(JsonSerializer.Serialize(input, JsonDefaults.Api));
        Assert.True(status == HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<PageImportDto>(text, JsonDefaults.Api)!;
    }

    private async Task<int> StoredAsync()
    {
        await using var db = _app.Db();
        return await db.Listings.CountAsync() + await db.CollectionRuns.CountAsync();
    }

    // ---- who may send ----

    [Theory]
    [InlineData(null)] // also a program on this PC, so nobody uses it by accident
    [InlineData("null")]
    [InlineData("http://127.0.0.1:5080")] // the app itself
    [InlineData("http://localhost:5080")]
    [InlineData("https://home.ss.ge")]
    [InlineData("https://evil.example")]
    [InlineData("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("https://" + LocalOnly.ExtensionId)]
    [InlineData(Extension + ".evil.example")]
    public async Task Only_the_extension_may_send_pages(string? origin)
    {
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete, HttpMethod.Options })
            Assert.Equal(HttpStatusCode.Forbidden, (await _app.CreateClient().SendAsync(Request(method, Path, PageImportBodies.Text("ssge"), origin))).StatusCode);
        Assert.Equal(0, await StoredAsync());
    }

    [Fact]
    public async Task The_extension_may_change_nothing_else()
    {
        foreach (var path in new[] { "/api/sources/ssge/resume", "/api/flips", "/api/settings", "/api/page-importsx", "/api/nothing" })
            foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
                Assert.Equal(HttpStatusCode.Forbidden, (await _app.CreateClient().SendAsync(Request(method, path, "{}"))).StatusCode);
        var answer = await _app.CreateClient().SendAsync(Request(HttpMethod.Post, Path, PageImportBodies.Text("ssge")));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.DoesNotContain(answer.Headers, h => h.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));
    }

    // ---- what is refused ----

    [Fact]
    public async Task Wrong_bodies_store_nothing()
    {
        const string page = "https://home.ss.ge/ka", shown = """[{"amount":1000,"currency":"USD","per":null}]""";
        string Body(string items, string url = page) => $$"""{"url":"{{url}}","store":true,"pricePage":false,"items":[{{items}}]}""";
        string Item(string id = "1", string amounts = shown, string data = "null", string facts = "null") => $$"""{"id":"{{id}}","shown":{{amounts}},"data":{{data}},"facts":{{facts}}}""";
        string Facts(string title = "\"x\"", string year = "2016", string mileage = "1", string engine = "1.8", string fuel = "null") =>
            $$"""{"title":{{title}},"year":{{year}},"mileage":{{mileage}},"engine":{{engine}},"fuel":{{fuel}},"gearbox":null,"customsCleared":null,"rightHandDrive":null}""";
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(Body(Item(facts: Facts())))).Status); // the others differ from this one in one thing

        var wrong = new Dictionary<string, string>
        {
            ["no json"] = "{", ["empty"] = "{}", ["null"] = "null", ["list"] = "[]", ["no items"] = Body(""), ["null item"] = Body("null"),
            ["201 items"] = Body(string.Join(',', Enumerable.Range(1, 201).Select(i => Item($"{i}")))),
            ["other site"] = Body(Item(), "https://evil.example/ss.ge"), ["http"] = Body(Item(), "http://home.ss.ge/ka"), ["site that the app reads"] = Body(Item(), "https://gancxadebebi.ge/ka"),
            ["long address"] = Body(Item(), page + "?" + new string('x', 4000)),
            ["id with letters"] = Body(Item("1a")), ["empty id"] = Body(Item("")), ["long id"] = Body(Item(new string('1', 21))), ["other digits"] = Body(Item("١")), ["path as id"] = Body(Item("../1")),
            ["11 amounts"] = Body(Item(amounts: "[" + string.Join(',', Enumerable.Repeat("""{"amount":1,"currency":"USD","per":null}""", 11)) + "]")),
            ["null amount"] = Body(Item(amounts: "[null]")), ["negative"] = Body(Item(amounts: """[{"amount":-1,"currency":"USD","per":null}]""")),
            ["huge"] = Body(Item(amounts: """[{"amount":1e13,"currency":"USD","per":null}]""")), ["too huge"] = Body(Item(amounts: """[{"amount":1e99,"currency":"USD","per":null}]""")),
            ["other currency"] = Body(Item(amounts: """[{"amount":1,"currency":"RUB","per":null}]""")), ["other unit"] = Body(Item(amounts: """[{"amount":1,"currency":"USD","per":"week"}]""")),
            ["data is a list"] = Body(Item(data: "[]")), ["long text"] = Body(Item(data: $$"""{"title":"{{new string('x', 301)}}"}""")), ["long name"] = Body(Item(data: $$"""{"{{new string('x', 301)}}":1}""")),
            ["zero character"] = Body(Item(data: """{"title":"\u0000"}""")), ["half a character"] = Body(Item(data: """{"title":"\ud800"}""")), ["name twice"] = Body(Item(data: """{"a":{"b":1,"b":2}}""")),
            ["14 levels"] = Body(Item(data: string.Concat(Enumerable.Repeat("""{"a":""", 14)) + "1" + new string('}', 14))), ["1000 levels"] = Body(Item(data: string.Concat(Enumerable.Repeat("""{"a":""", 1000)) + "1" + new string('}', 1000))),
            ["many values"] = Body(Item(data: $$"""{"a":[{{string.Join(',', Enumerable.Repeat("1", 2001))}}]}""")),
            ["long title"] = Body(Item(facts: Facts(title: $"\"{new string('x', 301)}\""))), ["old"] = Body(Item(facts: Facts(year: "1949"))), ["future"] = Body(Item(facts: Facts(year: "2028"))),
            ["mileage"] = Body(Item(facts: Facts(mileage: "2000001"))), ["engine"] = Body(Item(facts: Facts(engine: "10.1"))), ["fuel"] = Body(Item(facts: Facts(fuel: "\"steam\""))),
        };
        var before = await StoredAsync();
        foreach (var (name, body) in wrong)
        {
            var (status, text) = await SendAsync(body);
            Assert.True(status == HttpStatusCode.BadRequest, $"{name}: {(int)status} {text}");
            Assert.DoesNotContain("xxxxxxxxxx", text); // nothing of the body comes back
        }
        Assert.Equal(before, await StoredAsync());
    }

    /// <summary>With a real server on a free port: the one of the other tests knows no such limit.</summary>
    [Fact]
    public async Task A_body_that_is_too_large_is_refused()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => LocalOnly.Listen(kestrel, port: 0));
        builder.Services.AddSingleton(TimeProvider.System).AddSingleton<JobQueue>().AddScoped(_ => _app.Services.CreateScope().ServiceProvider.GetRequiredService<IPageImportService>())
            .AddScoped(_ => _app.Services.CreateScope().ServiceProvider.GetRequiredService<IShopPageImportService>()).AddScoped(_ => _app.Services.CreateScope().ServiceProvider.GetRequiredService<IShopPriceService>())
            .AddScoped(_ => _app.Db()).AddScoped(_ => _app.Services.CreateScope().ServiceProvider.GetRequiredService<IShopTargetService>());
        builder.Services.ConfigureHttpJsonOptions(o => JsonDefaults.Apply(o.SerializerOptions));
        await using var server = builder.Build();
        server.UseLocalOnly();
        server.MapGroup("/api").MapPageImports();
        await server.StartAsync();
        using var client = new HttpClient();
        async Task<HttpStatusCode> PadAsync(string page, int bytes)
        {
            var body = PageImportBodies.Text(page);
            return (await client.SendAsync(Request(HttpMethod.Post, server.Urls.Single() + Path + (page == "autopapa" ? "" : "/shop"), body + new string(' ', bytes - Encoding.UTF8.GetByteCount(body))))).StatusCode;
        }
        foreach (var page in new[] { "autopapa", "shop-icr" })
        {
            Assert.Equal(HttpStatusCode.OK, await PadAsync(page, PageImportEndpoints.MaxBytes));
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await PadAsync(page, PageImportEndpoints.MaxBytes + 1));
        }
    }

    [Fact]
    public async Task What_the_window_must_explain_has_a_code()
    {
        async Task<(HttpStatusCode, string?)> CodeAsync(PageImportInputDto input)
        {
            var (status, text) = await SendAsync(JsonSerializer.Serialize(input, JsonDefaults.Api));
            return (status, (string?)JsonNode.Parse(text)!["code"]);
        }
        Assert.Equal((HttpStatusCode.BadRequest, "pricePage"), await CodeAsync(PageImportBodies.Read("ssge", pricePage: null)));
        await using (var db = _app.Db())
            await db.ExchangeRates.ExecuteDeleteAsync();
        Assert.Equal((HttpStatusCode.Conflict, "noRate"), await CodeAsync(PageImportBodies.Read("ssge")));
        Assert.Equal(0, await StoredAsync());
    }

    // ---- what the app shows afterwards ----

    /// <summary>Twenty ordinary flats and a cheap one, made up from the one of the fixture.</summary>
    private static PageImportInputDto Flats()
    {
        var input = PageImportBodies.Read("ssge");
        var prices = new[] { 95, 101, 97, 99, 103, 96, 100, 98, 102, 95, 101, 97, 99, 103, 96, 100, 98, 102, 99, 100, 70 };
        return input with
        {
            Items = [.. prices.Select((price, i) =>
            {
                var data = input.Items[0].Data!.DeepClone().AsObject();
                (data["applicationId"], data["detailUrl"], data["price"]!["priceUsd"]) = (800001 + i, $"bina-{800001 + i}", price * 1000);
                (data["totalArea"], data["floorNumber"], data["totalAmountOfFloor"]) = (90 + 0.5 * i, $"{2 + i % 7}", 10); // otherwise they are one flat that is listed often
                return new PageImportItemDto($"{800001 + i}", [new(price * 1000, "USD", null)], data, null);
            })],
        };
    }

    private async Task WorkAsync()
    {
        while (_app.Queue.WaitingCount > 0)
            Assert.True(await _app.Runner.RunNextAsync(default));
    }

    /// <summary>Ordinary flats, then expensive ones from a filter that nobody saw, with a wrong "no". Then the numbers are as before.</summary>
    [Fact]
    public async Task A_wrong_no_is_taken_back_and_the_numbers_are_as_before()
    {
        const string TakeBack = Path + "/take-back";
        async Task<SortedDictionary<long, string>> AdviceAsync()
        {
            await WorkAsync();
            await using var db = _app.Db();
            return new((await db.Listings.Include(l => l.Valuation).Where(l => l.ExternalId.StartsWith("8")).ToListAsync())
                .ToDictionary(l => l.Id, l => $"{l.Valuation!.Verdict} {l.Valuation.Comparables} {l.Valuation.MarketPriceGel} {l.Valuation.MaxBuyGel}"));
        }
        await SaveAsync(Flats());
        var before = await AdviceAsync();
        _app.Clock.Advance(TimeSpan.FromHours(1));
        var expensive = Flats();
        expensive = expensive with
        {
            Items = [.. expensive.Items.Select((item, i) =>
            {
                var (id, price) = (900001 + i, 120000 + 1000 * (i * 7 % 10));
                (item.Data!["applicationId"], item.Data["detailUrl"], item.Data["price"]!["priceUsd"]) = (id, $"bina-{id}", price);
                return item with { Id = $"{id}", Shown = [new(price, "USD", null)] };
            })],
        };
        var wrong = await SaveAsync(expensive);
        Assert.False(wrong.PricePageDetected);
        Assert.NotEqual(before, await AdviceAsync());

        var body = JsonSerializer.Serialize(new PageImportTakeBackDto(expensive.Url, [.. wrong.Listings.Select(l => new PageImportTakeBackItemDto(l.ExternalId, l.Counts.SavedAt!.Value))]), JsonDefaults.Api);
        Assert.Equal(HttpStatusCode.Forbidden, (await _app.CreateClient().SendAsync(Request(HttpMethod.Post, TakeBack, body, "https://home.ss.ge"))).StatusCode);
        foreach (var bad in new[] { body.Replace("https://home.ss.ge", "https://evil.example"), body.Replace("\"900001\"", "\"9a\""), $$"""{"url":"{{expensive.Url}}","items":[]}""", $$"""{"url":"{{expensive.Url}}","items":[null]}""" })
            Assert.Equal(HttpStatusCode.BadRequest, (await _app.CreateClient().SendAsync(Request(HttpMethod.Post, TakeBack, bad))).StatusCode);
        Assert.Equal(0, _app.Queue.WaitingCount);

        var answer = await _app.CreateClient().SendAsync(Request(HttpMethod.Post, TakeBack, body));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.All(JsonSerializer.Deserialize<PageImportCountDto[]>(await answer.Content.ReadAsStringAsync(), JsonDefaults.Api)!, c => Assert.Equal((false, null), (c.Counts, c.SavedAt)));
        Assert.Equal(before, await AdviceAsync());
        Assert.Equal(42, await StoredAsync() - 2); // all listings are still there
    }

    [Fact]
    public async Task A_saved_page_gives_advice_and_changes_nothing_about_the_site()
    {
        var stopped = ApiFactory.Start.AddDays(-1);
        await using (var db = _app.Db())
            await db.Sources.ExecuteUpdateAsync(x => x.SetProperty(s => s.BlockedAt, stopped).SetProperty(s => s.BlockedKind, StopKind.Refused).SetProperty(s => s.BlockedReason, "x"));
        async Task<SourceDto> SsGeAsync() => (await _app.GetAsync<SourceDto[]>("/sources")).Single(s => s.Code == SourceCodes.SsGe);
        var before = await SsGeAsync();

        var look = await SaveAsync(Flats() with { Store = false, PricePage = null });
        Assert.Equal((false, 21, null), (look.Stored, look.Listings.Count, look.PricePage));
        Assert.Equal(0, _app.Queue.WaitingCount);
        Assert.Equal(0, await StoredAsync());

        var saved = await SaveAsync(Flats());
        Assert.Equal((true, 21, false), (saved.Stored, saved.Listings.Count, saved.PricePage));
        Assert.Equal(1, _app.Queue.WaitingCount);
        Assert.False(_app.Queue.ReadsSites); // it also works in an app that reads no sites
        await WorkAsync();

        var listings = (await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?pageSize=50")).Items;
        Assert.All(listings, l => Assert.Equal(ApiFactory.Start, l.SavedAt));
        var cheap = listings.Single(l => l.Price == 70000);
        Assert.Equal((Verdict.CheckFirst, 20), (cheap.Valuation!.Verdict, cheap.Valuation.Comparables)); // a flat: nobody can see its condition here
        Assert.Contains(listings, l => l.Valuation!.Verdict == Verdict.Skip);

        static string Text(SourceDto source) => JsonSerializer.Serialize(source, JsonDefaults.Api);
        Assert.Equal(Text(before with { SavedAt = ApiFactory.Start, ListingCount = 21 }), Text(await SsGeAsync())); // stopped as before, no page used, no reading
        Assert.Empty(_app.Sites.Requests);

        // The app sees one of them later by itself: then it was not the user who saw it last.
        await using (var db = _app.Db())
            await db.Listings.Where(l => l.Id == cheap.Id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastSeen, ApiFactory.Start.AddDays(1)));
        Assert.Null((await _app.GetAsync<ListingDetailDto>($"/listings/{cheap.Id}")).Listing.SavedAt);
    }
}
