using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

public static class ShopMoney
{
    public const string Gel = "GEL";
    /// <summary>These are converted with the rate of the day. A price in anything else is no price.</summary>
    public static readonly string[] Converted = ["EUR", "USD"];
}

/// <summary>What the code of a shop is. Own: only this shop has it, so it joins nothing.</summary>
public enum ShopCodeKind { Own, Maker, Barcode, Isbn }

/// <summary>What is true when nothing beside the thing says it. Attribute: the shop says it for each thing, and one without it is NotSaid.</summary>
public enum ShopRowCondition { New, Opened, Used, Ad, Auction, NotSaid, Attribute }

/// <param name="From">A place, see <see cref="ShopRow"/>.</param>
/// <param name="Strip">What does not belong to the code: "^LEGO-".</param>
/// <param name="Brand">The maker, when the shop sells only this one and does not name it.</param>
public sealed record ShopRowCode(string? From = null, string? Strip = null, ShopCodeKind Is = ShopCodeKind.Own, string? Brand = null);

/// <summary>How a shop marks copies, where the words that count in all shops are not enough.</summary>
/// <param name="Attribute">Says it for each thing. <paramref name="Original"/> is the only value that means no copy, and a thing without it is NotSaid.</param>
/// <param name="Words">In the category, the title or an attribute.</param>
/// <param name="ReplicaIsDesign">Here "replica" is a helmet or a scooter in the colours of a racer, and no copy.</param>
public sealed record ShopRowCopy(string? Attribute = null, string? Original = null, string[]? Words = null, bool ReplicaIsDesign = false);

/// <param name="Path">With {n} for the page, and {c} for one of <paramref name="In"/>.</param>
/// <param name="First">Of the first page, when it has another form. "/page/{n}/" and "page-{n}/" are left out there without this.</param>
/// <param name="In">One list for each of these, with its kind.</param>
/// <param name="Partial">The site shows only some of its goods here.</param>
/// <param name="Variants">The variants of the goods, each with its own price.</param>
public sealed record ShopRowList(
    string Path, string? First = null, Dictionary<string, string?>? In = null, int From = 1, int? Last = null, string? Kind = null, ShopRowCondition? Condition = null,
    int? Every = null, bool Partial = false, bool Variants = false);

/// <summary>
/// One line of shop-sites.json: where the values of a shop stand, and what is true for all its goods (docs/PLAN_MARKET.md, section 3.1).
/// A place is a CSS selector with an optional @attribute ("a.name@title", "@href" of the card itself), or a path in JSON ("prices.price", "categories.0.name").
/// " ?? " stands between places of which the first with a value counts. " =~ " and a pattern take a part of the value.
/// "=GEL" is this word itself. With ".*." all of a list are meant, and the lowest of its prices.
/// {place} in a title or link is filled in.
/// </summary>
public sealed record ShopRow
{
    public required string Host { get; init; }
    public required string Name { get; init; }
    /// <summary>A name of "systems" in the file. What the row does not say, it has from there.</summary>
    public required string System { get; init; }

    /// <summary>One of <see cref="ShopSites.Groups"/>. The order of the first day goes through them in turn.</summary>
    public string? Group { get; init; }
    /// <summary>Goods of the shop on the day when somebody looked.</summary>
    public int? SiteGoods { get; init; }

    // Where the goods are.
    public ShopRowList[]? Lists { get; init; }
    /// <summary>Cards of an HTML page. Null: the goods are JSON.</summary>
    public string? Card { get; init; }
    /// <summary>JSON: "json" the answer itself, "next" __NEXT_DATA__, "flight" the joined parts of self.__next_f, "text" anywhere in the page, "csv", or the selector of a script.</summary>
    public string? Data { get; init; }
    /// <summary>JSON: the path of the list in it. With "flight" and "text" the name before it, or several with | between them. Missing: the data are the list.</summary>
    public string? Goods { get; init; }
    /// <summary>How many goods the whole list has.</summary>
    public string? Total { get; init; }
    /// <summary>Goods on a full page.</summary>
    public int? Size { get; init; }
    /// <summary>There is a next page when this is there. Null: when a link with a higher number is there.</summary>
    public string? Next { get; init; }
    /// <summary>HTML: the sign of a list that says itself that it has no goods. JSON needs none: an empty list with a total of 0; a row without a total has no such sign.</summary>
    public string? Empty { get; init; }
    /// <summary>Links of other lists on the page, with a pattern whose first group is the path.</summary>
    public string? Learn { get; init; }

