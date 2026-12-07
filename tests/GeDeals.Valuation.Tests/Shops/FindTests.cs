using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Any product in any condition, and how complete the answer is (docs/PLAN_MARKET.md, section 6).</summary>
public class FindTests(TestDatabase database) : ShopTest(database)
{
    private static ShopDraft Thing(string id, string title, decimal price, string? kind = null, string? brand = null, ShopCondition condition = ShopCondition.New) =>
        new(id, title, price) { SiteKind = kind, Brand = brand, Condition = condition, Url = $"https://www.gorgia.ge/{id}" };

    private Task SellAsync(string shop, params ShopDraft[] drafts) => ReadAsync(shop, [.. drafts.Select(d => d with { ShopCode = shop })]);

    private Task<FindsDto> FindAsync(string? q = null, string? kind = null, ShopCondition[]? conditions = null, string? brand = null, string? shop = null, decimal? min = null, decimal? max = null,
        string? size = null, ShopAudience? whom = null, string? order = "price", bool old = false, params (string Code, string Value)[] facts) =>
        ReadAsync(db => new FindService(db, new ShopWords(), Time).GetAsync(new(q, kind, conditions, brand, shop, min, max, size, whom, order, 1, old, facts.ToDictionary()), default));

    private Task<FindCoverageDto> CoverageAsync(string? q = null, string? kind = null) =>
        ReadAsync(db => new FindService(db, new ShopWords(), Time).CoverageAsync(q, kind, new Dictionary<string, Core.Contracts.ShopRound>(), default));

    private static string[] Titles(FindsDto found) => [.. found.Lines.Select(l => l.Title)];

    private static readonly string[] Wheels =
    [
        "Michelin X-Ice North 205/55 R16 ზამთრის საბურავი", "Pirelli Cinturato 205/55 R16 ზაფხულის საბურავი", "Michelin X-Ice North 195/65 R15 ზამთრის საბურავი", "Sailun Atrezzo 205/55 R16 საბურავი",
    ];

    private Task ReadWheelsAsync() => SellAsync("gorgia",
        [.. Wheels.Select((title, i) => Thing($"tyre{i}", title, 200 + i)), Thing("rim", "Alloy rim R16 5x112 დისკი", 300), Thing("toy", "სათამაშო მანქანა პულტით", 30)]);

    [Fact]
    public async Task Words_of_a_question_become_filters()
    {
        await ReadWheelsAsync();
        await SellAsync("alta", Thing("phone1", "Apple iPhone 15 256GB Black", 2500), Thing("phone2", "Apple iPhone 15 128GB Blue", 2200), Thing("tv", "Samsung QE55Q7F 55\" 4K TV", 1900));

        var tyre = await FindAsync("winter tyres 205/55 r16");
        Assert.Equal([Wheels[0]], Titles(tyre)); // one is for the summer, one has another size, and one does not say its season
        Assert.Equal(("tires", 1, 1), (tyre.Kind?.Code, tyre.Total, tyre.Sellers));
        Assert.Equal(["f.season", "f.tyre", "f.tyre-inch", "kind"], tyre.Understood.Select(u => u.Filter).Order());
        Assert.Equal("", tyre.Words);
        Assert.Equal(1, tyre.NotSaid["season"]);

        var phone = await FindAsync("iphone 256 black");
        Assert.Equal(["Apple iPhone 15 256GB Black"], Titles(phone));
        Assert.Contains(("f.memory", "256"), phone.Understood.Select(u => (u.Filter, u.Value)));

        Assert.Equal((4 + 1, true), (await FindAsync("wheels") is var wheels ? (wheels.Total, wheels.Understood.Count(u => u.Filter == "kind") == 3) : default));
        var tv = await FindAsync("samsung tv");
        Assert.Equal(("tvs", "Samsung", 1), (tv.Kind?.Code, tv.Understood.Single(u => u.Filter == "brand").Value, tv.Total));
        Assert.Equal((0, "laptops", ""), (await FindAsync("notebook") is var later ? (later.Total, later.Kind?.Code, later.Words) : default)); // none is here yet, and no paper
        Assert.Equal((0, "qwertyuiop"), (await FindAsync("qwertyuiop") is var none ? (none.Total, none.Words) : default));
        Assert.Equal(["Apple iPhone 15 256GB Black"], Titles(await FindAsync("https://www.gorgia.ge/phone1?utm_source=x")));
    }

