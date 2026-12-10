using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>"Same product?": pairs that may be one product, and the owner's answers (docs/PLAN_0.10.md, sections 9.2 and 9.5).</summary>
public class ShopSameTests(TestDatabase database) : ShopDatabaseTest(database)
{
    private const string Skhivi = "skhivistore.ge", Gstore = "gstore.ge", Usmobi = "usmobi.ge", Techno = "technopark.ge";

    private static ShopDraft Thing(string shop, string id, string title, decimal price, string? brand = null, string? barcode = null, string? kind = null) =>
        new(id, title, price) { ShopCode = shop, Brand = brand, Barcode = barcode, KindCode = kind, Stock = ShopStock.InStock };

    /// <summary>The kind of a site that is not in the test database depends on what it sells, so it is given.</summary>
    private static ShopDraft Fryer(string shop, string id, string title, decimal price) => Thing(shop, id, title, price, kind: "air-fryers");

    private async Task ShopsAsync(params string[] codes)
    {
        await using var db = Db();
        foreach (var code in codes.Where(c => !db.Shops.Any(s => s.Code == c)))
            db.Add(new Shop { Code = code, Name = code });
        await db.SaveChangesAsync();
    }

    private async Task<List<SamePair>> PairsAsync(DateOnly? today = null)
    {
        await using var db = Db();
        return await new ShopSame(db).PairsAsync(today ?? Day, default);
    }

    private async Task<long?> JoinAsync(long a, long b)
    {
        await using var db = Db();
        return await new ShopSorter(db).JoinAsync(a, b, Day, default);
    }

    private async Task<int> PriceRowsAsync()
    {
        await using var db = Db();
        return await db.ShopPrices.CountAsync();
    }

    private async Task<long> ProductOfAsync(string externalId) => (await ItemAsync(externalId)).ProductId;

    private async Task ReadIphonesAsync()
    {
        await ShopsAsync(Skhivi, Gstore, Usmobi);
        await ReadAsync(Skhivi, Day, Thing(Skhivi, "s1", "Apple iPhone 15 128GB Black", 2400, "Apple"));
        await ReadAsync(Gstore, Day, Thing(Gstore, "g1", "iPhone 15 128 GB (Blue)", 2350));
        await ReadAsync(Usmobi, Day, Thing(Usmobi, "u1", "Smartphone Apple iPhone 15 128GB Dual SIM", 2450));
    }

    [Fact]
    public async Task Three_shops_of_one_phone_are_proposed_by_the_model_and_two_answers_make_one_product()
    {
        await ReadIphonesAsync();
        var items = await ItemsAsync();
        Assert.Equal(3, items.Select(i => i.ProductId).Distinct().Count()); // the key joins nothing by itself
        Assert.Single(items.Select(i => i.Product!.DeviceKey).Distinct());
        Assert.NotNull(items[0].Product!.DeviceKey);
        Assert.Equal(3, items.Select(i => i.Product!.FactKey).Distinct().Count()); // colours and "dual sim" make other fact keys
        Assert.All(items, i => Assert.Null(i.Product!.ModelKey)); // finds keep two lines until the owner says Same
        var prices = await PriceRowsAsync();

        var pairs = await PairsAsync();
        Assert.Equal(2, pairs.Count);
        Assert.All(pairs, p => Assert.Equal((SameReason.Model, "Apple iPhone 15, 128 GB"), (p.Reason, p.Model)));

        var first = await JoinAsync(pairs[0].A.Id, pairs[0].B.Id);
        Assert.Equal(pairs[0].A.Id, first);
        var next = Assert.Single(await PairsAsync());
        Assert.Equal(SameReason.Model, next.Reason);
        var all = await JoinAsync(next.A.Id, next.B.Id);

        items = await ItemsAsync();
        Assert.All(items, i => Assert.Equal(all, i.ProductId));
        Assert.Equal(3, items.Select(i => i.ShopCode).Distinct().Count());
        Assert.Equal(prices, await PriceRowsAsync());
        Assert.Empty(await PairsAsync());
    }

