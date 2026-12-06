using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using static GeDeals.Valuation.Tests.Samples;

namespace GeDeals.Valuation.Tests;

public class GroupingTests
{
    private static GroupKey? For(Listing x) => Grouping.For(x, Known);
    private static string? DuplicateKey(Listing x) => Grouping.DuplicateKeys([x])[x];
    private static bool Same(Listing a, Listing b) => Grouping.ItemKeys([a, b]) is var keys && keys[a] == keys[b];

    [Fact]
    public void Car_key_ignores_case_and_spaces_but_not_year_engine_or_customs()
    {
        var key = For(Car(1))!;
        Assert.Equal("toyota|prius|hybrid|1.8|automatic|true|left|2016", key.Key);
        Assert.Equal(2016, key.Ordinal);
        Assert.Equal("Toyota Prius 2016, 1.8 l, hybrid, automatic, customs cleared", key.Name);
        Assert.Equal(key.Key, For(Car(1, change: x => x.Attributes = x.Attributes with { Make = " TOYOTA ", Engine = 1.84m }))!.Key);
        Assert.NotEqual(key.Key, For(Car(1, change: x => x.Attributes = x.Attributes with { CustomsCleared = false }))!.Key);
        Assert.NotEqual(key.Key, For(Car(1, change: x => x.Attributes = x.Attributes with { Engine = null }))!.Key);
        Assert.Equal(key.Family, For(Car(1, 2017))!.Family);
    }

    [Theory]
    [InlineData("lpg", "variator", "Toyota Prius 2016, 1.8 l, LPG, CVT, customs cleared")]
    [InlineData("plugin_hybrid", "manual", "Toyota Prius 2016, 1.8 l, plug-in hybrid, manual, customs cleared")]
    [InlineData("steam", null, "Toyota Prius 2016, 1.8 l, steam, customs cleared")]
    public void A_car_is_named_with_the_words_of_the_details(string fuel, string? gearbox, string name)
    {
        var key = For(Car(1, change: x => x.Attributes = x.Attributes with { Fuel = fuel, Gearbox = gearbox }))!;
        Assert.Equal(name, key.Name);
        Assert.Contains($"|{fuel}|", key.Key); // what belongs together does not change
    }

    [Theory]
    [InlineData(39.9, 0)]
    [InlineData(40, 1)]
    [InlineData(59.9, 1)]
    [InlineData(60, 2)]
    [InlineData(80, 3)]
    [InlineData(100, 4)]
    [InlineData(130, 5)]
    [InlineData(169, 5)]
    [InlineData(170, 6)]
    [InlineData(900, 6)]
    public void Flat_size_band_includes_its_lower_limit(double area, int band) =>
        Assert.Equal(band, For(Flat(1, (decimal)area))!.Ordinal);

    [Theory]
    [InlineData(299, 0)]
    [InlineData(300, 1)]
    [InlineData(999, 2)]
    [InlineData(2000, 4)]
    public void Land_has_its_own_bands_and_needs_no_rooms(double area, int band) =>
        Assert.Equal(band, For(Flat(1, (decimal)area, x => x.Attributes = new() { PropertyType = "land", District = "ვაკე" }))!.Ordinal);

    [Fact]
    public void Flats_of_both_sites_are_in_one_group()
    {
        var key = For(Flat(1, 65))!;
        Assert.Equal(("flat|თბილისი|ვაკე|2|normal|2", "თბილისი, ვაკე, 2-room flat, 60-79 m²"), (key.Key, key.Name));
        Assert.Equal(key.Key, For(SsGeFlat(1, 65))!.Key);
    }

    [Fact]
    public void An_impossible_area_is_a_typing_error()
    {
        Assert.NotNull(For(Flat(1, 10_000_000)));
        Assert.Null(For(Flat(1, 10_000_001)));
        Assert.NotNull(For(Flat(1, 1)));
        Assert.Null(For(Flat(1, 0.5m)));
    }

    [Fact]
    public void The_same_part_at_the_same_price_and_place_counts_once()
    {
        // myparts.ge does not say who sells, so a shop that posts one part ten times cannot be recognized in another way.
        Assert.True(Same(Part(150), Part(150)));
        Assert.False(Same(Part(150), Part(160)));
        Assert.False(Same(Part(150), Part(150, x => x.City = "ბათუმი")));
        Assert.False(Same(Part(150), Part(150, x => x.Attributes = x.Attributes with { Condition = "new" })));
    }

