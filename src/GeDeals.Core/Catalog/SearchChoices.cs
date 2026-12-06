using System.Text.RegularExpressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Catalog;

/// <summary>
/// What a customer means by a few words: "Toyota Prius 2016" is the category Cars with three filters. It needs no stored listing,
/// so a product that no site shows us now also leads to its page (docs/TECHNICAL.md, section 7.5).
/// </summary>
public static partial class SearchChoices
{
    private const int MaxChoices = 5, MaxCategories = 8, MaxPrice = 1_000_000_000;
    // A name (iphone) says more than a noun (air), and a noun more than its beginning.
    private const int NameWeight = 3, NounWeight = 2, BeginningWeight = 1;

    private static readonly Dictionary<string, HashSet<string>> NamesOf =
        CategorySeed.Flatten().ToDictionary(n => n.Node.Code, n => (n.Seed.Names ?? []).Keys.ToHashSet());

    /// <summary>Every known spelling to the one that listings use: "აიფონი" to "iphone".</summary>
    private static readonly Dictionary<string, string> Spellings =
        CategorySeed.Flatten().SelectMany(n => n.Seed.Names ?? []).SelectMany(n => n.Value.Append(n.Key).Select(s => (Text: SearchText.Normalize(s), Name: n.Key)))
            .DistinctBy(s => s.Text).ToDictionary(s => s.Text, s => s.Name);

    /// <summary>Makes and models of the catalog in all their spellings: "iphone", "aiponi", "ps5". The names of parts are nouns: "bumper".</summary>
    internal static IEnumerable<string> NameSpellings =>
        CategorySeed.Flatten().Where(n => n.Node.Category != Model.Categories.Parts).SelectMany(n => n.Seed.Names ?? []).SelectMany(n => n.Value.Append(n.Key)).Select(SearchText.Normalize);

    /// <summary>Names of two or more words, in their parts.</summary>
    private static readonly string[][] LongNames = [.. NamesOf.Values.SelectMany(n => n).Where(n => n.Contains(' ')).Distinct().Select(Split)];

    /// <summary>Words that say nothing about the product. As a filter on the title they would hide everything.</summary>
    private static readonly HashSet<string> Fillers =
        [.. SearchText.Words("i want to buy sell a the for in cheap good price იყიდება ვიყიდი ვყიდი ყიდვა მინდა იაფი იაფად კარგი ფასი")];

    /// <summary>"flat under $300,000" is "flat" and a highest price. Without a sign the price is in GEL.</summary>
    public static (string Text, FilterValue? Price) HighestPrice(string? text)
    {
        var match = PriceLimit().Match(text ?? "");
        if (!match.Success || !decimal.TryParse(match.Groups["amount"].Value.Replace(",", "").Replace(" ", ""), out var amount) || amount <= 0 || amount > MaxPrice)
            return (text ?? "", null);
        var dollars = match.Groups["currency"].Captures.Any(c => SearchText.Normalize(c.Value) is "$" or "usd" or "dollar" or "dollars" or "dolar");
        return ($"{text![..match.Index].TrimEnd()} {text[(match.Index + match.Length)..].TrimStart()}".Trim(),
            new() { Max = match.Groups["thousand"].Success ? amount * 1000 : amount, Currency = dollars ? "USD" : "GEL" });
    }

    /// <summary>Categories where at least one word fits: the one with exactly this name, then the most words first. Works for nodes without any listing.</summary>
    public static IReadOnlyList<CategoryNode> Categories(string? text, CategoryTree tree)
    {
        var words = Words(text);
        var name = SearchText.Normalize(text).Trim();
        return [.. tree.Nodes.Values.Select(n => (Node: n, Hits: Hits(n, words))).Where(n => n.Hits.Count > 0)
            .OrderByDescending(n => SearchText.Normalize(n.Node.LabelKa) == name || SearchText.Normalize(n.Node.LabelEn) == name)
            .ThenByDescending(n => n.Hits.Count).ThenByDescending(n => n.Hits.Values.Sum()).ThenBy(n => n.Node.SortOrder)
            .Take(MaxCategories).Select(n => n.Node)];
    }

