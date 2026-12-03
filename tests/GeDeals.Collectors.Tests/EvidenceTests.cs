using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

/// <summary>Official sources behind the suggestions (docs/TECHNICAL.md, section 4.14).</summary>
public class EvidenceTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static Task<CollectionResult> RefreshAsync(SiteHarness harness) => harness.UseAsync<IEvidenceCollector, CollectionResult>(s => s.RefreshAsync(default));

    /// <summary>A made-up car with this VIN.</summary>
    private static async Task<long> CarAsync(SiteHarness harness, string vin, bool bought = false, Verdict? verdict = null)
    {
        await using var db = harness.Db();
        var listing = new Listing
        {
            SourceCode = SourceCodes.MyAuto, ExternalId = Guid.NewGuid().ToString("N"), Url = "https://example.test", Title = "test", Category = Categories.Cars,
            CategoryCode = "cars", Vin = vin, FirstSeen = Start, LastSeen = Start, Status = ListingStatus.Active, DealType = DealType.Sale,
        };
        db.Add(listing);
        await db.SaveChangesAsync();
        if (bought)
            db.Flips.Add(new Flip { Title = "test", Category = Categories.Cars, ListingId = listing.Id });
        if (verdict is not null)
            db.ListingValuations.Add(new ListingValuation { ListingId = listing.Id, Verdict = verdict.Value });
        await db.SaveChangesAsync();
        return listing.Id;
    }

    private static async Task<List<ExternalFact>> FactsAsync(SiteHarness harness)
    {
        await using var db = harness.Db();
        return await db.ExternalFacts.OrderBy(f => f.Id).ToListAsync();
    }

    [Fact]
    public async Task Only_the_first_11_characters_of_a_vin_are_sent()
    {
        await using var harness = await CreateAsync(database);
        await CarAsync(harness, "5UXWX7C50BA123456", bought: true);
        harness.Answer = _ => Ok(Fixture("nhtsa-vin.json"));
        var result = await RefreshAsync(harness);

        var sent = Assert.Single(harness.Sent);
        Assert.Equal("https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/5UXWX7C50BA*?format=json", sent.Url);
        Assert.DoesNotContain("123456", sent.Url + sent.Body + sent.Message.Headers);
        Assert.DoesNotContain("Mozilla", sent.Message.Headers.UserAgent.ToString());
        var fact = Assert.Single(await FactsAsync(harness));
        Assert.Equal((SourceCodes.Nhtsa, "vin:5UXWX7C50BA", "https://vpic.nhtsa.dot.gov/decoder/"), (fact.SourceCode, fact.Key, fact.Url));
        Assert.Equal("body=Sport Utility Vehicle [SUV]/Multipurpose Vehicle [MPV];engine=3.0;make=BMW;model=X3;year=2011",
            string.Join(';', fact.Values.OrderBy(v => v.Key).Select(v => $"{v.Key}={v.Value}")));
        var run = Assert.Single(await harness.RunsAsync());
        Assert.Equal((RunKind.Evidence, SourceCodes.Nhtsa, RunStatus.Ok, 1, 1, 1), (run.Kind, run.SourceCode, run.Status, run.PagesFetched, run.ItemsSeen, run.NewCount));
        Assert.Equal([run.Id], result.RunIds);

        Assert.Empty((await RefreshAsync(harness)).RunIds); // known now
        Assert.Single(harness.Sent);
    }

    [Fact]
    public async Task Only_cars_that_matter_are_asked_about()
    {
        await using var harness = await CreateAsync(database);
        await CarAsync(harness, "AAAAAAAAAA1000001");
        await CarAsync(harness, "AAAAAAAAAA2000001", verdict: Verdict.Skip);
        await CarAsync(harness, "AAAAAAAAAA3000001", verdict: Verdict.Buy);
        await CarAsync(harness, "AAAAAAAAAA4000001", verdict: Verdict.CheckFirst);
        await CarAsync(harness, "AAAAAAAAAA4000002", verdict: Verdict.Buy); // the same 11 characters
        await using (var db = harness.Db())
        {
            db.DealChecks.AddRange(
                Entered("aaaaaaaaaa5000001"), Entered("599 00 11 22"), Entered(null));
            await db.SaveChangesAsync();
        }
        harness.Answer = _ => Ok(Fixture("nhtsa-vin.json"));
        await RefreshAsync(harness);
        Assert.Equal(["vin:AAAAAAAAAA3", "vin:AAAAAAAAAA4", "vin:AAAAAAAAAA5"], (await FactsAsync(harness)).Select(f => f.Key).Order());

        DealCheck Entered(string? vin) => new()
        {
            CategoryCode = "cars", CreatedAt = Start, UpdatedAt = Start,
            Input = new DealCheckInputDto("cars", "test", new ListingAttributes(), null, null, 1000, "USD", null, vin, null),
        };
    }

    [Theory]
    [InlineData("""{"Results":[{"ErrorCode":"7","Make":"","Model":"","ModelYear":""}]}""")] // not a car for the US
    [InlineData("""{"Results":[{"ErrorCode":"2,6,14","Make":"TOYOTA","Model":"4Runner","ModelYear":"2019"}]}""")] // the site changed a character: another car
    public async Task An_answer_without_a_sure_car_is_stored_empty_and_not_asked_again(string answer)
    {
        await using var harness = await CreateAsync(database);
        await CarAsync(harness, "JTEBU5JR0KA123456", bought: true);
        harness.Answer = _ => Ok(answer);
        await RefreshAsync(harness);
        await RefreshAsync(harness);
        Assert.Single(harness.Sent);
        Assert.Empty(Assert.Single(await FactsAsync(harness)).Values);
    }

    [Fact]
    public async Task At_most_20_a_day_and_the_rest_on_the_next_one()
    {
        await using var harness = await CreateAsync(database);
        for (var i = 0; i < 22; i++)
            await CarAsync(harness, $"AAAAAAAAA{10 + i}000001", verdict: Verdict.Buy);
        harness.Answer = _ => Ok(Fixture("nhtsa-vin.json"));
        await RefreshAsync(harness);
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        Assert.Equal(20, harness.Sent.Count);
        harness.Clock.Advance(TimeSpan.FromDays(1));
        await RefreshAsync(harness);
        Assert.Equal(22, harness.Sent.Count);
    }

    [Fact]
    public async Task A_refusal_stops_the_source_and_keeps_the_answers_before_it()
    {
        await using var harness = await CreateAsync(database);
        for (var i = 0; i < 3; i++)
            await CarAsync(harness, $"AAAAAAAAA{10 + i}000001", verdict: Verdict.Buy);
        harness.Answer = _ => harness.Sent.Count == 1 ? Ok(Fixture("nhtsa-vin.json")) : new HttpResponseMessage(HttpStatusCode.Forbidden);
        await RefreshAsync(harness);
        Assert.Equal(RunStatus.Blocked, Assert.Single(await harness.RunsAsync()).Status);
        Assert.Single(await FactsAsync(harness));
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        Assert.Equal(2, harness.Sent.Count);
    }

    [Fact]
    public async Task Without_anything_to_ask_there_is_no_request_and_no_run()
    {
        await using var harness = await CreateAsync(database);
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        Assert.Empty(harness.Sent);
        Assert.Empty(await harness.RunsAsync());
    }
}
