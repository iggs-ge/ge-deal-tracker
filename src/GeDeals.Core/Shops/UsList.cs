using System.Net;
using System.Text.Json;

namespace GeDeals.Core.Shops;

/// <summary>Why a line of the owner's file is not kept (docs/PLAN_0.14.md, section 6.2).</summary>
public enum UsDrop { NoHost, Duplicate, Known, NeverRead, NotUs, MyShopify, TooMany }

/// <summary>What <c>/meta.json</c> of a Shopify shop says, as far as it is kept or judged. City and province are never read into it.</summary>
/// <param name="Description">Used once, to sort the group and to see a shop of used goods. Never stored.</param>
public sealed record UsMeta(string? Name, string? Country, string? Currency, bool ShipsToUs, int? ProductsCount, string? Description);

/// <summary>
/// The list of US shops before any request (docs/PLAN_0.14.md, sections 6.1, 6.2 and 6.4): host names from the owner's file, the offline filter, the
/// Shopify addresses of the DNS check, what <c>/meta.json</c> says, and the group of a shop from its first page.
/// </summary>
public static class UsList
{
    /// <summary>Lines of one file, at most.</summary>
    public const int MostLines = 200_000;

    /// <summary>A shop with fewer products is too small to be worth a place.</summary>
    public const int LeastProducts = 50;

    /// <summary>Days before a host whose robots.txt forbade it, or that was too small, is looked at again (section 6.6).</summary>
    public const int LookAgainDays = 90;

    /// <summary>Days with no usable answer before a candidate is given up.</summary>
    public const int MostTries = 3;

    /// <summary>
    /// Two-letter endings that shops of any country use, not a country of their own (".co", ".io", …). Every other two-letter ending but ".us" is a country
    /// other than the USA.
    /// </summary>
    private static readonly HashSet<string> OpenEndings = ["us", "co", "io", "ai", "me", "tv", "gg", "cc", "fm", "ly", "to", "sh", "so", "vc", "ws", "la", "xyz"];

    /// <summary>Shopify's own addresses (docs/PLAN_0.14.md, section 6.1, way B): 23.227.38.0/24 and 2620:127:f00f::/48.</summary>
    private static readonly (IPAddress Network, int Bits)[] ShopifyNetworks =
        [(IPAddress.Parse("23.227.38.0"), 24), (IPAddress.Parse("2620:127:f00f::"), 48)];

    /// <summary>
    /// The hosts of a file, in its order: one host or address per line, or a CSV whose first column with a host name gives it. Every other column (e-mails,
    /// phones, names) is dropped here and never kept.
    /// </summary>
    /// <returns>The hosts, and the lines that gave none (a header counts).</returns>
    public static (List<string> Hosts, int NoHost, int TooMany) Read(TextReader file)
    {
        var (hosts, noHost, lines) = (new List<string>(), 0, 0);
        while (file.ReadLine() is { } line)
        {
            if (line.Trim().Length == 0)
                continue;
            if (++lines > MostLines)
                continue;
            var host = line.Split(',', ';', '\t').Select(UsShops.HostOf).FirstOrDefault(h => h is not null);
            if (host is null)
                noHost++;
            else
                hosts.Add(host);
        }
        return (hosts, noHost, Math.Max(0, lines - MostLines));
    }

    /// <summary>The offline filter: no request to any shop. Hosts are kept in the order of the file.</summary>
    /// <param name="known">Hosts of us_shops already.</param>
    public static (List<string> Kept, Dictionary<UsDrop, int> Dropped) Filter(IEnumerable<string> hosts, IReadOnlySet<string> known)
    {
        var dropped = new Dictionary<UsDrop, int>();
        void Drop(UsDrop why) => dropped[why] = dropped.GetValueOrDefault(why) + 1;
        var (seen, kept) = (new HashSet<string>(StringComparer.Ordinal), new List<string>());
        var list = hosts.ToList();
        // A shop known by its own domain does not need its myshopify.com name: "fangamer.myshopify.com" beside "www.fangamer.com".
        var names = list.Concat(known).Where(h => !IsMyShopify(h)).Select(FirstLabel).ToHashSet(StringComparer.Ordinal);
        foreach (var host in list)
        {
            // With or without "www." it is one shop.
            if (!seen.Add(UsShops.CodeOf(host)))
                Drop(UsDrop.Duplicate);
            else if (known.Contains(host) || known.Contains(Other(host)))
                Drop(UsDrop.Known);
            else if (UsShops.IsNeverRead(host))
                Drop(UsDrop.NeverRead);
            else if (!InTheUsa(host))
                Drop(UsDrop.NotUs);
            else if (IsMyShopify(host) && names.Contains(host.Split('.')[0]))
                Drop(UsDrop.MyShopify);
            else
                kept.Add(host);
        }
        return (kept, dropped);
    }

