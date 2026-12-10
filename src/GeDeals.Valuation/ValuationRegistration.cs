using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Shops;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Valuation;

public static class ValuationRegistration
{
    public static IServiceCollection AddGeDealsValuation(this IServiceCollection services)
    {
        services.AddScoped<IValuationService, ValuationService>();
        services.AddScoped<IAdvisorService, AdvisorService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IDealCheckService, DealCheckService>();
        services.AddScoped<IEvidenceService, EvidenceService>();
        services.AddScoped<IRuleService, RuleService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<AlertDispatcher>();
        services.AddScoped<IShopPriceService, ShopPriceService>();
        services.AddScoped<IShopTargetService, ShopTargetService>();
        services.AddScoped<IShopViewService, ShopViewService>();
        services.AddScoped<IFindService, FindService>();
        services.AddScoped<IResellService, ResellService>();
        services.AddScoped<INicheService, NicheService>();
        services.AddScoped<IBudgetService, BudgetService>();
        services.AddScoped<IImportService, Abroad.ImportService>();
        services.AddScoped<IChanceService, ChanceService>();
        services.AddScoped<IFlipService, FlipService>();
        services.AddScoped<IBriefService, BriefService>();
        services.AddSingleton<ShopWords>();
        // The bot token is part of the URL, so requests to Telegram must not be logged.
        services.AddHttpClient<TelegramSender>(nameof(ITelegramSender), http => http.Timeout = TimeSpan.FromSeconds(15)).RemoveAllLoggers();
        services.AddTransient<CopyTelegram>();
        // A copy beside the real app writes its messages to the log (docs/PLAN_0.10.md, section 8.4).
        services.AddTransient<ITelegramSender>(s => AppHost.IsCopy(s.GetRequiredService<IConfiguration>()) ? s.GetRequiredService<CopyTelegram>() : s.GetRequiredService<TelegramSender>());
        return services;
    }
}
