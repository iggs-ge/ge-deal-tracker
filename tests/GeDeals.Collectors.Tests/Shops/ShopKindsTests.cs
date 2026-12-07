using GeDeals.Core.Catalog;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class ShopKindsTests
{
    [Fact]
    public void The_file_fits_together()
    {
        Assert.Equal(ShopKinds.All.Count, ShopKinds.All.Select(k => k.Code).Distinct().Count());
        var tree = CategorySeed.Flatten().Select(n => n.Node.Code).ToHashSet();
        Assert.All(ShopKinds.All, k =>
        {
            Assert.True(k.Parent is null || ShopKinds.Find(k.Parent) is not null, k.Code);
            Assert.True(k.En is not null || tree.Contains(k.Code), $"{k.Code} has no name");
            Assert.NotEmpty(k.Name);
            Assert.Contains(k.Unit, new[] { null, "l", "kg", "piece", "m2" });
            Assert.Contains(k.NewYear, new[] { null, "tree", "table", "presents", "warm" });
            Assert.All(k.Sites ?? [], s => Assert.True(SourceCodes.Shops.Contains(s.Key) || ShopSites.Find(s.Key) is not null, s.Key));
        });
        // What has a price per unit is below a kind that keeps or not, never both by accident.
        Assert.True(ShopKinds.Get("cola").Keeps);
        Assert.False(ShopKinds.Get("milk").Keeps);
        Assert.True(ShopKinds.Get("chicken").ByWeight);
        Assert.Equal(ShopSizeType.Shoes, ShopKinds.Get("boots").Sized);
        Assert.Equal("table", ShopKinds.Get("cheese").NewYear);
    }

    [Theory]
    // By the category of the site.
    [InlineData("2nabiji", "skhva-rdzis-natsarmi", "რძე \"ატენა\" 3,2% 1000მლ", "milk")]
    [InlineData("2nabiji", "skhva-rdzis-natsarmi", "რძის კოქტეილი \"მილვიტა\" კაკაოსი 180გრ", "dairy")]
    [InlineData("ekalata", "milk", "რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", "milk")]
    [InlineData("ekalata", "egg", "კვერცხი 0 მარკეტი 10ც. ზღაპარი", "eggs")]
    [InlineData("ekalata", "white_bread", "პური თეთრი 420გრ", "bread")]
    [InlineData("ekalata", "chicken_meat", "ქათმის ფილე გაყინული  1კგ", "chicken")]
    [InlineData("ekalata", "laundry_gel", "სარეცხი სითხე 3ლ", "washing-gel")]
    [InlineData("domino", "ნაძვის ხის სათამაშოები", "ნაძვის ხის სათამაშო ბურთი 6სმ წითელი 24 ცალი", "christmas-decoration")]
    [InlineData("domino", "ნაძვის ხეები", "საახალწლო ნაძვის ხე 9150-12 240 სმ", "christmas-trees")]
    // Inside a group of the site by words.
    [InlineData("ekalata", "other", "პეპსი  კოლა შავი 1.5ლ", "cola")]
    [InlineData("pricechek", null, "გამაგრილებელი სასმელი \"iCola\" 2,0ლ", "cola")] // without the category of the site too
    [InlineData("ekalata", "other", "სვანური/ნატურალ+ 15%/800გრ", "food")]
    // A kind that the site writes itself.
    [InlineData("dressup", "ქურთუკი ბეწვის", "Vero Moda Curve", "jackets")]
    [InlineData("dressup", "პალტო", "Only", "jackets")]
    [InlineData("dressup", "კლასიკური საცვალი", "Adidas", "underwear")]
    [InlineData("dressup", "კლასიკური შარვალი", "Jack & Jones", "trousers")]
    // By words only.
    [InlineData("zgapari", null, "გაზ.სასმელი /RC კოლა/0.5ლ პეტი 4860103352309", "cola")]
    [InlineData("zgapari", null, "გაზ.სასმელი /კოკა კოლა/ 0.33ლ ქილა 5449000000996", "cola")]
    [InlineData("zgapari", null, "წყალი/საირმის ნაკადული/ 1ლ პეტი 4860001590391", "water")]
    [InlineData("zgapari", null, "წვენი/ჰეფი დეი ვაშლი 1ლ 90087011", "soft-drinks")]
    [InlineData("zgapari", null, "მაკარონი არიგი/სპაგეტი/500გრ 8003740005054", "pasta")]
    [InlineData("zgapari", null, "იოგურტი/ფრუტისი სლივკი ალუბალი-ჩერნიკა 5%/115გრ", "yogurt")]
    [InlineData("europroduct", null, "თეთრი ღვინო/Lamborghini/\"ALICE\"/მშრალი უმბრიიდან. 6*750მლ.", "wine")]
    [InlineData("europroduct", null, "დეოდორანტი / სპრეი / აქსი ნოიტრონი / 150 მლ x 24", "deodorant")]
    [InlineData("europroduct", null, "ცივი ყავა ო.დ.გოურმეთ 'კაპუჩინო' 240 მლ", "soft-drinks")]
    [InlineData("europroduct", null, "შავი ქლიავის კომპოტი 'ნენა' 1ლ", "soft-drinks")]
    [InlineData("2nabiji", null, "კიტრი (იმპ) 1კგ", "fruit-vegetables")]
    [InlineData("gorgia", null, "თოვლის ბაბუის ქუდი 28x36სმ (9103-3)", "christmas-decoration")]
    [InlineData("gorgia", null, "საახალწლო ნაძვის ხე 9150-12 240 სმ", "christmas-trees")]
    [InlineData("gorgia", null, "ნაძვის ხის ბურთების ნაკრები თეთრი-წითელი 8სმ 3ც (9184-26)", "christmas-decoration")]
    [InlineData("domino", null, "კონდიციონერი კედლის Midea EF1-09HRFN8 GO EASY 20-25მ²", "air-conditioners")]
    [InlineData("topsport", null, "Nike მამაკაცის ქურთუკი Sportswear", "jackets")]
    [InlineData("biblusi", null, "ბარბის ოცნების სახლი", "dolls")]
    [InlineData("2nabiji", null, "ნიგოზი გარჩეული 1კგ", "snacks")]
    [InlineData("zgapari", null, "ინდაურის ფილე 1კგ", "meat")]
    [InlineData("zgapari", null, "გოჭი 1კგ", "beef-pork")]
    [InlineData("pricechek", "Computers", "Lenovo IdeaPad laptop 15, 512GB", "laptops")]
    [InlineData("pricechek", "Phones & gadgets", "Samsung Galaxy A15 case", "phone-cases")]
    // Seen with the first reading of 4 December 2026. The category of the site does not fit, and the title says what does.
    [InlineData("domino", "განათება", "საახალწლო განათება 100 მ", "christmas-lights")]
    [InlineData("domino", "დეკორი", "საახალწლო დეკორაცია ბურთი 25სმ 125 Led ნაცრისფერი", "christmas-decoration")]
    [InlineData("gorgia", null, "მაკნატუნა 60 სმ (მწვანე) C26NJ067", "christmas-decoration")]
    [InlineData("gorgia", null, "ვარსკვლავი მანათობელი 21სმ warm white LY-100", "christmas-decoration")]
    [InlineData("dressup", "ტრენჩი", "SELECTED - SLWNEW ALINE TECH TRENCHCOAT NOOS", "jackets")]
    [InlineData("zgapari", null, "BERRAK მაკარონის ნაწარმი ბაფთა 500გრ", "pasta")]
    [InlineData("ekalata", "chicken_meat", "სწრაფი მომზადების ლაფშა - ქათმის 50გ", "asian-food")]
    [InlineData("ekalata", "other", "სწრაფი მომზადების ლაფშა - საქონლის 50გ", "asian-food")]
    [InlineData("2nabiji", "kola", "გამაგრილებელი სასმელი \"მირინდა\" მწვანე ვაშლი 0,5ლ", "soft-drinks")]
    [InlineData("2nabiji", "kola", "მოჰიტო \"myMojito\" კლასიკი (პეტი) 500მლ", "soft-drinks")]
    [InlineData("ekalata", "other", "კიტკეტ ფილა თხილი 99გ", "chocolate")]
    [InlineData("zgapari", null, "ფეირი ლიმონი 21x500მლ", "dishwashing")]
    [InlineData("ekalata", "milk", "კორენოვსკაია შესქ რძე მოხარშ 370გრ", "dairy")]
    [InlineData("2nabiji", "skhva-rdzis-natsarmi", "ნაღები რძის \"დომიკ ვ დერევნე\" 20% 480გრ", "dairy")]
    [InlineData(null, null, "something that nobody knows", "other")]
    public void Finds_the_kind(string? source, string? category, string title, string kind) => Assert.Equal(kind, ShopKinds.Of(source, category, title).Code);

    [Theory]
    [InlineData("milk", "milk")]
    [InlineData("რძე", "milk")]
    [InlineData("rdze", "milk")]
    [InlineData("cola", "cola")]
    [InlineData("კოლა", "cola")]
    [InlineData("coca cola", "cola")]
    [InlineData("winter jacket", "jackets")]
    [InlineData("jackets", "jackets")]
    [InlineData("christmas tree", "christmas-trees")]
    [InlineData("instant coffee", "instant-coffee")]
    [InlineData("tv", "tvs")]
    [InlineData("drill", "drills")]
    [InlineData("perfume", "perfume")]
    [InlineData("tires", "tires")]
    [InlineData("bread", "bread")]
    [InlineData("walnuts", "snacks")]
    [InlineData("ნიგოზი", "snacks")]
    [InlineData("turkey", "meat")]
    [InlineData("ინდაური", "meat")]
    [InlineData("piglet", "beef-pork")]
    [InlineData("გოჭი", "beef-pork")]
    [InlineData("tangerines", "fruit-vegetables")]
    public void A_question_leads_to_the_kind(string question, string kind) => Assert.Equal(kind, ShopKinds.Search(ShopText.Words(question))[0].Code);

    /// <summary>
    /// The sample titles of 250 shops of December 2026 (docs/PLAN_MARKET.md, section 5.4): kind, shop, category, title. Those with a kind were looked at
    /// one by one, the others are only counted.
    /// </summary>
    [Fact]
    public void Most_titles_of_the_market_have_a_kind()
    {
        var rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "kinds", "titles.tsv")).Select(l => l.Split('\t')).ToList();
        var found = rows.ConvertAll(r =>
        {
            var lists = ShopSites.Find(r[1])!.Lists!;
            var category = r[2].Length == 0 ? null : r[2];
            var list = category is null ? null : lists.FirstOrDefault(l => l.In?.ContainsKey(category) == true);
            return ShopKinds.Of(r[1], category, r[3], list?.In![category!] ?? list?.Kind ?? ShopSites.Find(r[1])!.Kind).Code;
        });
        Assert.InRange(found.Count(k => !ShopKinds.IsRest(k)), rows.Count * 85 / 100, rows.Count);
        Assert.InRange(found.Count(k => k == ShopKinds.Other), 0, rows.Count * 2 / 100);

        var looked = rows.Zip(found).Where(x => x.First[0].Length > 0).ToList();
        Assert.Equal(200, looked.Count);
        var wrong = looked.Where(x => x.First[0] != x.Second).Select(x => $"{x.First[1]}: {x.First[3]}: {x.Second}").ToList();
        Assert.True(wrong.Count <= 4, string.Join('\n', wrong));
    }

    /// <summary>One word in three languages, with and without its endings.</summary>
    [Theory]
    [InlineData("armchair", "armchairs")]
    [InlineData("სავარძელი", "armchairs")]
    [InlineData("სავარძლები", "armchairs")]
    [InlineData("savardzeli", "armchairs")]
    [InlineData("кресло", "armchairs")]
    [InlineData("кресла", "armchairs")]
    [InlineData("ველოსიპედი", "bicycles")]
    [InlineData("ველოსიპედები", "bicycles")]
    [InlineData("велосипед", "bicycles")]
    [InlineData("велосипеды", "bicycles")]
    [InlineData("მატრასი", "mattresses")]
    [InlineData("матрас", "mattresses")]
    [InlineData("fridge", "fridges")]
    [InlineData("მაცივრები", "fridges")]
    [InlineData("холодильник", "fridges")]
    [InlineData("wheels", "tires")]
    [InlineData("საბურავები", "tires")]
    [InlineData("шины", "tires")]
    [InlineData("car tyres", "tires")]
    [InlineData("car tire", "tires")]
    [InlineData("მანქანის საბურავი", "tires")]
    [InlineData("მანქანის საბურავები", "tires")]
    [InlineData("პლეისთეიშენი", "game-consoles")]
    [InlineData("პლეისტეიშენი 5", "game-consoles")]
    public void A_kind_is_found_in_three_languages(string question, string kind) => Assert.Equal(kind, ShopKinds.Search(ShopText.Words(question))[0].Code);

    /// <summary>A chair for a car and a case for a phone are not the car and the phone.</summary>
    [Theory]
    [InlineData("ნიკაპის სამაგრი iPhone 15-ისთვის", "phones")]
    [InlineData("Чехол для iPhone 15 Pro", "phones")]
    [InlineData("Screen protector for iPad Air", "tablets")]
    [InlineData("კონდიციონერი თმისთვის 400მლ", "air-conditioners")]
    [InlineData("Laptop bag 15.6", "laptops")]
    [InlineData("Blood pressure monitor", "monitors")]
    public void Something_for_a_thing_is_not_the_thing(string title, string not) => Assert.NotEqual(not, ShopKinds.Of(null, null, title).Code);

    /// <summary>Seen in a list of washing machines and of car batteries, as pricechek.ge shows them.</summary>
    [Theory]
    [InlineData("Large appliances", "Remington AC8002 E51 Keratin Protect Dryer", "washing-machines")]
    [InlineData("Beauty & health", "Remington AC8002 E51 Keratin Protect Dryer", "washing-machines")]
    [InlineData("Car batteries", "Domino | სჭვალსახრახნი აკუმულატორი Ingco CDLI20668 20 V 2x2.0 Ah Li-Ion", "car-batteries")]
    [InlineData("აკუმულატორები", "აკუმულატორი Ingco FBLI2001 20 V 2.0 Ah", "car-batteries")]
    public void A_title_says_when_the_list_is_wrong(string category, string title, string not) => Assert.NotEqual(not, ShopKinds.Of(SourceCodes.Pricechek, category, title).Code);

    /// <summary>"Not sorted": what the customer says about a category wins over the words of the site.</summary>
    [Fact]
    public void The_customer_says_what_a_category_is()
    {
        Assert.Equal("vases", ShopKinds.Of("bellemaison.ge", "Misc", "KATACHI medio", chosen: "vases").Code);
        Assert.Equal("chairs", ShopKinds.Of("bellemaison.ge", "Misc", "სკამი KATACHI", chosen: "furniture").Code);
        Assert.Equal("furniture", ShopKinds.Of("bellemaison.ge", "Misc", "KATACHI medio", chosen: "furniture").Code);
    }

    // ---- the product before its accessories (docs/PLAN_0.10.md, section 6) ----

    /// <summary>Rule A: a part beats the device whose name it carries, unless the price is one of a device.</summary>
    [Theory]
    [InlineData("terracom.ge", "ნოუთბუქის აქსესუარები", "MacBook 6-in-2 USB-C Hub Adapter | Docking station | Ethernet | HDMI | USB-C Thunderbolt 3 | USB-C 3.1 / USB-A 3.0", 92, "laptop-accessories")]
    [InlineData(null, null, "MacBook 6-in-2 USB-C Hub Adapter | Docking station", 92, "laptop-accessories")]
    [InlineData(null, null, "NVMe M.2 2280 512GB NVME-512 macbook", 280, "drives")]
    [InlineData(null, null, "NVMe M.2 2280 1TB NVME-1TB (macbook)", null, "drives")]
    [InlineData(null, null, "MacBook Air 13 M2 8/256GB", 2900, "laptops")]
    [InlineData(null, null, "MacBook Air 13 M2 8/256GB", null, "laptops")]
    [InlineData(null, null, "ნოუთბუქი: 13-inch MacBook Neo: Apple A18 Pro 8GB 256GB SSD Silver", 2230, "laptops")] // the price of a laptop keeps it one
    [InlineData(null, null, "MacBook Pro 16 Sleeve", 60, "laptop-accessories")] // only the mark of the device and a word for something for it
    [InlineData(null, null, "PLAYSTATION Pulse Explore Wireless Earbuds", 690, "headphones")]
    [InlineData(null, null, "Logitech G923 racing wheel", 900, "console-accessories")]
    [InlineData(null, null, "Sony PlayStation 5 Slim", 1800, "game-consoles")]
    [InlineData(null, null, "Remax RM-C07 Magnetic Car Holder", 25, "phone-holders")]
    [InlineData(null, null, "iPhone 15 Silicone Case", 30, "phone-cases")]
    [InlineData(null, null, "Apple iPhone 15 128GB Blue", 2200, "phones")]
    public void A_part_is_no_device(string? source, string? category, string title, int? price, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(source, category, title, price: price).Code);

    /// <summary>The kind of the list is better than nothing, but not when the title says that it is something for that device.</summary>
    [Theory]
    [InlineData("pc.ge", "phones", "USB (3.0) hub 4-port, UH-ATC01, metal, Marvo", 9.30)]
    [InlineData("gadget.ge", null, "Tello Charging hub", 89)]
    [InlineData("pc.ge", "phones", "Rocket Fluff + TPU Shell Protective Cover with Hook", 12.45)]
    public void A_list_of_phones_gives_no_phone_to_something_for_it(string source, string? category, string title, double price) =>
        Assert.NotEqual("phones", ShopKinds.Of(source, category, title, "phones", price: (decimal)price).Code);

    /// <summary>"RAM" is a word that laptops never have, but a laptop names its RAM: a word of the kind at the price of the device keeps the kind of the list.</summary>
    [Theory]
    [InlineData("ნოუთბუქი Lenovo IdeaPad Slim 5 16AHP11, AMD Ryzen 5 240, 16\" WUXGA OLED, 16GB RAM, 512GB SSD, Integrated AMD Graphics, Cosmic Blue", 2999, "laptops")]
    [InlineData("ნოუთბუქი 16GB RAM", 30, "tech")] // not at the price of a laptop
    public void A_list_of_laptops_keeps_a_laptop_that_names_its_ram(string title, int price, string kind) =>
        Assert.Equal(kind, ShopKinds.Of("beon.ge", "laptops-notebooks", title, "laptops", price: price).Code);

    [Fact]
    public void A_case_for_earphones_is_neither_a_phone_nor_earphones()
    {
        var kind = ShopKinds.Of(null, null, "For Apple AirPods 2nd gen. Silicone Earphone Case", price: 15).Code;
        Assert.DoesNotContain(kind, new[] { "phones", "headphones" });
    }

    /// <summary>Apple names the case of a watch and of earphones in its titles. Both signs together say that the device comes with it.</summary>
    [Theory]
    [InlineData("Apple Watch Series 11 GPS 42mm Silver Aluminium Case with Purple Fog Sport Band", 1487.20, "smart-watches")]
    [InlineData("Apple AirPods 5 with Wireless Charging Case", 757.50, "headphones")]
    [InlineData("iPhone 15 Case with MagSafe", 59, "phone-cases")] // a "with" phrase, but no price of a phone
    [InlineData("Xiaomi Smart Band 9", 90, "smart-watches")] // "band" is its own name here
    public void A_device_that_comes_with_its_accessory_stays_a_device(string title, double price, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(null, null, title, price: (decimal)price).Code);

    /// <summary>A hub, dock or band that the device has: at the price of the device, and named by a word of its kind, not only by a mark.</summary>
    [Theory]
    [InlineData("terracom.ge", "მონიტორი Dell UltraSharp U2724DE 27″ QHD IPS Black 120Hz Thunderbolt 4 Hub", 1405, "monitors")]
    [InlineData("netis.ge", "Dell Pro 27 Plus QHD USB-C Hub Monitor -P2725DE/ IPS WQHD 2560x1440 at 100 Hz/ 16:9/350 cd/m2/3Yr w", 1246, "monitors")]
    [InlineData("netis.ge", "მონიტორი 27\", 2560x1440, IPS, 120Hz, 4ms, 1xHDMI,1xDP,1xDP Out, 1x RJ45,1xUSB-C Docking up to 100W, Lenovo ThinkVision - T27QD-40", 879, "monitors")]
    [InlineData(null, "USB-C Hub for monitor", 120, "laptop-accessories")] // the price of a hub
    [InlineData("technoshop.ge", "Apple Watch Series 8 (MNP13RB/A) 45mm Midnight Aluminium/Midnight Band", 1299, "smart-watches")] // a watch is sold with its band: a mark names it
    [InlineData("gadget.ge", "Insta360 X4 Fast Charge Hub", 169, "photo-accessories")] // a hub only with a word of the kind, a mark is not enough
    public void A_device_keeps_its_hub_dock_or_band(string? source, string title, int price, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(source, null, title, price: price).Code);

    /// <summary>breezy.ge names the band of a used watch, and its category says smartwatch.</summary>
    [Fact]
    public void A_used_watch_of_breezy_keeps_its_band() =>
        Assert.Equal("smart-watches", ShopKinds.Of("breezy", "smartwatch", "Apple Watch Series 9 45mm Midnight Aluminium Midnight Sport Band, S/M", price: 529).Code);

    [Fact]
    public void A_band_alone_is_no_watch()
    {
        Assert.NotEqual("smart-watches", ShopKinds.Of(null, null, "Apple Watch Sport Band 45mm", price: 149).Code);
        Assert.NotEqual("smart-watches", ShopKinds.Of(null, null, "Apple Watch Ultra 2 49mm Titanium Case with Ocean Band", price: 40).Code); // too cheap for a watch
    }

    /// <summary>Rule B: a category of accessories or parts never gives a device.</summary>
    [Theory]
    [InlineData("Phone accessories", "Samsung Galaxy S24 Ultra Silicone Cover")]
    [InlineData("მობილურის აქსესუარები", "iPhone 16 Pro MagSafe")]
    [InlineData("Аксессуары для ноутбуков", "MacBook Air 13 universal")]
    public void A_category_of_accessories_gives_no_device(string category, string title)
    {
        var kind = ShopKinds.Of("terracom.ge", category, title, price: 40);
        Assert.False(kind.Device, $"{title}: {kind.Code}");
    }

    [Theory]
    [InlineData("lovelyroses.ge", "თაიგულები", "ვარდების თაიგული", null, "bouquets")]
    [InlineData("veloplus.ge", null, "Kellys Nipples 2x14 mm", "bicycles", "bicycle-parts")]
    [InlineData("chita.ge", "stationary", "YALONG Notebook YL-PJB-A5115", null, "school")] // a paper notebook: chita writes its category so
    [InlineData("chita.ge", "stationary", "Notebook with Lock YH32K-B0377", null, "school")]
    public void The_title_says_what_it_is_within_the_category(string source, string? category, string title, string? list, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(source, category, title, list).Code);

    /// <summary>No rule C: measured on all goods of 2026-12-06, one word of a title names a kind of another group far too often (docs/TECHNICAL_SHOPS.md, 28.3).</summary>
    [Theory]
    [InlineData("lovelyroses.ge", "თაიგულები", "ტორტი ნუტელა", null, 45, "bouquets")] // the title rule C was made for
    [InlineData("organika.ge", "Gut Health. Probiotics. Prebiotcs", "Enzymedica, Kids Digest, Chewable Digestive Enzymes, Fruit Punch, 60 Chewable Tablets", null, 79, "vitamins")]
    [InlineData("vethub.ge", "ანტიპარაზიტული", "NexGard Spectra / ნექსგარდი L , 15 -30 კგ / 1 ტაბლეტი", "pets", 37.5, "pet-care")]
    [InlineData("hera.ge", "თმის მოვლა", "Karseell Maca Power Maca Essence Repair Conditioner – აღმდგენი კონდიციონერი 500მლ (ორიგინალი)", "body-care", 35, "hair-care")]
    [InlineData("myjumanji.ge", "ძაღლის მშრალი კვება", "Gemon Breeders - ყველა ჯიშის ზრდასრული ძაღლების მშრალი საკვები ბატკნითა და ბრინჯით, 20 კგ", "pets", 120, "dog-food")]
    [InlineData("satevzao.ge", "ვობლერი", "Rice 30f 1.8gr #320", "sport", 40, "fishing")]
    [InlineData("satevzao.ge", "ბლესნა და ყანყალა", "Blender 4.2gr #sp8", "sport", 22, "fishing")]
    [InlineData("yarmarka.ge", "Кофемашины", "Кофе-машина Nespresso", "appliances", 250, "coffee-machines")]
    [InlineData("bedishop.ge", "UPS ელემენტები", "აკუმულატორი AAA EBL 1100mAh NI-MH 1.2V Battery Storage Box", null, 6, "ups")]
    [InlineData("vestashop.ge", "ka/სახატავი-საშუალებები", "აკრილის საღებავი, Гамма Студия, 75მლ ტუბა, зеленая темная", null, 4.9, "school")]
    public void One_word_of_another_group_does_not_overrule_the_category(string source, string category, string title, string? list, double price, string kind) =>
        Assert.Equal(kind, ShopKinds.Of(source, category, title, list, price: (decimal)price).Code);

    [Fact]
    public void A_mark_alone_does_not_overrule_the_category()
    {
        // "Galaxy" is a mark of phones, and the shop's category of earphones stands.
        Assert.Equal("headphones", ShopKinds.Of("terracom.ge", "ყურსასმენები", "Samsung Galaxy Buds 3 Pro", price: 500).Code);
        Assert.Equal("cookies", ShopKinds.Of("2nabiji", null, "ორცხობილა ნუტელა 300გრ", "cookies").Code);
    }

    /// <summary>"Title and site disagree" lists what the rules took away from the kind of its site category.</summary>
    [Fact]
    public void A_move_names_the_kind_of_the_site()
    {
        var hub = ShopKinds.Judge("terracom.ge", "ნოუთბუქები", "MacBook 6-in-2 USB-C Hub Adapter | Docking station", price: 92);
        Assert.Equal(("laptop-accessories", "laptops"), (hub.Kind.Code, hub.SiteKind?.Code));
        var accessory = ShopKinds.Judge("terracom.ge", "Phone accessories", "Samsung Galaxy S24 Ultra Silicone Cover", price: 40);
        Assert.Null(accessory.SiteKind); // the site said accessories, and so do we

        var laptop = ShopKinds.Judge("terracom.ge", "ნოუთბუქები", "MacBook Air 13 M2 8/256GB", price: 2900);
        Assert.Equal(("laptops", null), (laptop.Kind.Code, laptop.SiteKind?.Code));
        Assert.Null(ShopKinds.Judge("terracom.ge", "ნოუთბუქები", "MacBook hub", chosen: "laptops", price: 92).SiteKind); // what the customer chose is no move
    }

    [Fact]
    public void Parts_and_devices_fit_together()
    {
        Assert.All(ShopKinds.All.Where(k => k.Parts is not null), k => Assert.True(ShopKinds.Find(k.Parts)?.Part, k.Code));
        Assert.All(ShopKinds.All.Where(k => k.Device), k => Assert.True(k.DeviceFrom > 0, k.Code));
        Assert.DoesNotContain(ShopKinds.All, k => k.Part && k.Device);
        Assert.Equal("tech", ShopKinds.Get("laptop-accessories").Parent);
    }

    [Fact]
    public void Tobacco_is_not_kept()
    {
        Assert.True(ShopKinds.IsTobacco("სიგარეტი მალბორო"));
        Assert.True(ShopKinds.IsTobacco("HEETS Amber"));
        Assert.False(ShopKinds.IsTobacco("რძე 1ლ"));
    }

    [Fact]
    public void A_rest_is_what_could_not_be_recognised()
    {
        Assert.True(ShopKinds.IsRest("food"));
        Assert.True(ShopKinds.IsRest("other"));
        Assert.True(ShopKinds.IsRest("gone-in-a-later-version"));
        Assert.False(ShopKinds.IsRest("milk"));
    }
}
