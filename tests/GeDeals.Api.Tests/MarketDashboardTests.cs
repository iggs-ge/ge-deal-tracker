using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

// The market of version 0.12 (docs/PLAN_0.12.md, sections 9 and 15.2): the job Changes, the price index per kind, and their dashboards.

/// <summary>One price period of a made-up item.</summary>
public sealed record Period(decimal Price, DateOnly First, DateOnly Last, bool Reduced = false, decimal? Old = null, PriceFor PriceFor = PriceFor.Piece,
    ShopCondition Condition = ShopCondition.New, string Currency = ShopMoney.Gel, bool From = false, short GapDays = 1);

/// <summary>Items of shops with their periods, stored as rows, in the order of their days, so that ids grow with time as they do in the app.</summary>
internal sealed class MarketSeed(Func<AppDbContext> context)
{
    private static int _next;

    public static DateTimeOffset At(DateOnly day, int hour = 12) => ShopData.At(day, hour);

    /// <summary>Codes of seeded shops, so that items can be in several shops.</summary>
    public async Task<string[]> ShopsAsync()
    {
        await using var db = context();
        await ShopData.AddShopsAsync(db);
        return await db.Shops.OrderBy(s => s.Code).Select(s => s.Code).Take(4).ToArrayAsync();
    }

    /// <summary>A product of its own, or one given.</summary>
    public async Task<(long Item, long Product)> ItemAsync(string kind, string shop, Period[] periods, string readOn = "test-site", long? product = null)
    {
        await using var db = context();
        var last = periods[^1];
        var item = new ShopItem
        {
            ShopCode = shop, ReadOn = readOn, ExternalId = $"x{Interlocked.Increment(ref _next)}", Title = $"Thing {_next}", KindCode = kind, Price = last.Price, PriceFor = last.PriceFor,
            Condition = last.Condition, FirstSeenAt = At(periods[0].First), SeenAt = At(last.Last), SeenOn = last.Last, RoundSeenAt = At(last.Last),
        };
        if (product is { } id)
            item.ProductId = id;
        else
            item.Product = new ShopProduct { KindCode = kind, Brand = "Brand", CreatedAt = At(periods[0].First) };
        db.ShopItems.Add(item);
        await db.SaveChangesAsync();
        foreach (var p in periods)
        {
            db.ShopPrices.Add(new ShopPrice
            {
                ItemId = item.Id, Price = p.Price, PriceFor = p.PriceFor, OldPrice = p.Old, Reduced = p.Reduced, FirstSeenAt = At(p.First), LastSeenAt = At(p.Last),
                LookDays = p.Last.DayNumber - p.First.DayNumber + 1, GapDays = p.GapDays, Currency = p.Currency, PriceFrom = p.From, Condition = p.Condition,
            });
            await db.SaveChangesAsync();
        }
        return (item.Id, item.ProductId);
    }
}

