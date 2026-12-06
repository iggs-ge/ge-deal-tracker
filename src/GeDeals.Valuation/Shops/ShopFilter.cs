using System.Text.RegularExpressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>"What I want to see" (docs/TECHNICAL_SHOPS.md, section 13). For lists that the customer did not ask for: never for a kind or a search.</summary>
internal sealed partial class ShopFilter(ShopSettings settings)
{
    public enum Result { Shown, Hidden, NoKnownSize }

    private readonly HashSet<string> _kinds = [.. settings.Kinds.SelectMany(ShopKinds.WithDescendants)];
    private readonly string[][] _hidden = [.. settings.HiddenWords.Select(w => ShopText.Words(w).Select(WithoutEnding).ToArray()).Where(w => w.Length > 0)];

    public bool HidesAnything =>
        settings.Kinds.Length > 0 || settings.Shops.Length > 0 || _hidden.Length > 0 || settings.Sizes.Any(s => s.Names.Length > 0) || settings.Audiences.Length < 3;

    /// <summary>The thing itself, whoever sells it.</summary>
    public bool Wants(ShopProduct product) =>
        (_kinds.Count == 0 || _kinds.Contains(product.KindCode))
        && (product.ForWhom is not { } whom || GroupsOf(whom).Any(settings.Audiences.Contains))
        && !Hides(product);

    public bool WantsShop(ShopItem item) => settings.Shops.Length == 0 || settings.Shops.Contains(item.ShopCode);

    /// <summary>A group without names filters nothing. Goods for women and men take the sizes of both.</summary>
    public Result SizeOf(ShopProduct product, ShopItem item)
    {
        if (ShopKinds.Get(product.KindCode).Sized is not { } type)
            return Result.Shown;
        var groups = NamesOf(product.ForWhom, type);
        if (groups.Count == 0)
            return Result.Hidden; // for children, and the customer wants to see women and men
        if (groups.Any(names => names.Length == 0))
            return Result.Shown;
        return item.Sizes.Count == 0 ? Result.NoKnownSize
            : item.Sizes.Any(s => s.InStock != false && groups.Any(names => names.Contains(s.Name, StringComparer.OrdinalIgnoreCase))) ? Result.Shown : Result.Hidden;
    }

    /// <summary>It has a word that the customer does not want to see.</summary>
    public bool Hides(ShopProduct product)
    {
        if (_hidden.Length == 0)
            return false;
        var words = product.SearchText.Split(' ').Select(WithoutEnding).ToHashSet();
        return Array.Exists(_hidden, h => Array.TrueForAll(h, words.Contains));
    }

    /// <summary>
    /// "ბეწვი" is also "ბეწვის" and "ბეწვით" in a title. Not the forms of the search: there "Milka" also finds "milk", and here it would hide all milk.
    /// </summary>
    private static string WithoutEnding(string word) => GeorgianEnding().Replace(word, "");

    [GeneratedRegex("(?<=^.{4,})(?:iani|ebi[st]?|i[st]?)$")]
    private static partial Regex GeorgianEnding();

    // ---- the same as conditions of the table finds ----

    private static readonly string[] Endings = ["", "i", "is", "it", "ebi", "ebis", "ebit", "iani"];

    /// <summary><see cref="Wants"/>, <see cref="WantsShop"/> and <see cref="SizeOf"/> of any of its prices.</summary>
    public string Sql(FindSql sql, bool onlyShopsAndSizes = false) => FindSql.And(
    [
        onlyShopsAndSizes || _kinds.Count == 0 ? null : sql.AnyOf("kind_code", _kinds),
        onlyShopsAndSizes || settings.Audiences.Length == 3 ? null
            : $"for_whom is null or {sql.AnyOf("for_whom", Enum.GetValues<ShopAudience>().Where(w => GroupsOf(w).Any(settings.Audiences.Contains)).Select(w => w.ToString()))}",
        onlyShopsAndSizes || _hidden.Length == 0 ? null : $"not ({sql.Exactly(_hidden.Select(h => h.Select(w => Endings.Select(e => w + e).Where(x => WithoutEnding(x) == w))))})",
        settings.Shops.Length == 0 ? null : sql.Overlaps("shops", settings.Shops),
        settings.Sizes.Any(s => s.Names.Length > 0) || settings.Audiences.Length < 3 ? SizesSql(sql) : null,
    ]);

    public string SizesSql(FindSql sql)
    {
        var all = new List<string> { $"not {sql.AnyOf("kind_code", ShopKinds.All.Where(k => k.Sized is not null).Select(k => k.Code))}" };
        foreach (var type in Enum.GetValues<ShopSizeType>())
            foreach (var whom in Enum.GetValues<ShopAudience>().Select(w => (ShopAudience?)w).Append(null))
            {
                var groups = NamesOf(whom, type);
                if (groups.Count == 0)
                    continue;
                var fits = FindSql.And([sql.AnyOf("kind_code", ShopKinds.All.Where(k => k.Sized == type).Select(k => k.Code)), whom is null ? "for_whom is null" : $"for_whom = '{whom}'",
                    groups.Exists(n => n.Length == 0) ? null : sql.Overlaps("sizes", groups.SelectMany(n => n).SelectMany(Spellings))]);
                all.Add(fits);
            }
        return string.Join(" or ", all.Select(c => $"({c})"));
    }

    private static readonly string[][] Parts = [[" ⅓", "⅓", " 1/3"], [" ⅔", "⅔", " 2/3"], [" ½", "½", " 1/2", ".5", ",5"]];

    /// <summary>Small and large letters are one size, and so are "36 ⅔" and "36 2/3".</summary>
    public static string[] Spellings(string size)
    {
        var part = Array.Find(Parts, p => Array.Exists(p, size.EndsWith));
        var whole = part is null ? size : size[..^part.First(size.EndsWith).Length];
        return [.. (part ?? [""]).SelectMany(p => new[] { whole + p, whole.ToUpperInvariant() + p, whole.ToLowerInvariant() + p }).Distinct()];
    }

    private List<string[]> NamesOf(ShopAudience? whom, ShopSizeType type) => [.. (whom is { } w ? GroupsOf(w) : Enum.GetValues<ShopAudience>()).Where(settings.Audiences.Contains)
        .Select(g => settings.Sizes.FirstOrDefault(s => s.Audience == g && s.Type == type)?.Names ?? [])];

    private static ShopAudience[] GroupsOf(ShopAudience whom) => whom == ShopAudience.Unisex ? [ShopAudience.Women, ShopAudience.Men] : [whom];
}
