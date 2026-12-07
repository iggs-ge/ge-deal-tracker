using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>"Buy to resell": every rule of docs/PLAN_0.8.md, section 4.2.</summary>
public class ResellIdeasTests(TestDatabase database) : ShopTest(database)
{
    private const string Title = "Dreame Styler AirStyle Pro HI";

    /// <summary>As pricechek.ge shows it: one product with its price at several shops. The old price is the earlier one that this site saw.</summary>
    private static ShopDraft At(string shop, decimal price, decimal? earlier = null, string title = Title, string product = "v1") => new($"{product}|{shop}", title, price)
    {
        ShopName = shop, OldPrice = earlier, SiteKind = "Beauty & health", Place = ShopPlace.SeenOnPricechek, Url = $"https://pricechek.ge/en/p/{product}",
    };

    private Task<ResellIdeasDto> IdeasAsync(ResellQuery? query = null) => ResellAsync(s => s.GetIdeasAsync(query ?? new(), default));

    private async Task<string> ShownAsync() => await IdeasAsync() is var all
        ? string.Join(' ', all.Ideas.Select(i => $"{i.Evidence[0].Code}:{i.Difference:0.##}").Concat(all.ToCheck.Select(i => $"check:{i.Difference:0.##}"))) : "";

    private Task SeeAsync(params ShopDraft[] drafts) => ReadAsync(SourceCodes.Pricechek, drafts);