    [Fact]
    public async Task A_pair_joins_without_a_common_fact_key_and_only_when_it_passes_the_rules()
    {
        await ReadIphonesAsync();
        var (skhivi, gstore, usmobi) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"), await ProductOfAsync("u1"));
        await using (var db = Db())
        {
            // Products without a brand have no fact key (product 102962 of 'iphone 15').
            await db.ShopProducts.Where(p => p.Id == gstore || p.Id == usmobi).ExecuteUpdateAsync(s => s.SetProperty(p => p.FactKey, (string?)null));
            await db.ShopItems.Where(i => i.ProductId == gstore || i.ProductId == usmobi).ExecuteUpdateAsync(s => s.SetProperty(i => i.Brand, (string?)null));
            // The existing answer of "Perhaps the same" needs one fact key, as before.
            Assert.Null(await new ShopSorter(db).AnswerAsync(skhivi, gstore, true, default));
        }
        var prices = await PriceRowsAsync();

        Assert.Equal(Math.Min(gstore, usmobi), await JoinAsync(gstore, usmobi)); // both fact keys null
        Assert.Equal(Math.Min(skhivi, gstore), await JoinAsync(skhivi, Math.Min(gstore, usmobi))); // a key with black and none
        Assert.Single((await ItemsAsync()).Select(i => i.ProductId).Distinct());
        Assert.Equal(prices, await PriceRowsAsync());
    }

    [Fact]
    public async Task Another_kind_a_used_one_the_same_shop_or_a_missing_product_is_refused()
    {
        await ReadIphonesAsync();
        await ReadAsync(SourceCodes.Breezy, Day, Thing(SourceCodes.Breezy, "b1", "Apple iPhone 15 128 GB, used, grade C", 2300) with { Condition = ShopCondition.Used });
        await ReadAsync(Gstore, Day, Thing(Gstore, "g2", "Apple iPhone 15 128GB Green", 2380));
        var (skhivi, gstore, usmobi, used, gstoreGreen) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"), await ProductOfAsync("u1"), await ProductOfAsync("b1"), await ProductOfAsync("g2"));
        Assert.Equal(ShopCondition.Used, (await ItemAsync("b1")).Product!.Condition);

        // A used one is never in a pair with a new one.
        Assert.DoesNotContain(await PairsAsync(), p => p.A.Id == used || p.B.Id == used);
        Assert.Equal(0, await JoinAsync(skhivi, used));
        Assert.Equal(0, await JoinAsync(gstore, gstoreGreen)); // one shop
        Assert.Equal(0, await JoinAsync(skhivi, skhivi)); // one product already
        Assert.Null(await JoinAsync(skhivi, 999_999));
        await using (var db = Db())
            await db.ShopProducts.Where(p => p.Id == usmobi).ExecuteUpdateAsync(s => s.SetProperty(p => p.KindCode, "tablets"));
        Assert.Equal(0, await JoinAsync(skhivi, usmobi));
        Assert.Equal(5, (await ItemsAsync()).Select(i => i.ProductId).Distinct().Count());
    }

    [Fact]
    public async Task Other_goods_are_pairs_by_their_words_brand_size_and_price()
    {
        await ShopsAsync(Techno, Gstore);
        // Within 1.5 times of the price, so that only the other size keeps them apart.
        await ReadAsync(Techno, Day, Fryer(Techno, "t1", "Philips Airfryer XL 6.2 l black", 299), Fryer(Techno, "t2", "Philips Airfryer XXL 7.3L", 330),
            Fryer(Techno, "t3", "Philips Airfryer XL 7.3L", 309));
        await ReadAsync(Gstore, Day, Fryer(Gstore, "g1", "Philips Airfryer XL 6.2L", 319));
        var pair = Assert.Single(await PairsAsync());
        Assert.Equal((SameReason.Words, 100, null), (pair.Reason, pair.Score, pair.Model));
        Assert.Equal([await ProductOfAsync("t1"), await ProductOfAsync("g1")], new[] { pair.A.Id, pair.B.Id }.Order());

        // 1.67 times the price: no pair.
        await ReadAsync(Gstore, Day.AddDays(1), Fryer(Gstore, "g1", "Philips Airfryer XL 6.2L", 499));
        Assert.Empty(await PairsAsync(Day.AddDays(1)));
    }

    /// <summary>A large brand in one kind would compare nearly every two of its products: each one only with the nearest cheaper ones.</summary>
    [Theory]
    [InlineData(19, true)]
    [InlineData(21, false)]
    public async Task Of_a_large_group_a_product_is_compared_with_the_nearest_cheaper_ones_only(int between, bool paired)
    {
        await ShopsAsync(Techno, Gstore);
        ShopDraft[] techno = [Fryer(Techno, "t0", "Philips Airfryer XL 6.2L", 200), .. Enumerable.Range(1, between).Select(i => Fryer(Techno, $"t{i}", $"Philips Airfryer XL 6.2L series{i} edition{i}", 200 + i))];
        await ReadAsync(Techno, Day, techno);
        await ReadAsync(Gstore, Day, Fryer(Gstore, "g1", "Philips Airfryer XL 6.2L", 290));
        var (t0, g1) = (await ProductOfAsync("t0"), await ProductOfAsync("g1"));
        Assert.Equal(paired, (await PairsAsync()).Exists(p => (p.A.Id, p.B.Id) == (Math.Min(t0, g1), Math.Max(t0, g1))));
    }

