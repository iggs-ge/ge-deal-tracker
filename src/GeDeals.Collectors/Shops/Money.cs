using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>An amount as a shop writes it.</summary>
/// <param name="Currency">GEL, EUR, USD or another code. Null: neither a code nor a sign stands there.</param>
/// <param name="From">"From 110 ₾", "110 ₾ - 200 ₾": the lowest of several.</param>
/// <param name="For">What stands behind it: "19 ₾ / კგ".</param>
internal sealed partial record Money(decimal Amount, string? Currency, bool From = false, PriceFor? For = null)
{
    private static readonly (string Code, string[] Signs)[] Signs =
    [
        (ShopMoney.Gel, ["₾", "GEL", "ლარი", "ლარად", "ლ."]), ("EUR", ["€", "EUR"]), ("USD", ["$", "USD"]), ("RUB", ["₽", "RUB", "руб"]), ("GBP", ["£", "GBP"]), ("TRY", ["₺", "TRY"]),
    ];

    /// <summary>
    /// "1.999 ₾" and "1,999" are 1999, "9.90" is 9.9: a sign and exactly three digits are thousands. Null: there is no amount, or it is not clear which of several counts.
    /// </summary>
    /// <param name="decimals">3: the shop writes three digits behind the point.</param>
    public static Money? Parse(string? text, int? decimals = null)
    {
        if (text is null)
            return null;
        text = Joiner().Replace(text, "");
        var found = Number().Matches(text);
        if (found.Count == 0)
            return null;
        var amounts = found.Select(m => Value(m.Value, decimals)).ToList();
        var range = found.Count == 2 && Dash().IsMatch(text[(found[0].Index + found[0].Length)..found[1].Index]);
        if (amounts.Contains(null) || (found.Count > 1 && !range))
            return null;
        var currencies = Signs.Where(s => s.Signs.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase))).Select(s => s.Code).ToList();
        if (currencies.Count > 1)
            return null; // nobody can say which of them the amount has
        var behind = text[(found[^1].Index + found[^1].Length)..];
        return new(range ? Math.Min(amounts[0]!.Value, amounts[1]!.Value) : amounts[0]!.Value, currencies.FirstOrDefault(),
            (range && amounts[0] != amounts[1]) || LowestOf().IsMatch(text), Slash().Match(behind) is { Success: true } unit ? UnitOf(unit.Groups[1].Value) : null);
    }

    private static decimal? Value(string number, int? decimals)
    {
        number = Space().Replace(number, "");
        var last = number.LastIndexOfAny(['.', ',']);
        var behind = last < 0 ? 0 : number.Length - last - 1;
        if (last >= 0 && (behind != 3 || decimals == 3 || number.StartsWith("0.", StringComparison.Ordinal) || number.StartsWith("0,", StringComparison.Ordinal)))
            number = Sign().Replace(number[..last], "") + "." + number[(last + 1)..];
        else
            number = Sign().Replace(number, "");
        return decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    /// <summary>Null: the word is no unit that we know. A metre is a unit that we do not compare.</summary>
    public static PriceFor? UnitOf(string? text) => text?.Trim().Trim('/', '.', ' ').ToLowerInvariant() switch
    {
        "ც" or "ცალი" or "ცალზე" or "ერთეული" or "piece" or "pcs" or "pc" or "шт" => PriceFor.Piece,
        "კგ" or "კილოგრამი" or "kg" or "кг" => PriceFor.Kg,
        "ლ" or "ლიტრი" or "l" or "л" => PriceFor.Litre,
        "მ²" or "მ2" or "კვ.მ" or "კვმ" or "კვ. მ" or "კვ/მ" or "m²" or "m2" or "м²" or "м2" => PriceFor.M2,
        "ნაკრ" or "ნაკრები" or "კომპლექტი" or "set" or "комплект" => PriceFor.Set,
        "მ" or "მეტრი" or "გრძ.მ" or "გრძ. მ" or "m" or "м" or "метр" => PriceFor.NotSaid,
        _ => null,
    };

    /// <summary>A floor, a tile, a cable, a hose or cloth: without a word nobody knows if the price is for one, for a metre or for a box. A cable with a short length is one piece.</summary>
    public static bool NeedsUnit(string title, string? category)
    {
        var text = $"{title} {category}";
        return ((Area().IsMatch(text) || PorcelainTile().IsMatch(text)) && !ForArea().IsMatch(title)) || (ByLength().IsMatch(text) && !Piece().IsMatch(title));
    }

    [GeneratedRegex("[​-‍⁠﻿]")]
    private static partial Regex Joiner();

    [GeneratedRegex(@"\d{1,3}(?:[\s'’]\d{3})+(?:[.,]\d{1,2})?(?!\d)|\d{1,3}(?:[.,]\d{3})+(?:[.,]\d{1,2})?(?!\d)|\d+(?:[.,]\d{1,4})?")]
    private static partial Regex Number();

    [GeneratedRegex(@"^\D*[-–—]\D*$")]
    private static partial Regex Dash();

    [GeneratedRegex(@"(?<!\p{L})from(?!\p{L})|-\s?დან|(?<!\p{L})от(?!\p{L})", RegexOptions.IgnoreCase)]
    private static partial Regex LowestOf();

    [GeneratedRegex(@"/\s*(\p{L}+[\d²]?(?:\.\s?\p{L}+)?)")]
    private static partial Regex Slash();

    [GeneratedRegex(@"\s|['’]")]
    private static partial Regex Space();

    [GeneratedRegex("[.,]")]
    private static partial Regex Sign();

    [GeneratedRegex(@"(?<!\p{L})(?:ლამინატ|ლამინირებული იატაკ|პარკეტ|კერამოგრანიტ|მეტლახ|ფილა(?!\p{L})|ფილები|ხალიჩის საფარ|ლინოლეუმ|laminate|parquet|porcelain tile|floor tile|wall tile|ламинат|паркет|плитка(?!\p{L}))", RegexOptions.IgnoreCase)]
    private static partial Regex Area();

    /// <summary>Porcelain alone can be a cup. With a size such as 60x120 it is a tile.</summary>
    [GeneratedRegex(@"^(?=.*(?:პორცელან|porcelain)).*(?<!\d)\d{2,4}\s?[xхX×*]\s?(?:[6-9]\d|\d{3,4})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex PorcelainTile();

    /// <summary>What cleans or fixes a floor is sold by the piece.</summary>
    [GeneratedRegex("საწმენდ|გამწმენდ|საპრიალებ|ლაქი|წებო|საჭრელ|cleaner|glue|cutter|клей|лак|чист", RegexOptions.IgnoreCase)]
    private static partial Regex ForArea();

    [GeneratedRegex(@"(?<!\p{L})(?:კაბელი(?!\p{L})|კაბელები|სადენი(?!\p{L})|სადენები|შლანგი|შლანგები|ქსოვილი|ქსოვილები|cables?(?!\p{L})|hose(?!\p{L})|fabric(?!\p{L})|кабель|шланг|ткань)", RegexOptions.IgnoreCase)]
    private static partial Regex ByLength();

    /// <summary>"0.5m", "1.5მ", or a cable with plugs.</summary>
    [GeneratedRegex(@"(?<![\d.,])(?:\d|[0-4]?\d|50)(?:[.,]\d+)?\s*(?:m|მ|м|cm|სმ|см|ft|მეტრ\p{L}*|meters?)(?![\p{L}\d²])|hdmi|usb|type-?c|lightning|vga|displayport|patch|aux|jack|sata|rca", RegexOptions.IgnoreCase)]
    private static partial Regex Piece();
}
