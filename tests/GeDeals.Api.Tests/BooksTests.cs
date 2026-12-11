using System.Net;
using System.Text;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>
/// The books through the API (docs/PLAN_0.13.md, sections 8.2, 8.5 and 8.6, BooksTests): purchase A on 5 Jan 2027, 2 pieces for 400 ₾, item costs 20 ₾,
/// fee 5%; one piece sold on 20 Feb for 300 ₾; another cost of 15 ₾ for transport on 3 Feb. The numbers alone are in BookMathTests.
/// </summary>
public class BooksTests : IAsyncLifetime
{
    private static readonly DateOnly Jan5 = new(2027, 1, 5), Feb3 = new(2027, 2, 3), Feb20 = new(2027, 2, 20);
    private readonly ApiFactory _app = new();

    public async Task InitializeAsync()
    {
        await ((IAsyncLifetime)_app).InitializeAsync();
        _app.Clock.Advance(new DateTimeOffset(2027, 3, 1, 8, 0, 0, TimeSpan.Zero) - _app.Clock.GetUtcNow()); // noon of 1 Mar 2027 in Tbilisi
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static Flip A() => new()
    {
        Title = "Drill", Category = "general", BuyPriceGel = 400, BoughtAt = Jan5, BoughtWhere = "Gorgia", Pieces = 2, SellingFeePct = 5,
        ActualCosts = [new ActualCost { Name = "Transport", AmountGel = 20 }], Sales = [new FlipSale(Feb20, 1, 300, "mymarket.ge")], CreatedAt = DateTimeOffset.UtcNow,
    };

    private Task<MoneyEntryDto> TaxiAsync() =>
        _app.SendAsync<MoneyEntryDto>(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, MoneyKinds.Transport, 15, "Taxi to the post"), HttpStatusCode.Created);

    [Fact]
    public async Task Before_the_first_entry_the_books_are_empty()
    {
        var books = await _app.GetAsync<BooksDto>("/books");
        Assert.Equal((true, 2027), (books.Empty, books.Year));
        Assert.Equal([2027], books.Years);
        Assert.Empty(books.Months);
        Assert.Equal(SellerStatus.Unknown, books.Status);
    }

    [Fact]
    public async Task The_months_of_a_year_and_the_year_add_up_and_match_the_real_result_less_other_costs()
    {
        await _app.SaveAsync(A());
        await TaxiAsync();

        var books = await _app.GetAsync<BooksDto>("/books?year=2027");
        Assert.False(books.Empty);
        Assert.Equal([2027], books.Years);
        var (january, february) = (books.Months[0].Sums, books.Months[1].Sums);
        Assert.Equal((1, 420m, 0m), (books.Months[0].Month, january.MoneyOutGel, january.ResultGel));
        Assert.Equal((2, 300m, 15m, 210m, 15m, 60m, 46m), (books.Months[1].Month, february.SoldGel, february.FeesGel, february.CostOfSoldGel, february.OtherCostsGel, february.ResultGel, february.MedianDaysHeld));
        Assert.Equal((60m, 300m, 435m), (books.Totals.ResultGel, books.Totals.SoldGel, books.Totals.MoneyOutGel));
        var flips = await _app.GetAsync<FlipsDto>("/flips");
        Assert.Equal(flips.Summary.RealProfitGel - 15, books.Totals.ResultGel);
        Assert.Equal((1, 210m, new DateOnly(2027, 3, 1)), (books.PiecesHeld, books.HeldCostGel, books.HeldOn));
        Assert.Equal(("Taxi to the post", 15m), (Assert.Single(books.Entries).Note, books.Entries[0].AmountGel));
    }

    [Fact]
    public async Task A_planned_purchase_is_in_no_sum()
    {
        var plan = A();
        (plan.Planned, plan.Sales) = (true, []);
        await _app.SaveAsync(plan);
        var books = await _app.GetAsync<BooksDto>("/books?year=2027");
        Assert.True(books.Empty);
        Assert.Equal((0m, 0), (books.Totals.MoneyOutGel, books.PiecesHeld));
    }

