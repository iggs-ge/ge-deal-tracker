using GeDeals.Api;
using GeDeals.Api.Endpoints;
using GeDeals.Api.Worker;
using GeDeals.Collectors;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Valuation;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
// "--set-owner <user>" on a server's command line: the owner's login of server mode, and nothing else (docs/PLAN_0.13.md, section 11.2).
if (builder.Configuration["set-owner"] is { } owner)
    return await OwnerLogin.SetOwnerAsync(OwnerLogin.SecretsFileFor(builder.Configuration), owner, OwnerLogin.ReadHidden, Console.Out);
// On this PC the secrets file of the project; in server mode Paths:Data/secrets.json. Without Paths:Data the start check below refuses.
if (AppPaths.SecretsFile(builder.Configuration) is { } secretsFile)
    builder.Configuration.AddJsonFile(secretsFile, optional: ServerMode.IsOn(builder.Configuration));
// Set in code, so that no setting or environment variable alone can open the app to the network. On this PC: 127.0.0.1 and App:Port, 5080 without it
// (a copy beside the real app takes another port, docs/PLAN_0.10.md, section 8.4). Only server mode listens elsewhere (App:Urls), and it does not start
// without an owner login, a public host and a data folder on a machine without the project folder (ServerHost.Check, docs/PLAN_0.13.md, section 11.2).
builder.WebHost.ConfigureKestrel((context, kestrel) => ServerHost.Listen(kestrel, context.Configuration));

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
    var configuration = services.GetRequiredService<IConfiguration>();
    return new Backup(Backup.FolderOf(database, AppPaths.DailyBackups(configuration)), AppPaths.PgDump(configuration), database);
});
// The owner's API keys: only in the part "Keys" of the secrets file, never on a copy (docs/PLAN_0.11.md, section 4.3).
builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return new GeDeals.Core.Config.KeyStore(AppPaths.SecretsFile(configuration) ?? ProjectPaths.SecretsFile, AppHost.IsCopy(configuration));
});
// Receipts of the books: outside OneDrive, copied into the backups (docs/PLAN_0.13.md, section 8.2).
builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return GeDeals.Api.Books.ReceiptStore.For(AppHost.ConnectionString(configuration), AppPaths.Tools(configuration));
});
builder.Services.AddSingleton(new ProjectFolder(ProjectPaths.FindRootOrNull()));
builder.Services.AddOwnerLogin();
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

var server = ServerHost.Check(app);
await DatabaseStart.RunAsync(app.Services, app.Logger, server);

if (server)
{
    app.UseForwardedHeaders(ServerHost.Forwarded(app.Configuration));
    app.UseHsts();
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseLocalOnly();
if (server)
    app.UseOwnerLogin();

var webFolder = AppPaths.WebDist(app.Configuration);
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
api.MapSell();
api.MapResell();
api.MapShops();
api.MapFinds();
api.MapUpdates();
api.MapData();
api.MapDashboards();
api.MapAbroad();
api.MapImport();
api.MapTelegram();
api.MapBooks();
api.MapUsShops();
api.MapUsShow();
if (server)
    api.MapOwnerLogin();
api.Map("/{**path}", () => Results.NotFound());

app.Run();
return 0;

public partial class Program;
