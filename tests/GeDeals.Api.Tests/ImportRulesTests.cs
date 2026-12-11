using System.Net;
using GeDeals.Core.Abroad;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>"Cost of a US price" and "How we count" (docs/PLAN_0.11.md, sections 5.1, 5.4; test 5.5.15). No source, no key, nothing read, nothing written.</summary>
public class ImportRulesTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly ExchangeRate Usd = new() { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m };

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = Usd.Currency, ValidFrom = Usd.ValidFrom, GelPerUnit = Usd.GelPerUnit });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static ImportCostInputDto Lego(decimal price = 49.99m) => new(price, 0, "construction-sets");

    [Fact]
    public async Task A_price_the_owner_saw_costs_243_18_to_resell_and_157_25_for_own_use_without_any_source_or_key()
    {
        Assert.All(AbroadCatalog.Sources, s => Assert.False(factory.Keys().IsSet(s.Code)));
        await using (var db = factory.Db())
            Assert.False(await db.Sources.AnyAsync(s => s.Market == MarketCodes.Usa && s.Enabled && s.Reader != UsShops.Reader)); // US shops wait for their own switch
        var before = await ContentAsync();

        var cost = await factory.SendAsync<ImportCostDto>(HttpMethod.Post, "/import/landed", Lego());

        Assert.Equal((243.18m, 157.25m, TaxesFor.Both), (cost.Resell.TotalGel, cost.Own.TotalGel, cost.Show));
        var item = cost.Resell.Parts.Single(p => p.Part == LandedPart.Item);
        Assert.Equal((PartFrom.You, false, "Your price, entered now"), (item.From, item.Estimate, item.Why));
        Assert.Equal((3, 1), (cost.Resell.Estimates, cost.Own.Estimates));
        Assert.Equal((2.5902m, new DateOnly(2026, 12, 1), "USA2Georgia"), (cost.Resell.Rate, cost.Resell.RateDay, cost.Resell.Forwarder));
        Assert.Empty(factory.Sites.Requests);
        Assert.Equal(before, await ContentAsync());
    }

    [Fact]
    public async Task Wrong_input_names_its_field()
    {
        Assert.Equal(["priceUsd"], await factory.RefusedAsync(HttpMethod.Post, "/import/landed", Lego(0)));
        Assert.Equal(["kind"], await factory.RefusedAsync(HttpMethod.Post, "/import/landed", Lego() with { Kind = "no-such-kind" }));
        Assert.Equal(["weightKg"], await factory.RefusedAsync(HttpMethod.Post, "/import/landed", Lego() with { WeightKg = 0.65m }));
        Assert.Equal(["shippingUsd"], await factory.RefusedAsync(HttpMethod.Post, "/import/landed", Lego() with { ShippingUsd = 5 }));
        Assert.Equal(["boxCm"], await factory.RefusedAsync(HttpMethod.Post, "/import/landed", Lego() with { WeightKg = 1, BoxCm = [33, 22, 11] }));
    }

    [Fact]
    public async Task Without_a_dollar_rate_there_is_no_landed_price()
    {
        await using (var db = factory.Db())
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        Assert.Equal("noRate", await ConflictAsync(await factory.SendAsync(HttpMethod.Post, "/import/landed", Lego())));
    }

    [Fact]
    public async Task A_kind_without_a_weight_asks_for_one_and_the_owner_weight_is_used()
    {
        var unknown = await factory.SendAsync<ImportCostDto>(HttpMethod.Post, "/import/landed", new ImportCostInputDto(20, 0, "board-games"));
        Assert.Equal((null, "Weight not known: choose it"), (unknown.Resell.TotalGel, unknown.Resell.Missing));

        var chosen = await factory.SendAsync<ImportCostDto>(HttpMethod.Post, "/import/landed", new ImportCostInputDto(20, 0, "board-games", 1, [35, 25, 6]));
        Assert.NotNull(chosen.Resell.TotalGel);
        Assert.False(chosen.Resell.Parts.Single(p => p.Part == LandedPart.Freight).Estimate);
    }

    [Fact]
    public async Task Import_costs_are_chosen_from_lists_and_change_the_count()
    {
        var settings = await factory.GetAsync<AppSettings>("/settings");
        var mine = settings with
        {
            Import = settings.Import with
            {
                Forwarder = "camex", UsShippingUsd = 4, TaxesFor = TaxesFor.Resell,
                Weights = new Dictionary<string, ParcelSize> { ["construction-sets"] = new(2, [40, 30, 10]), ["board-games"] = new(1.5m) },
            },
        };
        await factory.SendAsync<AppSettings>(HttpMethod.Put, "/settings", mine);

        var cost = await factory.SendAsync<ImportCostDto>(HttpMethod.Post, "/import/landed", Lego() with { ShippingUsd = null });
        Assert.Equal(("Camex", TaxesFor.Resell), (cost.Resell.Forwarder, cost.Show));
        Assert.Equal((4m, 2m * 8.95m), (cost.Resell.Parts.Single(p => p.Part == LandedPart.UsShipping).Usd, cost.Resell.Parts.Single(p => p.Part == LandedPart.Freight).Usd));
        var rules = await factory.GetAsync<ImportRulesDto>("/import/rules");
        var lego = rules.Weights.Single(w => w.Kind == "construction-sets");
        Assert.Equal((1.0m, 2m), (lego.Default!.Kg, lego.Yours!.Kg));
        Assert.Equal((null, 1.5m), (rules.Weights.Single(w => w.Kind == "board-games").Default, rules.Weights.Single(w => w.Kind == "board-games").Yours!.Kg));

        var wrong = mine.Import;
        Assert.Equal(["import.forwarder"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { Forwarder = "nobody" } }));
        Assert.Equal(["import.otherUsdPerKg"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { Forwarder = "other" } }));
        Assert.Equal(["import.otherUsdPerKg"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { Forwarder = "other", OtherUsdPerKg = 8.33m } }));
        Assert.Equal(["import.usState"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { UsState = "CA" } }));
        Assert.Equal(["import.salesTaxPct"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { SalesTaxPct = 6.1m } }));
        Assert.Equal(["import.usShippingUsd"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { UsShippingUsd = 5 } }));
        Assert.Equal(["import.insurancePct"], await factory.RefusedAsync(HttpMethod.Put, "/settings", mine with { Import = wrong with { InsurancePct = 5 } }));
        Assert.Equal(["import.weights"], await factory.RefusedAsync(HttpMethod.Put, "/settings",
            mine with { Import = wrong with { Weights = new Dictionary<string, ParcelSize> { ["phones"] = new(0.65m) } } }));
        await factory.SendAsync<AppSettings>(HttpMethod.Put, "/settings", mine with { Import = wrong with { Forwarder = "other", OtherUsdPerKg = 8.35m, UsState = "other", SalesTaxPct = 6.25m } });
    }

    [Fact]
    public async Task How_we_count_lists_every_rule_with_its_source_and_day()
    {
        var rules = await factory.GetAsync<ImportRulesDto>("/import/rules");
        Assert.Equal((300m, 30m, 18m, new DateOnly(2028, 1, 1), 12m), (rules.LimitGel, rules.LimitKg, rules.VatPct, rules.VatExemptUntil, rules.UncheckedDutyPct));
        Assert.Contains(rules.Rules, r => r is { Code: "C1", Official: true } && r.Url!.StartsWith("https://matsne.gov.ge", StringComparison.Ordinal));
        Assert.Contains(rules.Rules, r => r is { Code: "C6", Official: false });
        Assert.All(rules.Rules, r => Assert.Equal(new DateOnly(2026, 12, 7), r.Checked));
        Assert.Equal(["usa2georgia", "camex", "gflex", "getit", "other"], rules.Forwarders.Select(f => f.Code));
        Assert.True(rules.Forwarders[0].TaxFree);
        Assert.Contains("divisor not published", rules.Forwarders[0].Weighs);
        Assert.Equal([2026, 2027, 2028], rules.HolidayYears);
        Assert.Contains(rules.Duties, d => d is { Kind: "phones", DutyPct: 0, Checked: true });
        Assert.Equal(ImportCatalog.KgList, rules.KgList);
        Assert.Equal(101, rules.PerKg.Count);
    }

    private sealed record Sum(string Name, long Rows, string Hash);

    /// <summary>Rows of every table, as a hash.</summary>
    private async Task<string> ContentAsync()
    {
        await using var db = factory.Db();
        var tables = await db.Database.SqlQueryRaw<string>("""
            select table_name::text as "Value" from information_schema.tables where table_schema = 'public' and table_type = 'BASE TABLE' order by 1
            """).ToListAsync();
        var sums = new List<string>();
        foreach (var table in tables)
            sums.Add(table + ":" + await db.Database.SqlQueryRaw<string>(
                $"select count(*)::text || '/' || coalesce(md5(string_agg(md5(x::text), '' order by md5(x::text))), '') as \"Value\" from \"{table}\" x").SingleAsync());
        return string.Join('\n', sums);
    }
}
