using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Abroad;

/// <summary>What one line of "What to look for in the USA" is, in words that the APIs understand (docs/PLAN_0.11.md, section 4.2).</summary>
/// <param name="Barcode">13 digits of a Georgian product.</param>
/// <param name="Brand">With <see cref="Code"/>: a maker code, "LEGO" and "43240". With <see cref="Words"/>: a kind with a brand.</param>
/// <param name="Words">The model ("Apple iPhone 15 128GB"), the title of the product, or the owner's words.</param>
internal sealed partial record AbroadWanted(string? Barcode, string? Brand, string? Code, string? Words, IReadOnlyList<AbroadCondition> Conditions, decimal? MaxUsd)
{
    /// <summary>The product's own codes first: a barcode, then a maker code, then its model, then its title.</summary>
    /// <param name="model">"Apple iPhone 15, 128 GB" of <see cref="ShopModels"/>, when the product has a device key.</param>
    /// <param name="title">One title of the product, for one without any code.</param>
    /// <param name="kindName">The kind of a line made from a kind with a brand.</param>
    public static AbroadWanted Of(AbroadSearch search, ShopProduct? product, string? model, string? title, string? kindName)
    {
        var conditions = search.Conditions.Select(c => Enum.Parse<AbroadCondition>(c)).ToList();
        if (product is not null)
        {
            // Each source takes the first of them that it can use: eBay a barcode, Best Buy only a US one (section 4.2).
            var (maker, code) = product.ModelKey?.Split(':', 2) is [var m, { Length: > 0 } c] ? (product.Brand ?? m.ToUpperInvariant(), c.ToUpperInvariant()) : (null, null);
            return new(product.Barcode is { Length: 13 } barcode ? barcode : null, maker, code, model is null ? title : ModelWords(model), conditions, search.MaxUsd);
        }
        if (search.KindCode is not null)
            return new(null, search.Brand, null, $"{search.Brand} {kindName}".Trim(), conditions, search.MaxUsd);
        return new(null, null, null, search.Words, conditions, search.MaxUsd);
    }

    /// <summary>"Apple iPhone 15, 128 GB" as people search for it: "Apple iPhone 15 128GB".</summary>
    public static string ModelWords(string model) => Memory().Replace(model.Replace(",", ""), "$1$2");

    /// <summary>
    /// A UPC of 12 digits, for an EAN-13 of the USA or Canada (prefixes 000 to 019, 030 to 039, 060 to 099). Others have no UPC: 4600699506577 is
    /// Russian, and a 13-digit code of 100 to 139 has no 12-digit form.
    /// </summary>
    public static string? Upc(string? barcode) =>
        barcode is { Length: 13 } && barcode[0] == '0' && int.Parse(barcode[..3], CultureInfo.InvariantCulture) is var prefix
        && prefix is <= 19 or (>= 30 and <= 39) or (>= 60 and <= 99) ? barcode[1..] : null;

    [GeneratedRegex(@"\b(\d+)\s+(GB|TB|MM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Memory();
}