    /// <summary>
    /// Categories together with the filters that the words mean, only the best ones. Empty when the words are no more than a category.
    /// </summary>
    /// <param name="options">catalog_options of the kinds cars, parts and real estate at least.</param>
    public static IReadOnlyList<ProductQuery> Of(string? text, CategoryTree tree, IReadOnlyCollection<CatalogOption> options, int thisYear)
    {
        var (product, price) = HighestPrice(text);
        var words = Words(product);
        var found = new List<(int Count, int Weight, int Order, ProductQuery Query)>();
        foreach (var kind in CategoryCatalog.All)
        {
            var (filters, used, opens) = Filters(kind, words, options, thisYear);
            var start = !opens ? null : kind.Code switch
            {
                Model.Categories.Cars => "cars",
                Model.Categories.Parts => "car-parts",
                Model.Categories.RealEstate => filters.ContainsKey("rooms") ? "flats" : "real-estate",
                _ => null,
            };
            foreach (var node in tree.Nodes.Values.Where(n => n.Category == kind.Code && !tree.IsMixed(n.Code)))
            {
                var hits = Hits(node, words);
                if (hits.Count == 0 && node.Code != start)
                    continue;
                // Nouns are said by the category itself. Names and unknown words are looked for in the titles.
                var nouns = new HashSet<int>(hits.Where(h => h.Value < NameWeight).Select(h => h.Key));
                for (var parent = tree.Find(node.ParentCode); parent is not null; parent = tree.Find(parent.ParentCode))
                    nouns.UnionWith(Hits(parent, words).Where(h => h.Value < NameWeight).Select(h => h.Key));
                var rest = words.Where((_, i) => !nouns.Contains(i) && !used.ContainsKey(i)).ToList();
                var all = new Dictionary<string, FilterValue>(filters);
                if (rest.Count > 0)
                    all["title"] = new() { Contains = string.Join(' ', rest) };
                if (price is not null)
                    all["price"] = price;
                var matched = hits.Keys.Union(used.Keys).ToList();
                found.Add((matched.Count, matched.Sum(i => Math.Max(hits.GetValueOrDefault(i), used.GetValueOrDefault(i))), node.SortOrder, new(node.Code, all)));
            }
        }
        if (found.Count == 0)
            return [];
        var best = found.Max(f => (f.Count, f.Weight));
        return [.. found.Where(f => (f.Count, f.Weight) == best && f.Query.Filters.Count > 0).OrderBy(f => f.Order).Take(MaxChoices).Select(f => f.Query)];
    }

    /// <returns>Used: position of a word and its weight. Opens: enough to say the kind without a word for the category.</returns>
    private static (Dictionary<string, FilterValue> Filters, Dictionary<int, int> Used, bool Opens) Filters(
        CategoryDef kind, string[] words, IReadOnlyCollection<CatalogOption> options, int thisYear)
    {
        var filters = new Dictionary<string, FilterValue>();
        var used = new Dictionary<int, int>();
        var opens = false;
        var inLongName = LongNames.SelectMany(n => Positions(n, words)).ToHashSet();

        if (kind.Code == Model.Categories.Cars)
        {
            var years = words.Select((w, i) => (Index: i, Year: int.TryParse(w, out var year) && w.Length == 4 ? year : 0))
                .Where(y => y.Year >= 1950 && y.Year <= thisYear + 1).ToList();
            if (years.Count > 0)
                filters["year"] = new() { Min = years.Min(y => y.Year), Max = years.Max(y => y.Year) };
            years.ForEach(y => used[y.Index] = NounWeight);
        }
        for (var i = 1; i < words.Length && kind.Code == Model.Categories.RealEstate; i++)
            if (RoomWord().IsMatch(words[i]) && int.TryParse(words[i - 1], out var rooms) && rooms is > 0 and < 20)
            {
                filters["rooms"] = new() { Min = rooms, Max = rooms };
                (used[i - 1], used[i], opens) = (NounWeight, NounWeight, true);
            }

        foreach (var field in kind.Fields.Where(f => f is { Type: FieldType.Multi, Options: null }))
        {
            bool Named(CatalogOption o) => filters.GetValueOrDefault(field.ParentKey ?? "")?.In?.Contains(o.ParentValue, StringComparer.OrdinalIgnoreCase) == true;
            // A model that is only a number ("Mazda 6") counts only next to its make: an "iphone 6" is no car. Without its make a model
            // says less than a name of another product: a "galaxy note" is no Nissan Note.
            var values = options.Where(o => o.Category == kind.Code && o.Field == field.Key)
                .Select(o => (Option: o, Parts: Split(SearchText.Normalize(o.Value)), Weight: field.Key != "model" || Named(o) ? NameWeight : NounWeight))
                .Where(v => v.Parts.Length > 0 && (!v.Parts.All(p => p.All(char.IsDigit)) || Named(v.Option))).ToList();
            // "RAV 4" is also written "rav4".
            var hits = values.SelectMany(v => Enumerable.Range(0, words.Length)
                    .Select(i => (v.Option, Index: i, Length: words.AsSpan(i).StartsWith(v.Parts) ? v.Parts.Length : words[i] == string.Concat(v.Parts) ? 1 : 0, v.Weight)))
                .Where(h => h.Length > 0).ToList();
            if (hits.Count == 0) // "ვაკეში", "mercedes", but not the "land" of "land cruiser"
                hits = [.. values.SelectMany(v => Enumerable.Range(0, words.Length).Where(i => !inLongName.Contains(i))
                    .Where(i => v.Parts.Length == 1 ? Stem(v.Parts[0]) == Stem(words[i]) : field.Key is "make" or "brand" && v.Parts[0] == words[i])
                    .Select(i => (v.Option, Index: i, Length: 1, Weight: v.Parts.Length == 1 ? v.Weight : BeginningWeight)))];
            if (hits.Count == 0)
                continue;
            filters[field.Key] = new() { In = [.. hits.Select(h => h.Option.Value).Distinct(StringComparer.OrdinalIgnoreCase)] };
            if (field.ParentKey is { } parent && hits.Select(h => h.Option.ParentValue).Where(p => p != "").Distinct().ToArray() is { Length: > 0 } parents)
                filters.TryAdd(parent, new() { In = parents });
            foreach (var hit in hits)
                for (var i = hit.Index; i < hit.Index + hit.Length; i++)
                    used[i] = hit.Weight;
            opens |= field.Segment;
        }
        return (filters, used, opens);
    }

