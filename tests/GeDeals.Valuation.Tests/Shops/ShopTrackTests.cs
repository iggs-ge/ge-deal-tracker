using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>"Track this price" (docs/PLAN_0.8.md, section 6): a line without a goal, any fall, look again.</summary>
public class ShopTrackTests(TestDatabase database) : ShopTest(database)
{
    private static readonly Dictionary<string, ShopRound> Rounds = new() { ["dressup"] = new(5, null, 0), ["pricechek"] = new(1, null, 0), ["ekalata"] = new(1, null, 0) };

    private static ShopDraft Jacket(decimal price, decimal? old = null, string id = "jacket", string shop = "dressup") =>
        new(id, "Puma Jacket 849", price) { ShopCode = shop, KindCode = "jackets", Brand = "Puma", OldPrice = old };

    private async Task<int> TrackAsync(Action<ShopTarget>? change = null, string id = "jacket")
    {
        await using var db = NewContext();
        var target = new ShopTarget { ProductId = (await ItemAsync(id)).ProductId, AnyFall = true, CreatedAt = Time.GetUtcNow() };
        change?.Invoke(target);
        await new ShopTargetService(db, new AlertDispatcher(db, Telegram, Time), Time).StartAsync(target, default);
        db.Add(target);
        await db.SaveChangesAsync();
        return target.Id;
    }

    private Task<List<Alert>> AlertsAsync() => ReadAsync(db => db.Alerts.AsNoTracking().OrderBy(a => a.Id).ToListAsync());
    private async Task<ShopTargetDto> TargetAsync() => Assert.Single(await ViewAsync(v => v.GetTargetsAsync(Rounds, default)));

    private async Task ReadOnAsync(int day, params ShopDraft[] drafts)
    {
        GoTo(Dec4.AddDays(day));
        await ReadAsync("dressup", drafts);
    }

    [Fact]
    public async Task Any_fall_below_everything_since_the_start_is_told_once_a_day()
    {
        await ReadAsync("dressup", Jacket(100));
        await TrackAsync();
        Assert.Equal(100, (await TargetAsync()).StartPrice);
        foreach (var (day, price, alerts) in new[]
                 {
                     (1, 100m, 0), (2, 120m, 0), (3, 100m, 0), // back to the start is no fall
                     (4, 99.5m, 0), // less than 1%
                     (5, 95m, 1), (6, 95m, 1), (7, 110m, 1), (8, 95m, 1), (9, 94.5m, 1), (10, 90m, 2),
                 })
        {
            await ReadOnAsync(day, Jacket(price));
            Assert.Equal((day, alerts), (day, (await AlertsAsync()).Count));
        }
        await ReadAsync("dressup", Jacket(80)); // the same day
        Assert.Equal(2, (await AlertsAsync()).Count);
        await ReadOnAsync(11, Jacket(80));
        var last = (await AlertsAsync())[^1];
        Assert.Equal((3, "fall", AlertKind.ShopPrice), ((await AlertsAsync()).Count, last.Code, last.Kind));
        Assert.Contains("80 GEL", last.Text);
    }