    [Fact]
    public async Task The_csv_of_a_year_has_the_same_amounts_in_utf8_with_a_bom()
    {
        await _app.SaveAsync(A());
        await TaxiAsync();
        var response = await _app.CreateClient().GetAsync("/api/books/2027.csv");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(6, lines.Length);
        Assert.Equal(["purchase", "item cost", "other cost", "sale", "fee"], lines[1..].Select(l => l.Split(',')[1]));
        Assert.Equal(["400.00", "20.00", "15.00", "300.00", "15.00"], lines[1..].Select(l => l.Split(',')[5]));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.CreateClient().GetAsync("/api/books/1999.csv")).StatusCode);
    }

    [Fact]
    public async Task The_year_summary_has_kinds_places_receipts_and_how_long_to_keep_them()
    {
        await _app.SaveAsync(A());
        await TaxiAsync();
        var year = await _app.GetAsync<BooksYearDto>("/books/2027");
        Assert.Equal((60m, 1, 1, 0, 2030), (year.Totals.ResultGel, year.Purchases, year.PurchasesWithoutReceipt, year.Receipts, year.KeepUntilYear));
        Assert.Equal([("Other goods", 300m, 75m)], year.ByKind.Select(g => (g.Name, g.SoldGel, g.ResultGel)));
        Assert.Equal(["mymarket.ge"], year.ByWhere.Select(g => g.Name));
        Assert.Equal("G15", year.KeepRule.Id);
        Assert.Contains("Art. 4", year.KeepRule.Articles);
        Assert.Equal(new DateOnly(2027, 3, 1), year.HeldOn);
        Assert.Equal(new DateOnly(2026, 12, 31), (await _app.GetAsync<BooksYearDto>("/books/2026")).HeldOn);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.CreateClient().GetAsync("/api/books/2031")).StatusCode);
    }

    [Fact]
    public async Task Another_cost_is_checked_changed_and_deleted()
    {
        Assert.Contains("kind", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, "rent", 15, null)));
        Assert.Contains("amountGel", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, MoneyKinds.Ads, 0, null)));
        Assert.Contains("amountGel", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, MoneyKinds.Ads, 1.005m, null)));
        Assert.Contains("note", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, MoneyKinds.Ads, 5, new string('x', 81))));
        Assert.Contains("note", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(Feb3, MoneyKinds.Ads, 5, "call 555 12 34 56")));
        Assert.Contains("day", await _app.RefusedAsync(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(new(2027, 3, 2), MoneyKinds.Ads, 5, null)));

        var taxi = await TaxiAsync();
        var changed = await _app.SendAsync<MoneyEntryDto>(HttpMethod.Put, $"/books/entries/{taxi.Id}", new MoneyEntryInputDto(Feb3, MoneyKinds.Packaging, 12.5m, "  "));
        Assert.Equal((MoneyKinds.Packaging, 12.5m, (string?)null), (changed.Kind, changed.AmountGel, changed.Note));
        Assert.Equal([changed], await _app.GetAsync<List<MoneyEntryDto>>("/books/entries?year=2027"), new EntryComparer());
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, $"/books/entries/{taxi.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(HttpMethod.Delete, $"/books/entries/{taxi.Id}")).StatusCode);
        await using var db = _app.Db();
        Assert.False(await db.MoneyEntries.AnyAsync());
    }

    [Fact]
    public async Task The_status_changes_only_which_notes_show_and_the_settings_keep_it()
    {
        var micro = A();
        micro.Sales = [new FlipSale(Feb20, 2, 25_000, null)];
        await _app.SaveAsync(micro);
        Assert.DoesNotContain((await _app.GetAsync<LimitsDto>("/books/limits")).Notes, n => n.Code == "micro");

        var limits = await _app.SendAsync<LimitsDto>(HttpMethod.Put, "/books/status", new BooksStatusInputDto(SellerStatus.Micro));
        Assert.Equal((SellerStatus.Micro, 25_000m), (limits.Status, limits.SalesThisYearGel));
        Assert.Contains(limits.Notes, n => n.Code == "micro");

        var settings = await _app.GetAsync<AppSettings>("/settings");
        await _app.SendAsync<AppSettings>(HttpMethod.Put, "/settings", settings with { Books = new BooksSettings() });
        Assert.Equal(SellerStatus.Micro, (await _app.GetAsync<BooksDto>("/books")).Status);
    }

    private sealed class EntryComparer : IEqualityComparer<MoneyEntryDto>
    {
        public bool Equals(MoneyEntryDto? x, MoneyEntryDto? y) => (x?.Id, x?.Day, x?.Kind, x?.AmountGel, x?.Note) == (y?.Id, y?.Day, y?.Kind, y?.AmountGel, y?.Note);
        public int GetHashCode(MoneyEntryDto obj) => obj.Id;
    }
}
