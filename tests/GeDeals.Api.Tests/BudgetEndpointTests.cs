using System.Net;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// "Spend my budget" with the database (docs/PLAN_0.9.md, section 4.9): the goods of the table, each in two shops as pricechek.ge shows them, a fixed cost
/// of 10 GEL a piece and a fee of 5%. The mix itself is tested in GeDeals.Valuation.Tests (BudgetMixTests).
/// </summary>
public class BudgetEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static readonly DateOnly Today = new(2026, 12, 2);
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private static ShopDraft At(int product, string title, string kind, string shop, decimal price, bool barcode = true, ShopCondition condition = ShopCondition.New) =>
        new($"{product}|{shop.ToLowerInvariant()}", title, price)
        {
            ShopName = shop, KindCode = kind, Place = ShopPlace.SeenOnPricechek, Condition = condition, Barcode = barcode ? ShopData.RealBarcode(486100000000 + product) : null,
        };

    private static ShopDraft[] Pair(int product, string title, string kind, decimal price, string shop, decimal other, string otherShop = "Othertest", bool barcode = true) =>
        [At(product, title, kind, shop, price, barcode), At(product, title, kind, otherShop, other, barcode)];

    /// <summary>A, B, C, D, E, F and H of the table of section 4.9, and two that are never an idea.</summary>
    private static ShopDraft[] Goods(decimal priceOfA = 300, bool sureA = true, decimal otherOfA = 400) =>
    [
        .. Pair(1, "LEGO Icons 10311", "construction-sets", priceOfA, "Bricktest", otherOfA, "Kubetest", sureA),
        .. Pair(2, "LEGO Botanical 10328", "construction-sets", 150, "Bricktest", 200, "Kubetest"),
        .. Pair(3, "LEGO Friends 41757", "construction-sets", 100, "Bricktest", 125, "Kubetest"),
        .. Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640),
        .. Pair(5, "Dyson vacuum V8", "vacuum-cleaners", 900, "Megatest", 1_100),
        .. Pair(6, "Samsung fridge RB38", "fridges", 1_439, "Megatest", 2_299),
        .. Pair(7, "Tefal kettle KO33", "kettles", 40, "Kettletest", 60),
        .. Pair(8, "Silver ring 925", "jewellery", 100, "Bricktest", 200),
        At(9, "Copy watch Rolex", "smart-watches", "Bricktest", 100, condition: ShopCondition.Copy), At(9, "Copy watch Rolex", "smart-watches", "Othertest", 300, condition: ShopCondition.Copy),
    ];

    private async Task ReadAsync(params ShopDraft[] drafts)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, drafts, _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
    }

    private async Task CostsAsync()
    {
        CostItem[] costs = [new() { Name = "Transport", Type = CostType.Fixed, Value = 10 }, new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 5 }];
        foreach (var category in new[] { Categories.General, Categories.Electronics })
            await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/" + category, new CostProfileInputDto(costs, 5, null));
    }

    private static string Lines(BudgetDto budget) => string.Join(", ", budget.Lines.Select(l => $"{l.Pieces}x{l.Idea.Line.Price.ShopName}:{l.Idea.Line.Price.Price:0}"));

    [Fact]
    public async Task Nothing_to_buy_before_the_first_price()
    {
        var none = await _app.GetAsync<BudgetDto>("/resell/budget");
        Assert.Equal((0, 2_000m, 0m, (ResellNextDto?)null, false, false, 0, NicheRisk.Careful, 2, 40, 50), (none.Lines.Count, none.NotPlaced, none.TiedUp, none.Next, none.AnyIdea, none.CostsSet, none.OfGoods,
            none.Choices.Risk, none.Choices.MostPieces, none.Choices.MostKindPct, none.Choices.MostShopPct));
        foreach (var (wrong, field) in new[] { ("risk=wild", "risk"), ("pieces=4", "mostPieces"), ("kindPct=30", "mostKindPct"), ("shopPct=40", "mostShopPct"), ("sellAt=mymarket", "sellAt"),
                     ("money=0", "money"), ("without=x", "without"), ("kinds=starships", "kinds") })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/resell/budget?" + wrong, new { }));
    }

    [Fact]
    public async Task Normal_and_careful_mix_the_goods_of_the_table()
    {
        await ReadAsync(Goods());
        var early = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal");
        Assert.False(early.CostsSet);
        Assert.Equal(2_000m - early.TiedUp, early.NotPlaced);
        Assert.All(early.Lines, l => Assert.Equal(0, l.CostsGel));
        await CostsAsync();

        var normal = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal");
        Assert.Equal("2xBricktest:300, 1xMegatest:500, 1xBricktest:150", Lines(normal));
        Assert.Equal((1_290m, 268m, 710m, true), (normal.TiedUp, normal.LeftOver, normal.NotPlaced, normal.CostsSet));
        Assert.Equal([326.32m, 536.85m, 168.43m], normal.Lines.Select(l => l.BreakEven));
        Assert.Equal([new BudgetWhyDto(BudgetLimit.Money, 1, 910)], normal.NotPlacedWhy);
        Assert.Equal([Today.AddDays(60)], normal.Lines.Select(l => l.SellBy).Distinct());
        Assert.Equal(("Kubetest", 400m, 0m), (normal.Lines[0].SellFrom.Source, normal.Lines[0].SellFrom.AmountGel, normal.Lines[0].SellLessPct));
        Assert.Equal(ResellDoubt.BuyerCanToo, normal.Lines[0].Idea.Against[0].Code);
        Assert.InRange(normal.Compared, 7, normal.OfGoods); // the seven goods of the table are in two shops each
        Assert.Equal((Today, Today.AddDays(14)), (normal.HistorySince!.Value, normal.EarlyFrom!.Value));

        var careful = await _app.GetAsync<BudgetDto>("/resell/budget");
        var a = Assert.Single(careful.Lines);
        Assert.Equal((2, 380m, 5m, 620m, 102m, 1_380m), (a.Pieces, a.Sell, a.SellLessPct, a.TiedUp, careful.LeftOver, careful.NotPlaced));
        Assert.Empty(careful.NotPlacedWhy);
        var more = Assert.Single(careful.More);
        Assert.Equal((BudgetMore.Normal, 2), (more.Code, more.Count));
        Assert.Equal([500m, 150m], more.Examples.Select(e => e.Price));

        // Left out by the customer, and with large things, the fridge comes in.
        var id = a.Idea.Line.ProductId;
        Assert.DoesNotContain(id, (await _app.GetAsync<BudgetDto>($"/resell/budget?risk=normal&without={id}")).Lines.Select(l => l.Idea.Line.ProductId));
        var open = await _app.GetAsync<BudgetDto>("/resell/budget?risk=open&large=true&kindPct=100&shopPct=100&money=20000&pieces=5");
        var kinds = open.Lines.Select(l => l.Idea.Line.Kind).ToList();
        Assert.Contains("fridges", kinds);
        Assert.DoesNotContain("jewellery", kinds);
        Assert.DoesNotContain("smart-watches", kinds);
        Assert.DoesNotContain("kettles", kinds); // 7 GEL left over
        // 50 GEL: the next amount that places something.
        var poor = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal&money=50");
        Assert.Equal((0, new ResellNextDto(200, 1), true), (poor.Lines.Count, poor.Next, poor.AnyIdea));
    }

    [Fact]
    public async Task Goods_that_are_never_ideas_are_never_lines()
    {
        // docs/PLAN_0.9.md, section 4.9, case 7, with the widest choices.
        await ReadAsync([
            .. Pair(4, "Dell monitor S2721", "monitors", 500, "Megatest", 640), // the only line
            .. Pair(11, "HP monitor M27", "monitors", 500, "Proofless", 640), // a shop whose prices are no evidence
            .. Pair(12, "LG monitor 27UL", "monitors", 500, "Privatetest", 640), // a shop for private use only
            .. Pair(13, "Sante milk 3.2%", "milk", 20, "Milktest", 60), // food that does not keep
            .. Pair(14, "Bosch drill GSB 13", "power-tools", 100, "Drilltest", 300), // so cheap that it may be another thing
        ]);
        await using (var db = _app.Db())
        {
            await db.Shops.Where(s => s.Name == "Proofless").ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
            await db.Shops.Where(s => s.Name == "Privatetest").ExecuteUpdateAsync(s => s.SetProperty(x => x.PrivateUse, true));
        }
        using (var scope = _app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(null, default);
        Assert.Contains("Bosch drill GSB 13", (await _app.GetAsync<ResellIdeasDto>("/resell/ideas")).ToCheck.Select(i => i.Line.Title)); // "Look at these first"

        var open = await _app.GetAsync<BudgetDto>("/resell/budget?risk=open&large=true&kindPct=100&shopPct=100&money=20000&pieces=5");
        Assert.Equal("5xMegatest:500", Lines(open));
    }

    [Fact]
    public async Task A_join_by_title_is_not_careful()
    {
        await ReadAsync(Goods(sureA: false));
        await CostsAsync();
        var careful = await _app.GetAsync<BudgetDto>("/resell/budget");
        Assert.Empty(careful.Lines);
        Assert.Equal((BudgetMore.Normal, 3), Assert.Single(careful.More) is var more ? (more.Code, more.Count) : default);
    }

    [Fact]
    public async Task All_is_saved_as_plans_and_undone()
    {
        await ReadAsync(Goods());
        await CostsAsync();
        var choices = new NicheChoices { Risk = NicheRisk.Normal };
        var shown = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal");
        var picks = shown.Lines.Select(l => new BudgetPickDto(l.Idea.Line.Price.ItemId, l.Pieces, l.Idea.Line.Price.Price, l.Sell)).ToList();
        var before = (await _app.GetAsync<FlipsDto>("/flips")).Summary;

        Assert.Equal(["lines"], await _app.RefusedAsync(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, [])));
        var saved = await _app.SendAsync<BudgetPlansDto>(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, picks), HttpStatusCode.Created);
        Assert.Equal(("2026-12-02/1", 3), (saved.Mix, saved.FlipIds.Count));
        var flips = await _app.GetAsync<FlipsDto>("/flips");
        Assert.Equal((before.OpenCount, before.InvestedOpenGel, 0), (flips.Summary.OpenCount, flips.Summary.InvestedOpenGel, flips.Summary.SoldCount)); // a plan is in no sum
        var plans = flips.Items.OrderBy(f => f.Id).ToList();
        Assert.All(plans, p => Assert.Equal((true, Today.AddDays(60), 5m, "2026-12-02/1", "shop"), (p.Planned, p.SellBy!.Value, p.SellingFeePct, p.Evidence!.Mix, p.Evidence.Exit)));
        Assert.Equal([2, 1, 1], plans.Select(p => p.Pieces));
        Assert.Equal([400m, 640m, 200m], plans.Select(p => p.HopedPriceGel!.Value));
        Assert.Equal([600m, 500m, 150m], plans.Select(p => p.BuyPriceGel));
        Assert.Equal([20m, 10m, 10m], plans.Select(p => p.TotalCostsGel));
        // The name says which one to buy: the title of the shop, not only "kind, brand".
        Assert.Equal(["LEGO Icons 10311", "Dell monitor S2721", "LEGO Botanical 10328"], plans.Select(p => p.Title));
        Assert.Equal(3, (await _app.GetAsync<ShopTargetDto[]>("/shops/targets")).Length);

        // A second click on the same mix saves nothing twice.
        var again = await _app.SendAsync<BudgetPlansDto>(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, picks), HttpStatusCode.OK);
        Assert.Equal(("2026-12-02/1", 0, 3), (again.Mix, again.FlipIds.Count, again.Already));
        Assert.Equal(3, (await _app.GetAsync<FlipsDto>("/flips")).Items.Count);
        // Left out and brought back: only the line that is not a plan yet is saved, in a mix of its own, and its Undo leaves the others.
        var first = shown.Lines[0].Idea.Line.ProductId;
        var without = (await _app.GetAsync<BudgetDto>($"/resell/budget?risk=normal&without={first}")).Lines.Select(l => new BudgetPickDto(l.Idea.Line.Price.ItemId, l.Pieces, l.Idea.Line.Price.Price, l.Sell)).ToList();
        var some = await _app.SendAsync<BudgetPlansDto>(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, without, [first]), HttpStatusCode.Created);
        Assert.Equal("2026-12-02/2", some.Mix);
        Assert.True(some.FlipIds.Count > 0 && some.Already > 0);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, "/resell/budget/plans/" + some.Mix)).StatusCode);
        Assert.Equal(3, (await _app.GetAsync<FlipsDto>("/flips")).Items.Count);
        Assert.Equal(3, (await _app.GetAsync<ShopTargetDto[]>("/shops/targets")).Length); // the plans of the first mix still follow their prices
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Delete, "/resell/budget/plans/" + saved.Mix)).StatusCode);
        Assert.Empty((await _app.GetAsync<FlipsDto>("/flips")).Items);
        Assert.Empty(await _app.GetAsync<ShopTargetDto[]>("/shops/targets")); // Undo also stops the following that the save started
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Delete, "/resell/budget/plans/" + saved.Mix)).StatusCode);

        // Only the other shop's price changed: the selling price is not the one shown, so nothing is saved.
        await ReadAsync(Goods(otherOfA: 395));
        var sold = await _app.SendAsync(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, picks));
        Assert.Equal(HttpStatusCode.Conflict, sold.StatusCode);
        var lower = JsonSerializer.Deserialize<BudgetDto>(await sold.Content.ReadAsStringAsync(), JsonDefaults.Api)!;
        Assert.Equal((300m, 395m), lower.Lines.Single(l => l.Idea.Line.Name.Contains("Icons")) is var icons ? (icons.Idea.Line.Price.Price, icons.Sell) : default);
        Assert.Empty((await _app.GetAsync<FlipsDto>("/flips")).Items);

        // A price changed between the page and the click: nothing is saved, and the mix of now comes back.
        await ReadAsync(Goods(priceOfA: 320));
        var response = await _app.SendAsync(Post, "/resell/budget/plans", new BudgetPlansInputDto(choices, picks));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var now = JsonSerializer.Deserialize<BudgetDto>(await response.Content.ReadAsStringAsync(), JsonDefaults.Api)!;
        Assert.Equal(320m, now.Lines.Single(l => l.Idea.Line.Name.Contains("Icons")).Idea.Line.Price.Price);
        Assert.Empty((await _app.GetAsync<FlipsDto>("/flips")).Items);
    }

    [Fact]
    public async Task Each_good_has_its_own_judging_day_and_a_past_day_is_never_named()
    {
        await ReadAsync(Goods());
        await CostsAsync();
        var first = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal");
        Assert.All(first.Lines, l => Assert.Equal(l.Idea.Line.Price.Verdict == ShopVerdict.TooEarly ? Today.AddDays(14) : (DateOnly?)null, l.JudgeOn));
        Assert.Contains(first.Lines, l => l.JudgeOn is not null);

        // 20 days later, with one good read for the first time.
        _app.Clock.Advance(TimeSpan.FromDays(20));
        await ReadAsync([.. Goods(), .. Pair(10, "LEGO Ideas 21348", "construction-sets", 200, "Newtest", 300, "Othertest")]);
        var later = await _app.GetAsync<BudgetDto>("/resell/budget?risk=normal&money=20000&kindPct=100&shopPct=100");
        Assert.Equal((Today, (DateOnly?)null), (later.HistorySince!.Value, later.EarlyFrom));
        var fresh = later.Lines.Single(l => l.Idea.Line.Name.Contains("Ideas"));
        Assert.Equal(((ShopVerdict?)ShopVerdict.TooEarly, Today.AddDays(34)), (fresh.Idea.Line.Price.Verdict, fresh.JudgeOn!.Value));
        var icons = later.Lines.Single(l => l.Idea.Line.Name.Contains("Icons"));
        Assert.Equal(((ShopVerdict?)ShopVerdict.TooEarly, (DateOnly?)null), (icons.Idea.Line.Price.Verdict, icons.JudgeOn));
    }

    [Fact]
    public async Task Choices_are_checked_saved_and_shared_with_the_niches()
    {
        Assert.Equal(["mostKindPct"], await _app.RefusedAsync(Put, "/resell/niches/choices", new NicheChoices { MostKindPct = 30 }));
        Assert.Equal(["sellAt"], await _app.RefusedAsync(Put, "/resell/niches/choices", new NicheChoices { SellAt = SourceCodes.MyMarket }));
        await _app.SendAsync<CostProfileDto>(Put, "/cost-profiles/" + Categories.Electronics,
            new CostProfileInputDto([new() { Name = "Board fee", Type = CostType.PercentOfSell, Value = 3, SellSourceCode = SourceCodes.MyMarket }], 5, null));
        var saved = await _app.SendAsync<NicheChoices>(Put, "/resell/niches/choices", new NicheChoices { MostPieces = 1, MostKindPct = 100, MostShopPct = 25, SellAt = SourceCodes.MyMarket, Money = 500 });
        Assert.Equal((1, 100, 25, SourceCodes.MyMarket), (saved.MostPieces, saved.MostKindPct, saved.MostShopPct, saved.SellAt));

        var budget = await _app.GetAsync<BudgetDto>("/resell/budget");
        Assert.Equal((500m, 1, 100, 25, SourceCodes.MyMarket), (budget.Choices.Money, budget.Choices.MostPieces, budget.Choices.MostKindPct, budget.Choices.MostShopPct, budget.Choices.SellAt));
        Assert.Equal([SourceCodes.MyMarket], budget.Boards.Select(b => b.Code));
        Assert.Null((await _app.GetAsync<BudgetDto>("/resell/budget?sellAt=none")).Choices.SellAt);
        // The niches read the same choices.
        Assert.Equal((500m, 1), (await _app.GetAsync<NichesDto>("/resell/niches")).Choices is var niches ? (niches.Money, niches.MostPieces) : default);
    }
}
