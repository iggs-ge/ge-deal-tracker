using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using GeDeals.Collectors.Http;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>Cards of an HTML page.</summary>
internal static class HtmlGoods
{
    private static readonly HtmlParser Parser = new();

    public static HtmlPage Page(string body) => new(Parser.ParseDocument(body));

    /// <summary>A price inside a text with tags, as WooCommerce writes it: the one that counts stands in "ins", the old one in "del".</summary>
    public static Money? MoneyIn(string html, int? decimals)
    {
        var body = Parser.ParseDocument(html).Body!;
        var from = body.QuerySelector("ins") ?? body;
        foreach (var old in from.QuerySelectorAll("del, .screen-reader-text").ToList())
            old.Remove();
        return Money.Parse(HtmlCard.PriceText(from), decimals);
    }

    internal sealed class HtmlPage(IDocument document)
    {
        public IReadOnlyList<ShopCard> Cards(string selector) => [.. document.QuerySelectorAll(selector).Select(e => new HtmlCard(e))];
        public ShopCard All { get; } = new HtmlCard(document.DocumentElement);
        public IEnumerable<string> Links => document.QuerySelectorAll("a[href], link[rel=next]").Select(a => a.GetAttribute("href") ?? "");
    }
}

/// <summary>Goods as JSON: the answer itself, or data inside of a page.</summary>
internal static partial class JsonGoods
{
    /// <returns>The goods, and the place in which the total stands.</returns>
    public static (IReadOnlyList<JsonElement> Goods, JsonElement Root) Read(ShopRow row, string body)
    {
        if (row.Data == "csv")
            return (Csv(body), default);
        if (row.Data is "text" or "flight")
            return Longest(row, row.Data == "flight" ? Joined(body) : body);
        var text = row.Data switch
        {
            // Some shops write a warning of their server before it.
            "json" => body.TrimStart() is ['[' or '{', ..] || body.IndexOf("[{", StringComparison.Ordinal) is not (> 0 and var begin) ? body : body[begin..],
            "next" => Script(body, "#__NEXT_DATA__"),
            // Some write the signs of the data as those of a page.
            var selector => Script(body, selector!) is var data && !data.Contains('"') ? WebUtility.HtmlDecode(data) : data,
        };
        var root = JsonDocument.Parse(text).RootElement;
        // Some shops answer with an object of rows in place of a list.
        var goods = row.Goods is null ? root : JsonCard.At(root, row.Goods);
        return (goods switch
        {
            { ValueKind: JsonValueKind.Array } list => [.. list.EnumerateArray()],
            { ValueKind: JsonValueKind.Object } rows when rows.EnumerateObject().All(r => r.Value.ValueKind == JsonValueKind.Object) => [.. rows.EnumerateObject().Select(r => r.Value)],
            _ => throw new FormatException("The goods are not where they were."),
        }, root);
    }

    private static string Script(string body, string selector) =>
        new HtmlParser().ParseDocument(body).QuerySelector(selector)?.TextContent is { Length: > 0 } text ? text : throw new FormatException($"The page has no {selector}.");

    /// <summary>The same name stands before several lists: the menu, what is new, the goods. The longest one whose rows have a number, a title and a price is it.</summary>
    private static (IReadOnlyList<JsonElement>, JsonElement) Longest(ShopRow row, string text)
    {
        IReadOnlyList<JsonElement> best = [];
        var known = false;
        foreach (Match name in Regex.Matches(text, $"""(?:"(?:{row.Goods})"\s*:|\b(?:{row.Goods})\s*=)\s*(?=\[)"""))
            if (Value(text, name.Index + name.Length) is { ValueKind: JsonValueKind.Array } list)
            {
                known |= list.GetArrayLength() == 0;
                if (list.GetArrayLength() > best.Count && new JsonCard(list[0]) is var first && first.Text(row.Id) is not null && first.Text(row.Title) is not null)
                    best = [.. list.EnumerateArray()];
            }
        if (best.Count == 0 && !known)
            best = Each(row, text);
        return best.Count > 0 || known ? (best, default) : throw new FormatException("The goods are not where they were.");
    }

