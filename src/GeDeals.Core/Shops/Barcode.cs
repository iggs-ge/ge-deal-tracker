namespace GeDeals.Core.Shops;

public static class Barcode
{
    /// <summary>
    /// 8 or 13 digits with a right check digit; 12 digits get a 0 in front. Null when it is none, or a number that the shop gave itself: those
    /// begin with 2 and mean another thing in each shop.
    /// </summary>
    public static string? Parse(string? text)
    {
        var code = text?.Trim() ?? "";
        if (code.Length is not (8 or 12 or 13) || !code.All(char.IsAsciiDigit) || code[0] == '2' || code.All(c => c == '0'))
            return null;
        var sum = 0;
        for (var i = 0; i < code.Length - 1; i++)
            sum += (code[^(i + 2)] - '0') * (i % 2 == 0 ? 3 : 1);
        if ((10 - sum % 10) % 10 != code[^1] - '0')
            return null;
        code = code.Length == 12 ? "0" + code : code;
        return code.StartsWith("02", StringComparison.Ordinal) && code.Length == 13 ? null : code;
    }

    /// <summary>The code of the maker when it is a barcode. One of 8 digits can be right by chance: 68838782 is a shoe of Puma.</summary>
    public static string? OfMaker(string? makerCode) => makerCode?.Trim().Length is 12 or 13 ? Parse(makerCode) : null;
}