    private static ShopDraft Of(string kind, string id, string title, decimal price, string? brand = null) => Thing(id, title, price, brand: brand) with { KindCode = kind };

    private Task ReadMakesAsync() => SellAsync("alta",
        Of("phones", "iphone", "Apple iPhone 15 128GB Black", 2500), Of("phones", "ip-phone", "Grandstream GXP1625 IP phone", 150), Of("phones", "galaxy", "Samsung Galaxy S24 128GB", 2000),
        Of("phones", "redmi", "Xiaomi Redmi 13 128GB", 500), Of("phone-cases", "case", "Phone Case for iPhone 15 Clear", 30),
        Of("laptops", "macbook", "Apple MacBook Air 13 M3 16GB 256GB", 3500), Of("laptops", "ideapad", "Lenovo IdeaPad 3 15 laptop", 1500),
        Of("game-consoles", "ps", "Sony PlayStation 5 Slim console", 1800), Of("game-consoles", "switch", "Nintendo Switch OLED console", 1000),
        Of("construction-sets", "lego", "LEGO City 60380 Police Station", 300, "LEGO"), Of("construction-sets", "horse", "კონსტრუქტორი ცხენი ბორბლებით", 40),
        Of("headphones", "airpods", "Apple AirPods Pro 2", 700), Of("tech", "recorder", "TP-Link VIGI 8 Channel Video Recorder", 380),
        Of("tvs", "tv55", "Samsung QE55Q7F 55\" 4K TV", 1900), Of("tvs", "tv65", "TCL 65V6 65\" 4K TV", 2100), Of("brackets", "bracket", "TV bracket JR-814 26\"-55\"", 50));

    [Theory]
    [InlineData("iphone", "Apple iPhone 15 128GB Black")]
    [InlineData("i phone", "Apple iPhone 15 128GB Black")]
    [InlineData("macbook", "Apple MacBook Air 13 M3 16GB 256GB")]
    [InlineData("mac book", "Apple MacBook Air 13 M3 16GB 256GB")]
    [InlineData("samsung galaxy", "Samsung Galaxy S24 128GB")]
    [InlineData("playstation", "Sony PlayStation 5 Slim console")]
    [InlineData("play station", "Sony PlayStation 5 Slim console")]
    [InlineData("lego", "LEGO City 60380 Police Station")]
    [InlineData("air pods", "Apple AirPods Pro 2")]
    [InlineData("xbox", "")] // no Xbox here, and no PlayStation instead
    [InlineData("chanel", "")] // a brand, and no channel
    [InlineData("tv 55", "Samsung QE55Q7F 55\" 4K TV")]
    public async Task A_maker_or_model_word_finds_only_its_goods(string q, string titles)
    {
        await ReadMakesAsync();
        Assert.Equal((q, titles), (q, string.Join(", ", Titles(await FindAsync(q)))));
    }

    [Fact]
    public async Task A_brand_finds_its_goods_and_no_word_that_begins_alike()
    {
        await ReadMakesAsync();
        await SellAsync("alta", Of("perfume", "chanel", "Chanel Coco Mademoiselle EDP 50ml", 400, "Chanel"));
        Assert.Equal(["Chanel Coco Mademoiselle EDP 50ml"], Titles(await FindAsync("chanel")));
    }

    // ---- the product before its accessories (docs/PLAN_0.10.md, section 6) ----

    /// <summary>The kinds come from the titles here, as at a real reading.</summary>
    private Task ReadMacBooksAsync() => SellAsync("gorgia",
        Thing("mb-old", "Apple MacBook Pro 2017 13 inch", 850), Thing("mb-air", "Apple MacBook Air 13 M3 16GB 512GB", 2900),
        Thing("hub", "MacBook 6-in-2 USB-C Hub Adapter | Docking station", 92), Thing("ssd", "NVMe M.2 2280 512GB NVME-512 macbook", 280));

    [Fact]
    public async Task Macbook_finds_the_laptops_and_names_the_rest_in_the_kinds()
    {
        await ReadMacBooksAsync();
        var found = await FindAsync("macbook", order: null);
        Assert.Equal(("laptops", 2), (found.Kind?.Code, found.Total));
        Assert.Equal(["Apple MacBook Pro 2017 13 inch", "Apple MacBook Air 13 M3 16GB 512GB"], Titles(found));
        Assert.Equal([("drives", 1), ("laptop-accessories", 1), ("laptops", 2)], found.Kinds.Select(k => (k.Value, k.Count)).OrderBy(k => k.Value));
        Assert.Equal(["MacBook 6-in-2 USB-C Hub Adapter | Docking station"], Titles(await FindAsync("macbook", kind: "laptop-accessories", order: null)));
    }

