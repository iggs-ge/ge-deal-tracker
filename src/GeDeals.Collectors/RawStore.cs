using System.Globalization;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;

namespace GeDeals.Collectors;

/// <summary>Keeps scrubbed responses, so they can be normalized again later: {source}/{day}/{time}-{run}-{part}.json.gz.</summary>
internal sealed partial class RawStore(string folder, string? failedFolder = null)
{
    /// <summary>Answers that failed can be kept apart, outside the folders that OneDrive copies to the cloud.</summary>
    private readonly string _failed = failedFolder ?? folder;

    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public async Task SaveAsync(string sourceCode, int runId, string part, DateTimeOffset fetchedAt, SitePage page, CancellationToken ct)
    {
        var local = fetchedAt.ToOffset(TbilisiTime.Offset);
        var directory = Directory.CreateDirectory(Path.Combine(folder, sourceCode, $"{local:yyyy-MM-dd}"));
        await using var file = File.Create(Path.Combine(directory.FullName, $"{local:HHmmss}-{runId}-{part}.json.gz"));
        await using var zip = new GZipStream(file, CompressionLevel.Optimal);
        var content = new JsonObject
        {
            ["fetchedAt"] = fetchedAt.ToString("O"),
            ["part"] = part,
            ["totalPages"] = page.TotalPages,
            ["totalCount"] = page.TotalCount,
            ["items"] = new JsonArray(page.Items.Select(i => (JsonNode)i.DeepClone()).ToArray()),
        };
        await JsonSerializer.SerializeAsync(zip, content, Options, ct);
    }

    /// <summary>So many answers that failed are kept of a site, so long.</summary>
    public const int MostFailed = 3, FailedDays = 7;

    /// <summary>
    /// The answer of a shop page that could not be read, so that its reader can be fixed without asking the site again: {source}/failed/{day}-{time}.html.gz.
    /// Phone numbers and e-mail addresses are taken out first. Only for shops, which are businesses; never for boards of private sellers (docs/PLAN_0.10.md, section 4.3).
    /// </summary>
    public async Task SaveFailedAsync(string sourceCode, string body, DateTimeOffset at, CancellationToken ct)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_failed, sourceCode, "failed"));
        var local = at.ToOffset(TbilisiTime.Offset);
        await using (var file = File.Create(Path.Combine(directory.FullName, $"{local:yyyy-MM-dd}-{local:HHmmss}.html.gz")))
        await using (var zip = new GZipStream(file, CompressionLevel.Optimal))
        await using (var writer = new StreamWriter(zip))
            await writer.WriteAsync(Scrubbed(body).AsMemory(), ct);
        var files = directory.GetFiles("*.html.gz").OrderByDescending(f => f.Name, StringComparer.Ordinal).ToList();
        var oldest = Oldest(at);
        foreach (var old in files.Skip(MostFailed).Concat(files.Take(MostFailed).Where(f => string.CompareOrdinal(f.Name, oldest) < 0)))
            old.Delete();
    }

    /// <summary>Kept answers older than <see cref="FailedDays"/> go, also those of a site that does not fail again.</summary>
    public void SweepFailed(DateTimeOffset now)
    {
        if (!Directory.Exists(_failed))
            return;
        var oldest = Oldest(now);
        foreach (var site in Directory.EnumerateDirectories(_failed))
            if (new DirectoryInfo(Path.Combine(site, "failed")) is { Exists: true } failed)
                foreach (var old in failed.GetFiles("*.html.gz").Where(f => string.CompareOrdinal(f.Name, oldest) < 0))
                    old.Delete();
    }

    private static string Oldest(DateTimeOffset now) => now.ToOffset(TbilisiTime.Offset).AddDays(-FailedDays).ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>What a person could be found by: phone numbers and e-mail addresses, also as a link.</summary>
    public static string Scrubbed(string body) => Scrubber.RedactPhones(Email().Replace(body, "[...]"));

    [GeneratedRegex(@"[\w.%+-]+(?:@|%40|&#64;|&#x40;)[\w-]+(?:\.[\w-]+)+", RegexOptions.IgnoreCase)]
    private static partial Regex Email();
}