    /// <summary>No list: each thing stands in an object of its own after the name, as "product":{"id":…} of gtlpalace.ge. Those with a number and a title, each once.</summary>
    private static List<JsonElement> Each(ShopRow row, string text) =>
        [.. Regex.Matches(text, $$"""(?:"(?:{{row.Goods}})"\s*:)\s*(?=\{)""")
            .Select(name => Value(text, name.Index + name.Length))
            .OfType<JsonElement>()
            .Where(o => o.ValueKind == JsonValueKind.Object && new JsonCard(o) is var card && card.Text(row.Id) is not null && card.Text(row.Title) is not null)
            .DistinctBy(o => new JsonCard(o).Text(row.Id))];

    private static JsonElement? Value(string text, int from)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text[from..]));
        try
        {
            return JsonDocument.TryParseValue(ref reader, out var value) ? value.RootElement : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Next.js sends the data of a page in parts, each a text in JSON.</summary>
    private static string Joined(string body) =>
        string.Concat(Flight().Matches(body).Select(m => JsonSerializer.Deserialize<string>(m.Groups[1].Value)));

    private static List<JsonElement> Csv(string body)
    {
        var rows = new List<List<string>> { new() };
        var (cell, quoted) = (new StringBuilder(), false);
        void Add()
        {
            rows[^1].Add(cell.ToString());
            cell.Clear();
        }
        for (var i = 0; i < body.Length; i++)
            if (body[i] == '"')
            {
                if (quoted && i + 1 < body.Length && body[i + 1] == '"')
                    cell.Append(body[i++]);
                else
                    quoted = !quoted;
            }
            else if (!quoted && body[i] == ',')
                Add();
            else if (!quoted && body[i] == '\n')
            {
                Add();
                rows.Add([]);
            }
            else if (body[i] is not '\r' and not '﻿')
                cell.Append(body[i]);
        Add();
        var names = rows[0];
        return rows.Count < 2 ? throw new FormatException("The file has no rows.")
            : [.. rows.Skip(1).Where(r => r.Count == names.Count).Select(r => JsonSerializer.SerializeToElement(names.Zip(r).DistinctBy(x => x.First).ToDictionary(x => x.First.Trim(), x => x.Second)))];
    }

    [GeneratedRegex("""self\.__next_f\.push\(\[1,("(?:[^"\\]|\\.)*")\]\)""", RegexOptions.Singleline)]
    private static partial Regex Flight();
}

/// <summary>Reads a shop by its row. Nothing here knows a single shop (docs/PLAN_MARKET.md, section 3.2).</summary>
internal sealed class ShopSystemConnector : IShopConnector
{
    /// <summary>Counts of pages are a day old, and shops grow.</summary>
    private const int MoreThanKnown = 2, PagesWithoutCount = 400;

    private static readonly string[] BrandNames = ["brand", "brands", "pa_brand", "pa_brands", "ბრენდი", "ბრენდები", "მწარმოებელი", "бренд", "производитель"];
    private static readonly string[] BarcodeNames = ["ean", "ean/upc", "upc", "gtin", "barcode", "შტრიხკოდი", "შტრიხ-კოდი", "штрихкод"];

    private readonly Dictionary<string, (ShopRowList List, string? Part)> _lists = [];

    public ShopSystemConnector(ShopRow row)
    {
        Row = row;
        var lists = new List<ShopList>();
        foreach (var list in row.Lists!)
            foreach (var (part, kind) in list.In ?? new Dictionary<string, string?> { [""] = null })
            {
                var key = part.Length > 0 ? part : list.Variants ? "variants" : lists.Count == 0 ? "all" : list.Path.Split('?')[0].Trim('/');
                var last = !IsPaged(list) ? list.From : list.Last ?? (row.Pages is { } pages && row.Lists.Length == 1 && list.In is null ? list.From - 1 + pages * MoreThanKnown + 5 : PagesWithoutCount);
                _lists.Add(key, (list, part.Length > 0 ? part : null));
                // Parents come first: without them nobody knows whose variants cost different amounts.
                lists.Add(new(key, kind ?? list.Kind ?? row.Kind, (row.Off is null ? 100 : 200) + lists.Count, last, list.From, EveryDays: list.Every ?? row.EveryDays, Partial: list.Partial));
            }
        Lists = lists;
    }

    public ShopRow Row { get; }

    public string SourceCode => Row.SourceCode;

    public IReadOnlyList<ShopList> Lists { get; }

    public bool Learns => Row.Learn is not null;

