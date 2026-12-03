using System.Text;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Catalog;

/// <summary>
/// One spelling for Georgian and Latin letters, so that "Vake" finds "ვაკე" and "ბინა ვაკე" finds "ბინა ვაკეში".
/// web/src/lib/latin.ts and the migration WholeMarket use the same table.
/// </summary>
public static class SearchText
{
    /// <summary>The national system of romanization, without its apostrophes.</summary>
    private static readonly Dictionary<char, string> Latin = new()
    {
        ['ა'] = "a", ['ბ'] = "b", ['გ'] = "g", ['დ'] = "d", ['ე'] = "e", ['ვ'] = "v", ['ზ'] = "z", ['თ'] = "t", ['ი'] = "i",
        ['კ'] = "k", ['ლ'] = "l", ['მ'] = "m", ['ნ'] = "n", ['ო'] = "o", ['პ'] = "p", ['ჟ'] = "zh", ['რ'] = "r", ['ს'] = "s",
        ['ტ'] = "t", ['უ'] = "u", ['ფ'] = "p", ['ქ'] = "k", ['ღ'] = "gh", ['ყ'] = "q", ['შ'] = "sh", ['ჩ'] = "ch", ['ც'] = "ts",
        ['ძ'] = "dz", ['წ'] = "ts", ['ჭ'] = "ch", ['ხ'] = "kh", ['ჯ'] = "j", ['ჰ'] = "h",
    };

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

    /// <summary>The words that must all be found.</summary>
    public static string[] Words(string? query) => Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>What a search for a listing looks in.</summary>
    public static string Of(Listing x)
    {
        var a = x.Attributes;
        return Normalize(string.Join(' ', new[] { x.Title, x.City, a.District, a.Make, a.Brand, a.Model, a.PartType, a.Subcategory, a.Size }
            .Where(t => !string.IsNullOrWhiteSpace(t)).Distinct()));
    }
}