/// <summary>The job Changes (docs/PLAN_0.12.md, sections 9.1 and 15.2, PriceChangesTests).</summary>
public class PriceChangesTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private static readonly DateOnly D1 = new(2026, 12, 1), D5 = new(2026, 12, 5), D6 = new(2026, 12, 6), D8 = new(2026, 12, 8);
    private static readonly DateTimeOffset Now = MarketSeed.At(D8, 14);
    private MarketSeed Seed => new(Db);

    private static Period P(decimal price, DateOnly first, DateOnly last) => new(price, first, last);

    private async Task<(int Added, long Mark)> RunAsync(long? mark = null)
    {
        await using var db = Db();
        return await PriceChanges.FindAsync(db, mark, Now, default);
    }

    private async Task<List<PriceChange>> ChangesAsync()
    {
        await using var db = Db();
        return await db.PriceChanges.AsNoTracking().OrderBy(c => c.ItemId).ToListAsync();
    }

    [Fact]
    public async Task One_row_per_like_change_in_lari_and_never_for_unlike_from_typed_or_other_money()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var seed = Seed;
        var item1 = (await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(90, D6, D8)])).Item;
        var item2 = (await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(150, D6, D8)])).Item;
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), new(120, D6, D8, PriceFor: PriceFor.Kg)]);
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), new(80, D6, D8, Condition: ShopCondition.Used)]);
        await seed.ItemAsync("phones", shop, [new(100, D1, D5, From: true), new(80, D6, D8, From: true)]);
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(80, D6, D8)], readOn: ShopItem.Typed);
        await seed.ItemAsync("phones", shop, [new(100, D1, D5, Currency: "USD"), new(80, D6, D8, Currency: "USD")]);

        Assert.Equal(2, (await RunAsync()).Added);
        var changes = await ChangesAsync();
        Assert.Equal([item1, item2], changes.Select(c => c.ItemId));
        var drop = changes[0];
        Assert.Equal((100m, 90m, -10m, -10m, D5, D6, false), (drop.OldPrice, drop.NewPrice, drop.ChangeGel, drop.ChangePct, drop.OldLastDay, drop.NewFirstDay, drop.CheckFirst));
        Assert.Equal((50m, 50m, true), (changes[1].ChangeGel, changes[1].ChangePct, changes[1].CheckFirst));
        Assert.All(changes, c => Assert.Equal(Now, c.WrittenAt));
    }

    [Fact]
    public async Task A_shop_offer_starting_or_ending_is_marked_and_a_rise_to_another_price_is_a_plain_change()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var seed = Seed;
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), new(90, D6, D8, Reduced: true, Old: 100)]);
        await seed.ItemAsync("phones", shop, [new(90, D1, D5, Reduced: true, Old: 100), P(100, D6, D8)]);
        await seed.ItemAsync("phones", shop, [new(90, D1, D5, Reduced: true, Old: 100), P(95, D6, D8)]);

        await RunAsync();
        Assert.Equal([(true, false), (false, true), (false, false)], (await ChangesAsync()).Select(c => (c.OfferStarted, c.OfferEnded)));
    }

    [Fact]
    public async Task A_reduced_period_with_no_old_price_gives_a_plain_change()
    {
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [new(90, D1, D5, Reduced: true, Old: null), P(95, D6, D8)]);

        Assert.Equal(1, (await RunAsync()).Added);
        Assert.Equal([(false, false)], (await ChangesAsync()).Select(c => (c.OfferStarted, c.OfferEnded)));
    }

    [Fact]
    public async Task Running_again_adds_nothing_and_the_mark_moves_also_when_nothing_was_found()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var seed = Seed;
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(90, D6, D8)]);
        var (added, mark) = await RunAsync();
        Assert.Equal(1, added);
        Assert.Equal((0, mark), await RunAsync(mark));
        Assert.Equal(0, (await RunAsync()).Added); // after a start: from the highest new period in the table, and a conflict adds nothing

        await seed.ItemAsync("phones", shop, [P(70, D1, D8)]); // one period: no change, but read
        var (none, moved) = await RunAsync(mark);
        Assert.Equal(0, none);
        Assert.True(moved > mark);

        // Rows at or below the mark are never read again by that run.
        await using (var db = Db())
            await db.PriceChanges.ExecuteDeleteAsync();
        Assert.Equal(0, (await RunAsync(moved)).Added);
        Assert.Equal(1, (await RunAsync()).Added); // after a start with an empty table: from the beginning
    }

    [Fact]
    public async Task The_first_run_writes_all_638_changes_and_old_tables_keep_their_content()
    {
        var shops = await Seed.ShopsAsync();
        await using (var db = Db())
        {
            var items = Enumerable.Range(0, 638).Select(i => new ShopItem
            {
                ShopCode = shops[i % shops.Length], ReadOn = "test-site", ExternalId = $"bulk{i}", Title = $"Bulk {i}", KindCode = "phones", Price = 100 + i % 7,
                FirstSeenAt = MarketSeed.At(D1), SeenAt = MarketSeed.At(D8), SeenOn = D8, Product = new ShopProduct { KindCode = "phones", CreatedAt = MarketSeed.At(D1) },
            }).ToList();
            db.ShopItems.AddRange(items);
            await db.SaveChangesAsync();
            db.ShopPrices.AddRange(items.Select(i => new ShopPrice { ItemId = i.Id, Price = 120, FirstSeenAt = MarketSeed.At(D1), LastSeenAt = MarketSeed.At(D5), LookDays = 5, GapDays = 1 }));
            await db.SaveChangesAsync();
            db.ShopPrices.AddRange(items.Select(i => new ShopPrice { ItemId = i.Id, Price = i.Price, FirstSeenAt = MarketSeed.At(D6), LastSeenAt = MarketSeed.At(D8), LookDays = 3, GapDays = 1 }));
            await db.SaveChangesAsync();
        }
        var before = await SnapshotAsync();
        Assert.Equal(638, (await RunAsync()).Added);
        Assert.Equal(before, await SnapshotAsync());
    }

    private async Task<string> SnapshotAsync()
    {
        await using var db = Db();
        var prices = await db.ShopPrices.AsNoTracking().OrderBy(p => p.Id).Select(p => new { p.Id, p.ItemId, p.Price, p.FirstSeenAt, p.LastSeenAt, p.Reduced }).ToListAsync();
        var items = await db.ShopItems.AsNoTracking().OrderBy(i => i.Id).Select(i => new { i.Id, i.Price, i.SeenAt, i.ProductId }).ToListAsync();
        return string.Join(";", prices) + "|" + string.Join(";", items);
    }

    /// <summary>
    /// A reading holds the advisory lock until it commits, so ids become visible in the order they were given. What it has not committed is not seen
    /// by a run and is found by the next; a second reading waits for the lock, so its ids are higher (docs/PLAN_0.12.md, section 9.1).
    /// </summary>
    [Fact]
    public async Task A_change_not_committed_yet_is_found_by_the_next_run_and_a_second_reading_waits_for_the_lock()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var seed = Seed;
        var (item, _) = await seed.ItemAsync("phones", shop, [P(100, D1, D5)]);
        var (other, _) = await seed.ItemAsync("phones", shop, [P(200, D1, D5)]);
        var (_, mark) = await RunAsync();

        await using var reading = Db();
        await using var transaction = await ShopIngestor.BeginAsync(reading, default);
        var first = new ShopPrice { ItemId = item, Price = 90, FirstSeenAt = MarketSeed.At(D6), LastSeenAt = MarketSeed.At(D6), LookDays = 1, GapDays = 1 };
        reading.ShopPrices.Add(first);
        await reading.SaveChangesAsync();

        var (added, seen) = await RunAsync(mark);
        Assert.Equal((0, mark), (added, seen));

        await using var second = Db();
        var waiting = Task.Run(async () =>
        {
            await using var t = await ShopIngestor.BeginAsync(second, default);
            var next = new ShopPrice { ItemId = other, Price = 180, FirstSeenAt = MarketSeed.At(D6), LastSeenAt = MarketSeed.At(D6), LookDays = 1, GapDays = 1 };
            second.ShopPrices.Add(next);
            await second.SaveChangesAsync();
            await t!.CommitAsync();
            return next.Id;
        });
        await Task.Delay(500);
        Assert.False(waiting.IsCompleted);
        await transaction!.CommitAsync();
        Assert.True(await waiting > first.Id);

        Assert.Equal(2, (await RunAsync(seen)).Added);
    }

    [Fact]
    public async Task Deleting_the_prices_of_a_site_or_a_typed_price_deletes_its_changes()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var seed = Seed;
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(90, D6, D8)], readOn: "gone-site");
        await seed.ItemAsync("phones", shop, [P(100, D1, D5), P(80, D6, D8)]);
        await RunAsync();
        await using (var db = Db())
        {
            // As ShopLooker deletes a site, and ShopIngestor a typed price.
            await db.ShopPrices.Where(p => p.Item!.ReadOn == "gone-site").ExecuteDeleteAsync();
            await db.ShopItems.Where(i => i.ReadOn == "gone-site").ExecuteDeleteAsync();
        }
        Assert.Equal([-20m], (await ChangesAsync()).Select(c => c.ChangeGel));
    }
}

