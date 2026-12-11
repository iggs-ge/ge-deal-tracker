using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using Npgsql;

namespace GeDeals.Api.Worker;

/// <summary>The rows of the counted tables right before and right after a daily dump. A restore of it must have a number between the two.</summary>
internal sealed record BackupCounts(Dictionary<string, long> Before, Dictionary<string, long> After);

/// <summary>Copies of the database, because the history in it cannot be collected again (docs/TECHNICAL.md, section 5.1).</summary>
/// <param name="folder">Only files named ge_deals-yyyy-MM-dd.dump in it are ever deleted, and their counts.</param>
/// <param name="program">pg_dump. pg_restore is taken from the same folder.</param>
/// <param name="connectionString">Never log it.</param>
internal sealed partial class Backup(string folder, string program, string connectionString)
{
    private const int Kept = 14;
    private const string DayFormat = "yyyy-MM-dd", CountsEnd = ".counts.json";
    /// <summary>The history and the purchases: what a restore must bring back (docs/PLAN_0.10.md, section 8.3).</summary>
    public static readonly string[] CountedTables = ["shop_prices", "shop_items", "shop_stock", "listings", "flips"];
    /// <summary>The folder of the second copy on another drive.</summary>
    public const string CopyFolderName = "ge-deal-tracker-backups";

    /// <summary>pg_dump of this PC. A server names its own folder in Paths:PgBin (<see cref="AppPaths.PgDump"/>).</summary>
    public static string PgDump => AppPaths.LocalPgDump;

    /// <summary>A copy of the app with another database would replace the file of the day, and then the real one would have none.</summary>
    public static string FolderOf(string connectionString) => FolderOf(connectionString, ProjectPaths.DailyBackups);

    /// <param name="daily">The folder of the daily dumps of the real app: on a server under Paths:Data.</param>
    public static string FolderOf(string connectionString, string daily) => new NpgsqlConnectionStringBuilder(connectionString).Database is { } name and not AppHost.RealDatabase
        ? Path.Combine(daily, name) : daily;

    /// <summary>pg_restore, beside pg_dump and with its ending: pg_restore.exe on Windows, pg_restore on Linux.</summary>
    public string PgRestore => Path.Combine(Path.GetDirectoryName(program) ?? "", "pg_restore" + Path.GetExtension(program));

    public string Folder => folder;

    /// <summary>The name of the database that is saved.</summary>
    public string Database => new NpgsqlConnectionStringBuilder(connectionString).Database!;

