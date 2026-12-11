using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>From shop-sites.json into the database, and what may not stand in that file (docs/PLAN_MARKET.md, sections 3.4 and 4.5).</summary>
public class ShopSeedTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private async Task<SiteHarness> EmptyAsync()
    {
        var h = await SiteHarness.CreateAsync(database, withRates: false);
        await using var db = h.Db();
        await db.Database.ExecuteSqlRawAsync("truncate sources, shops cascade");
        return h;
    }

    private static async Task SeedAsync(SiteHarness h)
    {
        await using var db = h.Db();
        await DatabaseSeeder.EnsureAsync(db, h.Clock);
    }

    [Fact]
    public void No_row_is_a_site_that_forbids_or_refuses_it()
    {
        Assert.All(ShopSites.All, r => Assert.Equal((null, ShopRule.None), (ShopCensus.Of(r.Host), ShopRules.Of(new Uri(r.Url)))));
        int Count(CensusVerdict verdict) => ShopCensus.Sites.Count(s => s.Verdict == verdict);
        Assert.Equal((117, 35, 51, 288), (Count(CensusVerdict.Forbidden), Count(CensusVerdict.Refused), Count(CensusVerdict.OnlyByHand), Count(CensusVerdict.CanBeRead)));
        Assert.All(ShopCensus.Sites, s => Assert.All(s.Sells, k => Assert.True(k == ShopCensus.Everything || ShopKinds.Find(k) is not null, s.Host + " " + k)));
        Assert.All(ShopCensus.Sites, s => Assert.True(s.Sells.Length > 0 && s.Search?.Contains("{q}") != false && (s.Reason is null) == (s.Verdict != CensusVerdict.OnlyByHand), s.Host));
        Assert.Equal(CensusVerdict.Forbidden, ShopCensus.Of("www.akumulatori.ge"));
        Assert.Null(ShopCensus.Of("notakumulatori.ge"));
        Assert.All(ShopSites.All, r => Assert.Contains(r.Group, ShopSites.Groups.Select(g => g.Code)));
        Assert.All(ShopSites.All, r => Assert.True(Math.Max(5, r.Pause ?? 5) >= 5 && r.PagesADay is > 0 and <= 200, r.Host));
    }

    [Fact]
    public async Task Each_row_is_a_source_with_one_shop_and_the_settings_of_the_customer_stay()
    {
        await using var h = await EmptyAsync();
        await SeedAsync(h);
        await using (var db = h.Db())
        {
            var sources = await db.Sources.Where(s => s.Reader != null && s.Market == MarketCodes.Georgia).ToListAsync();
            Assert.Equal((252, 217), (sources.Count, sources.Count(s => s.Enabled)));
            // The US shops of the research (docs/PLAN_0.14.md, section 5): sources of their own market, never a shop.
            Assert.Equal(5, await db.Sources.CountAsync(s => s.Reader == UsShops.Reader && s.Market == MarketCodes.Usa && !db.Shops.Any(x => x.OwnSourceCode == s.Code)));
            Assert.All(sources, s => Assert.Equal(1, db.Shops.Count(x => x.OwnSourceCode == s.Code)));
            Assert.Equal(["kontakt-home", "zoommer"], sources.Select(s => db.Shops.Single(x => x.OwnSourceCode == s.Code).Code).Where(c => !c.Contains('.')).Order()); // known before, without a site
            var kubiki = sources.Single(s => s.Code == "kubiki.ge");
            (kubiki.Enabled, kubiki.DailyPageLimit, kubiki.MinSecondsBetweenRequests, kubiki.FirstForMe, kubiki.BaseUrl) = (false, 7, 12, true, "https://old.kubiki.ge");
            db.Add(new Source { Code = "gone.ge", Name = "Gone", BaseUrl = "https://gone.ge", Reader = "woo" });
            await db.SaveChangesAsync();
        }
        await SeedAsync(h);
        await using (var db = h.Db())
        {
            var kubiki = await db.Sources.SingleAsync(s => s.Code == "kubiki.ge");
            Assert.Equal((false, 7, 12m, true, "https://kubiki.ge"), (kubiki.Enabled, kubiki.DailyPageLimit, kubiki.MinSecondsBetweenRequests, kubiki.FirstForMe, kubiki.BaseUrl));
            Assert.Equal((false, "This version does not read it any more."), (await db.Sources.SingleAsync(s => s.Code == "gone.ge")) is var gone ? (gone.Enabled, gone.BlockedReason) : default);
            Assert.Equal(252, await db.Shops.CountAsync(s => db.Sources.Any(x => x.Code == s.OwnSourceCode && x.Reader != null)));
        }
    }

    [Fact]
    public async Task A_site_whose_rules_nobody_read_gets_no_request_before_the_answer()
    {
        await using var h = await EmptyAsync();
        await SeedAsync(h);
        var waiting = ShopSites.All.Where(r => r.Off == "rules").Select(r => r.SourceCode).ToList();
        Assert.Equal(23, waiting.Count);
        await using (var db = h.Db())
            await db.Sources.ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, x => x.Enabled && waiting.Contains(x.Code)));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
        Task<bool> AnswerAsync(RulesAnswer answer) => h.UseAsync<IShopLookService, bool>(s => s.AnswerAsync(waiting[0], answer, default));
        Assert.True(await AnswerAsync(RulesAnswer.NotSure));
        Assert.Null(await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
        Assert.Empty(h.Sent);
        Assert.True(await AnswerAsync(RulesAnswer.Read));
        Assert.Equal(waiting[0], await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
        Assert.Equal(DeleteProblem.Kept, await h.UseAsync<IShopLookService, DeleteProblem?>(s => s.DeleteAsync(waiting[0], default))); // of the app, not of the customer
        // And a new start of the app changes no answer.
        await SeedAsync(h);
        Assert.Equal(waiting[0], await h.UseAsync<IShopReader, string?>(r => r.NextAsync([], default)));
    }
}
