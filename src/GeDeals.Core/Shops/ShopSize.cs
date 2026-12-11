using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <param name="Unit">l, kg or piece.</param>
public readonly record struct ShopAmount(decimal Amount, string Unit);

/// <summary>How much is in one piece, from its title, and the price for one litre, kilo or piece (docs/TECHNICAL_SHOPS.md, section 4).</summary>
public static partial class ShopSize
{
    public const string Litre = "l", Kilo = "kg", Piece = "piece", M2 = "m2";

    /// <summary>Less than this in a field of a site is a number of pieces in the wrong unit.</summary>
    private const decimal LeastInField = 0.005m;

    /// <summary>So many litres or kilos in one piece are millilitres or grams in the wrong unit.</summary>
    private const decimal TooMuch = 100;

    /// <summary>So little in one portion: "10ც*2გრ" is a package of ten.</summary>
    private const decimal LargestPortion = 0.05m;

    /// <summary>Cheese and sausage of a whole kilo below this price for one kilo. The shop probably means 100 g, but none says so.</summary>
    private const decimal LeastForKilo = 4;

    /// <summary>
    /// Kinds in which a litre or a gram says how much is in it, although nobody compares them by it. Elsewhere "750L" are the lights of a chain.
    /// </summary>
    private static readonly IReadOnlySet<string> Measured =
        new[] { "food", "household", "pets", "health", ShopKinds.Other, "perfume", "fitness", "building-materials", "paint", "engine-oil", "car-care" }.SelectMany(ShopKinds.WithDescendants).ToHashSet();

    /// <summary>
    /// "2,0ლ", "930მლ", "900 გრ", "10ც". The "6" in "6x0.5 l" is the box of the supplier. Null without a size, or with two different ones.
    /// </summary>
    public static ShopAmount? Parse(string title)
    {
        // "47 ცალი x6035": a number behind the x, and no size of its own (liloshop.ge).
        if (Portions().Match(title) is { Success: true } portions && Amount().Match(title, portions.Groups["each"].Index) is { Success: true } size
            && ToAmount(size) is { Unit: Kilo, Amount: <= LargestPortion } each)
            return each with { Amount = each.Amount * int.Parse(portions.Groups["pieces"].Value, CultureInfo.InvariantCulture) };
        var found = Amount().Matches(title).Select(ToAmount).OfType<ShopAmount>().ToList();
        var measured = found.Where(a => a.Unit != Piece).Distinct().ToList();
        var sizes = measured.Count > 0 ? measured : found.Distinct().ToList();
        return sizes.Count == 1 ? sizes[0] : null;
    }

    /// <summary>The title wins. The field of the site counts only when the title says nothing.</summary>
    /// <param name="unit">As the site writes it: "ml", "pcs".</param>
    public static ShopAmount? Of(string title, decimal? amount, string? unit, ShopKind kind)
    {
        var read = Of(title, amount, unit);
        if (read is not { Unit: not Piece } size)
            return read;
        return !Measured.Contains(kind.Code) ? null
            : size.Amount < TooMuch ? size
            : kind.Unit is Litre or Kilo ? size with { Amount = size.Amount / 1000 } : null;
    }

    private static ShopAmount? Of(string title, decimal? amount, string? unit)
    {
        if (Parse(title) is { } size)
            return size;
        // Two different sizes in the title: the field is one of them, and nobody knows which.
        if (amount is not > 0 || Amount().Matches(title).Select(ToAmount).Any(a => a is not null))
            return null;
        return ToAmount(amount.Value, unit?.Trim().ToLowerInvariant() ?? "") is { } field && (field.Unit == Piece || field.Amount >= LeastInField) ? field : null;
    }

    /// <summary>The title without its size and without the box, for comparing names.</summary>
    public static string Without(string title) => Box().Replace(Amount().Replace(title, " "), " ");

