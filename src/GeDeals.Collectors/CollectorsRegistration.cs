using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Collectors;

public static class CollectorsRegistration
{
    public static IServiceCollection AddGeDealsCollectors(this IServiceCollection services)
    {
        services.AddHttpClient(SiteClient.HttpClientName, http =>
            {
                http.Timeout = TimeSpan.FromSeconds(30);
                // The same plain browser headers as in docs/research/georgian-sites.md.
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All,
            })
            .RemoveAllLoggers();

        services.AddSingleton<SiteLimiter>();
        services.AddSingleton(_ => new RawStore(ProjectPaths.RawData));
        services.AddSingleton<ISiteConnector, MyAutoConnector>();
        services.AddSingleton<ISiteConnector, MyMarketConnector>();
        services.AddSingleton<ISiteConnector, MyPartsConnector>();
        services.AddSingleton<ISiteConnector, SsGeConnector>();
        services.AddSingleton<ISiteConnector, MyHomeConnector>();
        services.AddSingleton<ISiteConnector, AutoPapaConnector>();
        services.AddSingleton<ISiteConnector, GancxadebebiConnector>();
        services.AddScoped<SiteClient>();
        services.AddScoped<SiteCategories>();
        services.AddScoped<PageReader>();
        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<ILiveCheckService, LiveCheckService>();
        services.AddScoped<IEvidenceCollector, EvidenceCollector>();
        services.AddScoped<IRateService, RateService>();
        return services;
    }
}