/// <summary>The math of the price index (docs/PLAN_0.12.md, sections 9.2 and 15.2, KindIndexTests).</summary>
public class KindIndexTests
{
    private static readonly string[] Shops = ["a", "b", "c"];

    /// <summary>One item per product, the products spread over 3 shops.</summary>
    private static List<IndexPrice> Week(int products, Func<int, decimal> price, int firstProduct = 1) =>
        [.. Enumerable.Range(firstProduct, products).Select(i => new IndexPrice(i, i, Shops[i % 3], price(i)))];

    [Fact]
    public void Every_price_times_0_9_gives_a_link_of_0_9_and_an_index_of_90()
    {
        var before = Week(20, i => 10 + i);
        var step = KindIndex.Next(100, before, Week(20, i => (10 + i) * 0.9m));
        Assert.Equal((0.9m, 90m, 20, 20, 3, null), (step.Link, step.Index, step.Products, step.Items, step.Shops, step.Gap));
        Assert.Equal(-10m, step.MedianChangePct);
    }

    [Fact]
    public void A_new_expensive_product_does_not_move_it()
    {
        var after = Week(20, i => (10 + i) * 0.9m);
        after.Add(new IndexPrice(99, 99, "a", 5000));
        Assert.Equal(90m, KindIndex.Next(100, Week(20, i => 10 + i), after).Index);
    }

    [Fact]
    public void A_ratio_beyond_two_is_left_out_and_counted()
    {
        var after = Week(20, i => (10 + i) * 0.9m);
        after.Add(new IndexPrice(21, 21, "a", 25));
        var step = KindIndex.Next(100, [.. Week(20, i => 10 + i), new IndexPrice(21, 21, "a", 10)], after);
        Assert.Equal((90m, 1, 20), (step.Index, step.LeftOut, step.Products));
    }

