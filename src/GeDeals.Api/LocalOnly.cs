using System.Net;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace GeDeals.Api;

/// <summary>
/// The app has no login. It listens on this PC only, and these checks keep pages of other websites that are open in the
/// same browser from using it. There is no CORS policy, so they cannot read answers either.
/// </summary>
internal static class LocalOnly
{
    public const int Port = 5080;

    private static readonly string[] Hosts = ["127.0.0.1", "localhost"];

    public static void Listen(KestrelServerOptions kestrel, int port = Port)
    {
        kestrel.Configure(); // replaces the settings under "Kestrel", which could add other addresses
        kestrel.Listen(IPAddress.Loopback, port);
    }

    public static void UseLocalOnly(this WebApplication app)
    {
        var origins = Hosts.Select(h => $"http://{h}:{Port}").ToList();
        if (app.Environment.IsDevelopment())
            origins.AddRange(Hosts.Select(h => $"http://{h}:5173")); // npm run dev

        app.Use(async (context, next) =>
        {
            // Another name that points to 127.0.0.1 (DNS rebinding).
            if (!Hosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            var origin = context.Request.Headers.Origin.ToString();
            var reads = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
            if (!reads && origin.Length > 0 && !origins.Contains(origin))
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