    [Fact]
    public void Listings_that_cannot_be_compared_have_no_group()
    {
        Assert.Null(For(Car(1, change: x => x.DealType = DealType.Rent)));
        Assert.Null(For(Car(1, change: x => x.DealType = DealType.Unknown)));
        Assert.Null(For(Car(1, change: x => x.Attributes = x.Attributes with { Fuel = null })));
        Assert.Null(For(Flat(1, change: x => x.Attributes = x.Attributes with { Rooms = null })));
        Assert.Null(For(Flat(1, change: x => x.AreaM2 = null)));
        Assert.Null(For(Phone(1, x => x.Attributes = x.Attributes with { Condition = null })));
    }

    [Fact]
    public void New_and_used_phones_and_parts_are_different_kinds()
    {
        foreach (var of in new Func<string, Listing>[]
                 {
                     c => Phone(1, x => x.Attributes = x.Attributes with { Condition = c }), c => Part(1, x => x.Attributes = x.Attributes with { Condition = c }),
                 })
        {
            var (fresh, used) = (For(of("new"))!, For(of("used"))!);
            Assert.NotEqual(fresh.Key, used.Key);
            Assert.NotEqual(fresh.Family, used.Family); // never neighbours
        }
    }

    [Fact]
    public void Parts_and_phones_are_grouped_without_neighbours()
    {
        var phone = For(Phone(1))!;
        Assert.Equal(("Apple iPhone 13, 128 GB, used", null), (phone.Name, phone.Ordinal));
        var part = For(Phone(1, x =>
        {
            x.Category = Categories.Parts;
            x.Attributes = new() { PartType = "ფარი", Make = "Toyota", Model = "Prius", Condition = "used" };
        }))!;
        Assert.Equal("ფარი, Toyota Prius, used", part.Name);
    }

    [Theory]
    [InlineData("jtdkn3du5a0123456", "vin:JTDKN3DU5A0123456")]
    [InlineData("JTDKN3DU5A*******", null)]
    [InlineData("00000000000000000", null)]
    [InlineData("JTDKN3DU5A", null)]
    [InlineData(null, null)]
    public void Only_a_real_vin_identifies_a_car(string? vin, string? expected) =>
        Assert.Equal(expected, DuplicateKey(Car(1, change: x => x.Vin = vin)));

    private static Listing Home(string source, decimal usd, Action<Listing>? change = null) => Flat(usd * Rate, 61, x =>
    {
        x.SourceCode = source;
        x.Attributes = x.Attributes with { TotalFloors = 9 };
        change?.Invoke(x);
    });

    [Fact]
    public void Same_flat_on_two_sites_is_one_item()
    {
        Assert.True(Same(Home("myhome", 100_000), Home("ssge", 110_000))); // two agents ask up to 10% more or less for the same flat
        Assert.False(Same(Home("myhome", 100_000), Home("ssge", 110_100)));
        foreach (var other in new Func<ListingAttributes, ListingAttributes>[]
                 { a => a with { Floor = 6 }, a => a with { TotalFloors = 10 }, a => a with { Rooms = 3 }, a => a with { District = "საბურთალო" } })
            Assert.False(Same(Home("myhome", 100_000), Home("ssge", 100_000, x => x.Attributes = other(x.Attributes))));
        // Only when all of it is known.
        Action<Listing> noTotal = x => x.Attributes = x.Attributes with { TotalFloors = null };
        Assert.False(Same(Home("myhome", 100_000, noTotal), Home("ssge", 100_000, noTotal)));
    }

    [Fact]
    public void Flats_of_one_size_and_floor_with_other_prices_are_different_items()
    {
        Listing[] flats = [Home("ssge", 100_000), Home("ssge", 108_000), Home("ssge", 111_000), Home("ssge", 121_000), Home("ssge", 123_000)];
        var keys = Grouping.DuplicateKeys(flats);
        // 100 and 108 are one, 111 begins the next one up to 122.1, then 123.
        Assert.Equal([0, 0, 1, 1, 2], flats.Select(x => keys.Values.Distinct().ToList().IndexOf(keys[x])));
        Assert.Equal(keys[flats[0]], Grouping.DuplicateKeys([flats[0]])[flats[0]]);
    }

