using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// Which shop is it? One answer for readers, typed prices and saved pages: a wrong second shop would make "cheapest of 2 shops" out of one chain
/// (docs/TECHNICAL_SHOPS.md, section 3.1).
/// </summary>
public sealed class ShopFinder
{
    /// <param name="Own">Code of the source that is its own site.</param>
    /// <param name="Names">Other names: of a site that shows it, and in Georgian.</param>
    private sealed record Seed(string Code, string Name, string? Url = null, string? Own = null, params string[] Names);

    /// <summary>Shops of the sites that are read. The addresses of the chains stand on ekalata.gov.ge, those on facebook.com are left out.</summary>
    private static readonly Seed[] All =
    [
        new("2nabiji", "2 Nabiji", "https://2nabiji.ge", SourceCodes.Nabiji, "ori-nabiji", "ორი ნაბიჯი"),
        new("dressup", "Dressup", "https://dressup.ge", SourceCodes.Dressup),
        new("europroduct", "Europroduct", "https://europroduct.ge", SourceCodes.Europroduct, "ევროპროდუქტი"),
        new("zgapari", "Zgapari", "https://zgapari.ge", SourceCodes.Zgapari, "ზღაპარი"),
        new("domino", "Domino", "https://www.domino.com.ge", SourceCodes.Domino, "დომინო"),
        new("gorgia", "Gorgia", "https://gorgia.ge", SourceCodes.Gorgia, "გორგია"),
        new("topsport", "Topsport", "https://topsport.ge", SourceCodes.Topsport),
        new("biblusi", "Biblusi", "https://biblusi.ge", SourceCodes.Biblusi, "ბიბლუსი"),
        new("alta", "Alta", "https://alta.ge", SourceCodes.Alta, "ალტა"),
        new("babyhouse", "Babyhouse", "https://babyhouse.ge", SourceCodes.Babyhouse),
        new("breezy", "Breezy", "https://breezy.ge", SourceCodes.Breezy),
        new("agrohub", "Agrohub", "https://agrohub.ge", null, "აგროჰაბი"),
        new("ambari", "Ambari", "https://ambarigroup.ge", null, "ამბარი"),
        new("carrefour", "Carrefour", null, null, "კარფური"),
        new("cleanhouse", "CleanHouse", "https://ch.ge", null, "სუფთა სახლი"),
        new("daily", "Daily", "https://daily.ge", null, "დეილი"),
        new("goodwill", "Goodwill", "https://www.goodwill.ge", null, "გუდვილი"),
        new("gvirila", "Gvirila", null, null, "გვირილა"),
        new("kalata", "Kalata", null, null, "კალათა"),
        new("libre", "Libre", "https://libre.ge", null, "ლიბრე"),
        new("magniti", "Magniti", "https://www.magniti.ge", null, "მაგნიტი"),
        new("nikora", "Nikora", "https://www.nikorasupermarket.ge", null, "ნიკორა"),
        new("spar", "Spar", "https://spargeorgia.com", null, "სპარი"),
        new("universami", "Universami", null, null, "უნივერსამი"),
        new("kontakt-home", "Kontakt Home", "https://kontakt.ge", null, "Kontakt", "კონტაქტი"),
        new("zoommer", "Zoommer", "https://zoommer.ge", null, "ზუმერი"),
    ];

    /// <summary>What every database begins with.</summary>
    public static IEnumerable<Shop> Seeds() => All.Select(s => new Shop { Code = s.Code, Name = s.Name, Url = s.Url, OwnSourceCode = s.Own });