    [Fact]
    public void With_19_products_there_is_no_link_but_a_gap()
    {
        var step = KindIndex.Next(100, Week(19, i => 10), Week(19, i => 9));
        Assert.Equal((null, null, IndexGap.TooFew, 19), (step.Link, step.Index, step.Gap, step.Products));
        Assert.Equal(IndexGap.TooFew, KindIndex.Next(100, Week(30, i => 10).Where(p => p.ShopCode != "c").ToList(), Week(30, i => 9)).Gap); // 2 shops
    }

    [Fact]
    public void A_product_counts_once_with_the_geometric_mean_of_its_items()
    {
        var before = Week(20, i => 10).Select(p => p.ProductId == 1 ? p with { Price = 100 } : p).Append(new IndexPrice(1001, 1, "b", 100)).ToList();
        var after = Week(20, i => 10).Select(p => p.ProductId == 1 ? p with { Price = 81 } : p).Append(new IndexPrice(1001, 1, "b", 100)).ToList();
        var step = KindIndex.Next(100, before, after);
        // Product 1: sqrt(0.81 × 1.0) = 0.9; 19 products at 1.0: the link is 0.9^(1/20).
        Assert.Equal(Math.Round((decimal)Math.Pow(0.9, 1.0 / 20), 6), step.Link);
        Assert.Equal((21, 20), (step.Items, step.Products));
    }

    [Fact]
    public void After_a_gap_the_next_good_week_starts_a_new_chain_at_100_and_the_first_week_is_its_base()
    {
        Assert.Equal((100m, null), (KindIndex.Base(Week(20, i => 10)).Index, KindIndex.Base(Week(20, i => 10)).Gap));
        Assert.Equal(IndexGap.TooFew, KindIndex.Base(Week(19, i => 10)).Gap);
        var step = KindIndex.Next(null, Week(20, i => 10), Week(20, i => 9));
        Assert.Equal((0.9m, 100m), (step.Link, step.Index));
    }

    [Fact]
    public void A_week_takes_the_latest_period_that_overlaps_it_and_never_one_that_ended_before()
    {
        var monday = new DateOnly(2026, 12, 7);
        IndexPeriod Of(long id, long item, decimal price, DateOnly first, DateOnly last) => new(id, item, item, "phones", "a", price, first, last);
        var week = KindIndex.WeekOf([
            Of(1, 1, 100, monday.AddDays(-10), monday.AddDays(2)), Of(2, 1, 90, monday.AddDays(3), monday.AddDays(9)),
            Of(3, 2, 50, monday.AddDays(-10), monday.AddDays(-1)),
        ], monday);
        Assert.Equal([new IndexPrice(1, 1, "a", 90)], week["phones"]);
    }

    [Theory]
    [InlineData("2026-12-14T01:59:00Z", "2026-11-30")] // Monday 05:59 in Tbilisi: the week of 7 Dec waits
    [InlineData("2026-12-14T02:00:00Z", "2026-12-07")] // Monday 06:00
    [InlineData("2026-12-20T19:00:00Z", "2026-12-07")] // Sunday 23:00: the week of 14 Dec is not over
    [InlineData("2026-12-22T06:00:00Z", "2026-12-14")] // Tuesday
    public void A_week_may_be_written_from_the_Monday_06_00_after_it(string now, string week) =>
        Assert.Equal(DateOnly.Parse(week), KindIndex.Writable(DateTimeOffset.Parse(now)));
}

