using System.Text.Json;

namespace GeDeals.Core.Shops;

public enum ShopRule { None, Forbidden, Refused, PrivateUse, SecondHand }

/// <summary>Sites whose pages are not saved, or only for the customer. The extension has the same file, extension/shop-rules.json.</summary>
public static class ShopRules
{
    private static readonly (string Host, ShopRule Rule)[] All = Load();

    /// <summary>Also for a host below one of the names.</summary>
    public static ShopRule Of(Uri page) =>
        All.FirstOrDefault(r => page.IdnHost.Equals(r.Host, StringComparison.OrdinalIgnoreCase) || page.IdnHost.EndsWith("." + r.Host, StringComparison.OrdinalIgnoreCase)).Rule;

    private static (string, ShopRule)[] Load()
    {
        using var file = typeof(ShopRules).Assembly.GetManifestResourceStream("GeDeals.Core.Shops.shop-rules.json")!;
        return [.. JsonSerializer.Deserialize<Dictionary<string, string[]>>(file)!.SelectMany(r => r.Value.Select(host => (host, Enum.Parse<ShopRule>(r.Key, ignoreCase: true))))];
    }
}
