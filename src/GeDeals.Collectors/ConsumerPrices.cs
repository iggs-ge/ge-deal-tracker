using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// What goods cost in the whole country, by Geostat (docs/PLAN_0.8.md, sections 4.5 and 8): average prices of about 100 goods, and how the price of
/// about 270 goods changed from month to month.
/// </summary>
internal static partial class ConsumerPrices
{
    public const string Page = "https://www.geostat.ge/en/modules/categories/26/cpi-inflation", Api = "https://prices-api.geostat.ge/api/";

    /// <summary>The first month with average prices.</summary>
    public static readonly DateOnly FirstMonth = new(2020, 1, 1);

    private const int FewestGoods = 100;
    private static readonly string[] Months = ["I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII"];

    public static string Period(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static string AveragesUrl(DateOnly month) => $"{Api}avg-prices?year={month.Year}&month={month.Month}";

    /// <summary>The address changes with each month.</summary>
    public static string ChangesFile(string page) =>
        Link().Match(page) is { Success: true } link ? "https://www.geostat.ge" + link.Groups[1].Value : throw new FormatException("The link to the file is missing.");

    [GeneratedRegex("""<span>\s*Consumer Price Detail Indices Compared to the Previous Month\s*</span>(?:(?!<span>\s*Consumer).)*?href=['"]https://(?:www\.)?geostat\.ge(/media/\d+/[\w.%-]+\.xlsx)['"]""", RegexOptions.Singleline)]
    private static partial Regex Link();

    /// <summary>The newest month with numbers.</summary>
    public static DateOnly Latest(JsonObject answer) =>
        (answer["year"].Number(), answer["month"].Number()) is ( >= 2020 and < 2100 and var year, >= 1 and <= 12 and var month)
            ? new((int)year, (int)month, 1) : throw new FormatException("The month is missing.");

    /// <returns>"Egg|10 piece" to the price in GEL. Goods that nobody sells in this month have none.</returns>
    public static Dictionary<string, string> Averages(JsonNode? answer)
    {
        var goods = answer is JsonArray ? answer.Objects().ToList() : throw new FormatException("The goods are missing.");
        var prices = goods.Where(g => g["price"].Number() > 0).ToDictionary(g => $"{Name(g["product_name_en"].Text())}|{g["unit_of_measure_en"].Text()?.Trim()}", g => Text(g["price"].Number()!.Value));
        return prices.Keys.All(k => k.Split('|') is [{ Length: > 0 }, { Length: > 0 }]) ? prices : throw new FormatException("A price has no name or unit.");
    }

    /// <summary>A sheet for each year: the names in column C, the months in row 3. An index of 100 is no change.</summary>
    /// <returns>The name of the goods, then "2026-11" to the index.</returns>
    public static Dictionary<string, Dictionary<string, string>> Changes(byte[] file)
    {
        var result = new Dictionary<string, Dictionary<string, string>>();
        foreach (var (title, rows) in PriceIndex.Sheets(file).Where(s => s.Rows.Count > 0))
        {
            if (!int.TryParse(title, CultureInfo.InvariantCulture, out var year) || year is < 2000 or > 2100)
                throw new FormatException("A sheet is no year.");
            var head = rows.GetValueOrDefault(3) ?? [];
            if (head.GetValueOrDefault("C") != "Items" || Enumerable.Range(0, Months.Length).Any(i => head.GetValueOrDefault(Column(i)) is { } month && month != Months[i]))
                throw new FormatException("The months are not where they were.");
            foreach (var row in rows.Where(r => r.Key > 3 && r.Value.ContainsKey("B")).Select(r => r.Value))
                if (row.GetValueOrDefault("C") is { } name)
                    for (var i = 0; i < Months.Length; i++)
                        if (decimal.TryParse(row.GetValueOrDefault(Column(i)), NumberStyles.Float, CultureInfo.InvariantCulture, out var index) && index is > 10 and < 1000)
                        {
                            if (!result.TryGetValue(Name(name), out var changes))
                                result[Name(name)] = changes = [];
                            changes.TryAdd($"{year}-{i + 1:00}", Text(index));
                        }
        }
        return result.Count >= FewestGoods ? result : throw new FormatException("The goods are missing.");
    }

    private static string Column(int month) => ((char)('D' + month)).ToString();

    private static string Text(decimal number) => number.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>The years write one name in several ways.</summary>
    private static string Name(string? name) => Spaces().Replace((name ?? "").Replace('’', '\'').Replace('`', '\''), " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
