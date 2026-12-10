using GeDeals.Core.Abroad;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>
/// Which sites can be asked for what right now. The worker, "Run now" and the coverage on screen all ask here, so the app never
/// promises a look that will not happen (docs/TECHNICAL.md, sections 4.1 and 5).
/// </summary>
internal sealed class ReadingPlan
{
    private readonly Dictionary<string, Source> _usable;
    private readonly Dictionary<string, Dictionary<RunKind, int>> _used;
    private readonly CategoryTree _tree;
    private readonly List<SourceCategory> _siteCategories;
    private readonly AppSettings _settings;
    private readonly DateTimeOffset _now;

    private ReadingPlan(
        List<Source> usable, List<SourceUsage> used, CategoryTree tree, List<SourceCategory> siteCategories, AppSettings settings, DateTimeOffset now)
    {
        _usable = usable.ToDictionary(s => s.Code);
        _used = used.GroupBy(u => u.SourceCode).ToDictionary(g => g.Key, g => g.ToDictionary(u => u.Kind, u => u.Pages));
        (_tree, _siteCategories, _settings, _now) = (tree, siteCategories, settings, now);
    }

    public static async Task<ReadingPlan> LoadAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var today = TbilisiTime.DayOf(now);
        var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
        return new ReadingPlan(
            await db.Sources.AsNoTracking().Where(s => s.Enabled && s.BlockedAt == null).InMarketsOn(settings).ToListAsync(ct),
            await db.SourceUsage.AsNoTracking().Where(u => u.Day == today).ToListAsync(ct),
            await CategoryTree.LoadAsync(db, ct), await db.SourceCategories.AsNoTracking().ToListAsync(ct),
            settings, now);
    }

    public bool Usable(string source) => _usable.ContainsKey(source);

    /// <summary>Georgia is switched on. The jobs that read only Georgian sites without asking the plan look here (docs/PLAN_0.11.md, section 4.2).</summary>
    public bool GeorgiaOn => _settings.Markets.Contains(MarketCodes.Georgia);

    /// <summary>The sites of the target that can be asked and where the app knows the category for it (section 4.10).</summary>
    public IReadOnlyList<string> Sites(FocusTarget target) => [.. target.SourceCodes.Intersect(CategoryCatalog.Get(target.Category).SourceCodes)
        .Where(s => Usable(s) && (target.CategoryCode is not { } code || _tree.ToRead(code, s, _siteCategories).Count > 0))];

    /// <summary>A sweep reads one category of a site. Several are left to the reading of the whole market.</summary>
    public IReadOnlyList<string> SweepSites(FocusTarget target) =>
        [.. Sites(target).Where(s => target.CategoryCode is not { } code || _tree.ToRead(code, s, _siteCategories).Count == 1)];

    public int Free(string source, RunKind kind, bool atOnce = false) =>
        _usable.TryGetValue(source, out var s) ? DailyPages.Free(source, s.DailyPageLimit, Used(source), kind, _now, atOnce) : 0;

    /// <summary>When the target is looked at next: after its interval, and not before one of its sites has a page for it. Null: never.</summary>
    public DateTimeOffset? NextFocusRun(FocusTarget target)
    {
        if (!target.Active)
            return null;
        var page = Sites(target).Select(s => DailyPages.NextFocusPage(s, _usable[s].DailyPageLimit, Used(s), _now)).Min();
        var interval = target.LastFocusRunAt?.AddMinutes(target.RefreshMinutes) ?? target.UpdatedAt;
        return page is null || page <= interval ? (page is null ? null : interval) : page;
    }

    public bool SweepDue(FocusTarget target) =>
        target.Active && (target.LastSweepAt is null || TbilisiTime.DayOf(target.LastSweepAt.Value) != TbilisiTime.DayOf(_now))
        && SweepSites(target).Any(s => Free(s, RunKind.Sweep) > 0);

    /// <summary>Most sweep pages a day of this target on each of its sites.</summary>
    public int OwnSweepPages(FocusTarget target) => Math.Max(1, _settings.SweepPagesPerDay / Math.Max(1, SweepSites(target).Count));

    /// <summary>There is something the slow reading of the whole market can read now.</summary>
    public bool RotationDue => _settings.RotationEnabled && _usable.Keys.Any(s => Free(s, RunKind.Rotation) > 0
        // mymarket.ge teaches the app its categories while it is read.
        && (s == SourceCodes.MyMarket || _siteCategories.Any(c => c.SourceCode == s && c.Readable && _tree.RotationEnabled(c.CategoryCode))));

    public bool ChecksDue => SourceCodes.WithDirectChecks.Any(s => Free(s, RunKind.Check) > 0);

    private Dictionary<RunKind, int> Used(string source) => _used.GetValueOrDefault(source) ?? [];
}
