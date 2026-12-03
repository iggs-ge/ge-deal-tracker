using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Api.Tests.FakeSites;

namespace GeDeals.Api.Tests;

/// <summary>
/// What a customer does, through the API with the real services. myauto, mymarket, myparts and myhome are stopped, as in the real app. The
/// customer has resumed autopapa.ge and here it answers: cars come from there, homes from ss.ge and goods from gancxadebebi.ge. Only the
/// network and the clock are replaced.
/// </summary>
public class CustomerPathTests : IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post;
    private static readonly Dictionary<string, FilterValue> NoFilters = [];
    private readonly ApiFactory _app = new();

    public async Task InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Queue.ReadsSites = true;
        _app.Sites.Answer = url => new Uri(url).Host switch
        {
            "nbg.gov.ge" => Ok(Fixture("nbg.json")),
            "autopapa.ge" => Ok(Cars()),
            "home.ss.ge" => Ok(Fixture("ssge-list.html")),
            "gancxadebebi.ge" => Ok(Fixture("gancxadebebi-list.html")),
            _ => throw new InvalidOperationException($"Unexpected request to {url}"),
        };
        await _app.SendAsync<SourceDto>(Post, "/sources/autopapa/resume", new { });
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private async Task RunWorkerAsync()
    {
        for (var i = 0; await _app.Runner.RunNextAsync(default); i++)
            Assert.True(i < 100, "The worker does not come to rest.");
    }

    /// <summary>A page of autopapa.ge with 20 cars of one kind around 15,000 USD, and the last one for 11,000.</summary>
    private static string Cars()
    {
        var html = Fixture("autopapa-list.html");
        const string start = """<script type="application/ld+json">""";
        var from = html.IndexOf(start, StringComparison.Ordinal) + start.Length;
        var to = html.IndexOf("</script>", from, StringComparison.Ordinal);
        var data = JsonNode.Parse(html[from..to])!;
        var template = data["mainEntity"]!["itemListElement"]![0]!;
        var (cardStart, cardEnd) = (html.IndexOf("<article", StringComparison.Ordinal), html.IndexOf("</article>", StringComparison.Ordinal) + "</article>".Length);
        var (items, cards) = (new JsonArray(), "");
        for (var i = 0; i <= 20; i++)
        {
            var copy = template.DeepClone();
            var car = copy["item"]!;
            (car["name"], car["model"], car["vehicleModelDate"], car["fuelType"]) = ("Toyota Prius 2016", "Prius", "2016", "ჰიბრიდი");
            (car["url"], car["vehicleEngine"]!["engineDisplacement"]!["value"]) = ($"https://autopapa.ge/ge/toyota/prius/{700001 + i}", 1.8);
            car["offers"]!["price"] = i == 20 ? 11000 : 14500 + 50 * i;
            items.Add(copy);
            cards += html[cardStart..cardEnd].Replace("900001", $"{700001 + i}").Replace("Განუბაჟებელი", "Განბაჟებული");
        }
        data["mainEntity"]!["itemListElement"] = items;
        return $"<html><head>{start}{data.ToJsonString()}</script></head><body><h1>ნაპოვნია 21 მანქანა</h1>{cards}</body></html>";
    }

    private Task<ProductViewDto> ViewAsync(ProductQuery query) => _app.SendAsync<ProductViewDto>(Post, "/products/view", query);

    private static string Text(object value) => JsonSerializer.Serialize(value);

    [Fact]
    public async Task Choose_a_product_see_its_deals_and_watch_it()
    {
        await RunWorkerAsync();
        // The first page.
        var found = await _app.GetAsync<DiscoverDto>("/discover");
        Assert.True(found.CanReadAnySite);
        var best = Assert.Single(found.GoodDeals);

        // The customer writes its name and opens the first choice.
        var search = await _app.GetAsync<SearchDto>("/search?q=prius+2016");
        var query = search.Choices[0];
        Assert.Equal("cars", query.CategoryCode);
        Assert.Equal(["Toyota"], query.Filters["make"].In!);
        var view = await ViewAsync(query);
        Assert.Equal((21, 21, null, null), (view.ListingCount, view.JudgedCount, view.EmptyReason, view.NotEnoughReason));
        Assert.Equal(best.Id, Assert.Single(view.GoodDeals).Id);
        Assert.Equal([(SourceCodes.MyAuto, SourceHealth.Blocked), (SourceCodes.AutoPapa, SourceHealth.Ok)], view.Sites.Select(s => (s.SourceCode, s.Health)));
        Assert.Equal((PriceBasis.Collected, 21), (view.NormalPrice!.Basis, view.NormalPrice.Comparables));
        Assert.True(best.PriceGel <= view.MostToPayGel && view.MostToPayGel < view.NormalPrice.TypicalGel);
        Assert.NotEmpty(view.WhereToBuy);
        Assert.NotEmpty(view.WhereToSell);

        // The deal: why it is good, what to pay, where to sell, and what to check before buying.
        var deal = await _app.GetAsync<ListingDetailDto>($"/listings/{best.Id}");
        Assert.Equal(Verdict.Buy, deal.BuyPlan.Verdict);
        Assert.NotNull(deal.BuyPlan.SuggestedListPriceGel);
        Assert.All(deal.BuyPlan.WhereToSell, c => Assert.NotNull(c.ExpectedNetGel));
        Assert.NotEmpty(deal.BuyPlan.Reasons);
        Assert.NotEmpty(deal.Checklist);

        // Watch this: the product page knows it at once, and a better price later is a new find.
        var target = await _app.SendAsync<FocusTargetDto>(Post, "/follows", new FollowInputDto(query, "Prius 2016", 60, true), HttpStatusCode.Created);
        Assert.Equal((21, true), (target.MatchCount, target.Active));
        Assert.NotNull(target.NextFocusRunAt);
        Assert.Equal(target.Id, (await ViewAsync(query)).FocusTargetId);
        Assert.Contains((await _app.GetAsync<DealDto[]>("/deals")).SelectMany(d => d.Hits), h => h.FocusTargetId == target.Id);
        var before = _app.Sites.Requests.Count(u => u.Contains("autopapa.ge"));
        _app.Clock.Advance(TimeSpan.FromHours(1.1));
        await RunWorkerAsync();
        Assert.True(_app.Sites.Requests.Count(u => u.Contains("autopapa.ge")) > before);
    }

    /// <summary>Nothing is collected here, only the check asks a site: it finds the deal, and nothing of it is stored.</summary>
    [Fact]
    public async Task Check_now_finds_the_best_deal_without_storing_anything()
    {
        await using (var db = _app.Db())
        {
            await db.FocusTargets.ExecuteUpdateAsync(s => s.SetProperty(t => t.Active, false));
            (await db.Settings.SingleAsync()).Data = new() { RotationEnabled = false };
            await db.SaveChangesAsync();
        }
        await RunWorkerAsync();
        Assert.DoesNotContain(_app.Sites.Requests, u => u.Contains("autopapa.ge"));

        // The price limit is for the offers, and not for what is normal.
        var query = new ProductQuery("cars", new Dictionary<string, FilterValue>
        {
            ["make"] = new() { In = ["Toyota"] }, ["model"] = new() { In = ["Prius"] }, ["price"] = new() { Max = 12000, Currency = "USD" },
        });
        Assert.True((await _app.SendAsync<LiveCheckEstimateDto>(Post, "/live-checks/estimate", query)).Pages > 0);
        var check = await _app.SendAsync<LiveCheckDto>(Post, "/live-checks", new LiveCheckInputDto(query, "Prius", KeepMode.Once, null, false), HttpStatusCode.Created);
        await RunWorkerAsync();
        var result = await _app.GetAsync<LiveCheckResultDto>($"/live-checks/{check.Id}");
        Assert.Equal((LiveCheckStatus.Done, 1, 21), (result.Check.Status, result.MatchCount, result.Comparables));
        var best = Assert.Single(result.GoodDeals);
        Assert.Equal((11000m, "USD", Verdict.Buy), (best.Price!.Value, best.Currency, best.Valuation!.Verdict));
        Assert.Equal((20, best.PriceGel), (best.Valuation.Comparables, best.Valuation.MaxBuyGel)); // compared with the others, and never more than is asked
        Assert.True(best.PriceGel < result.MostToPayGel && result.MostToPayGel < result.NormalPrice!.TypicalGel);
        Assert.Empty(result.CheckFirst);
        Assert.Equal(0, (await _app.GetAsync<StatusDto>("/status")).ListingCount);
    }

    [Fact]
    public async Task A_product_without_data_says_the_true_reason_and_what_can_be_done()
    {
        await RunWorkerAsync();
        // No permitted site shows this now: the choice is there before any listing is.
        var search = await _app.GetAsync<SearchDto>("/search?q=" + Uri.EscapeDataString("headlight Toyota"));
        Assert.NotEmpty(search.Choices);
        var parts = await ViewAsync(new("car-parts", NoFilters));
        Assert.Equal((0, EmptyReason.SiteStopped, null, null), (parts.ListingCount, parts.EmptyReason, parts.NormalPrice, parts.MostToPayGel));
        Assert.Equal([(SourceCodes.MyParts, SourceHealth.Blocked)], parts.Sites.Select(s => (s.SourceCode, s.Health)));
        Assert.Equal("stopped", Assert.Single((await _app.SendAsync<LiveCheckEstimateDto>(Post, "/live-checks/estimate", parts.Query)).Sites).Reason);

        // A site can be read, but it has no Audi now. Nothing is made up, and a check now is possible.
        var audi = await ViewAsync(new("cars", new Dictionary<string, FilterValue> { ["make"] = new() { In = ["AUDI"] } }));
        Assert.Equal((0, EmptyReason.NothingFound, null), (audi.ListingCount, audi.EmptyReason, audi.NormalPrice));
        Assert.Empty(audi.WhereToSell);
        Assert.True((await _app.SendAsync<LiveCheckEstimateDto>(Post, "/live-checks/estimate", audi.Query)).Pages > 0);

        // Two phones are there: too few to say what is normal. The slow reading found them in the first part of the site it looked at.
        var phone = Assert.Single((await _app.GetAsync<PagedDto<ListingSummaryDto>>("/listings?q=iphone+max")).Items);
        var iphone = await ViewAsync(new(phone.CategoryCode!, new Dictionary<string, FilterValue> { ["title"] = new() { Contains = "iphone" } }));
        Assert.Equal(2, iphone.ListingCount);
        Assert.Equal((null, null), (iphone.NormalPrice, iphone.MostToPayGel));
        Assert.NotNull(iphone.NotEnoughReason);
        Assert.Empty(iphone.GoodDeals);
    }

    [Fact]
    public async Task Check_a_deal_that_was_found_somewhere_else()
    {
        await RunWorkerAsync();
        static DealCheckInputDto Car(decimal price, bool? rightHand = null) => new("cars", "Toyota Prius 2016", new()
        {
            Make = "Toyota", Model = "Prius", Year = 2016, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", CustomsCleared = true, Mileage = 12800, RightHandDrive = rightHand,
        }, "თბილისი", null, price, "USD", null, null, null);

        var cheap = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Car(11500), HttpStatusCode.Created);
        Assert.Equal((Verdict.Buy, PriceBasis.Collected), (cheap.Plan.Verdict, cheap.NormalPrice!.Basis));
        Assert.NotEmpty(cheap.Comparables);
        Assert.NotNull(cheap.Plan.SuggestedListPriceGel);

        // The seller wants more: the same check is changed. Nothing says what it would bring.
        var dear = await _app.SendAsync<DealCheckDto>(HttpMethod.Put, $"/deal-checks/{cheap.Id}", Car(16000));
        Assert.Equal((Verdict.Skip, null), (dear.Plan.Verdict, dear.Plan.SuggestedListPriceGel));
        Assert.All(dear.Plan.WhereToSell, c => Assert.Null(c.ExpectedNetGel));

        // The same car with the wheel on the right is no cheap one of these.
        var right = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", Car(11500, rightHand: true), HttpStatusCode.Created);
        Assert.NotEqual(Verdict.Buy, right.Plan.Verdict);
        Assert.DoesNotContain("TypicalGel\":1", Text(right.NormalPrice ?? (object)""));
        Assert.Equal(2, (await _app.GetAsync<DealCheckDto[]>("/deal-checks")).Length);
    }

    [Fact]
    public async Task Own_prices_answer_for_a_product_that_no_site_shows()
    {
        await RunWorkerAsync();
        var wheels = new ListingAttributes { Condition = "used" };
        var offer = new DealCheckInputDto("tires", "Michelin 205/55 R16 4 ცალი", wheels, null, null, 200, "GEL", null, null, null);
        var check = await _app.SendAsync<DealCheckDto>(Post, "/deal-checks", offer, HttpStatusCode.Created);
        Assert.Equal((Verdict.NotEnoughData, null, null), (check.Plan.Verdict, check.NormalPrice, check.Plan.SuggestedListPriceGel));

        // The customer looks up five of them and comes back to the same check.
        var today = new DateOnly(2026, 12, 2);
        await _app.SendAsync<OwnPriceDto[]>(Post, "/own-prices", new[] { 380m, 390, 400, 410, 420 }
            .Select(p => new OwnPriceInputDto("tires", "Michelin 205/55/16 4 ცალი", wheels, null, null, p, "GEL", false, today, "Eliava")), HttpStatusCode.Created);
        check = await _app.GetAsync<DealCheckDto>($"/deal-checks/{check.Id}");
        Assert.Equal((400m, PriceBasis.Own, 5), (check.NormalPrice!.TypicalGel, check.NormalPrice.Basis, check.OwnPrices.Count));
        Assert.NotEqual(Verdict.NotEnoughData, check.Plan.Verdict);
        Assert.Equal(5, (await ViewAsync(new("tires", NoFilters))).OwnPriceCount);

        // Own prices are the customer's: they are no listings and no good deals.
        Assert.DoesNotContain("Michelin", Text(await _app.GetAsync<DiscoverDto>("/discover")));
    }
}
