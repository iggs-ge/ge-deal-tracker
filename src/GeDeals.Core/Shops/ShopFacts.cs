using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;

namespace GeDeals.Core.Shops;

public enum ShopFactType { Number, Word, Parts, Model }

/// <summary>One line of shop-facts.json: what can be said about a thing, and how shops write it.</summary>
/// <param name="Unit">A number has it. Its spellings stand in "units".</param>
/// <param name="Only">Only these numbers. What is none of them says nothing.</param>
/// <param name="Read">Patterns, the surest first. {n} is the number, {x} any number, {-n} can be below zero, {name} a part or a number of another fact, a space is none or some.</param>
/// <param name="Drop">Taken out of the title before.</param>
/// <param name="Field">Names of fields of shops. They are asked before the title. "category" is the category of the site.</param>
/// <param name="Values">Of a word: each with its spellings.</param>
/// <param name="Parts">Of a text with several numbers or words: from and to, or a list of words.</param>
/// <param name="Sites">Of a word: what is true for everything of a shop that says nothing else.</param>
/// <param name="Skip">Of a model: words that shops write anywhere in it.</param>
/// <param name="Apart">Of a model: words that make it another one.</param>
/// <param name="Examples">A text and what is found in it. A test reads them all.</param>
public sealed record ShopFactRule(
    string En, ShopFactType Type, string? Unit = null, decimal[]? Only = null, decimal? From = null, decimal? To = null, string[]? Read = null, string[]? Drop = null, string[]? Field = null,
    Dictionary<string, string[]>? Values = null, Dictionary<string, JsonElement>? Parts = null, Dictionary<string, string>? Sites = null, string? Show = null, bool Upper = false,
    string[]? Skip = null, string[]? Apart = null, JsonElement[][]? Examples = null);

/// <param name="Facts">The first ones are the first filters.</param>
/// <param name="Same">Things of one brand with the same of these are one product (docs/PLAN_MARKET.md, section 5.3). "number": the model number in the title. "part": a full part number only. Null: nothing joins by its title.</param>
/// <param name="NotNeeded">Brands that never say one of them, because the model fixes it.</param>
public sealed record ShopFactKind(string[] Facts, string[]? Same = null, Dictionary<string, string[]>? NotNeeded = null);

/// <param name="Rest">The title without the words that say a fact.</param>
/// <param name="Named">The same, but the model is still in it.</param>
public sealed record ShopFactsRead(Dictionary<string, object> Facts, string Rest, string Named);

/// <summary>
/// Facts of things from a data file (docs/PLAN_MARKET.md, section 5.1). Only those of the kind that a thing has, from a field of the shop or from its
/// title, and nothing is guessed: two different values mean that it is not known.
/// </summary>
public static partial class ShopFacts
{
    public const string Number = "number", Part = "part", Model = "model";
    private const string Category = "category";
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(200);

    private sealed record UnitRule(string[] Write, Dictionary<string, decimal>? Also = null);

    private sealed record FileRow(Dictionary<string, UnitRule> Units, Dictionary<string, ShopFactRule> Facts, Dictionary<string, ShopFactKind> Kinds);

    private static readonly FileRow Data = Read();

    public static IReadOnlyDictionary<string, ShopFactRule> All => Data.Facts;

    /// <summary>Kinds with facts of their own.</summary>
    public static IReadOnlyDictionary<string, ShopFactKind> Kinds => Data.Kinds;

    private static readonly Dictionary<string, Regex[]> Patterns = Data.Facts.ToDictionary(f => f.Key, f => (f.Value.Read ?? []).Where(p => !p.StartsWith("model:", StringComparison.Ordinal)).Select(p => Compile(f.Key, p)).ToArray());
    private static readonly Dictionary<string, Regex[]> Drops = Data.Facts.ToDictionary(f => f.Key, f => (f.Value.Drop ?? []).Select(p => Compile(f.Key, p)).ToArray());
    private static readonly Dictionary<string, (string Value, string[] Stems)[]> Words = Data.Facts.ToDictionary(f => f.Key,
        f => (f.Value.Values ?? []).SelectMany(v => v.Value.Select(s => (v.Key, Stems: Stems(Clean(s)).Select(w => w.Stem).ToArray()))).Where(v => v.Stems.Length > 0).ToArray());

    /// <summary>Another file reads more or better, so the facts of all goods are worked out again (the job "Facts").</summary>
    public static string Version { get; } = Hash("shop-facts.json", "shop-kinds.json", "shop-brands.json", "shop-models.json") + "-" + KeyRule;