    public string PathOf(ShopList list, int page)
    {
        var (from, part) = ListOf(list);
        var path = page == from.From && from.First is not null ? from.First
            : page == 1 ? from.Path.Replace("/page/{n}/", "/").Replace("page-{n}/", "") : from.Path;
        return path.Replace("{n}", page.ToString(CultureInfo.InvariantCulture)).Replace("{start}", ((page - 1) * (Row.Size ?? 0)).ToString(CultureInfo.InvariantCulture)).Replace("{c}", part);
    }

    public ShopList LearnedList(string key, string? kind) => new(key, kind ?? Row.Kind, 300, IsPaged(Row.Lists![0]) ? PagesWithoutCount : 1, EveryDays: Row.EveryDays, Partial: Row.Lists[0].Partial);

    private static bool IsPaged(ShopRowList list) => list.Path.Contains("{n}") || list.Path.Contains("{start}");

    private (ShopRowList List, string? Part) ListOf(ShopList list) => _lists.TryGetValue(list.Key, out var known) ? known : (Row.Lists![0], list.Key);

    public ShopPage Read(ShopList list, int page, string body) => Read(list, page, new SiteAnswer(HttpStatusCode.OK, body));

    public ShopPage Read(ShopList list, int page, SiteAnswer answer)
    {
        var (from, part) = ListOf(list);
        IReadOnlyList<ShopCard> cards;
        int? total = null, last = null;
        bool? more = null;
        IReadOnlyList<ShopList> learned = [];
        bool empty;
        if (Row.Card is not null)
        {
            var html = HtmlGoods.Page(answer.Page);
            cards = html.Cards(Row.Card);
            total = Number(html.All.Text(Row.Total));
            var links = html.Links.ToList();
            last = HighestPage(from, part, links);
            more = Row.Next is not null ? html.All.Has(Row.Next) : last is null ? null : last > page;
            learned = Learned(links);
            empty = html.All.Has(Row.Empty);
        }
        else
        {
            if (Learns)
                learned = Learned(Regex.Matches(answer.Page, Row.Learn!).Select(m => m.Value));
            // A page that has only the names of the lists.
            if (from.Partial && part is null && learned.Count > 0)
                return new([]) { NewLists = learned };
            var (goods, root) = JsonGoods.Read(Row, answer.Page);
            cards = [.. goods.Select(g => new JsonCard(g))];
            total = Row.Total is null ? null : root.ValueKind == JsonValueKind.Undefined ? TotalIn(answer.Page) : Number(new JsonCard(root).Text(Row.Total));
            // The list of goods is there and empty, and the site counts its goods and says 0. Without a count an empty list can be a broken page.
            empty = Row.Total is not null && total == 0;
        }
        // A list that says itself that it is empty is an empty category, not a changed page (docs/research/reading-check-2026-12-08.md).
        if (cards.Count == 0 && page == list.FirstPage && learned.Count == 0 && !empty)
            throw new FormatException("The page has no cards.");
        var (drafts, skipped) = Drafts(cards, from, part);
        var pages = answer.Pages ?? (total is { } t && Row.Size is { } size ? (t + size - 1) / size : null);
        var paged = IsPaged(from);
        pages += Math.Min(0, from.From - 1); // a list that begins at 0 ends one earlier, one that begins at 5 has as many pages as before
        var next = paged && (pages is not null ? page < pages : more ?? (cards.Count > 0 && (Row.Size is null || cards.Count >= Row.Size)));
        return new(drafts, next, paged ? pages : 1, skipped)
        {
            NewLists = learned, Goods = answer.Goods ?? total, Cards = cards.Count, Empty = empty && cards.Count == 0 && page == list.FirstPage,
            Cut = !paged && total > cards.Count, // its number of pages is too low now
        };
    }

    /// <summary>The address of the list is the pattern, so a link to another list of the page does not count.</summary>
    private static int? HighestPage(ShopRowList list, string? part, List<string> links)
    {
        var at = list.Path.IndexOf("{n}", StringComparison.Ordinal);
        if (at < 0)
            return null;
        var before = list.Path[..at];
        var name = before[(before.LastIndexOfAny(['/', '?', '&']) + 1)..]; // "page=", "page-", or nothing behind "/page/"
        var pattern = name.Contains('=') ? $@"[?&]{Regex.Escape(name)}(\d{{1,4}})(?!\d)"
            : name.Length > 0 ? $@"/{Regex.Escape(name)}(\d{{1,4}})(?!\d)"
            : $@"{Regex.Escape(before[(before.TrimEnd('/').LastIndexOf('/') + 1)..].Replace("{c}", part))}(\d{{1,4}})(?!\d)";
        return links.Select(l => Regex.Match(WebUtility.HtmlDecode(Uri.UnescapeDataString(l)), pattern)).Where(m => m.Success).Select(m => (int?)int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Max();
    }

    private List<ShopList> Learned(IEnumerable<string> texts) => Row.Learn is null ? [] :
        [.. texts.Select(t => Regex.Match(t, Row.Learn)).Where(m => m.Success).Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).Distinct().Select(key => LearnedList(key, null))];

