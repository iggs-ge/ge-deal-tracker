using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>What the pages of the shops show (docs/PRODUCT_SHOPS.md, section 6).</summary>
public class ShopViewTests(TestDatabase database) : ShopTest(database)
{
    private static ShopDraft Goods(string id, string title, decimal price, decimal? old = null, string shop = "2nabiji") => new(id, title, price) { ShopCode = shop, OldPrice = old };

    private static ShopDraft Jacket(string id, decimal price, string code, ShopAudience? whom, params string[] sizes) => new(id, "Jacket " + code, price)
    {
        ShopCode = "dressup", SiteKind = "პალტო", Brand = "Only", MakerCode = code, ForWhom = whom, Sizes = [.. sizes.Select(s => new ShopItemSize(s, true))],
    };

    private static string Ids(ShopPricesDto list) => string.Join(' ', list.Lines.Select(l => l.Price.ItemId));
    private async Task<string> IdsAsync(params string[] externalIds)
    {
        var ids = new List<long>();
        foreach (var id in externalIds)
            ids.Add((await ItemAsync(id)).Id);
        return string.Join(' ', ids);
    }

    private Task ReadMilkAsync() => ReadAsync("2nabiji",
        Goods("litre", "რძე 2,2% 1ლ", 2.75m), Goods("small", "რძე სოფლის ნობათი 2,5% 930მლ", 3.99m, 4.5m) with { OfferUntil = Dec4.AddDays(5) },
        Goods("no-size", "რძე უცნობი", 1), Goods("powder", "რძე 500გრ", 5), Goods("gone", "რძე 3,2% 900მლ", 2) with { Stock = ShopStock.SoldOut });

    [Fact]
    public async Task A_kind_begins_with_the_cheapest_per_unit()
    {
        await ReadMilkAsync();
        var list = await PricesAsync(new(Kind: "milk"));
        Assert.Equal(await IdsAsync("litre", "small", "powder", "no-size", "gone"), Ids(list));
        Assert.Equal([ShopSection.Current, ShopSection.Current, ShopSection.OtherUnit, ShopSection.NoSize, ShopSection.SoldOut], list.Lines.Select(l => l.Section));
        Assert.Equal((5, 4, 1, 1, 1, Dec4), (list.Total, list.PriceCount, list.ShopCount, list.NoSizeCount, list.OldCount, list.LastSeenOn));
        Assert.Equal(("Milk, 2.2%, 1 l", "რძე 2,2% 1ლ", 2.75m, "l"), (list.Lines[0].Name, list.Lines[0].Title, list.Lines[0].Price.UnitPrice, list.Lines[0].Price.Unit));
        Assert.Equal(4, list.Kind!.PriceCount);
        Assert.Equal((4.5m, null), (list.Lines[1].Price.ShopSaysOld, list.Lines[1].Price.EarlierOnPricechek));

        Assert.Equal(await IdsAsync("no-size", "litre", "small", "powder", "gone"), Ids(await PricesAsync(new(Kind: "milk", Order: "price"))));
        Assert.Equal(await IdsAsync("small"), Ids(await PricesAsync(new(Kind: "milk", Offers: true))));
        Assert.Equal(await IdsAsync("litre"), Ids(await PricesAsync(new(Kind: "milk", Size: "1 l"))));
        Assert.Equal(await IdsAsync("small"), Ids(await PricesAsync(new(Kind: "milk", Brand: "Soplis Nobati"))));
        Assert.Equal(await IdsAsync("litre", "small"), Ids(await PricesAsync(new(Kind: "milk", Min: 2.5m, Max: 4))));
        Assert.Equal(await IdsAsync("small"), Ids(await PricesAsync(new(Kind: "milk", Q: "სოფლის"))));
        Assert.Equal(("2nabiji", "2 Nabiji", 4), (list.Shops[0].Value, list.Shops[0].Name, list.Shops[0].Count));

        GoTo(Dec4.AddDays(6)); // the offer has ended
        Assert.Equal((2, ShopState.Ended, null), (await PricesAsync(new(Kind: "milk"))) is var later
            ? (later.OldCount, later.Lines.Single(l => l.Price.ShopSaysOld is not null).Price.State, later.Lines.Single(l => l.Price.ShopSaysOld is not null).Price.Verdict) : default);
    }

    [Fact]
    public async Task One_line_for_one_product_with_its_cheapest_shop()
    {
        await SellAsync("2nabiji", 4);
        await SellAsync("zgapari", 3.6m);
        var line = Assert.Single((await PricesAsync(new(Kind: "milk"))).Lines);
        Assert.Equal(("zgapari", 2, 10m), (line.Price.ShopCode, line.ShopCount, line.DifferencePct));
        Assert.Equal("2nabiji", Assert.Single((await PricesAsync(new(Kind: "milk", Shop: "2nabiji"))).Lines).Price.ShopCode);
    }

    [Fact]
    public async Task Colours_of_a_model_are_one_line()
    {
        await ReadAsync("dressup", Jacket("grey", 120, "10349777 Grey", null), Jacket("black", 100, "10349777 Black", null), Jacket("other", 110, "10999999 Black", null));
        var list = await PricesAsync(new(Kind: "jackets", Order: "price"));
        Assert.Equal(await IdsAsync("black", "other"), Ids(list));
        Assert.Equal([2, 1], list.Lines.Select(l => l.Colours));
        Assert.Equal(await IdsAsync("black", "grey"), Ids(await PricesAsync(new(Model: list.Lines[0].ModelKey, Order: "price"))));
        Assert.Equal(["Grey"], (await ViewAsync(v => v.GetProductAsync(list.Lines[0].ProductId, default)))!.Colours.Select(c => c.Colour));
    }