    [Fact]
    public void Repeated_shop_posts_are_one_item_but_private_sellers_are_not()
    {
        static Listing Post(SellerType seller, decimal price = 1500) => Phone(price, x => { x.Title = "iPhone 13 128GB"; x.SellerType = seller; });
        Assert.True(Same(Post(SellerType.Dealer), Post(SellerType.Dealer)));
        Assert.False(Same(Post(SellerType.Dealer), Post(SellerType.Dealer, 1600)));
        Assert.False(Same(Post(SellerType.Private), Post(SellerType.Private)));
    }

    // ---- flats: floor ----

    [Theory]
    [InlineData(5, 9, "normal")]
    [InlineData(2, 4, "normal")]
    [InlineData(2, null, "normal")]
    [InlineData(1, 9, "first")]
    [InlineData(0, 9, "first")]
    [InlineData(-1, null, "first")]
    [InlineData(1, 3, "low")] // a house with a few flats: its first floor is not the reason for the price
    [InlineData(3, 3, "low")]
    public void Flats_on_the_first_floor_and_in_low_buildings_have_their_own_groups(int floor, int? total, string expected)
    {
        var key = For(Flat(1, 65, x => x.Attributes = x.Attributes with { Floor = floor, TotalFloors = total }))!;
        Assert.Equal($"flat|თბილისი|ვაკე|2|{expected}", key.Family);
        Assert.Equal("თბილისი, ვაკე, 2-room flat, 60-79 m²" + expected switch { "first" => ", first floor", "low" => ", low building", _ => "" }, key.Name);
    }

    [Fact]
    public void A_flat_without_a_floor_is_the_project_ad_of_a_developer()
    {
        Assert.Null(For(Flat(1, 65, x => x.Attributes = x.Attributes with { Floor = null })));
        Assert.NotNull(For(Property("house", 1, 65)));
        Assert.NotNull(For(Property("land", 1, 600)));
    }

    // ---- what the place in the tree says ----

    [Fact]
    public void A_listing_whose_kind_is_not_known_has_no_group()
    {
        Assert.Null(For(Phone(1, x => x.CategoryCode = "phones-tablets"))); // phones, or accessories
        Assert.NotNull(For(Phone(1, x => x.CategoryCode = "tablets")));
        Assert.NotEqual(For(Phone(1))!.Key, For(Phone(1, x => x.CategoryCode = "tablets"))!.Key);
    }

