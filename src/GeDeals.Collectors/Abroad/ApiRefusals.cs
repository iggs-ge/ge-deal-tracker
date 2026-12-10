using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Collectors.Http;
using GeDeals.Core.Abroad;
using GeDeals.Core.Model;

namespace GeDeals.Collectors.Abroad;

/// <param name="KeyError">The API refused the owner's key, in its own word ("invalid_client", "HTTP 403"). Never the key.</param>
internal sealed record ApiRefusal(StopKind Kind, string Reason, string? KeyError = null);

/// <summary>Which answer of an API abroad stops its source, and which says that the key is wrong (docs/PLAN_0.11.md, section 6.4).</summary>
internal static partial class ApiRefusals
{
    public const string Ebay = "ebay-us", BestBuy = "bestbuy";

    /// <param name="keyTest">The one call that tries a key that was just saved.</param>
    /// <param name="firstOfDay">No call of this API was counted today before this one.</param>
    public static ApiRefusal? Of(AbroadSourceInfo source, RunKind kind, HttpResponseMessage response, string body, bool keyTest, bool firstOfDay)
    {
        var status = response.StatusCode;
        // Its robots.txt is closed to programs without a key: a question for the owner, no refusal.
        if (kind == RunKind.Robots && status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return null;
        if (kind == RunKind.ApiToken && status is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest && ErrorOf(body) is "invalid_client" or "unauthorized_client")
            return KeyRefused(source, ErrorOf(body)!);
        if (kind is RunKind.Api or RunKind.ApiToken && status == HttpStatusCode.Unauthorized)
            return KeyRefused(source, "HTTP 401");
        // Best Buy says 403 both for a key that is not valid and for a day whose calls are used.
        if (source.Code == BestBuy && kind == RunKind.Api && status == HttpStatusCode.Forbidden)
            return keyTest || firstOfDay ? KeyRefused(source, "HTTP 403")
                : new(StopKind.Refused, "Best Buy answered 403: the key is not valid or today's calls are used (Best Buy gives one answer for both).");
        return SiteClient.RefusalReason(response, body) switch
        {
            null => null,
            // Too many calls, and no challenge: it asks us to slow down; no word about the key (section 6.4: "429 → RateLimited").
            "HTTP 429." => new(StopKind.RateLimited, $"{source.Name} answered HTTP 429: too many calls."),
            var reason => new(StopKind.Refused, reason),
        };
    }

    private static ApiRefusal KeyRefused(AbroadSourceInfo source, string error) =>
        new(StopKind.Refused, error.StartsWith("HTTP", StringComparison.Ordinal) ? $"{source.Name} refused your key ({error})." : $"{source.Name} refused your key: {error}.", error);

    /// <summary>The "error" of an OAuth answer, when it is a plain word. Nothing else of the answer is kept.</summary>
    private static string? ErrorOf(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String && Word().IsMatch(error.GetString()!) ? error.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("^[a-z_]{1,40}$")]
    private static partial Regex Word();
}
