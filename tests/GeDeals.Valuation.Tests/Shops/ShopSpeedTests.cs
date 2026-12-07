using System.Diagnostics;
using System.Globalization;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit.Abstractions;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Started by hand with SHOP_SPEED=500000 (at least 50000). It needs about 1 GB on the disk for some minutes, and the database is dropped at its end.</summary>
public class ShopSpeedTests(TestDatabase database, ITestOutputHelper output) : ShopDatabaseTest(database)
{
    /// <summary>docs/PLAN_MARKET.md, section 11: a page of 100 cards is stored in half a second. With more than one second part A is not finished.</summary>
    [Fact]
    public async Task A_page_of_100_cards_among_all_goods()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SHOP_SPEED"), out var count))
            return;
        static ShopDraft Thing(int id, decimal price) => new($"n{id}", $"Bosch GSB {id} დრელი 18V 2x2.0Ah", price)
        {
            ShopCode = "domino", Brand = "Bosch", MakerCode = $"GSB{id}", Barcode = ShopData.RealBarcode(486000000000 + id), SiteKind = "დრელები", Stock = ShopStock.InStock, StockCount = 5,
            Url = $"https://domino.example.com/{id}", Attributes = new Dictionary<string, string> { ["ძაბვა"] = "18V", ["ფერი"] = "ლურჯი" },
        };
        await ReadAsync(SourceCodes.Domino, Day, Thing(0, 100));
        await using var db = Db();
        db.Database.SetCommandTimeout(1800);
        db.Add(new SettingsRow());
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlAsync($"""
            insert into shop_products select (jsonb_populate_record(p, jsonb_build_object('id', 1000 + g, 'name_key', p.name_key || g, 'model_key', p.model_key || g, 'code_key', replace(p.code_key, 'GSB0', 'GSB' || g), 'barcode', '9' || lpad(g::text, 12, '0')))).*
            from shop_products p, generate_series(1, {count}) g;
            insert into shop_items select (jsonb_populate_record(i, jsonb_build_object('id', 1000 + g, 'product_id', 1000 + g, 'external_id', 'n' || g, 'title', replace(i.title, 'GSB 0', 'GSB ' || g), 'maker_code', 'GSB' || g, 'barcode', null))).*
            from shop_items i, generate_series(1, {count}) g;
            insert into shop_prices select (jsonb_populate_record(p, jsonb_build_object('id', 1000 + g, 'item_id', 1000 + g))).* from shop_prices p, generate_series(1, {count}) g;
            """);
        foreach (var table in new[] { "shop_products", "shop_items", "shop_prices" })
            await db.Database.ExecuteSqlRawAsync($"select setval(pg_get_serial_sequence('{table}', 'id'), (select max(id) from {table}))");
        await db.Database.ExecuteSqlRawAsync("analyze shop_products, shop_items, shop_prices");
        Assert.Equal(count + 1, await db.ShopItems.CountAsync());

