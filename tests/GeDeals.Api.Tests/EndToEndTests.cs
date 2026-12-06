using System.Net;
using System.Text.Json.Nodes;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Api.Tests.FakeSites;

namespace GeDeals.Api.Tests;

/// <summary>
/// The whole way with the real services: answers in the format of the sites, collecting, price history, market price,
/// rules, and what the screens get. Only the network and the clock are replaced.
/// </summary>
public class EndToEndTests : IAsyncLifetime
{
    private const int BargainId = 800099;
    private readonly ApiFactory _app = new();
    private decimal _bargainUsd = 15000;

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Queue.ReadsSites = true;
        await using var db = _app.Db(); // its answers are in EvidenceTests
        await db.Sources.Where(s => s.Code == SourceCodes.Geostat).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false));
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    /// <summary>20 similar hybrids around 20,000 USD, and one for 15,000.</summary>
    private string CarPage()
    {
        var body = JsonNode.Parse(Fixture("myauto-list.json"))!;
        var template = body["data"]!["items"]![0]!;
        var items = new JsonArray();
        for (var i = 0; i <= 20; i++)
        {
            var item = template.DeepClone();
            (item["car_id"], item["man_id"], item["man_name"], item["model_name"]) = (i == 20 ? BargainId : 800001 + i, 41, "Toyota", "Prius");
            (item["prod_year"], item["fuel_type_id"], item["engine_volume"], item["vin"]) = (2020, 6, 1800, "");
            (item["price"], item["currency_id"], item["location_id"]) = (i == 20 ? _bargainUsd : 19000 + 100 * i, 1, i % 2 == 0 ? 2 : 3);
            (item["pred_min_price"], item["pred_max_price"], item["predicted_price"]) = (0, 0, 0);
            items.Add(item);
        }
        body["data"]!["items"] = items;
        body["data"]!["meta"] = new JsonObject { ["total"] = 21, ["per_page"] = 30, ["current_page"] = 1, ["last_page"] = 1 };
        return body.ToJsonString();
    }

    private HttpResponseMessage Answer(string url) => new Uri(url).Host switch
    {
        "nbg.gov.ge" => Ok(Fixture("nbg.json")),
        "api2.myauto.ge" when url.Contains("/products/") => new HttpResponseMessage(HttpStatusCode.NotFound),
        "api2.myauto.ge" => Ok(CarPage()),
        "api.mymarket.ge" when url.Contains("/products") => Ok(Fixture("mymarket-list.json")),
        "api.mymarket.ge" => new HttpResponseMessage(HttpStatusCode.NotFound), // the list of cities was never seen
        "api.myparts.ge" => Ok(Fixture("myparts-list.json")),
        "home.ss.ge" => Ok(Fixture("ssge-list.html")),
        "www.myhome.ge" => Ok(Fixture("myhome-list.html")),
        "autopapa.ge" => Ok(Fixture("autopapa-list.html")),
        "gancxadebebi.ge" => Ok(Fixture("gancxadebebi-list.html")),
        _ => throw new InvalidOperationException($"Unexpected request to {url}"),
    };

    private async Task RunWorkerAsync()
    {
        for (var i = 0; await _app.Runner.RunNextAsync(default); i++)
            Assert.True(i < 100, "The worker does not come to rest.");
    }

    [Fact]
    public async Task From_the_answers_of_the_sites_to_good_deals_and_history()
    {
        _app.Sites.Answer = Answer;

        // First start: the refused sites are left alone.
        await RunWorkerAsync();
        Assert.Equal(["gancxadebebi.ge", "home.ss.ge", "nbg.gov.ge"], _app.Sites.Requests.Select(u => new Uri(u).Host).Distinct().Order());
        Assert.Equal(0, (await _app.GetAsync<DiscoverDto>("/discover")).GoodDealsTotal);
        Assert.Equal(9, (await _app.GetAsync<StatusDto>("/status")).ListingCount); // 5 homes and 4 goods

        // The user resumes them, and the next round collects everything.
        foreach (var code in new[] { "myauto", "mymarket", "myparts", "myhome", "autopapa" })
            await _app.SendAsync<SourceDto>(HttpMethod.Post, $"/sources/{code}/resume", new { });
        await RunWorkerAsync();
        var runs = await _app.GetAsync<CollectionRunDto[]>("/runs?limit=100");
        Assert.All(runs, r => Assert.True(r.Status == RunStatus.Ok, $"{r.SourceCode} {r.Kind}: {r.Error}"));
        Assert.Equal(["autopapa", "gancxadebebi", "myauto", "myhome", "mymarket", "myparts", "nbg", "ssge"], runs.Select(r => r.SourceCode).Distinct().Order());

        // Good deals: the cheap one among 20 similar cars. All amounts in GEL at the rate of the bank.
        var found = await _app.GetAsync<DiscoverDto>("/discover");
        var best = Assert.Single(found.GoodDeals);
        Assert.Equal("Toyota Prius", Assert.Single(found.Products).Product.Name);
        Assert.Equal((15000m, "USD", 38856.00m), (best.Price, best.Currency, best.PriceGel));
        Assert.Equal((Verdict.Buy, 20), (best.Valuation!.Verdict, best.Valuation.Comparables));
        Assert.Equal(19950m * 2.5904m, best.Valuation.MarketPriceGel); // median of the 20 others
        Assert.Equal((false, null), (best.Valuation.CostsSet, best.Valuation.CostsGel));
        // 38,856 and the 10% that are kept for costs which are not known yet.
        Assert.Equal(best.Id, Assert.Single((await _app.GetAsync<DiscoverDto>("/discover?budgetGel=42742")).GoodDeals).Id);
        Assert.Empty((await _app.GetAsync<DiscoverDto>("/discover?budgetGel=42741")).GoodDeals);
        var view = await _app.SendAsync<ProductViewDto>(HttpMethod.Post, "/products/view",
            new ProductQuery("cars", new Dictionary<string, FilterValue> { ["make"] = new() { In = ["Toyota"] }, ["model"] = new() { In = ["Prius"] } }));
        Assert.Equal((2, 2, DataState.Collecting), (view.WhereToBuy.Count, view.WhereToSell.Count, view.ResaleTime.State)); // Tbilisi and Kutaisi
        Assert.Equal(20 + 1, (await _app.GetAsync<MarketGroupDetailDto>($"/market/groups/{best.GroupId}")).Group.Latest!.Comparables);

        // Deals: the starter rule "12% or more below the normal price" fired once, and the alert says that Telegram is not connected.
        var deal = Assert.Single(await _app.GetAsync<DealDto[]>("/deals"));
        Assert.Equal((best.Id, DealStatus.New), (deal.Listing.Id, deal.Status));
        Assert.Equal(2, deal.Hits.Count); // "Good deals" found it too
        Assert.Equal(24.81m, deal.Hits.Single(h => h.RuleName == "12% or more below the normal price").Reasons[0].Value);
        var alert = Assert.Single(await _app.GetAsync<AlertDto[]>("/alerts"));
        Assert.Equal((AlertKind.Deal, AlertStatus.NotSent, "telegram_not_connected", best.Id), (alert.Kind, alert.Status, alert.StatusDetail, alert.ListingId));
        Assert.Equal(21, (await _app.GetAsync<FocusTargetDto>("/focus-targets/1")).MatchCount);

        // The user saves costs: the profit is calculated again.
        await _app.SendAsync<CostProfileDto>(HttpMethod.Put, "/cost-profiles/cars", new CostProfileInputDto([new() { Name = "Transport", Value = 800 }], 5, 1000));
        await RunWorkerAsync();
        var withCosts = Assert.Single((await _app.GetAsync<DiscoverDto>("/discover")).GoodDeals).Valuation!;
        // A quarter asks less than 19,475 USD, 5% go when talking about it: 47,925.64 GEL, less 38,856 and the transport.
        Assert.Equal((true, 8269.64m), (withCosts.CostsSet, withCosts.NetProfitGel));

        // Two hours later the price falls by 1,000 USD: a new snapshot and a new deal, but no repeat for an unchanged price.
        _app.Clock.Advance(TimeSpan.FromHours(1.1));
        await RunWorkerAsync();
        Assert.Equal(2, (await _app.GetAsync<DealDto[]>("/deals?days=7"))[0].Hits.Count);
        _bargainUsd = 14000;
        _app.Clock.Advance(TimeSpan.FromHours(1.1));
        await RunWorkerAsync();
        var listing = await _app.GetAsync<ListingDetailDto>($"/listings/{best.Id}");
        Assert.Equal([15000m, 14000m], listing.Snapshots.Select(s => s.Price));
        Assert.Equal([SnapshotReason.First, SnapshotReason.Change], listing.Snapshots.Select(s => s.Reason));
        Assert.Contains(listing.BuyPlan.Reasons, r => r is { Signal: RuleSignal.PriceDropCount, Value: 1 });
        Assert.Equal((800m, 20), (Assert.Single(listing.BuyPlan.Costs).AmountGel, listing.Comparables.Count));
        Assert.Equal([14000m * 2.5904m, 14000m * 2.5904m, 15000m * 2.5904m, 15000m * 2.5904m], (await _app.GetAsync<DealDto[]>("/deals?days=7"))[0].Hits.Select(h => h.PriceGel));

        // Nothing personal in any answer. The recorded answers have these values in every personal field.
        foreach (var path in new[] { "/listings?pageSize=100", "/deals?days=7", "/alerts", "/discover", "/runs", "/catalog", $"/listings/{best.Id}" })
        {
            var text = await _app.CreateClient().GetStringAsync("/api" + path);
            foreach (var secret in new[] { "FAKE", "599001122", "599 00 11 22", "987654321", "500 00 00 01", "500000001", "made-up" })
                Assert.DoesNotContain(secret, text);
        }
    }

    private static string Page(string fixture, Action<JsonNode> change)
    {
        var html = Fixture(fixture);
        var from = html.IndexOf('>', html.IndexOf("__NEXT_DATA__", StringComparison.Ordinal)) + 1;
        var data = JsonNode.Parse(html[from..html.IndexOf("</script>", from, StringComparison.Ordinal)])!;
        change(data["props"]!["pageProps"]!);
        return $"""<html><script id="__NEXT_DATA__" type="application/json">{data.ToJsonString()}</script></html>""";
    }

    private static JsonArray Copies(JsonNode template, int firstId, string idField, Action<JsonNode, int> change) => new([.. Enumerable.Range(0, 10).Select(i =>
    {
        var item = template.DeepClone();
        item[idField] = firstId + i;
        change(item, i);
        return item;
    })]);

    [Fact]
    public async Task Flats_of_both_sites_share_one_market()
    {
        var ssge = Page("ssge-list.html", page =>
        {
            page["initialTotalApplicationCount"] = 10;
            page["applicationList"]!["realStateItemModel"] = Copies(page["applicationList"]!["realStateItemModel"]![0]!, 700001, "applicationId", (x, i) =>
            {
                (x["title"], x["totalArea"], x["floorNumber"]) = ("იყიდება 2 ოთახიანი ბინა ვაკეში", 50 + i, $"{i + 1}");
                (x["address"]!["subdistrictId"], x["address"]!["subdistrictTitle"]) = (47, "ვაკე");
                x["price"]!["priceUsd"] = 100_000 + 1000 * i;
            });
        });
        var myhome = Page("myhome-list.html", page =>
        {
            var list = page["dehydratedState"]!["queries"]!.AsArray().Single(q => q!["queryKey"] is JsonArray { Count: > 1 } key && key[1]?.ToString() == "list")!
                ["state"]!["data"]!["data"]!;
            list["data"] = Copies(list["data"]![1]!, 600001, "id", (x, i) =>
            {
                (x["area"], x["floor"], x["room"], x["urban_id"], x["urban_name"]) = (50 + i, i + 1, "2", 38, "ვაკე");
                x["price"]!["2"]!["price_total"] = 120_000 + 1000 * i;
            });
        });
        _app.Sites.Answer = url => url.Contains("home.ss.ge") ? Ok(ssge) : url.Contains("www.myhome.ge") ? Ok(myhome) : Answer(url);
        await _app.SendAsync<SourceDto>(HttpMethod.Post, "/sources/myhome/resume", new { });
        await RunWorkerAsync();

        var groups = await _app.GetAsync<PagedDto<MarketGroupDto>>("/market/groups?category=real_estate");
        Assert.Equal([18, 2], groups.Items.Select(g => g.ListingCount)); // the two on the first floor are another kind
        var group = groups.Items[0];
        Assert.Equal(18, group.Latest!.Comparables);
        var view = await _app.SendAsync<ProductViewDto>(HttpMethod.Post, "/products/view", new ProductQuery("flats", new Dictionary<string, FilterValue>
        {
            ["city"] = new() { In = ["თბილისი"] }, ["district"] = new() { In = ["ვაკე"] },
        }));
        Assert.Equal(["myhome", "ssge"], view.WhereToBuy.Select(c => c.SourceCode).Order());
        Assert.Equal(["myhome", "ssge"], view.WhereToSell.Select(c => c.SourceCode).Order());
    }

    /// <summary>The limits of ss.ge with the real services: 10 requests a day, of which each way of reading has its own part.</summary>
    [Fact]
    public async Task One_day_of_ss_ge()
    {
        var day = new DateOnly(2026, 12, 3);
        var midnight = new DateTimeOffset(2026, 12, 2, 20, 0, 0, TimeSpan.Zero);
        var requests = new List<DateTimeOffset>();
        _app.Sites.Answer = url =>
        {
            if (url.Contains("ss.ge"))
                requests.Add(_app.Clock.GetUtcNow());
            return Answer(url);
        };
        await _app.SendAsync<FocusTargetDto>(HttpMethod.Post, "/follows",
            new FollowInputDto(new("houses", new Dictionary<string, FilterValue>()), "Houses", 15, true), HttpStatusCode.Created);
        _app.Clock.Advance(midnight - _app.Clock.GetUtcNow());

        var asked = false;
        var evening = 0;
        while (_app.Clock.GetUtcNow() < midnight.AddDays(1))
        {
            if (!asked && _app.Clock.GetUtcNow() >= midnight.AddHours(19))
            {
                // A customer still has the whole part for "check now", whatever was watched during the day.
                asked = true;
                var query = new ProductQuery("flats", new Dictionary<string, FilterValue>());
                Assert.Equal(4, (await _app.SendAsync<LiveCheckEstimateDto>(HttpMethod.Post, "/live-checks/estimate", query)).Pages);
            }
            await RunWorkerAsync();
            if (_app.Clock.GetUtcNow() < midnight.AddHours(23))
                evening = requests.Count;
            _app.Clock.Advance(TimeSpan.FromMinutes(5));
        }

        await using var db = _app.Db();
        var runs = await db.CollectionRuns.Where(r => r.SourceCode == SourceCodes.SsGe && r.StartedAt >= midnight && r.StartedAt < midnight.AddDays(1) && r.PagesFetched > 0).ToListAsync();
        var used = await db.SourceUsage.Where(u => u.SourceCode == SourceCodes.SsGe && u.Day == day).ToDictionaryAsync(u => u.Kind, u => u.Pages);
        var focus = runs.Where(r => r.Kind == RunKind.Focus).OrderBy(r => r.StartedAt).ToList();
        Assert.Equal([0, 8, 16], focus.Select(r => (r.StartedAt - midnight).Hours)); // spread over the day
        Assert.Equal(2, focus.Select(r => r.FocusTargetId).Distinct().Count()); // both watched products had a turn
        Assert.Equal((3, 1), (used[RunKind.Focus], used[RunKind.Sweep]));
        Assert.Equal(6, evening); // 3 for watched products, 1 for more prices, 2 for the whole market
        Assert.Equal((10, 10), (requests.Count, used.Values.Sum())); // the 4 that nobody used went to the whole market after 23:00
        Assert.Equal(6, used[RunKind.Rotation]);
        Assert.All(requests.Zip(requests.Skip(1)), p => Assert.True(p.Second - p.First >= TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public async Task A_site_that_refuses_its_list_of_cities_is_shown_like_any_other_refusal()
    {
        _app.Sites.Answer = url => url.EndsWith("/locations") ? new HttpResponseMessage(HttpStatusCode.Forbidden) : Answer(url);
        await _app.SendAsync<SourceDto>(HttpMethod.Post, "/sources/mymarket/resume", new { });
        await RunWorkerAsync();
        Assert.Single(_app.Sites.Requests, u => u.Contains("mymarket"));
        Assert.Equal((SourceCodes.MyMarket, RunStatus.Blocked), Assert.Single((await _app.GetAsync<CollectionRunDto[]>("/runs?source=mymarket")).Select(r => (r.SourceCode, r.Status))));
        Assert.Equal((AlertKind.Health, SourceCodes.MyMarket), Assert.Single((await _app.GetAsync<AlertDto[]>("/alerts")).Select(a => (a.Kind, a.SourceCode))));
    }

    [Fact]
    public async Task A_site_that_refuses_is_stopped_shown_and_not_called_again()
    {
        _app.Sites.Answer = url => url.Contains("ss.ge") ? new HttpResponseMessage(HttpStatusCode.Forbidden) : Answer(url);
        await RunWorkerAsync();
        Assert.Single(_app.Sites.Requests, u => u.Contains("ss.ge"));

        var source = (await _app.GetAsync<SourceDto[]>("/sources")).Single(s => s.Code == SourceCodes.SsGe);
        Assert.Equal((SourceHealth.Blocked, "HTTP 403.", RunStatus.Blocked), (source.Health, source.BlockedReason, source.LastRun!.Status));
        Assert.Equal((AlertKind.Health, SourceCodes.SsGe), Assert.Single((await _app.GetAsync<AlertDto[]>("/alerts")).Select(a => (a.Kind, a.SourceCode))));
        Assert.Contains(SourceCodes.SsGe, (await _app.GetAsync<StatusDto>("/status")).BlockedSources);

        _app.Clock.Advance(TimeSpan.FromDays(1));
        await RunWorkerAsync();
        Assert.Single(_app.Sites.Requests, u => u.Contains("ss.ge"));
        await using var db = _app.Db();
        Assert.Empty(await db.Listings.Where(l => l.SourceCode == SourceCodes.SsGe).ToListAsync());
        Assert.NotEmpty(await db.Listings.ToListAsync()); // the other sites go on
    }
}