    [Fact]
    public async Task Best_first_is_never_decided_by_what_a_shop_says()
    {
        await ReadAsync("gorgia", Goods("fell", "Vase", 100, shop: "gorgia"), Goods("claims", "Mirror", 50, 200, "gorgia"), Goods("plain", "Candle", 10, shop: "gorgia"));
        GoTo(Dec4.AddDays(1));
        await ReadAsync("gorgia", Goods("fell", "Vase", 95, shop: "gorgia"));
        Assert.Equal(await IdsAsync("fell", "plain", "claims"), Ids(await PricesAsync(new(Kind: "decor"))));
        Assert.Equal(await IdsAsync("claims", "plain", "fell"), Ids(await PricesAsync(new(Kind: "decor", Order: "discount"))));
    }

    [Fact]
    public async Task The_largest_difference_leaves_out_questions_and_private_use()
    {
        ShopDraft Milk(string shop, int number, decimal price) => ShopData.Milk(shop, price, number: number);
        await using (var db = NewContext())
        {
            await db.Shops.Where(s => s.Code == "domino").ExecuteUpdateAsync(s => s.SetProperty(x => x.PrivateUse, true));
        }
        await ReadAsync("2nabiji", Milk("2nabiji", 1, 4), Milk("2nabiji", 2, 4), Milk("2nabiji", 3, 4), Milk("2nabiji", 4, 4));
        await ReadAsync("zgapari", Milk("zgapari", 1, 3), Milk("zgapari", 2, 3.8m), Milk("zgapari", 3, 1));
        await ReadAsync("domino", Milk("domino", 4, 3));
        var list = await PricesAsync(new(Kind: "milk", Order: "difference"));
        Assert.Equal([25m, 5m, null, null], list.Lines.Select(l => l.DifferencePct));

        async Task<ShopProductDto> ProductAsync(int number) => (await ViewAsync(async v => await v.GetProductAsync((await ItemAsync($"2nabiji-milk-{number}")).ProductId, default)))!;
        var first = await ProductAsync(1);
        Assert.Equal((ShopResellState.Ok, 4m, "2 Nabiji", 1m, 25m), (first.ResellState, first.Resell!.Next, first.Resell.NextShop, first.Resell.DifferenceGel, first.Resell.DifferencePct));
        Assert.Equal((ShopResellState.Question, null), ((await ProductAsync(3)).ResellState, (await ProductAsync(3)).Resell));
        Assert.Equal(ShopResellState.PrivateUse, (await ProductAsync(4)).ResellState);
        await ReadAsync("2nabiji", Milk("2nabiji", 5, 4));
        Assert.Equal(ShopResellState.OneShop, (await ProductAsync(5)).ResellState);
    }

    [Fact]
    public async Task A_cheaper_shop_with_a_question_leaves_no_room_to_resell()
    {
        await SellAsync("2nabiji", 20.9m);
        await SellAsync("zgapari", 25.9m);
        async Task<ShopProductDto> ProductAsync() => (await ViewAsync(async v => await v.GetProductAsync((await ItemAsync("2nabiji-milk-1")).ProductId, default)))!;
        Assert.Equal((ShopResellState.Ok, 5m), (await ProductAsync() is var two) ? (two.ResellState, two.Resell!.DifferenceGel) : default);

        await SellAsync("europroduct", 11.9m);
        var three = await ProductAsync();
        Assert.Equal(ShopVerdict.CheckFirst, three.Prices.Single(p => p.ShopCode == "europroduct").Verdict);
        Assert.Equal((ShopResellState.Question, null), (three.ResellState, three.Resell));
        Assert.Null(Assert.Single((await PricesAsync(new(Kind: "milk", Order: "difference"))).Lines).DifferencePct);
    }

    [Fact]
    public async Task What_the_customer_typed_is_perhaps_something_that_we_know()
    {
        ShopDraft Thing(string id, string title, decimal price) => new(id, title, price) { ShopCode = "2nabiji", KindCode = "coffee" };
        await ReadAsync("2nabiji", Thing("same", "ყავა ივერკა ოქრო 250გრ", 20.9m), Thing("longer", "დაფქული ყავა /ივერკა ოქრო/ 250გრ ქილა", 11.9m), Thing("larger", "ყავა ივერკა ოქრო 500გრ", 30), Thing("other", "ყავა სხვა 250გრ", 5));
        async Task<IReadOnlyList<ShopLineDto>> TypedAsync(string id, string name)
        {
            await ReadAsync(ShopItem.Typed, Thing(id, name, 30) with { ShopCode = "zgapari" });
            var product = (await ViewAsync(async v => await v.GetProductAsync((await ItemAsync(id)).ProductId, default)))!;
            Assert.Single(product.Prices);
            return await ViewAsync(v => v.PerhapsSameAsync(name, product, default));
        }
        Assert.Equal([11.9m, 20.9m], (await TypedAsync("t1", "ყავა ივერკა ოქრო 250გრ")).Select(l => l.Price.Price));
        Assert.Empty(await TypedAsync("t2", "ყავა არავის 250გრ"));
        // In Latin letters, as people write them, also when the same words were typed before.
        await TypedAsync("t3", "yava iverka oqro 250 g");
        Assert.Equal([11.9m, 20.9m], (await TypedAsync("t4", "yava iverka oqro 250 g")).Select(l => l.Price.Price).Take(2));
        GoTo(Dec4.AddDays(8));
        Assert.Empty(await TypedAsync("t5", "ყავა ივერკა ოქრო 250გრ"));
    }