    // Where the values of one thing are.
    public string? Id { get; init; }
    public string? Title { get; init; }
    public string? Link { get; init; }
    public string? Price { get; init; }
    public string? Old { get; init; }
    /// <summary>Where the price in GEL stands beside another one. Without a value there the thing has no price.</summary>
    public string? Gel { get; init; }
    public string? CurrencyAt { get; init; }
    /// <summary>So many digits of the price are tetri: a number, or a place.</summary>
    public string? Minor { get; init; }
    /// <summary>The lowest and the highest price of the variants. They are a "from" price only when they differ.</summary>
    public string? Low { get; init; }
    public string? High { get; init; }
    /// <summary>It is a "from" price when this is there.</summary>
    public string? FromAt { get; init; }
    /// <summary>A word, yes or no, or a number.</summary>
    public string? Stock { get; init; }
    /// <summary>So many are there.</summary>
    public string? Count { get; init; }
    public string? InStock { get; init; }
    public string? SoldOut { get; init; }
    public string? Brand { get; init; }
    public string? Category { get; init; }
    /// <summary>Elements "name: value", or the array of WooCommerce, or an object.</summary>
    public string? Attributes { get; init; }
    public string? ConditionAt { get; init; }
    public string? Unit { get; init; }
    public string? Published { get; init; }
    public ShopRowCode? Code { get; init; }

    // What is true for all goods.
    /// <summary>Codes of kinds. Words of a title are looked for only there and below.</summary>
    public string[]? Sells { get; init; }
    /// <summary>Where its goods go when nothing better is known.</summary>
    public string? Kind { get; init; }
    public ShopRowCondition? Condition { get; init; }
    /// <summary>Its categories say the wrong kind: washing machines stand under "mobilurebi". So the title is asked before them.</summary>
    public bool? TitlesFirst { get; init; }
    public ShopRowCopy? Copy { get; init; }
    /// <summary>The record proves this currency, although the data have no code and no sign.</summary>
    public string? Currency { get; init; }
    /// <summary>The unit of all goods in a category with this text in its name, when the goods do not say it.</summary>
    public Dictionary<string, PriceFor>? Units { get; init; }
    /// <summary>Rows that are no goods, or goods that we do not want: a pattern for the title, the link or the categories.</summary>
    public string? Drop { get; init; }
    /// <summary>Only goods whose categories fit this pattern.</summary>
    public string? Keep { get; init; }
    /// <summary>Of two amounts the lower one is the price.</summary>
    public bool? LowerIsPrice { get; init; }
    /// <summary>So many digits stand behind the point, also when there are three.</summary>
    public int? Decimals { get; init; }
    /// <summary>False: its prices are shown and nothing is concluded from them.</summary>
    public bool? Evidence { get; init; }

    // How it is read.
    /// <summary>Sites with the same word are never read at the same time.</summary>
    public string? Lane { get; init; }
    /// <summary>Seconds between two requests.</summary>
    public int? Pause { get; init; }
    /// <summary>Of a whole round, as far as it is known.</summary>
    public int? Pages { get; init; }
    /// <summary>Most pages of a day, when the rule of all shops does not fit.</summary>
    public int? Daily { get; init; }
    /// <summary>Days of a round, when the next one begins at once.</summary>
    public int? Days { get; init; }
    public string? Terms { get; init; }
    /// <summary>The day on which somebody looked at it.</summary>
    public DateOnly? Looked { get; init; }
    /// <summary>Why it begins switched off: "rules", a page of its rules was not read; "adults"; "shopify".</summary>
    public string? Off { get; init; }

    /// <summary>GE, or US for a US shop (docs/PLAN_0.14.md, section 5.1). A US row is never a Georgian shop: it has no shops row and its prices are kept in dollars.</summary>
    public string Market { get; init; } = MarketCodes.Georgia;
    /// <summary>Grams of the thing: "variants.0.grams". Only US rows have it.</summary>
    public string? Weight { get; init; }

    /// <summary>The source and its shop. A shop that exists already keeps its own code.</summary>
    public string SourceCode => Host.StartsWith("www.", StringComparison.Ordinal) ? Host[4..] : Host;
    public string Url => "https://" + Host;

    /// <summary>A fifth of a round, so that everything comes again before its price is old.</summary>
    public int PagesADay => Daily ?? Math.Clamp(((Pages ?? 0) + 4) / 5, 40, 100);

    /// <summary>It lists each thing once for each language, and the number that it names counts them all.</summary>
    public bool HasCopies => Drop?.StartsWith("^https://", StringComparison.Ordinal) == true;

    /// <summary>Days between the begin of two rounds.</summary>
    public int EveryDays => Days is not null ? 1 : Pages switch { <= 3 => 1, <= 20 => 3, _ => 6 };
}

