using System.Text.RegularExpressions;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Abroad;

/// <summary>A Georgian product as the pairs with US offers see it.</summary>
/// <param name="Titles">Each shop's own title of its current prices.</param>
/// <param name="Price">Its cheapest current new price. Null: none.</param>
public sealed record PairSide(
    long Id, string KindCode, string? Brand, ShopCondition Condition, string? ModelKey, string? DeviceKey, IReadOnlySet<string> Barcodes, IReadOnlyList<string> Titles, decimal? Price);

/// <summary>A US offer as the pairs see it.</summary>
/// <param name="ByCodes">The source is paired only by the codes that a shop prints and never proposed: Best Buy, whose copy is for display only (section 6.3).</param>
/// <param name="Brand">The brand that its title names for its kind (<see cref="ShopBrands.Of"/>), worked out once: it is slow.</param>
/// <param name="OwnKey">The offer itself, not its barcode or model: <see cref="AbroadMatch.OwnKeyOf"/>.</param>
/// <param name="LandedGel">To resell in Tbilisi. Null: no rate or no weight.</param>
/// <param name="LegoSet">A US shop item: the LEGO set number of its title or sku (<c>us_items.lego_set</c>).</param>
/// <param name="FromShop">
/// A US shop item (docs/PLAN_0.14.md, section 7.1): no barcode, so only proposals by a LEGO set number, a maker code or a model; never by words, and never
/// a thing for a set (a light kit, a display case).
/// </param>
public sealed record PairOffer(
    string SourceName, bool ByCodes, string Title, AbroadCondition Condition, string? KindCode, string? Brand, string? DeviceKey, string? Gtin13, string? MakerKey, string UsKey, string OwnKey,
    decimal? LandedGel, string? LegoSet = null, bool FromShop = false);

/// <param name="AnswerKey">What the owner's answer is kept for: the barcode, the whole model, else the offer's own US identity.</param>
/// <param name="Model">With <see cref="PairReason.Model"/>: "Apple iPhone 15, 128 GB".</param>
public sealed record PairProposal(PairReason Reason, string AnswerKey, string Why, string? Model);

/// <summary>
/// Which US offer belongs to which Georgian product (docs/PLAN_0.11.md, section 7.1). Nothing joins a US offer into a Georgian product: an offer only points
/// to one. By codes that a shop prints it points by itself; everything else is proposed, and only the owner's "Same" pairs it. US versions differ under the
/// same name (eSIM-only phones, 110 V appliances, US keyboards), so the rules are strict.
/// </summary>
public static partial class AbroadMatch
{
    public const string GtinKey = "gtin:", DeviceKeyPrefix = "device:", EpidKey = "ebay-epid:";

    /// <summary>
    /// The offer itself (docs/PLAN_0.11.md, section 19): its eBay product when that is its US identity, else "&lt;source&gt;:&lt;id&gt;". An answer on a LEGO set
    /// number or on words is kept for it, never for a barcode or a whole model that the offer also has.
    /// </summary>
    public static string OwnKeyOf(string usKey, string sourceCode, string externalId) =>
        usKey.StartsWith(EpidKey, StringComparison.Ordinal) ? usKey : $"{sourceCode}:{externalId}";

    /// <summary>
    /// A US title with one of these is no plain copy of the product: a part of it, something for it, or not new. Only when the Georgian titles do not have
    /// it too: a case found by its barcode is a case.
    /// </summary>
    public static readonly string[] NeverWords =
    [
        "refurbished", "renewed", "reconditioned", "bundle", "case", "cover", "compatible", "custom", "minifigure", "minifigures", "minifig", "minifigs",
        "instructions only", "manual only", "box only", "empty box", "no box", "for parts", "parts only", "replica", "copy", "damaged", "broken", "moc",
    ];

    /// <summary>
    /// Of US shop titles only (docs/PLAN_0.14.md, section 7.1): a thing for a set or for a device, not the thing itself. Only when the Georgian titles do not
    /// have it too. eBay is not changed.
    /// </summary>
    public static readonly string[] ShopNeverWords =
        ["light kit", "lighting kit", "led", "lights", "display", "display case", "stand", "acrylic", "frame", "sticker", "decal", "for lego"];

    /// <summary>Words that say what the item is, not its state: a barcode or maker code of the product says that better.</summary>
    private static readonly string[] WhatItIs = ["bundle", "case", "cover", "compatible", "custom", "minifigure", "minifigures", "minifig", "minifigs", "moc"];

    /// <summary>
    /// Of a kind with a device price, the offer's kind was judged at its price (<see cref="ShopKinds.Judge"/>): "Aluminum Case with Sport Band" and "with
    /// Charging Case" are the watch and the earbuds, a case at 9 $ is no device.
    /// </summary>
    private static readonly string[] JudgedAtPrice = ["case", "cover"];

    /// <summary>Why this offer is never the product, or null.</summary>
    public static string? Never(PairOffer offer, PairSide product)
    {
        if (product.Condition != ShopCondition.New || offer.Condition != AbroadCondition.New)
            return "Only new US offers are paired, and only with new products.";
        var georgian = $" {string.Join(" | ", product.Titles.Select(t => string.Join(' ', Words(t))))} ";
        var us = $" {string.Join(' ', Words(offer.Title))} ";
        var sameCode = (offer.Gtin13 is { } gtin && product.Barcodes.Contains(gtin)) || (offer.ByCodes && offer.MakerKey is { } maker && maker == product.ModelKey);
        var judged = offer.KindCode is { } kind && kind == product.KindCode && ShopKinds.Find(kind)?.DeviceFrom is not null;
        if (Array.Find(NeverWords, w => us.Contains($" {w} ", StringComparison.Ordinal) && !georgian.Contains($" {w} ", StringComparison.Ordinal)
                && !(sameCode && WhatItIs.Contains(w)) && !(judged && JudgedAtPrice.Contains(w))) is { } word)
            return $"Its title says \"{word}\".";
        if (offer.FromShop && Array.Find(ShopNeverWords, w => us.Contains($" {w} ", StringComparison.Ordinal) && !georgian.Contains($" {w} ", StringComparison.Ordinal)) is { } shopWord)
            return $"Its title says \"{shopWord}\".";
        if (offer.DeviceKey is not null && product.DeviceKey is not null && !ShopSame.SameModel(offer.DeviceKey, product.DeviceKey))
            return "Another model.";
        return null;
    }

