using System.Net;
using GeDeals.Core.Config;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace GeDeals.Api;

/// <summary>The folder with GeDeals.sln above the program, or null on a server. A service, so that a test can stand for a machine without the project.</summary>
internal sealed record ProjectFolder(string? Path);

/// <summary>
/// Where the app listens, and what server mode adds in front of it (docs/PLAN_0.13.md, section 11.2). Without App:Mode it is 127.0.0.1 on App:Port, as in
/// 0.12.
/// </summary>
internal static class ServerHost
{
    public const string DefaultUrls = "http://127.0.0.1:8080";

    /// <summary>
    /// The addresses to listen on. On this PC only 127.0.0.1 and App:Port (5080). In server mode App:Urls (http only: Caddy does HTTPS in front), for example
    /// http://127.0.0.1:8080 behind Caddy on the same machine, or http://0.0.0.0:8080 inside a container whose port is not published.
    /// </summary>
    public static IReadOnlyList<IPEndPoint> Addresses(IConfiguration configuration)
    {
        if (!ServerMode.IsOn(configuration))
            return [new IPEndPoint(IPAddress.Loopback, AppHost.Port(configuration))];
        var urls = configuration["App:Urls"] is { Length: > 0 } text ? text : DefaultUrls;
        return [.. urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(url =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && IPAddress.TryParse(uri.Host.Trim('[', ']'), out var address) && uri.AbsolutePath == "/"
                ? new IPEndPoint(address, uri.Port)
                : throw new InvalidOperationException("App:Urls must be http://<address>:<port>, such as http://127.0.0.1:8080."))];
    }

    /// <summary>Replaces the settings under "Kestrel" and "urls", which could add other addresses.</summary>
    public static void Listen(KestrelServerOptions kestrel, IConfiguration configuration)
    {
        kestrel.Configure();
        foreach (var address in Addresses(configuration))
            kestrel.Listen(address);
    }

    /// <summary>X-Forwarded-For and X-Forwarded-Proto, believed only from loopback (the defaults) or from App:TrustedProxy (one address or network).</summary>
    public static ForwardedHeadersOptions Forwarded(IConfiguration configuration)
    {
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
        if (configuration["App:TrustedProxy"] is { Length: > 0 } trusted)
        {
            if (trusted.Contains('/'))
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(trusted));
            else
                options.KnownProxies.Add(IPAddress.Parse(trusted));
        }
        return options;
    }

    /// <summary>
    /// The start check of server mode, before the database and before Kestrel. Throws when server mode is on and a check fails.
    /// </summary>
    /// <returns>Whether the app runs in server mode.</returns>
    public static bool Check(WebApplication app)
    {
        if (!ServerMode.IsOn(app.Configuration))
            return false;
        if (ServerMode.Refusal(app.Configuration, app.Services.GetRequiredService<ProjectFolder>().Path) is { } refusal)
        {
            app.Logger.LogCritical("{Refusal}", refusal);
            throw new InvalidOperationException(refusal);
        }
        return true;
    }
}
