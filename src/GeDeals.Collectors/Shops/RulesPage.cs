using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace GeDeals.Collectors;

/// <summary>
/// What the rules of a shop say about programs, copying and use that is not personal. It finds words and judges nothing: a person has to read them
/// (docs/PLAN_MARKET.md, sections 3.4 and 3.5).
/// </summary>
internal static partial class RulesPage
{
    private const int MostSentences = 12, LongestSentence = 400, MostLinks = 8;

    /// <returns>The sentences with such words, and how many of these words there are.</returns>
    public static (string[] Sentences, int Words) Read(string html)
    {
        var page = new HtmlParser().ParseDocument(html);
        foreach (var hidden in page.QuerySelectorAll("script, style, noscript, template").ToList())
            hidden.Remove();
        // Without this the last word of a paragraph and the first of the next one would be one sentence.
        foreach (var block in page.QuerySelectorAll("p, li, h1, h2, h3, h4, h5, h6, div, td, br").ToList())
            block.AppendChild(page.CreateTextNode("\n"));
        var sentences = SentenceEnd().Split(page.Body?.TextContent ?? "").Select(s => Spaces().Replace(s, " ").Trim()).Where(s => s.Length > 0).Distinct().ToList();
        var found = sentences.FindAll(s => Words().IsMatch(s));
        return ([.. found.Take(MostSentences).Select(s => s.Length <= LongestSentence ? s : s[..LongestSentence] + "…")], found.Sum(s => Words().Count(s)));
    }

    /// <summary>Links whose text or address speaks of rules. Those that are about use come before those about personal data.</summary>
    public static IReadOnlyList<Uri> Links(string html, Uri page) =>
        [.. new HtmlParser().ParseDocument(html).QuerySelectorAll("a[href]")
            .Select(a => (Text: a.TextContent, Uri: Uri.TryCreate(page, a.GetAttribute("href"), out var uri) ? uri : null))
            .Where(l => l.Uri is { Scheme: "https" } && l.Uri.GetLeftPart(UriPartial.Path) != page.GetLeftPart(UriPartial.Path))
            .Select(l => (Uri: new Uri(l.Uri!.GetLeftPart(UriPartial.Query)), Words: l.Text + " " + Uri.UnescapeDataString(l.Uri.AbsolutePath)))
            .Where(l => Rules().IsMatch(l.Words)).OrderBy(l => Privacy().IsMatch(l.Words)).Select(l => l.Uri).Distinct().Take(MostLinks)];

    /// <summary>With or without "www".</summary>
    public static bool SameHost(string one, string other) => Plain(one) == Plain(other);

    private static string Plain(string host) => host.ToLowerInvariant() is var name && name.StartsWith("www.", StringComparison.Ordinal) ? name[4..] : name;

    /// <summary>"Copyright" stands on every page, and personal data are no personal use.</summary>
    [GeneratedRegex("""
        \b(?:robots?|bots?|crawl\w*|spiders?|scrap(?:e|er|ers|ing)|data[ -]?mining|pars(?:er|ers|ing)|automat(?:ed|ic)\ (?:means|tool|system|access|program|software|device|quer)\w*|copy(?!right)\w*|copied|reproduc\w+|duplicat\w+|republish\w*|non-?commercial|commercial\ (?:use|purpose)\w*|resell\w*|resale)\b
        |\bpersonal(?:,|\ and|\ or)?(?:\ \S+)?\ use\b
        |რობოტ|ბოტებ|სკრაპ|სქრეიპ|სკრეიპ|პარსინგ|პარსერ|ავტომატიზებულ|ავტომატური\s+(?:საშუალ|პროგრამ|სისტემ)|პროგრამულ(?:ი|ად)\s+(?:საშუალ|წვდომ|მოპოვ)|კოპირებ|დაკოპირ|გადაწერ|რეპროდუქ|გამრავლებ|ტირაჟირ|არაკომერციულ|კომერციული\s+მიზ|კომერციული\s+გამოყენ|გადაყიდვ|პირად(?:ი|ად)\s+(?:მოხმარ|გამოყენ|სარგებლ|მიზნ)
        |робот|бот(?:ы|ов|ами)\b|скрап|скрейп|парс(?:ер|инг)|автоматизир|автоматическ\w+\s+(?:средств|программ|систем)|копиров|скопиров|воспроизв|тиражир|некоммерч|коммерческ\w*\s+(?:цел|использ)|перепрода|личн\w+\s+(?:использ|пользов|нужд|цел)
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Words();

    [GeneratedRegex("rules|terms|conditions|privacy|policy|წესები|წესებ|პირობებ|კონფიდენციალ|правила|условия|политик|tsesebi|cesebi|wesebi|pirobebi", RegexOptions.IgnoreCase)]
    private static partial Regex Rules();

    [GeneratedRegex("privacy|კონფიდენციალ|политик|cookie|delivery|return|shipping|მიწოდებ|დაბრუნებ|доставк|возврат", RegexOptions.IgnoreCase)]
    private static partial Regex Privacy();

    [GeneratedRegex(@"[.!?;](?:\s|$)|\n")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
