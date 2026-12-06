using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>"Tell me when": every sentence of docs/PRODUCT_SHOPS.md, section 6.6.</summary>
public class ShopTargetTests(TestDatabase database) : ShopTest(database)
{
    private static ShopTarget Cola(decimal amount) => new() { KindCode = "cola", Amount = amount };

    /// <summary>A cola of a known brand. The same in every shop.</summary>
    private static ShopDraft Pepsi(string shop, decimal price) => new($"{shop}-pepsi", "\"პეპსი\" 2,0ლ", price) { ShopCode = shop, Barcode = "4860001880034", Url = "https://example.com/pepsi" };

    private async Task<int> AddAsync(ShopTarget target)
    {
        await using var db = NewContext();
        await new ShopTargetService(db, new AlertDispatcher(db, Telegram, Time), Time).StartAsync(target, default);
        db.Add(target);
        await db.SaveChangesAsync();
        return target.Id;
    }

    private Task<List<Alert>> AlertsAsync() => ReadAsync(db => db.Alerts.AsNoTracking().Where(a => a.Kind == AlertKind.ShopPrice).OrderBy(a => a.Id).ToListAsync());

    private async Task ExpectAsync(int alerts, DateOnly day, string shop, decimal price)
    {
        GoTo(day);
        await ReadAsync(shop, Pepsi(shop, price));
        Assert.Equal(alerts, (await AlertsAsync()).Count);
    }

    [Fact]
    public async Task What_is_reached_already_is_no_news()
    {
        await ReadAsync("2nabiji", Pepsi("2nabiji", 2.5m));
        await AddAsync(Cola(3));
        Assert.True((await ViewAsync(v => v.GetTargetsAsync(null, default))).Single().Reached);
        await ExpectAsync(0, Dec4.AddDays(1), "2nabiji", 2.5m);
        await ExpectAsync(1, Dec4.AddDays(2), "2nabiji", 2.4m); // lower again
    }

    [Fact]
    public async Task From_above_to_the_amount_is_told_once()
    {
        await ReadAsync("2nabiji", Pepsi("2nabiji", 4));
        await AddAsync(Cola(3));
        await ExpectAsync(1, Dec4.AddDays(1), "2nabiji", 3);
        await ExpectAsync(1, Dec4.AddDays(2), "2nabiji", 3);
        await ExpectAsync(1, Dec4.AddDays(3), "2nabiji", 2.9999m); // 3.00 in the shop
        await ExpectAsync(1, Dec4.AddDays(4), "2nabiji", 3.5m);
        await ExpectAsync(2, Dec4.AddDays(5), "2nabiji", 3); // up and down again
    }

    [Fact]
    public async Task A_thing_that_we_see_for_the_first_time_counts_too()
    {
        await AddAsync(Cola(3));
        await ExpectAsync(1, Dec4.AddDays(1), "2nabiji", 2);
        // Another shop with the same price is nothing new, a lower one is.
        await ExpectAsync(1, Dec4.AddDays(1), "zgapari", 2);
        await ExpectAsync(2, Dec4.AddDays(1), "europroduct", 1.9m);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(ShopAudience.Women, 1)]
    [InlineData(ShopAudience.Men, 2)]
    [InlineData(ShopAudience.Children, 3)]
    public async Task A_line_for_clothes_is_for_somebody(ShopAudience? whom, decimal price)
    {
        ShopDraft Jacket(decimal cost, ShopAudience whose) => new("jacket" + cost, "Jacket", cost) { ShopCode = "dressup", SiteKind = "პალტო", Brand = "Only", MakerCode = "1000000" + cost, ForWhom = whose };
        await ReadAsync("dressup", Jacket(1, ShopAudience.Women), Jacket(2, ShopAudience.Unisex), Jacket(3, ShopAudience.Children), Jacket(4, ShopAudience.Men));
        await AddAsync(new() { KindCode = "jackets", ForWhom = whom, Amount = 50 });
        var line = (await ViewAsync(v => v.GetTargetsAsync(null, default))).Single();
        Assert.Equal((whom, price), (line.ForWhom, line.Now!.Price.Price));
    }

    [Fact]
    public async Task The_same_offer_after_8_days_without_reading_is_told_once()
    {
        await AddAsync(Cola(3));
        await ExpectAsync(1, Dec4, "2nabiji", 2);
        GoTo(Dec4.AddDays(8));
        await EvaluateTargetsAsync();
        Assert.False((await ReadAsync(db => db.ShopTargets.SingleAsync())).Reached);
        await ExpectAsync(1, Dec4.AddDays(9), "2nabiji", 2);
        Assert.True((await ReadAsync(db => db.ShopTargets.SingleAsync())).Reached);
    }