    private static readonly Dictionary<string, string> Codes =
        All.SelectMany(s => s.Names.Append(s.Name).Append(s.Code).Select(n => (Key: ShopIdentity.Plain(n), s.Code))).DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.Code);

    private readonly AppDbContext _db;
    private readonly List<Shop> _shops;

    private ShopFinder(AppDbContext db, List<Shop> shops) => (_db, _shops) = (db, shops);

    public static async Task<ShopFinder> LoadAsync(AppDbContext db, CancellationToken ct) => new(db, await db.Shops.OrderBy(s => s.Code).ToListAsync(ct));

    /// <summary>Codes of shops whose own site is read.</summary>
    public IEnumerable<string> WithOwnSite(string? source = null) => _shops.Where(s => s.OwnSourceCode is { } own && (source is null || own == source)).Select(s => s.Code);

    public Shop Get(string code) => _shops.Single(s => s.Code == code);

    /// <param name="code">Of the shop, or the word that a site has for it.</param>
    /// <param name="page">A page of the shop itself.</param>
    public Shop? Known(string? code, string? name, Uri? page)
    {
        // A reader by a row knows only its source.
        if (code is null && page is null && name is not null && _shops.Find(s => s.OwnSourceCode == name) is { } own)
            return own;
        page ??= PageIn(name);
        if (page is not null && _shops.FirstOrDefault(s => SameHost(s.Url, page)) is { } owner)
            return owner;
        foreach (var key in new[] { ShopIdentity.Plain(code), ShopIdentity.Plain(name) }.Where(k => k.Length > 0))
            if (_shops.FirstOrDefault(s => s.Code == Codes.GetValueOrDefault(key) || ShopIdentity.Plain(s.Code) == key || ShopIdentity.Plain(s.Name) == key) is { } known)
                return known;
        return null;
    }

    /// <summary>The shop of a source that is read by a row. One that we know from other sites, or that the customer typed, keeps its code.</summary>
    public Shop OwnerOf(ShopRow row)
    {
        if (_shops.Find(s => s.OwnSourceCode == row.SourceCode) is { } own)
            return own;
        var shop = Known(null, null, new Uri(row.Url)) ?? (Known(null, row.Name, null) is { Url: null } same ? same : null);
        if (shop?.OwnSourceCode is not null) // a part of its shop, with another site
            shop = null;
        if (shop is null)
        {
            _db.Add(shop = new Shop { Code = row.SourceCode, Name = row.Name });
            _shops.Add(shop);
        }
        (shop.Url, shop.OwnSourceCode, shop.Evidence) = (shop.Url ?? row.Url, row.SourceCode, shop.Evidence && row.Evidence != false);
        return shop;
    }

    private static Uri? PageIn(string? name) =>
        name is not null && name.Contains('.') && !name.Contains(' ') ? PublicAddress.Parse(name.Contains("://") ? name : "https://" + name.Trim()) : null;

    /// <summary>As <see cref="Known"/>. A shop that nobody knew is added to the context.</summary>
    public Shop Find(string? code, string? name, Uri? page)
    {
        if (Known(code, name, page) is { } known)
            return known;
        page ??= PageIn(name);
        var host = page is null ? null : HostOf(page);
        var words = ShopText.Words(code ?? name);
        var shop = new Shop
        {
            Code = host ?? (words.Length > 0 ? string.Join('-', words) : throw new ArgumentException("A shop needs a name.")),
            Name = host is null ? (name ?? code)!.Trim() : host, Url = host is null ? null : "https://" + page!.IdnHost,
        };
        _db.Add(shop);
        _shops.Add(shop);
        return shop;
    }

    /// <summary>Also in Georgian.</summary>
    public static IEnumerable<string> NamesOf(Shop shop) => (All.FirstOrDefault(s => s.Code == shop.Code)?.Names ?? []).Append(shop.Name).Append(shop.Code);

    private static bool SameHost(string? url, Uri page) =>
        url is not null && HostOf(new Uri(url)) is var a && HostOf(page) is var b && (a == b || a.EndsWith("." + b, StringComparison.Ordinal) || b.EndsWith("." + a, StringComparison.Ordinal));

    private static string HostOf(Uri page) => page.IdnHost.ToLowerInvariant() is var host && host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
}
