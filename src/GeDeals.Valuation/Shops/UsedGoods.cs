using System.Text.RegularExpressions;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>A used phone, tablet or watch: a shop's used one with a warranty (Used) or a private ad (Ad).</summary>
/// <param name="ItemId">Each ad is its own asking price.</param>
internal sealed record UsedOffer(string Kind, string Title, string? Brand, ShopCondition Condition, long ItemId, ShopUsedDto Used);

/// <summary>
/// Used phones, tablets and watches (docs/PLAN_0.8.md, section 8; docs/PLAN_0.9.md, section 5.1). They stand next to a new one of the same model,
/// and are never compared with it: no verdict, no reference of an idea. Shop-used ones and private ads are two price levels and never pooled.
/// </summary>
internal sealed partial class UsedGoods
{
    public static readonly string[] Kinds = ["phones", "tablets", "smart-watches"];

    /// <summary>With one of these more or less it is another model. Stainless (inox) watches are a dearer tier than aluminium ones.</summary>
    private static readonly HashSet<string> Models = ["pro", "max", "plus", "ultra", "mini", "air", "fe", "lite", "fold", "flip", "se", "xl", "edge", "stainless", "inox"];

    /// <summary>The values of the fact colour and the maker's colour names of used titles, without the material words of Models. They say nothing about the model.</summary>
    private static readonly HashSet<string> Colours =
        [.. (ShopFacts.All["colour"].Values ?? []).SelectMany(v => v.Value.Append(v.Key)).SelectMany(ShopText.Words).Except(Models), "alpine", "sierra", "titanium", "natural"];

    /// <summary>By kind and condition once, so that each new one looks only at its own kind of shop-used ones or ads.</summary>
    private readonly ILookup<(string Kind, ShopCondition Condition), (HashSet<string> Words, ShopUsedDto Used)> known;

    public UsedGoods(IEnumerable<UsedOffer> offers) =>
        known = offers.OrderBy(o => o.Used.Price).ThenBy(o => o.ItemId).ToLookup(o => (o.Kind, o.Condition), o => (Words(o.Title, o.Brand), o.Used));

    /// <summary>Current ones at shops whose prices count (evidence, no private use), not sold out, nothing typed or saved.</summary>
    public static async Task<UsedGoods> LoadAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var rows = await ShopRow.LoadAsync(db, p => Kinds.Contains(p.KindCode) && (p.Condition == ShopCondition.Used || p.Condition == ShopCondition.Ad), today, ct);
        return new(rows.SelectMany(r => (r.Product.Condition == ShopCondition.Ad ? r.Items.Where(i => i.StateOf(today) == ShopState.Current) : r.Main)
                .Where(i => i.Stock != ShopStock.SoldOut && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved && i.Shop is { Evidence: true, PrivateUse: false })
                .Select(i => new UsedOffer(r.Product.KindCode, i.Title.Split(", used")[0], r.Product.Brand, r.Product.Condition, i.Id,
                    new ShopUsedDto(r.Product.Id, i.Title, i.Price, i.Shop!.Name, i.SeenOn)))));
    }

    /// <summary>Shop-used ones of the same model, the cheapest first.</summary>
    public IReadOnlyList<ShopUsedDto> Of(ShopProduct product, string title) => Same(product, title, ShopCondition.Used);

    /// <summary>Private ads of the same model, the cheapest first.</summary>
    public IReadOnlyList<ShopUsedDto> Ads(ShopProduct product, string title) => Same(product, title, ShopCondition.Ad);

    public static bool Comparable(ShopProduct product) => product.Condition == ShopCondition.New && Kinds.Contains(product.KindCode);

    /// <summary>
    /// Every word of the used title is in the new one, no model word more, and the memory is written when the new one names it. Colour words and the
    /// brands of both are left out.
    /// </summary>
    private List<ShopUsedDto> Same(ShopProduct product, string title, ShopCondition condition)
    {
        if (!Comparable(product))
            return [];
        var words = Words(title, product.Brand);
        var brand = ShopText.Words(product.Brand);
        var memory = words.Any(IsMemory);
        bool Fits(HashSet<string> used) => used.IsSubsetOf(words) && !words.Except(used).Any(Models.Contains) && (!memory || used.Any(IsMemory));
        // A new set only when the words of the used one hold a word of the brand.
        return [.. known[(product.KindCode, condition)].Where(k => Fits(k.Words.Overlaps(brand) ? [.. k.Words.Except(brand)] : k.Words)).Select(k => k.Used)];
    }

    private static HashSet<string> Words(string title, string? brand) =>
        [.. ShopText.Words(Memory().Replace(Plus().Replace(title, " plus "), m => m.Groups[1].Value + (m.Groups[2].Value[0] is 'G' or 'g' or 'Г' or 'г' ? "gb" : "tb")))
            .Except(ShopText.Words(brand)).Except(Colours)];

    private static bool IsMemory(string word) => MemoryWord().IsMatch(word);

    /// <summary>"256 GB", "256GB", "256 ГБ", "128гб", "1 ТБ".</summary>
    [GeneratedRegex(@"(\d+)\s*(GB|TB|ГБ|ТБ)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Memory();

    [GeneratedRegex(@"^\d+(gb|tb)$")]
    private static partial Regex MemoryWord();

    /// <summary>"Galaxy S24+", and not "12+256GB".</summary>
    [GeneratedRegex(@"(?<=\w)\+(?!\w)")]
    private static partial Regex Plus();
}