    /// <summary>Paired by codes that a shop prints (Careful): Best Buy's UPC with a 0 in front is the Georgian barcode, or its maker and model number the Georgian maker code.</summary>
    public static PairWay? ByCode(PairOffer offer, PairSide product) =>
        !offer.ByCodes ? null
        : offer.Gtin13 is { } gtin && product.Barcodes.Contains(gtin) ? PairWay.Barcode
        : offer.MakerKey is { } maker && maker == product.ModelKey ? PairWay.MakerCode
        : null;

    /// <summary>A pair for the owner to answer, or null. Never of a source that pairs only by codes, and never when <see cref="Never"/> says why not.</summary>
    public static PairProposal? Propose(PairOffer offer, PairSide product)
    {
        if (offer.ByCodes || Never(offer, product) is not null)
            return null;
        if (offer.Gtin13 is { } gtin && product.Barcodes.Contains(gtin))
            return new(PairReason.Gtin, GtinKey + gtin, $"{offer.SourceName} says this barcode: {gtin}", null);
        if (product.ModelKey is { } key && key.StartsWith(Lego, StringComparison.Ordinal)
            && (offer.LegoSet == key[Lego.Length..] || LegoNumbers(offer.Title).Contains(key[Lego.Length..])))
            return new(PairReason.LegoSet, offer.OwnKey, $"Same LEGO set number {key[Lego.Length..]}", null);
        // A US shop whose vendor is the brand, with the brand's code in its sku or title: answered for the item itself, as a LEGO number.
        if (offer.FromShop && offer.MakerKey is { } maker && maker == product.ModelKey && !maker.StartsWith(Lego, StringComparison.Ordinal))
            return new(PairReason.MakerCode, offer.OwnKey, $"Same maker code {maker[(maker.IndexOf(':') + 1)..].ToUpperInvariant()}", null);
        if (offer.DeviceKey is { } device && product.DeviceKey is not null && offer.KindCode is { } kind)
        {
            var model = ShopModels.Of(kind, null, offer.Title)?.Shown ?? device;
            return new(PairReason.Model, DeviceKeyPrefix + device, $"Same model by the titles: {model}", model);
        }
        // Words of a US shop are for search only, never a pair (docs/PLAN_0.14.md, section 7.1).
        if (!offer.FromShop && offer.KindCode == product.KindCode && Near(offer.LandedGel, product.Price) && product.Brand is { } brand && offer.Brand is { } offerBrand
            && ShopIdentity.Plain(offerBrand) == ShopIdentity.Plain(brand) && product.Titles.Count > 0
            && ShopModels.IsPlain(product.KindCode, offer.Title) == ShopModels.IsPlain(product.KindCode, product.Titles[0])
            && (ShopSize.Parse(offer.Title) is not { } size || ShopSize.Parse(product.Titles[0]) is not { } other || size == other)
            && ShopSame.TitleScore(product.KindCode, brand, offer.Title, product.Titles[0]) is var score && score >= ShopSame.LeastScore)
            return new(PairReason.Words, offer.OwnKey, $"Nearly the same words ({score}%), the same brand and kind, prices at most {ShopSame.MostTimes} times apart after the landed cost", null);
        return null;
    }

    /// <summary>Of words, only prices at most <see cref="ShopSame.MostTimes"/> times apart after the landed cost. None without a landed price.</summary>
    public static bool Near(decimal? landed, decimal? price) =>
        landed is > 0 && price is > 0 && Math.Max(landed.Value, price.Value) <= ShopSame.MostTimes * Math.Min(landed.Value, price.Value);

    /// <summary>The brand that a US title names for its kind, for <see cref="PairOffer.Brand"/>.</summary>
    public static string? BrandOf(string title, string? kindCode) => kindCode is null ? null : ShopBrands.Of(null, title, ShopKinds.Get(kindCode));

    /// <summary>The owner's answer for this US identity holds for this offer: its own identity, its barcode, or its whole model when it is new.</summary>
    public static bool Applies(string key, PairOffer offer) =>
        key == offer.UsKey || key == offer.OwnKey
        || (offer.Gtin13 is { } gtin && key == GtinKey + gtin)
        || (offer.DeviceKey is { } device && offer.Condition == AbroadCondition.New && key == DeviceKeyPrefix + device);

    private const string Lego = "lego:";

    /// <summary>Numbers of 4 to 7 digits in a title that names LEGO: its set numbers, the same in every country.</summary>
    public static IReadOnlyList<string> LegoNumbers(string title) =>
        Words(title) is var words && words.Contains("lego") ? [.. words.Where(w => w.Length is >= 4 and <= 7 && w.All(char.IsAsciiDigit)).Distinct()] : [];

    /// <summary>Lower-case words of letters and digits: "WH-1000XM5" is "wh" and "1000xm5".</summary>
    private static string[] Words(string text) => NotWord().Split(text.ToLowerInvariant()).Where(w => w.Length > 0).ToArray();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NotWord();
}
