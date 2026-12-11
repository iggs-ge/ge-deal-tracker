using GeDeals.Core.Catalog;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace GeDeals.Valuation.Tests;

/// <summary>Runs the services against PostgreSQL. Every test starts with empty tables and the clock at Samples.Now.</summary>
public abstract class DatabaseTest(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    protected FakeTimeProvider Clock { get; } = new(Samples.Now);
    internal FakeTelegram Telegram { get; } = new();

    protected AppDbContext NewContext() => database.NewContext();

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE listings, product_groups, products, rules, focus_targets, alerts, collection_runs, cost_profiles, settings, exchange_rates, catalog_options,
                live_checks, own_prices, deal_checks, external_facts, source_categories, sources, source_usage, shop_products, niches, niche_marks CASCADE
            """);
        if (!await db.CategoryNodes.AnyAsync())
            db.AddRange(CategorySeed.Flatten().Select(n => n.Node));
        db.Add(new SettingsRow());
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2027, 1, 1), GelPerUnit = Samples.Rate });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task SaveAsync(params IEnumerable<object> entities)
    {
        await using var db = NewContext();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    protected async Task SettingsAsync(AppSettings settings)
    {
        await using var db = NewContext();
        (await db.Settings.SingleAsync()).Data = settings;
        await db.SaveChangesAsync();
    }

    /// <summary>Telegram linked, and these kinds of message (all without any) chosen long ago (docs/PLAN_0.13.md, section 7.2).</summary>
    protected async Task PhoneOnAsync(params PhoneKind[] kinds)
    {
        Telegram.Configured = true;
        await using var db = NewContext();
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with { Phone = new PhoneSettings { Kinds = kinds.Length > 0 ? kinds : Enum.GetValues<PhoneKind>(), OnSince = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero) } };
        await db.SaveChangesAsync();
    }

    protected async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var db = NewContext();
        return await query(db);
    }

    protected async Task RecomputeAsync(string? category = null, bool everything = true)
    {
        await using var db = NewContext();
        await new ValuationService(db, Clock).RecomputeAsync(category, everything, default);
    }

    protected async Task<T> AdviseAsync<T>(Func<IAdvisorService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new AdvisorService(db, Clock));
    }

    protected async Task<T> ProductsAsync<T>(Func<IProductService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new ProductService(db, new EvidenceService(db, Clock), Clock));
    }

    protected async Task<T> DealsAsync<T>(Func<IDealCheckService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new DealCheckService(db, new EvidenceService(db, Clock), Clock));
    }

    protected async Task<T> EvidenceAsync<T>(Func<IEvidenceService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new EvidenceService(db, Clock));
    }

    protected async Task<int> EvaluateAsync(FocusTarget target)
    {
        await using var db = NewContext();
        return await new RuleService(db, new AlertDispatcher(db, Telegram, Clock), Clock).EvaluateAsync(target.Id, default);
    }

    protected async Task CheckHealthAsync(params CollectionRun[] runs)
    {
        await using var db = NewContext();
        await new AlertService(db, Telegram, new AlertDispatcher(db, Telegram, Clock), Clock).CheckHealthAsync([.. runs.Select(r => r.Id)], default);
    }

    /// <summary>Already evaluated once: what it finds from now on is new.</summary>
    internal static FocusTarget Target(string category, AlertChannel channel, params RuleCondition[] conditions) => new()
    {
        LastEvaluatedAt = Samples.Now.AddDays(-1), Name = "Sample target", Category = category, SourceCodes = [.. CategoryCatalog.Get(category).SourceCodes],
        Rules = [.. conditions.Select(c => new Rule { Name = c.Signal.ToString(), Conditions = [c], Channel = channel })],
    };
}

internal sealed class FakeTelegram : ITelegramSender
{
    public bool Configured { get; set; }
    public string? Error { get; set; }
    public List<string> Sent { get; } = [];

    /// <summary>Of each message: sent without a sound.</summary>
    public List<bool> Silent { get; } = [];

    public Task<string?> SendAsync(string text, bool silent, CancellationToken ct)
    {
        Sent.Add(text);
        Silent.Add(silent);
        return Task.FromResult(Error);
    }
}
