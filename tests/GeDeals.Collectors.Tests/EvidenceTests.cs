using System.IO.Compression;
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
        return await db.ExternalFacts.Where(f => f.Url != Known).OrderBy(f => f.Id).ToListAsync();
    }

    private const string Known = "known before";

    /// <summary>The numbers of every month are there, so only the property index is asked for.</summary>
    private static async Task<SiteHarness> OnlyIndexAsync(TestDatabase database)
    {
        var harness = await CreateAsync(database);
        await using var db = harness.Db();
        ExternalFact Fact(string key, string period) => new() { SourceCode = SourceCodes.Geostat, Key = key, Period = period, Url = Known };
        db.AddRange(new[] { "2020-01", "2026-11", "2026-12", "2027-01" }.Select(m => Fact(ExternalFact.AveragePrices, m)).Append(Fact(ExternalFact.PriceChanges + "Egg", "2027-01")));
        await db.SaveChangesAsync();
        return harness;
    }

    [Fact]
    public async Task Only_the_first_11_characters_of_a_vin_are_sent()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.Nhtsa);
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
        await harness.OnlyAsync(SourceCodes.Nhtsa);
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
        await harness.OnlyAsync(SourceCodes.Nhtsa);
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
        await harness.OnlyAsync(SourceCodes.Nhtsa);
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
        await harness.OnlyAsync(SourceCodes.Nhtsa);
        for (var i = 0; i < 3; i++)
            await CarAsync(harness, $"AAAAAAAAA{10 + i}000001", verdict: Verdict.Buy);
        harness.Answer = _ => harness.Sent.Count == 1 ? Ok(Fixture("nhtsa-vin.json")) : new HttpResponseMessage(HttpStatusCode.Forbidden);
        await RefreshAsync(harness);
        Assert.Equal(RunStatus.Blocked, Assert.Single(await harness.RunsAsync()).Status);
        Assert.Single(await FactsAsync(harness));
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        Assert.Equal(2, harness.Sent.Count);
    }

    // ---- price index of Geostat ----

    private static readonly string[] Seen = ["2026 I", "II", "III"];

    /// <summary>The layout of the real files (October 2026), with fewer quarters and made-up numbers. A year stands above its first quarter only.</summary>
    private static HttpResponseMessage IndexFile(string basis, string[] quarters, params string[] values)
    {
        string Column(int i) => ((char)('B' + i)).ToString();
        string Cells(int row, Func<int, string?> cell) => string.Concat(quarters.Select((_, i) => cell(i) is { } v ? $"<c r=\"{Column(i)}{row}\"{(v.StartsWith('s') ? " t=\"s\"" : "")}><v>{v.TrimStart('s')}</v></c>" : $"<c r=\"{Column(i)}{row}\" s=\"1\"/>"));
        string[] names = ["I", "II", "III", "IV"];
        var sheet = $"""
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>
            <row r="1"><c r="A1" t="s"><v>4</v></c></row><row r="2"/>
            <row r="3"><c r="A3"/>{Cells(3, i => quarters[i].Split(' ') is [var year, _] ? year : null)}</row>
            <row r="4"><c r="A4"/>{Cells(4, i => "s" + Array.IndexOf(names, quarters[i].Split(' ')[^1]))}</row>
            <row r="5"><c r="A5" t="s"><v>5</v></c>{Cells(5, i => values[i])}</row>
            <row r="6"><c r="A6" t="s"><v>6</v></c>{Cells(6, _ => "99")}</row>
            </sheetData></worksheet>
            """;
        var strings = $"""
            <sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">{string.Concat(names.Select(n => $"<si><t>{n}</t></si>"))}
            <si><r><t xml:space="preserve">Residential Property Price Index
            </t></r><r><t>{basis}</t></r></si><si><t>Total</t></si><si><t>Flats</t></si></sst>
            """;
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in new[] { ("xl/sharedStrings.xml", strings), ("xl/worksheets/sheet1.xml", sheet) })
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
        return new(HttpStatusCode.OK) { Content = new ByteArrayContent(file.ToArray()) { Headers = { ContentType = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") } } };
    }

    private static Func<SentRequest, HttpResponseMessage> Geostat(string[] quarters, string[] year, string[] quarter, string yearBasis = "Same quarter of previous year = 100") => sent =>
        sent.Url.Contains("previous-year") ? IndexFile(yearBasis, quarters, year)
        : sent.Url.Contains("previous-quarter") ? IndexFile("Previous quarter = 100", quarters, quarter)
        : Ok(Fixture("geostat-rppi.html"));

    [Fact]
    public async Task The_price_index_is_read_once_per_quarter()
    {
        await using var harness = await OnlyIndexAsync(database);
        harness.Answer = Geostat(Seen, ["102.9546", "104.9372", "105.8583"], ["101.8379", "100.8984", "98.5009"]);
        Assert.Single((await RefreshAsync(harness)).RunIds);
        Assert.Equal(["https://www.geostat.ge/en/modules/categories/698/residential-property-price-index",
            "https://www.geostat.ge/media/83643/RPPI-compared-to-the-same-quarter-of-previous-year.xlsx",
            "https://www.geostat.ge/media/83641/RPPI-compared-to-previous-quarter.xlsx"], harness.Sent.Select(s => s.Url));
        Assert.All(harness.Sent.Zip(harness.Sent.Skip(1)), x => Assert.True(x.Second.At - x.First.At >= TimeSpan.FromSeconds(5)));
        var fact = Assert.Single(await FactsAsync(harness));
        Assert.Equal((SourceCodes.Geostat, "rppi:tbilisi", "2026-Q3", "5.86", "-1.5", harness.Sent[0].Url),
            (fact.SourceCode, fact.Key, fact.Period, fact.Values["changeYearPct"], fact.Values["changeQuarterPct"], fact.Url));

        harness.Clock.Advance(new DateTimeOffset(2026, 12, 31, 8, 0, 0, TimeSpan.Zero) - harness.Clock.GetUtcNow());
        Assert.Empty((await RefreshAsync(harness)).RunIds); // the fourth quarter is not over
        harness.Clock.Advance(TimeSpan.FromDays(1));
        await RefreshAsync(harness); // not published yet: the second file is not needed
        Assert.Equal(5, harness.Sent.Count);
        harness.Clock.Advance(TimeSpan.FromDays(6));
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        harness.Clock.Advance(TimeSpan.FromDays(1));
        harness.Answer = Geostat([.. Seen, "IV", "2027 I"], ["1", "1", "1", "97", ""], ["1", "1", "1", "101", ""]); // the last column is prepared and empty
        await RefreshAsync(harness);
        Assert.Equal(("2026-Q4", "-3"), (await FactsAsync(harness))[^1] is var newest ? (newest.Period, newest.Values["changeYearPct"]) : default);
        Assert.All(await harness.RunsAsync(), r => Assert.Equal(RunStatus.Ok, r.Status));
    }

    public static TheoryData<string, string[], string[], string> Changed => new()
    {
        { "another title", Seen, ["1", "1", "105"], "Average of 2020 = 100" },
        { "a quarter is missing", ["2026 I", "III"], ["1", "105"], "Same quarter of previous year = 100" },
        { "no year", ["I", "II"], ["1", "105"], "Same quarter of previous year = 100" },
        { "no number that can be an index", Seen, ["1", "1", "5.8"], "Same quarter of previous year = 100" },
        { "no number", Seen, ["", "", ""], "Same quarter of previous year = 100" },
        { "a quarter that is not over", ["2026 I", "II", "III", "IV"], ["1", "1", "105", "105"], "Same quarter of previous year = 100" },
    };

    [Theory]
    [MemberData(nameof(Changed))]
    public async Task A_changed_file_of_the_index_is_an_error_and_never_a_number(string what, string[] quarters, string[] values, string basis)
    {
        await using var harness = await OnlyIndexAsync(database);
        harness.Answer = Geostat(quarters, values, values, basis);
        await RefreshAsync(harness);
        Assert.True((await FactsAsync(harness)).Count == 0, what);
        Assert.Equal((RunStatus.Failed, "The answer had an unexpected format."), (await harness.RunsAsync()).Single() is var run ? (run.Status, run.Error) : default);
        harness.Clock.Advance(TimeSpan.FromDays(6));
        Assert.Empty((await RefreshAsync(harness)).RunIds); // asking every day does not help
    }

    [Theory]
    [InlineData("a page without the links")]
    [InlineData("a page instead of the file")]
    [InlineData("a broken file")]
    [InlineData("files of different quarters")]
    public async Task Other_answers_of_geostat_are_errors_too(string what)
    {
        await using var harness = await OnlyIndexAsync(database);
        var good = Geostat(Seen, ["1", "1", "105"], ["1", "1", "101"]);
        harness.Answer = sent => what switch
        {
            "a page without the links" => Ok("<html></html>"),
            "a page instead of the file" when sent.Url.EndsWith("xlsx") => Ok("<html></html>"),
            "a broken file" when sent.Url.EndsWith("xlsx") => new(HttpStatusCode.OK) { Content = new ByteArrayContent([80, 75, 3, 4, 0]) { Headers = { ContentType = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") } } },
            "files of different quarters" when sent.Url.Contains("previous-quarter") => IndexFile("Previous quarter = 100", ["2026 I", "II"], "1", "101"),
            _ => good(sent),
        };
        await RefreshAsync(harness);
        Assert.Empty(await FactsAsync(harness));
        Assert.Equal((RunStatus.Failed, "The answer had an unexpected format."), (await harness.RunsAsync()).Single() is var run ? (run.Status, run.Error) : default);
    }

    // ---- prices of the whole country, by Geostat ----

    private static byte[] Changes => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "geostat-cpi.xlsx"));

    /// <summary>The index of property is not asked for: its quarter is stored.</summary>
    private static async Task<SiteHarness> MonthsAsync(TestDatabase database, Func<SentRequest, HttpResponseMessage?>? answer = null)
    {
        var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.Geostat);
        await harness.LimitAsync(SourceCodes.Geostat, 30);
        harness.Answer = sent => answer?.Invoke(sent)
            ?? (sent.Url.EndsWith("latest-period") ? Ok("""{"year":2026,"month":11,"years":[2025,2026]}""")
            : sent.Url.Contains("avg-prices") ? Ok(Fixture("geostat-averages.json"))
            : sent.Url.EndsWith("xlsx") ? new(HttpStatusCode.OK) { Content = new ByteArrayContent(Changes) { Headers = { ContentType = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") } } }
            : Ok(Fixture("geostat-cpi.html")));
        await using var db = harness.Db();
        db.Add(new ExternalFact { SourceCode = SourceCodes.Geostat, Key = "rppi:tbilisi", Period = "2099-Q1", Url = Known });
        await db.SaveChangesAsync();
        return harness;
    }

    private static List<string> Months(IEnumerable<ExternalFact> facts) => [.. facts.Where(f => f.Key == ExternalFact.AveragePrices).Select(f => f.Period)];

    [Fact]
    public async Task The_prices_of_the_country_come_in_three_days_and_then_once_a_month()
    {
        await using var harness = await MonthsAsync(database);
        await RefreshAsync(harness);
        Assert.Equal(["https://www.geostat.ge/en/modules/categories/26/cpi-inflation", "https://www.geostat.ge/media/84614/Consumer-Price-Detail-Indices-%28Previous-month%3D100%29.xlsx",
            "https://prices-api.geostat.ge/api/latest-period", "https://prices-api.geostat.ge/api/avg-prices?year=2026&month=11", "https://prices-api.geostat.ge/api/avg-prices?year=2026&month=10"],
            harness.Sent.Take(5).Select(s => s.Url));
        Assert.Equal(30, harness.Sent.Count);
        Assert.All(harness.Sent.Zip(harness.Sent.Skip(1)), x => Assert.True(x.Second.At - x.First.At >= TimeSpan.FromSeconds(5)));
        var facts = await FactsAsync(harness);
        var egg = facts.Single(f => f.Key == "cpi:Egg");
        Assert.Equal(("2026-11", 23, "2025-01"), (egg.Period, egg.Values.Count, egg.Values.Keys.Min(StringComparer.Ordinal)));
        Assert.True(facts.Count(f => f.Key.StartsWith(ExternalFact.PriceChanges)) > 250);
        Assert.Equal(("5.6158", 10), facts.First(f => f.Key == ExternalFact.AveragePrices) is var month ? (month.Values["Egg|10 piece"], month.Values.Count) : default); // peaches and melons have no price in November
        Assert.Equal((27, "2026-11", "2024-09"), Months(facts) is var first ? (first.Count, first[0], first[^1]) : default);

        Assert.Empty((await RefreshAsync(harness)).RunIds); // the app was started again
        for (var day = 1; day <= 3; day++)
        {
            harness.Clock.Advance(TimeSpan.FromDays(1));
            await RefreshAsync(harness);
        }
        Assert.Equal((83, "2020-01"), Months(await FactsAsync(harness)) is var all ? (all.Count, all[^1]) : default);
        Assert.Equal(30 + 30 + 28, harness.Sent.Count);

        // In January the numbers of December are looked for, every third day.
        harness.Sent.Clear();
        harness.Clock.Advance(new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero) - harness.Clock.GetUtcNow());
        await RefreshAsync(harness);
        Assert.Equal(3, harness.Sent.Count); // the page, the file and the newest month
        harness.Clock.Advance(TimeSpan.FromDays(2));
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        harness.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(2, (await RefreshAsync(harness)).RunIds.Count);
        Assert.Equal(facts.Count(f => f.Key == "cpi:Egg"), (await FactsAsync(harness)).Count(f => f.Key == "cpi:Egg")); // replaced
        Assert.All(await harness.RunsAsync(), r => Assert.Equal(RunStatus.Ok, r.Status));
    }

    [Theory]
    [InlineData("no link", 0, 27)]
    [InlineData("no spreadsheet", 0, 27)]
    [InlineData("no month", 250, 0)]
    [InlineData("a page instead of prices", 250, 0)]
    [InlineData("no price in the newest month", 250, 0)]
    [InlineData("a price without a unit", 250, 0)]
    public async Task A_changed_answer_gives_no_numbers_of_the_country(string what, int changes, int months)
    {
        await using var harness = await MonthsAsync(database, sent => what switch
        {
            "no link" when sent.Url == ConsumerPrices.Page => Ok("<html></html>"),
            "no spreadsheet" when sent.Url.EndsWith("xlsx") => Ok("<html></html>"),
            "no month" when sent.Url.EndsWith("latest-period") => Ok("{}"),
            "a page instead of prices" when sent.Url.Contains("avg-prices") => Ok("{}"),
            "no price in the newest month" when sent.Url.Contains("avg-prices") => Ok("[]"),
            "a price without a unit" when sent.Url.Contains("avg-prices") => Ok("""[{"product_name_en":"Egg","price":5}]"""),
            _ => null,
        });
        await RefreshAsync(harness);
        var facts = await FactsAsync(harness);
        Assert.InRange(facts.Count(f => f.Key.StartsWith(ExternalFact.PriceChanges)), changes, changes == 0 ? 0 : 400);
        Assert.InRange(Months(facts).Count, months, months + 1);
        Assert.Contains(await harness.RunsAsync(), r => r is { Status: RunStatus.Failed, Error: "The answer had an unexpected format." });
        Assert.Empty((await RefreshAsync(harness)).RunIds);
    }

    [Fact]
    public async Task An_old_month_without_prices_is_not_asked_for_again()
    {
        await using var harness = await MonthsAsync(database, sent => sent.Url.EndsWith("year=2026&month=9") ? Ok("[]") : null);
        await RefreshAsync(harness);
        Assert.Empty((await FactsAsync(harness)).Single(f => f is { Key: ExternalFact.AveragePrices, Period: "2026-09" }).Values);
        Assert.True(Months(await FactsAsync(harness)).Count > 20);
    }

    [Fact]
    public async Task Without_anything_to_ask_there_is_no_request_and_no_run()
    {
        await using var harness = await CreateAsync(database);
        await harness.OnlyAsync(SourceCodes.Nhtsa);
        Assert.Empty((await RefreshAsync(harness)).RunIds);
        Assert.Empty(harness.Sent);
        Assert.Empty(await harness.RunsAsync());
    }
}
