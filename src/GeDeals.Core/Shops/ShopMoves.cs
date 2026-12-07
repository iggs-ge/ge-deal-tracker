namespace GeDeals.Core.Shops;

/// <summary>Where a shop sends one of its lists (docs/PLAN_0.10.md, section 4.1). Decides only, asks nothing.</summary>
public static class ShopMoves
{
    /// <summary>https on the usual port, and the host of the shop with or without "www".</summary>
    public static bool OnSameSite(string baseUrl, Uri target) =>
        target is { Scheme: "https", IsDefaultPort: true, UserInfo: "" } && HostOf(new Uri(baseUrl).IdnHost) == HostOf(target.IdnHost);

    public static bool OnOtherSite(string baseUrl, string target) => !Uri.TryCreate(target, UriKind.Absolute, out var uri) || !OnSameSite(baseUrl, uri);

    /// <summary>"/", "/ka", "/en" or "/ru", and nothing after it.</summary>
    public static bool IsHome(Uri target) => target.Query.Length == 0 && target.AbsolutePath.TrimEnd('/') is "" or "/ka" or "/en" or "/ru";

    /// <summary>The first page of another list of the site. Without a query only when no other list has the same path.</summary>
    /// <param name="others">The paths of the first pages of the other lists.</param>
    public static bool IsOther(Uri target, IReadOnlyCollection<string> others)
    {
        var (path, query) = Plain(target.PathAndQuery);
        var plain = others.Select(Plain).ToList();
        return plain.Exists(o => o.Path == path && (o.Query == query || (query.Length == 0 && plain.Count(p => p.Path == path) == 1)));
    }

    /// <summary>
    /// The address of a page of a list that moved for good, so that it is asked there at once: the part of the path that named the list is replaced.
    /// Null: the page is not below the first one, so it is asked where it was and the site sends it on.
    /// </summary>
    /// <param name="first">The path of the first page of the list, as its reader makes it.</param>
    /// <param name="path">The path of the page that is wanted.</param>
    /// <param name="movedTo">Where the first page moved to.</param>
    public static string? Direct(string first, string path, string movedTo)
    {
        var moved = new Uri(movedTo);
        var (from, query) = Split(path);
        var start = Split(first).Path;
        if (from != start && !(from.StartsWith(start, StringComparison.Ordinal) && (start.EndsWith('/') || from[start.Length] == '/')))
            return null;
        var rest = from[start.Length..].TrimStart('/');
        return moved.GetLeftPart(UriPartial.Authority) + (rest.Length == 0 ? moved.AbsolutePath : moved.AbsolutePath.TrimEnd('/') + "/" + rest)
            + (query.Length > 0 ? query : moved.Query);
    }

    private static (string Path, string Query) Split(string pathAndQuery) =>
        pathAndQuery.IndexOf('?') is var at and >= 0 ? (pathAndQuery[..at], pathAndQuery[at..]) : (pathAndQuery, "");

    private static (string Path, string Query) Plain(string pathAndQuery) => Split(pathAndQuery) is var (path, query) ? (Uri.UnescapeDataString(path).TrimEnd('/'), query) : default;

    private static string HostOf(string host) => host.ToLowerInvariant() is var name && name.StartsWith("www.", StringComparison.Ordinal) ? name[4..] : name;
}
