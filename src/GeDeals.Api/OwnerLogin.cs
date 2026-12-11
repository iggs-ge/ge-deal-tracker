using System.Security.Claims;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;

namespace GeDeals.Api;

/// <summary>
/// One owner's login, only in server mode (docs/PLAN_0.13.md, sections 11.2 and 11.3). The user name and a PBKDF2 hash are in the part "Owner" of the
/// secrets file, written by <c>--set-owner</c> on the server's command line. A cookie that only this site gets, over HTTPS, that scripts cannot read. On this
/// PC none of it is used: no route, no middleware, no cookie.
/// </summary>
internal static class OwnerLogin
{
    public const string Scheme = "Owner";
    /// <summary>"__Host-": the browser keeps it only when it is Secure, for the path "/" and without a domain.</summary>
    public const string CookieName = "__Host-ge-deals";
    public const int MinPasswordLength = 12;
    private const string PasswordClaim = "password";

    /// <summary>16 hex characters of the SHA-256 of the hash: a new password from --set-owner makes every cookie from before count for nothing.</summary>
    private static string PasswordMark(IConfiguration configuration) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(configuration["Owner:Hash"] ?? "")))[..16];

    /// <summary>Services only. There is no default scheme, so nothing reads the cookie unless <see cref="UseOwnerLogin"/> asks.</summary>
    public static void AddOwnerLogin(this IServiceCollection services)
    {
        services.AddAuthentication().AddCookie(Scheme, options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context => Status(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => Status(context.Response, StatusCodes.Status403Forbidden);
        });
        services.AddSingleton<LoginTries>();
        // The keys that sign the cookie: in Paths:Data/keys (mode 700), so a restart keeps the owner signed in. Not encrypted at rest (docs/guide/server.md).
        services.AddDataProtection().SetApplicationName("ge-deals");
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, ILoggerFactory>((options, configuration, logs) =>
        {
            if (AppPaths.LoginKeys(configuration) is not { } folder)
                return;
            var keys = OperatingSystem.IsWindows()
                ? Directory.CreateDirectory(folder)
                : Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            options.XmlRepository = new FileSystemXmlRepository(keys, logs);
        });
    }

    /// <summary>Every /api route needs the owner's cookie, except POST /api/login. The web app's own files stay open: they hold no data.</summary>
    public static void UseOwnerLogin(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.Equals("/api/login", StringComparison.OrdinalIgnoreCase))
            {
                var result = await context.AuthenticateAsync(Scheme);
                // A cookie of an owner who was replaced by --set-owner, or from before a new password, counts for nothing.
                if (!result.Succeeded || !string.Equals(result.Principal.Identity?.Name, app.Configuration["Owner:User"], StringComparison.Ordinal)
                    || result.Principal.FindFirst(PasswordClaim)?.Value != PasswordMark(app.Configuration))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                context.User = result.Principal;
            }
            await next();
        });
    }

    public static void MapOwnerLogin(this RouteGroupBuilder api)
    {
        api.MapPost("/login", async (LoginDto input, HttpContext context, IConfiguration configuration, LoginTries tries) =>
        {
            if (!tries.Allow(context.Connection.RemoteIpAddress?.ToString() ?? "unknown"))
                return Results.Problem(title: "Too many tries. Wait a minute.", statusCode: StatusCodes.Status429TooManyRequests);
            if (!Matches(configuration, input.User, input.Password))
                return Results.Problem(title: "Wrong user name or password.", statusCode: StatusCodes.Status401Unauthorized);
            var owner = configuration["Owner:User"]!;
            await context.SignInAsync(Scheme, new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, owner), new Claim(PasswordClaim, PasswordMark(configuration))], Scheme)),
                new AuthenticationProperties { IsPersistent = true });
            return Results.NoContent();
        });
        api.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(Scheme);
            return Results.NoContent();
        });
        api.MapGet("/me", (HttpContext context) => new MeDto(context.User.Identity!.Name!));
    }

    /// <summary>The hash is checked also for a wrong user name, so the time of the answer does not tell whether the name was right.</summary>
    public static bool Matches(IConfiguration configuration, string user, string password)
    {
        if (configuration["Owner:User"] is not { Length: > 0 } owner || configuration["Owner:Hash"] is not { Length: > 0 } hash)
            return false;
        bool verified;
        try
        {
            verified = new PasswordHasher<string>().VerifyHashedPassword(owner, hash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false; // not a hash of PasswordHasher
        }
        return verified && string.Equals(user.Trim(), owner, StringComparison.Ordinal);
    }

    /// <summary>The file --set-owner writes: only in server mode (Paths:Data/secrets.json). On this PC null, so the project's secrets file is left alone.</summary>
    public static string? SecretsFileFor(IConfiguration configuration) => ServerMode.IsOn(configuration) ? AppPaths.SecretsFile(configuration) : null;

    /// <summary>
    /// <c>--set-owner &lt;user&gt;</c>: reads the password twice from standard input, never from the command line or a setting, and writes the user name and a
    /// PBKDF2 hash (ASP.NET Core PasswordHasher) into the part "Owner" of the secrets file. The password itself is never written or shown.
    /// </summary>
    /// <returns>The exit code: 0 when it was written.</returns>
    public static async Task<int> SetOwnerAsync(string? secretsFile, string user, Func<string, string?> readPassword, TextWriter output)
    {
        if (secretsFile is null)
        {
            await output.WriteLineAsync("--set-owner is for server mode: set App__Mode=Server and Paths__Data first.");
            return 2;
        }
        user = user.Trim();
        if (user.Length is 0 or > 64 || user.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            await output.WriteLineAsync("The user name must be 1 to 64 characters without spaces.");
            return 2;
        }
        var password = readPassword("Password: ");
        if (password is null || password.Length < MinPasswordLength)
        {
            await output.WriteLineAsync($"The password must have at least {MinPasswordLength} characters. Nothing was changed.");
            return 1;
        }
        if (readPassword("The same password again: ") != password)
        {
            await output.WriteLineAsync("The two passwords are not the same. Nothing was changed.");
            return 1;
        }
        var folder = Path.GetDirectoryName(Path.GetFullPath(secretsFile))!;
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        await new KeyStore(secretsFile, isCopy: false).SetOwnerAsync(user, new PasswordHasher<string>().HashPassword(user, password), default);
        await output.WriteLineAsync($"The owner login of {user} is saved. Start the app again to use it.");
        return 0;
    }

    /// <summary>A password typed on the console without showing it; from a pipe, one line.</summary>
    public static string? ReadHidden(string prompt)
    {
        Console.Error.Write(prompt);
        if (Console.IsInputRedirected)
            return Console.In.ReadLine();
        var text = new System.Text.StringBuilder();
        for (var key = Console.ReadKey(intercept: true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(intercept: true))
        {
            if (key.Key == ConsoleKey.Backspace)
                text.Length = Math.Max(0, text.Length - 1);
            else if (!char.IsControl(key.KeyChar))
                text.Append(key.KeyChar);
        }
        Console.Error.WriteLine();
        return text.ToString();
    }

    private static Task Status(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}

/// <summary>At most 5 tries of POST /api/login a minute from one address; then 429 until the oldest is a minute old.</summary>
internal sealed class LoginTries(TimeProvider clock)
{
    public const int PerMinute = 5;
    private readonly Dictionary<string, Queue<DateTimeOffset>> _tries = [];

    public bool Allow(string address)
    {
        var now = clock.GetUtcNow();
        lock (_tries)
        {
            foreach (var old in _tries.Where(t => t.Value.All(at => now - at >= TimeSpan.FromMinutes(1))).Select(t => t.Key).ToList())
                _tries.Remove(old);
            if (!_tries.TryGetValue(address, out var times))
                _tries[address] = times = new Queue<DateTimeOffset>();
            while (times.Count > 0 && now - times.Peek() >= TimeSpan.FromMinutes(1))
                times.Dequeue();
            if (times.Count >= PerMinute)
                return false;
            times.Enqueue(now);
            return true;
        }
    }
}
