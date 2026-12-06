using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;

namespace GeDeals.Core.Shops;

/// <summary>
/// Addresses that the customer or a page gives. The app never opens them: they are only stored and shown as a link. A name that could mean
/// this PC or the network at home is refused all the same.
/// </summary>
public static partial class PublicAddress
{
    public const int MaxLength = 500;
    private static readonly string[] LocalNames = ["local", "localhost", "internal", "lan", "test", "invalid", "example", "onion", "home.arpa"];

    /// <summary>https with the usual port, no user name, and the name of a public host.</summary>
    public static Uri? Parse(string? text)
    {
        var address = text?.Trim() ?? "";
        return address.Length is > 0 and <= MaxLength && !address.Any(char.IsControl) && Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri is { Scheme: "https", IsDefaultPort: true, UserInfo: "", HostNameType: UriHostNameType.Dns } && IsPublic(uri.IdnHost) ? uri : null;
    }

    /// <summary>As it is stored: without the part after # and without a phone number in it.</summary>
    public static string? Clean(string? text) => Parse(text) is { } uri ? PhoneNumbers.RedactInAddress(uri.GetLeftPart(UriPartial.Query)) : null;

    /// <summary>The same page from a newsletter and from a search is one page.</summary>
    public static string WithoutCampaign(string url)
    {
        if (url.Split('?', 2) is not [var path, var query])
            return url;
        var kept = query.Split('&').Where(p => !p.StartsWith("utm_", StringComparison.Ordinal) && p.Split('=')[0] is not ("fbclid" or "gclid" or "")).ToList();
        return kept.Count == 0 ? path : $"{path}?{string.Join('&', kept)}";
    }

    private static bool IsPublic(string host) =>
        HostName().IsMatch(host) && !LocalNames.Any(n => host.Equals(n, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + n, StringComparison.OrdinalIgnoreCase));

    /// <summary>With a point, and a letter in the last part: no number in any form.</summary>
    [GeneratedRegex(@"^(?:[a-z0-9_](?:[a-z0-9_-]*[a-z0-9])?\.)+[a-z][a-z0-9-]*[a-z0-9]$", RegexOptions.IgnoreCase)]
    private static partial Regex HostName();
}