    [Fact]
    public async Task Also_when_another_shop_was_told_in_between()
    {
        await AddAsync(Cola(3));
        await ExpectAsync(1, Dec4, "2nabiji", 1.99m);
        await ExpectAsync(2, Dec4, "zgapari", 1.89m);
        await ExpectAsync(2, Dec4.AddDays(9), "zgapari", 5); // A could not be read, the offer of B is over
        await ExpectAsync(2, Dec4.AddDays(10), "2nabiji", 1.99m);
    }

    [Fact]
    public async Task Brand_size_shop_and_price_per_litre_narrow_a_line()
    {
        var draft = new ShopDraft("icola", "\"iCola\" 1,0ლ", 1.2m) { ShopCode = "2nabiji" };
        await AddAsync(new ShopTarget { KindCode = "cola", Brand = "Pepsi", Amount = 3 });
        await AddAsync(new ShopTarget { KindCode = "cola", SizeAmount = 2, SizeUnit = "l", Amount = 3 });
        await AddAsync(new ShopTarget { KindCode = "cola", ShopCode = "zgapari", Amount = 3 });
        await AddAsync(new ShopTarget { KindCode = "cola", Amount = 1.1m, PerUnit = true });
        await ReadAsync("2nabiji", draft);
        Assert.Empty(await AlertsAsync());
        await ReadAsync("2nabiji", Pepsi("2nabiji", 2)); // 1.00 for a litre
        Assert.Equal([1, 2, 4], (await AlertsAsync()).Select(a => a.ShopTargetId!.Value - (int)FirstId()));
        long FirstId() => ReadAsync(db => db.ShopTargets.MinAsync(t => t.Id)).Result - 1;
    }