    /// <summary>"Best first": a line below a tenth of the middle price of its kind comes after all others, also one whose unit the site does not say.</summary>
    [Fact]
    public async Task Far_too_cheap_for_its_kind_comes_last()
    {
        await SellAsync("gorgia", [.. Enumerable.Range(1, 30).Select(n => Thing($"m{n}", $"Monitor model {n}", 985 + n) with { KindCode = "monitors" })]);
        await SellAsync("alta", Thing("cheap", "Monitor arm cable 50", 50) with { KindCode = "monitors" }, Thing("dear", "Monitor model 1200", 1200) with { KindCode = "monitors" },
            Thing("near", "Monitor model 900", 900) with { KindCode = "monitors" },
            Thing("cap", "Monitor cable end cap 1,2mm", 0.5m) with { KindCode = "monitors", PriceFor = PriceFor.NotSaid }); // perhaps for a metre
        await JudgeAllAsync();
        var titles = Titles(await FindAsync(kind: "monitors", order: "best"));
        Assert.Equal(34, titles.Length);
        Assert.Equal(["Monitor arm cable 50", "Monitor cable end cap 1,2mm"], titles[^2..].Order());
        Assert.True(Array.IndexOf(titles, "Monitor model 900") < Array.IndexOf(titles, "Monitor model 1200"));
        Assert.Equal("Monitor model 900", titles[0]); // the cheapest of the others
        Assert.Equal("Monitor cable end cap 1,2mm", Titles(await FindAsync(kind: "monitors", order: "price"))[0]); // the order by price stays the price
    }

    [Fact]
    public async Task A_named_thing_comes_before_what_is_for_it()
    {
        await ReadMakesAsync();
        Assert.Equal(["Apple iPhone 15 128GB Black", "Phone Case for iPhone 15 Clear"], Titles(await FindAsync("iphone 15", order: null)));
        Assert.Equal(["Apple iPhone 15 128GB Black", "Phone Case for iPhone 15 Clear"], Titles(await FindAsync("iphone 15", order: "price")));
    }

    [Fact]
    public async Task Facts_are_filters_with_numbers()
    {
        await ReadWheelsAsync();
        var all = await FindAsync(kind: "tires");
        Assert.Equal(4, all.Total);
        Assert.Equal([("205/55 R16", 3), ("195/65 R15", 1)], all.Filters.Single(f => f.Code == "tyre").Values.Select(v => (v.Name, v.Count)));
        Assert.Equal(1, all.NotSaid["season"]);

        // Each is counted without itself, so that another value can be chosen.
        var winter = await FindAsync(kind: "tires", facts: ("season", "winter"));
        Assert.Equal(2, winter.Total);
        Assert.Equal([("winter", 2), ("summer", 1)], winter.Filters.Single(f => f.Code == "season").Values.Select(v => (v.Value, v.Count)));
        Assert.Equal(1, winter.NotSaid["season"]);
        Assert.Equal(1, winter.Filters.Single(f => f.Code == "tyre").Values.Single(v => v.Name == "205/55 R16").Count);

        Assert.Equal(3, (await FindAsync(kind: "tires", facts: ("season", "winter|summer"))).Total);
        Assert.Equal([Wheels[3]], Titles(await FindAsync(kind: "tires", facts: ("season", "?"))));
        Assert.Equal(1, (await FindAsync(kind: "tires", facts: ("tyre-inch", "14-15"))).Total);
        Assert.Equal(3, (await FindAsync(kind: "tires", facts: ("tyre-inch", "16-"))).Total);
        Assert.Equal(2, (await FindAsync(kind: "tires", min: 201, max: 202)).Total);
        Assert.Equal(2, (await FindAsync(kind: "tires", brand: "Michelin")).Total);
    }