    [Theory]
    [InlineData("iPhone 13 არ მუშაობს")]
    [InlineData("iPhone 13 ნაწილებად")]
    [InlineData("iPhone 13-ის ყუთი")]
    [InlineData("ვიყიდი iPhone 13")]
    [InlineData("iPhone 13 на запчасти")]
    [InlineData("iPhone 13 for parts")]
    [InlineData("iPhone 13 (box only)")]
    [InlineData("Broken iPhone 13!")]
    [InlineData("გაფუჭებული iPhone 13")]
    [InlineData("iPhone 13 გაფუჭებულია")]
    [InlineData("iPhone 13 ეკრანი დაზიანებულია")]
    [InlineData("iPhone 13 გატეხილი ეკრანით")]
    [InlineData("iPhone 13 icloud დაბლოკილი")]
    [InlineData("iPhone 13 დალოქილია")]
    [InlineData("iPhone 13 ბლოკირებული")]
    [InlineData("iPhone 13 არ ირთვება")]
    [InlineData("iPhone 13 აღარ მუშაობს")]
    [InlineData("iPhone 13 iCloud locked")]
    [InlineData("iPhone 13 icloud lock")]
    [InlineData("iPhone 13 not working")]
    [InlineData("iPhone 13 doesn't work")]
    [InlineData("iPhone 13 не работает")]
    [InlineData("iPhone 13 разбитый экран")]
    [InlineData("iPhone 13 заблокирован")]
    [InlineData("iPhone 13 ასლი")]
    [InlineData("iPhone 13 ასლია")]
    [InlineData("iPhone 13 რეპლიკა")]
    [InlineData("iPhone 13 replica")]
    [InlineData("iPhone 13 1:1 copy")]
    [InlineData("iPhone 13 копия")]
    [InlineData("iPhone 13 კოპია")]
    [InlineData("iPhone 13 ლუქს კოპია")]
    [InlineData("iPhone 13 ეკრანი გაბზარულია")]
    [InlineData("iPhone 13 ბზარი ეკრანზე")]
    [InlineData("iPhone 13 დეფექტით")]
    [InlineData("iPhone 13 ხარვეზით")]
    [InlineData("iPhone 13 ნაწილებისთვის")]
    [InlineData("iPhone 13 დასაშლელად")]
    [InlineData("iPhone 13 დაშლილი")]
    [InlineData("iPhone 13 ჩამწვარი")]
    [InlineData("iPhone 13 ბლოკით")]
    [InlineData("iPhone 13 მაკეტი")]
    [InlineData("iPhone 13 ჩამსხვრეული")]
    [InlineData("iPhone 13 გაუმართავი")]
    [InlineData("iPhone 13 შესაკეთებელი")]
    [InlineData("iPhone 13 არაორიგინალი")]
    [InlineData("iPhone 13 აიქლაუდით")]
    [InlineData("ვყიდულობ iPhone 13")]
    [InlineData("ვეძებ iPhone 13")]
    [InlineData("Prius 2016 დარტყმული")]
    [InlineData("Prius 2016 ავარიული")]
    [InlineData("Prius 2016 ნაავარიები")]
    [InlineData("Prius 2016 დატბორილი")]
    [InlineData("iPhone 13 SIM lock")]
    [InlineData("iPhone 13 SIM-lock")]
    [InlineData("iPhone 13 with defect")]
    [InlineData("iPhone 13 cracks on the screen")]
    [InlineData("iPhone 13 faulty")]
    [InlineData("iPhone 13 water damage")]
    [InlineData("iPhone 13 dummy")]
    [InlineData("iPhone 13 fake")]
    [InlineData("iPhone 13 needs repair")]
    [InlineData("Want to buy iPhone 13")]
    [InlineData("Prius crashed")]
    [InlineData("Prius salvage title")]
    [InlineData("iPhone 13 дефект")]
    [InlineData("iPhone 13 битый экран")]
    [InlineData("Prius битая")]
    [InlineData("iPhone 13 треснут экран")]
    [InlineData("iPhone 13 треснул")]
    [InlineData("iPhone 13 трещина")]
    [InlineData("iPhone 13 нерабочий")]
    [InlineData("iPhone 13 на разбор")]
    [InlineData("iPhone 13 под восстановление")]
    [InlineData("iPhone 13 муляж")]
    [InlineData("iPhone 13 подделка")]
    [InlineData("Куплю iPhone 13")]
    [InlineData("Prius после ДТП")]
    [InlineData("Prius аварийный")]
    [InlineData("Prius утопленник")]
    [InlineData("iPhone 13 Face ID არ აქვს")]
    [InlineData("iPhone 13 ფეისი არ აქვს")]
    [InlineData("iPhone 13 ფეისი არააქვს")]
    [InlineData("iPhone 13 ფეის აიდი არ აქვს")]
    [InlineData("iPhone 13 no face id")]
    [InlineData("iPhone 13 без Face ID")]
    [InlineData("iPhone 13 ეკრანი შესაცვლელია")]
    [InlineData("iPhone 13 ეკრანი გატყდა")]
    [InlineData("iPhone 13 ეკრანი გამტყდარია")]
    [InlineData("iPhone 13 მინა გახეთქილი")]
    [InlineData("iPhone 13 აპარატი ითიშება")]
    [InlineData("iPhone 13 не ловит сеть")]
    [InlineData("iPhone 13 нужна замена экрана")]
    [InlineData("iPhone 13 სათადარიგო ნაწილები")]
    [InlineData("iPhone 13 ნაწილები")]
    [InlineData("iPhone 13 запчасти")]
    [InlineData("iPhone 13 ქეისი")]
    [InlineData("iPhone 13 чехол")]
    [InlineData("iPhone 13 silicone case")]
    public void Broken_things_boxes_and_wanted_ads_have_no_group(string title) => Assert.Null(For(Phone(1, x => x.Title = title)));

