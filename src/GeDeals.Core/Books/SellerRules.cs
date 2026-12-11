using System.Text.Json;
using GeDeals.Core.Config;

namespace GeDeals.Core.Books;

/// <summary>One rule of seller-rules.json: an official rule with the place and the day it was read.</summary>
public sealed record SellerRule(string Id, string Topic, string Rule, string Articles, string Link, string ReadIn, DateOnly Checked);

/// <summary>The rules of docs/research/georgia-seller-rules.md, section 2. Never typed into code: the limits note reads them from here.</summary>
public static class SellerRules
{
    private sealed record File(IReadOnlyList<SellerRule> Rules);

    public static IReadOnlyList<SellerRule> All { get; } = Read();

    public static SellerRule Get(string id) => All.FirstOrDefault(r => r.Id == id) ?? throw new KeyNotFoundException($"No rule {id} in seller-rules.json.");

    private static IReadOnlyList<SellerRule> Read()
    {
        using var stream = typeof(SellerRules).Assembly.GetManifestResourceStream("GeDeals.Core.Books.seller-rules.json")
            ?? throw new InvalidOperationException("seller-rules.json is not in the assembly.");
        return (JsonSerializer.Deserialize<File>(stream, JsonDefaults.Storage) ?? throw new InvalidOperationException("seller-rules.json is empty.")).Rules;
    }
}
