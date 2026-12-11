using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Shops;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Collectors;

public static class CollectorsRegistration
{
    public static IServiceCollection AddGeDealsCollectors(this IServiceCollection services)
    {
        services.AddHttpClient(SiteClient.HttpClientName, http =>
            {
                http.Timeout = TimeSpan.FromSeconds(30);
                http.MaxResponseContentBufferSize = 10 * 1024 * 1024; // the largest answer seen has 4.3 MB
                // The same plain browser headers as in docs/research/georgian-sites.md.
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
            })
            .ConfigurePrimaryHttpMessageHandler(services => new SocketsHttpHandler
            {
                UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All,
                // A proxy would look for the address by itself.
                UseProxy = false, ConnectCallback = services.GetRequiredService<SafeAddresses>().ConnectAsync,
            })
            .RemoveAllLoggers();

        services.AddSingleton(_ => new SafeAddresses());
        services.AddSingleton<SiteLimiter>();
        // Under Paths:Data in server mode (docs/PLAN_0.13.md, section 11.2); without a configuration the places of this PC.
        services.AddSingleton(s => s.GetService<Microsoft.Extensions.Configuration.IConfiguration>() is { } configuration
            ? new RawStore(AppPaths.RawData(configuration), AppPaths.FailedPages(configuration))
            : new RawStore(ProjectPaths.RawData, ProjectPaths.FailedPages));
        services.AddSingleton<ISiteConnector, MyAutoConnector>();
        services.AddSingleton<ISiteConnector, MyMarketConnector>();
        services.AddSingleton<ISiteConnector, MyPartsConnector>();
        services.AddSingleton<ISiteConnector, SsGeConnector>();
        services.AddSingleton<ISiteConnector, MyHomeConnector>();
        services.AddSingleton<ISiteConnector, AutoPapaConnector>();
        services.AddSingleton<ISiteConnector, GancxadebebiConnector>();
        foreach (var site in ShopReader.Sites)
            services.AddSingleton(site);
        foreach (var row in ShopSites.All)
            services.AddSingleton<IShopConnector>(new ShopSystemConnector(row));
        services.AddScoped<SiteClient>();
        services.AddScoped<UsDoor>();
        services.AddScoped<IUsListService, UsLister>();
        services.AddSingleton<IDnsLookup, SystemDns>();
        services.AddScoped<SiteCategories>();
        services.AddScoped<PageReader>();
        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<ILiveCheckService, LiveCheckService>();
        services.AddScoped<IPageImportService, PageImporter>();
        services.AddScoped<ShopReader>();
        services.AddScoped<IShopReader>(services => services.GetRequiredService<ShopReader>());
        services.AddScoped<IShopUpdateService, ShopUpdates>();
        services.AddScoped<IShopLookService, ShopLooker>();
        services.AddScoped<IShopPageImportService, ShopPageImporter>();
        services.AddScoped<IEvidenceCollector, EvidenceCollector>();
        services.AddScoped<IRateService, RateService>();
        // Sources abroad: official APIs with the owner's key only (docs/PLAN_0.11.md, sections 4 and 6). The key store is the host's.
        services.AddSingleton<Abroad.ApiTokens>();
        services.AddSingleton<Abroad.IAbroadApi, Abroad.EbayApi>();
        services.AddSingleton<Abroad.IAbroadApi, Abroad.BestBuyApi>();
        services.AddScoped<IAbroadReader, Abroad.AbroadReader>();
        return services;
    }
}
