using System.Net;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// Goods that disappear (docs/PLAN_0.13.md, sections 5.5 and 5.6, DisappearanceTests): the cases as they are written, their rounds and returns, the
/// backfill, and the answers of /dashboards/gone and /shops/products/{id}/gone. The rules alone are in GoneCountTests.
/// </summary>
public class DisappearanceTests : IAsyncLifetime
{
    private const string Site = SourceCodes.Domino, List = "test-list";
    private static readonly string[] Shops = ["2nabiji", "europroduct", "zgapari"];
    private static readonly DateOnly Dec12 = new(2026, 12, 12), Dec13 = new(2026, 12, 13);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static DateOnly D(int month, int day) => new(month == 1 ? 2027 : 2026, month, day);

    /// <summary>The clock of the app to noon in Tbilisi of that day. It only goes forward.</summary>
    private void Today(DateOnly day) => _app.Clock.Advance(ShopData.At(day) - _app.Clock.GetUtcNow());

    private static ShopDraft Good(int number, string? shop = null) => ShopData.Milk(shop ?? Shops[number % 3], 3 + number / 100m, number: 100 + number);

    private static Task ReadAsync(AppDbContext db, DateOnly day, string list, params ShopDraft[] drafts) =>
        new ShopIngestor(db).ApplyAsync(Site, list, drafts, ShopData.At(day), default);

    /// <summary>Finished rounds of a list on these days, as the reader writes them.</summary>
    private static async Task RoundsAsync(AppDbContext db, string list, DateOnly from, int every, int count)
    {
        for (var i = 0; i < count; i++)
            db.ListRounds.Add(new ListRound { SourceCode = Site, ListKey = list, RoundDoneOn = from.AddDays(i * every), LiveItems = 10 });
        await db.SaveChangesAsync();
    }

    /// <summary>As the reader marks them: gone on the day, one case each, in one save.</summary>
    private static async Task MarkAsync(AppDbContext db, DateOnly day, params string[] externalIds)
    {
        var items = await db.ShopItems.Where(i => externalIds.Contains(i.ExternalId)).ToListAsync();
        foreach (var item in items)
            item.GoneOn = day;
        await Disappearances.AddAsync(db, items, day, ShopData.At(day), default);
        await db.SaveChangesAsync();
    }

    private static string Id(int number) => Good(number).ExternalId;

    [Fact]
    public async Task A_case_is_written_with_what_is_known_then_why_it_cannot_count()
    {
        await using var db = _app.Db();
        await RoundsAsync(db, List, Dec12, 3, 2); // 12 and 15 Dec
        await RoundsAsync(db, "later", D(12, 14), 3, 1); // a list found later changes nothing of the lists before it
        await ReadAsync(db, D(12, 4), List, Good(2));
        await ReadAsync(db, Dec12, List, Good(5)); // on the day of the first round: it was on sale already
        await ReadAsync(db, Dec13, List, Good(1), Good(3));
        await ReadAsync(db, D(12, 14), List, Good(1));
        await MarkAsync(db, D(12, 15), Id(1), Id(2), Id(5));
        await MarkAsync(db, D(12, 17), Id(3));
        await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, List, [Good(4)], ShopData.At(Dec13), default);
        await db.SaveChangesAsync();
        var item4 = await db.ShopItems.Where(i => i.ExternalId == Id(4)).ToListAsync();
        item4[0].GoneOn = D(12, 15);
        await Disappearances.AddAsync(db, item4, D(12, 15), ShopData.At(D(12, 15)), default);
        await db.SaveChangesAsync();

