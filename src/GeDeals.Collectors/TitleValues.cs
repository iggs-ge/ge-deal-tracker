using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// What a title of goods says in words: the measure that decides which ones are alike, how many pieces there are, and whether it is for sale.
/// Null when it does not say, or says two different things.
/// </summary>
public static partial class TitleValues
{
    /// <summary>"205/55 R16" for tires, "160x200" for beds and the like.</summary>
    public static string? Size(string title)
    {
        var tires = Tire().Matches(title).Select(m => $"{m.Groups[1]}/{m.Groups[2]} R{m.Groups[3]}");
        var flat = Flat().Matches(title).Select(m => $"{m.Groups[1]}x{m.Groups[2]}");
        return tires.Concat(flat).Distinct().ToList() is [var size] ? size : null;
    }

    public static int? Quantity(string title) =>
        Pieces().Matches(title).Select(m => int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture)).Distinct().ToList() is [> 0 and var count]
            ? count : null;

    /// <summary>
    /// For sites without this field. Their sections for goods also hold repairs and rentals, whose "price" is not one of a thing. The same words
    /// are in the migration GoodsAndServices.
    /// </summary>
    public static DealType DealOf(string title) =>
        ForSale().IsMatch(title) ? DealType.Sale : Rental().IsMatch(title) ? DealType.Rent : Service().IsMatch(title) ? DealType.Unknown : DealType.Sale;

    /// <summary>Also "free": a thing with a service, as in "free delivery".</summary>
    [GeneratedRegex(@"\b(?:იყიდება|ვყიდი|უფასო|უფასოდ|продаю|продам|продается|продаётся|бесплатно|бесплатная)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForSale();

    [GeneratedRegex(@"\b(?:ქირავდება|გაქირავდება|გაქირავება|ვაქირავებ|сдается|сдаётся|сдаю|аренда|прокат|for rent)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Rental();

    /// <summary>Whole words only: "repaired" and "with installation" are said of things. So are "+ installation" and "under repair".</summary>
    [GeneratedRegex(@"(?<!\+\s?|под\s)\b(?:შეკეთება|რემონტი|მონტაჟი|ჩაბარება|მომსახურება|დამზადება|გადაზიდვა|გაწმენდა|დასუფთავება|ремонт|установка|монтаж)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Service();

    /// <summary>
    /// "205/55 R16" in all its spellings: also "205/55/16" and "205 55 16". R in Latin, Cyrillic or Georgian letters. Only widths, heights and
    /// rims that exist, because three numbers can also be a phone number.
    /// </summary>
    [GeneratedRegex(@"(?<!\d)([1-3]\d5)[\s/-]{1,3}([2-8]\d)(?:[\s/-]{0,3}z?[rрრ]\s?|[\s/-]{1,3})(1[2-9]|2[0-4])(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tire();

    /// <summary>Two measures only: a third one makes it a box. The sign is x, its Cyrillic twin, × or *.</summary>
    [GeneratedRegex(@"(?<![\d.,]|[xх×*]\s?)(\d{2,3})\s?[xх×*]\s?(\d{2,3})(?![\d.,]|\s?[xх×*])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Flat();

    /// <summary>"4 ცალი", "4 шт", "4 pcs", "კომპლექტი 4", "комплект 4", "set of 4".</summary>
    [GeneratedRegex(@"(?<![\d.,/])(?<n>\d{1,2})\s?(?:ცალი|შტუკა|шт|pcs)|(?:კომპლექტი|комплект|set of)\s(?<n>\d{1,2})(?![\d.,/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pieces();
}
