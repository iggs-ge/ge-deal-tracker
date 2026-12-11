using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>"Hold or sell" (docs/PLAN_0.9.md, section 6.5): facts of each purchase with pieces left, and the messages breakEven and sellBy.</summary>
public class FlipHoldTests(TestDatabase database) : ShopTest(database)
{
    private static readonly DateOnly Dec20 = new(2026, 12, 20), Feb1 = new(2027, 2, 1);

    private static ShopDraft Phone(string shop, decimal price) => new($"{shop}-i15", "Apple iPhone 15 128GB", price)
    {
        ShopCode = shop, KindCode = "phones", Brand = "Apple", Barcode = ShopData.RealBarcode(194253000001), Stock = ShopStock.InStock, Url = $"https://{shop}.example.com/i15",
    };

    /// <summary>2 pieces at 1,049 ₾, costs 40 ₾, fee 5%: break-even 1,125.27 ₾.</summary>
    private static Flip Purchase(long? product, string title = "iPhone 15 128GB") => new()
    {
        Title = title, Category = Categories.Electronics, BuyPriceGel = 2_098, Pieces = 2, ActualCosts = [new() { Name = "Transport", AmountGel = 40 }],
        SellingFeePct = 5, BoughtAt = Dec20, SellBy = Feb1, ShopProductId = product, BoughtWhere = "Gorgia",
    };

