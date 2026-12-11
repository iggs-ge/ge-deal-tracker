using System.Globalization;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>The drives of this PC. A test gives others.</summary>
internal interface IDisks
{
    /// <summary>Drives that can hold the second copy: ready, not on the network, and not the drive of <paramref name="backups"/>.</summary>
    IReadOnlyList<DriveDto> Drives(string backups);
    /// <summary>Free bytes on the drive of this folder.</summary>
    long FreeBytes(string folder);
    /// <summary>The drive is there, for example the USB stick is in.</summary>
    bool IsReady(string root);
}

internal sealed class Disks : IDisks
{
    public IReadOnlyList<DriveDto> Drives(string backups)
    {
        var own = Path.GetPathRoot(Path.GetFullPath(backups));
        return [.. DriveInfo.GetDrives()
            .Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady && !string.Equals(d.RootDirectory.FullName, own, StringComparison.OrdinalIgnoreCase))
            .Select(d => new DriveDto(d.RootDirectory.FullName, d.VolumeLabel, d.AvailableFreeSpace, d.DriveType == DriveType.Removable))];
    }

    public long FreeBytes(string folder) => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;

    public bool IsReady(string root) => Path.GetPathRoot(root) is { Length: > 0 } drive && new DriveInfo(drive).IsReady && Directory.Exists(root);
}

/// <summary>
/// Proves that the newest daily backup can be read back, and writes a second copy of each daily backup to another drive (docs/PLAN_0.10.md, section 8.3).
/// One check at a time, beside the other work: the reading goes on meanwhile.
/// </summary>
internal sealed class BackupChecker(Backup backup, IDisks disks, Books.ReceiptStore receipts, IServiceScopeFactory scopes, TimeProvider clock, ILogger<BackupChecker> logger)
{
    /// <summary>The restore worked but there was nothing to compare it with. Not a failure: the web shows it apart by its first words.</summary>
    public const string NotCompared = "Restored, but not compared: this backup has no counts. It was made before version 0.10, or the tables could not be counted then.";

    private int _running;

    public bool Running => Volatile.Read(ref _running) == 1;

    /// <summary>The restore needs room for a second database: twice the size of this one, to be safe.</summary>
    public static long Needed(long databaseBytes) => 2 * databaseBytes;

    /// <summary>Starts a check beside the other work. False when one runs already.</summary>
    public bool TryStart(CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            return false;
        _ = Task.Run(async () =>
        {
            try
            {
                await CheckAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "The check of the backup failed");
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }, CancellationToken.None);
        return true;
    }