    private static int? Number(string? text) => text is null ? null : int.TryParse(Regex.Replace(text, @"\D", ""), CultureInfo.InvariantCulture, out var number) ? number : null;

    private int? TotalIn(string body) =>
        Regex.Matches(body, $"""\\?"{Regex.Escape(Row.Total!)}\\?"\s*:\s*(\d+)""").Select(m => (int?)int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Max();

    internal (IReadOnlyList<ShopDraft> Drafts, int Skipped) Drafts(IReadOnlyList<ShopCard> cards, ShopRowList list, string? part)
    {
        var (drafts, skipped) = (new List<ShopDraft>(), 0);
        foreach (var card in cards)
            try
            {
                var (draft, dropped) = ToDraft(card, list, part);
                if (draft is not null)
                    drafts.Add(draft);
                else if (!dropped)
                    skipped++;
            }
            catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException or OverflowException or RegexMatchTimeoutException)
            {
                skipped++;
            }
        return ([.. drafts.DistinctBy(d => d.ExternalId)], skipped);
    }

    private (ShopDraft? Draft, bool Dropped) ToDraft(ShopCard card, ShopRowList list, string? part)
    {
        var parent = list.Variants ? card.Text("parent") : null;
        if (card.Text(Row.Id) is not { } id || (parent is null ? card.Text(Row.Title) : card.Text("variation =~ ^[^:]*: (.+)$ ?? variation")) is not { } title)
            return (null, Row.Drop is not null && card.Text(Row.Id) is not null && Regex.IsMatch("", Row.Drop)); // "^$": this shop has goods without a name
        var link = LinkOf(card);
        var categories = card.Text(Row.Category?.Replace(".0.", ".*."));
        if ((Row.Drop is not null && new[] { title, link, categories }.Any(t => t is not null && Regex.IsMatch(t, Row.Drop, RegexOptions.IgnoreCase)))
            || (Row.Keep is not null && !Regex.IsMatch(categories ?? "", Row.Keep, RegexOptions.IgnoreCase)))
            return (null, true);
        var category = card.Text(Row.Category) ?? part;
        var attributes = Row.Attributes is null ? new Dictionary<string, string>() : card.Attributes(Row.Attributes);
        var (code, barcode) = (CodeOf(card), attributes.Where(a => BarcodeNames.Contains(Regex.Replace(a.Key, @"\s", "").ToLowerInvariant())).Select(a => a.Value).FirstOrDefault());
        var (price, old) = Prices(card);
        var sellsAds = (list.Condition ?? Row.Condition) is ShopRowCondition.Ad or ShopRowCondition.Auction;
        var unit = Money.UnitOf(card.Text(Row.Unit)) ?? price?.For
            ?? Row.Units?.Where(u => category?.Contains(u.Key, StringComparison.OrdinalIgnoreCase) == true).Select(u => (PriceFor?)u.Value).FirstOrDefault()
            ?? (Money.NeedsUnit(title, category) ? PriceFor.NotSaid : PriceFor.Piece);
        var brand = card.Text(Row.Brand) ?? attributes.Where(a => BrandNames.Contains(a.Key.Trim().ToLowerInvariant())).Select(a => a.Value).FirstOrDefault() ?? Row.Code?.Brand;
        return (new(id, title, price?.Amount ?? 0, unit)
        {
            ShopName = Row.SourceCode, Url = link, OldPrice = old, Currency = price?.Currency ?? ShopMoney.Gel, PriceFrom = price?.From == true, VariantOf = parent,
            SiteKind = category, Brand = brand is { Length: <= 60 } ? brand : null, Attributes = attributes,
            // In the field for the code of the maker some shops write the barcode.
            MakerCode = Row.Code?.Is == ShopCodeKind.Maker && !IsBarcode(code) ? code : null, Barcode = Row.Code?.Is is ShopCodeKind.Barcode or ShopCodeKind.Isbn || (Row.Code?.Is == ShopCodeKind.Maker && IsBarcode(code)) ? code : barcode,
            Condition = ShopConditions.Of(attributes, title, categories, card.Text(Row.ConditionAt), card.Text(Row.Code?.From) ?? code, list.Condition ?? Row.Condition, Row.Copy),
            Stock = StockOf(card, out var count), StockCount = count, Place = ShopPlace.Online,
            PublishedOn = sellsAds && DateTimeOffset.TryParse(card.Text(Row.Published), CultureInfo.InvariantCulture, out var published) ? DateOnly.FromDateTime(published.DateTime) : null,
        }, false);
    }