    [Fact]
    public async Task Not_the_same_never_comes_again_and_skip_comes_after_seven_days()
    {
        await ReadIphonesAsync();
        var pairs = await PairsAsync();
        await using (var db = Db())
        {
            Assert.True(await new ShopSame(db).SayAsync(pairs[0].B.Id, pairs[0].A.Id, skip: false, ShopData.At(Day), default));
            Assert.True(await new ShopSame(db).SayAsync(pairs[1].A.Id, pairs[1].B.Id, skip: true, ShopData.At(Day), default));
            Assert.False(await new ShopSame(db).SayAsync(pairs[1].A.Id, 999_999, skip: true, ShopData.At(Day), default));
            Assert.Equal(0, await new ShopSorter(db).JoinAsync(pairs[0].A.Id, pairs[0].B.Id, Day, default)); // said: not the same
        }
        var after = await PairsAsync();
        Assert.DoesNotContain(after, p => (p.A.Id, p.B.Id) == (pairs[0].A.Id, pairs[0].B.Id) || (p.A.Id, p.B.Id) == (pairs[1].A.Id, pairs[1].B.Id));
        Assert.Contains(await PairsAsync(Day.AddDays(7)), p => (p.A.Id, p.B.Id) == (pairs[1].A.Id, pairs[1].B.Id));
        Assert.DoesNotContain(await PairsAsync(Day.AddDays(7)), p => (p.A.Id, p.B.Id) == (pairs[0].A.Id, pairs[0].B.Id));
    }

    [Fact]
    public async Task A_barcode_that_is_split_by_its_sizes_comes_before_words_with_its_doubt()
    {
        const string Barcode = "4600699506577";
        await ShopsAsync(Techno, Gstore);
        await ReadAsync(SourceCodes.Zgapari, Day, Thing(SourceCodes.Zgapari, "z1", "Mayonnaise Sloboda 200 ml", 3.5m, barcode: Barcode));
        await ReadAsync(SourceCodes.Nabiji, Day, Thing(SourceCodes.Nabiji, "n1", "Mayonnaise Sloboda 200 g", 3.7m, barcode: Barcode));
        await ReadAsync(Techno, Day, Fryer(Techno, "t1", "Philips Airfryer XL 6.2 l black", 299));
        await ReadAsync(Gstore, Day, Fryer(Gstore, "g1", "Philips Airfryer XL 6.2L", 319));
        Assert.NotEqual(await ProductOfAsync("z1"), await ProductOfAsync("n1"));

        var pairs = await PairsAsync();
        Assert.Equal([SameReason.Barcode, SameReason.Words], pairs.Select(p => p.Reason));
        Assert.Equal([await ProductOfAsync("z1"), await ProductOfAsync("n1")], new[] { pairs[0].A.Id, pairs[0].B.Id }.Order());
    }

    [Fact]
    public async Task What_the_owner_said_about_a_joined_product_stays()
    {
        await ReadIphonesAsync();
        await ShopsAsync(Techno);
        await ReadAsync(Techno, Day, Thing(Techno, "t1", "Apple iPhone 15 128GB White", 2420));
        var (skhivi, gstore, techno) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"), await ProductOfAsync("t1"));
        await using (var db = Db())
            await new ShopSame(db).SayAsync(gstore, techno, skip: false, ShopData.At(Day), default);
        var older = await JoinAsync(skhivi, gstore);
        Assert.NotNull(older);
        Assert.DoesNotContain(await PairsAsync(), p => p.A.Id == Math.Min(older!.Value, techno) && p.B.Id == Math.Max(older.Value, techno));
    }