    [Fact]
    public async Task A_group_takes_everything_below_it()
    {
        await AddAsync(new ShopTarget { KindCode = "food", Amount = 3 });
        await ReadAsync("2nabiji", Pepsi("2nabiji", 2));
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task A_size_must_be_in_stock()
    {
        ShopDraft Coat(params ShopItemSize[] sizes) => new("coat", "Coat", 99) { ShopCode = "dressup", SiteKind = "პალტო", Brand = "Only", MakerCode = "15304512", Sizes = sizes };
        await AddAsync(new ShopTarget { KindCode = "jackets", SizeName = "M", Amount = 100 });
        await ReadAsync("dressup", Coat(new("M", false), new("L", true)));
        Assert.Empty(await AlertsAsync());
        GoTo(Dec4.AddDays(1));
        await ReadAsync("dressup", Coat(new("M", true), new("L", true)));
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task A_good_price_is_told_when_there_is_one()
    {
        await SellAsync("2nabiji", 4);
        var product = (await ItemAsync("2nabiji-milk-1")).ProductId;
        await AddAsync(new ShopTarget { ProductId = product, GoodPrice = true });
        await SellAsync("zgapari", 4.1m);
        await SellAsync("europroduct", 3.9m);
        Assert.Empty(await AlertsAsync());
        GoTo(Dec4.AddDays(1));
        await SellAsync("europroduct", 3.5m); // 14% below the middle of the two others
        var alert = Assert.Single(await AlertsAsync());
        Assert.StartsWith("Good price\nMilk, Atena, 1.2%, 1 l\n3.50 GEL\n", alert.Text);

        // Half of the others is a question, and a question is no good price.
        GoTo(Dec4.AddDays(2));
        await SellAsync("zgapari", 1);
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task An_amount_counts_also_for_a_question_and_the_message_says_it()
    {
        await AddAsync(new ShopTarget { KindCode = "milk", Amount = 2 });
        await SellAsync("2nabiji", 4);
        await SellAsync("zgapari", 1, 4.5m, Dec4.AddDays(6));
        var alert = Assert.Single(await AlertsAsync());
        Assert.Equal("""
            Check it first: is it the same thing and the same size?
            Milk, Atena, 1.2%, 1 l
            1 GEL, until 10 December
            1 GEL per litre
            Zgapari, online price
            Title on the site: რძე "ატენა" 1,2% 1000მლ
            https://zgapari.example.com/milk-1
            """.ReplaceLineEndings("\n"), alert.Text);
        Assert.Equal(("telegram_not_connected", AlertStatus.NotSent), (alert.StatusDetail, alert.Status));
    }

    [Fact]
    public async Task Sold_out_typed_and_saved_prices_are_told_never()
    {
        await AddAsync(Cola(3));
        await ReadAsync("2nabiji", Pepsi("2nabiji", 2) with { Stock = ShopStock.SoldOut });
        await ReadAsync(ShopItem.Saved, Pepsi("alta", 2) with { Place = ShopPlace.Saved });
        await using (var db = NewContext())
            await new ShopIngestor(db).TypeAsync(Pepsi("bazari", 2) with { ShopCode = null, ShopName = "Bazari", KindCode = "cola" }, null, Time.GetUtcNow(), default);
        await EvaluateTargetsAsync();
        Assert.Empty(await AlertsAsync());
    }

    [Fact]
    public async Task A_saved_price_does_not_hide_what_was_read_about_the_same_shop()
    {
        ShopDraft Libre(decimal price) => Pepsi("libre", price) with { ShopCode = null, ShopName = "Libre" };
        await ReadAsync(SourceCodes.Ekalata, Libre(4));
        await AddAsync(Cola(3));
        GoTo(Dec4.AddDays(1));
        await ReadAsync(ShopItem.Saved, Libre(2.4m) with { ExternalId = "saved", Url = null, Place = ShopPlace.Saved });
        Assert.Empty(await AlertsAsync());
        Assert.Equal(4, (await ViewAsync(v => v.GetTargetsAsync(null, default))).Single().Now!.Price.Price);
        GoTo(Dec4.AddDays(2));
        await ReadAsync(SourceCodes.Ekalata, Libre(2.5m));
        Assert.Single(await ReadAsync(db => db.ShopItems.Select(i => new { i.ShopCode, i.ProductId }).Distinct().ToListAsync()));
        Assert.Contains("2.50 GEL", Assert.Single(await AlertsAsync()).Text);
        Assert.Equal(2.5m, (await ViewAsync(v => v.GetTargetsAsync(null, default))).Single().Now!.Price.Price);
    }

    [Fact]
    public async Task A_typed_price_does_not_cut_a_line_off_from_its_shop()
    {
        // No barcode, no code and no known brand: nothing but its number holds it in its product.
        static ShopDraft Sledge(decimal price) => new("sledge", "ციგა ხის საბავშვო", price) { ShopCode = "gorgia" };
        await ReadAsync("gorgia", Sledge(100));
        var product = (await ItemAsync("sledge")).ProductId;
        await AddAsync(new ShopTarget { ProductId = product, Amount = 80 });
        await using (var db = NewContext())
            await new ShopIngestor(db).TypeAsync(
                new("", "ციგა ხის საბავშვო", 90) { ShopName = "Bazari", KindCode = (await ItemAsync("sledge")).KindCode, Place = ShopPlace.Typed }, product, Time.GetUtcNow(), default);
        GoTo(Dec4.AddDays(1));
        await ReadAsync("gorgia", Sledge(100));
        Assert.Equal([product, product], await ReadAsync(db => db.ShopItems.Select(i => i.ProductId).ToListAsync()));
        Assert.Empty(await AlertsAsync());
        GoTo(Dec4.AddDays(2));
        await ReadAsync("gorgia", Sledge(70));
        Assert.Single(await AlertsAsync());
    }

    [Fact]
    public async Task A_paused_line_says_nothing_and_begins_again_silently()
    {
        var id = await AddAsync(new ShopTarget { KindCode = "cola", Amount = 3, Active = false });
        await ExpectAsync(0, Dec4, "2nabiji", 2);
        await using (var db = NewContext())
        {
            var target = await db.ShopTargets.SingleAsync(t => t.Id == id);
            target.Active = true;
            await new ShopTargetService(db, new AlertDispatcher(db, Telegram, Time), Time).StartAsync(target, default);
            await db.SaveChangesAsync();
        }
        await ExpectAsync(0, Dec4.AddDays(1), "2nabiji", 2);
        await ExpectAsync(1, Dec4.AddDays(2), "2nabiji", 1.5m);
    }

    [Fact]
    public async Task Telegram_gets_it_when_it_is_connected()
    {
        Telegram.Configured = true;
        await AddAsync(Cola(3));
        await ReadAsync("2nabiji", Pepsi("2nabiji", 2));
        Assert.Contains("Cola, Pepsi, 2 l", Assert.Single(Telegram.Sent));
        Assert.Equal(AlertStatus.Sent, Assert.Single(await AlertsAsync()).Status);
    }
}