    /// <summary>Restores the newest daily backup into a database of its own, counts the rows, drops it, and stores the result.</summary>
    public async Task<BackupCheck> CheckAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var check = new BackupCheck { Kind = BackupCheckKind.Restore, At = clock.GetUtcNow(), File = "" };
        if (backup.NewestDaily() is not { } dump)
            check.Problem = "There is no daily backup yet.";
        else
        {
            check.File = Path.GetFileName(dump);
            var size = await db.Database.SqlQueryRaw<long>("select pg_database_size(current_database()) as \"Value\"").SingleAsync(ct);
            if (disks.FreeBytes(backup.Folder) < Needed(size))
                check.Problem = $"Not checked: not enough free disk space (needs {Gigabytes(Needed(size))} GB).";
            else
                await RestoreAsync(dump, check, ct);
        }
        // The files of receipts are not in the dump: each must have its copy in the backups (docs/PLAN_0.13.md, section 8.2). The daily backup copies them
        // first thing in its day, so only receipts added before that day must be there yet.
        var added = await db.Receipts.AsNoTracking().ToListAsync(ct);
        var day = Backup.DayOfDaily(backup.NewestDaily());
        var missing = await receipts.MissingInMirrorAsync(added.Where(r => TbilisiTime.DayOf(r.AddedAt) < day), ct);
        if (missing > 0)
            check.Problem = (check.Problem is null ? "" : check.Problem + " ") + (missing == 1 ? "1 receipt file missing." : $"{missing} receipt files missing.");
        check.Ok = check.Problem is null;
        db.BackupChecks.Add(check);
        await db.SaveChangesAsync(CancellationToken.None);
        logger.LogInformation("Check of the backup {File}: {Result}", check.File, check.Problem ?? "all rows there");
        return check;
    }

    private async Task RestoreAsync(string dump, BackupCheck check, CancellationToken ct)
    {
        var name = backup.Database + "_restorecheck";
        try
        {
            await backup.CreateScratchAsync(name, ct);
            await backup.RestoreAsync(dump, name, ct);
            check.Counts = await backup.CountAsync(name, ct);
            check.Problem = await Backup.ReadCountsAsync(dump, ct) is { } saved
                ? Compare(saved, check.Counts)
                : NotCompared;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            check.Problem = "The backup could not be restored: " + e.Message;
        }
        finally
        {
            try
            {
                await backup.DropScratchAsync(name, CancellationToken.None);
            }
            catch (Exception e)
            {
                logger.LogError(e, "The database {Name} of the check could not be dropped", name);
            }
        }
    }

    /// <summary>Every count lies between the one before and the one after the dump. Null when all rows are there.</summary>
    public static string? Compare(BackupCounts saved, IReadOnlyDictionary<string, long> restored)
    {
        var wrong = Backup.CountedTables.Where(t => !saved.Before.ContainsKey(t) || !saved.After.ContainsKey(t) || !restored.ContainsKey(t)
                || restored[t] < Math.Min(saved.Before[t], saved.After[t]) || restored[t] > Math.Max(saved.Before[t], saved.After[t]))
            .Select(t => restored.TryGetValue(t, out var rows) && saved.Before.TryGetValue(t, out var before) && saved.After.TryGetValue(t, out var after)
                ? $"{t}: {rows:N0} rows in the copy, {(before == after ? $"{before:N0}" : $"{Math.Min(before, after):N0} to {Math.Max(before, after):N0}")} in the database"
                : $"{t}: not counted")
            .ToList();
        return wrong.Count == 0 ? null : "Rows are missing or too many. " + string.Join("; ", wrong) + ".";
    }

    /// <summary>After each daily backup: a copy on the drive that the owner chose. A drive that is not there is told, and tried at the next backup.</summary>
    public async Task CopyAsync(DateOnly day, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Settings.AsNoTracking().SingleAsync(ct)).Data.BackupCopyFolder is not { } root)
            return;
        var check = new BackupCheck { Kind = BackupCheckKind.Copy, At = clock.GetUtcNow(), File = Path.Combine(backup.CopyFolder(root), Path.GetFileName(backup.FileOf(day))) };
        if (!disks.IsReady(root))
            check.Problem = $"Drive {root.TrimEnd('\\', '/')} is not connected.";
        else
            try
            {
                backup.CopyTo(day, backup.CopyFolder(root));
                receipts.CopyMirrorTo(Path.Combine(backup.CopyFolder(root), "receipts"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                check.Problem = $"The copy could not be written to {root.TrimEnd('\\', '/')}: {e.Message}";
            }
        check.Ok = check.Problem is null;
        if (check.Problem is not null)
            logger.LogWarning("Second copy of the backup: {Problem}", check.Problem);
        db.BackupChecks.Add(check);
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// The state of the second copy on the drive chosen now, from its rows: a copy on a drive chosen before is not one on this drive. There is one row a day,
    /// so the paths are compared here, in any case as Windows does.
    /// </summary>
    public static async Task<SecondCopyDto> SecondCopyAsync(AppDbContext db, string? folder, CancellationToken ct)
    {
        if (folder is null)
            return new(null, null, null, null);
        var rows = (await db.BackupChecks.AsNoTracking().Where(c => c.Kind == BackupCheckKind.Copy).OrderBy(c => c.Id)
                .Select(c => new { c.Id, c.At, c.Ok, c.File, c.Problem }).ToListAsync(ct))
            .Where(c => c.File.StartsWith(folder, StringComparison.OrdinalIgnoreCase)).ToList();
        var lastOk = rows.LastOrDefault(c => c.Ok);
        var failed = rows.Where(c => !c.Ok && c.Id > (lastOk?.Id ?? 0)).ToList();
        return new(folder, lastOk?.At, failed.FirstOrDefault()?.At, failed.LastOrDefault()?.Problem);
    }

    private static string Gigabytes(long bytes) => (bytes / 1_073_741_824m).ToString("0.0", CultureInfo.InvariantCulture);
}