/// <summary>The shops that need no code (docs/PLAN_MARKET.md, section 3). A row that cannot be used is left out and named, and the others work.</summary>
public static class ShopSites
{
    private static readonly JsonSerializerOptions Strict = new(JsonDefaults.Storage) { UnmappedMemberHandling = global::System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    private static readonly Dictionary<string, JsonObject> Ready;

    /// <summary>In the order of the file, each with what its system says.</summary>
    public static IReadOnlyList<ShopRow> All { get; }

    /// <summary>Code and name, in the order in which they are read on the first day.</summary>
    public static IReadOnlyList<(string Code, string Name)> Groups { get; }

    /// <summary>Host and reason.</summary>
    public static IReadOnlyDictionary<string, string> Broken { get; }

    private static readonly Dictionary<string, ShopRow> ByCode;

    static ShopSites()
    {
        using var file = typeof(ShopSites).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-sites.json")!;
        var all = JsonNode.Parse(file)!;
        Ready = all["systems"]!.AsObject().ToDictionary(s => s.Key, s => s.Value!.AsObject());
        Groups = [.. all["groups"]!.AsObject().Select(g => (g.Key, g.Value!.GetValue<string>()))];
        (All, Broken) = Read(all["shops"]!.AsArray());
        ByCode = All.ToDictionary(r => r.SourceCode);
    }

    public static (IReadOnlyList<ShopRow> Rows, IReadOnlyDictionary<string, string> Broken) Read(JsonArray shops)
    {
        var (rows, broken) = (new List<ShopRow>(), new Dictionary<string, string>());
        foreach (var (shop, i) in shops.Select((s, i) => (s, i)))
        {
            var host = (shop as JsonObject)?["host"]?.ToString() ?? $"line {i + 1}";
            try
            {
                var row = Complete(shop!.AsObject());
                if (row.Market != MarketCodes.Georgia)
                    throw new FormatException("Only Georgian shops stand in this file: a US shop is read from us_shops.");
                if (rows.Exists(r => r.SourceCode == row.SourceCode))
                    throw new FormatException("It is there twice.");
                rows.Add(row);
            }
            catch (Exception e) when (e is JsonException or FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                broken[host] = e.Message;
            }
        }
        return (rows, broken);
    }

    /// <summary>The rows of US shops, made at run time from us_shops. Swapped whole when the list changes, so reading needs no lock.</summary>
    private static IReadOnlyDictionary<string, ShopRow> _us = new Dictionary<string, ShopRow>();

    /// <summary>A Georgian row of the file first, then a US row (docs/PLAN_0.14.md, section 5.1).</summary>
    public static ShopRow? Find(string? sourceCode) => sourceCode is null ? null : ByCode.GetValueOrDefault(sourceCode) ?? Volatile.Read(ref _us).GetValueOrDefault(sourceCode);

    /// <summary>The US rows from now on. A row of another market, or with the code of a Georgian row, is left out.</summary>
    public static void SetUs(IEnumerable<ShopRow> rows) =>
        Volatile.Write(ref _us, rows.Where(r => r.Market == MarketCodes.Usa && !ByCode.ContainsKey(r.SourceCode)).DistinctBy(r => r.SourceCode).ToDictionary(r => r.SourceCode));

    /// <summary>A row of the customer, with what its system says.</summary>
    public static ShopRow Complete(ShopRow row) => Complete(JsonSerializer.SerializeToNode(row, JsonDefaults.Storage)!.AsObject());

    internal static ShopRow Complete(JsonObject row)
    {
        var all = (JsonObject)Ready[row["system"]!.GetValue<string>()].DeepClone();
        foreach (var (name, value) in row)
            all[name] = value?.DeepClone();
        foreach (var name in new[] { "sourceCode", "url", "pagesADay", "everyDays" })
            all.Remove(name); // calculated
        var result = all.Deserialize<ShopRow>(Strict)!;
        Check(result);
        return result;
    }

    private static void Check(ShopRow row)
    {
        if (PublicAddress.Parse(row.Url) is null || row.Host != row.Host.ToLowerInvariant())
            throw new FormatException("The host is no public name.");
        if (row.Lists is not { Length: > 0 } || (row.Card is null && row.Data is null))
            throw new FormatException("Nobody says where its goods are.");
        if (row.Id is null || row.Title is null || (row.Price is null && row.Gel is null))
            throw new FormatException("It needs a number, a title and a price.");
        foreach (var kind in (row.Sells ?? []).Append(row.Kind).Concat(row.Lists.Select(l => l.Kind)).Concat(row.Lists.SelectMany(l => l.In?.Values ?? Enumerable.Empty<string?>())))
            if (kind is not null && ShopKinds.Find(kind) is null)
                throw new FormatException($"The kind {kind} does not exist.");
        if (row.Group is not null && Groups.All(g => g.Code != row.Group))
            throw new FormatException($"The group {row.Group} does not exist.");
        if (row.Pause < 5)
            throw new FormatException("5 seconds between two requests are the least.");
        if (row.Currency is { } currency && currency != ShopMoney.Gel && !ShopMoney.Converted.Contains(currency))
            throw new FormatException($"{currency} cannot be converted.");
        if (row.Terms is not null && PublicAddress.Parse(row.Terms) is null)
            throw new FormatException("The address of its rules is no public one.");
        foreach (var pattern in new[] { row.Drop, row.Keep, row.Learn, row.Code?.Strip }.OfType<string>())
            _ = new Regex(pattern);
    }
}