    [Theory]
    [InlineData("memory", "256", true)]
    [InlineData("memory", "128|256", true)]
    [InlineData("memory", "128-512", true)]
    [InlineData("memory", "?", true)]
    [InlineData("memory", "much", false)]
    [InlineData("memory", "", false)]
    [InlineData("memory", "1-2-3", false)]
    [InlineData("season", "winter", true)]
    [InlineData("weather", "good", false)]
    public async Task Only_facts_that_exist_can_be_asked(string code, string value, bool ok) =>
        Assert.Equal(ok, await ReadAsync(db => Task.FromResult(new FindService(db, new ShopWords(), Time).IsFact(code, value))));

    [Fact]
    public async Task Conditions_stand_side_by_side_and_never_in_one_comparison()
    {
        await SellAsync("alta", Thing("new", "Apple iPhone 15 128GB Black", 2000));
        await SellAsync("breezy", Thing("used", "Apple iPhone 15 128GB Black", 1200, condition: ShopCondition.Used));
        await SellAsync("gorgia", Thing("opened", "Apple iPhone 15 128GB Black", 1600, condition: ShopCondition.Opened), Thing("notSaid", "Apple iPhone 15 128GB Blue", 1100, condition: ShopCondition.NotSaid));
        await SaveAsync(Samples.Phone(900, x => (x.Title, x.CategoryCode, x.LastSeen) = ("iPhone 15 128GB", "phones", Time.GetUtcNow())));
        await ReadAsync(async db => { await new FindWriter(db, Today).WriteListingsAsync(true, default); return 0; });

        var found = await FindAsync("iphone 15 128");
        Assert.Equal([ShopCondition.Used, ShopCondition.Opened, ShopCondition.New], found.Lines.Select(l => l.Condition));
        Assert.All(ShopConditionsOf(found), c => Assert.Equal(1, c.Count));
        Assert.Equal(5, found.Conditions.Count);

        var ads = await FindAsync("iphone 15 128", conditions: [ShopCondition.Ad, ShopCondition.NotSaid]);
        Assert.Equal([(ShopCondition.Ad, 900m, true), (ShopCondition.NotSaid, 1100m, false)], ads.Lines.Select(l => (l.Condition, l.Price.Price, l.ListingId is not null)));
        Assert.Equal("https://example.test/", ads.Lines[0].Price.Url![..21]);

        // Four prices of one model, and nobody is told that the used one is cheaper than "the next shop".
        var products = await ReadAsync(db => db.ShopProducts.AsNoTracking().Include(p => p.Items).ToListAsync());
        Assert.Equal(4, products.Count);
        Assert.All(products.SelectMany(p => p.Items), i => Assert.NotEqual(ShopVerdict.GoodPrice, i.Verdict));
        Assert.All(await ReadAsync(db => db.Finds.AsNoTracking().ToListAsync()), f => Assert.Null(f.GapGel));
        // The page of the new one shows the used one, below.
        var page = await ViewAsync(v => v.GetProductAsync(products.Single(p => p.Condition == ShopCondition.New).Id, default));
        Assert.Equal(1200, Assert.Single(page!.Used).Price);
    }

    /// <summary>The product page says of each price whether it is a "from" price, its condition and its pieces, also in the history.</summary>
    [Fact]
    public async Task A_price_says_what_it_is()
    {
        await SellAsync("gorgia", Thing("drill", "Bosch GSB 18V-55 დრელი", 300, condition: ShopCondition.Opened) with { PriceFrom = true, StockCount = 3 });
        var id = await ReadAsync(db => db.ShopProducts.Select(p => p.Id).SingleAsync());
        var page = (await ViewAsync(v => v.GetProductAsync(id, default)))!;
        var price = Assert.Single(page.Prices);
        Assert.Equal((true, 3, ShopCondition.Opened, null, null), (price.PriceFrom, price.StockCount, price.Condition, price.Asked, price.AskedIn));
        var period = Assert.Single(Assert.Single(page.History).Periods);
        Assert.Equal((true, ShopCondition.Opened), (period.PriceFrom, period.Condition));
    }

    /// <summary>An ad that lost its price is no longer found with its old one.</summary>
    [Fact]
    public async Task An_ad_without_a_price_leaves_the_finds()
    {
        await SaveAsync(Samples.Phone(900, x => (x.Title, x.CategoryCode, x.LastSeen) = ("iPhone 15 128GB", "phones", Time.GetUtcNow())));
        Task WriteAsync() => ReadAsync(async db => { await new FindWriter(db, Today).WriteListingsAsync(false, default); return 0; });
        await WriteAsync();
        Assert.Single((await FindAsync("iphone 15 128", conditions: [ShopCondition.Ad])).Lines);

        await ReadAsync(db => db.Listings.ExecuteUpdateAsync(s => s.SetProperty(l => l.PriceGel, (decimal?)null)));
        await WriteAsync();
        Assert.Empty((await FindAsync("iphone 15 128", conditions: [ShopCondition.Ad])).Lines);
    }