    private static bool IsBarcode(string? code) => code is not null && Regex.IsMatch(code, @"^\d{12,14}$");

    private string? LinkOf(ShopCard card)
    {
        if (card.Text(Row.Link) is not { } link)
            return null;
        // "/#/p/NP-12": the shop has one page, and the part behind # is the thing.
        if (Row.Link!.StartsWith("/#", StringComparison.Ordinal))
            return Row.Url + link;
        var site = Uri.TryCreate(new Uri(Row.Url), link, out var target) && "www." + target.Host == Row.Host ? "https://" + target.Host : "https://" + (target?.Host == "www." + Row.Host ? target.Host : Row.Host);
        return Cards.Link(site, link);
    }

    private string? CodeOf(ShopCard card) =>
        card.Text(Row.Code?.From) is not { } code ? null
            : (Row.Code!.Strip is null ? code : Regex.Replace(code, Row.Code.Strip, "", RegexOptions.IgnoreCase)).Trim() is { Length: > 0 and <= 60 } clean ? clean : null;

    private (Money? Price, decimal? Old) Prices(ShopCard card)
    {
        if (Row.Gel is not null)
            return card.Amount(Row.Gel, Row.Decimals) is { } gel && (gel.Currency ?? Row.Currency) == ShopMoney.Gel ? (gel with { Currency = ShopMoney.Gel }, null) : (null, null);
        var (price, old) = (card.Amount(Row.Price, Row.Decimals), card.Amount(Row.Old, Row.Decimals));
        if (price is null)
            return (null, null);
        if (Row.LowerIsPrice == true && old is not null && old.Amount < price.Amount)
            (price, old) = (price with { Amount = old.Amount }, old with { Amount = price.Amount });
        var currency = price.Currency ?? card.Text(Row.CurrencyAt)?.ToUpperInvariant() ?? Row.Currency;
        if (currency != ShopMoney.Gel && !ShopMoney.Converted.Contains(currency))
            return (null, null);
        var unit = 1m;
        if (Row.Minor is not null)
            for (var i = Number(card.Text(Row.Minor)) ?? throw new FormatException("Nobody says how many digits are tetri."); i > 0; i--)
                unit *= 10;
        var from = price.From || card.Has(Row.FromAt) || (card.Amount(Row.Low, null) is { } low && card.Amount(Row.High, null) is { } high && low.Amount < high.Amount);
        return (price with { Amount = price.Amount / unit, Currency = currency, From = from },
            old is not null && (old.Currency ?? currency) == currency && old.Amount > price.Amount ? old.Amount / unit : null);
    }

    private ShopStock StockOf(ShopCard card, out int? count)
    {
        count = card.Text(Row.Count) is { } text && int.TryParse(text, CultureInfo.InvariantCulture, out var pieces) && pieces >= 0 ? pieces : null;
        if (card.Has(Row.SoldOut))
            return ShopStock.SoldOut;
        if (card.Has(Row.InStock))
            return ShopStock.InStock;
        var said = card.Text(Row.Stock)?.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        if (said is null)
            return count switch { null => ShopStock.Unknown, 0 => ShopStock.SoldOut, _ => ShopStock.InStock };
        return said is "false" or "0" or "outofstock" or "soldout" or "არარისმარაგში" or "ამოიწურა" or "გაყიდულია" or "нетвналичии" ? ShopStock.SoldOut
            : said is "true" or "instock" or "available" or "მარაგშია" or "გაყიდვაშია" or "вналичии" || (decimal.TryParse(said, CultureInfo.InvariantCulture, out var number) && number > 0) ? ShopStock.InStock
            : ShopStock.Unknown;
    }
}