/// <summary>The job KindIndex on a database (docs/PLAN_0.12.md, sections 9.2 and 15.2, KindIndexJobTests).</summary>
public class KindIndexJobTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private static readonly DateOnly Dec7 = new(2026, 12, 7), Dec14 = new(2026, 12, 14), Dec21 = new(2026, 12, 21);

    /// <summary>21 phones in 3 shops: 100 ₾ in the week of 7 Dec, 90 ₾ in that of 14 Dec, 81 ₾ in that of 21 Dec.</summary>
    private async Task SeedAsync()
    {
        await using (var db = Db())
            await db.Database.ExecuteSqlRawAsync("truncate kind_index_weeks");
        var seed = new MarketSeed(Db);
        var shops = await seed.ShopsAsync();
        for (var i = 0; i < 21; i++)
            await seed.ItemAsync("phones", shops[i % 3], [new(100, Dec7, Dec7.AddDays(6)), new(90, Dec14, Dec14.AddDays(6)), new(81, Dec21, Dec21.AddDays(6))]);
    }

    private async Task<int> WriteAsync(DateTimeOffset now)
    {
        await using var db = Db();
        return await KindIndex.WriteAsync(db, now, default);
    }

    private async Task<List<KindIndexWeek>> WeeksAsync()
    {
        await using var db = Db();
        return await db.KindIndexWeeks.AsNoTracking().Where(w => w.KindCode == "phones").OrderBy(w => w.Week).ToListAsync();
    }

    /// <summary>Hours of Tbilisi.</summary>
    private static DateTimeOffset At(DateOnly day, int hour) => MarketSeed.At(day, hour);

    [Fact]
    public async Task Each_full_week_is_written_once_and_later_reads_do_not_change_it()
    {
        await SeedAsync();
        Assert.Equal(1, await WriteAsync(At(Dec14, 7)));
        Assert.Equal(0, await WriteAsync(At(Dec14, 8)));
        var first = await WeeksAsync();
        Assert.Equal([(Dec7, 100m, (decimal?)null, 21, 3)], first.Select(w => (w.Week, w.IndexValue!.Value, w.Link, w.MatchedProducts, w.Shops)));

        await using (var db = Db()) // a later read of that week
            await db.ShopPrices.Where(p => p.Price == 100).ExecuteUpdateAsync(s => s.SetProperty(p => p.Price, 120m));
        Assert.Equal(0, await WriteAsync(At(Dec14, 9)));
        Assert.Equal(100m, (await WeeksAsync()).Single().IndexValue);
        Assert.Equal(At(Dec14, 7), (await WeeksAsync()).Single().WrittenAt);
    }

    [Fact]
    public async Task With_the_app_off_on_Monday_the_week_is_written_on_Tuesday_chained_on_the_one_before()
    {
        await SeedAsync();
        await WriteAsync(At(Dec14, 7));
        Assert.Equal(1, await WriteAsync(At(Dec21.AddDays(1), 10)));
        Assert.Equal([100m, 90m], (await WeeksAsync()).Select(w => w.IndexValue!.Value));
    }

    [Fact]
    public async Task Two_missed_weeks_are_both_written_oldest_first()
    {
        await SeedAsync();
        Assert.Equal(3, await WriteAsync(At(Dec21.AddDays(8), 10)));
        var weeks = await WeeksAsync();
        Assert.Equal([(Dec7, 100m), (Dec14, 90m), (Dec21, 81m)], weeks.Select(w => (w.Week, w.IndexValue!.Value)));
        Assert.Equal([null, 0.9m, 0.9m], weeks.Select(w => w.Link));
    }

    [Fact]
    public async Task Nothing_is_due_on_Sunday_or_before_Monday_06_00()
    {
        await SeedAsync();
        await using var db = Db();
        Assert.Null(await KindIndex.MissingFromAsync(db, At(Dec14.AddDays(-1), 23), default));
        Assert.Null(await KindIndex.MissingFromAsync(db, At(Dec14, 5), default));
        Assert.Equal(Dec7, await KindIndex.MissingFromAsync(db, At(Dec14, 6), default));
    }

    [Fact]
    public async Task A_period_with_a_gap_over_7_days_is_not_used()
    {
        await SeedAsync();
        await using (var db = Db())
            await db.ShopPrices.Where(p => p.Price == 90).Take(2).ExecuteUpdateAsync(s => s.SetProperty(p => p.GapDays, (short)9));
        await WriteAsync(At(Dec21, 7));
        Assert.Equal(19, (await WeeksAsync())[1].MatchedProducts);
        Assert.Equal(IndexGap.TooFew, (await WeeksAsync())[1].Gap);
    }
}

/// <summary>GET /dashboards/changes and /dashboards/kinds (docs/PLAN_0.12.md, sections 9 and 15.2, DashboardChangesTests).</summary>
public class DashboardChangesTests : IAsyncLifetime
{
    private readonly ApiFactory _app = new();
    /// <summary>The clock of the app, moved to 8 Dec 2026, 22:00 in Tbilisi.</summary>
    private static readonly DateOnly Today = new(2026, 12, 8);