    [Fact]
    public async Task What_nobody_saw_for_60_days_leaves_the_finds()
    {
        await SellAsync("gorgia", Thing("old", Wheels[0], 150));
        await SaveAsync(Samples.Phone(901, x => (x.Title, x.CategoryCode, x.LastSeen) = ("iPhone 15 128GB", "phones", Time.GetUtcNow())));
        Task WriteAdsAsync() => ReadAsync(async db => { await new FindWriter(db, Today).WriteListingsAsync(true, default); return 0; });
        await WriteAdsAsync();
        async Task<int> CountAsync() => (await FindAsync(old: true)).Total + (await FindAsync(conditions: [ShopCondition.Ad])).Total;

        GoTo(Dec4.AddDays(FindWriter.KeptDays));
        await ReadAsync(async db => { await new ShopPriceService(db, Time).RecalculateDueAsync(default); return 0; });
        Assert.Equal(2, await CountAsync());

        GoTo(Dec4.AddDays(FindWriter.KeptDays + 1));
        await ReadAsync(async db => { await new ShopPriceService(db, Time).RecalculateDueAsync(default); return 0; });
        Assert.Equal(0, await CountAsync());
        // Writing everything again does not bring them back.
        await JudgeAllAsync();
        await WriteAdsAsync();
        Assert.Equal(0, await CountAsync());
        Assert.Equal(1, await ReadAsync(db => db.ShopProducts.CountAsync()));
    }

    private static IEnumerable<(ShopCondition Condition, int Count)> ShopConditionsOf(FindsDto found) => found.Conditions.Select(c => (c.Key, c.Value));

    [Fact]
    public async Task A_size_is_there_or_not_or_nobody_says_it()
    {
        ShopDraft Shoes(string id, decimal price, params (string Name, bool? There)[] sizes) => Thing(id, "Nike Pegasus " + id, price, "shoes", "Nike") with { Sizes = [.. sizes.Select(s => new ShopItemSize(s.Name, s.There))], KindCode = "shoes" };
        await SellAsync("topsport", Shoes("there", 300, ("38", true), ("39", true)), Shoes("gone", 250, ("38", false), ("39", true)), Shoes("unknown", 200, ("38", null)), Shoes("third", 400, ("36 ⅔", true)));
        var found = await FindAsync("nike shoes", size: "38");
        Assert.Equal([("Nike Pegasus unknown", false), ("Nike Pegasus there", true)], found.Lines.Select(l => (l.Title, l.SizeSure == true)));
        Assert.Equal(["Nike Pegasus third"], Titles(await FindAsync(kind: "shoes", size: "36 2/3")));
        Assert.Equal(2, found.Sizes.Single(s => s.Value == "38").Count);

        // A message needs a sure yes.
        await SaveAsync(new ShopTarget { KindCode = "shoes", SizeName = "38", Amount = 260, Active = true, CreatedAt = Time.GetUtcNow() });
        await EvaluateTargetsAsync();
        Assert.Empty(await ReadAsync(db => db.Alerts.ToListAsync()));
        await SellAsync("topsport", Shoes("gone", 250, ("38", true)));
        Assert.Single(await ReadAsync(db => db.Alerts.ToListAsync()));
    }

    [Fact]
    public async Task For_whom_and_a_letter_size_are_filters()
    {
        ShopDraft Jacket(string id, ShopAudience whom, params string[] sizes) =>
            Thing(id, $"Puma Jacket {id}", 200, "jackets") with { KindCode = "jackets", ForWhom = whom, Sizes = [.. sizes.Select(s => new ShopItemSize(s, true))] };
        await SellAsync("dressup", Jacket("w-m", ShopAudience.Women, "M"), Jacket("w-s", ShopAudience.Women, "S"), Jacket("m-m", ShopAudience.Men, "M"));
        var found = await FindAsync("jacket women m");
        Assert.Equal(["Puma Jacket w-m"], Titles(found));
        Assert.Equal([("for", "women"), ("kind", "jackets"), ("size", "M")], found.Understood.Select(u => (u.Filter, u.Value)).Order());
        Assert.Equal(["Puma Jacket m-m"], Titles(await FindAsync("ქალის jacket", whom: ShopAudience.Men))); // what was chosen wins
    }

