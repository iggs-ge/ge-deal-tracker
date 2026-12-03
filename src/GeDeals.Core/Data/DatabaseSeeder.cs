using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Data;

/// <summary>Creates configuration only (sources, settings, cost profiles, starter rules and targets). Never listings or prices.</summary>
public static class DatabaseSeeder
{
    /// <summary>
    /// These sites answered with a challenge page: four our test requests (docs/research/georgian-sites.md), autopapa the first request of
    /// the app (docs/research/new-sources.md). They start as blocked, so the app does not call them before the user decides to resume them.
    /// </summary>
    private static readonly string[] RefusedSources = [SourceCodes.MyAuto, SourceCodes.MyMarket, SourceCodes.MyParts, SourceCodes.MyHome, SourceCodes.AutoPapa];
    private static DateTimeOffset RefusedAt(string code) =>
        code == SourceCodes.AutoPapa ? new(2026, 12, 3, 2, 42, 0, TimeSpan.Zero) : new(2026, 12, 2, 17, 27, 0, TimeSpan.Zero);

    public static async Task EnsureAsync(AppDbContext db, TimeProvider clock, CancellationToken ct = default)
    {
        var known = await db.Sources.Select(s => s.Code).ToListAsync(ct);
        var added = new[]
        {
            NewSource(SourceCodes.MyAuto, "myauto.ge", "https://www.myauto.ge", 1),
            NewSource(SourceCodes.MyMarket, "mymarket.ge", "https://www.mymarket.ge", 1),
            NewSource(SourceCodes.MyParts, "myparts.ge", "https://www.myparts.ge", 1),
            NewSource(SourceCodes.SsGe, "ss.ge", "https://home.ss.ge", 2, dailyPages: 10, seconds: 60),
            NewSource(SourceCodes.MyHome, "myhome.ge", "https://www.myhome.ge", 2),
            NewSource(SourceCodes.AutoPapa, "autopapa.ge", "https://autopapa.ge", 2),
            NewSource(SourceCodes.Gancxadebebi, "gancxadebebi.ge", "https://gancxadebebi.ge", 2),
            NewSource(SourceCodes.Nbg, "National Bank of Georgia", "https://nbg.gov.ge", 1),
            NewSource(SourceCodes.Geostat, "Geostat", "https://www.geostat.ge", 1),
            NewSource(SourceCodes.Nhtsa, "NHTSA (US vehicle data)", "https://vpic.nhtsa.dot.gov", 1),
        }.Where(s => !known.Contains(s.Code)).ToList();
        db.Sources.AddRange(added);
        await AddNewSitesAsync(db, [.. added.Select(s => s.Code)], ct);

        var profiles = await db.CostProfiles.Select(p => p.Category).ToListAsync(ct);
        db.CostProfiles.AddRange(CategoryCatalog.All
            .Where(c => c.Valued && !profiles.Contains(c.Code))
            .Select(c => new CostProfile { Category = c.Code }));

        var settings = await db.Settings.SingleOrDefaultAsync(ct);
        if (settings is null)
            db.Settings.Add(settings = new SettingsRow());
        if (!settings.StarterDataCreated)
        {
            AddStarterData(db, clock.GetUtcNow());
            settings.StarterDataCreated = true;
        }
        await AddDefaultRuleAsync(db, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        await SaveCategoriesAsync(db, ct);
    }

    /// <summary>
    /// Targets keep the sites they were created with. One that watches all sites of its kind also gets a new site, once: when the site is
    /// added. A list that the user changed stays.
    /// </summary>
    private static async Task AddNewSitesAsync(AppDbContext db, string[] added, CancellationToken ct)
    {
        foreach (var target in await db.FocusTargets.ToListAsync(ct))
        {
            var sites = SitesFor(target.Category, target.Filters);
            if (sites.Intersect(added).Any() && target.SourceCodes.ToHashSet().SetEquals(CategoryCatalog.Get(target.Category).SourceCodes.Except(added)))
                target.SourceCodes = [.. target.SourceCodes.Union(sites)];
        }
    }

    /// <summary>The sites of the kind that say what the filters ask for. Others would use up their pages and never find anything.</summary>
    private static string[] SitesFor(string category, IReadOnlyDictionary<string, FilterValue> filters)
    {
        var kind = CategoryCatalog.Get(category);
        return [.. kind.SourceCodes.Where(s => !kind.Fields.Any(f => filters.ContainsKey(f.Key) && f.IncompleteOn?.Contains(s) == true))];
    }

    /// <summary>
    /// The common tree from category-tree.json. The file decides the names and the order of its nodes, the user decides what the
    /// whole-market reading covers, and nodes that a site brought are not touched.
    /// </summary>
    private static async Task SaveCategoriesAsync(AppDbContext db, CancellationToken ct)
    {
        var nodes = await db.CategoryNodes.ToDictionaryAsync(n => n.Code, ct);
        var sites = await db.SourceCategories.ToDictionaryAsync(s => (s.SourceCode, s.ExternalId), ct);
        foreach (var (seed, node) in CategorySeed.Flatten())
        {
            if (nodes.TryGetValue(node.Code, out var known))
            {
                node.RotationEnabled = known.RotationEnabled;
                db.Entry(known).CurrentValues.SetValues(node);
            }
            else
                db.Add(node);
            foreach (var (source, ids) in seed.Sites ?? [])
                foreach (var id in ids.Where(id => !sites.ContainsKey((source, id))))
                    db.Add(new SourceCategory { SourceCode = source, ExternalId = id, Name = node.LabelKa, CategoryCode = node.Code });
        }
        await db.SaveChangesAsync(ct);

        // Targets that watch exactly one node but do not say so: "Watch this" must find them. The others stay wider than a node.
        foreach (var target in await db.FocusTargets.Where(t => t.CategoryCode == null).ToListAsync(ct))
            target.CategoryCode = target.Category switch
            {
                Categories.Cars => "cars",
                Categories.RealEstate when target.Filters.GetValueOrDefault("propertyType")?.In is [var type] => CategoryTree.PropertyTypes.GetValueOrDefault(type),
                _ => null,
            };
        await db.SaveChangesAsync(ct);

        // Listings from before the tree existed.
        var kinds = await db.Listings.Where(l => l.CategoryCode == null).Select(l => new { l.Id, l.Category, l.Attributes }).ToListAsync(ct);
        foreach (var place in kinds.GroupBy(l => CategoryTree.DefaultCode(l.Category, l.Attributes)))
        {
            var ids = place.Select(l => l.Id).ToList();
            await db.Listings.Where(l => ids.Contains(l.Id)).ExecuteUpdateAsync(s => s.SetProperty(l => l.CategoryCode, place.Key), ct);
            await db.ListingVersions.Where(v => ids.Contains(v.ListingId) && v.CategoryCode == null)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.CategoryCode, place.Key), ct);
        }
    }

    /// <summary>Everything that exists when the rule is created gets it once. Later the user decides.</summary>
    private static async Task AddDefaultRuleAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.Rules.IgnoreQueryFilters().AnyAsync(r => r.IsDefault, ct))
            return;
        var targets = await db.FocusTargets.Include(t => t.Rules).ToListAsync(ct);
        db.Add(new Rule
        {
            Name = "Good deals", IsDefault = true, Match = MatchMode.All, Conditions = [new() { Signal = RuleSignal.GoodDeal }], CreatedAt = now,
            FocusTargets = [.. targets.Union(db.FocusTargets.Local)],
        });
    }

    private static Source NewSource(string code, string name, string url, int level, int dailyPages = 30, decimal seconds = 3) =>
        new()
        {
            Code = code, Name = name, BaseUrl = url, ConnectorLevel = level, DailyPageLimit = dailyPages, MinSecondsBetweenRequests = seconds,
            BlockedAt = RefusedSources.Contains(code) ? RefusedAt(code) : null,
            BlockedReason = RefusedSources.Contains(code) ? "Challenge page (HTTP 403) before the first start." : null,
        };

    private static void AddStarterData(AppDbContext db, DateTimeOffset now)
    {
        Rule NewRule(string name, RuleCondition condition) =>
            new() { Name = name, Match = MatchMode.All, Conditions = [condition], CreatedAt = now };

        var belowMarket = NewRule("12% or more below market", new() { Signal = RuleSignal.BelowMarketPct, Value = 12 });
        var twoDrops = NewRule("Price dropped twice in 14 days", new() { Signal = RuleSignal.PriceDropCount, Value = 2, Days = 14 });
        var belowEstimate = NewRule("Below myauto's own estimate", new() { Signal = RuleSignal.BelowSiteEstimate });

        FocusTarget NewTarget(string name, string category, Dictionary<string, FilterValue> filters, params Rule[] rules) => new()
        {
            Name = name, Category = category, SourceCodes = SitesFor(category, filters),
            Filters = filters, Rules = [.. rules], CreatedAt = now, UpdatedAt = now,
        };

        db.FocusTargets.AddRange(
            NewTarget("Toyota hybrids 2018-2022", Categories.Cars, new()
            {
                ["make"] = new() { In = ["Toyota"] },
                ["fuel"] = new() { In = ["hybrid"] },
                ["year"] = new() { Min = 2018, Max = 2022 },
                ["price"] = new() { Max = 25000, Currency = "USD" },
                ["customsCleared"] = new() { Is = true },
            }, belowMarket, twoDrops, belowEstimate),
            NewTarget("2-room flats in Vake", Categories.RealEstate, new()
            {
                ["propertyType"] = new() { In = ["flat"] },
                ["city"] = new() { In = ["თბილისი"] },
                ["district"] = new() { In = ["ვაკე"] },
                ["rooms"] = new() { Min = 2, Max = 2 },
            }, belowMarket, twoDrops),
            NewTarget("Apple phones", Categories.Electronics, new()
            {
                ["brand"] = new() { In = ["Apple"] },
            }, belowMarket, twoDrops),
            NewTarget("Toyota parts", Categories.Parts, new()
            {
                ["make"] = new() { In = ["Toyota"] },
            }, belowMarket, twoDrops));
    }
}
