using System.Net;
using GeDeals.Core.Config;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace GeDeals.Api;

/// <summary>
/// On this PC the app has no login. It listens on this PC only, and these checks keep pages of other websites that are open in the
/// same browser from using it. There is no CORS policy, so they cannot read answers either.
/// </summary>
internal static class LocalOnly
{
    /// <summary>The extension of "Save this page". Chrome makes this id from the key in extension/manifest.json, so no website and no other extension of the store can have it.</summary>
    public const string ExtensionId = "fmiggcdhcliimlcegbnhjnpogjgbnmic";
    /// <summary>The only change the extension may make, and only it.</summary>
    public const string ImportPath = "/api/page-imports";

    private static readonly string[] Hosts = ["127.0.0.1", "localhost"];

    /// <param name="port">App:Port, 5080 for the real app (docs/PLAN_0.10.md, section 8.4).</param>
    public static void Listen(KestrelServerOptions kestrel, int port)
    {
        kestrel.Configure(); // replaces the settings under "Kestrel", which could add other addresses
        kestrel.Listen(IPAddress.Loopback, port);
    }

    public static void UseLocalOnly(this WebApplication app)
    {
        var port = AppHost.Port(app.Configuration);
        var origins = Hosts.Select(h => $"http://{h}:{port}").ToList();
        if (app.Environment.IsDevelopment())
            origins.AddRange(Hosts.Select(h => $"http://{h}:5173")); // npm run dev
        // Server mode (docs/PLAN_0.13.md, section 11.2): only the public host, and changes only from its https:// origin. Nothing else.
        var hosts = Hosts.ToList();
        if (ServerMode.IsOn(app.Configuration) && ServerMode.PublicHost(app.Configuration) is { } publicHost)
        {
            hosts = [publicHost];
            origins = [$"https://{publicHost}"];
        }

        app.Use(async (context, next) =>
        {
            // Another name that points to 127.0.0.1 (DNS rebinding).
            if (!hosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            var origin = context.Request.Headers.Origin.ToString();
            var reads = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
            // A website or another extension cannot choose its origin. Programs on this PC can, but they can read the database anyway.
            var allowed = context.Request.Path.StartsWithSegments(ImportPath)
                ? origin == $"chrome-extension://{ExtensionId}" : origin.Length == 0 || origins.Contains(origin);
            if (!reads && !allowed)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            // Not inside a frame of another website, where clicks could be stolen.
            context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'none'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
    }
}