    /// <summary>Raise it with every change of the code of ShopIdentity.FactKey or NameKey, or of ShopModels, so that stored keys are written again.</summary>
    private const int KeyRule = 2;

    /// <summary>Its own, or those of the group above it: all clothes have a colour.</summary>
    public static ShopFactKind? Of(string? kind) => ShopKinds.Find(kind) is not { } known ? null : Data.Kinds.GetValueOrDefault(known.Code) ?? Of(known.Parent);

    /// <param name="attributes">The short fields of the shop.</param>
    /// <param name="source">For what is true for everything of a shop.</param>
    public static ShopFactsRead Read(string kind, string title, IReadOnlyDictionary<string, string>? attributes = null, string? brand = null, string? source = null, string? siteKind = null)
    {
        var (text, found) = (Clean(title), new Dictionary<string, object>());
        if (Of(kind) is not { } rule)
            return new(found, text, text);
        var fields = (attributes ?? new Dictionary<string, string>()).Select(a => (Name: FieldName(a.Key), Value: a.Value)).Append((Name: Category, Value: siteKind ?? "")).ToList();
        var spans = new List<(int From, int Length)>();
        foreach (var name in rule.Facts)
        {
            var fact = Data.Facts[name];
            if (fact.Type == ShopFactType.Model)
                continue;
            if (fact.Field is not null && fields.FirstOrDefault(f => f.Value.Length > 0 && fact.Field.Contains(f.Name)) is { Value: { } field } && InField(name, fact, Clean(field)) is { } said)
            {
                found[name] = said;
                Find(name, fact, text, spans); // its words are no other words of the title
            }
            else if (Find(name, fact, text, spans) is { } read)
                found[name] = read;
            else if (source is not null && fact.Sites?.GetValueOrDefault(source) is { } always)
                found[name] = always;
        }
        var named = Without(text, spans);
        if (rule.Facts.Contains(Model) && ModelOf(Data.Facts[Model], text, brand, spans) is { } model)
            found[Model] = model;
        return new(found, Without(text, spans), named);
    }

    private static string Without(string text, List<(int From, int Length)> spans)
    {
        var rest = new StringBuilder(text);
        foreach (var (from, length) in spans)
            for (var i = from; i < from + length; i++)
                rest[i] = ' ';
        return rest.ToString();
    }

    public static ShopFactsRead Read(ShopItem item, string? kind = null) => Read(kind ?? item.KindCode, item.Title, item.Attributes, item.Brand, item.ReadOn, item.SiteKind);

    /// <summary>What its items say. Two that say something different: not known.</summary>
    public static Dictionary<string, object> Merge(IEnumerable<IReadOnlyDictionary<string, object>> items) =>
        items.SelectMany(i => i).GroupBy(f => f.Key).Where(g => g.Select(f => Plain(f.Value)).Distinct().Count() == 1).ToDictionary(g => g.Key, g => g.First().Value);

    /// <summary>Both say the same fact, and not the same about it.</summary>
    public static bool Differ(IReadOnlyDictionary<string, object> one, IReadOnlyDictionary<string, object> other) =>
        one.Any(f => other.TryGetValue(f.Key, out var said) && Plain(said) != Plain(f.Value));

    /// <summary>As it is written in a filter: "256", "13.3", "black". Also of what the database brought.</summary>
    public static string Plain(object value) => value switch
    {
        JsonElement { ValueKind: JsonValueKind.Number } number => number.GetDecimal().ToString("0.###", CultureInfo.InvariantCulture),
        decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
        _ => value.ToString()!,
    };

    /// <summary>For a person: "256 GB".</summary>
    public static string Text(string name, object value) =>
        Data.Facts.GetValueOrDefault(name) is { Type: ShopFactType.Number, Show: { } show } ? show.Replace("{n}", Plain(value)) : Plain(value);

    // ---- number, word, parts ----

    private static object? InField(string name, ShopFactRule fact, string field) =>
        Find(name, fact, field, []) ?? (fact.Type == ShopFactType.Number && Only().Match(field) is { Success: true } only ? InRange(fact, ToNumber(only.Value)) : null);

