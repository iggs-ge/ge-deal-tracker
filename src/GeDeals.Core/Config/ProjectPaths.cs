using Microsoft.Extensions.Configuration;

namespace GeDeals.Core.Config;

/// <summary>Finds the repository folder, so the app and the tests read the same git-ignored files.</summary>
public static class ProjectPaths
{
    public static string Root { get; } = FindRoot();
    public static string SecretsFile => Path.Combine(Root, ".secrets", "appsettings.Local.json");
    public static string RawData => Path.Combine(Root, "data", "raw");
    public static string WebDist => Path.Combine(Root, "web", "dist");
    /// <summary>The portable .NET SDK, PostgreSQL and the backups, outside the repository.</summary>
    public static string Tools => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ge-deal-tools");
    public static string DailyBackups => Path.Combine(Tools, "backups", "daily");
    /// <summary>Shop pages that could not be read, kept for 7 days on this PC only: outside the repository, which OneDrive copies to the cloud.</summary>
    public static string FailedPages => Path.Combine(Tools, "failed-pages");

    /// <summary>Connection string from .secrets/appsettings.Local.json. Never log the returned value.</summary>
    public static string ConnectionString() =>
        new ConfigurationBuilder().AddJsonFile(SecretsFile).Build().GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings:Default is missing in .secrets/appsettings.Local.json.");

    private static string FindRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "GeDeals.sln")))
                    return dir.FullName;
        throw new InvalidOperationException("GeDeals.sln was not found above the app folder or the current folder.");
    }
}