    /// <summary>When the newest finished file was written.</summary>
    public DateTimeOffset? LastAt => Directory.Exists(folder)
        ? new DirectoryInfo(folder).EnumerateFiles("*.dump").Max(f => (DateTimeOffset?)new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero)) : null;

    public bool HasDay(DateOnly day) => File.Exists(FileOf(day));

    /// <summary>The newest daily file, not one of an update.</summary>
    public string? NewestDaily() => Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder).Where(f => DailyFile().IsMatch(Path.GetFileName(f))).OrderDescending(StringComparer.Ordinal).FirstOrDefault() : null;

    /// <summary>
    /// The counts are written next to the dump, before it gets its name: a check that finds the dump finds its counts too. When the tables cannot be counted
    /// the dump is still made, without them.
    /// </summary>
    public async Task DailyAsync(DateOnly day, CancellationToken ct)
    {
        var file = FileOf(day);
        var before = await TryCountAsync(ct);
        await DumpAsync(file, ct, async () =>
        {
            var after = before is null ? null : await TryCountAsync(ct);
            File.Delete(CountsOf(file)); // of an earlier dump of the same day
            if (before is not null && after is not null)
                await File.WriteAllTextAsync(CountsOf(file), JsonSerializer.Serialize(new BackupCounts(before, after), JsonDefaults.Storage), ct);
        });
        DeleteOld(folder);
    }

    /// <summary>Before the app changes the tables.</summary>
    public Task BeforeUpdateAsync(DateTimeOffset now, CancellationToken ct) =>
        DumpAsync(Path.Combine(folder, $"before-update-{now.ToOffset(TbilisiTime.Offset):yyyy-MM-dd-HHmmss}.dump"), ct);

    public string FileOf(DateOnly day) => Path.Combine(folder, $"ge_deals-{day.ToString(DayFormat, CultureInfo.InvariantCulture)}.dump");

    public static string CountsOf(string dump) => dump + CountsEnd;

    /// <summary>Null when the dump has none: it was made before version 0.10, or the tables could not be counted.</summary>
    public static async Task<BackupCounts?> ReadCountsAsync(string dump, CancellationToken ct) =>
        File.Exists(CountsOf(dump)) ? JsonSerializer.Deserialize<BackupCounts>(await File.ReadAllTextAsync(CountsOf(dump), ct), JsonDefaults.Storage) : null;

    /// <summary>Where the second copy goes on another drive. A copy of the app with another database has a folder of its own there too.</summary>
    public string CopyFolder(string root) =>
        Database == AppHost.RealDatabase ? Path.Combine(root, CopyFolderName) : Path.Combine(root, CopyFolderName, Database);

    /// <summary>Writes the daily file of this day and its counts to the second folder, and keeps there as many as here.</summary>
    public void CopyTo(DateOnly day, string target)
    {
        Directory.CreateDirectory(target);
        var file = FileOf(day);
        foreach (var source in new[] { file, CountsOf(file) }.Where(File.Exists))
        {
            var to = Path.Combine(target, Path.GetFileName(source));
            File.Copy(source, to + ".tmp", overwrite: true); // a drive that is pulled out leaves no half file with the right name
            File.Move(to + ".tmp", to, overwrite: true);
        }
        DeleteOld(target);
    }

    /// <summary>The rows of <see cref="CountedTables"/> in this database, or in another one on the same server.</summary>
    public async Task<Dictionary<string, long>> CountAsync(string? database, CancellationToken ct)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false };
        if (database is not null)
            builder.Database = database;
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(ct);
        var counts = new Dictionary<string, long>();
        foreach (var table in CountedTables)
        {
            await using var command = new NpgsqlCommand($"select count(*) from \"{table}\"", connection);
            counts[table] = (long)(await command.ExecuteScalarAsync(ct))!;
        }
        return counts;
    }

    /// <summary>A new, empty database beside the real one. One that a stopped check left is dropped first.</summary>
    public async Task CreateScratchAsync(string name, CancellationToken ct)
    {
        await DropScratchAsync(name, ct);
        await OnServerAsync($"create database \"{Plain(name)}\"", ct);
    }

    /// <summary>
    /// Without "force" first: the server then stops an autovacuum worker of the restored database by itself, which "force" may not
    /// (permission denied to terminate process, seen in the full test run). "Force" only for a connection that a stopped check left.
    /// </summary>
    public async Task DropScratchAsync(string name, CancellationToken ct)
    {
        try
        {
            await OnServerAsync($"drop database if exists \"{Plain(name)}\"", ct);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ObjectInUse)
        {
            await OnServerAsync($"drop database if exists \"{Plain(name)}\" with (force)", ct);
        }
    }

    public async Task<bool> ScratchExistsAsync(string name, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false }.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("select exists (select 1 from pg_database where datname = $1)", connection) { Parameters = { new() { Value = name } } };
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>pg_restore of a dump into a database of <see cref="CreateScratchAsync"/>, without owners and rights: it belongs to the user of the app.</summary>
    public Task RestoreAsync(string dump, string database, CancellationToken ct) =>
        RunAsync(PgRestore, ["--no-owner", "--no-privileges", "--exit-on-error", "-d", Plain(database), dump], ct);

    private async Task OnServerAsync(string sql, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false }.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 600 };
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Names come from the name of the database, which <see cref="AppHost"/> allows only in small letters, digits and _.</summary>
    private static string Plain(string name) => ScratchName().IsMatch(name) ? name : throw new ArgumentException("Not a plain name of a database.", nameof(name));

    private async Task<Dictionary<string, long>?> TryCountAsync(CancellationToken ct)
    {
        try
        {
            return await CountAsync(null, ct);
        }
        catch (Exception e) when (e is NpgsqlException or InvalidOperationException && !ct.IsCancellationRequested)
        {
            return null; // pg_dump says what is wrong
        }
    }

    /// <param name="beforeName">Runs when the dump is whole, before it gets its name.</param>
    private async Task DumpAsync(string file, CancellationToken ct, Func<Task>? beforeName = null)
    {
        Directory.CreateDirectory(folder);
        var temporary = file + ".tmp";
        try
        {
            // Offers abroad are short copies that their licences make us delete (docs/PLAN_0.11.md, section 6.3): the table, never its rows. A pattern that
            // matches no table, in a database before 0.11, is no error for pg_dump.
            await RunAsync(program, ["-Fc", "--exclude-table-data=abroad_offers", "-d", Database, "-f", temporary], ct);
            if (beforeName is not null)
                await beforeName();
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
        File.Move(temporary, file, overwrite: true);
    }

    /// <summary>pg_dump or pg_restore with the server, the user and the password of the connection string. The password is in the environment of this one process.</summary>
    private async Task RunAsync(string path, string[] arguments, CancellationToken ct)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString);
        var start = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var argument in (string[])["--no-password", "-h", database.Host!, "-p", database.Port.ToString(CultureInfo.InvariantCulture), "-U", database.Username!, .. arguments])
            start.ArgumentList.Add(argument);
        start.Environment["PGPASSWORD"] = database.Password;
        var name = Path.GetFileNameWithoutExtension(path);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{name} did not start.");
        try
        {
            var problem = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"{name} ended with {process.ExitCode}: {(await problem).Trim()}");
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync(CancellationToken.None);
            }
            throw;
        }
    }

    /// <summary>The day in the name of a daily file; the first day of all when there is none.</summary>
    public static DateOnly DayOfDaily(string? file) => file is not null && DailyFile().Match(Path.GetFileName(file)) is { Success: true } match
        ? DateOnly.ParseExact(match.Groups[1].Value, DayFormat, CultureInfo.InvariantCulture) : DateOnly.MinValue;

    /// <summary>The last 14 stay, and the first one of every month. The counts go with their dump.</summary>
    public static void DeleteOld(string folder)
    {
        var days = new DirectoryInfo(folder).EnumerateFiles().Select(f => (File: f, Match: DailyFile().Match(f.Name))).Where(f => f.Match.Success)
            .Select(f => (f.File, Day: f.Match.Groups[1].Value)).OrderByDescending(f => f.Day, StringComparer.Ordinal).ToList();
        var monthly = days.GroupBy(f => f.Day[..7]).Select(g => g.Min(f => f.Day)).ToHashSet();
        foreach (var (file, day) in days.Skip(Kept))
            if (!monthly.Contains(day))
            {
                file.Delete();
                File.Delete(CountsOf(file.FullName));
            }
    }

    [GeneratedRegex(@"^ge_deals-([0-9]{4}-[0-9]{2}-[0-9]{2})\.dump$")]
    private static partial Regex DailyFile();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex ScratchName();
}
