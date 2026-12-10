using System.Net;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Api.Tests;

/// <summary>What every screen gets right after the first start: configuration, and nothing collected yet.</summary>
public class EmptyDatabaseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] Refused = [SourceCodes.AutoPapa, SourceCodes.MyAuto, SourceCodes.MyHome, SourceCodes.MyMarket, SourceCodes.MyParts];

    [Fact]
    public async Task Header()
    {
        var status = await factory.GetAsync<StatusDto>("/status");
        Assert.Equal((null, 0, DataState.Collecting), (status.CollectingSince, status.HistoryDays, status.TrendsState));
        Assert.Equal((0, 0, 0), (status.ListingCount, status.ActiveListingCount, status.SnapshotCount));
        Assert.Equal((null, 0, null, null, false), (status.RunningJob, status.QueuedJobs, status.UsdRate, status.UsdRateValidFrom, status.TelegramConnected));
        Assert.Equal(Refused, status.BlockedSources);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?category=cars")]
    [InlineData("?budgetGel=10000")]
    public async Task Good_deals(string query)
    {
        var found = await factory.GetAsync<DiscoverDto>("/discover" + query);
        Assert.Equal((0, 0, 0, null, null, true), (found.GoodDealsTotal, found.CheckFirstTotal, found.ProductsTotal, found.LowestPriceGel, found.LastNewListingAt, found.CanReadAnySite));
        Assert.Empty(found.GoodDeals);
    }

    [Fact]
    public async Task Deals_explore_and_market()
    {
        Assert.Empty(await factory.GetAsync<DealDto[]>("/deals?days=7"));
        Assert.Equal(0, (await factory.GetAsync<PagedDto<ListingSummaryDto>>("/listings")).Total);
        Assert.Equal(0, (await factory.GetAsync<PagedDto<ListingSummaryDto>>("/listings?sort=score&focusTargetId=1&q=x")).Total);
        Assert.Equal(0, (await factory.GetAsync<PagedDto<MarketGroupDto>>("/market/groups")).Total);
    }

    [Fact]
    public async Task Focus_targets_and_editor()
    {
        var targets = await factory.GetAsync<FocusTargetDto[]>("/focus-targets");
        Assert.Equal([Categories.Cars, Categories.RealEstate, Categories.Electronics, Categories.Parts], targets.Select(t => t.Category));
        Assert.All(targets, t => Assert.Equal((0, 0, true, null, 60), (t.MatchCount, t.NewDealCount, t.Active, t.LastFocusRunAt, t.RefreshMinutes)));
        Assert.All(targets, t => Assert.Empty(t.Coverage));
        // Only the target with a site that can be called has a next run: ss.ge for flats.
        Assert.Equal([false, true, false, false], targets.Select(t => t.NextFocusRunAt is not null));
        Assert.Equal(targets[0].Id, (await factory.GetAsync<FocusTargetDto>($"/focus-targets/{targets[0].Id}")).Id);

        var catalog = await factory.GetAsync<CatalogDto>("/catalog");
        Assert.Equal(5, catalog.Categories.Count);
        var fuel = catalog.Categories.Single(c => c.Code == Categories.Cars).Fields.Single(f => f.Key == "fuel");
        Assert.Contains(fuel.Options, o => o is { Value: "hybrid", Label: "Hybrid" });
        var flats = catalog.Categories.Single(c => c.Code == Categories.RealEstate).Fields;
        Assert.Equal(["buildingStatus", "sellerType"], flats.Where(f => f.IncompleteOn.Contains(SourceCodes.SsGe)).Select(f => f.Key));
        Assert.DoesNotContain(catalog.Categories.Single(c => c.Code == Categories.Parts).Fields, f => f.Key == "sellerType");
    }

    [Fact]
    public async Task Sources_and_settings()
    {
        var sources = await factory.GetAsync<SourceDto[]>("/sources");
        Assert.Equal(23 + ShopSites.All.Count + GeDeals.Core.Abroad.AbroadCatalog.Sources.Count, sources.Length);
        Assert.Equal(SourceCodes.Shops, sources[10..23].Select(s => s.Code)); // their limits are in ShopEndpointTests
        Assert.All(sources, s => Assert.Equal(s.Health == SourceHealth.Blocked, Refused.Contains(s.Code) || s.Code == SourceCodes.Alta));
        sources = sources[..10];
        Assert.Equal([SourceCodes.Geostat, SourceCodes.Nbg, SourceCodes.Nhtsa], sources[^3..].Select(s => s.Code).Order());
        Assert.All(sources, s => Assert.Equal((s.Code == SourceCodes.SsGe ? 10 : 30, 0), (s.DailyPageLimit, s.PagesToday)));
        Assert.Equal(Refused, sources.Where(s => s.Health == SourceHealth.Blocked).Select(s => s.Code).Order());
        Assert.All(sources.Where(s => s.Health == SourceHealth.Blocked), s => Assert.Contains("403", s.BlockedReason));
        Assert.All(sources.Where(s => !Refused.Contains(s.Code)), s => Assert.Equal(SourceHealth.NeverRun, s.Health));
        Assert.All(sources, s => Assert.Equal((s.Code switch { SourceCodes.SsGe => 60, SourceCodes.Geostat => 5, _ => 3 }, 0, null), (s.MinSecondsBetweenRequests, s.ListingCount, s.LastRun)));
        Assert.Empty(await factory.GetAsync<CollectionRunDto[]>("/runs?limit=50"));
        Assert.Equal(new AppSettings(), await factory.GetAsync<AppSettings>("/settings"));
    }

    [Fact]
    public async Task Rules_alerts_and_flips()
    {
        var rules = await factory.GetAsync<RuleDto[]>("/rules");
        Assert.Equal([4, 4, 1, 4], rules.Select(r => r.FocusTargetIds.Count));
        Assert.Empty(await factory.GetAsync<AlertDto[]>("/alerts?limit=50"));
        var profiles = await factory.GetAsync<CostProfileDto[]>("/cost-profiles");
        Assert.Equal(5, profiles.Length);
        Assert.All(profiles, p => Assert.Equal((false, 5, null), (p.CostsSet, p.NegotiationPct, p.MinProfitGel)));
        var flips = await factory.GetAsync<FlipsDto>("/flips");
        Assert.Empty(flips.Items);
        Assert.Equal((0, 0, 0, 0, null), (flips.Summary.OpenCount, flips.Summary.SoldCount, flips.Summary.InvestedOpenGel, flips.Summary.RealProfitGel, flips.Summary.AverageDaysHeld));
    }

    [Theory]
    [InlineData("/listings/1")]
    [InlineData("/market/groups/1")]
    [InlineData("/focus-targets/999")]
    public async Task Unknown_items_are_404(string path) => Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(HttpMethod.Get, path)).StatusCode);

    [Theory]
    [InlineData("/discover?category=spaceships")]
    [InlineData("/discover?budgetGel=-1")]
    [InlineData("/deals?days=0")]
    [InlineData("/deals?status=old")]
    [InlineData("/listings?page=0")]
    [InlineData("/listings?pageSize=101")]
    [InlineData("/listings?sort=color")]
    [InlineData("/listings?source=ebay")]
    [InlineData("/listings?categoryCode=spaceships")]
    [InlineData("/listings?status=sold")]
    [InlineData("/listings?dealType=1")]
    [InlineData("/listings?sellerType=shop")]
    [InlineData("/listings?priceMin=cheap")]
    [InlineData("/market/groups?category=boats")]
    [InlineData("/market/groups/1?days=0")]
    [InlineData("/runs?limit=0")]
    [InlineData("/alerts?limit=501")]
    [InlineData("/shops/prices?brand=a%00b")] // PostgreSQL refuses a NUL character
    [InlineData("/resell/ideas?niche=a%00b")]
    public async Task Wrong_queries_are_400(string path) => Assert.Equal(HttpStatusCode.BadRequest, (await factory.SendAsync(HttpMethod.Get, path)).StatusCode);
}