    [Fact]
    public async Task Tetris_are_no_fall()
    {
        await ReadAsync("dressup", Jacket(1));
        await TrackAsync();
        await ReadOnAsync(1, Jacket(0.96m));
        Assert.Empty(await AlertsAsync());
        await ReadOnAsync(2, Jacket(0.95m));
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task Without_a_goal_nothing_is_told()
    {
        await ReadAsync("dressup", Jacket(100));
        await TrackAsync(t => t.AnyFall = false);
        await ReadOnAsync(1, Jacket(50));
        Assert.Empty(await AlertsAsync());
        Assert.Equal((100m, 50m, false), await TargetAsync() is var t ? (t.StartPrice, t.Lowest, t.Reached) : default);
    }

    [Fact]
    public async Task A_kind_without_a_price_says_when_there_is_one()
    {
        await using (var db = NewContext())
        {
            db.Add(new ShopTarget { KindCode = "laptops", AnyFall = true, CreatedAt = Time.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        await EvaluateTargetsAsync();
        Assert.Empty(await AlertsAsync());
        ShopDraft Laptop(decimal price) => new("l", "Lenovo laptop", price) { ShopCode = "dressup", KindCode = "laptops" };
        await ReadOnAsync(1, Laptop(1500));
        Assert.Single(await AlertsAsync());
        Assert.Equal(1500, (await TargetAsync()).StartPrice);
        await ReadOnAsync(2, Laptop(1500));
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task The_line_from_the_first_known_price()
    {
        await ReadAsync("dressup", Jacket(200));
        await ReadOnAsync(2, Jacket(150));
        await TrackAsync();
        await ReadOnAsync(3, Jacket(150));
        await ReadOnAsync(5, Jacket(170));
        await ReadOnAsync(6, Jacket(140));
        await ReadOnAsync(8, Jacket(140));
        var target = await TargetAsync();
        // The 200 of before it began is in it too: tracking a product begins with all that we know of it. What changed since the start is said apart.
        // Nobody looked on days 1 and 4: the line ends before them and begins again after them (docs/PLAN_0.12.md, section 4.2).
        Assert.Equal([new(Dec4, 200), new(Dec4.AddDays(2), 150, AfterGap: true), new(Dec4.AddDays(3), 150), new(Dec4.AddDays(5), 170, AfterGap: true), new(Dec4.AddDays(6), 140), new(Dec4.AddDays(8), 140)], target.Points);
        Assert.Equal((150m, 140m, Dec4.AddDays(6), 200m, Dec4, 6), (target.StartPrice, target.Lowest, target.LowestOn, target.Highest, target.HighestOn, target.DaysSeen));
        Assert.Equal(Dec4.AddDays(2), TbilisiTime.DayOf(target.CreatedAt));
        Assert.Equal((TrackState.ReadToday, Dec4.AddDays(13)), (target.State, target.NextOn));
    }

    [Fact]
    public async Task A_from_price_is_not_in_the_line_of_an_exact_one()
    {
        await ReadAsync("dressup", Jacket(200));
        await TrackAsync();
        await ReadOnAsync(1, Jacket(90) with { PriceFrom = true });
        await ReadOnAsync(2, Jacket(190));
        Assert.Equal([new(Dec4, 200), new(Dec4.AddDays(2), 190, AfterGap: true)], (await TargetAsync()).Points);
    }

    [Fact]
    public async Task Each_state_of_a_card()
    {
        await ReadAsync("dressup", Jacket(200));
        await TrackAsync();
        GoTo(Dec4.AddDays(3));
        Assert.Equal((TrackState.Waiting, Dec4.AddDays(5)), await TargetAsync() is var waits ? (waits.State, waits.NextOn) : default);
        GoTo(Dec4.AddDays(7)); // its turn has passed, and it was not in its list
        Assert.Equal((TrackState.OnlyInLists, null), await TargetAsync() is var lists ? (lists.State, lists.NextOn) : default);
        await using (var db = NewContext())
        {
            await db.ShopItems.ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, Dec4.AddDays(6)));
            Assert.Equal(TrackState.NotInOffers, (await TargetAsync()).State);
            await db.Sources.Where(s => s.Code == "dressup").ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedAt, Time.GetUtcNow()));
            Assert.Equal(TrackState.SiteStopped, (await TargetAsync()).State);
        }
    }

    [Fact]
    public async Task What_the_page_of_the_product_says_stands_before_the_list()
    {
        await ReadAsync("dressup", Jacket(200));
        await TrackAsync();
        var item = await ReadAsync(db => db.ShopItems.AsNoTracking().SingleAsync());
        async Task<(TrackState?, DateOnly?)> StateAsync(ShopNextLook look)
        {
            var target = (await ViewAsync(v => v.GetTargetsAsync(new Dictionary<string, ShopRound> { ["dressup"] = new(5, null, 0) { Looks = new Dictionary<long, ShopNextLook> { [item.Id] = look } } }, default))).Single();
            return (target.State, target.NextOn);
        }
        Assert.Equal((TrackState.ReadToday, Dec4.AddDays(1)), await StateAsync(new(Dec4.AddDays(1))));
        GoTo(Dec4.AddDays(7));
        Assert.Equal((TrackState.Waiting, Dec4.AddDays(8)), await StateAsync(new(Dec4.AddDays(8))));
        Assert.Equal((TrackState.NotAllowed, null), await StateAsync(new(null, NotAllowed: true)));
        Assert.Equal((TrackState.PageGone, Dec4.AddDays(8)), await StateAsync(new(Dec4.AddDays(8), GoneSince: Dec4.AddDays(7))));
        await using var db = NewContext();
        await db.ShopItems.ExecuteUpdateAsync(s => s.SetProperty(i => i.GoneOn, Dec4.AddDays(6)));
        Assert.Equal((TrackState.Waiting, Dec4.AddDays(8)), await StateAsync(new(Dec4.AddDays(8)))); // it left the offers, and its page still has a price
        Assert.Equal((TrackState.PageGone, null), await StateAsync(new(null, GoneSince: Dec4.AddDays(4))));
    }

    [Fact]
    public async Task What_the_customer_typed_needs_the_customer_again()
    {
        await using (var db = NewContext())
            await new ShopIngestor(db).TypeAsync(new("", "Nutella 350g", 9.95m) { ShopName = "Bazari", KindCode = "sweets", Place = ShopPlace.Typed }, null, Time.GetUtcNow(), default);
        var item = await ReadAsync(db => db.ShopItems.AsNoTracking().SingleAsync());
        await TrackAsync(t => t.LookAgainDays = 7, item.ExternalId);
        Assert.Equal((9.95m, 9.95m, TrackState.ReadToday), await TargetAsync() is var now ? (now.StartPrice, now.Now!.Price.Price, now.State) : default);
        GoTo(Dec4.AddDays(6));
        await EvaluateTargetsAsync();
        Assert.Empty(await AlertsAsync());
        Assert.Equal((TrackState.Waiting, Dec4.AddDays(7)), await TargetAsync() is var waits ? (waits.State, waits.NextOn) : default);

        GoTo(Dec4.AddDays(7));
        await EvaluateTargetsAsync();
        GoTo(Dec4.AddDays(8));
        await EvaluateTargetsAsync();
        Assert.Equal("look", Assert.Single(await AlertsAsync()).Code); // once
        Assert.Equal(TrackState.YouMustLook, (await TargetAsync()).State);

        await using (var db = NewContext())
            Assert.NotNull(await new ShopIngestor(db).LookAsync(item.Id, null, ShopStock.Unknown, Time.GetUtcNow(), default));
        Assert.Equal((9.95m, 2, TrackState.ReadToday), await TargetAsync() is var same ? (same.Now!.Price.Price, same.DaysSeen, same.State) : default);
        GoTo(Dec4.AddDays(15));
        await EvaluateTargetsAsync();
        Assert.Equal(2, (await AlertsAsync()).Count); // this look is asked for again
    }

    [Fact]
    public async Task A_product_has_one_name_in_my_list_and_in_its_message()
    {
        ShopDraft Coat(decimal price) => Jacket(price) with { MakerCode = "849-A" };
        await ReadAsync("dressup", Coat(100));
        await TrackAsync();
        await ReadOnAsync(5, Coat(90));
        var name = (await TargetAsync()).Name;
        // As in search and on the product page (docs/PLAN_0.12.md, section 6, finding 7). "849-A" is the shop's article code, no model: the Latin title stays.
        Assert.Equal("Puma Jacket 849", name);
        Assert.Contains(name, (await AlertsAsync())[^1].Text);
    }

    [Fact]
    public async Task Remind_me_in_august()
    {
        await ReadAsync("dressup", Jacket(100));
        await TrackAsync(t => (t.ProductId, t.KindCode, t.AnyFall, t.RemindMonth) = (null, "boots", false, 8));
        foreach (var (day, alerts) in new[] { (new DateOnly(2027, 7, 31), 0), (new(2027, 8, 1), 1), (new(2027, 8, 2), 1), (new(2027, 9, 1), 1), (new(2028, 8, 3), 2) })
        {
            GoTo(day);
            await EvaluateTargetsAsync();
            Assert.Equal((day, alerts), (day, (await AlertsAsync()).Count));
        }
        Assert.Equal(("month", "You wanted to look in August\nBoots"), (await AlertsAsync())[0] is var told ? (told.Code, told.Text) : default);
    }

    [Fact]
    public async Task One_brand_in_two_spellings_is_one_brand()
    {
        await ReadAsync("dressup", Jacket(100), Jacket(90, id: "b") with { Title = "Other 1", Brand = "PUMA" }, Jacket(80, id: "c") with { Title = "Other 2", Brand = "Puma" });
        await using (var db = NewContext())
            await db.ShopProducts.Where(p => p.Items.Any(i => i.ExternalId == "b")).ExecuteUpdateAsync(s => s.SetProperty(p => p.Brand, "PUMA"));
        var list = await PricesAsync(new(Kind: "jackets", Brand: "puma"));
        Assert.Equal((3, "Puma", 3), (list.Total, Assert.Single(list.Brands).Name, list.Brands[0].Count));
        var preview = await ViewAsync(v => v.PreviewAsync(new() { KindCode = "jackets", Brand = "Puma" }, default));
        Assert.Equal((3, 80m, 90m, 100m), (preview.PriceCount, preview.Lowest, preview.Middle, preview.Highest));
        Assert.Equal(["Puma"], preview.Brands);
    }

    [Fact]
    public async Task A_product_with_a_doubtful_size_stays_in_my_list()
    {
        await ReadAsync("dressup", Jacket(100));
        await TrackAsync();
        await using (var db = NewContext())
            await db.ShopItems.ExecuteUpdateAsync(s => s.SetProperty(i => i.CheckSize, true));
        Assert.Equal((100m, true), (await TargetAsync()).Now!.Price is var price ? (price.Price, price.CheckSize) : default);
    }

    [Fact]
    public async Task One_thing_in_ten_tastes_counts_once_in_the_middle()
    {
        ShopDraft Milk(string id, decimal price, string brand, string shop = "2nabiji") => new(id, $"რძე {id} 1ლ", price) { ShopCode = shop, Brand = brand, KindCode = "milk" };
        await ReadAsync("2nabiji", [.. Enumerable.Range(1, 10).Select(i => Milk("t" + i, 2, "Santino")), .. Enumerable.Range(1, 8).Select(i => Milk("o" + i, 4, "Maker " + (char)('a' + i)))]);
        var cheap = await ItemAsync("t1");
        Assert.Contains(cheap.Facts, f => f is { Code: ShopFactCode.UnitBelowKind, Price: 4, Count: 9 });
    }

    [Fact]
    public async Task Home_blocks_with_what_is_cheaper_to_sell_and_one_kind()
    {
        await ReadAsync("dressup", Jacket(100), Jacket(70, id: "b") with { Title = "Other coat" });
        await TrackAsync();
        var product = (await ItemAsync("jacket")).ProductId;
        await SaveAsync(
            new Flip { Title = "Jacket", Category = Categories.General, BuyPriceGel = 200, Pieces = 2, BoughtAt = Dec4, ShopProductId = product },
            new Flip { Title = "Plan", Category = Categories.General, BuyPriceGel = 200, BoughtAt = Dec4, Planned = true });
        await ShopSettingsAsync(new()
        {
            Kinds = ["food"], SavedSearches = [new("Boots, 42", "/shops/kind/boots?size=42")],
            Blocks = [new("kind", true, 10, "jackets"), new("cheaper", true), new("toSell", true, 3), new("search", true, 5, "Boots, 42"), new("search", true, 5, "gone"), new("kind", true, 3, "boots")],
        });
        async Task<List<ShopHomeBlockDto>> BlocksAsync() => [.. (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks];
        var blocks = await BlocksAsync();
        Assert.Equal(["kind jackets 2", "cheaper  0", "toSell  1", "search Boots, 42 0", "kind boots 0"], blocks.Select(b => $"{b.Code} {b.Value} {b.Total}"));
        Assert.Equal((2, "Jacket", "Dressup", 100m), (blocks[0].Lines.Count, blocks[2].Flips[0].Title, blocks[2].Flips[0].ShopNow!.ShopName, blocks[2].Flips[0].ShopNow!.Price));
        await ReadOnAsync(1, Jacket(60));
        blocks = await BlocksAsync();
        Assert.Equal((1, 60m, true), (blocks[1].Total, blocks[1].Targets[0].Now!.Price.Price, blocks[2].Flips[0].BelowBreakEven));
    }
}
