using System.Text.RegularExpressions;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Shops;

/// <summary>English names for things whose titles are Georgian. They are made of facts only. The title of the site always stands next to them.</summary>
public static partial class ShopNames
{
    /// <param name="Kinds">Null: for every kind.</param>
    private sealed record Detail(string Name, string[][] Words, string[]? Kinds = null);

    private static readonly Detail[] Details =
    [
        new("without sugar", Words("უშაქრო", "შაქრის გარეშე", "sugar free", "zero", "ზერო")),
        new("gluten free", Words("უგლუტენო", "გლუტენის გარეშე", "gluten free")),
        new("lactose free", Words("ულაქტოზო", "ლაქტოზის გარეშე", "lactose free")),
        new("black", Words("შავი", "ბლექი", "black"), ["cola", "bread", "tea"]),
        new("green", Words("მწვანე", "green"), ["tea"]),
        new("white", Words("თეთრი", "white"), ["bread", "wine"]),
        new("red", Words("წითელი", "red"), ["wine"]),
    ];

    /// <summary>"Milk, Atena, 3.2%, 1 l". A title without Georgian letters says more than that, except for food.</summary>
    /// <param name="title">Of one of its items.</param>
    public static string Of(ShopProduct product, string title)
    {
        var kind = ShopKinds.Get(product.KindCode);
        return kind.Unit is null && !Georgian().IsMatch(title) && Latin().IsMatch(title) ? title
            : string.Join(", ", new[]
            {
                kind.Name, product.Brand, product.Detail, product.SizeAmount is { } amount && product.SizeUnit is { } unit ? ShopSize.Text(amount, unit) : null,
                kind.Unit is null ? product.ModelCode : null,
            }.OfType<string>());
    }

    /// <summary>"3.2%", "without sugar". Null when the title says nothing of this.</summary>
    internal static string? DetailOf(ShopKind kind, string title)
    {
        if (kind.Unit is null)
            return null;
        var words = ShopText.Words(title).ToHashSet();
        var found = Details.Where(d => (d.Kinds is null || d.Kinds.Contains(kind.Code)) && d.Words.Any(w => w.All(words.Contains))).Select(d => d.Name);
        var percent = Percent().Match(title);
        return string.Join(", ", percent.Success ? found.Prepend(percent.Groups[1].Value.Replace(',', '.') + "%") : found) is { Length: > 0 } text ? text : null;
    }

    private static string[][] Words(params string[] entries) => [.. entries.Select(ShopText.Words)];

    [GeneratedRegex(@"(?<![\d.,])(\d{1,2}(?:[.,]\d{1,2})?)\s*%")]
    private static partial Regex Percent();

    [GeneratedRegex("[ა-ჰ]")]
    private static partial Regex Georgian();

    [GeneratedRegex("[A-Za-z]{3}")]
    private static partial Regex Latin();
}
