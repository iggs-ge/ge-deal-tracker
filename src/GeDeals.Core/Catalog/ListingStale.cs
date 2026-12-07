using System.Linq.Expressions;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Catalog;

/// <summary>
/// An ad of a site that stopped us looks current, but nobody can see whether it still is (docs/PLAN_0.10.md, section 5.3). Its status stays as it
/// is: only what is shown and counted changes.
/// </summary>
public static class ListingStale
{
    /// <summary>Not seen for more than so many days.</summary>
    public const int Days = 3;

    /// <summary>Its site answered with a refusal or a limit, and nothing is read there until the customer goes on.</summary>
    public static async Task<HashSet<string>> StoppedAsync(AppDbContext db, CancellationToken ct) =>
        [.. await db.Sources.Where(s => s.BlockedAt != null).Select(s => s.Code).ToListAsync(ct)];

    /// <returns>The day it was seen last. Null: it is not stale, or it is gone.</returns>
    public static DateOnly? Since(Listing listing, IReadOnlySet<string> stopped, DateTimeOffset now) =>
        listing.Status == ListingStatus.Active && stopped.Contains(listing.SourceCode) && now - listing.LastSeen > TimeSpan.FromDays(Days) ? TbilisiTime.DayOf(listing.LastSeen) : null;

    /// <summary>The same for the database: what counts as seen now.</summary>
    public static Expression<Func<Listing, bool>> NotStale(AppDbContext db, DateTimeOffset now)
    {
        var before = now.AddDays(-Days);
        return l => l.LastSeen >= before || !db.Sources.Any(s => s.Code == l.SourceCode && s.BlockedAt != null);
    }
}