    [Theory]
    [InlineData("iPhone 13 ყუთით")] // with its box
    [InlineData("ვყიდი iPhone 13")] // I sell
    [InlineData("iPhone 13 unbroken seal")]
    [InlineData("iPhone 13 unlocked")]
    [InlineData("iPhone 13 დაუზიანებელი")] // undamaged
    [InlineData("Prius დაურტყმელი")] // never crashed
    [InlineData("iPhone 13 უდეფექტო")]
    [InlineData("iPhone 13 восстановленный")] // refurbished
    [InlineData("iPhone 13 ორიგინალი")]
    [InlineData("დივანი იშლება")] // a sofa that folds out
    [InlineData("iPhone 13 ქეისით")] // with a case
    [InlineData("iPhone 13 ფეისი არის")] // it has Face ID
    public void Words_that_only_look_like_it_are_fine(string title) => Assert.NotNull(For(Phone(1, x => x.Title = title)));

    [Theory]
    [InlineData("Toyota Prius 2016 нужен ремонт")]
    [InlineData("Toyota Prius 2016 სალვიჯი")]
    [InlineData("Toyota Prius 2016 ნაწილები")]
    public void Cars_to_repair_and_their_parts_have_no_group(string title) => Assert.Null(For(Car(1, change: x => x.Title = title)));

    [Fact]
    public void A_part_a_case_and_a_kettle_that_turns_itself_off_are_what_they_are()
    {
        Assert.NotNull(For(Part(1, x => x.Title = "Toyota Prius სათადარიგო ნაწილები")));
        Assert.NotNull(For(Phone(1, x => (x.CategoryCode, x.Title) = ("computer-parts", "Corsair 4000D case"))));
        Assert.NotNull(For(Goods("washing-machines", "ავტომატურად ითიშება", 1, new() { Brand = "Bosch", Model = "WAT28", Condition = "used" })));
    }

    // ---- a detail that decides the price is not said ----

    [Fact]
    public void Where_a_detail_that_decides_the_price_is_not_said_nothing_is_proven()
    {
        static Listing CarWith(Func<ListingAttributes, ListingAttributes> change) => Car(1, change: x => x.Attributes = change(x.Attributes));
        static Listing PhoneAt(string node, int? storage) => Phone(1, x => (x.CategoryCode, x.Attributes) = (node, x.Attributes with { StorageGb = storage }));
        static Listing Good(string node, string? condition, int? quantity = null, string? size = null) =>
            Goods(node, "x", 1, new() { Brand = "Bosch", Model = "X1", Condition = condition, Quantity = quantity, Size = size });
        (bool NotSaid, Listing Listing)[] cases =
        [
            (false, Car(1)), (true, CarWith(a => a with { CustomsCleared = null })), (true, CarWith(a => a with { Engine = null })), (true, CarWith(a => a with { Gearbox = null })),
            (false, CarWith(a => a with { Engine = null, Fuel = "electric" })), // has none
            (false, Phone(1)), (true, PhoneAt("phones", null)), (true, PhoneAt("tablets", null)), (true, PhoneAt("laptops", null)), (false, PhoneAt("tvs", null)),
            (false, Part(1)), (true, Part(1, x => x.Attributes = x.Attributes with { Condition = null })),
            (false, Good("washing-machines", "used")), (true, Good("washing-machines", null)),
            (false, Good("tires", "used", 4, "205/55 R16")), (true, Good("tires", "used", null, "205/55 R16")), (true, Good("tires", "used", 4)),
            (false, Flat(1)), (false, Property("land", 1, 600)),
        ];
        Assert.All(cases, c => Assert.Equal(c.NotSaid, For(c.Listing)!.AlikeByTitle));
        Assert.All(cases, c => Assert.Equal(c.NotSaid, Grouping.DetailNotSaid(OwnPrices.Group(c.Listing.Category, For(c.Listing)!))));
        // Goods without a model are another doubt: the title is all there is.
        Assert.False(Grouping.DetailNotSaid(OwnPrices.Group(Categories.General, For(Tire("Michelin 205/55 R16"))!)));
    }

