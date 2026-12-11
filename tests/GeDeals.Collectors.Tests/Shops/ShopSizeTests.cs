using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class ShopSizeTests
{
    [Theory]
    // Litres and weight, as the sites write them.
    [InlineData("რძე 2,2% 1ლ", 1, "l")]
    [InlineData("\"პეპსი\" 2,0ლ", 2, "l")]
    [InlineData("\"პეპსი\" ბლექი 2,25ლ", 2.25, "l")]
    [InlineData("Cola 2 l", 2, "l")]
    [InlineData("კაპი ალუბალი 1ლ.", 1, "l")]
    [InlineData("რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი", 0.93, "l")]
    [InlineData("რძე \"ატენა\" ულტრაპასტერიზებული 3,2% 1000მლ", 1, "l")]
    [InlineData("რძის კოქტეილი \"მილვიტა\" კაკაოსი 180გრ", 0.18, "kg")]
    [InlineData("ჰიმალაის მარილი ნატურალისი 350 გ.", 0.35, "kg")]
    [InlineData("აჯაფსანდალი / 530გრ", 0.53, "kg")]
    [InlineData("Rye bread \"Tbilpuri\" 0% 340 gr", 0.34, "kg")]
    [InlineData("სტაფილო (ქართული)1კგ", 1, "kg")]
    [InlineData("სვანური/ნატურალ+ 15%/800გრ", 0.8, "kg")]
    [InlineData("მაკარონი არიგი/სპაგეტი/500გრ", 0.5, "kg")]
    [InlineData("გაზ.სასმელი /RC კოლა/0.5ლ პეტი", 0.5, "l")]
    [InlineData("გაზ.სასმელი /კოკა კოლა/ 0.33ლ ქილა", 0.33, "l")]
    [InlineData("წყალი/საირმის ნაკადული/ 1ლ პეტი", 1, "l")]
    [InlineData("იოგურტი/ფრუტისი სლივკი ალუბალი-ჩერნიკა 5%/115გრ", 0.115, "kg")]
    [InlineData("სარეცხი სითხე 3ლ", 3, "l")]
    // The box of the supplier is no size.
    [InlineData("Wine 6x0.5 l", 0.5, "l")]
    [InlineData("თეთრი ღვინო/Lamborghini/\"ALICE\"/მშრალი უმბრიიდან. 6*750მლ.", 0.75, "l")]
    [InlineData("ლუდი / Schneider Helles /ჰელესი / გაფილტრული 4.9 % 20*0.5 ლ", 0.5, "l")]
    [InlineData("დეოდორანტი / სპრეი / აქსი ნოიტრონი / ლეზერ ქუქი / 150 მლ x 24", 0.15, "l")]
    [InlineData("EZEL კრემის გამწმენდი კრემი ამიაკი, 500 მლ*20", 0.5, "l")]
    [InlineData("კაპი ალუბალი 1ლ. (6ც.)", 1, "l")]
    // Pieces only without a litre or a weight.
    [InlineData("კვერცხი 0 მარკეტი 10ც. ზღაპარი", 10, "piece")]
    [InlineData("ნაძვის ხის სათამაშო ბურთი 6სმ წითელი 24 ცალი", 24, "piece")]
    [InlineData("Razor 3 pcs", 3, "piece")]
    [InlineData("ჩაი შავი ერთჯ ელ გრეი  20ც ლოიდ", 20, "piece")]
    [InlineData("1 კგ 1000 გრ", 1, "kg")]
    // The "6" behind "x" looked like the size of each piece, and it has none (liloshop.ge, docs/research/reading-check-2026-12-08.md).
    [InlineData("მაგნიტური სამშენებლო ბლოკები 47 ცალი x6035 Xinaida Engineering", 47, "piece")]
    public void Reads_the_size_from_a_title(string title, double amount, string unit) => Assert.Equal(new ShopAmount((decimal)amount, unit), ShopSize.Parse(title));

    [Theory]
    [InlineData("რძე 3,2%")]
    [InlineData("ლუდი 4.9 %")]
    [InlineData("თოვლის ბაბუის ქუდი 28x36სმ (9103-3)")]
    [InlineData("შიდა კუთხე ფილის Salag PVC 9/2500 მმ")]
    [InlineData("კონდიციონერი კედლის Midea EF1-09HRFN8 GO EASY 20-25მ²")]
    [InlineData("Samsung Galaxy A15 5G 128GB")]
    [InlineData("ნაძვის ხე 150 სმ 209-T C25TJ076")]
    [InlineData("ენერგეტიკული სასმელი/მეთექსვმეტე 16Th /0,33")]
    [InlineData("კოლა 1ლ + 0.5ლ")]
    [InlineData("საფენები 9-14 კგ")]
    public void A_percent_a_length_or_two_sizes_are_no_size(string title) => Assert.Null(ShopSize.Parse(title));

    [Fact]
    public void The_title_wins_over_the_field_of_the_site()
    {
        Assert.Equal(new ShopAmount(20, "piece"), ShopSize.Of("ჩაი შავი 20ც", 20, "g", ShopKinds.Get("tea")));
        Assert.Equal(new ShopAmount(0.42m, "kg"), ShopSize.Of("პური თეთრი", 420, "g", ShopKinds.Get("bread")));
        Assert.Null(ShopSize.Of("ჩაი შავი", 3, "g", ShopKinds.Get("tea")));
        Assert.Null(ShopSize.Of("კოლა 1ლ + 0.5ლ", 1, "l", ShopKinds.Get("cola")));
        Assert.Null(ShopSize.Of("პური", null, null, ShopKinds.Get("bread")));
    }

    [Fact]
    public void The_price_per_unit_is_in_the_unit_of_the_kind()
    {
        Assert.Equal((4.2903m, "l"), ShopSize.UnitPrice(3.99m, PriceFor.Piece, new(0.93m, "l"), "l"));
        Assert.Equal((0.45m, "piece"), ShopSize.UnitPrice(4.5m, PriceFor.Piece, new(10, "piece"), "piece"));
        Assert.Equal((2.5m, "kg"), ShopSize.UnitPrice(2.5m, PriceFor.Kg, null, "kg"));
        Assert.Equal((30m, "m2"), ShopSize.UnitPrice(30, PriceFor.M2, null, "m2"));
        Assert.Null(ShopSize.UnitPrice(30, PriceFor.Set, new(1, "kg"), "kg"));
        Assert.Null(ShopSize.UnitPrice(30, PriceFor.Piece, new(10, "piece"), "kg"));
        Assert.Null(ShopSize.UnitPrice(30, PriceFor.Piece, null, "l"));
        Assert.Null(ShopSize.UnitPrice(30, PriceFor.Piece, new(1, "kg"), null));
    }

    [Theory]
    [InlineData(0.93, "l", "930 ml")]
    [InlineData(2, "l", "2 l")]
    [InlineData(2.25, "l", "2.25 l")]
    [InlineData(0.5, "kg", "500 g")]
    [InlineData(10, "piece", "10 pieces")]
    public void Is_written_like_on_a_shelf(double amount, string unit, string text) => Assert.Equal(text, ShopSize.Text((decimal)amount, unit));
}
