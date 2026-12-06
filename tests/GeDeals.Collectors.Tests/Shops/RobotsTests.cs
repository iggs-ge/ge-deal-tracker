using GeDeals.Collectors.Http;

namespace GeDeals.Collectors.Tests.Shops;

public class RobotsTests
{
    private static Robots Parse(string text) => Robots.Parse(text, "PersonalPriceReader");

    [Theory]
    // The longest rule that fits wins, and Allow wins a draw.
    [InlineData("User-agent: *\nDisallow: /", "/ka", false)]
    [InlineData("User-agent: *\nDisallow: /\nAllow: /ka", "/ka/x", true)]
    [InlineData("User-agent: *\nAllow: /ka\nDisallow: /ka", "/ka/x", true)]
    [InlineData("User-agent: *\nAllow: /\nDisallow: /cart", "/cart/1", false)]
    [InlineData("User-agent: *\nDisallow:", "/ka", true)]
    [InlineData("", "/ka", true)]
    // Signs.
    [InlineData("User-agent: *\nDisallow: /*?", "/ka/products/x?page=2", false)]
    [InlineData("User-agent: *\nDisallow: /*?", "/ka/products/x", true)]
    [InlineData("User-agent: *\nDisallow: /*.pdf$", "/a.pdf", false)]
    [InlineData("User-agent: *\nDisallow: /*.pdf$", "/a.pdf?x=1", true)]
    [InlineData("User-agent: *\nDisallow: /a.b", "/aXb", true)]
    [InlineData("User-agent: *\nDisallow: ka/", "/ka/x", false)]
    // Georgian letters, in both forms.
    [InlineData("User-agent: *\nDisallow: /ka/ძებნა", "/ka/%E1%83%AB%E1%83%94%E1%83%91%E1%83%9C%E1%83%90/x", false)]
    [InlineData("User-agent: *\nDisallow: /ka/%e1%83%ab%e1%83%94%e1%83%91%e1%83%9c%e1%83%90", "/ka/ძებნა", false)]
    [InlineData("User-agent: *\nDisallow: /%7Ejoe", "/~joe/x", false)]
    [InlineData("User-agent: *\nDisallow: /a%2Fb", "/a/b", true)]
    // Groups. Ours counts instead of the one for everybody, and all groups with our name together.
    [InlineData("User-agent: GPTBot\nDisallow: /\n\nUser-agent: *\nAllow: /", "/ka", true)]
    [InlineData("User-agent: *\nAllow: /\n\nUser-agent: personalpricereader\nDisallow: /", "/ka", false)]
    [InlineData("User-agent: *\nDisallow: /\n\nUser-agent: PersonalPriceReader\nDisallow: /a\n\nUser-agent: PersonalPriceReader\nDisallow: /b", "/b", false)]
    [InlineData("User-agent: *\nDisallow: /\n\nUser-agent: PersonalPriceReader\nDisallow: /a", "/c", true)]
    [InlineData("User-agent: *\nDisallow: /\n\nUser-agent: PersonalPriceReader/1.0\nDisallow: /a", "/c", true)]
    [InlineData("User-agent: *\nDisallow: /\n\nUser-agent: Reader\nUser-agent: Price\nAllow: /", "/c", false)] // a part of our name is somebody else
    [InlineData("User-agent: GPTBot\nUser-agent: *\nDisallow: /x", "/x", false)]
    // Other lines, notes and endings.
    [InlineData("﻿User-Agent: * # all\r\nContent-Signal: search=yes, ai-train=no\r\nDISALLOW: /x # not this\r\nSitemap: https://a.example/s.xml", "/x/1", false)]
    // As they stand at real shops (docs/research/shops.md).
    [InlineData("User-agent: *\nDisallow: /*?order=\nDisallow: /*&order=\nDisallow: /*?n=\nDisallow: /modules/", "/ka/22-%E1%83%A5?%E1%83%A4=1&page=2", true)]
    [InlineData("User-agent: *\nDisallow: /*?order=\nDisallow: /*&order=", "/ka/22-x?page=2&order=price", false)]
    [InlineData("User-agent: *\nAllow: /ge/\nAllow: /en/\nDisallow: /ru/\nDisallow: /ge/search", "/ge/category/kola", true)]
    [InlineData("User-agent: *\nAllow: /ge/\nDisallow: /ru/", "/ru/category/kola", false)]
    public void Says_what_is_allowed(string text, string path, bool allowed) => Assert.Equal(allowed, Parse(text).Allows(path));

    [Fact]
    public void Reads_the_pause()
    {
        Assert.Null(Parse("User-agent: *\nDisallow: /x").CrawlDelay);
        Assert.Equal(10, Parse("User-agent: GPTBot\nCrawl-delay: 99\nUser-agent: *\nCrawl-delay: 10").CrawlDelay);
        Assert.Equal(2.5m, Parse("User-agent: *\nCrawl-delay: 2.5").CrawlDelay);
        Assert.Null(Parse("User-agent: *\nCrawl-delay: soon").CrawlDelay);
    }
}