    [Fact]
    public void Cars_with_the_wheel_on_the_right_are_another_kind()
    {
        var (left, right, notSaid) = (Car(1, change: x => x.Attributes = x.Attributes with { RightHandDrive = false }),
            Car(1, change: x => x.Attributes = x.Attributes with { RightHandDrive = true }), Car(1));
        Assert.Equal(For(left)!.Key, For(notSaid)!.Key); // a customer who checks an ordinary car does not have to say it
        Assert.NotEqual(For(left)!.Family, For(right)!.Family);
        Assert.EndsWith(", customs cleared, right-hand drive", For(right)!.Name);
        Assert.DoesNotContain("hand", For(left)!.Name);
        Assert.False(Grouping.Agrees(For(left)!.Family, For(right)!.Family, bothWays: true));
    }

    [Fact]
    public void Things_for_parts_have_no_group()
    {
        static ListingAttributes ForParts(Listing x) => x.Attributes with { Condition = "for_parts" };
        Assert.Null(For(Phone(1, x => x.Attributes = ForParts(x))));
        Assert.Null(For(Part(1, x => x.Attributes = ForParts(x))));
        Assert.Null(For(Goods("washing-machines", "Bosch WAT28", 1, new() { Brand = "Bosch", Model = "WAT28", Condition = "for_parts" })));
    }

    // ---- quantity ----

    [Fact]
    public void A_missing_quantity_is_one_piece()
    {
        static Listing Chair(int? quantity) => Goods("chairs", "IKEA", 1, new() { Brand = "IKEA", Model = "Markus", Condition = "used", Quantity = quantity });
        Assert.Equal(For(Chair(1))!.Key, For(Chair(null))!.Key);
        Assert.NotEqual(For(Chair(1))!.Key, For(Chair(4))!.Key);
        Assert.Equal(("IKEA Markus, used", "IKEA Markus, used, 4 pieces"), (For(Chair(null))!.Name, For(Chair(4))!.Name));
        Assert.NotEqual(For(Phone(1))!.Key, For(Phone(1, x => x.Attributes = x.Attributes with { Quantity = 10 }))!.Key);
        Assert.NotEqual(For(Part(1))!.Key, For(Part(1, x => x.Attributes = x.Attributes with { Quantity = 2 }))!.Key);
    }

    [Theory]
    [InlineData("tires")]
    [InlineData("rims")]
    public void One_wheel_a_set_and_not_said_are_three_prices(string node)
    {
        Listing Wheels(int? quantity) => Goods(node, "Michelin", 1, new() { Brand = "Michelin", Model = "X-Ice", Size = "205/55 R16", Condition = "used", Quantity = quantity });
        Assert.Equal(3, new[] { Wheels(null), Wheels(1), Wheels(4) }.Select(x => For(x)!.Key).Distinct().Count());
        Assert.Equal(["Michelin X-Ice, 205/55 R16, used, number of pieces not said", "Michelin X-Ice, 205/55 R16, used, 1 piece", "Michelin X-Ice, 205/55 R16, used, 4 pieces"],
            new[] { Wheels(null), Wheels(1), Wheels(4) }.Select(x => For(x)!.Name));
    }

    // ---- goods without a model ----

    private static Listing Tire(string title, int? quantity = 4) => Goods("tires", title, 1, new() { Condition = "used", Quantity = quantity });

    [Fact]
    public void Goods_are_alike_by_a_known_brand_and_a_measure_in_the_title()
    {
        var key = For(Tire("იყიდება Michelin 205/55 R16 კარგი"))!;
        Assert.True(key.AlikeByTitle);
        Assert.Equal("Michelin 205/55 R16, used, 4 pieces", key.Name);
        Assert.Equal(key.Key, For(Tire("მიშლენი 205/55 r16"))!.Key); // the Georgian spelling, before any brand is stored
        Assert.Equal(key.Key, For(Tire("R16 205/55 MICHELIN, ახალივით"))!.Key);
        Assert.NotEqual(key.Key, For(Tire("Michelin 195/65 R15"))!.Key);
        Assert.NotEqual(key.Key, For(Tire("Pirelli 205/55 R16"))!.Key);
        Assert.NotEqual(key.Key, For(Tire("Michelin 205/55 R16", null))!.Key);
        Assert.False(For(Goods("tires", "x", 1, new() { Brand = "Michelin", Model = "X-Ice", Size = "205/55 R16", Quantity = 4, Condition = "used" }))!.AlikeByTitle);
    }

