using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GeDeals.Core.Entities;

namespace GeDeals.Collectors;

/// <summary>
/// The residential property price index of Geostat: new flats and houses in Tbilisi (docs/research/external-evidence.md). Its files are small
/// spreadsheets with the years in row 3, the quarters I to IV in row 4 and one row "Total". Anything else is an error, never a guess.
/// </summary>
internal static partial class PriceIndex
{
    public const string FileType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string Page = "https://www.geostat.ge/en/modules/categories/698/residential-property-price-index";
    public const string YearBasis = "Same quarter of previous year = 100", QuarterBasis = "Previous quarter = 100";

    private const string Title = "Residential Property Price Index";
    private static readonly string[] Quarters = ["I", "II", "III", "IV"];
    private static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Link = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static string YearFile(string page) => File(YearLink().Match(page));
    public static string QuarterFile(string page) => File(QuarterLink().Match(page));

    /// <summary>The page links to geostat.ge, which only redirects to this host.</summary>
    private static string File(Match link) => link.Success ? "https://www.geostat.ge" + link.Groups[1].Value : throw new FormatException("The link to the file is missing.");

    [GeneratedRegex("""<span>\s*RPPI over the same quarter of the previous year\s*</span>.*?href=['"]https://(?:www\.)?geostat\.ge(/media/\d+/[\w.-]+\.xlsx)['"]""", RegexOptions.Singleline)]
    private static partial Regex YearLink();

    [GeneratedRegex("""<span>\s*RPPI over the previous quarter\s*</span>.*?href=['"]https://(?:www\.)?geostat\.ge(/media/\d+/[\w.-]+\.xlsx)['"]""", RegexOptions.Singleline)]
    private static partial Regex QuarterLink();

    /// <param name="basis">What 100 means. It is in the title and tells the two files apart.</param>
    /// <returns>The newest quarter, like "2026-Q3", and the change in percent.</returns>
    public static (string Period, string ChangePct) Latest(byte[] file, string basis, DateOnly today)
    {
        var rows = Open(file, zip => Rows(zip, Strings(zip), "xl/worksheets/sheet1.xml"));
        var title = rows.GetValueOrDefault(1)?.GetValueOrDefault("A") ?? "";
        if (!title.Contains(Title) || !title.Contains(basis))
            throw new FormatException("The title is another one.");
        var (years, quarters) = (rows.GetValueOrDefault(3) ?? [], rows.GetValueOrDefault(4) ?? []);
        var total = rows.Values.FirstOrDefault(r => r.GetValueOrDefault("A") == "Total") ?? throw new FormatException("The row with the total is missing.");

        (int Year, int Quarter, decimal Value)? latest = null;
        var (year, quarter) = (0, 0);
        foreach (var (column, label) in quarters)
        {
            // A year stands only above its first quarter.
            var (lastYear, lastQuarter) = (year, quarter);
            year = years.TryGetValue(column, out var text) && int.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number : lastYear;
            quarter = Array.IndexOf(Quarters, label) + 1;
            if (quarter == 0 || year < 2000 || (lastYear > 0 && 4 * year + quarter != 4 * lastYear + lastQuarter + 1))
                throw new FormatException("The quarters are not in order.");
            if (decimal.TryParse(total.GetValueOrDefault(column), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                latest = (year, quarter, value);
        }
        if (latest is not { Value: > 50 and < 150 } found)
            throw new FormatException("There is no usable number.");
        var period = $"{found.Year}-Q{found.Quarter}";
        return ExternalFact.EndOfQuarter(period) < today
            ? (period, (found.Value - 100).ToString("0.##", CultureInfo.InvariantCulture)) : throw new FormatException("The quarter is not over.");
    }

    /// <summary>All sheets by their title, in their order.</summary>
    public static List<(string Title, Dictionary<int, Dictionary<string, string>> Rows)> Sheets(byte[] file) => Open(file, zip =>
    {
        var parts = Part(zip, "xl/_rels/workbook.xml.rels").Elements().ToDictionary(r => (string)r.Attribute("Id")!, r => (string)r.Attribute("Target")!);
        var strings = Strings(zip);
        return Part(zip, "xl/workbook.xml").Descendants(X + "sheet").Select(s => (((string)s.Attribute("name")!).Trim(), Rows(zip, strings, "xl/" + parts[(string)s.Attribute(Link + "id")!]))).ToList();
    });

    private static T Open<T>(byte[] file, Func<ZipArchive, T> read)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(file));
            return read(zip);
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or ArgumentException or KeyNotFoundException)
        {
            throw new FormatException("The file cannot be read.", e);
        }
    }

    private static List<string> Strings(ZipArchive zip) =>
        [.. Part(zip, "xl/sharedStrings.xml").Elements(X + "si").Select(s => string.Concat(s.Descendants(X + "t").Select(t => t.Value)))];

    /// <summary>Row number, then column to text. Cells without a value are left out.</summary>
    private static Dictionary<int, Dictionary<string, string>> Rows(ZipArchive zip, List<string> strings, string sheet) =>
        Part(zip, sheet).Descendants(X + "row").ToDictionary(r => (int)r.Attribute("r")!, r => r.Elements(X + "c")
            .Where(c => c.Element(X + "v") is not null)
            .ToDictionary(c => ((string)c.Attribute("r")!).TrimEnd([.. "0123456789"]), c =>
                ((string?)c.Attribute("t") == "s" ? strings[(int)c.Element(X + "v")!] : c.Element(X + "v")!.Value).Trim()));

    private static XElement Part(ZipArchive zip, string name)
    {
        using var stream = (zip.GetEntry(name) ?? throw new FormatException($"{name} is missing.")).Open();
        return XElement.Load(stream);
    }
}