    [Fact]
    public async Task A_short_word_is_a_size_only_when_it_can_be_one()
    {
        ShopDraft Worn(string id, string kind, ShopAudience whom, string size) =>
            Thing(id, $"Puma {kind} {id}", 200, kind) with { KindCode = kind, ForWhom = whom, Sizes = [new ShopItemSize(size, true)] };
        await SellAsync("dressup", Worn("kid", "boots", ShopAudience.Children, "30"), Worn("man", "boots", ShopAudience.Men, "42"), Worn("coat", "jackets", ShopAudience.Men, "L"));
        foreach (var (q, title, whom) in new[] { ("kids boots", "Puma boots kid", "children"), ("boots for children", "Puma boots kid", "children"), ("mens jacket", "Puma jackets coat", "men") })
        {
            var found = await FindAsync(q);
            Assert.Equal((q, title), (q, string.Join(", ", Titles(found))));
            Assert.Equal((q, $"for={whom}"), (q, string.Join(", ", found.Understood.Where(u => u.Filter != "kind").Select(u => $"{u.Filter}={u.Value}"))));
        }
        Assert.Equal(["Puma boots man"], Titles(await FindAsync("boots 42")));
    }

    [Fact]
    public async Task A_wrong_letter_finds_what_was_meant()
    {
        // "jaket" in Georgian letters is a cardigan, ჟაკეტი, but the list under the search field says jackets.
        await SellAsync("dressup", Thing("jacket", "Puma Winter Jacket", 189, "jackets"), Thing("cardigan", "ქალის ჟაკეტი", 80, "sweaters"), Thing("milk", "რძე სანტე 3.2% 1ლ", 4));
        Assert.Equal(("jackets", "Puma Winter Jacket"), (await FindAsync("jaket") is var jaket ? (jaket.Kind?.Code, string.Join(", ", Titles(jaket))) : default));
        Assert.Equal("milk", (await FindAsync("mlik")).Kind?.Code);
        Assert.Equal((0, "qwertyuiop"), (await FindAsync("qwertyuiop") is var none ? (none.Total, none.Words) : default));
    }

    [Fact]
    public async Task Old_goods_are_counted_and_not_mixed_in()
    {
                await SellAsync("gorgia", Thing("old", Wheels[0], 150));
        GoTo(Dec4.AddDays(20));
        await SellAsync("domino", Thing("now", Wheels[2], 180));
        Assert.Equal((1, 1, 180m), (await FindAsync(kind: "tires") is var found ? (found.Total, found.OldCount, found.Lines[0].Price.Price) : default));
        Assert.Equal((1, 0, ShopSection.Old), (await FindAsync(kind: "tires", old: true) is var old ? (old.Total, old.OldCount, old.Lines[0].Section) : default));
    }

    [Fact]
    public async Task A_jacket_in_three_colours_is_one_line()
    {
        ShopDraft Jacket(string colour, decimal price) => new($"J100-{colour}", $"Nike Windrunner J100-{colour}", price) { KindCode = "jackets", Brand = "Nike", MakerCode = $"J1000-{colour}" };
        await SellAsync("topsport", Jacket("001", 200), Jacket("002", 180), Jacket("003", 220));
        var found = await FindAsync(kind: "jackets");
        Assert.Equal((1, 180m, 3), (found.Total, Assert.Single(found.Lines).Price.Price, found.Lines[0].Colours));
    }

    // ---- how complete it is ----