    /// <param name="spans">Where the words of the value stand.</param>
    private static object? Find(string name, ShopFactRule fact, string text, List<(int, int)> spans)
    {
        foreach (var drop in Drops[name])
            text = drop.Replace(text, m => new string(' ', m.Length));
        if (fact.Type == ShopFactType.Word)
            return Word(name, text, spans);
        foreach (var pattern in Patterns[name])
        {
            var found = pattern.Matches(text).Select(m => (Match: m, Value: fact.Type == ShopFactType.Number ? InRange(fact, Value(fact, m)) : (object?)Together(fact, m))).Where(x => x.Value is not null).ToList();
            if (found.Count == 0)
                continue;
            spans.AddRange(found.Select(f => (f.Match.Index, f.Match.Length)));
            return found.Select(f => Plain(f.Value!)).Distinct().Count() == 1 ? found[0].Value : null;
        }
        return fact.Read?.Contains("model:{n}") == true && InModelNumber(fact, text) is { } size ? size : null;
    }

    private static object? Word(string name, string text, List<(int, int)> spans)
    {
        var words = Stems(text);
        var found = new List<(string Value, int At, int Length)>();
        foreach (var (value, stems) in Words[name])
            for (var at = 0; at + stems.Length <= words.Count; at++)
                if (stems.Select((s, i) => words[at + i].Stem == s).All(same => same))
                    found.Add((value, at, stems.Length));
        // "Space gray" is grey, and no second colour.
        found.RemoveAll(f => found.Exists(o => o.Length > f.Length && o.At <= f.At && o.At + o.Length >= f.At + f.Length));
        foreach (var (_, at, length) in found)
            spans.Add((words[at].At, words[at + length - 1].At + words[at + length - 1].Length - words[at].At));
        return found.Select(f => f.Value).Distinct().ToList() is [var only] ? only : null;
    }

    private static decimal? Value(ShopFactRule fact, Match match)
    {
        var number = ToNumber(match.Groups["n"].Value);
        if (match.Groups["minus"].Success)
            number = -number;
        foreach (var (unit, times) in fact.Unit is null ? [] : Data.Units[fact.Unit].Also ?? [])
            if (match.Groups["u_" + unit].Success)
                number *= times;
        return number;
    }

    private static object? InRange(ShopFactRule fact, decimal? number) =>
        number is { } n && (fact.Only is null ? n >= (fact.From ?? decimal.MinValue) && n <= (fact.To ?? decimal.MaxValue) : fact.Only.Contains(n)) ? n : null;