    /// <summary>Each day from first to last, as the worker does: read, judge, then tell.</summary>
    private async Task ReadDaysAsync(DateOnly first, DateOnly last, Func<DateOnly, decimal> price, string shop = "gorgia", bool tell = false)
    {
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            GoTo(day);
            await ReadAsync(shop, Phone(shop, price(day)));
            if (tell)
                await TellAsync();
        }
    }

    private async Task<long> ProductAsync() => (await ItemAsync("gorgia-i15")).ProductId;

    private async Task<int> AddAsync(Flip flip)
    {
        await SaveAsync(flip);
        return flip.Id;
    }

    private async Task TellAsync()
    {
        await using var db = NewContext();
        await new FlipService(db, new AlertDispatcher(db, Telegram, Time), Time).TellAsync(default);
    }

    private async Task<FlipsDto> ListAsync()
    {
        await using var db = NewContext();
        return await new FlipService(db, new AlertDispatcher(db, Telegram, Time), Time).ListAsync(default);
    }

    private async Task<FlipHoldDto> HoldAsync(int id) => (await ListAsync()).Items.Single(x => x.Id == id).Hold!;

    private Task<List<Alert>> AlertsAsync() => ReadAsync(db => db.Alerts.AsNoTracking().OrderBy(a => a.Id).ToListAsync());

    [Fact]
    public async Task Shops_below_the_line_are_told_once_and_again_only_after_a_day_at_or_above_it()
    {
        await ReadDaysAsync(Dec4, Dec20, _ => 1_049);
        var id = await AddAsync(Purchase(await ProductAsync()));

        // Day 0: he bought at the cheapest shop. 1,049 is below his break-even, and that is no news.
        await TellAsync();
        Assert.Empty(await AlertsAsync());
        var first = await HoldAsync(id);
        Assert.Equal((1_049m, 1_049m, false, false, HoldDirection.Steady, 43, 0), (first.BoughtDayPrice, first.Line, first.BelowLine, first.LowestSinceBought, first.Direction, first.DaysLeft, first.DaysHeld));
        Assert.Equal(1_125.27m, (await ListAsync()).Items.Single().BreakEvenGel);

        await ReadDaysAsync(Dec20.AddDays(1), new(2026, 12, 27), _ => 1_049, tell: true);
        Assert.Empty(await AlertsAsync());
        await ReadDaysAsync(new(2026, 12, 28), new(2027, 1, 10), d => d.Day == 10 ? 999 : 1_029, tell: true);
        var alert = Assert.Single(await AlertsAsync());
        Assert.Equal((AlertKind.ShopPrice, FlipHold.BreakEvenCode, id), (alert.Kind, alert.Code, alert.FlipId));
        Assert.Equal(new DateOnly(2026, 12, 28), TbilisiTime.DayOf(alert.CreatedAt));

        var hold = await HoldAsync(id);
        Assert.Equal((HoldDirection.Falling, 1_049m, 999m, true, true, 22, 21, 2_138m, 1, null),
            (hold.Direction, hold.From, hold.To, hold.LowestSinceBought, hold.BelowLine, hold.DaysLeft, hold.DaysHeld, hold.TiedUpLeft, hold.Order, hold.JudgeOn));

        await TellAsync(); // a second run of the day
        Assert.Single(await AlertsAsync());
        await ReadDaysAsync(new(2027, 1, 11), new(2027, 1, 11), _ => 1_060, tell: true);
        Assert.Single(await AlertsAsync());
        await ReadDaysAsync(new(2027, 1, 12), new(2027, 1, 12), _ => 999, tell: true);
        var again = (await AlertsAsync())[^1];
        Assert.Equal(2, (await AlertsAsync()).Count);
        Assert.Equal("iPhone 15 128GB\nShops now ask 999 GEL, less than your break-even 1,125.27 GEL and less than on the day you bought (1,049 GEL). 2 left.", again.Text);

        // Deleting the purchase keeps its messages.
        await using (var db = NewContext())
            await db.Flips.Where(f => f.Id == id).ExecuteDeleteAsync();
        Assert.All(await AlertsAsync(), a => Assert.Null(a.FlipId));
    }

    /// <summary>docs/PLAN_0.13.md, section 7.4, test 7: the phone gets the shop's price and its age, never what he paid or needs.</summary>
    [Fact]
    public async Task On_the_phone_hold_or_sell_never_shows_his_buying_price_or_break_even()
    {
        await ReadDaysAsync(Dec4, Dec20, _ => 1_049);
        await AddAsync(Purchase(await ProductAsync()));
        await PhoneOnAsync(PhoneKind.Hold);
        await ReadDaysAsync(Dec20.AddDays(1), new(2026, 12, 28), d => d.Day == 28 ? 999 : 1_049, tell: true);

        var sent = Assert.Single(Telegram.Sent);
        Assert.Equal("Hold or sell: Shops now ask 999 ₾ for iPhone 15 128GB (seen today), below what you need. Your numbers are in the app.", sent);
        foreach (var his in new[] { "1,049", "1049", "1,125", "1125", "2,098", "2098", "2,138", "40" })
            Assert.DoesNotContain(his, sent);
        Assert.Contains("break-even 1,125.27 GEL", Assert.Single(await AlertsAsync()).Text); // the app keeps his numbers
    }

    [Fact]
    public async Task The_line_is_the_cheapest_shop_of_the_day_he_bought_also_when_he_paid_more()
    {
        foreach (var day in new[] { Dec20.AddDays(-1), Dec20 })
        {
            GoTo(day);
            await ReadAsync("gorgia", Phone("gorgia", 1_049));
            await ReadAsync("alta", Phone("alta", 1_029));
        }
        var id = await AddAsync(Purchase(await ProductAsync()));
        GoTo(Dec20.AddDays(1));
        await ReadAsync("gorgia", Phone("gorgia", 1_049));
        await ReadAsync("alta", Phone("alta", 1_040));
        await TellAsync();

        Assert.Empty(await AlertsAsync());
        var hold = await HoldAsync(id);
        Assert.Equal((1_029m, 1_029m, false, 1_040m), (hold.BoughtDayPrice, hold.Line, hold.BelowLine, hold.To));
    }

    [Fact]
    public async Task A_shop_that_is_no_evidence_below_the_line_is_not_told()
    {
        await ReadDaysAsync(Dec20.AddDays(-1), Dec20, _ => 1_049);
        await AddAsync(Purchase(await ProductAsync()));
        GoTo(Dec20.AddDays(1));
        await ReadAsync("gorgia", Phone("gorgia", 1_049));
        await ReadAsync("gadget", Phone("gadget", 900));
        await using (var db = NewContext())
            await db.Shops.Where(s => s.Code == "gadget").ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
        await TellAsync();

        Assert.Empty(await AlertsAsync());
        var flip = (await ListAsync()).Items.Single();
        Assert.Equal((false, 1_049m), (flip.Hold!.BelowLine, flip.ShopNow!.Price));
        Assert.Equal((1_049m, false), (flip.Hold.To, flip.Hold.LowestSinceBought)); // the same shops as "Shops now"
    }

    [Fact]
    public async Task Not_the_lowest_since_he_bought_after_a_lower_dip()
    {
        await ReadDaysAsync(Dec20.AddDays(-1), Dec20, _ => 1_049);
        var id = await AddAsync(Purchase(await ProductAsync()));
        await ReadDaysAsync(Dec20.AddDays(1), Dec20.AddDays(3), d => d.Day == 21 ? 990 : d.Day == 22 ? 1_049 : 1_000);
        var hold = await HoldAsync(id);
        Assert.Equal((1_000m, false), (hold.To, hold.LowestSinceBought));
        await ReadDaysAsync(Dec20.AddDays(4), Dec20.AddDays(4), _ => 990);
        Assert.True((await HoldAsync(id)).LowestSinceBought); // as low as the dip
    }

    [Fact]
    public async Task The_home_block_to_sell_has_the_facts_and_the_order_of_hold_or_sell()
    {
        await ReadDaysAsync(Dec20.AddDays(-1), Dec20, _ => 1_049);
        var phone = await AddAsync(Purchase(await ProductAsync()));
        var late = Purchase(null, "Dreame Styler");
        late.SellBy = Dec20.AddDays(-1);
        var styler = await AddAsync(late);
        await ShopSettingsAsync(new() { Blocks = [new("toSell", true, 3)] });

        var block = (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks.Single(b => b.Code == "toSell");
        Assert.Equal([(styler, 1), (phone, 2)], block.Flips.Select(x => (x.Id, x.Hold!.Order)));
        Assert.False(block.Flips[1].Hold!.BelowLine); // day 0: he bought at the cheapest shop, and that is no news
    }

    [Fact]
    public void The_day_he_gave_says_one_day()
    {
        var x = Purchase(null);
        var hold = new FlipHoldDto(1_049, 1_049, false, false, HoldDirection.TooEarly, null, null, null, -1, 1, 2_138, 1);
        Assert.Equal("iPhone 15 128GB\nThe day you gave was 1 February. 2 left, 2,138 GEL tied up for 1 day.", FlipHold.SellBy(x, hold, told: false)!.Text);
    }

    [Fact]
    public async Task The_direction_waits_for_14_days_and_3_looks()
    {
        var dec5 = Dec4.AddDays(1);
        var galaxy = new ShopDraft("gorgia-s24", "Samsung Galaxy S24 128GB", 2_000) { ShopCode = "gorgia", KindCode = "phones", Brand = "Samsung", Stock = ShopStock.InStock, Url = "https://gorgia.example.com/s24" };
        GoTo(dec5);
        await ReadAsync("gorgia", galaxy);
        await ReadDaysAsync(dec5, dec5.AddDays(5), _ => 500);
        var id = await AddAsync(Purchase(await ProductAsync()));
        var other = await AddAsync(Purchase((await ItemAsync("gorgia-s24")).ProductId, "Galaxy"));
        await using (var db = NewContext())
            await db.Flips.ExecuteUpdateAsync(s => s.SetProperty(f => f.BoughtAt, dec5));
        var early = await HoldAsync(id);
        Assert.Equal((HoldDirection.TooEarly, new DateOnly(2026, 12, 19), (decimal?)null, 500m), (early.Direction, early.JudgeOn, early.From, early.To));

        // 14 days, but read only twice.
        GoTo(new(2026, 12, 19));
        await ReadAsync("gorgia", galaxy);
        var two = await HoldAsync(other);
        Assert.Equal((HoldDirection.TooEarly, (DateOnly?)null, 2_000m), (two.Direction, two.JudgeOn, two.To));
    }

    [Fact]
    public async Task The_day_he_gave_is_told_once_and_never_for_a_plan_or_what_is_sold()
    {
        GoTo(Dec20);
        var id = await AddAsync(Purchase(null, "Dreame Styler"));
        var sold = Purchase(null, "Sold");
        sold.Sales = [new(Dec20, 2, 2_400, null)];
        await AddAsync(sold);
        var plan = Purchase(null, "Planned");
        plan.Planned = true;
        await AddAsync(plan);

        GoTo(Feb1);
        await TellAsync();
        Assert.Empty(await AlertsAsync());
        Assert.Equal(0, (await HoldAsync(id)).DaysLeft);

        GoTo(Feb1.AddDays(1));
        await TellAsync();
        var alert = Assert.Single(await AlertsAsync());
        Assert.Equal((FlipHold.SellByCode, id, "Dreame Styler\nThe day you gave was 1 February. 2 left, 2,138 GEL tied up for 44 days."), (alert.Code, alert.FlipId, alert.Text));
        var hold = await HoldAsync(id);
        Assert.Equal((-1, 44, HoldDirection.TooEarly, (DateOnly?)null, 1_049m), (hold.DaysLeft, hold.DaysHeld, hold.Direction, hold.JudgeOn, hold.BoughtDayPrice));
        Assert.Equal((false, false, (decimal?)null), (hold.BelowLine, hold.LowestSinceBought, hold.To)); // no product of shops: no shop line and no breakEven
        var list = await ListAsync();
        Assert.Null(list.Items.Single(x => x.Title == "Sold").Hold);
        Assert.Null(list.Items.Single(x => x.Title == "Planned").Hold);

        GoTo(Feb1.AddDays(2));
        await TellAsync();
        Assert.Single(await AlertsAsync());
    }

    [Theory]
    [InlineData(1_030, HoldDirection.Rising)]
    [InlineData(1_029, HoldDirection.Steady)]
    [InlineData(971, HoldDirection.Steady)]
    [InlineData(970, HoldDirection.Falling)]
    public void Three_percent_exactly_is_a_direction(decimal to, HoldDirection direction) => Assert.Equal(direction, FlipHold.DirectionOf(1_000, to));

    [Fact]
    public void Past_the_day_then_below_the_line_then_falling_then_fewest_days_left_then_the_longest_held()
    {
        static FlipHoldDto Hold(int? left, bool below = false, HoldDirection direction = HoldDirection.Steady, int held = 10) =>
            new(100, 100, below, false, direction, null, null, null, left, held, 100, 0);
        var ranked = FlipHold.Ranked([
            (1, Hold(30, held: 40)), (2, Hold(null, held: 50)), (3, Hold(20)), (4, Hold(40, direction: HoldDirection.Falling)), (5, Hold(50, below: true)), (6, Hold(-3)), (7, Hold(30, held: 45)),
        ]);
        Assert.Equal([6, 5, 4, 3, 7, 1, 2], ranked.OrderBy(x => x.Value.Order).Select(x => x.Key));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], ranked.Values.Select(h => h.Order).Order());
    }
}
