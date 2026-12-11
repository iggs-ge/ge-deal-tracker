using System.Net;
using System.Reflection;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// /api/resell/timing (docs/PLAN_0.13.md, sections 10.3 and 10.4): offer starts from price_changes and from goods that came in on offer, gaps from
/// source_days, the kind's index, and never Geostat. The rules alone are in TimingTests.
/// </summary>
public class TimingEndpointTests : IAsyncLifetime
{
    private const string Site = SourceCodes.Domino;
    private static readonly string[] Shops = ["2nabiji", "europroduct", "zgapari"];
    private readonly ApiFactory _app = new()
    {
        // Geostat lives behind the resell service: here every call to it fails, so the answer cannot hold a number of it.
        MoreServices = s => s.AddScoped(_ => NoCalls.Make<IResellService>()),
    };

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static DateOnly D(int month, int day) => new(month == 1 ? 2027 : 2026, month, day);

    private void Today(DateOnly day) => _app.Clock.Advance(ShopData.At(day) - _app.Clock.GetUtcNow());

    private async Task SeedAsync()
    {
        await using var db = _app.Db();
        await ShopData.ReadAsync(db, Site, D(12, 4), [.. Shops.Select(s => ShopData.Milk(s, 3))]);
        // Came in on offer before the first round of its list ended: it was on offer when reading began, not a start.
        await ShopData.ReadAsync(db, Site, D(12, 4), ShopData.Milk(Shops[0], 2, old: 3, number: 3));
        db.ListRounds.Add(new ListRound { SourceCode = Site, ListKey = "test-list", RoundDoneOn = D(12, 5), LiveItems = 4 });
        await db.SaveChangesAsync();
        // Three shops start an offer on 9 Dec; a new good comes in on offer on 10 Dec.
        await ShopData.ReadAsync(db, Site, D(12, 9), [.. Shops.Select(s => ShopData.Milk(s, 2.5m, old: 3))]);
        await ShopData.ReadAsync(db, Site, D(12, 10), ShopData.Milk(Shops[1], 4, old: 5, number: 2));
        await PriceChanges.FindAsync(db, null, ShopData.At(D(12, 11)), default);
        // The week of 14 Dec: 30% of the goods seen.
        db.SourceDays.Add(new SourceDay { SourceCode = Site, Day = D(12, 21), At = ShopData.At(D(12, 21), 6), Goods = 100, AllGoods = 100, Seen2d = 30, Seen7d = 30 });
        db.KindIndexWeeks.Add(new KindIndexWeek { KindCode = "milk", Week = D(12, 7), Link = null, IndexValue = 100, WrittenAt = ShopData.At(D(12, 14), 6) });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_kind_shows_its_weeks_gaps_and_the_days_it_waits_for()
    {
        await SeedAsync();
        Today(D(1, 5));
        var x = await _app.GetAsync<TimingDto>("/resell/timing?kind=milk");
        Assert.Equal(("milk", D(12, 4)), (x.KindCode, x.HistoryFrom));
        Assert.Equal([D(12, 7), D(12, 14), D(12, 21), D(12, 28)], x.OfferWeeks.Select(w => w.Week));
        Assert.Equal(4, x.OfferWeeks[0].Starts); // 3 changes on 9 Dec, 1 good that came in on offer on 10 Dec
        Assert.Equal((true, 0.3m, 0), (x.OfferWeeks[1].Gap, x.OfferWeeks[1].SeenShare, x.OfferWeeks[1].Starts));
        Assert.Equal(4, x.RecentStarts);
        Assert.Equal((0, 8, 0, 3, 0, 3), (x.Weeks, x.WeeksNeeded, x.HolidaysSeen, x.HolidaysNeeded, x.MonthsSeen, x.MonthsNeeded));
        Assert.Null(x.Lately);
        Assert.Null(x.Holidays);
        Assert.Null(x.Months);
        Assert.Equal(D(1, 11), x.TooEarlyFrom.Offers); // 3 weeks that are not gaps
        Assert.Null(x.TooEarlyFrom.Holidays); // its usual week (4, 0, 0: 0 starts) fills no holiday window, so no day is named
        Assert.Contains(x.Periods, p => p.First == D(1, 1) && p.Names.SequenceEqual(["New Year", "Christmas", "Epiphany"]));
        Assert.Null(x.Product);
    }

    [Fact]
    public async Task A_good_seen_before_its_first_price_did_not_come_in_on_offer()
    {
        await SeedAsync();
        await using (var db = _app.Db())
        {
            // The good of 10 Dec was on a page already on 4 Dec, without a price: its first price is not where it came in.
            var external = ShopData.Milk(Shops[1], 4, number: 2).ExternalId;
            var item = await db.ShopItems.SingleAsync(i => i.ExternalId == external);
            item.FirstSeenAt = ShopData.At(D(12, 4));
            await db.SaveChangesAsync();
        }
        Today(D(1, 5));
        var x = await _app.GetAsync<TimingDto>("/resell/timing?kind=milk");
        Assert.Equal(3, x.OfferWeeks[0].Starts); // the 3 changes of 9 Dec only
    }

    [Fact]
    public async Task A_product_shows_its_own_offers()
    {
        await SeedAsync();
        Today(D(1, 5));
        await using var db = _app.Db();
        var id = await db.ShopItems.Where(i => i.ExternalId == ShopData.Milk(Shops[0], 3).ExternalId).Select(i => i.ProductId).SingleAsync();
        var x = await _app.GetAsync<TimingDto>($"/resell/timing?product={id}");
        Assert.Equal("milk", x.KindCode);
        Assert.NotNull(x.Product);
        Assert.Equal((id, 3, 3, (DateOnly?)null), (x.Product!.Id, x.Product.Starts, x.Product.Shops, x.Product.LastEnded));
        Assert.False(string.IsNullOrWhiteSpace(x.Product.Name));
        Assert.Equal(3, x.OfferWeeks[0].Starts);
    }

    [Fact]
    public async Task It_asks_for_one_kind_or_one_product()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/resell/timing")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/resell/timing?kind=no-such-kind")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/resell/timing?kind=milk&product=1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(HttpMethod.Get, "/resell/timing?product=999999")).StatusCode);
        // Before any shop price: everything waits, nothing fails.
        var x = await _app.GetAsync<TimingDto>("/resell/timing?kind=milk");
        Assert.Empty(x.OfferWeeks);
        Assert.Null(x.HistoryFrom);
    }

    [Fact]
    public async Task Geostat_is_not_called()
    {
        await SeedAsync();
        Today(D(1, 5));
        var text = await (await _app.SendAsync(HttpMethod.Get, "/resell/timing?kind=milk")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("geostat", text, StringComparison.OrdinalIgnoreCase);
        // The stub is in place: the Geostat view itself fails with it.
        await Assert.ThrowsAnyAsync<Exception>(async () => (await _app.SendAsync(HttpMethod.Get, "/resell/seasons")).EnsureSuccessStatusCode());
    }
}

/// <summary>An implementation of an interface whose every call fails.</summary>
public class NoCalls : DispatchProxy
{
    public static T Make<T>() where T : class => Create<T, NoCalls>();
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new InvalidOperationException($"{targetMethod?.Name} must not be called.");
}
