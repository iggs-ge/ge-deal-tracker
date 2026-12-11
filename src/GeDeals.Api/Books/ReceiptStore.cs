using System.Security.Cryptography;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using Npgsql;

namespace GeDeals.Api.Books;

/// <summary>
/// Receipts as files (docs/PLAN_0.13.md, section 8.2): the owner's own papers, kept on this PC outside OneDrive under a new name, and copied into the backups
/// by their SHA-256, because pg_dump holds the rows and not the files. The app never reads inside a file: it only looks at the first bytes to know its type.
/// </summary>
/// <param name="folder">Where the files are: %USERPROFILE%\ge-deal-tools\receipts (a folder of its own for a copy of the app, and for each test).</param>
/// <param name="mirror">The copies of the backups, named by SHA-256. Nothing is ever deleted there.</param>
internal sealed class ReceiptStore(string folder, string mirror)
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public const long MaxTotalBytes = 2L * 1024 * 1024 * 1024;
    private const int MaxName = 100;

    /// <summary>Each type with its endings and its first bytes.</summary>
    private static readonly (string Type, string Ending, string[] Endings, byte[] Head)[] Types =
    [
        ("application/pdf", ".pdf", [".pdf"], "%PDF"u8.ToArray()),
        ("image/jpeg", ".jpg", [".jpg", ".jpeg"], [0xFF, 0xD8, 0xFF]),
        ("image/png", ".png", [".png"], [0x89, 0x50, 0x4E, 0x47]),
    ];

    public string Folder => folder;
    public string Mirror => mirror;

    /// <summary>The folders of the real app, or of a copy of it with another database (as <see cref="Worker.Backup.FolderOf"/>).</summary>
    /// <param name="tools">%USERPROFILE%ge-deal-tools on this PC, Paths:Data on a server (<see cref="AppPaths.Tools"/>).</param>
    public static ReceiptStore For(string connectionString, string tools)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database;
        var (files, copies) = (Path.Combine(tools, "receipts"), Path.Combine(tools, "backups", "receipts"));
        return database is { } name and not AppHost.RealDatabase ? new(Path.Combine(files, name), Path.Combine(copies, name)) : new(files, copies);
    }

    /// <summary>The type of a file from its name and its first bytes; null when the two do not say the same.</summary>
    public static (string ContentType, string Ending)? TypeOf(string fileName, ReadOnlySpan<byte> head)
    {
        var ending = Path.GetExtension(fileName).ToLowerInvariant();
        foreach (var (type, stored, endings, bytes) in Types)
            if (endings.Contains(ending) && head.StartsWith(bytes))
                return (type, stored);
        return null;
    }

    /// <summary>Only the last part of the name, without control characters, at most 100 characters: a label, never a path.</summary>
    public static string CleanName(string fileName)
    {
        var name = fileName.Replace('\\', '/');
        name = new string([.. name[(name.LastIndexOf('/') + 1)..].Where(c => !char.IsControl(c))]).Trim();
        if (name.Length > MaxName)
        {
            var ending = Path.GetExtension(name);
            name = name[..(MaxName - ending.Length)] + ending;
        }
        return name.Length == 0 ? "receipt" : name;
    }

    /// <summary>Writes the file under a new name in the folder of its year. The caller has checked its type and size.</summary>
    /// <returns>The name under the folder and the SHA-256 of the content.</returns>
    public async Task<(string StoredName, string Sha256)> SaveAsync(byte[] content, string ending, int year, CancellationToken ct)
    {
        var stored = $"{year}/{Guid.NewGuid():N}{ending}";
        var path = PathOf(stored);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path + ".tmp", content, ct);
        File.Move(path + ".tmp", path);
        return (stored, Convert.ToHexStringLower(SHA256.HashData(content)));
    }

    /// <summary>The path of a stored name, which never leaves the folder.</summary>
    public string PathOf(string storedName)
    {
        var root = Path.GetFullPath(folder);
        var path = Path.GetFullPath(Path.Combine(root, storedName));
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? path : throw new InvalidOperationException("A stored name leaves the folder of receipts.");
    }

    public void Delete(Receipt receipt) => File.Delete(PathOf(receipt.StoredName));

    private string MirrorOf(Receipt receipt) => Path.Combine(mirror, receipt.Sha256 + Path.GetExtension(receipt.StoredName));

    /// <summary>Copies each receipt that has no copy yet into the mirror, under its SHA-256. A file whose content changed on disk is not copied.</summary>
    /// <returns>How many were copied.</returns>
    public async Task<int> MirrorAsync(IEnumerable<Receipt> receipts, CancellationToken ct)
    {
        var copied = 0;
        foreach (var receipt in receipts)
        {
            var (from, to) = (PathOf(receipt.StoredName), MirrorOf(receipt));
            if (File.Exists(to) || !File.Exists(from))
                continue;
            var content = await File.ReadAllBytesAsync(from, ct);
            if (Convert.ToHexStringLower(SHA256.HashData(content)) != receipt.Sha256)
                continue;
            Directory.CreateDirectory(mirror);
            await File.WriteAllBytesAsync(to + ".tmp", content, ct);
            File.Move(to + ".tmp", to, overwrite: true);
            copied++;
        }
        return copied;
    }

    /// <summary>Receipts whose copy in the mirror is missing or has another SHA-256.</summary>
    public async Task<int> MissingInMirrorAsync(IEnumerable<Receipt> receipts, CancellationToken ct)
    {
        var missing = 0;
        foreach (var receipt in receipts)
        {
            var copy = MirrorOf(receipt);
            if (!File.Exists(copy) || Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(copy, ct))) != receipt.Sha256)
                missing++;
        }
        return missing;
    }

    /// <summary>The mirror into a folder on another drive, file by file; nothing there is deleted.</summary>
    public void CopyMirrorTo(string target)
    {
        if (!Directory.Exists(mirror))
            return;
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(mirror).Where(f => !f.EndsWith(".tmp", StringComparison.Ordinal)))
        {
            var to = Path.Combine(target, Path.GetFileName(file));
            if (File.Exists(to))
                continue;
            File.Copy(file, to + ".tmp", overwrite: true);
            File.Move(to + ".tmp", to);
        }
    }
}