    [Fact]
    public async Task A_price_per_litre_is_not_measured_by_the_middle_per_kilo()
    {
        await ReadAsync("2nabiji", [.. Enumerable.Range(0, 9).Select(i => new ShopDraft($"m{i}", $"მაწონი {i + 1}% 500გრ", 4.1m + i / 10m) { ShopCode = "2nabiji" })]);
        await ReadAsync("2nabiji", new ShopDraft("ayran", "აირანი 1ლ", 3.5m) { ShopCode = "2nabiji" }, new ShopDraft("large", "აირანი დიდი 2ლ", 3.9m) { ShopCode = "2nabiji" },
            new ShopDraft("cheap", "მაწონი 1კგ", 7) { ShopCode = "2nabiji" });
        foreach (var (id, unitPrice) in new[] { ("ayran", 3.5m), ("large", 1.95m) })
        {
            var item = await ItemAsync(id);
            Assert.Equal(("matsoni", (decimal?)unitPrice, "l", false, (short)5), (item.KindCode, item.UnitPrice, item.Unit, item.CheckSize, item.Rank));
            Assert.DoesNotContain(item.Facts, f => f.Code == ShopFactCode.UnitBelowKind);
        }
        Assert.Contains((await ItemAsync("cheap")).Facts, f => f.Code == ShopFactCode.UnitBelowKind);
    }

    [Fact]
    public async Task The_page_of_a_product()
    {
        ShopDraft Pepsi(string shop, decimal price, decimal? old = null, string size = "0,5") => new($"{shop}-{size}", $"\"პეპსი\" {size}ლ", price)
        {
            ShopCode = shop, OldPrice = old, Url = "https://shop.example.com/" + size, OfferUntil = old is null ? null : new DateOnly(2027, 1, 8),
        };
        await ReadAsync("2nabiji", Pepsi("2nabiji", 1.15m), Pepsi("2nabiji", 3.96m, size: "2,0"));
        GoTo(Dec4.AddDays(7));
        await ReadAsync("2nabiji", Pepsi("2nabiji", 1.15m));
        GoTo(Dec4.AddDays(14));
        await ReadAsync("2nabiji", Pepsi("2nabiji", 1.15m), Pepsi("2nabiji", 3.96m, size: "2,0"));
        await ReadAsync("zgapari", Pepsi("zgapari", 1.25m));
        GoTo(Dec4.AddDays(15));
        await ReadAsync("2nabiji", Pepsi("2nabiji", 0.99m, 1.6m));
        await ReadAsync(SourceCodes.Ekalata, Pepsi("ori-nabiji", 0.89m, 1.6m) with { Place = ShopPlace.ChainOffer });

        var id = (await ItemAsync("2nabiji-0,5")).ProductId;
        var page = (await ViewAsync(v => v.GetProductAsync(id, default)))!;
        Assert.Equal(("Cola, Pepsi, 500 ml", "Cola"), (page.Name, page.KindName));
        Assert.Equal((0.99m, 1.98m, "2nabiji", ShopVerdict.GoodPrice), (page.Cheapest!.Price, page.Cheapest.UnitPrice, page.Cheapest.ShopCode, page.Cheapest.Verdict));
        Assert.Equal([0.99m, 1.25m], page.Prices.Select(p => p.Price));
        Assert.Equal((2, 0.89m, ShopLinkTo.Ekalata), (page.ShopCount, page.Prices[0].OtherSites.Single().Price, page.Prices[0].OtherSites.Single().LinkTo)); // the own site wins
        Assert.Equal((1.15m, 15), (page.Usual!.Price, page.Usual.Days));
        Assert.Equal((ShopStoreState.Ok, 0.16m, new DateOnly(2027, 1, 8)), (page.StoreState, page.Store!.Saved, page.Store.Until));
        Assert.Equal([(1.15m, Dec4, Dec4.AddDays(14)), (0.99m, Dec4.AddDays(15), Dec4.AddDays(15))],
            page.History.Single(h => h.ItemId == page.Cheapest.ItemId).Periods.Select(p => (p.Price, p.FirstDay, p.LastDay)));
        // Looked at a week apart: the days between count as known only up to 7 days (docs/PLAN_0.12.md, section 8.3).
        Assert.Equal([7, 0], page.History.Single(h => h.ItemId == page.Cheapest.ItemId).Periods.Select(p => p.GapDays));
        Assert.Equal(["Cola, Pepsi, 2 l"], page.OtherSizes.Select(s => s.Name));
        Assert.Equal(1.98m, page.OtherSizes[0].UnitPrice);
        Assert.Equal(await IdsAsync("ori-nabiji-0,5"), page.Prices[0].OtherSites.Single().ItemId.ToString());
        Assert.Null(page.TargetId);
        Assert.Null(await ViewAsync(v => v.GetProductAsync(987654, default)));

        await SellAsync("2nabiji", 3);
        Assert.Equal(ShopStoreState.DoesNotKeep, (await ViewAsync(async v => await v.GetProductAsync((await ItemAsync("2nabiji-milk-1")).ProductId, default)))!.StoreState);
    }

