using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>What becomes of a page that was read (docs/TECHNICAL_SHOPS.md, sections 5.4 and 6).</summary>
public class ShopIngestorTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private static ShopDraft Milk(decimal price, decimal? old = null) => ShopData.Milk("2nabiji", price, old);
    private const string Id = "2nabiji-milk-1";

    private Task<ShopStored> ReadAsync(int day, ShopDraft draft) => ReadAsync(SourceCodes.Nabiji, Day.AddDays(day), draft);

    private async Task<(decimal Price, bool Reduced, int From, int To, int Looks)[]> PeriodsAsync() =>
        [.. (await ItemAsync(Id)).Prices.Select(p => (p.Price, p.Reduced, TbilisiTime.DayOf(p.FirstSeenAt).DayNumber - Day.DayNumber, TbilisiTime.DayOf(p.LastSeenAt).DayNumber - Day.DayNumber, p.LookDays))];

    [Fact]
    public async Task The_same_price_is_one_period()
    {
        Assert.Equal((1, 0), (await ReadAsync(0, Milk(3.9m))) is var first ? (first.New, first.Changed) : default);
        await ReadAsync(0, Milk(3.9m)); // twice on one day is one look
        var third = await ReadAsync(7, Milk(3.9m));
        Assert.Equal((0, 0), (third.New, third.Changed));
        Assert.Equal([(3.9m, false, 0, 7, 2)], await PeriodsAsync());
    }

    [Fact]
    public async Task Another_price_or_the_word_reduced_begins_a_period()
    {
        await ReadAsync(0, Milk(3.9m));
        Assert.Equal(1, (await ReadAsync(1, Milk(2.9m, 3.9m))).Changed);
        Assert.Equal(0, (await ReadAsync(2, Milk(2.9m))).Changed);
        Assert.Equal([(3.9m, false, 0, 0, 1), (2.9m, true, 1, 1, 1), (2.9m, false, 2, 2, 1)], await PeriodsAsync());
        Assert.Equal((2.9m, null), (await ItemAsync(Id)) is var i ? (i.Price, i.OldPrice) : default);
    }

    [Fact]
    public async Task A_page_that_never_names_an_old_price_takes_none_away()
    {
        var silent = Milk(2.9m) with { SaysNoOldPrice = true };
        await ReadAsync(0, Milk(2.9m, 3.9m));
        await ReadAsync(1, silent);
        Assert.Equal(3.9m, (await ItemAsync(Id)).OldPrice);
        Assert.Equal([(2.9m, true, 0, 1, 2)], await PeriodsAsync());
        await ReadAsync(9, silent); // after 8 days without a look nobody knows
        Assert.Null((await ItemAsync(Id)).OldPrice);
        await ReadAsync(10, Milk(2.5m, 2.9m));
        await ReadAsync(11, silent with { Price = 2.4m }); // it belonged to the other price
        Assert.Null((await ItemAsync(Id)).OldPrice);
        // It was reduced when we last knew, so it is no normal price until the page asks the old one again.
        Assert.Equal([(2.9m, true), (2.9m, true), (2.5m, true), (2.4m, true)], (await PeriodsAsync()).Select(p => (p.Price, p.Reduced)));
        await ReadAsync(12, silent);
        Assert.False((await PeriodsAsync())[^1].Reduced);
    }

    [Fact]
    public async Task After_8_days_without_a_look_we_do_not_know_what_was_between()
    {
        await ReadAsync(0, Milk(3.9m));
        await ReadAsync(8, Milk(3.9m));
        Assert.Equal([(3.9m, false, 0, 0, 1), (3.9m, false, 8, 8, 1)], await PeriodsAsync());
    }

    [Fact]
    public async Task A_longer_offer_keeps_the_day_that_was_named_first()
    {
        await ReadAsync(0, Milk(2.9m, 3.9m) with { OfferUntil = Day.AddDays(4) });
        await ReadAsync(3, Milk(2.9m, 4.5m) with { OfferUntil = Day.AddDays(20) });
        var period = Assert.Single((await ItemAsync(Id)).Prices);
        Assert.Equal((Day.AddDays(4), Day.AddDays(20), 4.5m), (period.FirstOfferUntil, period.OfferUntil, period.OldPrice));
    }

    [Fact]
    public async Task Missing_is_not_sold_out_and_sold_out_is_no_look()
    {
        await ReadAsync(0, Milk(3.9m));
        await ReadAsync(SourceCodes.Nabiji, Day.AddDays(1), ShopData.Milk("2nabiji", 5, number: 2));
        Assert.Equal((ShopStock.InStock, Day), (await ItemAsync(Id)) is var i ? (i.Stock, i.SeenOn) : default);

        await ReadAsync(2, Milk(1) with { Stock = ShopStock.SoldOut });
        i = await ItemAsync(Id);
        Assert.Equal((ShopStock.SoldOut, 3.9m), (i.Stock, i.Price));
        Assert.Equal([(3.9m, false, 0, 0, 1)], await PeriodsAsync());
    }

    [Fact]
    public async Task Only_offers_have_days()
    {
        // As ekalata.gov.ge writes it: bread for 1.10, "reduced" from 1.10, until 31 December.
        var bread = new ShopDraft("bread", "პური თეთრი 420გრ", 1.1m) { ShopCode = "nikora", SiteKind = "white_bread", Brand = "იფქლი", OldPrice = 1.1m, OfferFrom = Day.AddDays(-3), OfferUntil = new(2026, 12, 31) };
        var pepsi = new ShopDraft("pepsi", "პეპსი  კოლა შავი 1.5ლ", 2.49m) { ShopCode = "carrefour", SiteKind = "other", Brand = "პეპსი  კოლა", OldPrice = 3.65m, OfferFrom = new(2026, 12, 2), OfferUntil = new(2026, 12, 15) };
        await ReadAsync(SourceCodes.Ekalata, Day, bread, pepsi);
        Assert.Equal((null, null, null), (await ItemAsync("bread")) is var b ? (b.OldPrice, b.OfferFrom, b.OfferUntil) : default);
        Assert.Equal((3.65m, new DateOnly(2026, 12, 15), "Pepsi"), (await ItemAsync("pepsi")) is var p ? (p.OldPrice, p.OfferUntil, p.Brand) : default);

        // A normal price outside its days says nothing.
        Assert.Equal(1, (await ReadAsync(SourceCodes.Ekalata, Day, bread with { ExternalId = "next", OfferFrom = Day.AddDays(5) })).Skipped);
    }

    [Fact]
    public async Task An_offer_that_has_not_begun_changes_nothing_until_its_first_day()
    {
        await ReadAsync(0, Milk(5.3m));
        var later = Milk(3.99m, 5.3m) with { OfferFrom = Day.AddDays(4), OfferUntil = Day.AddDays(10) };
        Assert.Equal((0, 0, 1), (await ReadAsync(1, later)) is var early ? (early.New, early.Changed, early.Skipped) : default);
        Assert.Equal((5.3m, null, ShopState.Current), (await ItemAsync(Id)) is var i ? (i.Price, i.OldPrice, i.StateOf(Day.AddDays(1))) : default);
        Assert.Equal(1, (await ReadAsync(4, later)).Changed);
        Assert.Equal([(5.3m, false, 0, 0, 1), (3.99m, true, 4, 4, 1)], await PeriodsAsync());
    }

    [Fact]
    public async Task What_is_current()
    {
        await ReadAsync(0, Milk(2.9m, 3.9m) with { OfferUntil = Day.AddDays(3) });
        await ReadAsync(SourceCodes.Nabiji, Day, ShopData.Milk("2nabiji", 5, number: 2));
        async Task<string> StatesAsync(int day)
        {
            await using var db = Db();
            var today = Day.AddDays(day);
            var current = await db.ShopItems.Where(ShopQueries.Current(today)).Select(i => i.ExternalId).ToListAsync();
            var states = (await ItemsAsync()).ConvertAll(i => (i.ExternalId, State: i.StateOf(today)));
            Assert.All(states, s => Assert.Equal(s.State == ShopState.Current, current.Contains(s.ExternalId)));
            return string.Join(' ', states.Select(s => s.State));
        }
        Assert.Equal("Current Current", await StatesAsync(3));
        Assert.Equal("Ended Current", await StatesAsync(4));
        Assert.Equal("Ended Current", await StatesAsync(7));
        Assert.Equal("Ended Old", await StatesAsync(8));
    }

    [Fact]
    public async Task Prices_that_cannot_be_and_tobacco_are_skipped()
    {
        var stored = await ReadAsync(SourceCodes.Nabiji, Day, Milk(0), Milk(0.04m), Milk(1_000_001), Milk(1) with { Title = " " }, Milk(5) with { Title = "სიგარეტი" });
        Assert.Equal((0, 5), (stored.New, stored.Skipped));
        Assert.Empty(await ItemsAsync());
        Assert.Null((await ReadAsync(0, Milk(3, 2.5m))) is null ? 0m : (await ItemAsync(Id)).OldPrice); // not higher than the price
    }

    [Fact]
    public async Task Phone_numbers_do_not_come_in()
    {
        await ReadAsync(SourceCodes.Gorgia, Day, new ShopDraft("a", "საახალწლო ნაძვის ხე 9150-12 240 სმ", 99) { ShopCode = "gorgia" }, new ShopDraft("b", "ხერხი 599 12 34 56", 9) { ShopCode = "gorgia" });
        // A page that was saved can be of anybody.
        await ReadAsync(ShopItem.Saved, Day, new ShopDraft("c", "Phone 4860008432342 tel 032 2 12 34 56", 9) { Url = "https://shop.ge/1", Barcode = "4860008432342" });
        var items = await ItemsAsync();
        Assert.Equal(["საახალწლო ნაძვის ხე 9150-12 240 სმ", "ხერხი [...]", "Phone tel [...]"], items.Select(i => i.Title));
        Assert.Equal("shop.ge", items[2].ShopCode);
    }

    [Fact]
    public async Task A_number_that_means_another_thing_now_begins_a_new_history()
    {
        await ReadAsync(0, Milk(3.9m));
        await ReadAsync(1, Milk(9) with { Barcode = "4860112001076", Title = "\"iCola\" 2,0ლ" });
        await ReadAsync(2, Milk(11) with { Barcode = null, Title = "\"iCola\" 0,5ლ" }); // another size with another title
        var items = await ItemsAsync();
        Assert.Equal([3.9m, 9, 11], items.Select(i => i.Price));
        Assert.Equal([ShopStock.SoldOut, ShopStock.SoldOut, ShopStock.InStock], items.Select(i => i.Stock));
        Assert.Equal(Id, items[2].ExternalId);
        Assert.Equal(3, items.Select(i => i.ProductId).Distinct().Count());
    }

    [Fact]
    public async Task The_same_thing_that_we_know_better_now_keeps_its_history_and_its_product()
    {
        var plain = new ShopDraft("a", "\"iCola\" 2,0ლ", 2) { ShopCode = "2nabiji" };
        await ReadAsync(0, plain);
        var before = await ItemAsync("a");
        await ReadAsync(1, plain with { Barcode = "4860112001076" });
        await ReadAsync(2, plain); // the page left it out
        var after = Assert.Single(await ItemsAsync());
        Assert.Equal((before.Id, before.ProductId, "4860112001076"), (after.Id, after.ProductId, after.Product!.Barcode));
        Assert.Equal(3, Assert.Single(after.Prices).LookDays);
    }

    [Fact]
    public async Task Another_barcode_with_the_same_title_is_the_same_thing()
    {
        await ReadAsync(0, Milk(3.9m));
        var before = await ItemAsync(Id);
        await ReadAsync(1, Milk(3.5m) with { Barcode = "4860112001076" });
        var after = Assert.Single(await ItemsAsync());
        Assert.Equal((before.Id, before.ProductId, "4860112001076"), (after.Id, after.ProductId, after.Product!.Barcode));
        Assert.Equal([3.9m, 3.5m], after.Prices.Select(p => p.Price));

        // Another shop still has the old barcode: the two are not joined any more.
        await ReadAsync(SourceCodes.Zgapari, Day.AddDays(1), ShopData.Milk("zgapari", 4));
        Assert.NotEqual(after.ProductId, (await ItemAsync("zgapari-milk-1")).ProductId);
    }

    [Fact]
    public async Task A_line_of_my_list_moves_with_its_thing()
    {
        await ReadAsync(SourceCodes.Zgapari, Day, new ShopDraft("z", "Cola 2 l", 3) { ShopCode = "zgapari", Barcode = "4860112001076" });
        await ReadAsync(0, new ShopDraft("a", "\"iCola\" 2,0ლ", 2) { ShopCode = "2nabiji" });
        await using (var db = Db())
        {
            db.Add(new ShopTarget { ProductId = (await ItemAsync("a")).ProductId, Amount = 1 });
            await db.SaveChangesAsync();
        }
        await ReadAsync(1, new ShopDraft("a", "\"iCola\" 2,0ლ", 2) { ShopCode = "2nabiji", Barcode = "4860112001076" });
        await using var after = Db();
        Assert.Equal((await ItemAsync("z")).ProductId, (await after.ShopTargets.SingleAsync()).ProductId);
    }

    [Fact]
    public async Task A_line_of_my_list_moves_also_when_a_typed_price_stays()
    {
        await ReadAsync(SourceCodes.Zgapari, Day, new ShopDraft("z", "Cola 2 l", 3) { ShopCode = "zgapari", Barcode = "4860112001076" });
        await ReadAsync(0, new ShopDraft("a", "\"iCola\" 2,0ლ", 2) { ShopCode = "2nabiji" });
        var old = (await ItemAsync("a")).ProductId;
        await using (var db = Db())
        {
            await new ShopIngestor(db).TypeAsync(new("", "\"iCola\" 2,0ლ", 1.9m) { ShopName = "Bazari", KindCode = "cola", Place = ShopPlace.Typed }, old, ShopData.At(Day), default);
            db.Add(new ShopTarget { ProductId = old, Amount = 1 });
            await db.SaveChangesAsync();
        }
        await ReadAsync(1, new ShopDraft("a", "\"iCola\" 2,0ლ", 2) { ShopCode = "2nabiji", Barcode = "4860112001076" });
        await using var after = Db();
        Assert.Equal((await ItemAsync("z")).ProductId, (await after.ShopTargets.SingleAsync()).ProductId);
    }

    [Fact]
    public async Task Goods_by_weight_have_a_price_for_the_kilo()
    {
        await ReadAsync(SourceCodes.Nabiji, Day,
            new ShopDraft("cucumber", "კიტრი (იმპ) 1კგ", 4.5m) { ShopCode = "2nabiji", Barcode = "2102285000008" },
            new ShopDraft("packed", "კიტრი 1კგ", 5) { ShopCode = "2nabiji", Barcode = "4860110930019" },
            new ShopDraft("sugar", "შაქარი 1კგ", 2) { ShopCode = "2nabiji" },
            new ShopDraft("milk", "რძე 930მლ", 3.99m) { ShopCode = "2nabiji" });
        Assert.Equal([PriceFor.Kg, PriceFor.Piece, PriceFor.Piece, PriceFor.Piece], (await ItemsAsync()).Select(i => i.PriceFor));
        Assert.Equal([4.5m, 5, 2, 4.2903m], (await ItemsAsync()).Select(i => i.UnitPrice!.Value));
    }

    [Fact]
    public async Task A_page_is_stored_completely_or_not_at_all()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => ReadAsync(SourceCodes.Nabiji, Day, Milk(3.9m), new ShopDraft("no-shop", "Cola", 3)));
        Assert.Empty(await ItemsAsync());
    }

    /// <summary>It was saved as the same thing by mistake, and its facts and its barcode were those of the product.</summary>
    [Fact]
    public async Task A_deleted_price_takes_its_facts_along_and_what_was_read_is_never_deleted()
    {
        await ReadAsync(SourceCodes.Nabiji, Day, new ShopDraft("read", "რძე \"ატენა\" 3,2% 1ლ", 4) { ShopCode = "2nabiji" });
        await ReadAsync(ShopItem.Saved, Day, new ShopDraft("saved", "რძე \"ატენა\" 3,2% 1ლ SPECIAL", 3) { ShopCode = "zgapari", Barcode = ShopData.RealBarcode(486000000001), MakerCode = "X-1" });
        var (read, saved) = (await ItemAsync("read"), await ItemAsync("saved"));
        await using (var db = Db())
        {
            await db.ShopItems.Where(i => i.Id == saved.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.ProductId, read.ProductId));
            await db.ShopProducts.Where(p => p.Id == saved.ProductId && p.Id != read.ProductId).ExecuteDeleteAsync();
            await db.ShopProducts.Where(p => p.Id == read.ProductId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Barcode, saved.Barcode).SetProperty(p => p.ModelCode, "X-1").SetProperty(p => p.SearchText, "special"));
        }
        await using (var db = Db())
        {
            Assert.Null(await new ShopIngestor(db).DeleteAsync(read.Id, ShopData.At(Day), default));
            Assert.Equal(read.ProductId, await new ShopIngestor(db).DeleteAsync(saved.Id, ShopData.At(Day), default));
        }
        var left = Assert.Single(await ItemsAsync()).Product!;
        Assert.Equal((null, null, false), (left.Barcode, left.ModelCode, left.SearchText.Contains("special")));
    }

    [Fact]
    public async Task Two_pages_at_the_same_time_make_one_product()
    {
        await Task.WhenAll(Enumerable.Range(0, 6).Select(n => ReadAsync(SourceCodes.Shops[n], Day, ShopData.Milk("shop" + n, 3 + n))));
        Assert.Single((await ItemsAsync()).Select(i => i.ProductId).Distinct());
        Assert.Equal(6, (await ItemsAsync()).Count);
    }

    [Fact]
    public async Task A_typed_price_has_a_history_that_goes_forward()
    {
        async Task<(ShopItem Item, ShopStored Stored)?> TypeAsync(int day, decimal price, string title = "Cola 2 l", string shop = "Bazari", long? product = null)
        {
            await using var db = Db();
            return await new ShopIngestor(db).TypeAsync(new("", title, price) { ShopName = shop, KindCode = "cola", Place = ShopPlace.Typed }, product, ShopData.At(Day.AddDays(day)), default);
        }
        var first = (await TypeAsync(0, 3))!.Value.Item;
        Assert.Equal(first.Id, (await TypeAsync(3, 2.5m, "cola 2 L"))!.Value.Item.Id);
        Assert.Null(await TypeAsync(1, 2));
        Assert.Equal([3, 2.5m], (await ItemsAsync()).Single().Prices.Select(p => p.Price));
        // The same thing in another shop, and another thing.
        Assert.Equal(first.ProductId, (await TypeAsync(3, 2.4m, shop: "Corner"))!.Value.Item.ProductId);
        Assert.NotEqual(first.ProductId, (await TypeAsync(3, 2, "Cola 1 l"))!.Value.Item.ProductId);
    }

    [Fact]
    public async Task The_same_typed_words_of_two_brands_are_two_things()
    {
        async Task<ShopItem> TypeAsync(int day, string? brand, decimal price)
        {
            await using var db = Db();
            return (await new ShopIngestor(db).TypeAsync(
                new("", "Milk", price) { ShopName = "Bazari", KindCode = "milk", Brand = brand, SizeAmount = 1, SizeUnit = "l", Place = ShopPlace.Typed }, null, ShopData.At(Day.AddDays(day)), default))!.Value.Item;
        }
        var (first, second, none) = (await TypeAsync(0, "Brand One", 5.5m), await TypeAsync(0, "Brand Two", 3.2m), await TypeAsync(0, null, 4));
        Assert.Equal(3, new[] { first, second, none }.Select(i => i.ProductId).Distinct().Count());
        Assert.Equal(first.Id, (await TypeAsync(1, "brand one", 5)).Id);
        Assert.Equal(none.Id, (await TypeAsync(1, null, 4.2m)).Id);
        Assert.Equal([5.5m, 5], (await ItemsAsync())[0].Prices.Select(p => p.Price));
        Assert.Equal(3.2m, Assert.Single((await ItemsAsync())[1].Prices).Price);
    }
}
