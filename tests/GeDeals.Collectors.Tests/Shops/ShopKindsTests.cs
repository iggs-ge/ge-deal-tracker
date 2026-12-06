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
            Assert.All(k.Sites ?? [], s => Assert.Contains(s.Key, SourceCodes.Shops));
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
