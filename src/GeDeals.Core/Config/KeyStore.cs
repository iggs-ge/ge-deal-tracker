using System.Text.Json;
using System.Text.Json.Nodes;

namespace GeDeals.Core.Config;

/// <summary>
/// The owner's API keys of sources abroad: only in the part "Keys" of the secrets file (docs/PLAN_0.11.md, section 4.3), never in the database, a log, an
/// answer of the API or a backup that the app makes. Every other part of the file stays as it is. A copy of the app on another port uses the same file, so on
/// a copy nothing is read or written here. Never log a value of it.
/// </summary>
/// <param name="path">The secrets file. Tests give a file of their own.</param>
public sealed class KeyStore(string path, bool isCopy)
{
    public const string Part = "Keys";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private readonly SemaphoreSlim _writing = new(1);

    public string Path => path;

    public bool IsCopy => isCopy;

    /// <summary>The fields of the key of this source. Null: none, or a copy.</summary>
    public IReadOnlyDictionary<string, string>? Get(string source)
    {
        if (isCopy || !File.Exists(path))
            return null;
        var fields = (Read()[Part] as JsonObject)?[source] as JsonObject;
        var result = fields?.Where(f => f.Value is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.GetValue<string>().Length > 0)
            .ToDictionary(f => f.Key, f => f.Value!.GetValue<string>());
        return result is { Count: > 0 } ? result : null;
    }

    public bool IsSet(string source) => Get(source) is not null;

    /// <summary>Writes the whole file again, atomically: a file beside it, then a replace without a backup file.</summary>
    public async Task SetAsync(string source, IReadOnlyDictionary<string, string> fields, CancellationToken ct)
    {
        await ChangeAsync(keys => keys[source] = new JsonObject(fields.Select(f => KeyValuePair.Create(f.Key, (JsonNode?)JsonValue.Create(f.Value)))), ct);
    }

    public Task RemoveAsync(string source, CancellationToken ct) => ChangeAsync(keys => keys.Remove(source), ct);

    private async Task ChangeAsync(Action<JsonObject> change, CancellationToken ct)
    {
        if (isCopy)
            throw new InvalidOperationException("This is a copy: keys are set only in the real app.");
        await _writing.WaitAsync(ct);
        try
        {
            var file = File.Exists(path) ? Read() : new JsonObject();
            if (file[Part] is not JsonObject keys)
                file[Part] = keys = new JsonObject();
            change(keys);
            var temporary = path + ".tmp";
            await File.WriteAllTextAsync(temporary, file.ToJsonString(Indented), ct);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            _writing.Release();
        }
    }

    private JsonObject Read() => JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
        ?? throw new InvalidOperationException("The secrets file is no JSON object.");
}
