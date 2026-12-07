using System.Text.RegularExpressions;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>New, opened, used or a copy: one rule for all shops (docs/PLAN_MARKET.md, section 3.3). Every doubt means NotSaid, which is compared with nothing.</summary>
public static partial class ShopConditions
{
    private static readonly string[] Names = ["condition", "pa_condition", "მდგომარეობა", "pa_mdgomareoba", "состояние"];

    /// <param name="categories">All that the shop names.</param>
    /// <param name="said">A label beside the thing.</param>
    /// <param name="code">At ee.ge it ends with "-RMA".</param>
    /// <param name="shop">What is true when nothing beside the thing says it.</param>
    public static ShopCondition Of(
        IReadOnlyDictionary<string, string> attributes, string title, string? categories, string? said, string? code, ShopRowCondition? shop, ShopRowCopy? copy)
    {
        said ??= attributes.Where(a => Names.Contains(a.Key.Trim().ToLowerInvariant())).Select(a => a.Value).FirstOrDefault();
        var quality = copy?.Attribute is { } name ? attributes.FirstOrDefault(a => a.Key.Trim() == name).Value : null;
        bool Has(Regex words) => words.IsMatch(title) || (said is not null && words.IsMatch(said)) || (categories?.Split(", ").Any(c => words.IsMatch(c) && !NewWord().IsMatch(c)) ?? false);

        if ((copy?.ReplicaIsDesign != true && Has(Copies())) || (copy?.Attribute is not null && quality is not null && quality.Trim() != copy.Original)
            || (copy?.Words ?? []).Any(w => title.Contains(w, StringComparison.OrdinalIgnoreCase) || categories?.Contains(w, StringComparison.OrdinalIgnoreCase) == true
                || attributes.Values.Any(v => v.Contains(w, StringComparison.OrdinalIgnoreCase))))
            return ShopCondition.Copy;
        if (shop is ShopRowCondition.Ad or ShopRowCondition.Auction)
            return shop == ShopRowCondition.Ad ? ShopCondition.Ad : ShopCondition.Auction;
        if (Has(Used()) || IsWorn(title))
            return ShopCondition.Used;
        if (Has(Opened()) || (code is not null && Returned().IsMatch(code)) || (Tray().IsMatch(title) && Processor().IsMatch(title)) || OutletLabel().IsMatch(said ?? "") || OutletLabel().IsMatch(title) && title.Contains('('))
            return ShopCondition.Opened;
        if (copy?.Attribute is not null && quality is null)
            return ShopCondition.NotSaid;
        if (said is not null)
            return OnlyNew().IsMatch(said) ? ShopCondition.New : ShopCondition.NotSaid;
        return shop switch
        {
            null or ShopRowCondition.New => ShopCondition.New,
            ShopRowCondition.Opened => ShopCondition.Opened,
            ShopRowCondition.Used => ShopCondition.Used,
            _ => ShopCondition.NotSaid,
        };
    }

    private const string Begin = @"(?<![\p{L}\p{N}])(?:", End = @")(?![\p{L}\p{N}])";

    /// <summary>"Battery:92% Cycle:339": a phone that was charged before (docs/PLAN_0.10.md, section 5.1). "Cycle: 0" says nothing.</summary>
    private static bool IsWorn(string title) => BatteryShare().IsMatch(title) && Cycles().Match(title) is { Success: true } cycles && cycles.Groups[1].Value.Trim('0').Length > 0;

    [GeneratedRegex(Begin + "battery" + End + @"\s*:?\s*\d{1,3}\s*%", RegexOptions.IgnoreCase)]
    private static partial Regex BatteryShare();

    [GeneratedRegex(Begin + "cycles?" + End + @"\s*:?\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Cycles();

    /// <summary>"Copy" only in brackets: copy paper is none.</summary>
    [GeneratedRegex(Begin + "replicas?|რეპლიკა|რეპლიკები|реплика|реплики" + End + @"|\(\s*copy\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex Copies();

    [GeneratedRegex(Begin + @"used|like new|ახალივით|მეორადი|მეორადები|ნახმარი|б\s?/\s?у|бу" + End, RegexOptions.IgnoreCase)]
    private static partial Regex Used();

    [GeneratedRegex(Begin + @"open[ -]box|აუთლეტი|refurbished" + End, RegexOptions.IgnoreCase)]
    private static partial Regex Opened();

    /// <summary>Alone it can be a wall outlet.</summary>
    [GeneratedRegex(@"^\s*outlet\s*$|\(\s*outlet\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex OutletLabel();

    /// <summary>A processor without its box. Any other tray is one.</summary>
    [GeneratedRegex(Begin + "tray" + End, RegexOptions.IgnoreCase)]
    private static partial Regex Tray();

    [GeneratedRegex(Begin + @"intel|amd|ryzen|xeon|celeron|pentium|cpu|პროცესორი|процессор" + End, RegexOptions.IgnoreCase)]
    private static partial Regex Processor();

    [GeneratedRegex(@"-RMA\d*$", RegexOptions.IgnoreCase)]
    private static partial Regex Returned();

    [GeneratedRegex(Begin + "new|ახალი|новый|новые" + End, RegexOptions.IgnoreCase)]
    private static partial Regex NewWord();

    [GeneratedRegex(@"^\s*(?:brand new|new|ახალი|новый)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyNew();
}