    /// <summary>The price that counts is the dearer one, so the line must name the other, and nobody says that nothing is cheaper.</summary>
    [Fact]
    public async Task A_lower_price_that_is_a_question_is_named_in_the_line_of_another_shop()
    {
        ShopDraft Pepsi(string shop, decimal price) => new(shop, "\"პეპსი\" 2,0ლ", price) { ShopCode = shop };
        foreach (var day in new[] { 0, 7, 14, 21, 26 })
        {
            GoTo(Dec4.AddDays(day));
            await ReadAsync("2nabiji", Pepsi("2nabiji", day < 26 ? 25.9m : 11.9m));
            await ReadAsync("zgapari", Pepsi("zgapari", 24.5m));
        }
        var line = Assert.Single((await PricesAsync(new(Kind: "cola"))).Lines);
        Assert.Equal("zgapari", line.Price.ShopCode);
        Assert.Contains(line.Price.Facts, f => f is { Code: ShopFactCode.DoubtfulOther, Price: 11.9m, Shop: "2nabiji" });
        Assert.Equal(ShopStoreState.NoPrice, (await ViewAsync(v => v.GetProductAsync(line.ProductId, default)))!.StoreState);
    }

    [Fact]
    public async Task A_typed_price_is_never_the_cheapest_when_one_was_read()
    {
        await SellAsync("2nabiji", 4);
        var id = (await ItemAsync("2nabiji-milk-1")).ProductId;
        await using (var db = NewContext())
            await new ShopIngestor(db).TypeAsync(new("", "milk", 3) { ShopName = "Bazari", KindCode = "milk", Place = ShopPlace.Typed }, id, Time.GetUtcNow(), default);
        await JudgeAllAsync();
        var page = (await ViewAsync(v => v.GetProductAsync(id, default)))!;
        Assert.Equal((4, 1), (page.Cheapest!.Price, page.ShopCount));
        Assert.Equal([ShopPlace.Typed, ShopPlace.Online], page.Prices.Select(p => p.Place));
    }

    // ---- what I want to see ----

    [Fact]
    public async Task My_sizes_count_only_in_their_group()
    {
        await ReadAsync("dressup", Jacket("woman-s", 1, "10000001", ShopAudience.Women, "S"), Jacket("woman-l", 2, "10000002", ShopAudience.Women, "L"),
            Jacket("man-s", 3, "10000003", ShopAudience.Men, "S"), Jacket("man-l", 4, "10000004", ShopAudience.Men, "L"),
            Jacket("child", 5, "10000005", ShopAudience.Children, "128"), Jacket("both-s", 6, "10000006", ShopAudience.Unisex, "S"),
            Jacket("both-xs", 7, "10000007", ShopAudience.Unisex, "XS"), Jacket("unknown", 8, "10000008", ShopAudience.Men));
        await ShopSettingsAsync(new() { Sizes = [new(ShopAudience.Women, ShopSizeType.Clothes, ["S"]), new(ShopAudience.Men, ShopSizeType.Clothes, ["L"])] });
        var offers = await PricesAsync(new(Order: "price"));
        Assert.Equal(await IdsAsync("woman-s", "man-l", "child", "both-s"), Ids(offers));
        Assert.Equal((1, 3), (offers.WithoutKnownSizes, offers.HiddenByMine));
        Assert.Equal(8, (await PricesAsync(new(Mine: false))).Total);
        // A kind that is opened shows everything, only the size filter is preset.
        Assert.Equal(8, (await PricesAsync(new(Kind: "jackets"))).Total);
        Assert.Equal((4, 1, 3), (await PricesAsync(new(Kind: "jackets", Size: "my"))) is var mine ? (mine.Total, mine.WithoutKnownSizes, mine.HiddenByMine) : default);
        Assert.Equal(await IdsAsync("woman-l", "man-l"), Ids(await PricesAsync(new(Kind: "jackets", Size: "L", Order: "price"))));
        Assert.Equal(await IdsAsync("woman-s", "woman-l", "both-s", "both-xs"), Ids(await PricesAsync(new(Kind: "jackets", For: ShopAudience.Women, Order: "price"))));

        Assert.Equal([ShopAudience.Women, ShopAudience.Unisex], (await PricesAsync(new(Kind: "jackets", For: ShopAudience.Women, Order: "price"))).Lines.Select(l => l.ForWhom).Distinct());

        await ShopSettingsAsync(new() { Audiences = [ShopAudience.Children] });
        Assert.Equal(await IdsAsync("child"), Ids(await PricesAsync(new())));
        // "My sizes" leaves out a group that is switched off too.
        await ShopSettingsAsync(new() { Audiences = [ShopAudience.Women, ShopAudience.Men] });
        Assert.DoesNotContain(await IdsAsync("child"), Ids(await PricesAsync(new(Kind: "jackets", Size: "my"))).Split(' '));
    }

