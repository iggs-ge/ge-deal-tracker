using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Catalog;

/// <summary>
/// What a listing is called in English. Georgian titles stay as they are stored: they only help to find it on the site. It knows only the
/// places of category-tree.json. The web app (web/src/lib/listing.ts, the same rules) reads them from the database, so a place that a site
/// has added has its name there, and is "Other goods" in messages and in the extension.
/// </summary>
public static partial class ListingName
{
    private static readonly Dictionary<string, CategoryNode> Places = CategorySeed.Flatten().ToDictionary(n => n.Node.Code, n => n.Node);
    private static readonly ILookup<string?, CategoryNode> Below = Places.Values.ToLookup(n => n.ParentCode);
    private static readonly Dictionary<string, string[]> Nouns = Places.Values.ToDictionary(n => n.Code, n => NounsOf(n.LabelKa));

    /// <summary>"2-room flat, 61 m², Vake". Other things keep a title in Latin letters, the rest is named by its category, make, model and size.</summary>
    public static string Of(Listing x)
    {
        var a = x.Attributes;
        if (x.Category == Categories.RealEstate && x.AreaM2 is not null
            && CategoryCatalog.Get(x.Category).Fields.Single(f => f.Key == "propertyType").Options!.FirstOrDefault(o => o.Value == a.PropertyType) is { } type)
            return Join(a.Rooms is null ? type.Label : $"{a.Rooms}-room {type.Label.ToLowerInvariant()}", Number(x.AreaM2) + " m²", SearchText.Romanize(a.District ?? x.City));
        if (x.Title.All(c => !char.IsLetter(c) || c <= LastLatinLetter))
            return x.Title;
        var product = $"{a.Make ?? a.Brand} {a.Model} {a.Year}".Trim();
        var place = Places.GetValueOrDefault(x.CategoryCode ?? "");
        var kind = place is null or { Code: "other" } ? CategoryCatalog.Get(x.Category).Label
            : product != "" || x.Category is not (Categories.Electronics or Categories.General) ? place.LabelEn
            : Below[place.Code].Where(n => IsNamed(Nouns[n.Code].Except(Nouns[place.Code]))).ToList() is [var only] && !Set().IsMatch(x.Title) ? only.LabelEn
                : (IsNamed(Nouns[place.Code]) ? "" : "Something in ") + place.LabelEn;
        // Several things in one ad are not one of them.
        bool IsNamed(IEnumerable<string> nouns) => nouns.Any(noun => Regex.IsMatch(x.Title, noun));
        return Join(x.Category == Categories.Cars && product != "" ? null : kind, SearchText.Romanize(product), a.Size, a.StorageGb is null ? null : $"{a.StorageGb} GB");
    }

    /// <summary>
    /// "მაცივრები" is also "მაცივარი" in a title: without its ending, and with the vowel that the plural loses. A place can hold other things
    /// too (a case among the phones), so a title without any of these words is only "something in" it.
    /// </summary>
    private static string[] NounsOf(string georgian) =>
        [.. JoiningWords().Split(georgian).Select(part => Ending().Replace(part.Split(' ')[^1], "")).Where(noun => noun.Length >= 3)
            .Select(noun => LostVowel().Replace(noun, "$1[აეო]?$2"))];

    [GeneratedRegex("გარნიტურ|კომპლექტ|სამეულ")]
    private static partial Regex Set();

    [GeneratedRegex(", | და ")]
    private static partial Regex JoiningWords();

    [GeneratedRegex("(ები|ი|ა)$")]
    private static partial Regex Ending();

    [GeneratedRegex("([^აეიოუ])([ლმნრ])$")]
    private static partial Regex LostVowel();

    private const char LastLatinLetter = 'ɏ';

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string? Number(decimal? value) => value?.ToString("#,0.#", CultureInfo.InvariantCulture);
}
