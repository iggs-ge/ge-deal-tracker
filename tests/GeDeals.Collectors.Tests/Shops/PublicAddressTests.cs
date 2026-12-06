using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

public class PublicAddressTests
{
    [Theory]
    [InlineData("https://2nabiji.ge/ge/product/milk", "https://2nabiji.ge/ge/product/milk")]
    [InlineData(" https://www.shop.com.ge/p?id=7#reviews ", "https://www.shop.com.ge/p?id=7")]
    [InlineData("https://shop.ge/sale/599-12-34-56", "https://shop.ge/sale/%5B...%5D")]
    public void A_shop(string text, string kept) => Assert.Equal(kept, PublicAddress.Clean(text));

    [Theory]
    [InlineData("http://shop.ge/")]
    [InlineData("https://shop.ge:8443/")]
    [InlineData("https://user:word@shop.ge/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://2130706433/")]
    [InlineData("https://0x7f.1/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://10.0.0.1/")]
    [InlineData("https://localhost/")]
    [InlineData("https://localhost./")]
    [InlineData("https://printer.local/")]
    [InlineData("https://router.home.arpa/")]
    [InlineData("https://a.test/")]
    [InlineData("https://intranet/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("shop.ge")]
    [InlineData("")]
    [InlineData(null)]
    public void Nothing_that_could_be_this_PC_or_the_network_at_home(string? text) => Assert.Null(PublicAddress.Parse(text));

    [Fact]
    public void No_endless_address() => Assert.Null(PublicAddress.Parse("https://shop.ge/" + new string('a', 500)));
}