    [Fact]
    public async Task A_cheaper_shop_without_the_chosen_size_is_named_so()
    {
        ShopDraft Coat(string shop, decimal price, params string[] sizes) => Jacket(shop, price, "10000001", ShopAudience.Men, sizes) with { ShopCode = shop };
        await ReadAsync("topsport", Coat("topsport", 349, "M", "S"));
        await ReadAsync("dressup", Coat("dressup", 239.95m, "S"));
        async Task<ShopFact> FactAsync(string size) => (await PricesAsync(new(Kind: "jackets", Size: size, Shop: "topsport"))).Lines.Single().Price.Facts.Single(f => f.Shop == "dressup");
        Assert.Equal((ShopFactCode.CheaperNotInSize, 239.95m), await FactAsync("M") is var inM ? (inM.Code, inM.Price) : default);
        Assert.Equal(ShopFactCode.CheaperAt, (await FactAsync("S")).Code);
        await ShopSettingsAsync(new() { Sizes = [new(ShopAudience.Men, ShopSizeType.Clothes, ["M"])] });
        Assert.Equal(ShopFactCode.CheaperNotInSize, (await FactAsync("my")).Code);
        // Nobody knows its sizes: then it can have this one.
        await ReadAsync("dressup", Coat("unknown", 239, []) with { ShopCode = "dressup" });
        Assert.Equal(ShopFactCode.CheaperAt, (await FactAsync("M")).Code);

        // A question about a price in another size is left out.
        await ReadAsync("topsport", Coat("topsport", 900, "M"));
        await using (var db = NewContext())
            await db.ShopItems.Where(i => i.ExternalId == "unknown").ExecuteUpdateAsync(s => s.SetProperty(i => i.Stock, ShopStock.SoldOut));
        await JudgeAllAsync();
        Assert.Contains((await PricesAsync(new(Kind: "jackets", Shop: "topsport"))).Lines.Single().Price.Facts, f => f.Code == ShopFactCode.DoubtfulOther);
        Assert.DoesNotContain((await PricesAsync(new(Kind: "jackets", Size: "M"))).Lines.Single().Price.Facts, f => f.Code == ShopFactCode.DoubtfulOther);
    }

    [Fact]
    public async Task Kinds_shops_and_hidden_words_filter_only_lists_that_nobody_asked_for()
    {
        await ReadMilkAsync();
        await SellAsync("zgapari", 4);
        await ReadAsync("dressup", Jacket("fur", 90, "10000001", null) with { Title = "Coat with fur" }, Jacket("further", 80, "10000002", null) with { Title = "Coat further" });
        await ShopSettingsAsync(new() { HiddenWords = ["Fur"] });
        Assert.Equal(await IdsAsync("further"), Ids(await PricesAsync(new(Part: "warm"))));
        Assert.Equal(2, (await PricesAsync(new(Kind: "jackets"))).Total);
        Assert.Equal(2, (await PricesAsync(new(Q: "coat"))).Total);

        await ShopSettingsAsync(new() { Kinds = ["food"], Shops = ["zgapari"] });
        Assert.Equal(await IdsAsync("zgapari-milk-1"), Ids(await PricesAsync(new())));
        var home = await ViewAsync(v => v.GetHomeAsync(true, default));
        Assert.True(home.Filtered);
    }

    /// <summary>Titles of dressup.ge write "of fur" and "with fur", the customer writes "fur".</summary>
    [Theory]
    [InlineData("ბეწვი", "plain brand")]
    [InlineData("betsvi", "plain brand")]
    [InlineData("ბეწვის", "plain brand")]
    [InlineData("ტყავი", "fur with-fur furry plain brand")]
    [InlineData("Milka", "fur with-fur furry plain")]
    [InlineData("ქალის ბეწვი", "fur furry plain brand")]
    public async Task A_hidden_word_fits_the_georgian_endings_and_nothing_else(string word, string shown)
    {
        ShopDraft Coat(string id, decimal price, string title) => Jacket(id, price, "1000000" + price, null) with { Title = title };
        await ReadAsync("dressup", Coat("fur", 1, "ბეწვის ქურთუკი"), Coat("with-fur", 2, "ქურთუკი ბეწვით ქალის"), Coat("furry", 3, "ქურთუკი ბეწვიანი"), Coat("plain", 4, "ქურთუკი milk"),
            Coat("brand", 5, "ქურთუკი Milka"));
        await ShopSettingsAsync(new() { HiddenWords = [word] });
        Assert.Equal(await IdsAsync(shown.Split(' ')), Ids(await PricesAsync(new(Order: "price"))));
    }

    // ---- New Year ----

    [Fact]
    public async Task Still_valid_on_31_December()
    {
        ShopDraft Cola(string id, string title, DateOnly? until) => Goods(id, title, 2, 3) with { OfferUntil = until };
        await ReadAsync("2nabiji", Cola("long", "\"პეპსი\" 2,0ლ", new(2026, 12, 31)), Cola("short", "\"პეპსი\" 1,0ლ", new(2026, 12, 30)), Cola("open", "\"iCola\" 2,0ლ", null),
            Goods("plain", "\"iCola\" 1,0ლ", 2));
        var list = await PricesAsync(new(Part: "table"));
        Assert.Equal((4, new DateOnly(2026, 12, 31), 1, 1, 1), (list.Total, list.Valid!.Day, list.Valid.Until, list.Valid.EndsBefore, list.Valid.NoDay));
        list = await PricesAsync(new(Part: "table", ValidOn: new(2026, 12, 31)));
        Assert.Equal((await IdsAsync("long"), 1, 1, 1), (Ids(list), list.Valid!.Until, list.Valid.EndsBefore, list.Valid.NoDay));
        // Nobody names a day: no filter.
        await ReadAsync("dressup", Jacket("a", 90, "10000001", null) with { OldPrice = 100 });
        Assert.Null((await PricesAsync(new(Part: "warm"))).Valid);
    }

