using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.TestSupport;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GeDeals.Api.Tests;

/// <summary>Server mode, off by default (docs/PLAN_0.13.md, section 11.4): the pure rules, and the app on this PC unchanged.</summary>
public class ServerModeTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly string _temp = Directory.CreateTempSubdirectory("ge-deals-server-").FullName;

    public void Dispose() => Directory.Delete(_temp, true);

    internal static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.GroupBy(v => v.Key).Select(g => new KeyValuePair<string, string?>(g.Key, g.Last().Value))).Build(); // the last value of a key wins

    private (string, string?)[] Full(params (string Key, string? Value)[] more) =>
    [
        ("App:Mode", "Server"), ("App:PublicHost", "deals.test"), ("Paths:Data", Path.Combine(_temp, "data")), ("Owner:User", "owner"), ("Owner:Hash", "AQAAAAIAAYagAAAAEhash"),
        .. more,
    ];

    // ---- 1: the app on this PC is unchanged ----

    [Fact]
    public void Without_a_mode_the_app_listens_on_127_0_0_1_and_its_port_only()
    {
        Assert.Equal([new IPEndPoint(IPAddress.Loopback, 5080)], ServerHost.Addresses(Config()));
        Assert.Equal([new IPEndPoint(IPAddress.Loopback, 5081)], ServerHost.Addresses(Config(("App:Port", "5081"))));
        // App:Urls means nothing without server mode.
        Assert.Equal([new IPEndPoint(IPAddress.Loopback, 5080)], ServerHost.Addresses(Config(("App:Urls", "http://0.0.0.0:80"), ("App:Mode", "local"))));
    }

    [Fact]
    public void Without_a_mode_every_path_is_the_one_of_0_12()
    {
        var local = Config(("Paths:Data", "/srv/ge-deals"));
        Assert.Equal(ProjectPaths.SecretsFile, AppPaths.SecretsFile(local));
        Assert.Equal(ProjectPaths.DailyBackups, AppPaths.DailyBackups(local));
        Assert.Equal(ProjectPaths.RawData, AppPaths.RawData(local));
        Assert.Equal(ProjectPaths.FailedPages, AppPaths.FailedPages(local));
        Assert.Equal(ProjectPaths.WebDist, AppPaths.WebDist(local));
        Assert.Equal(Path.Combine(ProjectPaths.Tools, "postgres", "pgsql", "bin", "pg_dump.exe"), AppPaths.PgDump(local));
        Assert.Equal(Backup.PgDump, AppPaths.PgDump(local));
        Assert.Null(AppPaths.LoginKeys(local));
        Assert.Null(ServerMode.Refusal(local, ProjectPaths.Root));
        Assert.True(AppHost.IsCopy(Config(("App:Port", "5081"))));
        Assert.False(AppHost.IsCopy(Config()));
    }

    [Fact]
    public async Task Without_a_mode_there_is_no_login_and_the_old_guards_hold()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.SendAsync(HttpMethod.Post, "/login", new LoginDto("owner", "a long password"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/api/status")).StatusCode);

        var other = new HttpRequestMessage(HttpMethod.Get, "/api/status");
        other.Headers.Host = "example.com";
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().SendAsync(other)).StatusCode);
        var post = new HttpRequestMessage(HttpMethod.Post, "/api/nothing") { Content = JsonContent.Create(new { }) };
        post.Headers.Add("Origin", "https://deals.test");
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.CreateClient().SendAsync(post)).StatusCode);

        var answer = await factory.CreateClient().GetAsync("/api/status");
        Assert.False(answer.Headers.Contains("Strict-Transport-Security"));
        Assert.False(answer.Headers.Contains("Set-Cookie"));
        var status = await factory.GetAsync<StatusDto>("/status");
        Assert.NotEqual("", status.ExtensionFolder);
        Assert.False(status.SignIn); // so the web app never asks /api/me

    }

    // ---- 5: paths of a server ----

    [Fact]
    public void Server_paths_are_under_the_data_folder_and_pg_bin()
    {
        var data = Path.Combine(_temp, "data");
        var server = Config(Full(("Paths:PgBin", "/usr/lib/postgresql/17/bin")));
        var ending = OperatingSystem.IsWindows() ? ".exe" : "";
        Assert.Equal(Path.Combine(data, "secrets.json"), AppPaths.SecretsFile(server));
        Assert.Equal(Path.Combine(data, "backups", "daily"), AppPaths.DailyBackups(server));
        Assert.Equal(Path.Combine(data, "raw"), AppPaths.RawData(server));
        Assert.Equal(Path.Combine(data, "keys"), AppPaths.LoginKeys(server));
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "wwwroot"), AppPaths.WebDist(server));
        Assert.Equal(Path.Combine("/usr/lib/postgresql/17/bin", "pg_dump" + ending), AppPaths.PgDump(server));

        var backup = new Backup(Path.Combine(data, "backups", "daily"), AppPaths.PgDump(server), "Host=x;Database=ge_deals");
        Assert.Equal(("pg_restore" + ending, Path.GetDirectoryName(AppPaths.PgDump(server))), (Path.GetFileName(backup.PgRestore), Path.GetDirectoryName(backup.PgRestore)));
        Assert.Equal(Path.Combine(ProjectPaths.Tools, "postgres", "pgsql", "bin", "pg_restore.exe"), new Backup(_temp, Backup.PgDump, "Host=x;Database=ge_deals").PgRestore);
        Assert.Null(AppPaths.SecretsFile(Config(("App:Mode", "Server")))); // no data folder: the start check refuses
    }

    [Fact]
    public void The_package_carries_the_postgresql_17_tools_and_no_chiseled_image()
    {
        var deploy = Path.Combine(ProjectPaths.Root, "deploy");
        var dockerfile = File.ReadAllText(Path.Combine(deploy, "Dockerfile"));
        Assert.DoesNotContain("chiseled", dockerfile, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("postgresql-client-17", dockerfile);
        Assert.Contains("mcr.microsoft.com/dotnet/aspnet:10.0", dockerfile);
        var compose = File.ReadAllText(Path.Combine(deploy, "compose.yaml"));
        Assert.Contains("Paths__PgBin: /usr/lib/postgresql/17/bin", compose);
        Assert.Contains("App__Mode: Server", compose);
        Assert.Contains("Worker__Enabled: \"false\"", compose);
        Assert.Contains("image: postgres:17", compose);
        Assert.True(File.Exists(Path.Combine(deploy, "Caddyfile")));
        Assert.True(File.Exists(Path.Combine(deploy, "ge-deals.service")));
        Assert.True(File.Exists(Path.Combine(ProjectPaths.Root, "docs", "guide", "server.md")));
    }

    [Fact]
    public void The_server_guide_stops_reading_at_home_with_the_one_real_switch()
    {
        var guide = File.ReadAllText(Path.Combine(ProjectPaths.Root, "docs", "guide", "server.md"));
        Assert.Contains(@"scripts\start.ps1 -NoCollect", guide);
        Assert.DoesNotContain("Data health's reading off", guide);
    }

    [Fact]
    public void The_build_stage_copies_every_file_that_a_program_embeds_from_outside_src()
    {
        var dockerfile = File.ReadAllText(Path.Combine(ProjectPaths.Root, "deploy", "Dockerfile")).ReplaceLineEndings("\n");
        var start = dockerfile.IndexOf(" AS build", StringComparison.Ordinal);
        var build = dockerfile[start..dockerfile.IndexOf("\nFROM ", start, StringComparison.Ordinal)];
        var outside = Directory.GetFiles(Path.Combine(ProjectPaths.Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => Regex.Matches(File.ReadAllText(project), @"EmbeddedResource Include=""\.\.\\\.\.\\([^""]+)"""))
            .Select(match => match.Groups[1].Value.Replace('\\', '/'))
            .ToList();
        Assert.NotEmpty(outside); // extension/shop-rules.json
        foreach (var file in outside)
            Assert.Contains($"COPY {file} {file}", build);
    }

    // ---- 6: start checks ----

    [Fact]
    public void Server_mode_needs_an_owner_a_public_host_and_a_data_folder()
    {
        Assert.Null(ServerMode.Refusal(Config(Full()), null));
        Assert.Contains("owner login", ServerMode.Refusal(Config([.. Full().Where(v => !v.Item1.StartsWith("Owner"))]), null));
        Assert.Contains("owner login", ServerMode.Refusal(Config(Full(("Owner:Hash", ""))), null));
        Assert.Contains("public host", ServerMode.Refusal(Config(Full(("App:PublicHost", null))), null));
        Assert.Contains("public host", ServerMode.Refusal(Config(Full(("App:PublicHost", "https://deals.test/"))), null));
        Assert.Contains("data folder", ServerMode.Refusal(Config(Full(("Paths:Data", ""))), null));
        var nothing = ServerMode.Refusal(Config(("App:Mode", "server")), null)!;
        Assert.Contains("owner login", nothing);
        Assert.Contains("public host", nothing);
        Assert.Contains("data folder", nothing);
        // The message names what is missing, never a value.
        Assert.DoesNotContain("AQAAAAIAAYagAAAAEhash", ServerMode.Refusal(Config(Full(("App:PublicHost", null))), null));
    }

    [Fact]
    public void Server_mode_never_starts_where_the_project_folder_is()
    {
        var program = Directory.CreateDirectory(Path.Combine(_temp, "program", "bin")).FullName;
        Assert.Null(ProjectPaths.FindRootOrNull(program));
        Assert.Null(ServerMode.Refusal(Config(Full()), ProjectPaths.FindRootOrNull(program)));

        File.WriteAllText(Path.Combine(_temp, "program", "GeDeals.sln"), "");
        Assert.Equal(Path.Combine(_temp, "program"), ProjectPaths.FindRootOrNull(program));
        Assert.Contains("project folder", ServerMode.Refusal(Config(Full()), ProjectPaths.FindRootOrNull(program)));
        // As on this PC: the program is under the project.
        Assert.Contains("project folder", ServerMode.Refusal(Config(Full()), ProjectPaths.FindRootOrNull()));
        Assert.False(ServerMode.Passed(Config(Full()), ProjectPaths.FindRootOrNull()));
    }

    [Fact]
    public void A_server_start_that_passed_is_the_real_app_and_nothing_else_is()
    {
        var server = Config(Full(("App:Port", "8080")));
        Assert.Null(AppHost.Refusal("Host=x;Database=ge_deals", 8080, serverPassed: true));
        Assert.False(AppHost.IsCopy(server, serverPassed: true));
        // Not passed: the rule of 0.10, whatever App:Mode says.
        Assert.NotNull(AppHost.Refusal("Host=x;Database=ge_deals", 8080, serverPassed: false));
        Assert.True(AppHost.IsCopy(server, serverPassed: false));
        // On this PC the project folder is found, so it never passes: a copy stays a copy.
        Assert.True(AppHost.IsCopy(Config(Full(("App:Port", "5081")))));
        Assert.NotNull(AppHost.Refusal("Host=x;Database=ge_deals", 5081, ServerMode.Passed(Config(Full(("App:Port", "5081"))), ProjectPaths.FindRootOrNull())));
    }

    /// <summary>
    /// On this PC, server mode with every setting does not start on ge_deals nor on a copy: the project folder is found. The connection string names a port
    /// where nothing listens, so that even a broken guard could never reach a real database.
    /// </summary>
    [Theory]
    [InlineData("ge_deals")]
    [InlineData("ge_deals_copy")]
    public void On_this_pc_server_mode_refuses_to_start_and_opens_nothing(string database)
    {
        var unreachable = new NpgsqlConnectionStringBuilder(factory.Database.ConnectionString) { Port = 1, Database = database, Timeout = 1 }.ConnectionString;
        var made = 0;
        using var app = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(Full(("App:Port", "5081"), ("ConnectionStrings:Default", unreachable))
                .Select(v => new KeyValuePair<string, string?>(v.Item1, v.Item2))));
            b.ConfigureTestServices(s => s.AddTransient<GeDeals.Valuation.TelegramSender>(_ => { made++; throw new InvalidOperationException("no sender"); }));
        });
        var error = Assert.ThrowsAny<Exception>(() => app.Services);
        Assert.Contains("project folder", error.ToString());
        Assert.DoesNotContain("Failed to connect", error.ToString());
        Assert.Equal(0, made);
        Assert.Empty(factory.TelegramApi.Requests);
        Assert.False(Directory.Exists(factory.Backups) && Directory.EnumerateFiles(factory.Backups).Any());
        Assert.False(Directory.Exists(Path.Combine(_temp, "data")));
    }

    [Theory]
    [InlineData("Host=x;Database=ge_deals")]
    [InlineData("Host=x;Database=ge_deals_copy")]
    [InlineData("Host=x;Database=ge_deals_test_")]
    [InlineData("Host=x")]
    public void Tests_never_use_another_database_than_their_own(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabase.Guard(connectionString));
        Assert.StartsWith(TestDatabase.Prefix, new NpgsqlConnectionStringBuilder(new TestDatabase().ConnectionString).Database);
        Assert.StartsWith(TestDatabase.Prefix, new NpgsqlConnectionStringBuilder(factory.Database.ConnectionString).Database);
    }

    // ---- 4: --set-owner ----

    [Fact]
    public async Task Set_owner_writes_a_pbkdf2_hash_and_never_the_password()
    {
        var real = new FileInfo(ProjectPaths.SecretsFile);
        var (realLength, realTime) = (real.Length, real.LastWriteTimeUtc);
        var file = Path.Combine(_temp, "data", "secrets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, """{"ConnectionStrings":{"Default":"x"},"Keys":{"ebay":{"id":"k"}}}""");
        var output = new StringWriter();

        Assert.Equal(0, await OwnerLogin.SetOwnerAsync(file, "owner", _ => "a long pass phrase", output));
        var text = File.ReadAllText(file);
        Assert.DoesNotContain("a long pass phrase", text);
        Assert.DoesNotContain("a long pass phrase", output.ToString());
        var saved = Config(("App:Mode", "Server"));
        var json = new ConfigurationBuilder().AddJsonFile(file).Build();
        Assert.Equal("owner", json["Owner:User"]);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<string>().VerifyHashedPassword("owner", json["Owner:Hash"]!, "a long pass phrase"));
        Assert.Equal(0x01, Convert.FromBase64String(json["Owner:Hash"]!)[0]); // format 3: PBKDF2
        Assert.Equal(("x", "k"), (json["ConnectionStrings:Default"], json["Keys:ebay:id"])); // the rest stays
        Assert.True(OwnerLogin.Matches(json, "owner", "a long pass phrase"));
        Assert.False(OwnerLogin.Matches(json, "owner", "a long pass phrasE"));
        Assert.False(OwnerLogin.Matches(json, "other", "a long pass phrase"));
        Assert.False(OwnerLogin.Matches(saved, "owner", "a long pass phrase"));

        var answers = new Queue<string>(["a long pass phrase", "another pass phrase"]);
        Assert.Equal(1, await OwnerLogin.SetOwnerAsync(file, "someone", _ => answers.Dequeue(), output));
        Assert.Equal(1, await OwnerLogin.SetOwnerAsync(file, "someone", _ => "short", output));
        Assert.Equal(2, await OwnerLogin.SetOwnerAsync(null, "someone", _ => "a long pass phrase", output));
        Assert.Equal(text, File.ReadAllText(file));

        real.Refresh();
        Assert.Equal((realLength, realTime), (real.Length, real.LastWriteTimeUtc));
    }

    /// <summary>On this PC --set-owner has no file: it would write an owner into the project's secrets file, which the local app never reads.</summary>
    [Fact]
    public void Set_owner_writes_only_in_server_mode()
    {
        Assert.Null(OwnerLogin.SecretsFileFor(Config()));
        var data = Path.Combine(_temp, "data");
        Assert.Equal(Path.Combine(data, "secrets.json"), OwnerLogin.SecretsFileFor(Config(("App:Mode", "Server"), ("Paths:Data", data))));
    }
}

/// <summary>The app in server mode on a test database, as on a server: no project folder, a temp data folder, an owner (11.4, tests 2, 3, 6 and 7).</summary>
public sealed class ServerFactory : ApiFactory
{
    public const string User = "owner", Password = "a long pass phrase", Host = "deals.test";

    public ServerFactory() => AppKeyStore = true;

    public string Data => Path.Combine(Folder, "data");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        Directory.CreateDirectory(Data);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:Mode"] = "Server", ["App:PublicHost"] = Host, ["Paths:Data"] = Data,
            ["Owner:User"] = User, ["Owner:Hash"] = new PasswordHasher<string>().HashPassword(User, Password),
        }));
        builder.ConfigureTestServices(services => services.AddSingleton(new ProjectFolder(null)));
    }

    /// <summary>A browser at an address of its own: each test has its own 5 tries a minute.</summary>
    public HttpClient Browser(string address, string scheme = "https")
    {
        var handler = Server.CreateHandler(context => context.Connection.RemoteIpAddress = IPAddress.Parse(address));
        return new HttpClient(new CookieContainerHandler { InnerHandler = handler }) { BaseAddress = new Uri($"{scheme}://{Host}") };
    }
}

public class ServerHostTests(ServerFactory app) : IClassFixture<ServerFactory>
{
    private static Task<HttpResponseMessage> LoginAsync(HttpClient browser, string password = ServerFactory.Password, string user = ServerFactory.User)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/login") { Content = JsonContent.Create(new LoginDto(user, password), options: JsonDefaults.Api) };
        request.Headers.Add("Origin", $"https://{ServerFactory.Host}");
        return browser.SendAsync(request);
    }

    // ---- 3: login ----

    [Fact]
    public async Task Every_api_route_needs_the_owner_login()
    {
        var browser = app.Browser("10.0.0.1");
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/shops/home")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, "a wrong pass phrase")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, user: "someone")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/status")).StatusCode);
        // The page of the web app opens, so it can show the sign-in.
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/shops/home")).StatusCode);
        Assert.Equal(ServerFactory.User, (await browser.GetFromJsonAsync<MeDto>("/api/me", JsonDefaults.Api))!.User);

        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/logout");
        logout.Headers.Add("Origin", $"https://{ServerFactory.Host}");
        Assert.Equal(HttpStatusCode.NoContent, (await browser.SendAsync(logout)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task The_cookie_is_http_only_secure_and_same_site_strict()
    {
        var response = await LoginAsync(app.Browser("10.0.0.2"));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("__Host-ge-deals=", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase); // 30 days, not only this browser session
    }

    [Fact]
    public async Task The_sixth_try_in_a_minute_is_refused_also_with_the_right_password()
    {
        var browser = app.Browser("10.0.0.3");
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(browser, "a wrong pass phrase")).StatusCode);
        var sixth = await LoginAsync(browser);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Contains("Too many tries. Wait a minute.", await sixth.Content.ReadAsStringAsync());
        // Another address has its own tries.
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(app.Browser("10.0.0.4"))).StatusCode);
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
    }

    [Fact]
    public async Task A_new_password_signs_every_browser_out()
    {
        var browser = app.Browser("10.0.0.9");
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/me")).StatusCode);
        // --set-owner again, then the app started again: a new hash (of the same pass phrase, so the other tests still sign in).
        app.Services.GetRequiredService<IConfiguration>()["Owner:Hash"] = new PasswordHasher<string>().HashPassword(ServerFactory.User, ServerFactory.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/me")).StatusCode);
    }

    // ---- 2: public host ----

    [Fact]
    public async Task Only_the_public_host_and_its_https_origin_are_allowed()
    {
        var browser = app.Browser("10.0.0.5");
        var evil = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        evil.Headers.Host = "evil.test";
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync(evil)).StatusCode);
        // The names of this PC are not the public host either.
        foreach (var local in new[] { "127.0.0.1", "localhost" })
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
            request.Headers.Host = local;
            Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync(request)).StatusCode);
        }

        // Before the login a change is refused too.
        var before = new HttpRequestMessage(HttpMethod.Post, "/api/nothing") { Content = JsonContent.Create(new { }) };
        before.Headers.Add("Origin", $"https://{ServerFactory.Host}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.SendAsync(before)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
        foreach (var (origin, expected) in new[]
                 {
                     ($"https://{ServerFactory.Host}", HttpStatusCode.NotFound), ($"http://{ServerFactory.Host}", HttpStatusCode.Forbidden),
                     ("https://evil.test", HttpStatusCode.Forbidden), ("http://127.0.0.1:5080", HttpStatusCode.Forbidden),
                     ("http://localhost:5080", HttpStatusCode.Forbidden),
                 })
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/nothing") { Content = JsonContent.Create(new { }) };
            request.Headers.Add("Origin", origin);
            Assert.True(expected == (await browser.SendAsync(request)).StatusCode, origin);
        }
    }

    // ---- 7: forwarded headers ----

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.6", false)]
    public async Task Forwarded_https_is_believed_only_from_loopback(string from, bool https)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.9");
        var response = await app.Browser(from, "http").SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        // HSTS is sent only on https, and only in server mode.
        Assert.Equal(https, response.Headers.Contains("Strict-Transport-Security"));
    }

    // ---- 6: the one real start in server mode ----

    [Fact]
    public async Task A_server_start_is_the_real_app_with_its_files_in_the_data_folder()
    {
        var configuration = app.Services.GetRequiredService<IConfiguration>();
        Assert.StartsWith(TestDatabase.Prefix, new NpgsqlConnectionStringBuilder(AppHost.ConnectionString(configuration)).Database);
        Assert.False(AppHost.IsCopy(configuration, ServerMode.Passed(configuration, null)));
        var keys = app.Services.GetRequiredService<KeyStore>();
        Assert.False(keys.IsCopy);
        Assert.Equal(Path.Combine(app.Data, "secrets.json"), keys.Path);

        var real = new FileInfo(ProjectPaths.SecretsFile);
        var (length, time) = (real.Length, real.LastWriteTimeUtc);
        await keys.SetAsync("ebay", new Dictionary<string, string> { ["id"] = "test-id" }, default);
        Assert.Contains("test-id", File.ReadAllText(keys.Path));
        real.Refresh();
        Assert.Equal((length, time), (real.Length, real.LastWriteTimeUtc));

        // The login keys are in the data folder, so a restart keeps the owner signed in.
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(app.Browser("10.0.0.7"))).StatusCode);
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(app.Data, "keys"), "*.xml"));
        var browser = app.Browser("10.0.0.8");
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(browser)).StatusCode);
        var status = (await browser.GetFromJsonAsync<StatusDto>("/api/status", JsonDefaults.Api))!;
        Assert.Equal("", status.ExtensionFolder); // the extension is for this PC only
        Assert.True(status.SignIn);
    }
}
