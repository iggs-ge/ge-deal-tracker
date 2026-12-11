using System.Net;
using System.Text.RegularExpressions;
using GeDeals.Collectors.Http;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>
/// The reading fixes of 0.13 (docs/research/reading-check-2026-12-08.md), each with a cut of the page that the app kept when it failed (Fixtures/reading).
/// No seller data is in them: these are pages of shops.
/// </summary>
public class ReadingFixTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Fixtures", "reading");

    private static ShopSystemConnector Site(string code) => new(ShopSites.Find(code)!);

    private static ShopPage Read(string code, string file, string key)
    {
        var site = Site(code);
        var list = site.Lists.Single(l => l.Key == key);
        return site.Read(list, list.FirstPage, new SiteAnswer(HttpStatusCode.OK, File.ReadAllText(Path.Combine(Folder, file))));
    }

    /// <summary>The home page links its lists with the whole address now, not with a path in quotes.</summary>
    [Fact]
    public void Zoommer_learns_its_lists_from_whole_addresses_and_not_from_goods()
    {
        var page = Read("zoommer.ge", "zoommer-home.cut.html", "");

        Assert.Empty(page.Drafts);
        Assert.Equal(["mobiluri-telefonebi-c855", "planshetebi-c877", "smart-saatebi-c873", "leptopis-brendebi-c717"], page.NewLists.Select(l => l.Key));
    }

    /// <summary>The Next.js page holds each thing in an object of its own after "product", with no list around them.</summary>
    [Fact]
    public void Gtlpalace_reads_goods_that_stand_each_in_an_object_of_its_own()
    {
        var page = Read("gtlpalace.ge", "gtlpalace-objects.cut.html", "all");

        Assert.Equal(3, page.Cards);
        Assert.Equal(0, page.Skipped);
        var first = page.Drafts[0];
        Assert.Equal(("33839", "სამზარეულოს ონკანი ორ რეჟიმიანი შემრევი (YZ4008)", 43m, ShopMoney.Gel), (first.ExternalId, first.Title, first.Price, first.Currency));
        Assert.Equal("https://gtlpalace.ge/product/samzareulos-onkani-or-rezhimiani-shemrevi-yz4008/", first.Url);
        Assert.Equal(["33839", "33838", "33837"], page.Drafts.Select(d => d.ExternalId));
    }

    /// <summary>The cards of the home page have no data-product-id; the number stands at the end of the link on every page.
    /// Most cards have no title attribute either: the name is only the text of the link.</summary>
    [Fact]
    public void Itworks_takes_the_number_of_a_thing_from_its_link()
    {
        var page = Read("itworks.ge", "itworks-home.cut.html", "all");

        Assert.Equal((4, 0), (page.Cards, page.Skipped));
        Assert.Equal(["7508"], page.Drafts.Take(1).Select(d => d.ExternalId));
        Assert.All(page.Drafts, d => Assert.EndsWith("/" + d.ExternalId, d.Url));
        Assert.Equal(4, page.Drafts.Count);
        Assert.Equal(6640m, page.Drafts[0].Price);
        Assert.Equal(("8049", "ვიდეობარათი: MSI RTX 5060 Ventus 2X V1 8GB", 1699m), (page.Drafts[3].ExternalId, page.Drafts[3].Title, page.Drafts[3].Price));
        Assert.Equal(["computers", "PCComplect", "consoles"], page.NewLists.Select(l => l.Key));
    }

    /// <summary>The laptop and tablet lists have cards of another class ("ap-card"), with the maker in their own field.</summary>
    [Fact]
    public void Usmobi_reads_its_laptop_and_tablet_lists()
    {
        var page = Read("usmobi.ge", "usmobi-laptop.cut.html", "laptop");

        Assert.Equal((2, 0), (page.Drafts.Count, page.Skipped));
        var first = page.Drafts[0];
        Assert.Equal(("microsoft-surface-laptop-4", "Microsoft Surface Laptop 4", 890m, true), (first.ExternalId, first.Title, first.Price, first.PriceFrom));
        Assert.Equal((ShopCondition.Used, "Microsoft", "laptop"), (first.Condition, first.Brand, first.SiteKind));
        Assert.Equal(("lenovo-ideapad-flex-5", 1395m, "Lenovo"), (page.Drafts[1].ExternalId, page.Drafts[1].Price, page.Drafts[1].Brand));
    }

    /// <summary>A list that says itself that it is empty is an empty category, not a changed page.</summary>
    [Theory]
    [InlineData("megamart.ge", "megamart-empty.cut.html", "baghi")] // cs-cart: .ty-no-items
    [InlineData("gamatech.ge", "gamatech-empty.cut.html", "მონიტორები")] // "items":[] and "total":0
    [InlineData("shop.glimtrex.ge", "glimtrex-empty.cut.html", "parketi")] // Shopware: a listing of 0 pages
    public void An_explicit_empty_list_is_an_empty_category(string code, string file, string key)
    {
        var page = Read(code, file, key);

        Assert.Equal((0, 0, false, true), (page.Drafts.Count, page.Seen, page.HasNext, page.Empty));
    }

    /// <summary>Without the sign of an empty list, a page without cards is still a changed page.</summary>
    [Theory]
    [InlineData("megamart.ge", "baghi", "<html><body><div id=\"pagination_contents\"></div></body></html>")]
    [InlineData("gamatech.ge", "მონიტორები", "<script>self.__next_f.push([1,\"1:{\\\"menu\\\":[]}\"])</script>")]
    [InlineData("shop.glimtrex.ge", "parketi", "<html><body><div class=\"listing\" data-pages=\"3\"></div></body></html>")]
    [InlineData("dekor.ge", "all", "[]")] // woo: the whole shop in one list, and no count that says 0
    [InlineData("adashop.ge", "all", "<script>self.__next_f.push([1,\"1:{\\\"products\\\":[]}\"])</script>")] // an empty list of that name, as in a menu
    public void A_page_without_cards_and_without_that_sign_is_still_a_changed_page(string code, string key, string body)
    {
        var site = Site(code);
        var list = site.Lists.Single(l => l.Key == key);
        Assert.ThrowsAny<FormatException>(() => site.Read(list, list.FirstPage, new SiteAnswer(HttpStatusCode.OK, body)));
    }

    /// <summary>The fashion list of liloshop names only its parts and has no goods of its own: the parts are its lists now.</summary>
    [Fact]
    public void Liloshop_reads_the_parts_of_its_fashion_list()
    {
        var parts = Regex.Matches(File.ReadAllText(Path.Combine(Folder, "liloshop-fashion.cut.html")), "href=\"https://liloshop\\.ge/([^\"]+)/\"").Select(m => m.Groups[1].Value).ToList();
        var keys = Site("liloshop.ge").Lists.Select(l => l.Key).ToList();

        Assert.Equal(5, parts.Count);
        Assert.All(parts, p => Assert.Contains(p, keys));
        Assert.DoesNotContain("tansacmeli-fexsacmeli-aqsesuarebi", keys);
        Assert.Equal("/tansacmeli-fexsacmeli-aqsesuarebi/tansacmeli/?items_per_page=128", Site("liloshop.ge").PathOf(Site("liloshop.ge").Lists.Single(l => l.Key == parts[0]), 1));
    }
}