    public async Task InitializeAsync()
    {
        await ((IAsyncLifetime)_app).InitializeAsync();
        _app.Clock.Advance(TimeSpan.FromDays(6));
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private MarketSeed Seed => new(_app.Db);
    private static DateOnly Day(int dec) => new(2026, 12, dec);
    private static Period P(decimal price, int first, int last) => new(price, Day(first), Day(last));

    private async Task RunAsync()
    {
        await using var db = _app.Db();
        await PriceChanges.FindAsync(db, null, _app.Clock.GetUtcNow(), default);
    }

    private Task<DashboardChangesDto> ChangesAsync(string query = "") => _app.GetAsync<DashboardChangesDto>("/dashboards/changes" + query);

    [Fact]
    public async Task A_net_row_per_item_with_its_days_and_the_count_of_its_changes()
    {
        var shop = (await Seed.ShopsAsync())[0];
        // Item 8: 100 → 90 on 3 Dec, 90 → 95 on 6 Dec.
        var (item, product) = await Seed.ItemAsync("phones", shop, [P(100, 1, 2), P(90, 3, 5), P(95, 6, 8)]);
        await RunAsync();

        var answer = await ChangesAsync("?days=7");
        var row = Assert.Single(answer.Rows);
        Assert.Equal(item, row.ItemId);
        Assert.Equal((product, 100m, Day(2), 95m, Day(6), -5m, -5m, 2, false), (row.ProductId, row.Was, row.WasLastDay, row.Now, row.NowFirstDay, row.ChangeGel, row.ChangePct, row.Count, row.CheckFirst));
        Assert.Equal((1, 1, 0, -5m, 0, 0, 0), (answer.Totals.Changes, answer.Totals.Down, answer.Totals.Up, answer.Totals.MedianPct, answer.Totals.CheckFirst, answer.Totals.Offers, answer.Totals.NotCurrent));
        Assert.Equal((Day(1), (DateOnly?)null), (answer.From, answer.FullFrom));
        Assert.Equal(["phones"], answer.Drops.Select(r => r.KindCode));
        Assert.Empty(answer.Rises);
        Assert.Equal(MarketSeed.At(Day(8)), row.NowSeenAt);
    }

    [Fact]
    public async Task Thirty_days_with_history_since_4_Dec_is_full_from_3_Jan()
    {
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 4, 5), P(90, 6, 8)]);
        await RunAsync();
        var answer = await ChangesAsync("?days=30");
        Assert.Equal((Day(4), new DateOnly(2027, 1, 3)), (answer.HistorySince, answer.FullFrom));
        Assert.Single(answer.Rows);
    }

    [Fact]
    public async Task A_kind_keeps_only_its_items_and_follows_a_new_kind_of_the_product()
    {
        var shop = (await Seed.ShopsAsync())[0];
        var (_, phone) = await Seed.ItemAsync("phones", shop, [P(100, 1, 5), P(90, 6, 8)]);
        await Seed.ItemAsync("laptops", shop, [P(1000, 1, 5), P(900, 6, 8)]);
        await RunAsync();
        Assert.Equal(["phones"], (await ChangesAsync("?kind=phones")).Rows.Select(r => r.KindCode));
        await using (var db = _app.Db())
            await db.ShopProducts.Where(p => p.Id == phone).ExecuteUpdateAsync(s => s.SetProperty(p => p.KindCode, "laptops"));
        Assert.Empty((await ChangesAsync("?kind=phones")).Rows);
        Assert.Equal(2, (await ChangesAsync("?kind=laptops")).Rows.Count);
    }

    [Fact]
    public async Task An_item_whose_newest_price_is_older_than_7_days_is_counted_not_listed()
    {
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 1, 1), P(90, 2, 2)]); // last seen 6 days ago: current
        await Seed.ItemAsync("phones", shop, [new(100, Day(1).AddDays(-20), Day(1).AddDays(-3)), new(90, Day(1).AddDays(-2), Day(1).AddDays(-1))]); // 8 days old
        await RunAsync();
        var answer = await ChangesAsync("?days=30");
        Assert.Equal((1, 1), (answer.Rows.Count, answer.Totals.NotCurrent));
    }

    [Fact]
    public async Task Pages_of_20_and_the_order_by_lari_or_percent()
    {
        var shop = (await Seed.ShopsAsync())[0];
        for (var i = 1; i <= 45; i++)
            await Seed.ItemAsync("phones", shop, [P(100 * i, 1, 5), P(100 * i - i * (i % 2 == 0 ? 5 : 1), 6, 8)]);
        await RunAsync();
        var first = await ChangesAsync();
        Assert.Equal((3, 20, 1), (first.Pages, first.Rows.Count, first.Page));
        Assert.Equal(5, (await ChangesAsync("?page=3")).Rows.Count);
        Assert.All(first.Rows.Take(5), r => Assert.Equal(-5m, r.ChangePct)); // by percent first
        var byGel = await ChangesAsync("?direction=down&order=gel");
        Assert.Equal(byGel.Rows.Select(r => Math.Abs(r.ChangeGel)).OrderDescending(), byGel.Rows.Select(r => Math.Abs(r.ChangeGel)));
        Assert.Equal(220m, -byGel.Rows[0].ChangeGel); // 44 × 5
        Assert.Equal(10, byGel.Drops.Count);
        Assert.Empty((await ChangesAsync("?direction=up")).Rows);
    }

    [Fact]
    public async Task Shop_offers_are_left_out_counted_apart_and_shown_with_their_flags_when_asked_for()
    {
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 1, 5), new(90, Day(6), Day(8), Reduced: true, Old: 100)]);
        await Seed.ItemAsync("phones", shop, [new(90, Day(1), Day(5), Reduced: true, Old: 100), P(100, 6, 8)]);
        await Seed.ItemAsync("phones", shop, [P(100, 1, 5), P(80, 6, 8)]);
        // A net row of two changes takes the flags of its last one: 100 → 95 (plain), 95 → 90 (offer starts).
        await Seed.ItemAsync("phones", shop, [P(100, 1, 3), P(95, 4, 5), new(90, Day(6), Day(8), Reduced: true, Old: 100)]);
        await RunAsync();

        var plain = await ChangesAsync();
        Assert.Equal((1, 1, 0, -20m, 3), (plain.Totals.Changes, plain.Totals.Down, plain.Totals.Up, plain.Totals.MedianPct, plain.Totals.Offers));
        Assert.Equal([-20m], plain.Rows.Select(r => r.ChangeGel));
        var all = await ChangesAsync("?offers=true");
        Assert.Equal(4, all.Rows.Count);
        Assert.Equal(2, all.Rows.Count(r => r.OfferStarted));
        Assert.Single(all.Rows, r => r.OfferEnded);
        Assert.Equal(2, all.Rows.Single(r => r.OfferStarted && r.Count == 2).Count);

        var kinds = await _app.GetAsync<List<ChangeKindDto>>("/dashboards/changes/kinds?days=7");
        Assert.Equal([("phones", 1, 1, 0, 3)], kinds.Select(k => (k.Code, k.Changes, k.Down, k.Up, k.Offers)));
    }

    [Fact]
    public async Task Changes_to_check_first_are_hidden_until_asked_for()
    {
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 1, 5), P(150, 6, 8)]);
        await Seed.ItemAsync("phones", shop, [P(100, 1, 5), P(110, 6, 8)]);
        await RunAsync();
        var plain = await ChangesAsync();
        Assert.Equal((1, 1), (plain.Rows.Count, plain.Totals.CheckFirst));
        var all = await ChangesAsync("?checkFirst=true");
        Assert.Equal([true, false], all.Rows.Select(r => r.CheckFirst));
    }

    [Fact]
    public async Task As_of_is_the_last_run_then_the_newest_row_then_null()
    {
        Assert.Null((await ChangesAsync()).AsOf);
        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 1, 5), P(90, 6, 8)]);
        await RunAsync();
        Assert.Equal(_app.Clock.GetUtcNow(), (await ChangesAsync()).AsOf); // before the first run of the job after a start: the newest row
        var later = _app.Clock.GetUtcNow().AddMinutes(40);
        _app.Queue.ChangesAsOf = later;
        Assert.Equal(later, (await ChangesAsync()).AsOf);
        Assert.Equal(later, (await _app.GetAsync<DashboardTodayDto>("/dashboards/today")).Changes.AsOf);
    }

    [Theory]
    [InlineData("/dashboards/changes?days=3", "days")]
    [InlineData("/dashboards/changes?kind=nothing", "kind")]
    [InlineData("/dashboards/changes?direction=sideways", "direction")]
    [InlineData("/dashboards/changes?order=name", "order")]
    [InlineData("/dashboards/changes?page=0", "page")]
    [InlineData("/dashboards/kinds?kinds=phones,laptops,tvs,tires", "kinds")]
    [InlineData("/dashboards/kinds?kinds=nothing", "kinds")]
    [InlineData("/dashboards/kinds?weeks=10", "weeks")]
    public async Task Wrong_input_is_refused_with_its_field(string path, string field)
    {
        var response = await _app.CreateClient().GetAsync("/api" + path);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_index_of_kinds_gives_its_weeks_with_the_day_they_were_written_and_the_list_puts_the_named_kinds_first()
    {
        var empty = await _app.GetAsync<DashboardKindsDto>("/dashboards/kinds");
        Assert.Equal((null, null, new DateOnly(2026, 11, 30), "phones", (DateOnly?)null), (empty.HistorySince, empty.FirstLinkOn, empty.LastFullWeek, empty.Kinds.Single().Code, empty.LastWrittenWeek));
        Assert.Empty(empty.Kinds[0].Weeks);

        var shop = (await Seed.ShopsAsync())[0];
        await Seed.ItemAsync("phones", shop, [P(100, 4, 8)]);
        var written = _app.Clock.GetUtcNow();
        await _app.SaveAsync(
            new KindIndexWeek { KindCode = "phones", Week = new(2026, 11, 23), IndexValue = 100, MatchedProducts = 25, MatchedItems = 30, Shops = 4, WrittenAt = written },
            new KindIndexWeek { KindCode = "phones", Week = new(2026, 11, 30), Gap = IndexGap.TooFew, MatchedProducts = 12, MatchedItems = 12, Shops = 2, WrittenAt = written },
            new KindIndexWeek { KindCode = "perfume", Week = new(2026, 11, 30), Link = 0.98m, IndexValue = 98, MatchedProducts = 40, MatchedItems = 44, Shops = 5, WrittenAt = written });

        var answer = await _app.GetAsync<DashboardKindsDto>("/dashboards/kinds?kinds=phones,perfume&weeks=12");
        Assert.Equal((Day(4), new DateOnly(2026, 12, 21)), (answer.HistorySince, answer.FirstLinkOn));
        Assert.Equal(["phones", "perfume"], answer.Kinds.Select(k => k.Code));
        Assert.Equal([(100m, (IndexGap?)null), (null, IndexGap.TooFew)], answer.Kinds[0].Weeks.Select(w => (w.Index, w.Gap)));
        Assert.Equal(written, answer.Kinds[0].Weeks[0].WrittenAt);
        // The newest week written for any kind, also one not chosen: a chosen kind without prices has no row that week.
        Assert.Equal(new DateOnly(2026, 11, 30), (await _app.GetAsync<DashboardKindsDto>("/dashboards/kinds?kinds=tires")).LastWrittenWeek);

        var list = await _app.GetAsync<List<IndexKindDto>>("/dashboards/kinds/list");
        Assert.Equal(["phones", "laptops", "tires", "tvs", "perfume"], list.Select(k => k.Code));
        Assert.Equal([(12, false), (40, true)], list.Where(k => k.Code is "phones" or "perfume").Select(k => (k.ProductsLastWeek, k.Enough)));
        // The change of the last written week, for the table of all kinds (perfume, phones, tvs): a link of 0.98 is -2%; a gap has none, nor a kind with no row.
        Assert.Equal([((decimal?)-2m, (DateOnly?)new DateOnly(2026, 11, 30)), (null, new DateOnly(2026, 11, 30)), (null, null)],
            list.Where(k => k.Code is "phones" or "perfume" or "tvs").OrderBy(k => k.Code == "tvs").ThenBy(k => k.Code).Select(k => (k.ChangePct, k.Week)));
    }
}