        var cases = await db.ItemDisappearances.AsNoTracking().Include(d => d.Item).ToDictionaryAsync(d => d.Item!.ExternalId);
        var one = cases[Id(1)];
        Assert.Equal((Dec13, D(12, 14), D(12, 15), (string?)null, "milk", Site, (string?)List), (one.FirstSeenOn, one.LastSeenOn, one.GoneOn, one.WhyLeftOut, one.KindCode, one.SourceCode, one.ListKey));
        Assert.Equal(GoneWhy.StartedBefore, cases[Id(2)].WhyLeftOut);
        Assert.Equal(GoneWhy.StartedBefore, cases[Id(5)].WhyLeftOut);
        Assert.Equal(GoneWhy.RareReads, cases[Id(3)].WhyLeftOut); // last seen 13 Dec, noticed 17 Dec
        Assert.Equal(GoneWhy.Aggregator, cases[Id(4)].WhyLeftOut);
    }

    /// <summary>
    /// Rule 5 on lists of 40 and of 10 goods: the round loses some, the next round sees some of them again. Only over 30% of at least 30 goods with a
    /// third back makes the list rotate, and then every case of that round is left out.
    /// </summary>
    [Theory]
    [InlineData(40, 13, 5, true)]
    [InlineData(40, 13, 1, false)]
    [InlineData(40, 12, 12, false)]
    [InlineData(10, 4, 2, false)]
    public async Task A_list_that_brings_back_a_third_of_what_it_lost_rotates(int live, int gone, int back, bool rotates)
    {
        await using var db = _app.Db();
        var goods = Enumerable.Range(1, live).Select(i => Good(i)).ToArray();
        await Disappearances.RoundEndedAsync(db, Site, "b", D(12, 11), default); // the first round, before these goods appeared
        await ReadAsync(db, Dec12, "b", goods);
        await Disappearances.RoundEndedAsync(db, Site, "b", Dec12, default);
        await ReadAsync(db, D(12, 15), "b", goods[gone..]);
        db.ShopLists.Add(new ShopListState { SourceCode = Site, Key = "b", RoundDoneOn = D(12, 15) });
        await db.SaveChangesAsync();
        await Disappearances.RoundEndedAsync(db, Site, "b", D(12, 15), default);
        await MarkAsync(db, D(12, 15), [.. goods[..gone].Select(g => g.ExternalId)]);
        await ReadAsync(db, D(12, 18), "b", [.. goods[..back], .. goods[gone..]]);
        await Disappearances.RoundEndedAsync(db, Site, "b", D(12, 18), default);

        var round = await db.ListRounds.AsNoTracking().SingleAsync(r => r.ListKey == "b" && r.RoundDoneOn == D(12, 15));
        Assert.Equal((live, gone, (int?)back, (bool?)rotates), (round.LiveItems, round.GoneItems, round.BackNextRound, round.Rotating));
        var cases = await db.ItemDisappearances.AsNoTracking().ToListAsync();
        Assert.Equal(gone, cases.Count);
        Assert.All(cases, c => Assert.Equal((rotates ? GoneWhy.RotatingList : null, (DateOnly?)D(12, 15), Math.Round((decimal)gone / live, 4)), (c.WhyLeftOut, c.RoundOn, c.RoundShare)));
        Assert.Equal(back, cases.Count(c => c.BackOn == D(12, 18)));
        // The new round is open until the next one ends.
        Assert.Null((await db.ListRounds.AsNoTracking().SingleAsync(r => r.ListKey == "b" && r.RoundDoneOn == D(12, 18))).Rotating);
    }

    [Fact]
    public async Task The_backfill_keeps_what_is_gone_at_the_upgrade_once_and_the_rounds_of_the_lists()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, List, Good(1), Good(2), Good(3), Good(4));
        db.ShopLists.Add(new ShopListState { SourceCode = Site, Key = List, RoundDoneOn = D(12, 14) });
        await db.SaveChangesAsync();
        await db.ShopItems.Where(i => i.ExternalId != Id(4)).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, (DateOnly?)D(12, 14)));

        await db.Database.ExecuteSqlRawAsync(Disappearances.BackfillSql);
        await db.Database.ExecuteSqlRawAsync(Disappearances.BackfillSql);

        var cases = await db.ItemDisappearances.AsNoTracking().ToListAsync();
        Assert.Equal(3, cases.Count);
        Assert.All(cases, c => Assert.Equal((true, Dec12, Dec12, D(12, 14), (DateOnly?)D(12, 14), (string?)null), (c.Backfilled, c.FirstSeenOn, c.LastSeenOn, c.GoneOn, c.RoundOn, c.WhyLeftOut)));
        var round = await db.ListRounds.AsNoTracking().SingleAsync();
        Assert.Equal((Site, List, D(12, 14), 1, 3), (round.SourceCode, round.ListKey, round.RoundDoneOn, round.LiveItems, round.GoneItems));
    }

    [Fact]
    public async Task Deleting_an_item_deletes_its_cases_and_deleting_a_site_its_rounds()
    {
        await using var db = _app.Db();
        var keys = await db.Database.SqlQueryRaw<string>("""
            select conrelid::regclass::text || ' ' || confdeltype::text as "Value" from pg_constraint
            where conrelid in ('item_disappearances'::regclass, 'list_rounds'::regclass) and contype = 'f' order by 1
            """).ToListAsync();
        Assert.Equal(["item_disappearances c", "list_rounds c"], keys);
        await ReadAsync(db, Dec13, List, Good(1));
        await RoundsAsync(db, List, Dec12, 3, 2);
        await MarkAsync(db, D(12, 15), Id(1));
        await db.ShopPrices.Where(p => p.Item!.ExternalId == Id(1)).ExecuteDeleteAsync();
        await db.ShopItems.Where(i => i.ExternalId == Id(1)).ExecuteDeleteAsync();
        Assert.Equal(0, await db.ItemDisappearances.CountAsync());
    }

    /// <summary>20 goods of 3 shops first seen on 13 Dec on a list read every 3 days; 10 of them go on 18 Dec (5 days, last seen on 17 Dec).</summary>
    private async Task CohortAsync(int goods = 20, int gone = 10)
    {
        await using var db = _app.Db();
        await RoundsAsync(db, List, Dec12, 3, 30);
        await ReadAsync(db, Dec13, List, [.. Enumerable.Range(1, goods).Select(i => Good(i))]);
        if (gone == 0)
            return;
        await ReadAsync(db, D(12, 17), List, [.. Enumerable.Range(1, gone).Select(i => Good(i))]);
        await MarkAsync(db, D(12, 18), [.. Enumerable.Range(1, gone).Select(Id)]);
    }

    private Task<DashboardGoneDto> BoardAsync(string query = "") => _app.GetAsync<DashboardGoneDto>("/dashboards/gone" + query);

    [Fact]
    public async Task Until_a_case_is_old_enough_the_view_says_when_and_shows_what_waits()
    {
        await CohortAsync();
        Today(D(12, 20));
        var board = await BoardAsync();
        Assert.Equal((14, 0, 0, (decimal?)null, (DateOnly?)D(1, 13)), (board.Window, board.Cases, board.Within, board.MedianDays, board.TooEarlyFrom));
        var milk = Assert.Single(board.Kinds);
        Assert.Equal(("milk", GoneVerdict.TooEarly, (DateOnly?)D(1, 13), 20), (milk.Kind, milk.Verdict, milk.TooEarlyFrom, milk.Needed));
        Assert.Equal([new GoneLeftOutDto(GoneReason.Waiting, 10)], board.LeftOut);
        Assert.Equal(["milk"], board.KindChoices.Select(k => k.Code));
        Assert.Equal(3, board.ShopChoices.Count);
        Assert.Equal(D(12, 20).AddDays(-120), board.PeriodFrom);
    }

    [Fact]
    public async Task Half_of_20_cases_of_3_shops_within_14_days_goes_fast_on_the_day_it_can_be_said()
    {
        await CohortAsync();
        Today(D(1, 13));
        var board = await BoardAsync();
        Assert.Equal((20, 10, (decimal?)5m, (DateOnly?)null), (board.Cases, board.Within, board.MedianDays, board.TooEarlyFrom));
        var milk = Assert.Single(board.Kinds);
        Assert.Equal((GoneVerdict.Fast, 20, 3, new GoneShareDto(10, 20), (GoneShareDto?)null, (DateOnly?)Dec13, (DateOnly?)Dec13),
            (milk.Verdict, milk.Cohort, milk.Shops, milk.Within14, milk.Within30, milk.FirstDay, milk.LastDay));
        Assert.Empty(board.LeftOut);
        Assert.Equal((0, 0), (board.Products.Count, board.ProductCount));

        // One kind chosen: its products, from the same counts as a product page; the fastest first.
        var kind = await BoardAsync("?kind=milk");
        Assert.Equal((20, 20), (kind.ProductCount, kind.Products.Count));
        var fastest = kind.Products[0];
        Assert.Equal((1, new GoneShareDto(1, 1), (decimal?)5m, GoneVerdict.NotEnough), (fastest.Cohort, fastest.Within14, fastest.MedianDays, fastest.Verdict));
        Assert.Contains("ატენა", fastest.Name);
        Assert.Equal(new GoneShareDto(0, 1), kind.Products[^1].Within14);

        // One shop alone is too few shops for a verdict; 30 days cannot be judged yet.
        var one = await BoardAsync("?shop=2nabiji");
        Assert.Equal(GoneVerdict.NotEnough, Assert.Single(one.Kinds).Verdict);
        var month = await BoardAsync("?window=30");
        Assert.Equal((30, 0, (DateOnly?)D(1, 29)), (month.Window, month.Cases, month.TooEarlyFrom));

        // The idea rows of milk get the tag with its numbers.
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var speeds = await scope.ServiceProvider.GetRequiredService<GeDeals.Valuation.Shops.IGoneService>().SpeedsAsync(default);
            Assert.Equal(new GoneSpeedDto(GoneVerdict.Fast, 10, 20, 14), Assert.Single(speeds).Value);
        }

        var product = await _app.GetAsync<ProductGoneDto>($"/shops/products/{await ProductOfAsync(Id(1))}/gone");
        var only = Assert.Single(product.Cases);
        Assert.Equal((Dec13, D(12, 17), D(12, 18), (DateOnly?)null, (GoneReason?)null), (only.FirstSeen, only.LastSeen, only.GoneOn, only.BackOn, only.LeftOut));
        Assert.Equal((GoneVerdict.NotEnough, 1, 5, 2), (product.Verdict, product.Cohort, product.Needed, product.NeededShops));
    }

    [Fact]
    public async Task A_list_the_site_gets_later_leaves_the_cases_of_its_other_lists_as_they_were()
    {
        await CohortAsync();
        await using (var db = _app.Db())
            await RoundsAsync(db, "later", D(12, 20), 3, 1);
        Today(D(1, 13));
        var milk = Assert.Single((await BoardAsync()).Kinds);
        Assert.Equal((GoneVerdict.Fast, 20), (milk.Verdict, milk.Cohort));
    }

    [Fact]
    public async Task A_site_with_a_cut_list_cannot_tell_what_is_gone_so_its_unsold_goods_never_make_it_slow()
    {
        await CohortAsync(gone: 0);
        await using (var db = _app.Db())
        {
            db.ShopLists.Add(new ShopListState { SourceCode = Site, Key = List, RoundDoneOn = D(1, 27), ProofBeganAt = ShopData.At(D(1, 27)) });
            await db.SaveChangesAsync();
        }
        Today(D(1, 29));
        // Every list read whole: 20 cases, none gone within 30 days.
        Assert.Equal(GoneVerdict.Slow, Assert.Single((await BoardAsync("?window=30")).Kinds).Verdict);

        await using (var db = _app.Db())
        {
            db.ShopLists.Add(new ShopListState { SourceCode = Site, Key = "cut", RoundDoneOn = D(1, 28), Cut = true });
            await db.SaveChangesAsync();
        }
        var board = await BoardAsync("?window=30");
        // No case at all: the kind has no verdict and no row, and the goods are left out with their reason.
        Assert.Equal((0, 0), (board.Cases, board.Kinds.Count));
        Assert.Equal([new GoneLeftOutDto(GoneReason.CannotTell, 20)], board.LeftOut);
    }

    [Fact]
    public async Task A_product_case_that_waits_for_its_cohort_says_from_when_it_counts()
    {
        await CohortAsync();
        Today(D(1, 5)); // 14 days after it went, but its cohort is judged from 13 Jan
        var product = await _app.GetAsync<ProductGoneDto>($"/shops/products/{await ProductOfAsync(Id(1))}/gone");
        var only = Assert.Single(product.Cases);
        Assert.Equal(((GoneReason?)null, (DateOnly?)D(1, 13)), (only.LeftOut, only.CountsFrom));
        Today(D(1, 13));
        only = Assert.Single((await _app.GetAsync<ProductGoneDto>($"/shops/products/{await ProductOfAsync(Id(1))}/gone")).Cases);
        Assert.Null(only.CountsFrom);
    }

    /// <summary>
    /// Goods first seen before the period are not loaded, so one of them that disappeared in it must not be a case either: only the gone ones of its days
    /// would be counted, never those that stayed.
    /// </summary>
    [Fact]
    public async Task A_good_first_seen_before_the_period_that_disappeared_in_it_is_no_case()
    {
        var today = new DateOnly(2027, 7, 10);
        await using (var db = _app.Db())
        {
            await RoundsAsync(db, List, today.AddDays(-200), 3, 67);
            await ReadAsync(db, today.AddDays(-130), List, Good(1));
            await ReadAsync(db, today.AddDays(-122), List, Good(1));
            await MarkAsync(db, today.AddDays(-120), Id(1));
        }
        Today(today);
        var board = await BoardAsync();
        Assert.Equal((0, 0), (board.Cases, board.Within));
    }

    /// <summary>The shop dropped one card of a product but still offers it under another: that card did not disappear, so it is left out.</summary>
    [Fact]
    public async Task A_card_the_shop_offers_again_under_another_number_is_left_out()
    {
        await CohortAsync();
        await using (var db = _app.Db())
            await ReadAsync(db, D(12, 20), List, Good(1) with { ExternalId = "again-1" });
        Today(D(1, 13));
        var board = await BoardAsync();
        Assert.Equal((19, 9), (board.Cases, board.Within));
        Assert.Contains(new GoneLeftOutDto(GoneReason.Relisted, 1), board.LeftOut);
        var product = await _app.GetAsync<ProductGoneDto>($"/shops/products/{await ProductOfAsync(Id(1))}/gone");
        Assert.Equal(GoneReason.Relisted, Assert.Single(product.Cases).LeftOut);
    }

    [Fact]
    public async Task Nineteen_cases_are_not_enough()
    {
        await CohortAsync(goods: 19);
        Today(D(1, 13));
        var milk = Assert.Single((await BoardAsync()).Kinds);
        Assert.Equal((GoneVerdict.NotEnough, 19, new GoneShareDto(10, 19)), (milk.Verdict, milk.Cohort, milk.Within14));
    }

    [Fact]
    public async Task Wrong_choices_are_refused_and_an_unknown_product_is_not_found()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/dashboards/gone?window=7")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/dashboards/gone?kind=nothing-like-it")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/dashboards/gone?shop=nothing-like-it")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(HttpMethod.Get, "/shops/products/99999/gone")).StatusCode);
        var answer = await _app.SendAsync(HttpMethod.Get, "/dashboards/gone");
        Assert.True(answer.IsSuccessStatusCode, string.Join(" || ", _app.Logs.Where(l => l.Contains("xception")).Take(3)));
        var empty = await BoardAsync();
        Assert.Equal((0, (DateOnly?)null, 0), (empty.Cases, empty.TooEarlyFrom, empty.Kinds.Count));
    }

    private async Task<long> ProductOfAsync(string externalId)
    {
        await using var db = _app.Db();
        return await db.ShopItems.Where(i => i.ExternalId == externalId).Select(i => i.ProductId).SingleAsync();
    }
}