    /// <summary>A part alone is stored alone: "235/55" has no diameter.</summary>
    private static string? Together(ShopFactRule fact, Match match)
    {
        var (text, at) = (new StringBuilder(), 0);
        foreach (Match part in PartOfText().Matches(fact.Show!))
        {
            var (said, allowed) = (match.Groups[part.Groups[1].Value].Value, fact.Parts![part.Groups[1].Value]);
            if (said.Length > 0 && allowed[0].ValueKind == JsonValueKind.Number)
            {
                if (ToNumber(said) is var n && (n < allowed[0].GetDecimal() || n > allowed[1].GetDecimal()))
                    return null;
                said = Plain(ToNumber(said));
            }
            if (said.Length > 0)
                text.Append(fact.Show.AsSpan(at, part.Index - at)).Append(said);
            at = part.Index + part.Length;
        }
        text.Append(fact.Show.AsSpan(at));
        return fact.Upper ? text.ToString().ToUpperInvariant() : text.ToString();
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PartOfText();

    /// <summary>"UE32F6000FUXRU", "H55S85GUX", "K-85XR70M2": the first two digits of the first word with letters and digits.</summary>
    private static object? InModelNumber(ShopFactRule fact, string text) =>
        Mixed().Match(text) is { Success: true } word && TwoDigits().Match(word.Value) is { Success: true } size ? InRange(fact, ToNumber(size.Value)) : null;

    private static decimal ToNumber(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    // ---- the model of a phone, a tablet, a watch ----

    /// <summary>The words after the brand up to the first other fact: "18 pro max", "s24 plus", "razr fold".</summary>
    private static string? ModelOf(ShopFactRule fact, string text, string? brand, List<(int From, int Length)> spans)
    {
        var ends = spans.Select(s => s.From).ToHashSet();
        var brandWords = ShopText.Words(brand).ToHashSet();
        var words = new List<(string Text, int At, int Length)>();
        foreach (Match match in ModelWord().Matches(text))
        {
            if (words.Count > 0 && (ends.Any(e => e >= words[^1].At + words[^1].Length && e <= match.Index) || Stop().IsMatch(text[(words[^1].At + words[^1].Length)..match.Index])))
                break;
            if (spans.Exists(s => match.Index >= s.From && match.Index < s.From + s.Length))
                continue;
            var word = match.Value;
            if (word == "+" && words.Count > 0 && match.Index == words[^1].At + words[^1].Length)
                word = "plus";
            if (brandWords.Contains(ShopText.Join(ShopText.Words(word))) || fact.Skip!.Contains(word) || word == "+")
                continue;
            words.Add((word, match.Index, match.Length));
        }
        var model = ShopText.Join(words.Select(w => w.Text));
        // Nobody knows a model without a number or a known series, and six words are a sentence.
        if (words.Count is 0 or > 6 || !(words.Exists(w => w.Text.Any(char.IsDigit)) || words.TrueForAll(w => fact.Apart!.Contains(w.Text))))
            return null;
        spans.AddRange(words.Select(w => (w.At, w.Length)));
        return model;
    }

    /// <summary>"fold7", "s24" and "note 13" are each written in one way. "S24" stays.</summary>
    [GeneratedRegex(@"(?:fold|flip|note|tab|watch|pad|ultra|pro|max|series|razr|find|reno|redmi|poco|edge|plus)(?=\d)|[a-z0-9.\p{IsGeorgian}\p{IsCyrillic}]+(?:-[a-z0-9]+)*|\+(?![\d])", RegexOptions.IgnoreCase)]
    private static partial Regex ModelWord();

    [GeneratedRegex(@"[(),|;/:]|\s-\s")]
    private static partial Regex Stop();

    // ---- the model number in a title ----

    /// <summary>
    /// "WAN28K92BY". Null without one, or with two. Never a measure, a processor or a standard: many things have those (docs/PLAN_MARKET.md, section 5.3).
    /// </summary>
    /// <param name="full">Only a full part number, "M1502UA-BQ059W": a series has several memories.</param>
    public static string? NumberOf(string title, bool full) => NumberOf(title, full, out _);

    /// <param name="after">The words after the number, in letters and digits: "Buds3 Silver Pro" has "silver" and "pro". "80 Plus" is a standard and no "plus".</param>
    public static string? NumberOf(string title, bool full, out string[] after)
    {
        var words = title.Split([' ', ' ', ',', ';', '|', '(', ')', '[', ']', '"', '“', '”', '″', ':', '„', '«', '»'], StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('.', '-', '/', '–', '\'')).Where(w => w.Length > 0).ToList();
        var at = Enumerable.Range(0, words.Count).Where(i => IsNumber(words[i], i == 0 ? "" : words[i - 1], full)).ToList();
        var found = at.Select(i => ShopIdentity.Plain(words[i])).Distinct().ToList();
        after = found.Count == 1 ? [.. words.Skip(at[0] + 1).Where((w, i) => !(w.Equals("plus", StringComparison.OrdinalIgnoreCase) && words[at[0] + i] == "80")).Select(ShopIdentity.Plain)] : [];
        return found is [var only] ? only : null;
    }

    private static bool IsNumber(string word, string before, bool full) =>
        (full ? FullPart() : Code()).IsMatch(word) && word.Count(char.IsAsciiLetterOrDigit) >= 5 && word.Any(char.IsAsciiDigit) && word.Any(char.IsAsciiLetter)
        && !Measure().IsMatch(word) && !Standard().IsMatch(word) && !ProcessorNumber().IsMatch(word) && !AfterThese.Contains(before.ToLowerInvariant());

    private static readonly HashSet<string> AfterThese = ["core", "ryzen", "ultra", "rtx", "gtx", "rx", "radeon", "geforce", "xeon", "celeron", "athlon", "pentium", "intel", "i3", "i5", "i7", "i9", "5", "7", "9", "3"];

    [GeneratedRegex(@"^[A-Za-z0-9]+(?:[-/.][A-Za-z0-9]+)*$")]
    private static partial Regex Code();

    [GeneratedRegex(@"^[A-Za-z0-9]{5,}-[A-Za-z0-9]{4,}$")]
    private static partial Regex FullPart();

    /// <summary>"3200mt", "125cc", "105Ah", "900x800", "20-Core", "13-inch", "2x16GB", "1080p".</summary>
    [GeneratedRegex(@"^(?:[\d.,]+[x/*×-])*[\d.,]+-?(?:mt|mts|mt/s|mhz|ghz|hz|cc|cm3|ah|mah|wh|w|kw|kwh|v|a|mm|cm|m|km|m2|gb|tb|mb|gbps|mbps|mb/s|btu|k|fps|dpi|rpm|nm|bar|psi|mp|lm|lumen|core|cores|thread|threads|pack|pcs|pc|inch|in|l|ml|kg|g|gr|p|bit|ch|channel|way|color|th|st|nd|rd|year|years|d|h|s|x)(?:/.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Measure();

    [GeneratedRegex(@"^(?:spf|lga|ddr|gddr|lpddr|usb|ip\d\d|ipx|type-|pcie|pci|cl\d|am\d|fm\d|wi-?fi|wifi|mp[34]|r\d\d|e27|e14|gu\d|hdmi|sata|cat\d|rj\d|m\.2|bt\d|v\d\.|ps[345]$|cr20|aaa?$|\d+-in-|\d+in\d|\d+g$|sodimm|[34]d$|win\d|hdr\d|80plus|rs-?\d+$|fhd|uhd|qhd|\d+x\d+$)", RegexOptions.IgnoreCase)]
    private static partial Regex Standard();

    /// <summary>"i9-14900HX", "275HX", "7800X3D", "RTX5070".</summary>
    [GeneratedRegex(@"^(?:i[3579]-?\d.*|r[3579]-\d.*|\d{3,5}(?:h|hx|hs|hk|u|k|kf|ks|f|x|xt|x3d|g|ge|t|v|p|ti)|[mn]\d{1,3}|(?:rtx|gtx|rx|arc)-?\d.*|ultra\d.*|snapdragon.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ProcessorNumber();

    // ---- the patterns of the file ----

    private static Regex Compile(string name, string pattern)
    {
        var fact = Data.Facts[name];
        var result = new StringBuilder();
        var afterNumber = false;
        var tokens = Token().Matches(pattern).Select(m => m.Value).ToList();
        for (var i = 0; i < tokens.Count; i++)
        {
            var (token, first, last) = (tokens[i], i == 0, i == tokens.Count - 1);
            if (token == " ")
                result.Append(@"[\s\-]{0,3}");
            else if (token[0] == '[')
                result.Append(@"\s{0,2}").Append(token.Replace("[", @"\[").Replace(@"\[", "[")).Append(@"?\s{0,2}");
            else if (token[0] == '{')
            {
                result.Append(first ? @"(?<![\p{L}\d.,])(?<!\d ?x ?)(?<!\d-)" : "").Append(NumberPattern(fact, token[1..^1]));
                if (last)
                    result.Append(token is "{n}" or "{-n}" or "{x}" || fact.Parts is not null ? @"(?![\p{L}\d]|[.,/]\d)" : @"(?!\d)");
                afterNumber = token is "{n}" or "{-n}";
                continue;
            }
            else
            {
                var choices = token.Split('|').SelectMany(t => Data.Units.TryGetValue(t, out var unit) ? Spellings(t, unit, afterNumber && t == fact.Unit) : [Regex.Escape(t.Replace('_', ' ')).Replace(@"\ ", @"[\s\-]{1,2}")]).ToList();
                var (startsWord, endsWord) = (char.IsLetterOrDigit(token[0]) && (first || !char.IsLetterOrDigit(Before(tokens, i))), char.IsLetter(token[^1]) && (last || tokens[i + 1] == " " || tokens[i + 1][0] == '['));
                result.Append(startsWord && first ? @"(?<![\p{L}\d])" : "").Append("(?:").AppendJoin('|', choices).Append(')').Append(endsWord && !(NextIsNumber(tokens, i)) ? @"(?!\p{L})" : "");
            }
            afterNumber = afterNumber && token == " ";
        }
        return new(result.ToString(), RegexOptions.CultureInvariant, Longest);
    }

    private static char Before(List<string> tokens, int at) => at == 0 ? ' ' : tokens[at - 1][^1];

    private static bool NextIsNumber(List<string> tokens, int at) => at + 1 < tokens.Count && (tokens[at + 1][0] == '{' || (tokens[at + 1] == " " && at + 2 < tokens.Count && tokens[at + 2][0] == '{'));

    /// <summary>With another unit that is a part of it: "1 TB" is 1024 GB.</summary>
    private static IEnumerable<string> Spellings(string code, UnitRule unit, bool named) =>
        (named ? unit.Also ?? [] : []).Select(a => $"(?<u_{a.Key}>{Spelled(Data.Units[a.Key])})").Append(Spelled(unit));

    private static string Spelled(UnitRule unit) => "(?:" + string.Join('|', unit.Write.OrderByDescending(w => w.Length).Select(w => Regex.Escape(w).Replace(@"\ ", @"\s?") + (char.IsLetterOrDigit(w[^1]) ? @"(?!\p{L})" : ""))) + ")";

    private static string NumberPattern(ShopFactRule fact, string name)
    {
        const string Any = @"\d{1,6}(?:\.\d{1,3})?";
        if (fact.Parts?.TryGetValue(name, out var part) == true)
            return part[0].ValueKind == JsonValueKind.String ? $"(?<{name}>{string.Join('|', part.EnumerateArray().Select(p => Regex.Escape(p.GetString()!).Replace(@"\ ", @"\s?")).OrderByDescending(p => p.Length))})"
                : $@"(?<{name}>\d{{1,4}}(?:\.\d{{1,2}})?)";
        return name switch
        {
            "n" => $"(?<n>{Any})",
            "-n" => $"(?<minus>-)?(?<n>{Any})",
            "x" => Any,
            _ => Data.Facts[name] is { Only: { } only, Unit: { } unit } other
                ? $@"(?:(?:{string.Join('|', only.OrderDescending().Select(n => Plain(n)))})(?!\d)" + string.Concat((Data.Units[unit].Also ?? []).Select(a => $@"|\d{{1,2}}(?=\s?{Spelled(Data.Units[a.Key])})")) + ")"
                : throw new InvalidOperationException($"{name} has no list of numbers."),
        };
    }

    [GeneratedRegex(@"\{[^}]+\}|\[[^\]]+\]| |[^ {\[]+")]
    private static partial Regex Token();

    // ---- texts ----

    /// <summary>Small letters, one way to write quotation marks, "x" and dashes, and "1,5", "10,000" and "12 000" as numbers.</summary>
    private static string Clean(string text)
    {
        var result = new StringBuilder(text.ToLowerInvariant()).Replace(' ', ' ').Replace("''", "\"").Replace('″', '"').Replace('”', '"').Replace('“', '"').Replace('–', '-').Replace('—', '-').Replace('−', '-').ToString();
        return Thousand().Replace(Comma().Replace(Thousands().Replace(Times().Replace(result, "x"), ""), "."), "");
    }

    [GeneratedRegex(@"(?<=\d)\s?[×х*x]\s?(?=\d)")]
    private static partial Regex Times();

    [GeneratedRegex(@"(?<=(?<![\d.,])[1-9]\d{0,2}),(?=\d{3}(?!\d))")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"(?<=\d),(?=\d{1,3}(?!\d))")]
    private static partial Regex Comma();

    [GeneratedRegex(@"(?<=(?<![\d.,])[1-9]\d{0,2}) (?=000(?!\d))")]
    private static partial Regex Thousand();

    private static List<(string Stem, int At, int Length)> Stems(string text) => [.. WordOf().Matches(text).Select(m => (ShopText.Stem(m.Value), m.Index, m.Length))];

    [GeneratedRegex(@"\d+(?:\.\d+)?\+|[\p{L}\p{Nd}]+(?:\.\d+)?")]
    private static partial Regex WordOf();

    [GeneratedRegex(@"^\s*\d{1,6}(?:\.\d{1,3})?(?=\s*\p{L}{0,4}\.?\s*$)")]
    private static partial Regex Only();

    [GeneratedRegex(@"(?<![\p{L}\d])(?=[a-z0-9-]*[a-z])(?=[a-z0-9-]*\d)[a-z0-9]+(?:-[a-z0-9]+)*")]
    private static partial Regex Mixed();

    [GeneratedRegex(@"(?<!\d)\d\d(?!\d)")]
    private static partial Regex TwoDigits();

    /// <summary>"pa_screen-size" and "Screen size" are one field.</summary>
    private static string FieldName(string name)
    {
        name = name.Trim().ToLowerInvariant();
        foreach (var start in new[] { "attribute_", "pa_" })
            if (name.StartsWith(start, StringComparison.Ordinal))
                name = name[start.Length..];
        return name;
    }

    private static FileRow Read()
    {
        using var file = typeof(ShopFacts).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-facts.json")!;
        return JsonSerializer.Deserialize<FileRow>(file, JsonDefaults.Storage)!;
    }

    private static string Hash(params string[] names)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in names)
        {
            using var file = typeof(ShopFacts).Assembly.GetManifestResourceStream("GeDeals.Core.Shops." + name)!;
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            hash.AppendData(bytes);
        }
        return Convert.ToHexString(hash.GetHashAndReset())[..16];
    }
}