    [Fact]
    public async Task The_numbers_of_coverage_add_up()
    {
        await ReadWheelsAsync();
        foreach (var (q, kind) in new (string?, string?)[] { ("winter tyres", null), ("wheels", null), (null, "tires"), ("qwertyuiop", null), (null, null), ("iphone 15", null) })
        {
            var of = await CoverageAsync(q, kind);
            Assert.Equal((of.In.Count + of.Later.Count + of.Outside.Count, of.In.Count + of.Later.Count, of.In.Count), (of.Known, of.CanBeRead, of.Read));
            Assert.True(of.Known > 0);
            var homes = of.In.Concat(of.Later).Concat(of.Outside).Select(s => s.Home).OfType<string>().ToList();
            Assert.Equal(homes.Count, homes.Distinct().Count()); // nobody stands in two lists
            Assert.All(of.Later.Concat(of.Outside), s => Assert.NotNull(s.Reason));
            Assert.All(of.Outside, s => Assert.Contains(s.Reason, (string[])["forbidden", "refused", "consent", "personal", "rulesNotRead", "programs", "others", "noList"]));
        }
        var tyres = await CoverageAsync("winter tyres");
        Assert.Equal(("tires", "gorgia", 4, Dec4), (tyres.Kinds.Single().Code, tyres.In.Single().Source, tyres.In[0].Goods, tyres.In[0].SeenOn));
        Assert.Contains("https://mymarket.ge/", tyres.Outside.Select(s => s.Home));
        Assert.Equal("საბურავი", tyres.Georgian);
        Assert.Equal(["tires", "rims", "complete-wheels"], (await CoverageAsync("wheels")).Kinds.Select(k => k.Code));
        Assert.Empty((await CoverageAsync("qwertyuiop")).In);
        Assert.Empty((await CoverageAsync("qwertyuiop")).Kinds);
    }

    [Fact]
    public async Task Links_of_coverage_hold_the_words()
    {
        var of = await CoverageAsync("შავი & R16", "tires");
        var linked = of.Later.Concat(of.Outside).Where(s => s.Link is not null).ToList();
        Assert.NotEmpty(linked);
        Assert.All(linked, s => Assert.Contains(Uri.EscapeDataString("შავი & R16"), s.Link));
        Assert.All(linked, s => Assert.Contains(Uri.EscapeDataString("საბურავი"), s.GeorgianLink));
        Assert.All(linked, s => Assert.DoesNotContain("{q}", s.Link + s.GeorgianLink));
    }

    // ---- where goods belong ----

    /// <returns>How many products got another kind.</returns>
    private async Task<int> SortAllAsync()
    {
        await using var db = NewContext();
        var moved = await new ShopSorter(db).SortAllAsync(default);
        await new ShopPriceService(db, Time).RecalculateAsync(null, default);
        return moved;
    }

    [Fact]
    public async Task Goods_of_an_older_version_get_kind_facts_and_keys()
    {
        await SellAsync("gorgia", Thing("tyre", Wheels[0], 200), Thing("milk", "რძე სანტე 3.2% 1ლ", 4), Thing("chosen", Wheels[1], 210), Thing("drill", "Bosch GSR 120-LI დრელი", 300));
        await using (var db = NewContext())
        {
            // As version 0.5 left them: the whole group, no facts, no keys.
            await db.Database.ExecuteSqlRawAsync("update shop_products set facts = '{{}}', fact_key = null, kind_code = case when kind_code = 'tires' then 'car' else kind_code end; update shop_items set kind_code = 'car', site_kind = null where kind_code = 'tires'");
            await db.Database.ExecuteSqlRawAsync("update shop_products set kind_code = 'toys', kind_chosen = true where id = (select product_id from shop_items where external_id = 'chosen')");
            Assert.True(await new ShopSorter(db).IsDueAsync(default));
        }
        Assert.Equal(1, await SortAllAsync()); // the tyre; the chosen one stays
        await using (var db = NewContext())
            Assert.False(await new ShopSorter(db).IsDueAsync(default));
        var tyre = (await ReadAsync(db => db.ShopItems.AsNoTracking().Include(i => i.Product).SingleAsync(i => i.ExternalId == "tyre"))).Product!;
        Assert.Equal(("tires", true, "winter"), (tyre.KindCode, tyre.FactKey is not null, tyre.Facts["season"].ToString()));
        Assert.Equal(["milk", "toys", "drills"], (await ReadAsync(db => db.ShopItems.AsNoTracking().Include(i => i.Product).Where(i => i.ExternalId != "tyre").OrderBy(i => i.Id).ToListAsync())).Select(i => i.Product!.KindCode));
        Assert.Equal(1, (await FindAsync("winter tyres 205/55 r16")).Total);
    }

