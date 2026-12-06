using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>
/// By what two things are the same product (docs/TECHNICAL_SHOPS.md, section 5). A wrong match would say "cheapest" about another thing,
/// so every doubt means: no key.
/// </summary>
public static class ShopIdentity
{
    private const int ShortestCode = 5;

    /// <summary>"nike:io1058010". A code alone can be anything, so the brand must be known.</summary>
    public static string? CodeKey(string? brand, string? makerCode) =>
        brand is not null && Plain(makerCode) is var code && IsCode(code) ? $"{Plain(brand)}:{code}" : null;

    /// <summary>The part of the code before the colour: "nike:io1058", "veromoda:10349777".</summary>
    public static string? ModelKey(string? brand, string? makerCode)
    {
        if (CodeKey(brand, makerCode) is not { } key)
            return null;
        var model = Plain(makerCode!.Trim().Split(' ', '-', '/')[0]);
        return IsCode(model) ? $"{Plain(brand)}:{model}" : key;
    }

    /// <summary>"10349777 Light Grey" is light grey. A number is no colour for a customer.</summary>
    public static string? Colour(string? makerCode) =>
        makerCode?.Trim().Split(' ', 2) is [var code, var rest] && IsCode(Plain(code)) && rest.Trim() is { Length: > 2 } colour && colour.All(c => char.IsLetter(c) || c is ' ' or '-' or '/') ? colour : null;

    /// <summary>Brand, kind, size and every other word and number, so that 2.5% and 3.2% are two milks. Null when one of the three is missing, or when nothing else is said of one piece: "toothbrush".</summary>
    public static string? NameKey(ShopKind kind, string? brand, ShopAmount? size, PriceFor priceFor, string title)
    {
        if (brand is null || size is not { } s || ShopKinds.IsRest(kind.Code))
            return null;
        var words = ShopBrands.Without(ShopText.Words(ShopSize.Without(title)), brand).Except(ShopKinds.NameWords(kind)).Order(StringComparer.Ordinal).ToList();
        if (s == new ShopAmount(1, ShopSize.Piece) && words.All(ShopKinds.SearchWords(kind).Contains))
            return null;
        return $"{NameStart(brand, kind.Code)}{ShopSize.Text(s.Amount, s.Unit)}{(priceFor == PriceFor.Piece ? "" : " " + priceFor)}|{ShopText.Join(words)}";
    }

    /// <summary>
    /// For the kinds of which shop-facts.json says by what they are the same (docs/PLAN_MARKET.md, section 5.3). Either brand, kind, the model number and the
    /// facts that it needs, or brand, kind, every fact that is known and every other word. Null when one of them is not known.
    /// </summary>
    public static string? FactKey(ShopKind kind, string? brand, ShopFactsRead read, PriceFor priceFor, string title)
    {
        if (brand is null || priceFor != PriceFor.Piece || ShopFacts.Of(kind.Code) is not { Same: { Length: > 0 } same } rule || title.Contains(" + ", StringComparison.Ordinal))
            return null;
        var start = NameStart(brand, kind.Code);
        var numbered = same[0] is ShopFacts.Number or ShopFacts.Part;
        if (Array.Exists(same, s => s is not (ShopFacts.Number or ShopFacts.Part) && !read.Facts.ContainsKey(s) && rule.NotNeeded?.GetValueOrDefault(s)?.Contains(Plain(brand)) != true))
            return null;
        string Facts(IEnumerable<string> names) => string.Join(';', names.Where(read.Facts.ContainsKey).Order(StringComparer.Ordinal).Select(n => $"{n}={ShopFacts.Plain(read.Facts[n])}"));
        if (numbered)
            return ShopFacts.NumberOf(title, same[0] == ShopFacts.Part, out var after) is { } number && number != Plain(brand)
                ? $"{start}{Facts(same)}|{number}|{ShopText.Join(ShopText.Words(title).Where(Separates.Contains).Concat(after.Where(Variants.Contains)).Distinct().Order(StringComparer.Ordinal))}" : null;
        var words = ShopBrands.Without(ShopText.Words(read.Rest), brand).Except(ShopKinds.NameWords(kind)).Except(ShopKinds.SearchWords(kind)).Where(w => !ShopBrands.IsSeries(w)).Order(StringComparer.Ordinal).ToList();
        return words.Count == 0 && !read.Facts.ContainsKey(ShopFacts.Model) ? null : $"{start}{Facts(rule.Facts)}|{ShopText.Join(words)}";
    }

    /// <summary>With one of these the same number is another offer: a set, an opened one, a processor without its box.</summary>
    private static readonly HashSet<string> Separates = [.. new[]
    {
        "set", "kit", "combo", "bundle", "ნაკრები", "კომპლექტი", "комплект", "набор", "tray", "box", "boxed", "bulk", "oem", "outlet", "აუთლეტი", "აუტლეტი", "refurbished", "renewed", "used", "მეორადი", "demo", "display",
        "ვიტრინის", "damaged", "დაზიანებული", "part", "parts", "ნაწილი", "lte", "4g", "5g", "esim", "dual",
    }.SelectMany(ShopText.Words)];

    /// <summary>
    /// After the number one of these makes another thing: "Buds3 Pro", "Buds3 Silver Pro", "AirPods4 with ANC", "Charge5 Blue Wi-Fi". Only after it: in
    /// "LaserJet Pro M404dn" the word names a series. Not "digital", "oled" or "neo": in pianos, TVs and cameras they name the kind or the panel.
    /// </summary>
    private static readonly HashSet<string> Variants = ["pro", "max", "plus", "ultra", "mini", "lite", "fe", "se", "anc", "wifi"];

    /// <summary>The same thing in other sizes has the same beginning and the same end.</summary>
    internal static string NameStart(string brand, string kindCode) => $"{Plain(brand)}|{kindCode}|";

    /// <summary>Letters and digits only. Two spellings of one brand are equal in this way.</summary>
    public static string Plain(string? text) => string.Concat(ShopText.Words(text)).Replace(".", "");

    private static bool IsCode(string code) => code.Length >= ShortestCode && code.Any(char.IsDigit);
}