    [Fact]
    public async Task What_the_owner_said_stays_when_perhaps_the_same_joins_the_product()
    {
        await ReadIphonesAsync();
        var (skhivi, gstore, usmobi) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"), await ProductOfAsync("u1"));
        var (older, newer) = (Math.Min(skhivi, gstore), Math.Max(skhivi, gstore));
        await using (var db = Db())
        {
            await new ShopSame(db).SayAsync(newer, usmobi, skip: false, ShopData.At(Day), default);
            // "Perhaps the same" asks about two products with one fact key.
            await db.ShopProducts.Where(p => p.Id == older || p.Id == newer).ExecuteUpdateAsync(s => s.SetProperty(p => p.FactKey, "apple|phones|memory=128;model=15|"));
            Assert.Equal(older, await new ShopSorter(db).AnswerAsync(older, newer, true, default));
        }
        Assert.DoesNotContain(await PairsAsync(), p => (p.A.Id, p.B.Id) == (Math.Min(older, usmobi), Math.Max(older, usmobi)));
    }

    [Fact]
    public async Task The_model_is_named_by_a_title_that_gives_the_key()
    {
        const string Barcode = "4006381333931";
        await ShopsAsync(Skhivi, Gstore, Usmobi);
        await ReadAsync(Skhivi, Day, Thing(Skhivi, "s1", "Apple iPhone 15 128GB Black", 2400, "Apple", Barcode));
        await ReadAsync(Usmobi, Day, Thing(Usmobi, "u1", "Apple iPhone 15 Black", 2300, "Apple", Barcode));
        await ReadAsync(Gstore, Day, Thing(Gstore, "g1", "iPhone 15 128 GB (Blue)", 2350));
        Assert.Equal(await ProductOfAsync("s1"), await ProductOfAsync("u1")); // its cheapest title says no memory

        var pair = Assert.Single(await PairsAsync());
        Assert.Equal((SameReason.Model, "Apple iPhone 15, 128 GB"), (pair.Reason, pair.Model));
    }

    [Fact]
    public async Task A_refurbished_device_is_no_pair_by_words_with_a_plain_one()
    {
        await ShopsAsync(Techno, Gstore);
        await ReadAsync(Techno, Day, Thing(Techno, "t1", "Samsung Galaxy S24 256GB Refurbished", 1800, kind: "phones"));
        await ReadAsync(Gstore, Day, Thing(Gstore, "g1", "Samsung Galaxy S24 256GB", 2000, kind: "phones"));
        Assert.Empty(await PairsAsync());
    }

    [Fact]
    public async Task The_list_is_kept_a_few_minutes_and_an_answer_takes_its_pair_away_at_once()
    {
        static SameProduct Side(long id) => new(id, "phones", "Apple", null, null, null, [], $"Phone {id}", "shop", ["shop"], 100, []);
        var made = 0;
        Task<List<SamePair>> Make()
        {
            made++;
            return Task.FromResult<List<SamePair>>([new(Side(1), Side(2), SameReason.Words, 80, null), new(Side(3), Side(4), SameReason.Words, 80, null)]);
        }
        var cache = new ShopSameCache();
        var now = ShopData.At(Day);

        Assert.Equal(2, (await cache.PairsAsync(Day, now, Make)).Count);
        Assert.Equal(2, (await cache.PairsAsync(Day, now.AddMinutes(4), Make)).Count);
        Assert.Equal(1, made); // a page, another page and a click do not make it again
        cache.Drop(2, 1); // Not the same, or Skip
        Assert.Equal([3L], (await cache.PairsAsync(Day, now.AddMinutes(4), Make)).Select(p => p.A.Id));
        Assert.Equal(1, made);

        Assert.Equal(2, (await cache.PairsAsync(Day, now.AddMinutes(5), Make)).Count);
        Assert.Equal(2, made);
        cache.Clear(); // a join can make other pairs
        await cache.PairsAsync(Day, now.AddMinutes(5), Make);
        await cache.PairsAsync(Day.AddDays(1), now.AddMinutes(6), Make); // a new day: a skipped pair may come again
        Assert.Equal(4, made);
    }

    [Fact]
    public async Task A_console_whose_title_says_no_memory_is_a_pair_with_one_that_says_it()
    {
        await ShopsAsync(Techno, Gstore);
        await ReadAsync(Techno, Day, Thing(Techno, "t1", "Sony PlayStation 5 Slim Digital Edition 1TB", 1500, kind: "game-consoles"),
            Thing(Techno, "t2", "Sony PlayStation 4 Slim 500GB", 900, kind: "game-consoles"));
        await ReadAsync(Gstore, Day, Thing(Gstore, "g1", "PS5 Slim Digital", 1450, kind: "game-consoles"),
            Thing(Gstore, "g2", "Sony PlayStation 4 Slim 1TB", 1000, kind: "game-consoles"));

        var pair = Assert.Single(await PairsAsync()); // two memories that both are said stay two models
        Assert.Equal((SameReason.Model, "Sony PlayStation 5 Slim Digital"), (pair.Reason, pair.Model));
        Assert.Equal([await ProductOfAsync("t1"), await ProductOfAsync("g1")], new[] { pair.A.Id, pair.B.Id }.Order());
    }