    [Fact]
    public async Task The_season_decides_what_is_shown_and_what_comes_first()
    {
        await ReadAsync("gorgia", Goods("tree", "ნაძვის ხე 150 სმ", 99, shop: "gorgia"));
        await ReadAsync("biblusi", Goods("toy", "ბარბის სახლი", 99, shop: "biblusi"));
        await ReadAsync("2nabiji", Goods("milk", "რძე 1ლ", 3), Goods("cola", "\"პეპსი\" 2,0ლ", 3));
        async Task<(bool Shown, string First, string Counts)> SeasonAsync()
        {
            var s = await ViewAsync(v => v.GetNewYearAsync(true, default));
            return (s.Shown, s.FirstPart, string.Join(' ', s.Parts.Select(p => p.Code + p.PriceCount)));
        }
        Assert.Equal((true, "tree", "tree1 table1 presents1 warm0"), await SeasonAsync());
        // "Show everything" counts everything.
        await ShopSettingsAsync(new() { Kinds = ["food"] });
        Assert.Equal("tree0 table1 presents0 warm0", (await SeasonAsync()).Counts);
        Assert.Equal("tree1 table1 presents1 warm0", string.Join(' ', (await ViewAsync(v => v.GetNewYearAsync(false, default))).Parts.Select(p => p.Code + p.PriceCount)));
        await ShopSettingsAsync(new());

        GoTo(new(2026, 12, 15));
        Assert.Equal("table", (await SeasonAsync()).First);
        GoTo(new(2026, 12, 24));
        await ReadAsync("2nabiji", Goods("milk", "რძე 1ლ", 3), Goods("cola", "\"პეპსი\" 2,0ლ", 3));
        Assert.Equal("tree0 table2 presents0 warm0", (await SeasonAsync()).Counts); // now also what does not keep. The tree is an old price
        GoTo(new(2027, 1, 14));
        Assert.Equal((true, new DateOnly(2026, 12, 31)), (await ViewAsync(v => v.GetNewYearAsync(true, default))) is var s ? (s.Shown, s.ValidOn) : default);
        GoTo(new(2027, 1, 31)); // what is left over
        await ReadAsync("2nabiji", Goods("milk", "რძე 1ლ", 3), Goods("cola", "\"პეპსი\" 2,0ლ", 3));
        Assert.Equal((true, "tree0 table1 presents0 warm0"), await SeasonAsync() is var last ? (last.Shown, last.Counts) : default);
        GoTo(new(2027, 2, 1));
        Assert.False((await SeasonAsync()).Shown);
        await ReadAsync("2nabiji", Goods("cola", "\"პეპსი\" 2,0ლ", 2.5m, 3));
        var home = await ViewAsync(v => v.GetHomeAsync(true, default));
        Assert.DoesNotContain(home.Blocks, b => b.Code == "newYear");
        Assert.Null((await PricesAsync(new(Part: "table"))).Valid);
    }

    // ---- home ----

