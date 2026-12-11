using System.Net;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// How ideas turned out (docs/PLAN_0.13.md, sections 6.2 to 6.6, IdeaMarksTests): marks as they are written down, judged after 7, 30 and 90 days on
/// asking prices, and the answers of /resell/ideas-results. The rules alone are in IdeaJudgeTests.
/// </summary>
public class IdeaMarksTests : IAsyncLifetime
{
    private const string Site = SourceCodes.Domino, Own = "2nabiji", Other = "europroduct";
    private static readonly DateOnly Dec12 = new(2026, 12, 12), Dec19 = new(2026, 12, 19);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static DateOnly D(int month, int day) => new(month == 1 ? 2027 : 2026, month, day);

    /// <summary>The clock of the app to noon in Tbilisi of that day. It only goes forward.</summary>
    private void Today(DateOnly day) => _app.Clock.Advance(ShopData.At(day) - _app.Clock.GetUtcNow());

    private static Task ReadAsync(AppDbContext db, DateOnly day, params ShopDraft[] drafts) => new ShopIngestor(db).ApplyAsync(Site, "test-list", drafts, ShopData.At(day), default);

    private async Task<T> MarksAsync<T>(Func<IIdeaMarkService, Task<T>> call)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<IIdeaMarkService>());
    }

    private static async Task<ShopItem> ItemAsync(AppDbContext db, string shop, int number) =>
        await db.ShopItems.AsNoTracking().SingleAsync(i => i.ExternalId == $"{shop}-milk-{number}");

    private static async Task<IdeaMark> MarkAsync(AppDbContext db, string kind, DateOnly day, string shop, int number, decimal price, decimal reference)
    {
        var item = await ItemAsync(db, shop, number);
        var mark = new IdeaMark { Kind = kind, Day = day, ItemId = item.Id, ProductId = item.ProductId, KindCode = item.KindCode, Price = price, Reference = reference, SourceCode = shop, WrittenAt = ShopData.At(day) };
        await IdeaMarkService.AddAsync(db, [mark], default);
        return mark;
    }

    private static async Task<Dictionary<long, string>> ResultsAsync(AppDbContext db, int after) =>
        await db.IdeaOutcomes.AsNoTracking().Where(o => o.AfterDays == after).ToDictionaryAsync(o => o.MarkId, o => o.Result);

    private Task<int> WriteAsync() => MarksAsync(m => m.WriteAsync(default));

    private async Task<List<IdeaMark>> MarksOfAsync(params string[] kinds)
    {
        await using var db = _app.Db();
        return await db.IdeaMarks.AsNoTracking().Where(m => kinds.Contains(m.Kind)).OrderBy(m => m.Day).ThenBy(m => m.Kind).ThenBy(m => m.Id).ToListAsync();
    }

    /// <summary>A LEGO set at Bricktest for 300 ₾, Kubetest asks 400 ₾, as pricechek.ge shows them (A of BudgetEndpointTests).</summary>
    private async Task LegoAsync()
    {
        static ShopDraft At(string shop, decimal price) => new($"1|{shop.ToLowerInvariant()}", "LEGO Icons 10311", price)
        {
            ShopName = shop, KindCode = "construction-sets", Place = ShopPlace.SeenOnPricechek, Condition = ShopCondition.New, Barcode = ShopData.RealBarcode(486100000001),
        };
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, [At("Bricktest", 300), At("Kubetest", 400)], _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
    }

    /// <summary>Costs 10 ₾ a piece, a fee of 5% and 5% to negotiate; the budget choices with the risk given.</summary>
    private async Task ChoicesAsync(NicheRisk risk)
    {
        CostItem[] costs =
            [new() { Name = "Transport", Type = CostType.Fixed, Value = 10 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }];
        foreach (var category in new[] { Categories.General, Categories.Electronics })
            await _app.SendAsync<CostProfileDto>(HttpMethod.Put, "/cost-profiles/" + category, new CostProfileInputDto(costs, 5, null));
        await _app.SendAsync<NicheChoices>(HttpMethod.Put, "/resell/niches/choices", new NicheChoices { Risk = risk, MostKindPct = 40, MostShopPct = 50 });
    }

    /// <summary>
    /// Careful sells for 5% less than the other shop asks (380 ₾), but the judge looks at what the other shops ask: so the mark keeps that asking price. A chance and
    /// a budget line of the same item and price are written again only after 14 days.
    /// </summary>
    [Fact]
    public async Task Chances_and_budget_lines_keep_the_asking_price_of_the_other_shop_and_come_again_after_14_days()
    {
        Today(Dec12);
        await ChoicesAsync(NicheRisk.Careful);
        await LegoAsync();
        await WriteAsync();
        var marks = await MarksOfAsync(IdeaKinds.Chance, IdeaKinds.Budget);
        Assert.Equal([(IdeaKinds.Budget, 300m, 400m), (IdeaKinds.Chance, 300m, 400m)], marks.Select(m => (m.Kind, m.Price!.Value, m.Reference!.Value)));
        // The compared-to price keeps when it was seen, so its age can be shown.
        Assert.All(marks, m => Assert.Equal(ShopData.At(Dec12), m.ReferenceSeenAt));

        // Unchanged, read again each day: nothing new until 14 days have passed.
        foreach (var day in new[] { 1, 13 })
        {
            Today(Dec12.AddDays(day));
            await LegoAsync();
            await WriteAsync();
            Assert.Equal(2, (await MarksOfAsync(IdeaKinds.Chance, IdeaKinds.Budget)).Count);
        }
        Today(Dec12.AddDays(14));
        await LegoAsync();
        await WriteAsync();
        // The price read again after 12 days without it is new again: the chance too.
        Assert.Equal([IdeaKinds.Budget, IdeaKinds.Chance, IdeaKinds.Budget, IdeaKinds.Chance], (await MarksOfAsync(IdeaKinds.Chance, IdeaKinds.Budget)).Select(m => m.Kind));
    }

    /// <summary>A held purchase is written down once with its advice, and again when the advice turns (here: its sell-by day passed) or after 14 days.</summary>
    [Fact]
    public async Task A_held_purchase_is_written_again_only_when_its_advice_turns()
    {
        await using var db = _app.Db();
        Today(Dec12);
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 200), ShopData.Milk(Other, 210));
        var product = (await ItemAsync(db, Own, 1)).ProductId;
        await _app.SaveAsync(new Flip
        {
            Title = "Milk", Category = "general", BuyPriceGel = 120, BoughtAt = D(12, 10), SellBy = D(12, 15), ShopProductId = product, CreatedAt = ShopData.At(D(12, 10)),
        });
        await WriteAsync();
        var first = Assert.Single(await MarksOfAsync(IdeaKinds.Hold));
        Assert.Equal((HoldAdvice.Hold, 200m, product), (first.Reason, first.Price!.Value, first.ProductId!.Value));

        foreach (var (day, count) in new[] { (13, 1), (16, 2), (17, 2) })
        {
            Today(D(12, day));
            await ReadAsync(db, D(12, day), ShopData.Milk(Own, 200), ShopData.Milk(Other, 210));
            await WriteAsync();
            Assert.Equal(count, (await MarksOfAsync(IdeaKinds.Hold)).Count);
        }
        Assert.Equal([HoldAdvice.Hold, HoldAdvice.Sell], (await MarksOfAsync(IdeaKinds.Hold)).Select(m => m.Reason));
    }

    /// <summary>250 new good prices give 200 marks, the largest gaps to the usual price first.</summary>
    [Fact]
    public async Task At_most_200_good_prices_are_written_down_a_day()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, [.. Enumerable.Range(1, 250).Select(n => ShopData.Milk(Own, 100, number: n))]);
        foreach (var item in await db.ShopItems.ToListAsync())
        {
            item.Verdict = ShopVerdict.GoodPrice;
            item.Facts = [new ShopFact(ShopFactCode.BelowUsual, 100 + int.Parse(item.ExternalId.Split('-')[^1]), 10, 14)];
        }
        await db.SaveChangesAsync();
        Today(Dec12);
        Assert.Equal(200, await WriteAsync());
        var marks = await MarksOfAsync(IdeaKinds.Good);
        Assert.Equal((200, 151m, 350m), (marks.Count, marks.Min(m => m.Reference!.Value), marks.Max(m => m.Reference!.Value)));
    }

    [Fact]
    public async Task A_mark_is_written_once_a_day_for_each_kind_and_thing()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 100));
        await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 1, 100, 150);
        await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 1, 100, 150); // the same chance made again that day
        await MarkAsync(db, IdeaKinds.Good, Dec12, Own, 1, 100, 130); // another kind of idea
        await MarkAsync(db, IdeaKinds.Chance, Dec12.AddDays(1), Own, 1, 100, 150); // another day
        Assert.Equal(1, await IdeaMarkService.AddAsync(db, [new IdeaMark { Kind = IdeaKinds.Niche, Day = Dec12, NicheKey = "milk", WrittenAt = ShopData.At(Dec12) }], default));
        Assert.Equal(0, await IdeaMarkService.AddAsync(db, [new IdeaMark { Kind = IdeaKinds.Niche, Day = Dec12, NicheKey = "milk", WrittenAt = ShopData.At(Dec12) }], default));
        Assert.Equal(4, await db.IdeaMarks.CountAsync());
    }

    /// <summary>A chance of 12 Dec at 100 ₾ against 150 ₾ elsewhere: on 19 Dec the other shop asks 140, 120, 95 ₾, or nothing seen since 11 Dec.</summary>
    [Fact]
    public async Task A_chance_is_judged_on_the_other_shops_seen_within_7_days_and_each_window_once()
    {
        await using var db = _app.Db();
        await ReadAsync(db, D(12, 10), ShopData.Milk(Other, 90, number: 4)); // 9 days before the look: it does not count
        await ReadAsync(db, D(12, 11), ShopData.Milk(Other, 150, number: 4));
        await ReadAsync(db, Dec12, [.. Enumerable.Range(1, 4).Select(n => ShopData.Milk(Own, 100, number: n)), .. Enumerable.Range(1, 3).Select(n => ShopData.Milk(Other, 150, number: n))]);
        await ReadAsync(db, D(12, 18), ShopData.Milk(Other, 140, number: 1), ShopData.Milk(Other, 120, number: 2), ShopData.Milk(Other, 95, number: 3));
        var marks = new List<IdeaMark>();
        for (var n = 1; n <= 4; n++)
            marks.Add(await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, n, 100, 150));

        Today(D(12, 18));
        Assert.Equal(0, await MarksAsync(m => m.JudgeAsync(default))); // the window has not passed
        Today(Dec19);
        Assert.Equal(4, await MarksAsync(m => m.JudgeAsync(default)));
        var results = await ResultsAsync(db, 7);
        Assert.Equal([IdeaResults.Held, IdeaResults.Shrank, IdeaResults.Gone, IdeaResults.Unknown], marks.Select(m => results[m.Id]));
        var held = await db.IdeaOutcomes.AsNoTracking().SingleAsync(o => o.MarkId == marks[0].Id);
        Assert.Equal((Dec19, (decimal?)140, (decimal?)-6.67m), (held.JudgedOn, held.ReferenceNow, held.ChangePct));
        Assert.Equal(0, await MarksAsync(m => m.JudgeAsync(default))); // run again the same day: nothing

        Today(D(1, 10)); // day + 29: the 30-day window has not passed
        Assert.Equal(0, await MarksAsync(m => m.JudgeAsync(default)));
        Today(D(1, 13)); // two days missed: caught up, judged as of 11 Jan
        Assert.Equal(4, await MarksAsync(m => m.JudgeAsync(default)));
        Assert.All(await db.IdeaOutcomes.AsNoTracking().Where(o => o.AfterDays == 30).ToListAsync(), o => Assert.Equal((D(1, 11), IdeaResults.Unknown), (o.JudgedOn, o.Result)));
    }

    /// <summary>A good price of 100 ₾: like-for-like 98 ₾ later holds it, 96 ₾ breaks it; a "from" price of 90 ₾ and another condition are not compared.</summary>
    [Fact]
    public async Task A_good_price_breaks_only_on_a_like_for_like_price_more_than_3_percent_lower()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, [.. Enumerable.Range(5, 3).Select(n => ShopData.Milk(Own, 100, number: n))]);
        var marks = new List<IdeaMark>();
        for (var n = 5; n <= 7; n++)
            marks.Add(await MarkAsync(db, IdeaKinds.Good, Dec12, Own, n, 100, 130));
        await ReadAsync(db, D(12, 15), ShopData.Milk(Other, 98, number: 5), ShopData.Milk(Other, 96, number: 6), ShopData.Milk(Own, 100, number: 7),
            ShopData.Milk(Other, 90, number: 7) with { PriceFrom = true }, ShopData.Milk("zgapari", 90, number: 7) with { Condition = ShopCondition.Used });

        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));
        var outcomes = await db.IdeaOutcomes.AsNoTracking().ToDictionaryAsync(o => o.MarkId);
        Assert.Equal([(IdeaResults.Held, 98m), (IdeaResults.Gone, 96m), (IdeaResults.Held, 100m)], marks.Select(m => (outcomes[m.Id].Result, outcomes[m.Id].LowestNow!.Value)));
    }

    /// <summary>Hold, with the cheapest shop at 200 ₾: 195 ₾ after 30 days holds, 190 ₾ does not. Sell the other way.</summary>
    [Fact]
    public async Task Hold_or_sell_is_judged_on_the_cheapest_shop()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 200, number: 8), ShopData.Milk(Own, 200, number: 9));
        await ReadAsync(db, D(1, 10), ShopData.Milk(Own, 195, number: 8), ShopData.Milk(Own, 190, number: 9));
        var marks = new List<IdeaMark>();
        foreach (var (number, advice) in new[] { (8, HoldAdvice.Hold), (9, HoldAdvice.Hold), (9, HoldAdvice.Sell) })
        {
            var flip = new Flip { Title = $"Milk {number}", Category = "general", BuyPriceGel = 150, BoughtAt = D(12, 1), CreatedAt = ShopData.At(D(12, 1)) };
            db.Flips.Add(flip);
            await db.SaveChangesAsync();
            var mark = new IdeaMark { Kind = IdeaKinds.Hold, Day = Dec12, FlipId = flip.Id, ProductId = (await ItemAsync(db, Own, number)).ProductId, Price = 200, Reference = 160, Reason = advice, WrittenAt = ShopData.At(Dec12) };
            await IdeaMarkService.AddAsync(db, [mark], default);
            marks.Add(mark);
        }
        Today(D(1, 11));
        await MarksAsync(m => m.JudgeAsync(default));
        var results = await ResultsAsync(db, 30);
        Assert.Equal([IdeaResults.Held, IdeaResults.Gone, IdeaResults.Held], marks.Select(m => results[m.Id]));
    }

    [Fact]
    public async Task A_niche_holds_while_it_is_shown_with_the_same_group()
    {
        await using var db = _app.Db();
        var empty = JsonDocument.Parse("[]").RootElement;
        Niche New(string key) => new() { Key = key, KindCode = "milk", Signs = empty, Against = empty, Ideas = empty, State = NicheState.Begin, CalculatedOn = Dec12, FirstShownOn = Dec12 };
        db.Niches.AddRange(New("milk|brand=a"), New("milk|brand=b"), New("milk|brand=c"));
        await db.SaveChangesAsync();
        Today(Dec12);
        // Written on the day it is first shown; the job run twice on one day adds nothing.
        Assert.Equal(3, await MarksAsync(m => m.WriteAsync(default)));
        Assert.Equal(0, await MarksAsync(m => m.WriteAsync(default)));
        Assert.All(await db.IdeaMarks.AsNoTracking().ToListAsync(), m => Assert.Equal((IdeaKinds.Niche, Dec12, "begin", "milk"), (m.Kind, m.Day, m.Reason, m.KindCode)));

        await db.Niches.Where(n => n.Key == "milk|brand=b").ExecuteUpdateAsync(s => s.SetProperty(n => n.State, NicheState.Watch));
        await db.Niches.Where(n => n.Key == "milk|brand=c").ExecuteDeleteAsync();
        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));
        var results = await db.IdeaOutcomes.AsNoTracking().Include(o => o.Mark).ToDictionaryAsync(o => o.Mark!.NicheKey!, o => o.Result);
        Assert.Equal((IdeaResults.Held, IdeaResults.Shrank, IdeaResults.Gone), (results["milk|brand=a"], results["milk|brand=b"], results["milk|brand=c"]));
    }

    /// <summary>Good prices whose price began since yesterday, against the usual price of their verdict, the largest gap first.</summary>
    [Fact]
    public async Task Good_prices_of_the_day_are_written_down_with_their_usual_price()
    {
        await using var db = _app.Db();
        await ReadAsync(db, D(12, 5), ShopData.Milk(Own, 100, number: 3)); // its price began long before
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 100, number: 1), ShopData.Milk(Own, 80, number: 2), ShopData.Milk(Own, 100, number: 3));
        foreach (var item in await db.ShopItems.ToListAsync())
        {
            item.Verdict = ShopVerdict.GoodPrice;
            item.Facts = [new ShopFact(ShopFactCode.BelowUsual, 130, 23, 14)];
        }
        await db.SaveChangesAsync();
        Today(Dec12);
        Assert.Equal(2, await MarksAsync(m => m.WriteAsync(default)));
        var marks = await db.IdeaMarks.AsNoTracking().OrderBy(m => m.Price).ToListAsync();
        Assert.Equal([(IdeaKinds.Good, 80m, 130m, Own), (IdeaKinds.Good, 100m, 130m, Own)], marks.Select(m => (m.Kind, m.Price!.Value, m.Reference!.Value, m.SourceCode!)));
        Assert.All(marks, m => Assert.Equal((ShopData.At(Dec12), "milk"), (m.PriceSeenAt!.Value, m.KindCode!)));
        // The next day the same good prices are not written again.
        Today(Dec12.AddDays(1));
        Assert.Equal(0, await MarksAsync(m => m.WriteAsync(default)));
    }

    [Fact]
    public async Task A_deleted_site_leaves_its_marks_judged_unknown()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 100), ShopData.Milk(Other, 150));
        await ReadAsync(db, D(12, 18), ShopData.Milk(Other, 150));
        var mark = await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 1, 100, 150);
        await db.ShopPrices.Where(p => p.Item!.ShopCode == Own).ExecuteDeleteAsync();
        await db.ShopItems.Where(i => i.ShopCode == Own).ExecuteDeleteAsync();
        Assert.Null((await db.IdeaMarks.AsNoTracking().SingleAsync()).ItemId);
        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));
        Assert.Equal(IdeaResults.Unknown, (await ResultsAsync(db, 7))[mark.Id]);
    }

    /// <summary>
    /// The delete of a site removes its items and then the products left without items; a purchase can be deleted too. Marks of one day then lose the same
    /// keys, which must not stop the delete (two good prices of one shop, two purchases of one product).
    /// </summary>
    [Fact]
    public async Task Deleting_a_site_or_purchases_with_marks_of_the_same_day_works_and_leaves_them_unknown()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 100, number: 1), ShopData.Milk(Own, 100, number: 2), ShopData.Milk(Other, 150, number: 3));
        var goods = new[] { await MarkAsync(db, IdeaKinds.Good, Dec12, Own, 1, 100, 130), await MarkAsync(db, IdeaKinds.Good, Dec12, Own, 2, 100, 130) };
        var product = (await ItemAsync(db, Other, 3)).ProductId;
        var holds = new List<IdeaMark>();
        for (var n = 0; n < 2; n++)
        {
            var flip = new Flip { Title = $"Milk {n}", Category = "general", BuyPriceGel = 100, BoughtAt = D(12, 1), CreatedAt = ShopData.At(D(12, 1)) };
            db.Flips.Add(flip);
            await db.SaveChangesAsync();
            var mark = new IdeaMark { Kind = IdeaKinds.Hold, Day = Dec12, FlipId = flip.Id, ProductId = product, Price = 150, Reference = 110, Reason = HoldAdvice.Hold, WrittenAt = ShopData.At(Dec12) };
            await IdeaMarkService.AddAsync(db, [mark], default);
            holds.Add(mark);
        }

        // As ShopLooker deletes a site: prices, items, then the products left without items.
        var products = await db.ShopItems.Where(i => i.ShopCode == Own).Select(i => i.ProductId).ToListAsync();
        await db.ShopPrices.Where(p => p.Item!.ShopCode == Own).ExecuteDeleteAsync();
        await db.ShopItems.Where(i => i.ShopCode == Own).ExecuteDeleteAsync();
        await db.ShopProducts.Where(p => products.Contains(p.Id) && !p.Items.Any()).ExecuteDeleteAsync();
        await db.Flips.ExecuteDeleteAsync();
        Assert.All(await db.IdeaMarks.AsNoTracking().ToListAsync(), m => Assert.Equal(((long?)null, (int?)null), (m.ItemId, m.FlipId)));

        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));
        var results = await ResultsAsync(db, 7);
        Assert.All(goods.Concat(holds), m => Assert.Equal(IdeaResults.Unknown, results[m.Id]));
    }

    /// <summary>
    /// A middle change names the cases it rests on, without the unknown ones. Good prices compare another thing (the lowest price seen with their own), so
    /// they are left out of the middle change of all kinds. A look that is due but not done yet is never "too early" before tomorrow.
    /// </summary>
    [Fact]
    public async Task The_middle_change_counts_only_judged_cases_with_a_price_and_leaves_good_prices_out_of_all_kinds()
    {
        await using var db = _app.Db();
        await ReadAsync(db, Dec12, ShopData.Milk(Own, 100, number: 1), ShopData.Milk(Own, 100, number: 2), ShopData.Milk(Own, 100, number: 3), ShopData.Milk(Other, 150, number: 1));
        await ReadAsync(db, D(12, 15), ShopData.Milk(Other, 98, number: 3));
        await ReadAsync(db, D(12, 18), ShopData.Milk(Other, 140, number: 1));
        await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 1, 100, 150); // -6.67%
        await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 2, 100, 150); // no other shop: unknown
        await MarkAsync(db, IdeaKinds.Good, Dec12, Own, 3, 100, 130); // -2%
        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));
        await MarkAsync(db, IdeaKinds.Chance, D(12, 11), Own, 1, 100, 150); // its look of 18 Dec is not done yet

        var all = await _app.GetAsync<IdeasResultsDto>("/resell/ideas-results");
        Assert.Equal(((decimal?)-6.67m, 1, 1), (all.MedianChangePct, all.MedianOf, all.Unknown));
        var chances = all.Kinds.Single(k => k.Kind == IdeaKinds.Chance);
        Assert.Equal((2, 1, (decimal?)-6.67m, 1, (DateOnly?)D(12, 20)), (chances.Judged, chances.Unknown, chances.MedianChangePct, chances.MedianOf, chances.TooEarlyFrom));
        var goods = all.Kinds.Single(k => k.Kind == IdeaKinds.Good);
        Assert.Equal(((decimal?)-2m, 1, (DateOnly?)null), (goods.MedianChangePct, goods.MedianOf, goods.TooEarlyFrom));
        var good = await _app.GetAsync<IdeasResultsDto>("/resell/ideas-results?kind=good");
        Assert.Equal(((decimal?)-2m, 1), (good.MedianChangePct, good.MedianOf));
    }

    [Fact]
    public async Task The_answer_needs_10_judged_cases_for_a_share_and_names_the_day_of_a_window_not_passed()
    {
        await using (var db = _app.Db())
        {
            await ReadAsync(db, Dec12, [.. Enumerable.Range(1, 9).Select(n => ShopData.Milk(Own, 100, number: n)), .. Enumerable.Range(1, 9).Select(n => ShopData.Milk(Other, 150, number: n))]);
            await ReadAsync(db, D(12, 18), [.. Enumerable.Range(1, 9).Select(n => ShopData.Milk(Other, 140, number: n))]);
            for (var n = 1; n <= 9; n++)
                await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, n, 100, 150);
        }
        Today(Dec19);
        await MarksAsync(m => m.JudgeAsync(default));

        var nine = await _app.GetAsync<IdeasResultsDto>("/resell/ideas-results");
        var chances = nine.Kinds.Single();
        Assert.Equal((7, 9, 9, 9, false, 10), (nine.After, nine.Written, nine.Judged, chances.Held, chances.Enough, nine.Needed));
        Assert.Equal((Dec12, (decimal?)-6.67m, (DateOnly?)null), (nine.WrittenSince, nine.MedianChangePct, nine.TooEarlyFrom));
        var ninety = await _app.GetAsync<IdeasResultsDto>("/resell/ideas-results?after=90&kind=chance");
        Assert.Equal((0, (DateOnly?)new DateOnly(2027, 3, 12), (DateOnly?)new DateOnly(2027, 3, 12)), (ninety.Judged, ninety.TooEarlyFrom, ninety.Kinds.Single().TooEarlyFrom));
        Assert.Equal(0, ninety.Flips.SoldCount);

        await using (var db = _app.Db())
        {
            await ReadAsync(db, Dec12, ShopData.Milk(Own, 100, number: 10), ShopData.Milk(Other, 150, number: 10));
            await MarkAsync(db, IdeaKinds.Chance, Dec12, Own, 10, 100, 150);
        }
        await MarksAsync(m => m.JudgeAsync(default));
        Assert.True((await _app.GetAsync<IdeasResultsDto>("/resell/ideas-results")).Kinds.Single().Enough);

        var rows = await _app.GetAsync<IdeaRowsDto>("/resell/ideas-results/rows?kind=chance");
        Assert.Equal((10, 1, 10), (rows.Total, rows.Page, rows.Rows.Count));
        var row = rows.Rows[0];
        Assert.Equal((IdeaKinds.Chance, (decimal?)100, (decimal?)150), (row.Kind, row.Price, row.Reference));
        Assert.Equal([(7, Dec19, IdeaResults.Held), (30, D(1, 11), null), (90, new DateOnly(2027, 3, 12), null)], row.Looks.Select(l => (l.After, l.Due, l.Result)));
        Assert.False(string.IsNullOrEmpty(row.Name));

        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/resell/ideas-results?after=14")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync(HttpMethod.Get, "/resell/ideas-results?kind=deals")).StatusCode);
    }
}
