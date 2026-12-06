using System.Text;
using System.Text.RegularExpressions;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Catalog;

/// <summary>
/// One spelling for Georgian and Latin letters, so that "Vake" finds "ვაკე" and "ბინა ვაკე" finds "ბინა ვაკეში".
/// web/src/lib/latin.ts and the migration WholeMarket use the same table.
/// </summary>
public static partial class SearchText
{
    private const int StemFrom = 5, ShortestStem = 4;

    /// <summary>The national system of romanization, without its apostrophes.</summary>
    private static readonly Dictionary<char, string> Latin = new()
    {
        ['ა'] = "a", ['ბ'] = "b", ['გ'] = "g", ['დ'] = "d", ['ე'] = "e", ['ვ'] = "v", ['ზ'] = "z", ['თ'] = "t", ['ი'] = "i",
        ['კ'] = "k", ['ლ'] = "l", ['მ'] = "m", ['ნ'] = "n", ['ო'] = "o", ['პ'] = "p", ['ჟ'] = "zh", ['რ'] = "r", ['ს'] = "s",
        ['ტ'] = "t", ['უ'] = "u", ['ფ'] = "p", ['ქ'] = "k", ['ღ'] = "gh", ['ყ'] = "q", ['შ'] = "sh", ['ჩ'] = "ch", ['ც'] = "ts",
        ['ძ'] = "dz", ['წ'] = "ts", ['ჭ'] = "ch", ['ხ'] = "kh", ['ჯ'] = "j", ['ჰ'] = "h",
    };

    /// <summary>Countries and other values of myauto.ge that nobody understands letter by letter. web/src/lib/latin.ts has the same table.</summary>
    private static readonly Dictionary<string, string> English = new()
    {
        ["საქართველო"] = "Georgia", ["გერმანია"] = "Germany", ["ჰოლანდია"] = "Netherlands", ["აშშ"] = "USA", ["იაპონია"] = "Japan",
        ["გზაში საქ.-სკენ"] = "On the way to Georgia", ["სხვა"] = "Other", ["რუსეთი"] = "Russia", ["საზღვარგარეთი"] = "Abroad",
        ["რუსთავის ავტობაზრობა"] = "Rustavi car market", ["ინგლისი"] = "England", ["ევროპა"] = "Europe", ["დუბაი"] = "Dubai", ["იტალია"] = "Italy",
        ["ირლანდია"] = "Ireland", ["საფრანგეთი"] = "France", ["ესპანეთი"] = "Spain", ["სამხ. კორეა"] = "South Korea", ["უკრაინა"] = "Ukraine",
        ["ჩინეთი"] = "China", ["კანადა"] = "Canada", ["თურქეთი"] = "Turkey", ["პოლონეთი"] = "Poland", ["სომხეთი"] = "Armenia",
        ["ფოთის გეზ-ი"] = "Poti free zone", ["ბათუმის გეზ-ი"] = "Batumi free zone", ["კავკასიის ავტომარკეტი"] = "Caucasus Auto Market",
    };

    internal static bool IsGeorgian(char letter) => Latin.ContainsKey(letter);

    /// <summary>Lower-case Latin letters, single spaces.</summary>
    public static string Normalize(string? text)
    {
        var result = new StringBuilder();
        foreach (var c in (text ?? "").ToLowerInvariant())
        {
            if (Latin.TryGetValue(c, out var latin))
                result.Append(latin);
            else if (!char.IsWhiteSpace(c))
                result.Append(c);
            else if (result.Length > 0 && result[^1] != ' ')
                result.Append(' ');
        }
        return result.ToString().TrimEnd();
    }

    /// <summary><see cref="Normalize"/> of a column, as SQL.</summary>
    public static string NormalizeSql(string column)
    {
        var single = Latin.Where(l => l.Value.Length == 1).ToList();
        return Latin.Except(single).Aggregate($"translate(lower({column}), '{string.Concat(single.Select(l => l.Key))}', '{string.Concat(single.Select(l => l.Value))}')",
            (sql, l) => $"replace({sql}, '{l.Key}', '{l.Value}')");
    }

    /// <summary>How a Georgian name is written in English: "დიდი დიღომი" is "Didi Dighomi". Empty without a name.</summary>
    public static string Romanize(string? text) => string.Join(", ", (text ?? "").Split(", ").Select(part => English.GetValueOrDefault(part) ?? ToLatin(part)));

    private static string ToLatin(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text)
            result.Append(!Latin.TryGetValue(c, out var latin) ? c.ToString()
                : result.Length == 0 || result[^1] is ' ' or '-' ? char.ToUpperInvariant(latin[0]) + latin[1..] : latin);
        return result.ToString();
    }

    /// <summary>The words that must all be found.</summary>
    public static string[] Words(string? query) => Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// A question, and then other ways in which people write Georgian in Latin letters: "qurtuki" for "kurtuki", "wyali" for "tsqali", "kveli" for "qveli", "telefoni" for "teleponi".
    /// Only for a question that finds nothing, because the same letters are right in other words.
    /// </summary>
    public static IEnumerable<string> Spellings(string question)
    {
        var text = question.ToLowerInvariant();
        return new[] { question, Respell(text, "k"), Respell(text, "q") }.Distinct();
    }

    /// <param name="k">What K stands for, but not in "kg".</param>
    private static string Respell(string text, string k) =>
        OtherLetters().Replace(text, m => m.Value switch { "q" => "k", "y" => "q", "x" => "kh", "j" => "zh", "f" => "p", "k" => k, _ => "ts" });

    [GeneratedRegex("[qyxjwf]|c(?!h)|k(?![gh])")]
    private static partial Regex OtherLetters();

    /// <summary>A long word also without its ending ("tires", and "ვაკეში", which is "vakeshi").</summary>
    public static string[] Forms(string word) =>
        word.Length < StemFrom ? [word]
            : word.Length > StemFrom && word.EndsWith("shi", StringComparison.Ordinal) ? [word, word[..^3]]
            : [word, word[..^1], word[..Math.Max(ShortestStem, word.Length - 2)]]; // "cha" of "chair" is in too many words

    /// <summary>What a search for a listing looks in.</summary>
    public static string Of(Listing x)
    {
        var a = x.Attributes;
        return Normalize(string.Join(' ', new[] { x.Title, x.City, a.District, a.Make, a.Brand, a.Model, a.PartType, a.Subcategory, a.Size }
            .Where(t => !string.IsNullOrWhiteSpace(t)).Distinct()));
    }
}
