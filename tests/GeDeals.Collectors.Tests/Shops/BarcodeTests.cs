using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class BarcodeTests
{
    [Theory]
    [InlineData("4760087901466", "4760087901466")]
    [InlineData(" 4860008432342 ", "4860008432342")]
    [InlineData("90087011", "90087011")]
    [InlineData("036000291452", "0036000291452")] // 12 digits are 13 with a 0 in front
    public void A_real_one(string text, string code) => Assert.Equal(code, Barcode.Parse(text));

    [Theory]
    [InlineData("4760087901467")] // the check digit is wrong
    [InlineData("2102285000008")] // the shop gave it itself: cucumbers
    [InlineData("2200000451873")]
    [InlineData("212345678906")]
    [InlineData("0212345678906")]
    [InlineData("0000000000000")]
    [InlineData("48600879014")]
    [InlineData("FRZ0001AB")]
    [InlineData("")]
    [InlineData(null)]
    public void None(string? text) => Assert.Null(Barcode.Parse(text));
}
