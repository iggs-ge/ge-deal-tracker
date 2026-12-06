using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>What the pages of shops have in common: many cards, each with a link, a title and prices.</summary>
internal static partial class Cards
{
    private const int LongestLink = 2000;

    /// <summary>The text from each marker to the next one.</summary>
    public static IReadOnlyList<string> Split(string html, string marker)
    {
        var parts = html.Split(marker);
        return parts.Length == 1 ? [] : [.. parts.Skip(1).Select(p => marker + p)];
    }

    /// <summary>A card that cannot be read is null and counted. The first page without any card means that the page has changed.</summary>
    public static (List<ShopDraft> Drafts, int Skipped) Read(IReadOnlyList<string> cards, int page, Func<string, ShopDraft?> read)
    {
        if (cards.Count == 0 && page == 1)
            throw new FormatException("The page has no cards.");
        var drafts = cards.Select(c => ReadOne(c, read)).ToList();
        return ([.. drafts.OfType<ShopDraft>().DistinctBy(d => d.ExternalId)], drafts.Count(d => d is null));
    }

    private static ShopDraft? ReadOne(string card, Func<string, ShopDraft?> read)
    {
        try
        {
            return read(card);
        }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>The first group, without tags and with single spaces. Null: not there, or empty.</summary>
    public static string? Text(Match match) => match.Success ? Text(match.Groups[1].Value) : null;

    /// <summary>Tags go without a space: "8&lt;sup&gt;.90&lt;/sup&gt;" is one number.</summary>
    public static string? Text(string html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(html, "")), " ").Trim() is { Length: > 0 } text ? text : null;

    /// <summary>"8,29 ₾", "4 399,00 ₾", "749.98". Null: no single amount.</summary>
    public static decimal? Amount(string? text) =>
        text is not null && Number().Match(text) is { Success: true } match
        && decimal.TryParse(Spaces().Replace(match.Groups[1].Value, "").Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    /// <summary>On the site itself, else null. Georgian letters are written in the form of addresses, where each has nine signs.</summary>
    public static string? Link(string site, string? href) =>
        href is not null && Uri.TryCreate(new Uri(site), WebUtility.HtmlDecode(href), out var uri) && uri.Host == new Uri(site).Host && uri is { Scheme: "https", IsDefaultPort: true, UserInfo: "" } && uri.AbsoluteUri.Length <= LongestLink
            ? uri.GetLeftPart(UriPartial.Query) : null;

    /// <summary>The highest page that the links of the page list name.</summary>
    public static int? LastPage(IEnumerable<Match> links) => links.Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty().Max() is > 0 and var last ? last : null;

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^\s*(\d{1,3}(?:\s\d{3})+(?:[.,]\d{1,2})?|\d+(?:[.,]\d{1,4})?)\s*(?:₾|ლარი|GEL)?\s*$")]
    private static partial Regex Number();
}