    [Fact]
    public async Task The_same_facts_at_another_shop_are_no_single_shop()
    {
        ShopDraft Phone(string shop, decimal price, string code) => new(shop, "Apple iPhone 15 256GB Black", price) { ShopCode = shop, KindCode = "phones", Brand = "Apple", MakerCode = code };
        foreach (var day in new[] { 0, 5, 10, 15 })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("gorgia", Phone("gorgia", 2999, "MTP43"));
        }
        GoTo(Dec4.AddDays(16));
        await ReadAsync("gorgia", Phone("gorgia", 2499, "MTP43"));
        Assert.Contains(ResellDoubt.OneShop, Assert.Single((await IdeasAsync()).Ideas).Against.Select(a => a.Code));
        // Another shop writes it with its own code, so the two stay two products.
        await ReadAsync("domino", Phone("domino", 2499, "A3090"));
        Assert.NotEqual((await ItemAsync("gorgia")).ProductId, (await ItemAsync("domino")).ProductId);
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal((true, false), (idea.Against.Any(a => a.Code == ResellDoubt.PerhapsElsewhere), idea.Against.Any(a => a.Code == ResellDoubt.OneShop)));
    }

    [Fact]
    public async Task The_same_model_in_other_words_at_another_shop_is_no_single_shop()
    {
        ShopDraft Phone(string shop, string title, decimal price) => new(shop, title, price) { ShopCode = shop, KindCode = "phones", Brand = "Apple" };
        foreach (var day in new[] { 0, 5, 10, 15 })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("gorgia", Phone("gorgia", "Apple iPhone Duo e-SIM Only | 256GB Night Sky", 8499));
        }
        GoTo(Dec4.AddDays(16));
        await ReadAsync("gorgia", Phone("gorgia", "Apple iPhone Duo e-SIM Only | 256GB Night Sky", 7249));
        await ReadAsync("domino", Phone("domino", "iPhone Duo eSIM 256GB Night Sky", 7249));
        var keys = await ReadAsync(db => db.ShopProducts.AsNoTracking().OrderBy(p => p.Id).Select(p => p.FactKey).ToListAsync());
        Assert.Equal(2, keys.Distinct().Count()); // the words that are left differ
        Assert.Equal(ResellIdeas.Model(keys[0]!), ResellIdeas.Model(keys[1]!));
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal((true, false), (idea.Against.Any(a => a.Code == ResellDoubt.PerhapsElsewhere), idea.Against.Any(a => a.Code == ResellDoubt.OneShop)));
    }

    [Theory]
    [InlineData("apple|phones|colour=blue;memory=256;model=duo|e night only sim", "apple|phones|colour=blue;memory=256;model=duo|")]
    [InlineData("bosch|drills|volts=18|gsr", "bosch|drills|volts=18|gsr")] // without a model the words count
    [InlineData("samsung|tvs|inch=55|qe55q7f|", "samsung|tvs|inch=55|qe55q7f|")] // a number stays as it is
    public void Only_a_model_leaves_out_the_other_words(string key, string model) => Assert.Equal(model, ResellIdeas.Model(key));

    [Theory]
    [InlineData(1199, "OtherShop:150")]
    [InlineData(1100, "")] // 51 GEL, 4.6%
    [InlineData(1049, "")]
    public async Task What_another_shop_asks_now_decides_alone(int other, string shown)
    {
        await SeeAsync(At("iPlus", 1049, 1999), At("MiStore", other));
        Assert.Equal(shown, await ShownAsync());
        GoTo(Dec4.AddDays(10)); // the other one is an old price now, and still the limit
        await SeeAsync(At("iPlus", 1049, 1999));
        Assert.Equal(shown.Replace("OtherShop", "SeenBefore"), await ShownAsync());
        GoTo(Dec4.AddDays(22));
        await SeeAsync(At("iPlus", 1049, 1999));
        Assert.Equal("", (await ShownAsync()).Replace("check:950", "")); // three weeks later nothing is known of it
    }

    [Fact]
    public async Task An_idea_says_everything_that_is_known()
    {
        await SeeAsync(At("iPlus", 1269, 2099));
        var only = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal((1269m, 2099m, 830m, 39.5m, 1269m, Categories.Electronics, false),
            (only.Line.Price.Price, only.Reference, only.Difference, only.DifferencePct, only.BreakEven, only.Category, only.Tracked));
        Assert.Equal([new(ResellReason.SeenBefore, 2099, "pricechek.ge", null)], only.Evidence);
        Assert.Equal([ResellDoubt.SaleIsOn, ResellDoubt.OneShop, ResellDoubt.Warranty], only.Against.Select(a => a.Code));

        await SeeAsync(At("MiStore", 1599));
        var both = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal((1599m, 330m), (both.Reference, both.Difference));
        Assert.Equal([new(ResellReason.OtherShop, 1599, "MiStore", Dec4), new(ResellReason.SeenBefore, 2099, "pricechek.ge", null)], both.Evidence);
        // The reason is another shop: a buyer can buy there too, sale or not (docs/PLAN_MARKET.md, section 8.1).
        Assert.Equal([ResellDoubt.BuyerCanToo, ResellDoubt.Warranty], both.Against.Select(a => a.Code));
        // The page of the product says the same difference.
        Assert.Equal(330, (await ViewAsync(v => v.GetProductAsync(both.Line.ProductId, default)))!.Resell!.DifferenceGel);
    }

    [Fact]
    public async Task A_fall_that_is_too_large_is_looked_at_first()
    {
        await SeeAsync(At("iPlus", 1049, 1999));
        Assert.Equal("check:950", await ShownAsync());
        var item = await ItemAsync("v1|iPlus");
        await AnswerAsync(item, 1049, other: false);
        Assert.Equal("SeenBefore:950", await ShownAsync());
        // Another shop that asks the same makes it no idea, also after the answer.
        await SeeAsync(At("MiStore", 1060));
        Assert.Equal("", await ShownAsync());
        await AnswerAsync(item, 1049, other: true);
        Assert.Equal("", await ShownAsync());
    }

    private async Task AnswerAsync(ShopItem item, decimal price, bool other)
    {
        await using (var db = NewContext())
            await db.ShopItems.Where(i => i.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CheckedPrice, price).SetProperty(i => i.LeftOut, other));
        await JudgeAllAsync();
    }

    [Fact]
    public async Task Three_percent_are_no_idea()
    {
        // Product 777 of 4 December: 444 at Topsport, 459 at Dressup.
        ShopDraft Jacket(string shop, decimal price) => new("nike", "Nike jacket CW6157", price) { ShopCode = shop, KindCode = "jackets", Brand = "Nike", MakerCode = "CW6157-010" };
        await ReadAsync("topsport", Jacket("topsport", 444));
        await ReadAsync("dressup", Jacket("dressup", 459));
        Assert.Equal(2, (await PricesAsync(new(Kind: "jackets"))).Lines.Single().ShopCount);
        Assert.Equal("", await ShownAsync());
        await ReadAsync("dressup", Jacket("dressup", 520));
        Assert.Equal("OtherShop:76", await ShownAsync());
        Assert.Equal([ResellDoubt.BuyerCanToo, ResellDoubt.SizeNotKnown], (await IdeasAsync()).Ideas[0].Against.Select(a => a.Code));
        // With the costs of the customer 520 is not enough.
        await SaveAsync(new CostProfile { Category = Categories.General, CostsSet = true, Costs = [new() { Name = "Fee", Type = CostType.PercentOfSell, Value = 15 }] });
        Assert.Equal("", await ShownAsync());
        Assert.True((await IdeasAsync()).CostsSet);
    }

    [Fact]
    public async Task What_a_shop_says_is_never_the_reason()
    {
        await ReadAsync("gorgia", new ShopDraft("chair", "Chair Oslo", 100, PriceFor.Piece) { ShopCode = "gorgia", OldPrice = 300, KindCode = "furniture" });
        Assert.Equal("", await ShownAsync());
    }

    [Fact]
    public async Task Our_own_history_is_a_reason_after_two_weeks_and_a_sale_is_not()
    {
        ShopDraft Chair(decimal price, decimal? old = null) => new("chair", "Chair Oslo", price) { ShopCode = "gorgia", OldPrice = old, KindCode = "furniture" };
        foreach (var day in new[] { 0, 5, 10, 15 })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("gorgia", Chair(1399));
        }
        GoTo(Dec4.AddDays(16));
        await ReadAsync("gorgia", Chair(1049, 1600));
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal([new(ResellReason.OwnHistory, 1399, "Gorgia", Dec4, Dec4.AddDays(15)), new(ResellReason.ShopSays, 1600, "Gorgia", Dec4.AddDays(16))], idea.Evidence);
        Assert.Equal(350, idea.Difference);
        // Another shop is the limit here too.
        await ReadAsync(ShopItem.Saved, Chair(1100) with { ExternalId = "saved", ShopCode = "domino" });
        await using (var db = NewContext())
            await db.ShopItems.Where(i => i.ExternalId == "saved").ExecuteUpdateAsync(s => s.SetProperty(i => i.ProductId, idea.Line.ProductId));
        await JudgeAllAsync();
        Assert.Equal("", await ShownAsync());
    }

    /// <summary>An old price of the shop more than 5 times the price is no discount (docs/PLAN_0.10.md, section 5.2), so no sale is on.</summary>
    [Fact]
    public async Task An_old_price_that_is_not_believed_is_no_sale()
    {
        ShopDraft Chair(decimal price, decimal? old = null) => new("chair", "Chair Oslo", price) { ShopCode = "gorgia", OldPrice = old, KindCode = "furniture" };
        foreach (var day in new[] { 0, 5, 10, 15 })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("gorgia", Chair(1399));
        }
        GoTo(Dec4.AddDays(16));
        await ReadAsync("gorgia", Chair(1049, 6000));
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal([new(ResellReason.OwnHistory, 1399, "Gorgia", Dec4, Dec4.AddDays(15))], idea.Evidence);
        Assert.DoesNotContain(idea.Against, a => a.Code == ResellDoubt.SaleIsOn);
    }

    [Fact]
    public async Task A_price_that_was_always_reduced_is_no_history()
    {
        foreach (var (day, price) in new[] { (0, 100m), (7, 100m), (14, 100m), (20, 100m), (21, 60.5m) })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("gorgia", new ShopDraft("chair", "Chair Oslo", price) { ShopCode = "gorgia", OldPrice = 150, KindCode = "furniture" });
        }
        Assert.Equal("", await ShownAsync());
    }

    [Fact]
    public async Task Some_goods_are_never_an_idea()
    {
        ShopDraft Butter(string shop, decimal price) => new("butter", "კარაქი პრეზიდენტი 1კგ", price) { ShopCode = shop, Barcode = "3228020481426" };
        await ReadAsync("2nabiji", Butter("2nabiji", 25));
        await ReadAsync("zgapari", Butter("zgapari", 40));
        Assert.Equal(25, Assert.Single((await PricesAsync(new(Q: "კარაქი"))).Lines).Price.Price);
        Assert.Equal("", await ShownAsync()); // it does not keep

        await SeeAsync(At("iPlus", 1269, 2099));
        Assert.Equal("SeenBefore:830", await ShownAsync());
        async Task ExpectNoneAsync(Func<Core.Data.AppDbContext, Task> change, Func<Core.Data.AppDbContext, Task> back)
        {
            await using var db = NewContext();
            await change(db);
            Assert.Equal("", await ShownAsync());
            await back(db);
            Assert.Equal("SeenBefore:830", await ShownAsync());
        }
        var id = (await ItemAsync("v1|iPlus")).Id;
        await ExpectNoneAsync(db => db.ShopItems.Where(i => i.Id == id).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, Dec4)), db => db.ShopItems.Where(i => i.Id == id).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, (DateOnly?)null)));
        await ExpectNoneAsync(db => db.ShopItems.Where(i => i.Id == id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CheckSize, true)), db => db.ShopItems.Where(i => i.Id == id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CheckSize, false)));
        await ExpectNoneAsync(db => db.Shops.Where(i => i.Name == "iPlus").ExecuteUpdateAsync(s => s.SetProperty(i => i.PrivateUse, true)), db => db.Shops.Where(i => i.Name == "iPlus").ExecuteUpdateAsync(s => s.SetProperty(i => i.PrivateUse, false)));
        await ExpectNoneAsync(_ => ShopSettingsAsync(new() { HiddenWords = ["dreame"] }), _ => ShopSettingsAsync(new()));
        await ExpectNoneAsync(_ => ShopSettingsAsync(new() { SmallestDifferenceGel = 900 }), _ => ShopSettingsAsync(new()));
    }

    /// <summary>Breezy has one thing for each model, memory and grade.</summary>
    private static ShopDraft Used(string model, string grade, decimal price) => new($"{model}|{grade}", $"{model}, used, grade {grade}", price)
    {
        ShopCode = "breezy", SiteKind = "smartphone", KindCode = "phones", Condition = ShopCondition.Used, Brand = "apple", Stock = ShopStock.InStock, Url = "https://breezy.ge/en/smartphone/x",
    };

    [Fact]
    public async Task Used_ones_stand_next_to_a_new_one_and_change_nothing()
    {
        ShopDraft New(string shop, decimal price, decimal? earlier = null, string title = "Apple iPhone 15 (128GB) Black") => At(shop, price, earlier, title) with { SiteKind = "Phones & gadgets" };
        await SeeAsync(New("iPlus", 2000, 2500), New("MiStore", 2300));
        var before = Assert.Single((await IdeasAsync()).Ideas);
        await ReadAsync("breezy", Used("Apple iPhone 15 128 GB", "A", 1549), Used("Apple iPhone 15 128 GB", "C", 1319), Used("Apple iPhone 15 256 GB", "C", 1389), Used("Apple iPhone 15 Pro 128 GB", "C", 1200));
        var all = await IdeasAsync();
        var idea = Assert.Single(all.Ideas);
        Assert.Empty(all.ToCheck);
        Assert.Equal((before.Reference, before.Difference, before.Line.Price.Verdict), (idea.Reference, idea.Difference, idea.Line.Price.Verdict));
        Assert.Equal([.. before.Evidence, new(ResellReason.Used, 1319, "Breezy", Dec4)], idea.Evidence);
        var page = (await ViewAsync(v => v.GetProductAsync(idea.Line.ProductId, default)))!;
        Assert.Equal([1319m, 1549m], page.Used.Select(u => u.Price));
        Assert.Equal(("Apple iPhone 15 128 GB, used, grade C", "Breezy", Dec4), (page.Used[0].Title, page.Used[0].Shop, page.Used[0].SeenOn));
        Assert.Equal(2, page.ShopCount);
        var used = (await ViewAsync(v => v.GetProductAsync(page.Used[0].ProductId, default)))!;
        Assert.Equal(("phones", 1, 0), (used.Kind, used.ShopCount, used.Used.Count));
    }

    [Theory]
    [InlineData("Apple iPhone 15 (128GB) Black", true)]
    [InlineData("სმარტფონი iPhone 15 128 GB", true)]
    [InlineData("Apple iPhone 15 Plus 128GB", false)]
    [InlineData("Apple iPhone 15+ 128GB", false)]
    [InlineData("Apple iPhone 15 256GB", false)]
    [InlineData("Apple iPhone 16 128GB", false)]
    [InlineData("Apple iPhone 15", false)] // nobody knows how much memory
    public async Task The_same_model_has_the_same_words_and_memory(string title, bool same)
    {
        await SeeAsync(At("iPlus", 2000, title: title) with { SiteKind = "Phones & gadgets", Brand = "Apple" });
        await ReadAsync("breezy", Used("Apple iPhone 15 128 GB", "A", 1549));
        var product = (await ReadAsync(db => db.ShopItems.SingleAsync(i => i.ReadOn == SourceCodes.Pricechek))).ProductId;
        Assert.Equal(same, (await ViewAsync(v => v.GetProductAsync(product, default)))!.Used.Count == 1);
    }

    [Theory]
    [InlineData("Samsung Galaxy S25 12/256GB Black", 1)]
    [InlineData("Samsung Galaxy S25 Edge 12/256GB Black", 0)]
    public async Task An_edge_is_another_model(string title, int used)
    {
        await SeeAsync(At("iPlus", 2000, title: title) with { SiteKind = "Phones & gadgets", Brand = "Samsung" });
        await ReadAsync("breezy", Used("Samsung Galaxy S25 256 GB", "A", 1549) with { Brand = "samsung" });
        var product = (await ReadAsync(db => db.ShopItems.SingleAsync(i => i.ReadOn == SourceCodes.Pricechek))).ProductId;
        Assert.Equal(used, (await ViewAsync(v => v.GetProductAsync(product, default)))!.Used.Count);
    }

    [Fact]
    public async Task Ideas_for_some_money()
    {
        await SeeAsync(At("iPlus", 1269, 2099), At("iPlus", 90, 120, "Dreame brush", "v2"), At("iPlus", 400, 500, "Dreame mop", "v3"));
        Assert.Equal([830m, 100m, 30m], (await IdeasAsync()).Ideas.Select(i => i.Difference));
        Assert.Equal([100m, 30m], (await IdeasAsync(new(Money: 400))).Ideas.Select(i => i.Difference));
        Assert.Equal([30m, 100m, 830m], (await IdeasAsync(new(Sort: "price"))).Ideas.Select(i => i.Difference));
        Assert.Equal([830m], (await IdeasAsync(new(Min: 200))).Ideas.Select(i => i.Difference));
        Assert.Empty((await IdeasAsync(new(Evidence: ResellReason.OtherShop))).Ideas);
        Assert.Equal((0, new(100, 1)), await IdeasAsync(new(Money: 50)) is var none ? (none.Total, none.Next) : default);
        Assert.Equal((Dec4, 0, 3, null), await IdeasAsync() is var all ? (all.HistorySince, all.LookedAt, all.ToLookAt, all.LookedAllOn) : default);
        await SaveAsync(new ShopListState { SourceCode = SourceCodes.Pricechek, Key = "p/v2", RoundDoneOn = Dec4 });
        Assert.Equal(1, (await IdeasAsync()).LookedAt);
        Assert.Equal([830m, 100m, 30m], (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks.Single(b => b.Code == "ideas").Ideas.Select(i => i.Difference));
        // Home takes the money of the niches.
        await ShopSettingsAsync(new() { Niches = new() { Money = 400 } });
        var home = (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks.Single(b => b.Code == "ideas");
        Assert.Equal(("400", 2), (home.Value, home.Total));
        Assert.Equal([100m, 30m], home.Ideas.Select(i => i.Difference));
    }

    [Fact]
    public async Task The_calculator_offers_only_prices_that_no_shop_is_below()
    {
        await SeeAsync(At("iPlus", 1049, 1999), At("MiStore", 1199));
        var id = (await ItemAsync("v1|iPlus")).ProductId;
        var sum = await ResellAsync(s => s.CalculateAsync(new(id, Categories.General, 2, 1049, 40, 5, 1150, Dec4, new(2027, 6, 1)), default));
        Assert.Equal((2138m, 1125.27m, 47m, 179), (sum.TiedUp, sum.BreakEven, sum.LeftOver, sum.Days));
        Assert.Equal([("iPlus", 1049m), ("MiStore", 1199m)], sum.ShopsNow.Select(s => (s.ShopName, s.Price)));
        Assert.Equal([1199m], sum.Choices.Select(c => c.AmountGel!.Value));
        var empty = await ResellAsync(s => s.CalculateAsync(new(null, Categories.General, 1, 100), default));
        Assert.Equal((100m, 100m, null, null, false), (empty.TiedUp, empty.BreakEven, empty.LeftOver, empty.Days, empty.CostsSet));
    }

    // ---- one shop on its own site and on pricechek.ge ----

    private async Task ReadAltaAsync(decimal own, decimal there, decimal earlier)
    {
        await SeeAsync(At("Alta", there, earlier) with { ShopRef = "alta:49161" });
        await ReadAsync("alta", new ShopDraft("49161", "Styler Dreame (another title)", own) { ShopCode = "alta", KindCode = "small-appliances" });
        Assert.Equal((await ItemAsync("v1|Alta")).ProductId, (await ItemAsync("49161")).ProductId);
        Assert.Equal(1, (await ViewAsync(v => v.GetProductAsync(ProductId(), default)))!.ShopCount);
        long ProductId() => NewContext().ShopItems.Single(i => i.ExternalId == "49161").ProductId;
    }

    [Fact]
    public async Task With_the_same_price_the_question_stays()
    {
        await ReadAltaAsync(399, 399, 829);
        Assert.Equal((ShopVerdict.CheckFirst, "check:430"), ((await ItemAsync("49161")).Verdict, await ShownAsync()));
    }

    [Fact]
    public async Task With_the_same_price_the_earlier_price_stays()
    {
        await ReadAltaAsync(1269, 1269, 2099);
        Assert.Equal("SeenBefore:830", await ShownAsync());
        Assert.Equal("alta", Assert.Single((await IdeasAsync()).Ideas).Line.Price.ShopCode);
    }

    [Fact]
    public async Task With_another_price_the_earlier_one_says_nothing()
    {
        await ReadAltaAsync(1299, 1269, 2099);
        Assert.Equal("", await ShownAsync());
    }
}