    [Fact]
    public async Task A_stored_kind_that_the_title_rules_out_is_left()
    {
        // As 0.7 stored it from pricechek.ge: a hair dryer among washing machines, without the category of the site.
        await SellAsync("alta", Thing("dryer", "Remington AC8002 E51 Keratin Protect Dryer", 139, "washing-machines"), Thing("washer", "Samsung WW90 washing machine 9 kg", 1200, "washing-machines"));
        await using (var db = NewContext())
        {
            await db.Database.ExecuteSqlRawAsync("update shop_products set kind_code = 'washing-machines'; update shop_items set kind_code = 'washing-machines', site_kind = null, read_on = 'pricechek', list_key = 'c/discounts'");
        }
        await SortAllAsync();
        var kinds = await ReadAsync(db => db.ShopItems.AsNoTracking().Include(i => i.Product).OrderBy(i => i.Id).Select(i => new { i.ExternalId, i.KindCode, Product = i.Product!.KindCode }).ToListAsync());
        Assert.Equal([("dryer", false, false), ("washer", true, true)], kinds.Select(k => (k.ExternalId, k.KindCode == "washing-machines", k.Product == "washing-machines")));
    }

    [Fact]
    public async Task The_first_of_two_numbers_of_one_shop_has_the_key()
    {
        await SellAsync("gorgia", Thing("a", Wheels[0], 200));
        await SellAsync("gorgia", Thing("b", Wheels[0], 220));
        await SellAsync("domino", Thing("c", Wheels[0], 190));
        await SortAllAsync();
        Assert.Equal([(2, true), (1, false)], (await ReadAsync(db => db.ShopProducts.Include(p => p.Items).OrderBy(p => p.Id).ToListAsync())).Select(p => (p.Items.Count, p.FactKey is not null)));
    }

    [Fact]
    public async Task The_customer_says_what_a_thing_is()
    {
        await SellAsync("gorgia", Thing("tyre", Wheels[0], 200));
        var id = (await ItemAsync("tyre")).ProductId;
        async Task<string> ChooseAsync(string? kind)
        {
            await using var db = NewContext();
            Assert.True(await new ShopSorter(db).ChooseAsync(id, kind, default));
            return (await ItemAsync("tyre")).KindCode;
        }
        Assert.Equal("toys", await ChooseAsync("toys"));
        await SellAsync("gorgia", Thing("tyre", Wheels[0], 190)); // the next reading keeps it
        Assert.Equal(("toys", 190m), (await ItemAsync("tyre") is var item ? (item.KindCode, item.Price) : default));
        Assert.Equal("tires", await ChooseAsync(null));
    }

    [Fact]
    public async Task Twice_as_dear_is_a_question()
    {
        await SellAsync("gorgia", Thing("cheap", Wheels[0], 100));
        await SellAsync("domino", Thing("dear", Wheels[0], 250));
        var (cheap, dear) = ((await ItemAsync("cheap")).ProductId, (await ItemAsync("dear")).ProductId);
        Assert.NotEqual(cheap, dear);
        Task<ShopProductDto?> PageAsync(long id) => ViewAsync(v => v.GetProductAsync(id, default));
        Assert.Equal(dear, Assert.Single((await PageAsync(cheap))!.PerhapsSame).ProductId);
        async Task<long?> AnswerAsync(long a, long b, bool same)
        {
            await using var db = NewContext();
            var stays = await new ShopSorter(db).AnswerAsync(a, b, same, default);
            await new ShopPriceService(db, Time).RecalculateAsync([a, b], default);
            return stays;
        }
        Assert.Null(await AnswerAsync(cheap, 99999, true));
        Assert.Equal(cheap, await AnswerAsync(cheap, dear, false));
        Assert.Empty((await PageAsync(cheap))!.PerhapsSame);
        Assert.Empty((await PageAsync(dear))!.PerhapsSame);
        await SellAsync("domino", Thing("dear", Wheels[0], 120)); // no is no, whatever it costs
        Assert.Equal(dear, (await ItemAsync("dear")).ProductId);

        Assert.Equal(cheap, await AnswerAsync(dear, cheap, true));
        await SellAsync("domino", Thing("dear", Wheels[0], 260)); // and yes is yes
        Assert.Equal((cheap, cheap), ((await ItemAsync("cheap")).ProductId, (await ItemAsync("dear")).ProductId));
        Assert.Equal(2, (await PageAsync(cheap))!.ShopCount);
        Assert.Equal(1, await ReadAsync(db => db.Finds.CountAsync()));
    }
}
