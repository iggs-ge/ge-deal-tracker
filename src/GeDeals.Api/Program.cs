using GeDeals.Api;
using GeDeals.Api.Endpoints;
using GeDeals.Api.Worker;
using GeDeals.Collectors;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Valuation;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(ProjectPaths.SecretsFile, optional: false);
// Set in code, so that no setting or environment variable can open the app to the network.
// The port is App:Port, 5080 without it: a copy beside the real app takes another one (docs/PLAN_0.10.md, section 8.4).
builder.WebHost.ConfigureKestrel(kestrel => LocalOnly.Listen(kestrel, AppHost.Port(builder.Configuration)));

// The secrets file comes after the environment variables, but it has no "App" part, so App__Database can name the database of a copy.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    AppDbContext.Configure(options, AppHost.ConnectionString(services.GetRequiredService<IConfiguration>())));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<GeDeals.Api.Endpoints.NetsLoads>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    JsonDefaults.Apply(options.SerializerOptions);
    // A missing or null member that the contract requires is a 400, not a crash later.
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
});
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false); // 400 in every environment
builder.Services.AddProblemDetails();
builder.Services.AddGeDealsCollectors();
builder.Services.AddGeDealsValuation();
builder.Services.AddSingleton(services =>
{
    var database = AppHost.ConnectionString(services.GetRequiredService<IConfiguration>());
    return new Backup(Backup.FolderOf(database), Backup.PgDump, database);
});
// The owner's API keys: only in the part "Keys" of the secrets file, never on a copy (docs/PLAN_0.11.md, section 4.3).
builder.Services.AddSingleton(services => new GeDeals.Core.Config.KeyStore(ProjectPaths.SecretsFile, AppHost.IsCopy(services.GetRequiredService<IConfiguration>())));
builder.Services.AddSingleton<IDisks, Disks>();
builder.Services.AddSingleton<BackupChecker>();
builder.Services.AddSingleton<JobQueue>();
builder.Services.AddSingleton<ShopBoard>();
builder.Services.AddSingleton<AbroadIdeas>();
builder.Services.AddSingleton<GeDeals.Core.Shops.ShopSameCache>();
builder.Services.AddSingleton<JobRunner>();
builder.Services.AddHostedService<CollectionWorker>();
builder.Services.AddHostedService<ShopLanes>();

var app = builder.Build();

await DatabaseStart.RunAsync(app.Services, app.Logger);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseLocalOnly();

var webFolder = app.Configuration["WebDist"] ?? ProjectPaths.WebDist;
if (Directory.Exists(webFolder))
{
    var files = new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(webFolder),
        // The other files have a hash in their name. The page itself must be asked for again after an update.
        OnPrepareResponse = file =>
        {
            if (file.File.Name == "index.html")
                file.Context.Response.Headers.CacheControl = "no-cache";
        },
    };
    app.UseStaticFiles(files);
    app.MapFallbackToFile("index.html", files);
}

var api = app.MapGroup("/api");
api.MapSystem();
api.MapSources();
api.MapFocusTargets();
api.MapListings();
api.MapAdvisor();
api.MapMarket();
api.MapCollecting();
api.MapPageImports();
api.MapRules();
api.MapFlips();
api.MapResell();
api.MapShops();
api.MapFinds();
api.MapUpdates();
api.MapData();
api.MapDashboards();
api.MapAbroad();
api.MapImport();
api.Map("/{**path}", () => Results.NotFound());

app.Run();

public partial class Program;
