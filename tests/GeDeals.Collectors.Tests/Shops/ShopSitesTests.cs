using System.Globalization;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>Each row of shop-sites.json with the cut answers of 4 December 2026 in Fixtures/sites, and what it must read from them in Fixtures/sites/expected.txt.</summary>
public class ShopSitesTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sites");

    private static ShopSystemConnector Site(string code) => new(ShopSites.Find(code)!);

    /// <summary>Many samples are only the list of goods, without the page around it.</summary>
    internal static string PageOf(ShopRow row, string sample)
    {
        if (row.Data is null or "json" || sample.TrimStart()[0] is not ('[' or '{'))
            return sample;
        var name = (row.Goods ?? "").Split('|', '.')[^1];
        var parsed = JsonNode.Parse(sample)!;
        var list = parsed as JsonArray ?? (parsed["products"] ?? parsed["items"] ?? parsed["list"] ?? parsed["parts"] ?? parsed["productsWithMetaData"]?["list"])!.AsArray();
        var goods = list.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        return row.Data switch
        {
            "flight" => $"<script>self.__next_f.push([1,{JsonSerializer.Serialize($"1:{{\"menu\":[],\"{name}\":")}])</script><script>self.__next_f.push([1,{JsonSerializer.Serialize(goods + "}")}])</script>",
            "text" => row.SourceCode == "newparts.ge" ? $"window.NPARTS={goods};" : $"<script type=\"application/json\">{{\"list\":{goods},\"totalCount\":{list.Count}}}</script>",
            "next" => $"<script id=\"__NEXT_DATA__\" type=\"application/json\">{Nested(row.Goods!, goods)}</script>",
            "csv" => Csv(list),
            var selector => $"<script type=\"application/json\" id=\"{selector![1..]}\">{WebUtility.HtmlEncode(goods)}</script>",
        };
    }

    private static string Nested(string path, string goods) => path.Split('.').Reverse().Aggregate(goods, (inner, name) => $"{{\"{name}\":{inner}}}");

    private static string Csv(JsonArray rows)
    {
        var names = rows[0]!.AsObject().Select(p => p.Key).ToList();
        return string.Join("\n", rows.Select(r => string.Join(",", names.Select(n => $"\"{r![n]?.ToString().Replace("\"", "\"\"")}\""))).Prepend(string.Join(",", names)));
    }

    internal static ShopPage Read(string code, string file, string? key = null)
    {
        var site = Site(code);
        var list = site.Lists.First(l => key is null ? l.Key != "variants" : l.Key == key);
        return site.Read(list, list.FirstPage, new SiteAnswer(HttpStatusCode.OK, PageOf(site.Row, File.ReadAllText(Path.Combine(Folder, code, file)))));
    }

    public static TheoryData<string> Codes => [.. ShopSites.All.Select(r => r.SourceCode)];

    [Theory]
    [MemberData(nameof(Codes))]
    public void Reads_its_sample(string code)
    {
        var expected = File.ReadAllText(Path.Combine(Folder, "expected.txt")).ReplaceLineEndings("\n").Split("\n\n").SingleOrDefault(b => b.StartsWith($"# {code}\n", StringComparison.Ordinal));

        Assert.Equal(expected?.Trim(), Show(code).Trim());
    }

    internal static string Show(string code)
    {
        var text = $"# {code}\n";
        foreach (var file in Directory.GetFiles(Path.Combine(Folder, code)).Order(StringComparer.Ordinal))
        {
            var key = file.Contains("variation", StringComparison.Ordinal) ? "variants" : file.EndsWith("items-cut.json", StringComparison.Ordinal) ? "wp-json/ss/v1/items" : file.Contains("outlet", StringComparison.Ordinal) ? null : null;
            if (key == "variants" && Site(code).Lists.All(l => l.Key != key))
                continue;
            var page = Read(code, Path.GetFileName(file), key);
            text += $"{Path.GetFileName(file)}: {page.Cards} cards, {page.Drafts.Count} goods, {page.Skipped} not read\n";
            foreach (var d in page.Drafts)
                text += string.Create(CultureInfo.InvariantCulture, $"{d.ExternalId} | {d.Title} | {(d.PriceFrom ? "from " : "")}{d.Price:0.####} {d.Currency}{(d.PriceFor == PriceFor.Piece ? "" : " " + d.PriceFor)} | {d.OldPrice:0.####} | {d.Stock}{(d.StockCount is { } n ? " " + n : "")} | {d.Condition} | {d.Brand} | {d.MakerCode}{d.Barcode} | {d.SiteKind} | {Uri.UnescapeDataString(d.Url ?? "")}\n");
        }
        return text;
    }

    /// <summary>Started by hand after a change of the rows: writes what they read, for a person to compare.</summary>
    [Fact]
    public void Write_expected()
    {
        if (Environment.GetEnvironmentVariable("SITES_EXPECTED") is not { } file)
            return;
        File.WriteAllText(file, string.Join("\n", ShopSites.All.Select(r =>
        {
            try { return Show(r.SourceCode); }
            catch (Exception e) when (e is not OutOfMemoryException) { return $"# {r.SourceCode}\nERROR {e.GetType().Name} {e.Message}\n"; }
        })));
    }

    /// <summary>The addresses are those of the records. A link to a thing is no list.</summary>
    [Theory]
    [InlineData("itworks.ge", "/list/processors", "/view/processors/6074", "processors")]
    [InlineData("ultra.ge", "https://ultra.ge/კომპიუტერის_ნაწილები/კვების_ბლოკები", "https://ultra.ge/ქულერი:_Intel_Box_Cooler_Socket_LGA_1150_-_1151", "კომპიუტერის_ნაწილები/კვების_ბლოკები")]
    [InlineData("iptech.ge", "https://iptech.ge/ka/video-usafrtxoeba-c-110/ip-kamera-c-114/", "https://iptech.ge/ka/video-usafrtxoeba-c-110/ip-kamera-c-114/sida-kamera-tp-link-vigi-c4404mm-p-4918", "video-usafrtxoeba-c-110/ip-kamera-c-114")]
    [InlineData("shopmania.ge", "https://shopmania.ge/ka/teqnika/", "https://shopmania.ge/ka/teqnika/349-saiuveliro-oqros-saswori.html", "teqnika")]
    [InlineData("kontakt.ge", "https://kontakt.ge/mobilurebi-da-aksesuarebi/mobiluri-telefonebi", "https://kontakt.ge/sareckhi-manqana-electrolux-ews6406be", "mobilurebi-da-aksesuarebi/mobiluri-telefonebi")]
    [InlineData("gn.ge", "/product-category/pizza-ovens/", "/product/hep-2d/", "pizza-ovens")]
    public void Learns_the_lists_of_a_shop_from_its_menu(string code, string list, string thing, string expected)
    {
        var site = Site(code);
        var page = site.Read(site.Lists.Single(l => l.Partial), 1, new SiteAnswer(HttpStatusCode.OK, $"<a href=\"{list}\">List</a><a href=\"{thing}\">Thing</a>"));
        Assert.Equal([expected], page.NewLists.Select(l => l.Key));
    }

    /// <summary>The key of a list, the category of the site, the title. The titles of cosmetics, topautoparts and yourcarparts are from the samples.</summary>
    [Theory]
    [InlineData("cosmetics.ge", "kerastase", "DENSIFIQUE BAIN DENSITE уплотняющий шампунь-ванна для увеличения густоты волос, 250 мл", "shampoo")]
    [InlineData("cosmetics.ge", "kerastase", "DENSIFIQUE Capil Homme средство для увеличения густоты волос, 30Х6 мл", "hair-care")]
    [InlineData("cosmetics.ge", "kerastase", "DENSIFIQUE Densité Уплотняющее молочко для истончающихся/тонких волос, 150 мл", "hair-care")]
    [InlineData("cosmetics.ge", "Food-For-Soft", "Matrix Food For Soft маска 500 мл", "body-care")]
    [InlineData("ispace.ge", "accessories", "Belkin BoostCharge", "phone-accessories")]
    [InlineData("acoustic.ge", "accessories", "Ernie Ball 4001", "guitar-accessories")]
    [InlineData("topautoparts.ge", "FRONT BUMPER BODY KIT F SPORT", "წინა ბამპერის კომპლექტი F-SPORT RX350/450H 2023-ON", "body-parts")]
    [InlineData("yourcarparts.ge", "engine", "აალების სანთელი, სვეჩი - Ford Aerostar, Contour, Crown Victoria, E-150 Econoline და სხვ. 1992-2001", "engine-parts")]
    [InlineData("newparts.ge", "გვერდითი სარკე", "სარკე", "body-parts")]
    [InlineData("otogeorgia.ge", "Oil", "Motor Oil Rolf 5W – 40", "engine-oil")]
    [InlineData("leadercompany.ge", "ბავშვის ტანსაცმელი", "რომპერი 1/3 თვე", "kids-clothes")] // more than its main groups
    public void Finds_the_kind_by_the_row(string code, string category, string title, string kind)
    {
        var lists = Site(code).Lists;
        Assert.Equal(kind, ShopKinds.Of(code, category, title, (lists.FirstOrDefault(l => l.Key == category) ?? lists[0]).Kind).Code);
    }

    /// <summary>A price is current for 7 days. The numbers of pages are the highest of the records.</summary>
    [Theory]
    [InlineData("itworks.ge", 300, 6)]
    [InlineData("ultra.ge", 200, 6)]
    [InlineData("gn.ge", 600, 6)] // not known
    [InlineData("bodybuilding.ge", 40, 6)] // 390 goods on one page, and lists with 25 pages and more
    public void A_round_ends_in_time_and_begins_not_too_often(string code, int pages, int days)
    {
        var row = ShopSites.Find(code)!;
        Assert.True(row.PagesADay * ShopPlan.LongestRound >= pages);
        Assert.All(Site(code).Lists, l => Assert.Equal(days, l.EveryDays));
    }

    /// <summary>Nobody saw a category with hundreds of goods, so a missing one is not gone.</summary>
    [Fact]
    public void Lists_of_happyday_are_not_known_to_be_whole()
    {
        var site = Site("happyday.ge");
        Assert.All(site.Lists.Append(site.LearnedList("leqoebi", null)), l => Assert.True(l.Partial));
    }

    /// <summary>The sample has no reduced thing. The record names the mark of the old price, its place among the others is made up.</summary>
    [Theory]
    [InlineData("<span class=\"text-lg\">0.45₾</span><span class=\"text-sm text-muted line-through\">0.60₾</span><span class=\"text-xs text-muted\">/ მ</span>")]
    [InlineData("<span class=\"line-through\">0.60₾</span><span class=\"text-lg\">0.45₾</span><span class=\"text-xs text-muted\">/ მ</span>")]
    public void An_old_price_of_enex_does_not_hide_the_unit(string prices)
    {
        var site = Site("enex.ge");
        var page = site.Read(site.Lists[0], 1, new SiteAnswer(HttpStatusCode.OK, $"<a class=\"card\" href=\"/product/gofra\"><h3>გოფრირებული მილი 16 მმ</h3>{prices}</a>"));
        var draft = Assert.Single(page.Drafts);
        Assert.Equal((0.45m, 0.6m, PriceFor.NotSaid), (draft.Price, draft.OldPrice!.Value, draft.PriceFor));
    }

    [Fact]
    public void All_rows_can_be_used()
    {
        Assert.Empty(ShopSites.Broken);
        Assert.Equal(252, ShopSites.All.Count);
        Assert.Equal(217, ShopSites.All.Count(r => r.Off is null));
    }
}
