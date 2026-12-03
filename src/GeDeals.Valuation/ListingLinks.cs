using System.Text.RegularExpressions;
using GeDeals.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation;

/// <summary>Finds the stored listing behind its address or number. Opens nothing.</summary>
internal static partial class ListingLinks
{
    public static async Task<long?> FindAsync(AppDbContext db, string? text, CancellationToken ct)
    {
        text = text?.Trim() ?? "";
        if (NumberOnly().IsMatch(text))
            return await db.Listings.Where(x => x.ExternalId == text).OrderByDescending(x => x.LastSeen).Select(x => (long?)x.Id).FirstOrDefaultAsync(ct);
        if (text.Any(char.IsWhiteSpace) || !Uri.TryCreate(text.Contains("://") ? text : "https://" + text, UriKind.Absolute, out var address)
            || (LongNumber().Matches(address.AbsolutePath).LastOrDefault() ?? LongNumber().Matches(address.Query).LastOrDefault())?.Value is not { } number)
            return null;
        var source = (await db.Sources.AsNoTracking().Select(s => new { s.Code, s.BaseUrl }).ToListAsync(ct))
            .FirstOrDefault(s => Site(new Uri(s.BaseUrl).Host) == Site(address.Host))?.Code;
        return source is null ? null
            : await db.Listings.Where(x => x.SourceCode == source && x.ExternalId == number).Select(x => (long?)x.Id).FirstOrDefaultAsync(ct);
    }

    /// <summary>home.ss.ge and www.ss.ge are one site.</summary>
    private static string Site(string host) => string.Join('.', host.ToLowerInvariant().Split('.')[^Math.Min(2, host.Split('.').Length)..]);

    [GeneratedRegex("^[0-9]{5,}$")]
    private static partial Regex NumberOnly();

    [GeneratedRegex("[0-9]{5,}")]
    private static partial Regex LongNumber();
}