/// <summary>Biggest changes asks /changes and /changes/kinds together: they share one load while it runs, never a finished one (technical review of 0.12).</summary>
public class NetsLoadsTests
{
    private static readonly (DateOnly, string?, DateOnly) Key = (new(2026, 12, 1), null, new(2026, 12, 8));

    [Fact]
    public async Task A_running_load_is_shared_and_a_finished_one_is_not()
    {
        var loads = new GeDeals.Api.Endpoints.NetsLoads();
        var gate = new TaskCompletionSource<List<GeDeals.Api.Endpoints.MarketDashboards.Net>>();
        var started = 0;
        Task<List<GeDeals.Api.Endpoints.MarketDashboards.Net>> Start() { started++; return gate.Task; }

        var (first, mine) = loads.Join(Key, Start);
        var (second, alsoMine) = loads.Join(Key, Start);
        Assert.Equal((true, false, 1), (mine, alsoMine, started));
        gate.SetResult([]);
        Assert.Same(await first, await second);

        var (third, thirdMine) = loads.Join(Key, () => { started++; return Task.FromResult(new List<GeDeals.Api.Endpoints.MarketDashboards.Net>()); });
        await third;
        Assert.Equal((true, 2), (thirdMine, started));
    }

    [Fact]
    public async Task Another_period_or_kind_is_another_load()
    {
        var loads = new GeDeals.Api.Endpoints.NetsLoads();
        var gate = new TaskCompletionSource<List<GeDeals.Api.Endpoints.MarketDashboards.Net>>();
        var (a, _) = loads.Join(Key, () => gate.Task);
        var (b, mine) = loads.Join((new(2026, 11, 8), null, new(2026, 12, 8)), () => Task.FromResult(new List<GeDeals.Api.Endpoints.MarketDashboards.Net>()));
        Assert.True(mine);
        Assert.NotSame(a, b);
        gate.SetResult([]);
        await a;
    }
}
