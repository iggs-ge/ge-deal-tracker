using GeDeals.Core.Catalog;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class ShopTextTests
{
    [Theory]
    [InlineData("გაზ.სასმელი /RC კოლა/0.5ლ პეტი", "gaz sasmeli rc kola 0.5l peti")]
    [InlineData("წყალი/საირმის ნაკადული/ 1ლ პეტი", "tsqali sairmis nakaduli 1l peti")]
    [InlineData("რძე 2,2% 1ლ.", "rdze 2.2 1l")]
    [InlineData("  ", "")]
    public void Every_sign_ends_a_word(string title, string words) => Assert.Equal(words, ShopText.Join(ShopText.Words(title)));

    [Theory]
    [InlineData("kvercxi", "kvercxi|kvertskhi|qvertskhi")]
    [InlineData("wyali 1 kg", "wyali 1 kg|tsqali 1 kg")]
    [InlineData("Chai", "Chai|chai")]
    [InlineData("telefoni", "telefoni|teleponi")]
    [InlineData("fexsacmeli", "fexsacmeli|pekhsatsmeli")]
    [InlineData("რძე", "რძე")]
    public void A_question_has_other_spellings(string question, string spellings) => Assert.Equal(spellings, string.Join('|', SearchText.Spellings(question)));

    [Fact]
    public void A_word_counts_only_from_its_beginning()
    {
        var chocolate = ShopText.Join(ShopText.Words("შოკოლადი Chocolate 100გრ"));
        Assert.False(ShopText.Has(chocolate, ShopText.Words("cola")));
        Assert.False(ShopText.Has(chocolate, ShopText.Words("კოლა")));
        Assert.True(ShopText.Has(chocolate, ShopText.Words("choco")));
        Assert.True(ShopText.Has(ShopText.Join(ShopText.Words("jacket men")), ShopText.Words("jackets")));
        Assert.False(ShopText.Has(chocolate, ShopText.Words("chocolate milk")));
    }

    [Theory]
    [InlineData("საახალწლო ნაძვის ხე 9150-12 240 სმ", "საახალწლო ნაძვის ხე 9150-12 240 სმ")]
    [InlineData("Lenovo 6601133615A", "Lenovo 6601133615A")]
    [InlineData("რძე 4860008432342", "რძე 4860008432342")]
    [InlineData("iphone 599 12 34 56", "iphone [...]")]
    [InlineData("+995 599123456 დარეკეთ", "[...] დარეკეთ")]
    [InlineData("დარეკეთ/599123456", "დარეკეთ/[...]")]
    [InlineData("599-123-456", "[...]")]
    public void Only_mobile_numbers_go_out_of_the_titles_of_shops(string title, string clean) => Assert.Equal(clean, PhoneNumbers.RedactMobile(title));

    [Theory]
    [InlineData("კოკა კოლა", "Coca-Cola")]
    [InlineData("Coca Cola", "Coca-Cola")]
    [InlineData("პეპსი  კოლა", "Pepsi")]
    [InlineData("VERO MODA", "Vero Moda")]
    [InlineData("ნესკაფე", "Nescafe")]
    [InlineData("ჯაკობს", "Jacobs")]
    [InlineData("Marc Jacobs", "Marc Jacobs")]
    [InlineData("კიტ-კატი", "KitKat")]
    [InlineData("იფქლი", "Ipkli")]
    [InlineData("\"აზერსუდ\"", "azersud")]
    [InlineData("“egoo”", "egoo")]
    public void A_brand_has_one_name(string written, string name) => Assert.Equal(name, ShopBrands.Name(written), ignoreCase: true);

    [Fact]
    public void A_known_brand_is_found_in_a_title()
    {
        Assert.Equal("Soplis Nobati", ShopBrands.Find(ShopText.Words("რძე პასტერ 2.5% 930მლ ბთლ სოფ ნობათი")));
        Assert.Equal("RC Cola", ShopBrands.Find(ShopText.Words("გაზ.სასმელი /RC კოლა/0.5ლ პეტი")));
        Assert.Null(ShopBrands.Find(ShopText.Words("რძე 2,2% 1ლ")));
        Assert.Null(ShopBrands.Name(" - "));
    }

    [Theory]
    [InlineData("NO BRAND")]
    [InlineData("NON BRANDED")]
    [InlineData("PL")]
    public void Words_for_no_brand_are_no_brand(string written) => Assert.Null(ShopBrands.Name(written));

    [Fact]
    public void The_word_of_the_kind_is_no_brand()
    {
        Assert.Null(ShopBrands.Of("რძე", "რძე 2,2% 1ლ", ShopKinds.Get("milk")));
        Assert.Equal("Sante", ShopBrands.Of("Sante", "რძე 2,2% 1ლ", ShopKinds.Get("milk")));
        Assert.Equal("Pepsi", ShopBrands.Of("NO BRAND", "პეპსი 1ლ", ShopKinds.Get("cola")));
        Assert.Equal("LEGO", ShopBrands.Of("LEGO", "LEGO City Police Car 60312", ShopKinds.Get("toys"))); // it is a word for toys too
    }
}
