using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using Npgsql;

namespace GeDeals.Api.Worker;

/// <summary>Copies of the database, because the history in it cannot be collected again (docs/TECHNICAL.md, section 5.1).</summary>
/// <param name="folder">Only files named ge_deals-yyyy-MM-dd.dump in it are ever deleted.</param>
/// <param name="program">pg_dump.</param>
/// <param name="connectionString">Never log it.</param>
internal sealed partial class Backup(string folder, string program, string connectionString)
{
    private const int Kept = 14;
    private const string DayFormat = "yyyy-MM-dd";

    public static string PgDump => Path.Combine(ProjectPaths.Tools, "postgres", "pgsql", "bin", "pg_dump.exe");

    /// <summary>A copy of the app with another database would replace the file of the day, and then the real one would have none.</summary>
    public static string FolderOf(string connectionString) => new NpgsqlConnectionStringBuilder(connectionString).Database is { } name and not "ge_deals"
        ? Path.Combine(ProjectPaths.DailyBackups, name) : ProjectPaths.DailyBackups;

    /// <summary>When the newest finished file was written.</summary>
    public DateTimeOffset? LastAt => Directory.Exists(folder)
        ? new DirectoryInfo(folder).EnumerateFiles("*.dump").Max(f => (DateTimeOffset?)new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero)) : null;

    public bool HasDay(DateOnly day) => File.Exists(FileOf(day));

    public async Task DailyAsync(DateOnly day, CancellationToken ct)
    {
        await DumpAsync(FileOf(day), ct);
        DeleteOld();
    }

    /// <summary>Before the app changes the tables.</summary>
    public Task BeforeUpdateAsync(DateTimeOffset now, CancellationToken ct) =>
        DumpAsync(Path.Combine(folder, $"before-update-{now.ToOffset(TbilisiTime.Offset):yyyy-MM-dd-HHmmss}.dump"), ct);

    private string FileOf(DateOnly day) => Path.Combine(folder, $"ge_deals-{day.ToString(DayFormat, CultureInfo.InvariantCulture)}.dump");

    private async Task DumpAsync(string file, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var database = new NpgsqlConnectionStringBuilder(connectionString);
        var temporary = file + ".tmp";
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
            ArgumentList =
            {
                "-Fc", "--no-password", "-h", database.Host!, "-p", database.Port.ToString(CultureInfo.InvariantCulture), "-U", database.Username!,
                "-d", database.Database!, "-f", temporary,
            },
        };
        start.Environment["PGPASSWORD"] = database.Password; // of this one process
        using var process = Process.Start(start) ?? throw new InvalidOperationException("pg_dump did not start.");
        try
        {
            var problem = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"pg_dump ended with {process.ExitCode}: {(await problem).Trim()}");
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync(CancellationToken.None);
            }
            File.Delete(temporary);
            throw;
        }
        File.Move(temporary, file, overwrite: true);
    }

    /// <summary>The last 14 stay, and the first one of every month.</summary>
    private void DeleteOld()
    {
        var days = new DirectoryInfo(folder).EnumerateFiles().Select(f => (File: f, Match: DailyFile().Match(f.Name))).Where(f => f.Match.Success)
            .Select(f => (f.File, Day: f.Match.Groups[1].Value)).OrderByDescending(f => f.Day, StringComparer.Ordinal).ToList();
        var monthly = days.GroupBy(f => f.Day[..7]).Select(g => g.Min(f => f.Day)).ToHashSet();
        foreach (var (file, day) in days.Skip(Kept))
            if (!monthly.Contains(day))
                file.Delete();
    }

    [GeneratedRegex(@"^ge_deals-([0-9]{4}-[0-9]{2}-[0-9]{2})\.dump$")]
    private static partial Regex DailyFile();
}
