using GeDeals.Core.Catalog;
using GeDeals.Core.Data;

namespace GeDeals.Api;

/// <summary>Collects problems per field for a 400 answer.</summary>
internal sealed class Validation
{
    private const int MaxName = 200;
    private const decimal MaxAmount = 1_000_000_000;

    private readonly Dictionary<string, List<string>> _errors = [];

    public bool Failed => _errors.Count > 0;

    public IResult Problem() => Results.ValidationProblem(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

    /// <param name="code">The interface writes its own sentence for it.</param>
    public static IResult Refused(string code, string text, int status) =>
        Results.Problem(text, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult Conflict(string code, string text) => Refused(code, text, StatusCodes.Status409Conflict);

    public bool Check(bool ok, string field, string message)
    {
        if (ok)
            return true;
        if (!_errors.TryGetValue(field, out var messages))
            _errors[field] = messages = [];
        messages.Add(message);
        return false;
    }

    public void Name(string? text, string field) =>
        Check(!string.IsNullOrWhiteSpace(text) && text.Length <= MaxName && !text.Contains('\0'), field, $"Enter a text of up to {MaxName} characters.");

    public void OptionalText(string? text, string field, int max = MaxName) =>
        Check(text is null || (text.Length <= max && !text.Contains('\0')), field, $"Use up to {max} characters.");

    public void Range(decimal? value, decimal min, decimal max, string field) =>
        Check(value is null || (value >= min && value <= max), field, $"Enter a number from {min} to {max}.");

    public void Amount(decimal? value, string field) => Range(value, 0, MaxAmount, field);

    public void Category(string? code, string field = "category") =>
        Check(code is null || CategoryCatalog.Find(code) is not null, field, "This category does not exist.");

    /// <summary>15 minutes to a week.</summary>
    public void RefreshMinutes(int value) => Range(value, 15, 10_080, "refreshMinutes");

    /// <summary>A place in the common tree, also one with different kinds below it.</summary>
    /// <returns>The place and everything below it. Null: no place was given.</returns>
    public async Task<string[]?> NodeAsync(AppDbContext db, string? code, string field, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(code))
            return null;
        var tree = await CategoryTree.LoadAsync(db, ct);
        return Check(tree.Find(code) is not null, field, "This category does not exist.") ? tree.WithDescendants(code) : null;
    }

    /// <summary>Enum names in addresses are written like in JSON ("sale"). The built-in binding accepts only "Sale".</summary>
    public T? Choice<T>(string? text, string field) where T : struct, Enum
    {
        if (text is null)
            return null;
        foreach (var value in Enum.GetValues<T>())
            if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
                return value;
        Check(false, field, "This value does not exist.");
        return null;
    }

    public void Page(int page, int pageSize)
    {
        Range(page, 1, 1_000_000, "page");
        Range(pageSize, 1, 100, "pageSize");
    }
}