    [Fact]
    public void A_brand_and_a_size_that_are_fields_say_the_same_as_the_title()
    {
        var key = For(Tire("Michelin 205/55 R16"))!.Key;
        var fields = For(Goods("tires", "ზამთრის საბურავები", 1, new() { Brand = "Michelin", Size = "205/55 R16", Condition = "used", Quantity = 4 }))!;
        Assert.Equal((key, "Michelin 205/55 R16, used, 4 pieces"), (fields.Key, fields.Name));
        Assert.Equal(key, For(Goods("tires", "მიშლენი R16", 1, new() { Size = "205/55 R16", Condition = "used", Quantity = 4 }))!.Key);
    }

    [Theory]
    [InlineData("Michelin 205/55 R16 4 ცალი")]
    [InlineData("Michelin 205/55R16 4 ცალი")]
    [InlineData("მიშლენი 205/55/R16 4ცალი")]
    [InlineData("Michelin 205/55 R16 91H 4 ცალი 2022 წელი")]
    [InlineData("Michelin Alpin 5 205/55 R16 კომპლექტი 4")]
    public void The_size_the_collector_found_is_the_only_measure(string title)
    {
        var key = For(Goods("tires", title, 1, new() { Condition = "used", Quantity = 4, Size = "205/55 R16" }))!;
        Assert.Equal(For(Tire("Michelin 205/55 R16"))!.Key, key.Key);
        Assert.Equal((title.StartsWith('M') ? "Michelin" : "მიშლენი") + " 205/55 R16, used, 4 pieces", key.Name);
    }

    [Fact]
    public void The_number_of_pieces_is_not_said_twice()
    {
        Listing Chairs(string title, int? quantity) => Goods("chairs", title, 1, new() { Condition = "used", Quantity = quantity });
        var kinds = new Kinds(new CategoryTree(CategorySeed.Flatten().Select(n => n.Node)), [("chairs", "Ikea")]);
        var two = Grouping.For(Chairs("Ikea K35", 2), kinds)!;
        Assert.Equal((two.Key, "Ikea K35, used, 2 pieces"), Grouping.For(Chairs("Ikea K35 2 ცალი", 2), kinds) is var a ? (a!.Key, a.Name) : default);
        Assert.Equal(two.Key, Grouping.For(Chairs("2ცალი Ikea K35", 2), kinds)!.Key);
        Assert.NotEqual(two.Key, Grouping.For(Chairs("Ikea K35", null), kinds)!.Key);
    }

    [Theory]
    [InlineData("კარგი სკამი")]
    [InlineData("Michelin")]
    [InlineData("205/55 R16")]
    public void A_brand_alone_or_a_number_alone_says_too_little(string title) => Assert.Null(For(Tire(title)));

    [Fact]
    public void Brands_of_stored_listings_are_known_at_their_place_and_below()
    {
        var kinds = new Kinds(new CategoryTree(CategorySeed.Flatten().Select(n => n.Node)), [("wheels-parts", "Sailun"), ("chairs", "Ikea")]);
        Assert.Null(For(Tire("Sailun 205/55 R16")));
        Assert.NotNull(Grouping.For(Tire("Sailun 205/55 R16"), kinds));
        Assert.Null(Grouping.For(Tire("Ikea 205/55 R16"), kinds));
    }

    [Fact]
    public void Goods_without_the_condition_are_their_own_group_by_title()
    {
        var said = Tire("Michelin 205/55 R16");
        var notSaid = Goods("tires", "Michelin 205/55 R16", 1, new() { Quantity = 4 });
        Assert.NotEqual(For(said)!.Key, For(notSaid)!.Key);
    }

    [Fact]
    public void Repeated_goods_at_one_price_and_place_are_one_item()
    {
        Assert.True(Same(Tire("Michelin 205/55 R16"), Tire("Michelin 205/55 R16")));
        Assert.False(Same(Tire("Michelin 205/55 R16"), Goods("tires", "Michelin 205/55 R16", 2, new() { Condition = "used" })));
    }
}
