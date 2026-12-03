using System.IO.Compression;
using System.Text.Json.Nodes;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static GeDeals.Collectors.Tests.SiteHarness;

namespace GeDeals.Collectors.Tests;

public class ScrubberTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public void Only_named_values_are_kept_also_in_nested_data()
    {
        var source = JsonNode.Parse("""
            { "id": 1, "phone": "599001122", "new_field": "x", "price": { "GEL": 5, "owner": "n" }, "note": { "text": "t" },
              "cars": [ { "name": "A 599 00 11 22", "owner": "n", "models": [ { "name": "M", "owner": "n" } ] }, 7 ], "empty": null }
            """)!.AsObject();
        var kept = Scrubber.Keep(source, "id", "price.GEL", "note", "cars.name~", "cars.models.name", "missing", "empty");
        Assert.Equal("""{"id":1,"price":{"GEL":5},"cars":[{"name":"A [...]","models":[{"name":"M"}]},{}],"empty":null}""", kept.ToJsonString());
    }

    [Theory]
    [InlineData("call 599001122", "call [...]")]
    [InlineData("599 00 11 22", "[...]")]
    [InlineData("599-00-11-22 Toyota", "[...] Toyota")]
    [InlineData("tel (599) 001.122!", "tel ([...]!")]
    [InlineData("+995 599 00 11 22", "+[...]")]
    [InlineData("5 9 9 0 0 1 1 2 2", "[...]")]
    [InlineData("Call 599 - 12 - 34 - 56", "Call [...]")]
    [InlineData("599–12–34–56", "[...]")]
    [InlineData("599_12_34_56", "[...]")]
    [InlineData("599,12,34,56", "[...]")]
    [InlineData("599*12*34*56", "[...]")]
    [InlineData("tel 599.  12.  34.  56 Vake", "tel [...] Vake")]
    [InlineData("599 ... 12 ... 34 ... 56", "[...]")]
    [InlineData("iPhone 13 Pro 128GB", "iPhone 13 Pro 128GB")]
    [InlineData("iPhone 13, 128GB, 88%", "iPhone 13, 128GB, 88%")]
    [InlineData("MOTOROLA g57, +995 599 00 11 22", "MOTOROLA g57, +[...]")]
    [InlineData("Samsung S24 8/256, 850", "Samsung S[...]")] // accepted: it has 9 digits too
    [InlineData("Prius 2018-2022", "Prius 2018-2022")]
    [InlineData("12345678", "12345678")]
    public void Phone_like_text_is_redacted(string title, string expected) => Assert.Equal(expected, Scrubber.RedactPhones(title));

    [Theory]
    [InlineData("wdb00000000000001", "WDB00000000000001")]
    [InlineData("59900112259900112", null)]
    [InlineData("599001122", null)]
    [InlineData("", null)]
    public void Only_a_real_vin_is_kept(string text, string? expected) => Assert.Equal(expected, Scrubber.Vin(text));

    [Fact]
    public void Dates_and_numbers_are_not_touched()
    {
        var car = new MyAutoConnector().ReadList(Fixture("myauto-list.json")).Items[0];
        Assert.Equal("2026-12-02 20:48:58", car["order_date"].Text());
        Assert.Equal(341933, car["price_value"].Int());
    }

    /// <summary>The fixtures contain FAKE_... texts, the phone number 599001122 and the user id 987654321 in every personal field.</summary>
    [Fact]
    public async Task No_personal_value_reaches_the_database_or_the_raw_files()
    {
        foreach (var name in new[] { "myauto-list.json", "mymarket-list.json", "myparts-list.json", "ssge-list.html", "myhome-list.html" })
            Assert.Contains("FAKE_", Fixture(name));

        await using var harness = await CreateAsync(database);
        await harness.SettingsAsync(new AppSettings { FocusMaxPages = 1 });
        harness.Answer = request => Ok(Fixture(new Uri(request.Url).Host switch
        {
            "api2.myauto.ge" => "myauto-list.json",
            "api.mymarket.ge" => "mymarket-list.json",
            "api.myparts.ge" => "myparts-list.json",
            "home.ss.ge" => "ssge-list.html",
            _ => "myhome-list.html",
        }));
        await harness.FocusAsync(await harness.TargetAsync(Categories.Cars, [SourceCodes.MyAuto]));
        await harness.FocusAsync(await harness.TargetAsync(Categories.Electronics, [SourceCodes.MyMarket]));
        await harness.FocusAsync(await harness.TargetAsync(Categories.Parts, [SourceCodes.MyParts]));
        await harness.FocusAsync(await harness.TargetAsync(Categories.RealEstate, [SourceCodes.SsGe]));
        await harness.FocusAsync(await harness.TargetAsync(Categories.RealEstate, [SourceCodes.MyHome]));

        var stored = new List<string>();
        await using (var db = harness.Db())
        {
            Assert.Equal(6 + 7 + 4 + 5 + 4, await db.Listings.CountAsync());
            var tables = await db.Database.SqlQueryRaw<string>("select table_name::text as \"Value\" from information_schema.tables where table_schema = 'public'").ToListAsync();
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync();
            foreach (var table in tables)
            {
                await using var command = new NpgsqlCommand($"select t::text from \"{table}\" t", connection);
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    stored.Add($"{table}: {reader.GetString(0)}");
            }
        }
        var files = Directory.GetFiles(harness.RawFolder, "*.json.gz", SearchOption.AllDirectories);
        Assert.Equal(5, files.Length);
        foreach (var file in files)
        {
            await using var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
            stored.Add(await new StreamReader(zip).ReadToEndAsync());
        }

        foreach (var secret in new[] { "FAKE", "599001122", "599 00 11 22", "599-00-11-22", "59900112259900112", "987654321" })
            Assert.DoesNotContain(stored, text => text.Contains(secret, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(stored, text => text.Contains("MOTOROLA g57, +[...]"));
        Assert.Contains(stored, text => text.Contains("/iyideba-930003")); // a link text with a number in it is dropped
    }
}