    [Fact]
    public async Task Worth_a_look_is_not_filled_by_one_kind_or_one_shop()
    {
        ShopDraft Offer(string shop, string id, string title, decimal price) => new(id + shop, title, price) { ShopCode = shop, Barcode = ShopData.RealBarcode(486000000100 + id[0]) };
        // So much is the difference to the next shop: the milks have the largest ones.
        var goods = new[] { ("a", "რძე \"ატენა\" 1ლ", 6.1m), ("b", "რძე \"ატენა\" 2ლ", 6.2m), ("c", "რძე \"ატენა\" 500მლ", 6.3m), ("d", "\"პეპსი\" 2,0ლ", 9m), ("e", "მაკარონი 500გრ", 9.1m) };
        await ReadAsync("2nabiji", [.. goods.Take(3).Select(g => Offer("2nabiji", g.Item1, g.Item2, g.Item3)), .. goods.Skip(3).Select(g => Offer("2nabiji", g.Item1, g.Item2, 10))]);
        await ReadAsync("zgapari", [.. goods.Take(3).Select(g => Offer("zgapari", g.Item1, g.Item2, 10)), .. goods.Skip(3).Select(g => Offer("zgapari", g.Item1, g.Item2, g.Item3))]);
        async Task<ShopHomeBlockDto> BlockAsync() => (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks.Single(b => b.Code == "worthALook");
        // 3 rows a block at first (docs/PLAN_0.12.md, section 5.2): two milks, then the next kind.
        Assert.Equal((5, "6.1 6.2 9"), await BlockAsync() is var first ? (first.Total, string.Join(' ', first.Lines.Select(l => l.Price.Price.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))) : default);
        await ShopSettingsAsync(new() { Blocks = [new("worthALook", true, 5)] });
        // With 5 rows chosen the third milk comes after the others, because there is room for it.
        Assert.Equal((5, "6.1 6.2 9 9.1 6.3"), await BlockAsync() is var block ? (block.Total, string.Join(' ', block.Lines.Select(l => l.Price.Price.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))) : default);
    }

    [Fact]
    public async Task Home_has_the_blocks_of_the_settings_and_no_empty_one()
    {
        var empty = await ViewAsync(v => v.GetHomeAsync(true, default));
        Assert.Equal(["brief", "myList", "ideas", "secondHand"], empty.Blocks.Select(b => b.Code)); // these say in one line that there is nothing
        Assert.Equal((true, null, false), (empty.Reading.On, empty.Reading.FirstDay, empty.Reading.ShowDates));

        await SellAsync("2nabiji", 4);
        await SellAsync("zgapari", 3.6m, 4.5m, Dec4.AddDays(2));
        await ReadAsync("2nabiji", Goods("cola", "\"პეპსი\" 2,0ლ", 3, 4) with { OfferUntil = Dec4.AddDays(3) });
        var home = await ViewAsync(v => v.GetHomeAsync(false, default));
        Assert.Equal(["brief", "myList", "newYear", "ideas", "worthALook", "endsSoon", "secondHand"], home.Blocks.Select(b => b.Code));
        Assert.Equal("zgapari", Assert.Single(home.Blocks[4].Lines).Price.ShopCode);
        Assert.Equal("zgapari", Assert.Single(home.Blocks[5].Lines).Price.ShopCode);
        Assert.Equal((false, Dec4, Dec4.AddDays(14), true), (home.Reading.On, home.Reading.FirstDay, home.Reading.JudgeFrom, home.Reading.ShowDates));

        await ShopSettingsAsync(new() { Blocks = [new("endsSoon", true), new("myList", false), new("worthALook", true)] });
        Assert.Equal(["endsSoon", "worthALook"], (await ViewAsync(v => v.GetHomeAsync(false, default))).Blocks.Select(b => b.Code));
        GoTo(Dec4.AddDays(31));
        Assert.False((await ViewAsync(v => v.GetHomeAsync(false, default))).Reading.ShowDates);
    }

    /// <summary>"Best first" on the home page and in the list of a kind: a line below a tenth of the middle price of its kind comes last, as in /finds.</summary>
    [Fact]
    public async Task Far_too_cheap_for_its_kind_comes_last_on_home_and_in_the_kind()
    {
        ShopDraft Monitor(string shop, string id, string title, decimal price) => new(id, title, price) { ShopCode = shop, KindCode = "monitors", Url = $"https://{shop}.ge/{id}" };
        await ReadAsync("gorgia", [.. Enumerable.Range(1, 30).Select(n => Monitor("gorgia", $"m{n}", $"Monitor model {n}", 985 + n))]);
        await ReadAsync("alta", Monitor("alta", "cheap", "Monitor arm cable 50", 50), Monitor("alta", "dear", "Monitor model 1200", 1200), Monitor("alta", "near", "Monitor model 900", 900));
        await JudgeAllAsync();
        await ShopSettingsAsync(new() { Blocks = [new("kind", true, 40, "monitors")] });

        var block = (await ViewAsync(v => v.GetHomeAsync(true, default))).Blocks.Single(b => b.Code == "kind");
        Assert.Equal((33, "Monitor model 900", "Monitor model 1200"), (block.Lines.Count, block.Lines[0].Title, block.Lines[^2].Title));
        Assert.Equal("Monitor arm cable 50", block.Lines[^1].Title);
        var list = await PricesAsync(new(Kind: "monitors"));
        Assert.Equal(("Monitor model 900", "Monitor arm cable 50"), (list.Lines[0].Title, list.Lines[^1].Title));
        Assert.Equal("Monitor arm cable 50", (await PricesAsync(new(Kind: "monitors", Order: "price"))).Lines[0].Title); // the order by price stays the price
    }

    // ---- search ----

    [Fact]
    public async Task Search_leads_to_the_kind_in_every_language()
    {
        await ReadMilkAsync();
        await ReadAsync("2nabiji", Goods("pepsi", "\"პეპსი\" 2,0ლ", 3), Goods("coke", "კოკა კოლა 2ლ", 3), Goods("chocolate", "შოკოლადი Chocolate 100გრ", 3), Goods("juice", "ვაშლის წვენი 1ლ", 3));
        await ReadAsync("pricechek", new ShopDraft("v1|alta", "Apple iPhone 15, 256GB", 2500) { ShopName = "Alta", SiteKind = "Phones & gadgets", Place = ShopPlace.SeenOnPricechek });
        Task<ShopSearchDto> Search(string q) => ViewAsync(v => v.SearchAsync(q, default));

        foreach (var (question, opens) in new[]
                 {
                     ("milk", "/shops/kind/milk"), ("რძე", "/shops/kind/milk"), ("rdze", "/shops/kind/milk"), ("cola", "/shops/kind/cola"),
                     ("coca cola", "/shops/kind/cola?brand=Coca-Cola"), ("კოკა კოლა", "/shops/kind/cola?brand=Coca-Cola"), ("pepsi", "/shops/kind/cola?brand=Pepsi"),
                     // Not exactly a kind, or one without prices: Enter shows what was found.
                     ("apple juice", null), ("tires", null), ("winter jacket", null),
                 })
            Assert.Equal(opens, (await Search(question)).FirstAnswer);

        Assert.Equal(["Cola, Coca-Cola, 2 l", "Cola, Pepsi, 2 l"], (await Search("cola")).Products.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain((await Search("კოლა")).Products, p => p.Title.Contains("Chocolate"));
        Assert.Null((await Search("iphone 15")).FirstAnswer);
        Assert.Equal((await ItemAsync("v1|alta")).ProductId, Assert.Single((await Search("iphone 15")).Products).ProductId);
        Assert.Equal($"/shops/products/{(await ItemAsync("v1|alta")).ProductId}", (await Search("apple iphone 15 256gb")).FirstAnswer);
        Assert.Equal(4, (await Search("milk")).Kinds[0].PriceCount);
        Assert.Equal((0, 0, null), (await Search("qwertyuiop")) is var none ? (none.Kinds.Count, none.Products.Count, none.FirstAnswer) : default);
        Assert.Null((await Search(" - ")).FirstAnswer);
    }

    [Theory]
    [InlineData("qurtuki", "jackets")]
    [InlineData("yveli", "cheese")]
    [InlineData("kveli", "cheese")]
    [InlineData("kvercxi", "eggs")]
    [InlineData("arajani", "sour-cream")]
    [InlineData("wyali", "water")]
    [InlineData("nadzvis xe", "christmas-trees")]
    public async Task Georgian_in_latin_letters_is_written_in_several_ways(string question, string kind)
    {
        await ReadAsync("2nabiji", Goods("cheese", "ყველი სულგუნი 1კგ", 20), Goods("present", "საჩუქარი ნაკრები", 30), Goods("eggs", "კვერცხი 10ც", 5), Goods("sour", "არაჟანი 20% 400გრ", 5), Goods("water", "წყალი ბორჯომი 0.5ლ", 2));
        await ReadAsync("dressup", new ShopDraft("jacket", "ქურთუკი Zara", 99) { ShopCode = "dressup", KindCode = "jackets" });
        await ReadAsync("gorgia", Goods("tree", "ნაძვის ხე 150 სმ", 99, shop: "gorgia"));
        Assert.Equal("/shops/kind/" + kind, (await ViewAsync(v => v.SearchAsync(question, default))).FirstAnswer);
        if (kind == "cheese")
            Assert.Equal("ყველი სულგუნი 1კგ", Assert.Single((await PricesAsync(new(Q: question))).Lines).Title);
        await ReadAsync("2nabiji", new ShopDraft("jar", "ყავა ნესკაფე კლასიკი 95გრ", 9) { ShopCode = "2nabiji" });
        Assert.Equal("ყავა ნესკაფე კლასიკი 95გრ", Assert.Single((await ViewAsync(v => v.SearchAsync("nescafe", default))).Products).Title);
        Assert.Equal("საჩუქარი ნაკრები", Assert.Single((await ViewAsync(v => v.SearchAsync("sachuqari", default))).Products).Title);
    }

    [Fact]
    public async Task A_size_in_the_question_is_an_amount_and_not_a_word()
    {
        await ReadAsync("2nabiji", Goods("milk", "რძე \"ატენა\" 3,2% 1000მლ", 4), Goods("small", "რძე \"ატენა\" 1,5% 500მლ", 2), Goods("pepsi", "\"პეპსი\" 2,0ლ", 3));
        await ReadAsync("pricechek", new ShopDraft("v1|alta", "Samsung Galaxy A16 5G", 600) { ShopName = "Alta", SiteKind = "Phones & gadgets", Place = ShopPlace.SeenOnPricechek });
        Task<ShopSearchDto> Search(string q) => ViewAsync(v => v.SearchAsync(q, default));

        foreach (var question in new[] { "milk 1 l", "რძე 1ლ", "milk 1000 ml" })
        {
            var found = await Search(question);
            Assert.Equal(("Milk, Atena, 3.2%, 1 l", "/shops/kind/milk?size=1%20l"), (Assert.Single(found.Products).Name, found.FirstAnswer));
            Assert.Equal("Milk, Atena, 3.2%, 1 l", Assert.Single((await PricesAsync(new(Q: question))).Lines).Name);
        }
        Assert.Equal("Milk, Atena, 3.2%, 1 l", Assert.Single((await PricesAsync(new(Kind: "milk", Size: "1 l"))).Lines).Name);
        Assert.Equal("/shops/kind/cola?brand=Pepsi&size=2%20l", (await Search("pepsi 2 l")).FirstAnswer);
        // Nothing has this size, so Enter opens nothing, and "5g" of a phone is a word again.
        Assert.Equal((0, null), (await Search("milk 5 l")) is var none ? (none.Products.Count, none.FirstAnswer) : default);
        Assert.Equal("Samsung Galaxy A16 5G", Assert.Single((await Search("galaxy 5g")).Products).Name);
    }

    // ---- my list ----

    [Fact]
    public async Task The_form_shows_what_fits_before_it_is_saved()
    {
        await ReadAsync("2nabiji", Goods("pepsi", "\"პეპსი\" 2,0ლ", 3), Goods("icola", "\"iCola\" 2,0ლ", 1.99m), Goods("small", "\"iCola\" 1,0ლ", 1.2m));
        var preview = await ViewAsync(v => v.PreviewAsync(new() { KindCode = "cola", SizeAmount = 2, SizeUnit = "l", Amount = 3 }, default));
        Assert.Equal((2, "Cola, iCola, 2 l", true), (preview.PriceCount, preview.Now!.Name, preview.Reached));
        Assert.Equal(["Pepsi", "iCola"], preview.Brands.Order(StringComparer.Ordinal));
        Assert.False((await ViewAsync(v => v.PreviewAsync(new() { KindCode = "cola", Brand = "Pepsi", Amount = 2.99m }, default))).Reached);
        Assert.Equal((0, null), (await ViewAsync(v => v.PreviewAsync(new() { KindCode = "milk", Amount = 3 }, default))) is var none ? (none.PriceCount, none.Now) : default);
        Assert.Empty(await ReadAsync(db => db.ShopTargets.ToListAsync()));
    }

    // ---- the overview ----

    [Fact]
    public async Task The_overview_counts_a_kind_with_everything_below_it()
    {
        await ReadMilkAsync();
        await ReadAsync("2nabiji", Goods("cola", "\"პეპსი\" 2,0ლ", 3));
        await SaveAsync(new CollectionRun { SourceCode = "2nabiji", Kind = RunKind.Shop, Status = RunStatus.Running, StartedAt = Time.GetUtcNow() });
        var shops = await ViewAsync(v => v.GetShopsAsync(true, default));
        Assert.Equal((5, 4, 1), (shops.Kinds.Single(k => k.Code == "food").PriceCount, shops.Kinds.Single(k => k.Code == "milk").PriceCount, shops.Kinds.Single(k => k.Code == "cola").PriceCount));
        Assert.Equal((5, Dec4), shops.Shops.Single(s => s.Code == "2nabiji") is var shop ? (shop.PriceCount, shop.SeenOn) : default);
        Assert.Equal(("2nabiji", true), (shops.Reading.Running, shops.NewYear));
    }
}
