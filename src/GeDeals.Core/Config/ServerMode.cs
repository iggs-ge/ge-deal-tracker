using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace GeDeals.Core.Config;

/// <summary>
/// Server mode (docs/PLAN_0.13.md, section 11): on only with App:Mode = Server. Then the app refuses to start unless it has an owner login, a public host
/// and a data folder, on a machine without the project folder: one setting alone cannot open the app, and it never runs as a server from the working folder.
/// Without App:Mode every path is the one of the app on this PC.
/// </summary>
public static partial class ServerMode
{
    public const string Name = "Server";

    public static bool IsOn(IConfiguration configuration) => string.Equals(configuration["App:Mode"], Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>App:PublicHost as a plain host name in small letters (deals.example.ge); null when it is missing or not a host name.</summary>
    public static string? PublicHost(IConfiguration configuration) =>
        configuration["App:PublicHost"]?.Trim().ToLowerInvariant() is { } host && HostName().IsMatch(host) ? host : null;

    /// <summary>Paths:Data in server mode, as a full path. Null on this PC, and when it is missing.</summary>
    public static string? DataFolder(IConfiguration configuration) =>
        IsOn(configuration) && configuration["Paths:Data"] is { Length: > 0 } data ? Path.GetFullPath(data) : null;

    /// <summary>
    /// Null when server mode may start. The message names what is missing, never a value. Pure: the caller finds the project folder
    /// (<see cref="ProjectPaths.FindRootOrNull"/>); tests give a folder of their own.
    /// </summary>
    /// <param name="projectFolder">The folder with GeDeals.sln above the program, or null.</param>
    public static string? Refusal(IConfiguration configuration, string? projectFolder)
    {
        if (!IsOn(configuration))
            return null;
        List<string> missing = [];
        if (string.IsNullOrWhiteSpace(configuration["Owner:User"]) || string.IsNullOrWhiteSpace(configuration["Owner:Hash"]))
            missing.Add("an owner login (Owner in the secrets file: run the app once with --set-owner <user>)");
        if (PublicHost(configuration) is null)
            missing.Add("a public host (App:PublicHost, a host name such as deals.example.ge)");
        if (DataFolder(configuration) is null)
            missing.Add("a data folder (Paths:Data)");
        if (projectFolder is not null)
            missing.Add("a machine without the project folder (GeDeals.sln is above the program: server mode never runs from the working folder)");
        return missing.Count == 0 ? null : "Server mode does not start. It needs " + string.Join("; ", missing) + ".";
    }

    /// <summary>Server mode is on and its start checks pass.</summary>
    public static bool Passed(IConfiguration configuration, string? projectFolder) => IsOn(configuration) && Refusal(configuration, projectFolder) is null;

    [GeneratedRegex("^(?=.{1,253}$)[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)+$")]
    private static partial Regex HostName();
}

/// <summary>
/// Where the app keeps its files. On this PC the 0.12 places (<see cref="ProjectPaths"/>); in server mode everything under Paths:Data, which takes the place
/// of %USERPROFILE%\ge-deal-tools. Paths:PgBin names the folder of pg_dump and pg_restore in both modes.
/// </summary>
public static class AppPaths
{
    /// <summary>The secrets file. In server mode Paths:Data/secrets.json, and null while Paths:Data is missing (then the start check refuses).</summary>
    public static string? SecretsFile(IConfiguration configuration) =>
        ServerMode.IsOn(configuration) ? ServerMode.DataFolder(configuration) is { } data ? Path.Combine(data, "secrets.json") : null : ProjectPaths.SecretsFile;

    /// <summary>The folder that holds backups, receipts and failed pages.</summary>
    public static string Tools(IConfiguration configuration) => ServerMode.DataFolder(configuration) ?? ProjectPaths.Tools;

    public static string DailyBackups(IConfiguration configuration) => Path.Combine(Tools(configuration), "backups", "daily");

    public static string RawData(IConfiguration configuration) => ServerMode.DataFolder(configuration) is { } data ? Path.Combine(data, "raw") : ProjectPaths.RawData;

    public static string FailedPages(IConfiguration configuration) => Path.Combine(Tools(configuration), "failed-pages");

    /// <summary>Signing keys of the login cookie; only in server mode.</summary>
    public static string? LoginKeys(IConfiguration configuration) => ServerMode.DataFolder(configuration) is { } data ? Path.Combine(data, "keys") : null;

    /// <summary>pg_dump: in Paths:PgBin when it is set (no .exe on Linux), otherwise the portable PostgreSQL of this PC.</summary>
    public static string PgDump(IConfiguration configuration) => configuration["Paths:PgBin"] is { Length: > 0 } bin
        ? Path.Combine(bin, "pg_dump" + (OperatingSystem.IsWindows() ? ".exe" : ""))
        : LocalPgDump;

    public static string LocalPgDump => Path.Combine(ProjectPaths.Tools, "postgres", "pgsql", "bin", "pg_dump.exe");

    /// <summary>The built web app: WebDist when set; in server mode the program's own wwwroot; otherwise web/dist of the project.</summary>
    public static string WebDist(IConfiguration configuration) => configuration["WebDist"] is { Length: > 0 } folder ? folder
        : ServerMode.IsOn(configuration) ? Path.Combine(AppContext.BaseDirectory, "wwwroot") : ProjectPaths.WebDist;
}
