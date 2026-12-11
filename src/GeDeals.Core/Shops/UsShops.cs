using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>A group of US shops: one of the 12 kinds of goods the owner resells (docs/PLAN_0.14.md, section 6.4).</summary>
/// <param name="Most">The default "most shops".</param>
/// <param name="Kinds">Kind codes that put a shop in this group.</param>
public sealed record UsGroup(string Code, string Name, int Most, IReadOnlyList<string> Kinds);

/// <summary>A shop of the research of 2026-12-11 that qualifies by its own terms. Only the Shopify ones are read by this system.</summary>
public sealed record UsResearchShop(string Host, string Name, string Group, bool Shopify);

/// <summary>
/// US Shopify shops (docs/PLAN_0.14.md, section 5): the system of their rows, the hosts never read, the groups, and the honest name of the reader.
/// The hosts themselves live in us_shops.
/// </summary>
public static class UsShops
{
    /// <summary>The reader of their sources: never a Georgian shop.</summary>
    public const string Reader = "shopify-us";

    /// <summary>The one gate of all US requests (docs/PLAN_0.14.md, section 5.4.2): one at a time, the gap of the shop asked.</summary>
    public const string Gate = "lane:shopify-us";

    /// <summary>The name in robots.txt that our rules are looked for under.</summary>
    public const string RobotsName = "GeDealTracker";

    /// <summary>The version of the app, in the name of the reader.</summary>
    public const string AppVersion = "0.14";

    /// <summary>What a US shop sees: the app, what it does, and that it obeys robots.txt. No person, no e-mail, no browser words.</summary>
    public const string UserAgent = RobotsName + "/" + AppVersion + " (personal price reader; obeys robots.txt)";

    /// <summary>Why a host is refused before any request.</summary>
    public const string NeverReadText = "Never read: Amazon, Walmart, Target, eBay, Best Buy";

    /// <summary>Products of one full page.</summary>
    public const int PageSize = 250;

    /// <summary>Days an item may stay unseen before it is deleted with its prices (docs/PLAN_0.14.md, section 5.2).</summary>
    public const int KeptDays = 90;

    private static readonly JsonObject Template;

    public static IReadOnlyList<string> NeverReadLabels { get; }
    public static IReadOnlyList<UsGroup> Groups { get; }
    public static IReadOnlyList<UsResearchShop> Research { get; }

    /// <summary>Choices of "most shops" of a group.</summary>
    public static readonly int[] MostChoices = [0, 100, 300, 500, 1000, 2000];

    static UsShops()
    {
        using var file = typeof(UsShops).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.us-shops.json")!;
        var all = JsonNode.Parse(file)!;
        Template = all["system"]!.AsObject();
        NeverReadLabels = all["neverRead"].Deserialize<string[]>()!;
        Groups = all["groups"].Deserialize<UsGroup[]>(JsonDefaults.Storage)!;
        Research = all["research"].Deserialize<UsResearchShop[]>(JsonDefaults.Storage)!;
    }

    /// <summary>The group of this code, or null.</summary>
    public static UsGroup? Group(string? code) => Groups.FirstOrDefault(g => g.Code == code);

    /// <summary>
    /// Any part of the name is one of the never-read labels: www.target.com and bestbuy.ca are, targetsports.com is not (docs/PLAN_0.14.md, section 5.4.4).
    /// </summary>
    public static bool IsNeverRead(string host) =>
        host.Trim().TrimEnd('.').ToLowerInvariant().Split('.').Any(label => NeverReadLabels.Contains(label));

    /// <summary>The host of a line of a file or of an address: lower case, without scheme, path, port or a dot at the end. Null: no host name.</summary>
    public static string? HostOf(string text)
    {
        var line = text.Trim().Trim('"', '\'');
        if (line.Length == 0 || line.Contains('@') || line.Contains(' '))
            return null;
        if (!line.Contains("://", StringComparison.Ordinal))
            line = "https://" + line;
        return Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.HostNameType == UriHostNameType.Dns && uri.Host.Contains('.')
            ? uri.IdnHost.TrimEnd('.').ToLowerInvariant() : null;
    }

    /// <summary>The source code of a US shop: its host without "www.", as for a Georgian row.</summary>
    public static string CodeOf(string host) => host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;

    /// <summary>Both names of a host, with and without "www.": one shop for the rule that a shop that refused is never asked again.</summary>
    public static string[] NamesOf(string host) => [CodeOf(host), "www." + CodeOf(host)];

    /// <summary>A row of the system shopify-us for this host (docs/PLAN_0.14.md, section 5.1). Never for a host of the never-read list.</summary>
    public static ShopRow RowOf(string host, string name)
    {
        if (IsNeverRead(host))
            throw new ArgumentException(NeverReadText, nameof(host));
        var row = (JsonObject)Template.DeepClone();
        row["system"] = row["base"]!.GetValue<string>();
        row.Remove("base");
        (row["host"], row["name"]) = (host, name);
        return ShopSites.Complete(row);
    }

    /// <summary>Round of a shop, in days.</summary>
    public static int RoundDays => Template["days"]!.GetValue<int>();

    /// <summary>Pages of one shop on one Tbilisi day, robots.txt not counted.</summary>
    public static int PagesADay => Template["daily"]!.GetValue<int>();

    /// <summary>Seconds between two US requests, at least.</summary>
    public static int Pause => Template["pause"]!.GetValue<int>();

    /// <summary>A group that the owner switched off is not read; its items stay and grow old.</summary>
    public static bool GroupOn(AppSettings settings, string? group) => group is null || settings.UsShops.Groups.GetValueOrDefault(group)?.On != false;

    /// <summary>US shops are read: the USA is on, and "Read US shops".</summary>
    public static bool On(AppSettings settings) => settings.Markets.Contains(MarketCodes.Usa) && settings.UsShops.On;
}
