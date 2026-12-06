using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GeDeals.Collectors.Http;

/// <summary>
/// What a robots.txt allows (RFC 9309). The groups for our name count, with or without a version, all of them together, else those for everybody. Lines that we do not
/// know are left out.
/// </summary>
internal sealed class Robots
{
    private sealed record Rule(string Pattern, bool Allow);

    private readonly List<Rule> _rules = [];

    /// <summary>Seconds. Null: the site asks for none.</summary>
    public decimal? CrawlDelay { get; private set; }

    public static Robots Parse(string text, string ownName)
    {
        var groups = new List<(List<string> Names, List<(string Key, string Value)> Lines)>();
        foreach (var line in text.TrimStart('﻿').Split('\n', '\r'))
        {
            if (line.Split('#')[0].Split(':', 2) is not [var left, var right])
                continue;
            var (key, value) = (left.Trim().ToLowerInvariant(), right.Trim());
            if (key == "user-agent")
            {
                if (groups.Count == 0 || groups[^1].Lines.Count > 0)
                    groups.Add(([], []));
                groups[^1].Names.Add(value);
            }
            else if (key is "allow" or "disallow" or "crawl-delay" && groups.Count > 0)
                groups[^1].Lines.Add((key, value));
        }

        var own = groups.Where(g => g.Names.Exists(n => n.Split('/')[0].Trim().Equals(ownName, StringComparison.OrdinalIgnoreCase))).ToList();
        var robots = new Robots();
        foreach (var (key, value) in (own.Count > 0 ? own : groups.Where(g => g.Names.Contains("*"))).SelectMany(g => g.Lines))
            if (key != "crawl-delay")
            {
                if (value.Length > 0)
                    robots._rules.Add(new(SameForm(value[0] is '/' or '*' ? value : "/" + value), key == "allow"));
            }
            else if (decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds))
                robots.CrawlDelay = Math.Max(seconds, robots.CrawlDelay ?? 0);
        return robots;
    }

    /// <summary>The longest rule that fits wins, and between two of the same length the one that allows.</summary>
    /// <param name="pathAndQuery">"/ka/products/x?page=2".</param>
    public bool Allows(string pathAndQuery)
    {
        var path = SameForm(pathAndQuery);
        return _rules.Where(r => Fits(r.Pattern, path)).OrderByDescending(r => r.Pattern.Length).ThenByDescending(r => r.Allow).FirstOrDefault()?.Allow ?? true;
    }

    /// <summary>Without going back in the text: the pattern was written by somebody else.</summary>
    private static bool Fits(string pattern, string path) => Regex.IsMatch(path,
        "^" + Regex.Escape(pattern.EndsWith('$') ? pattern[..^1] : pattern).Replace(@"\*", ".*") + (pattern.EndsWith('$') ? "$" : ""),
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>"/ka/ქურთუკი", "/ka/%e1%83%a5…" and "/ka/%E1%83%A5…" are one address.</summary>
    private static string SameForm(string path)
    {
        var result = new StringBuilder();
        for (var i = 0; i < path.Length; i++)
            if (path[i] == '%' && i + 2 < path.Length && byte.TryParse(path.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            {
                result.Append(char.IsAsciiLetterOrDigit((char)value) || (char)value is '-' or '.' or '_' or '~' ? ((char)value).ToString() : $"%{value:X2}");
                i += 2;
            }
            else if (char.IsAscii(path[i]))
                result.Append(path[i]);
            else
            {
                var letters = char.IsHighSurrogate(path[i]) && i + 1 < path.Length ? path.Substring(i++, 2) : path[i].ToString();
                foreach (var part in Encoding.UTF8.GetBytes(letters))
                    result.Append($"%{part:X2}");
            }
        return result.ToString();
    }
}
