using System.Text.RegularExpressions;

namespace GeDeals.Core.Catalog;

/// <summary>Takes phone numbers out of texts before they are stored.</summary>
public static partial class PhoneNumbers
{
    private const string Groups = "5[0-9]{2}(?:%20|[-_.+ ])(?:[0-9]{2}(?:%20|[-_.+ ])[0-9]{2}(?:%20|[-_.+ ])[0-9]{2}|[0-9]{3}(?:%20|[-_.+ ])?[0-9]{3})";
    private const string Country = "(?:(?:%2B|[+])?995(?:%20|[-_.+ ])?)?";

    /// <summary>
    /// 9 or more digits. Between two of them up to five characters that are not letters ("599 - 12 - 34 - 56").
    /// This also hits some lists of other numbers, which is accepted.
    /// </summary>
    public static string RedactAll(string text) => PhoneLike().Replace(text, "[...]");

    public static bool IsIn(string text) => PhoneLike().IsMatch(text);

    /// <summary>For titles of shops, which are full of numbers: only a Georgian mobile number, 9 digits from 5 on.</summary>
    public static string RedactMobile(string text) => Mobile().Replace(text, "[...]");

    /// <summary>In one piece only where it is not the whole part of an address: that is the number of an ad.</summary>
    public static string RedactInAddress(string url) => MobileInAddress().Replace(url, "%5B...%5D");

    /// <summary>", +" starts a new number.</summary>
    [GeneratedRegex(@"\d(?:(?!,\s*\+)[^\p{L}\d]{0,5}\d){8,}")]
    private static partial Regex PhoneLike();

    [GeneratedRegex($"(?<![0-9]){Country}(?:5[0-9]{{8}}|{Groups})(?![0-9A-Za-z])", RegexOptions.IgnoreCase)]
    private static partial Regex Mobile();

    [GeneratedRegex($"(?<![0-9]){Country}(?:(?<![/=])5[0-9]{{8}}|{Groups})(?![0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex MobileInAddress();
}