    /// <summary>Position of each word that fits the node, and its weight.</summary>
    private static Dictionary<int, int> Hits(CategoryNode node, string[] words)
    {
        var terms = Split(SearchText.Normalize($"{node.LabelKa} {node.LabelEn} {node.Words}"));
        var names = NamesOf.GetValueOrDefault(node.Code) ?? [];
        var hits = LongNames.Where(n => names.Contains(string.Join(' ', n))).SelectMany(n => Positions(n, words)).Distinct().ToDictionary(i => i, _ => NameWeight);
        for (var i = 0; i < words.Length; i++)
        {
            var weight = names.Contains(words[i]) ? NameWeight
                : terms.Contains(words[i]) ? NounWeight
                : words[i].Length >= 3 && !char.IsDigit(words[i][0]) && terms.Any(t => t.StartsWith(Stem(words[i]), StringComparison.Ordinal)) ? BeginningWeight
                : 0;
            if (weight > 0)
                hits.TryAdd(i, weight);
        }
        return hits;
    }

    /// <summary>Where the parts of a long name stand next to each other.</summary>
    private static IEnumerable<int> Positions(string[] name, string[] words) =>
        Enumerable.Range(0, words.Length).Where(i => words.AsSpan(i).StartsWith(name)).SelectMany(i => Enumerable.Range(i, name.Length));

    private static string[] Words(string? text) =>
        [.. Split(SearchText.Normalize(text)).Where(w => !Fillers.Contains(w)).Select(w => Spellings.GetValueOrDefault(w) ?? Spellings.GetValueOrDefault(Stem(w)) ?? w)];

    private static string[] Split(string text) => text.Split([' ', '-', ',', ';', '"', '(', ')'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Without the endings of "in", "on" and of the basic form in Georgian, and the English plural: "gldanshi" and "gldani" are both "gldan".</summary>
    private static string Stem(string word)
    {
        if (word.Length >= 6 && word.EndsWith("shi", StringComparison.Ordinal))
            word = word[..^3];
        else if (word.Length >= 6 && word.EndsWith("ze", StringComparison.Ordinal))
            word = word[..^2];
        return word.Length >= 5 && word[^1] is 'i' or 's' ? word[..^1] : word;
    }

    [GeneratedRegex("^(otakh|room)")]
    private static partial Regex RoomWord();

    private const string Amount = @"(?<amount>(?>\d{1,3}(?:[, ]\d{3})+(?!\d)|\d+))\s*(?<thousand>k\b|ათასი?)?", Currency = @"(?<currency>[$₾]|(?:usd|gel|dollars?|lari)\b)";

    /// <summary>
    /// "under 300,000", "up to 300k $", "300000 ლარამდე", "300 000-მდე". A number of something else is no price ("up to 3 rooms"), and
    /// "max" belongs to the price only when the currency is there: "iphone 13 pro max 256".
    /// </summary>
    [GeneratedRegex(@"\b(?:under|below|up\s+to|less\s+than|cheaper\s+than|maximum|max\s+price|max(?=\s+[$₾]|\s+[\d, ]+k?\s*" + Currency + @"))\s+(?<currency>[$₾])?\s*" + Amount + @"\s*" + Currency
        + @"?(?![-.]?\w|\s*(?:[""']|rooms?\b|ოთახ|[gt]b\b|[kcm]?m\b|[kcm]?m[2²]|sq|k?g\b|l\b|კმ|მ[2²]|კვ|years?\b|წ|pcs\b|ცალ))"
        + @"|(?<currency>[$₾])?\s*(?<!\d)" + Amount + @"\s*(?:(?<currency>[$₾]|დოლარ|ლარ)\s*)?-?\s*ა?მდე(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex PriceLimit();
}
