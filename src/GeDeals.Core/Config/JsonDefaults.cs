using System.Text.Json;
using System.Text.Json.Serialization;

namespace GeDeals.Core.Config;

public static class JsonDefaults
{
    /// <summary>HTTP API: camelCase names, enums as camelCase strings, nulls written.</summary>
    public static readonly JsonSerializerOptions Api = Create(JsonIgnoreCondition.Never);

    /// <summary>jsonb columns: the same, but nulls are left out.</summary>
    public static readonly JsonSerializerOptions Storage = Create(JsonIgnoreCondition.WhenWritingNull);

    /// <summary>Adds the enum format to web defaults (used for the ASP.NET Core options too).</summary>
    public static void Apply(JsonSerializerOptions options) =>
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));

    private static JsonSerializerOptions Create(JsonIgnoreCondition ignore)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = ignore };
        Apply(options);
        return options;
    }
}