    /// <summary>For one litre, kilo, piece or m². Null when the size is not known, or in another unit than the goods of this kind.</summary>
    public static (decimal Price, string Unit)? UnitPrice(decimal price, PriceFor priceFor, ShopAmount? size, string? kindUnit) => priceFor switch
    {
        PriceFor.Kg => (price, Kilo),
        PriceFor.Litre => (price, Litre),
        PriceFor.M2 => (price, M2),
        PriceFor.Piece when size is { Amount: > 0 } s && kindUnit is not null && (s.Unit == kindUnit || (s.Unit != Piece && kindUnit != Piece && kindUnit != M2)) =>
            (Math.Round(price / s.Amount, 4, MidpointRounding.AwayFromZero), s.Unit),
        _ => null,
    };

    /// <summary>"Salami 1.7 kg" for 4.00 GEL. No price for a kilo is worked out of that.</summary>
    public static bool IsProbablyFor100Grams(ShopItem item) =>
        item is { KindCode: "cheese" or "sausage", PriceFor: PriceFor.Piece, SizeUnit: Kilo, SizeAmount: >= 1 } && item.Price / item.SizeAmount < LeastForKilo;

    /// <summary>"930 ml", "2 l", "10 pieces".</summary>
    public static string Text(decimal amount, string unit) => unit switch
    {
        Litre when amount < 1 => $"{Number(amount * 1000)} ml",
        Kilo when amount < 1 => $"{Number(amount * 1000)} g",
        Piece => $"{Number(amount)} {(amount == 1 ? "piece" : "pieces")}",
        _ => $"{Number(amount)} {unit}",
    };

    private static string Number(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static ShopAmount? ToAmount(Match match)
    {
        // "5G" is a phone network.
        if (match.Groups["unit"].Value == "G" && match.Groups["number"].Value is "4" or "5")
            return null;
        var number = decimal.Parse(match.Groups["number"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        return number > 0 ? ToAmount(number, match.Groups["unit"].Value.ToLowerInvariant()) : null;
    }

    /// <summary>"0.250გ" and "0.33მლ" are kilos and litres: nothing is sold in less than a gram.</summary>
    private static ShopAmount? ToAmount(decimal number, string unit) => unit switch
    {
        "ლ" or "ლიტრი" or "ლიტრიანი" or "l" or "lt" or "ltr" or "л" => new(number, Litre),
        "მლ" or "ml" or "мл" => new(number < 1 ? number : number / 1000, Litre),
        "კგ" or "კილოგრამი" or "kg" or "кг" => new(number, Kilo),
        "გ" or "გრ" or "გრამი" or "g" or "gr" or "г" or "гр" => new(number < 1 ? number : number / 1000, Kilo),
        "ც" or "ცალი" or "ცალიანი" or "pcs" or "pc" or "шт" => new(number, Piece),
        _ => null,
    };

    /// <summary>A range ("9-14 კგ") says for whom a nappy is, not how much is in it.</summary>
    [GeneratedRegex(@"(?<![\d.,]|\d\s*[-–]\s*)(?<number>\d{1,5}(?:[.,]\d{1,3})?)\s*-?\s*(?<unit>ლიტრიანი|ლიტრი|კილოგრამი|გრამი|ცალიანი|ცალი|მლ|კგ|გრ|ლ|გ|ც|ml|ltr|lt|kg|gr|pcs|pc|l|g|мл|кг|гр|шт|л|г)(?![\p{L}\d²])", RegexOptions.IgnoreCase)]
    private static partial Regex Amount();

    [GeneratedRegex(@"(?<![\d.,])(?<pieces>\d{1,3})\s*(?:ცალი|ც|pcs)\s*[x*×х]\s*(?<each>\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Portions();

    /// <summary>What is left of "6x0.5 l" and "150 მლ x 24" without the size. The last one is the Cyrillic letter.</summary>
    [GeneratedRegex(@"(?<![\p{L}\d])(?:\d{1,3}\s*[x*×х](?=\s|$)|[x*×х]\s*\d{1,3}(?![\p{L}\d]))", RegexOptions.IgnoreCase)]
    private static partial Regex Box();
}