    /// <summary>"Look in the USA" goes with the product, and so do the weight and box the owner chose (docs/PLAN_0.11.md, section 10).</summary>
    [Fact]
    public async Task Joined_products_keep_their_searches_abroad()
    {
        await ReadIphonesAsync();
        var (older, newer) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"));
        (older, newer) = (Math.Min(older, newer), Math.Max(older, newer));
        await using (var db = Db())
        {
            var at = DateTimeOffset.UtcNow;
            if (!await db.Sources.AnyAsync(s => s.Code == "bestbuy"))
                db.Add(new Source { Code = "bestbuy", Name = "Best Buy", BaseUrl = "https://api.bestbuy.com", ConnectorLevel = 1, Market = MarketCodes.Usa });
            db.AddRange(
                new AbroadSearch { Market = MarketCodes.Usa, ProductId = older, MadeBy = SearchMadeBy.Ideas, CreatedAt = at },
                new AbroadSearch { Market = MarketCodes.Usa, ProductId = newer, MadeBy = SearchMadeBy.Product, WeightKg = 0.4m, BoxCm = [20, 12, 6],
                    Conditions = ["New", "Used"], MaxUsd = 250, Paused = true, CreatedAt = at },
                new AbroadSearch { Market = MarketCodes.Usa, ProductId = newer, SourceCode = "bestbuy", MadeBy = SearchMadeBy.Product, CreatedAt = at });
            await db.SaveChangesAsync();
        }
        Assert.Equal(older, await JoinAsync(older, newer));
        await using (var db = Db())
        {
            var searches = await db.AbroadSearches.OrderBy(s => s.Id).ToListAsync();
            Assert.All(searches, s => Assert.Equal(older, s.ProductId));
            Assert.Equal([null, "bestbuy"], searches.Select(s => s.SourceCode));
            Assert.Equal(0.4m, searches[0].WeightKg);
            Assert.Equal([20, 12, 6], searches[0].BoxCm!);
            // The owner's own line wins over one of the ideas, with what he chose: it stays when the product is no idea any more.
            Assert.Equal((SearchMadeBy.Product, 250m, true), (searches[0].MadeBy, searches[0].MaxUsd, searches[0].Paused));
            Assert.Equal(["New", "Used"], searches[0].Conditions);
        }
    }

    /// <summary>The answers of "Same in the USA?" go with the product too; one of the product that stays wins (docs/PLAN_0.11.md, section 10).</summary>
    [Fact]
    public async Task Joined_products_keep_their_answers_about_the_USA()
    {
        await ReadIphonesAsync();
        var (older, newer) = (await ProductOfAsync("s1"), await ProductOfAsync("g1"));
        (older, newer) = (Math.Min(older, newer), Math.Max(older, newer));
        var at = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        await using (var db = Db())
        {
            db.AddRange(
                new MarketPair { ProductId = older, UsKey = "gtin:0194253401234", Answer = PairAnswer.NotSame, SaidAt = at },
                new MarketPair { ProductId = newer, UsKey = "gtin:0194253401234", Answer = PairAnswer.Same, SaidAt = at },
                new MarketPair { ProductId = newer, UsKey = "device:apple|phones|15|memory=128", Answer = PairAnswer.Same, SaidAt = at, Reason = "Model" },
                new MarketPair { ProductId = newer, UsKey = "ebay-epid:9", Answer = PairAnswer.NotSame, SaidAt = at, SkipUntil = new DateOnly(2026, 12, 15) });
            await db.SaveChangesAsync();
        }
        Assert.Equal(older, await JoinAsync(older, newer));
        await using (var db = Db())
        {
            var pairs = await db.MarketPairs.OrderBy(p => p.UsKey).ToListAsync();
            Assert.All(pairs, p => Assert.Equal(older, p.ProductId));
            Assert.Equal(
                [("device:apple|phones|15|memory=128", PairAnswer.Same, (DateOnly?)null, "Model"), ("ebay-epid:9", PairAnswer.NotSame, new DateOnly(2026, 12, 15), null), ("gtin:0194253401234", PairAnswer.NotSame, null, null)],
                pairs.Select(p => (p.UsKey, p.Answer, p.SkipUntil, p.Reason)));
        }
    }
}
