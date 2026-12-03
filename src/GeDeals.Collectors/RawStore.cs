using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using GeDeals.Core.Config;

namespace GeDeals.Collectors;

/// <summary>Keeps scrubbed responses, so they can be normalized again later: {source}/{day}/{time}-{run}-{part}.json.gz.</summary>
internal sealed class RawStore(string folder)
{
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
}