    /// <summary>Not under the domain of another country: ".ca", ".co.uk", ".de", ".com.au" are not, ".com", ".us", ".co" may be.</summary>
    public static bool InTheUsa(string host)
    {
        var end = host[(host.LastIndexOf('.') + 1)..];
        return end.Length != 2 || OpenEndings.Contains(end);
    }

    /// <summary>An address of Shopify's own network.</summary>
    public static bool IsShopifyAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        return Array.Exists(ShopifyNetworks, n => n.Network.AddressFamily == address.AddressFamily && Within(address, n.Network, n.Bits));
    }

    private static bool Within(IPAddress address, IPAddress network, int bits)
    {
        var (a, n) = (address.GetAddressBytes(), network.GetAddressBytes());
        for (var i = 0; i < bits / 8; i++)
            if (a[i] != n[i])
                return false;
        var rest = bits % 8;
        return rest == 0 || (a[bits / 8] >> (8 - rest)) == (n[bits / 8] >> (8 - rest));
    }

    /// <summary>
    /// What a <c>/meta.json</c> says. Null: it is no Shopify answer (no <c>myshopify_domain</c> or no <c>published_products_count</c>). City and province are
    /// never read.
    /// </summary>
    public static UsMeta? Meta(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("myshopify_domain", out _) || !root.TryGetProperty("published_products_count", out var count))
                return null;
            var ships = root.TryGetProperty("ships_to_countries", out var to) && to.ValueKind == JsonValueKind.Array
                && to.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() is "US" or "*");
            return new UsMeta(Text(root, "name"), Text(root, "country")?.ToUpperInvariant(), Text(root, "currency")?.ToUpperInvariant(), ships,
                count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var n) ? n : null, Text(root, "description"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Why a shop of this <c>/meta.json</c> is not kept; null: it may be (docs/PLAN_0.14.md, section 6.3).</summary>
    public static (Entities.UsShopState State, string Reason)? Judge(UsMeta meta) =>
        meta.Country != "US" ? (Entities.UsShopState.NotUsa, $"The shop is in {meta.Country ?? "another country"}")
        : meta.Currency != "USD" ? (Entities.UsShopState.NotDollars, $"Prices in {meta.Currency ?? "another currency"}")
        : !meta.ShipsToUs ? (Entities.UsShopState.NotUsa, "It does not ship in the USA")
        : meta.ProductsCount is not { } count || count < LeastProducts ? (Entities.UsShopState.TooSmall, $"{meta.ProductsCount ?? 0} products, fewer than {LeastProducts}")
        : null;

    /// <summary>The group of a kind: the kind itself or the nearest kind above it that a group names.</summary>
    public static UsGroup? GroupOfKind(string? code)
    {
        for (var kind = ShopKinds.Find(code); kind is not null; kind = ShopKinds.Find(kind.Parent))
            if (UsShops.Groups.FirstOrDefault(g => g.Kinds.Contains(kind.Code)) is { } group)
                return group;
        return null;
    }

    /// <summary>
    /// The group of a shop: the most common group of the products of its first page, by the kind of their title and product type. Between two equal groups
    /// the words of its description decide; else the first of the list. Null: none of its products is of a group.
    /// </summary>
    public static UsGroup? GroupOf(IEnumerable<UsDraft> page, string? description)
    {
        var counts = page.Select(d => GroupOfKind(ShopKinds.Judge(null, d.ProductType, d.Title).Kind.Code)).OfType<UsGroup>()
            .GroupBy(g => g.Code).Select(g => (Group: g.First(), Count: g.Count())).ToList();
        if (counts.Count == 0)
            return null;
        var most = counts.Max(c => c.Count);
        var top = counts.Where(c => c.Count == most).Select(c => c.Group).ToList();
        if (top.Count > 1 && !string.IsNullOrWhiteSpace(description) && GroupOfKind(ShopKinds.Judge(null, null, description).Kind.Code) is { } said && top.Contains(said))
            return said;
        return top.OrderBy(g => UsShops.Groups.ToList().IndexOf(g)).First();
    }

    private static bool IsMyShopify(string host) => host.EndsWith(".myshopify.com", StringComparison.Ordinal);

    private static string FirstLabel(string host) => UsShops.CodeOf(host).Split('.')[0];

    /// <summary>The same host with or without "www.".</summary>
    private static string Other(string host) => host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : "www." + host;

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text.Trim() : null;

    /// <summary>Of the variants of a page, the part with grams above 0, 0 to 1. Null: no variant.</summary>
    public static decimal? GramsShare(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
            return null;
        var (all, weighed) = (0, 0);
        foreach (var product in products.EnumerateArray())
            if (product.TryGetProperty("variants", out var variants) && variants.ValueKind == JsonValueKind.Array)
                foreach (var variant in variants.EnumerateArray())
                {
                    all++;
                    if (variant.TryGetProperty("grams", out var grams) && grams.ValueKind == JsonValueKind.Number && grams.TryGetDecimal(out var g) && g > 0)
                        weighed++;
                }
        return all == 0 ? null : Math.Round((decimal)weighed / all, 3);
    }
}