        async Task<long> TimeAsync(string what, Func<Task> work)
        {
            var watch = Stopwatch.StartNew();
            await work();
            output.WriteLine($"{what}: {watch.ElapsedMilliseconds} ms");
            return watch.ElapsedMilliseconds;
        }
        var slowest = 0L;
        for (var page = 0; page < 10; page++)
        {
            ShopStored? stored = null;
            var from = 1000 + page * 5000;
            // Half of the pages are known and have other prices, the others are new.
            var drafts = Enumerable.Range(page % 2 == 0 ? from : count + from, 100).Select(i => Thing(i, 101 + page)).ToArray();
            var time = await TimeAsync($"page {page}", async () => stored = await ReadAsync(SourceCodes.Domino, Day.AddDays(1), drafts));
            Assert.Equal(page % 2 == 0 ? (0, 100) : (100, 0), (stored!.New, page % 2 == 0 ? stored.Changed : 0));
            slowest = page < 2 ? slowest : Math.Max(slowest, time); // the first ones also build the questions
            await using var judging = Db();
            await TimeAsync("  judging it", () => new ShopPriceService(judging, new FakeTimeProvider(ShopData.At(Day.AddDays(1), 13))).RecalculateAsync([.. stored.ProductIds], default));
        }
        Assert.InRange(slowest, 0, 1000);
    }

    // Kind by the title, as a reader brings it. {n} makes each one another thing.
    private static readonly string[] Titles =
    [
        "Michelin X-Ice {n} 205/55 R16 ზამთრის საბურავი", "Pirelli Cinturato {n} 195/65 R15 ზაფხულის საბურავი", "Alloy rim {n} R17 5x112 დისკი", "Apple iPhone 15 256GB Black {n}", "Samsung Galaxy S24 8/256GB {n}",
        "Xiaomi Redmi Note 13 8/128GB Blue {n}", "Samsung QE55Q{n} 55\" 4K TV", "LG OLED65C{n} 65\" TV ტელევიზორი", "Lenovo IdeaPad {n} 15.6\" i5 16GB 512GB SSD ლეპტოპი", "Bosch GSR {n} 18V დრელი", "Makita DF{n} 18V drill",
        "Nike Pegasus {n} sneakers", "Timberland boots {n}", "Puma Winter Jacket {n} Black", "Zara dress {n} Red", "LEGO Technic {n} კონსტრუქტორი", "Barbie doll {n}", "კუთხის დივანი {n} ნაცრისფერი", "ოფისის სავარძელი {n}",
        "საძინებლის საწოლი {n} 160x200", "რძე {n} 3.2% 1ლ", "Coca Cola {n} 2ლ", "ყავა Lavazza {n} 250გრ", "შოკოლადი Milka {n} 100გრ", "შამპუნი Nivea {n} 400მლ", "სარეცხი ფხვნილი Ariel {n} 3კგ", "Bosch WAN{n} სარეცხი მანქანა 8კგ",
        "Samsung RB{n} მაცივარი 340ლ", "Gree GWH12{n} კონდიციონერი 12000 BTU", "Philips HD{n} ჩაიდანი 1.7ლ", "Dyson V{n} მტვერსასრუტი", "წიგნი ვეფხისტყაოსანი {n}", "Harry Potter book {n}", "Yamaha F{n} acoustic guitar", "Shimano {n} სპინინგი 2.4მ",
        "Coleman tent {n} კარავი 4 კაციანი", "Trek {n} ველოსიპედი 29", "Royal Canin {n} ძაღლის საკვები 15კგ", "Castrol Edge {n} 5W-30 4L ძრავის ზეთი", "Varta {n} აკუმულატორი 74Ah", "LED ნათურა {n} E27 12W", "ჭაღი {n} შავი",
        "ლამინატი {n} 8მმ 33 კლასი", "კერამოგრანიტი {n} 60x60", "Grohe {n} შემრევი", "ხელოვნური ნაძვის ხე {n} 180სმ", "ახალი წლის განათება {n} 10მ", "Sony PlayStation 5 {n} Slim 1TB", "Canon EOS R{n} camera", "Seiko {n} საათი",
    ];

    /// <summary>docs/PLAN_MARKET.md, section 6.2: no answer of the search needs more than half a second, and 300 ms is the goal.</summary>
    [Fact]
    public async Task Finding_among_all_goods()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SHOP_SPEED"), out var count))
            return;
        string[] shops = ["gorgia", "domino", "topsport", "2nabiji", "alta"];
        foreach (var shop in shops)
            await ReadAsync(shop, Day, [.. Titles.Select((t, i) => new ShopDraft($"{shop}{i}", t.Replace("{n}", (700 + i).ToString(CultureInfo.InvariantCulture)), 20 + i * 13)
            {
                ShopCode = shop, OldPrice = i % 4 == 0 ? 30 + i * 15 : null, OfferUntil = i % 8 == 0 ? Day.AddDays(20) : null, Url = $"https://{shop}.example.com/{i}",
                Sizes = t.Contains("Pegasus") || t.Contains("boots") ? [new("42", true), new("43", false)] : t.Contains("Jacket") || t.Contains("dress") ? [new("M", true), new("L", null)] : [],
            })]);
        var clock = new FakeTimeProvider(ShopData.At(Day, 13));
        await using var db = Db();
        db.Database.SetCommandTimeout(1800);
        db.Add(new SettingsRow());
        await db.SaveChangesAsync();
        await new ShopPriceService(db, clock).RecalculateAsync(null, default);
        var rows = await db.Finds.CountAsync();
        var watch = Stopwatch.StartNew();
        // As many of each as together are so many. The half is joined at two shops, every tenth is used, and prices and brands are different.
        // Every fourth costs a quarter less at gorgia, so that other shops ask more and niches are written.
        await db.Database.ExecuteSqlAsync($"""
            create temp table copies as select p.id, 100000 + row_number() over (order by g, p.id) as new_id, g from shop_products p, generate_series(1, ({count} / {rows} + 1) * case when p.kind_code = 'phones' then 26 else 10 end / 10) g order by g, p.id limit {count};
            create index on copies (id);
            analyze copies, shop_products, shop_items, shop_prices, finds;
            insert into shop_products select r.* from shop_products p join copies c on c.id = p.id
                cross join lateral jsonb_populate_record(p, jsonb_build_object('id', c.new_id, 'name_key', p.name_key || c.g, 'fact_key', p.fact_key || c.g, 'code_key', null, 'model_key', null, 'barcode', null,
                'condition', case when c.g % 10 = 0 then 'Used' else 'New' end, 'search_text', p.search_text || ' ' || 'm' || c.g)) r;
            analyze shop_products;
            insert into shop_items select r.* from shop_items i join copies c on c.id = i.product_id
                cross join lateral jsonb_populate_record(i, jsonb_build_object('id', c.new_id * 300 + i.id, 'product_id', c.new_id, 'external_id', i.external_id || '-' || c.g, 'title', i.title || ' M' || c.g, 'price', round(i.price * (1 + (c.g % 997) / 1000.0) * case when c.g % 4 = 0 and i.shop_code = 'gorgia' then 0.75 else 1 end, 2),
                'condition', case when c.g % 10 = 0 then 'Used' else 'New' end)) r where i.id <= 300;
            insert into shop_prices select r.* from shop_items i join shop_prices p on p.item_id = i.id join copies c on c.id = i.product_id
                cross join lateral jsonb_populate_record(p, jsonb_build_object('id', c.new_id * 300 + p.id, 'item_id', c.new_id * 300 + p.item_id, 'price', round(p.price * (1 + (c.g % 997) / 1000.0), 2))) r where i.id <= 300;
            insert into finds select r.* from finds f join copies c on c.id = f.product_id
                cross join lateral jsonb_populate_record(f, jsonb_build_object('id', c.new_id, 'product_id', c.new_id, 'price', round(f.price * (1 + (c.g % 997) / 1000.0), 2), 'model_key', null,
                'brand', case when c.g % 3 = 0 then 'Brand ' || c.g % 400 else f.brand end, 'condition', case when c.g % 10 = 0 then 'Used' else 'New' end, 'words', f.words::text || ' ''m' || c.g || '''', 'rank', f.rank + c.g % 3, 'rank_pct', c.g % 40,
                'gap_gel', case when c.g % 50 = 0 then 20 + c.g % 90 end, 'gap_pct', case when c.g % 50 = 0 then 10 end, 'gap_reason', case when c.g % 50 = 0 then 'OtherShop' end)) r;
            """);
        await db.Database.ExecuteSqlRawAsync("analyze shop_products, shop_items, shop_prices, finds");
        output.WriteLine($"{await db.Finds.CountAsync()} rows in finds, {await db.ShopItems.CountAsync()} prices, made in {watch.Elapsed.TotalSeconds:0} s");

        var words = new ShopWords();
        var slow = new List<string>();
        async Task TimeAsync<T>(string what, Func<AppDbContext, Task<T>> ask, Func<T, object> of)
        {
            var (times, result) = (new List<long>(), default(T));
            for (var i = 0; i < 4; i++)
            {
                await using var own = Db();
                watch.Restart();
                result = await ask(own);
                times.Add(watch.ElapsedMilliseconds);
            }
            var usual = times.Skip(1).Order().ElementAt(1);
            output.WriteLine($"{what} | {of(result!)} | first {times[0]} ms | then {usual} ms");
            if (usual > 500)
                slow.Add($"{what}: {usual} ms");
        }
        async Task FindAsync(string what, string? q = null, string? kind = null, string? order = null, string? brand = null, string? size = null, decimal? max = null, int page = 1, params (string, string)[] facts) =>
            await TimeAsync("finds: " + what, own => new FindService(own, words, clock).GetAsync(new(q, kind, null, brand, null, null, max, size, null, order, page, false, facts.ToDictionary()), default),
                f => $"{f.Total} lines{(f.TooMany ? ", only kinds counted" : "")}");

        await TimeAsync("words in memory", own => words.GetAsync(own, Day, default), _ => "");
        await FindAsync("a word, cheapest first", "michelin", order: "price");
        await FindAsync("two words and a fact", "iphone 256 black");
        await FindAsync("winter tyres 205/55 r16", "winter tyres 205/55 r16");
        await FindAsync("wheels", "wheels");
        await FindAsync("the largest kind with a fact", kind: "phones", facts: ("memory", "256"));
        await FindAsync("a kind with a range and a price", kind: "tvs", max: 900, facts: ("tv-screen", "50-60"));
        await FindAsync("boots 42", "boots 42");
        await FindAsync("a group: tech", kind: "tech");
        await FindAsync("a group with a brand", kind: "tech", brand: "Brand 100");
        await FindAsync("two letters", "sa");
        await FindAsync("no hit at all", "qwertyuiop");
        await FindAsync("everything, best first");
        await FindAsync("everything, page 20", order: "price", page: 20);
        await FindAsync("everything in my sizes", size: "my");
        foreach (var q in new[] { "wheels", "iphone", "qwertyuiop" })
            await TimeAsync($"coverage: {q}", own => new FindService(own, words, clock).CoverageAsync(q, null, new Dictionary<string, Core.Contracts.ShopRound>(), default), c => $"{c.Known} sellers");
        async Task ViewAsync<T>(string what, Func<ShopViewService, Task<T>> ask, Func<T, object> of) => await TimeAsync(what, own => ask(new(own, words, clock)), of);
        async Task PricesAsync(string what, string? q = null, string? kind = null, bool offers = false, string? order = null, string? brand = null) => await ViewAsync("shops/prices: " + what,
            v => v.GetPricesAsync(new(kind, null, q, null, brand, null, null, null, null, null, offers, null, null, null, order, 1), default), p => $"{p.Total} lines");
        await PricesAsync("everything");
        await PricesAsync("offers", offers: true);
        await PricesAsync("phones", kind: "phones");
        await PricesAsync("a group: home", kind: "home-garden", order: "price");
        await PricesAsync("phones of a brand", kind: "phones", brand: "Brand 100");
        await PricesAsync("a word", "michelin");
        await ViewAsync("shops/home", v => v.GetHomeAsync(true, default), h => $"{h.Blocks.Count} parts");
        await ViewAsync("shops", v => v.GetShopsAsync(true, default), s => $"{s.Kinds.Count} kinds");
        await ViewAsync("shops/new-year", v => v.GetNewYearAsync(true, default), _ => "");
        foreach (var q in new[] { "samsung", "iphone 15", "mlik", "boots 42", "qwertyuiop", "jaket" })
        {
            await ViewAsync($"shops/search: {q}", v => v.SearchAsync(q, default), s => $"{s.Products.Count} products");
            await ViewAsync($"shops/suggest: {q}", v => v.SuggestAsync(q, ShopSuggestFor.Search, null, null, default), s => s.DidYouMean ?? "");
        }
        // A pasted link that is not stored: once the whole table was read for it.
        const string Unknown = "https://dressup.ge/x";
        await ViewAsync("shops/suggest: an unknown link", v => v.SuggestAsync(Unknown, ShopSuggestFor.Search, null, null, default), s => s.Link?.ToString() ?? "none");
        await ViewAsync("shops/search: an unknown link", v => v.SearchAsync(Unknown, default), s => s.FirstAnswer ?? "none");
        await PricesAsync("an unknown link", Unknown);
        var one = await db.ShopProducts.Where(p => p.Id > 100000).Select(p => p.Id).FirstAsync();
        await ViewAsync("one product", v => v.GetProductAsync(one, default), p => p!.Prices.Count);
        await TimeAsync("resell/ideas", own => new ResellService(own, clock).GetIdeasAsync(new(null, null, null, null, null, 1), default), i => $"{i.Total} ideas");
        // "Spend my budget" (docs/PLAN_0.9.md, section 4.7): the ideas again, and the mixes of this risk and of the next. It reports, it is no gate.
        await TimeAsync("resell/budget", own => new BudgetService(own, clock).GetAsync(new NicheChoices { Risk = NicheRisk.Normal }, [], default), b => $"{b.Lines.Count} lines, {b.More.Sum(m => m.Count)} more");
        // "Same product?" (docs/PLAN_0.10.md, section 9.2) is made in the request when its 5 minutes are over, and after every join.
        await TimeAsync("shops/same", own => new ShopSame(own).PairsAsync(Day, default), p => $"{p.Count} pairs");

        await using (var judging = Db())
        {
            watch.Restart();
            await new ShopPriceService(judging, clock).RecalculateAsync(await judging.ShopProducts.OrderBy(p => p.Id).Where(p => p.Id > 200000).Take(100).Select(p => p.Id).ToListAsync(), default);
            output.WriteLine($"judging and writing 100 products | {watch.ElapsedMilliseconds} ms");
        }

        // All niches (docs/PLAN_MARKET.md, section 8.3): under 60 seconds, and a list answers in the meantime.
        await using (var niches = Db())
        {
            niches.Database.SetCommandTimeout(600);
            watch.Restart();
            var calculation = new NicheFinder(niches, new AlertDispatcher(niches, new FakeTelegram(), clock), clock).CalculateAsync(default);
            await Task.Delay(2000);
            var meanwhile = Stopwatch.StartNew();
            await using (var page = Db())
                await new FindService(page, words, clock).GetAsync(new("michelin", null, null, null, null, null, null, null, null, "price", 1, false, new Dictionary<string, string>()), default);
            output.WriteLine($"finds: a word, during the niches | {meanwhile.ElapsedMilliseconds} ms");
            if (meanwhile.ElapsedMilliseconds > 500)
                slow.Add($"finds during the niches: {meanwhile.ElapsedMilliseconds} ms");
            var found = await calculation;
            output.WriteLine($"niches: all | {found} niches | {watch.Elapsed.TotalSeconds:0.0} s");
            if (watch.Elapsed.TotalSeconds > 60)
                slow.Add($"niches: {watch.Elapsed.TotalSeconds:0} s");
            if (found == 0)
                slow.Add("niches: none, so writing them was not measured");
        }
        Assert.Empty(slow);
    }
}
