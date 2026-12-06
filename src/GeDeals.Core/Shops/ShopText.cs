using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;

namespace GeDeals.Core.Shops;

/// <summary>
/// Words of shop titles. Shops glue signs to words ("/RC კოლა/0.5ლ"), so every sign ends a word, except a point or comma inside a number.
/// Everything of shops that compares words uses this, with Georgian in Latin letters.
/// </summary>
public static partial class ShopText
{
    public static string[] Words(string? text) =>
        SearchText.Words(Sign().Replace(Decimal().Replace(text ?? "", "."), " "));

    /// <summary>The same words in the letters of the title, in the same order.</summary>
    internal static string[] Originals(string? text) =>
        Sign().Replace(Decimal().Replace(text ?? "", "."), " ").ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// A word of a kind or a title without its ending. Georgian only in the first case: "სკამები" and "სკამი" are chairs, but "სკამის" is something of a
    /// chair. Russian in all cases, English in both numbers.
    /// </summary>
    internal static string Stem(string word) => word[0] switch
    {
        >= 'ა' and <= 'ჰ' => WithoutVowel(Cut(word, 3, "ები", "ი", "ა")),
        >= 'а' and <= 'ё' => Cut(word, 3, Russian),
        _ when !char.IsAsciiLetter(word[^1]) => word,
        _ when word.EndsWith("ies", StringComparison.Ordinal) && word.Length > 5 => word[..^3] + "y",
        _ when word.Length > 5 && (word.EndsWith("ches", StringComparison.Ordinal) || word.EndsWith("shes", StringComparison.Ordinal) || word.EndsWith("xes", StringComparison.Ordinal)) => word[..^2],
        _ when word.EndsWith("ss", StringComparison.Ordinal) => word,
        _ => Cut(word, 3, "s"),
    };

    /// <summary>"მაცივარი" loses a letter in "მაცივრები".</summary>
    internal static string WithoutVowel(string stem) => stem.Length > 4 && stem[^1] is 'რ' or 'ლ' or 'ნ' or 'r' or 'l' or 'n' && stem[^2] is 'ა' or 'ე' or 'a' or 'e' ? stem[..^2] + stem[^1] : stem;

    private static readonly string[] Russian = ["ами", "ями", "ого", "его", "ому", "ему", "ые", "ие", "ый", "ий", "ой", "ая", "яя", "ое", "ее", "ов", "ев", "ей", "ам", "ям", "ах", "ях", "ом", "ем", "ы", "и", "а", "я", "у", "ю", "е", "о", "ь"];

    /// <summary>The first ending that leaves enough.</summary>
    internal static string Cut(string word, int least, params string[] endings) =>
        Array.Find(endings, e => word.Length - e.Length >= least && word.EndsWith(e, StringComparison.Ordinal)) is { } ending ? word[..^ending.Length] : word;

    /// <summary>One space between the words.</summary>
    public static string Join(IEnumerable<string> words) => string.Join(' ', words);

    /// <summary>Every word, or one of its forms, begins a word of the text. In the middle of a word it does not count: "chocolate" has "cola" in it.</summary>
    /// <param name="searchText">Made of <see cref="Words"/>.</param>
    public static bool Has(string searchText, IEnumerable<string> words)
    {
        var text = " " + searchText;
        return words.All(w => Forms(w).Any(f => text.Contains(" " + f, StringComparison.Ordinal)));
    }

    /// <summary>A long word also without its ending. A maker or a model only as it is: "chanel" is no "chan".</summary>
    public static string[] Forms(string word) => ShopBrands.IsMakeOrModel(word) ? [word] : SearchText.Forms(word);

    /// <summary>"mac book" is "macbook": two neighbouring words whose joined form is a word of a kind, a maker or a model. Else the question as it is.</summary>
    public static string Joined(string question)
    {
        if (ShopSuggest.IsLink(question.Trim()))
            return question;
        var words = Words(question).ToList();
        var joined = false;
        for (var i = 0; i + 1 < words.Count; i++)
            if (words[i] + words[i + 1] is var one && (ShopKinds.IsWord(one) || ShopBrands.IsMakeOrModel(one)))
            {
                words[i] = one;
                words.RemoveAt(i + 1);
                joined = true;
            }
        return joined ? Join(words) : question;
    }

    [GeneratedRegex(@"(?<=\d)[.,](?=\d)")]
    private static partial Regex Decimal();

    [GeneratedRegex(@"(?!(?<=\d)\.(?=\d))[^\p{L}\p{Nd}]+")]
    private static partial Regex Sign();
}
