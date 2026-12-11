using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// "Help me sell" (docs/PLAN_0.13.md, section 9.2) without the database: the range between break-even and what others ask, the ad text from his choices and
/// fixed phrases, and the order of the sites. No invented factor, no outside service, no AI.
/// </summary>
public static partial class SellHelper
{
    /// <summary>A shop price older than this is shown with its age and used for nothing.</summary>
    public const int ShopDays = 7;
    public const int MostNote = 200;

    /// <summary>The choices of a first visit.</summary>
    public static readonly SellFactsDto Start = new(SellCondition.NewSealed, true, SellWarranty.None, null, [], SellCity.Tbilisi, true, false, null);

    /// <summary>Packed goods. Cars, car parts and real estate are not: no box, and only papers and other things are included.</summary>
    public static bool Boxed(string category) => category is not (Categories.Cars or Categories.Parts or Categories.RealEstate);

    /// <summary>The choices of a first visit for a purchase of the category: what is not packed starts used.</summary>
    public static SellFactsDto StartFor(string category) => Boxed(category) ? Start : Start with { Condition = SellCondition.UsedLikeNew, WithBox = false };

    /// <param name="shop">Null: no shop price of the product. Not current: shown, never used.</param>
    /// <param name="used">The second-hand price of My purchases. Only a known one is a top.</param>
    public static SellPriceDto Price(
        SellCondition condition, decimal buyPriceGel, decimal costsGel, int pieces, decimal feePct, decimal? hoped, SellShopDto? shop, SecondHandDto? used,
        DateOnly? usedFrom, DateOnly? usedTo, decimal firstOfferPct)
    {
        var breakEven = ResaleMath.BreakEven(pieces, buyPriceGel + costsGel, feePct);
        var bottom = Math.Ceiling(breakEven);
        var a = shop is { Current: true } ? shop.Price : (decimal?)null;
        var b = used is { State: SecondHandState.Known, Middle: { } middle } ? middle : (decimal?)null;
        var isNew = condition is SellCondition.NewSealed or SellCondition.NewOpened;
        var (top, basis) = !isNew && b is not null ? (b, SellBasis.Used) : a is not null ? (a, SellBasis.Shop) : ((decimal?)null, SellBasis.None);
        var below = top < bottom;
        return new(top, bottom, below ? null : top, basis, below, firstOfferPct, shop, used, usedFrom, usedTo, breakEven, buyPriceGel, costsGel, feePct, pieces, hoped);
    }

    // ---- the ad text ----

    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    private static readonly Dictionary<SellCondition, (string En, string Ka)> Conditions = new()
    {
        [SellCondition.NewSealed] = ("new, sealed", "ახალი, შეფუთული"),
        [SellCondition.NewOpened] = ("new, box opened", "ახალი, ყუთი გახსნილია"),
        [SellCondition.UsedLikeNew] = ("used, like new", "მეორადი, როგორც ახალი"),
        [SellCondition.UsedWorn] = ("used, signs of wear", "მეორადი, ხმარების კვალით"),
    };

    private static readonly Dictionary<SellCity, string> CitiesKa = new()
    {
        [SellCity.Tbilisi] = "თბილისი", [SellCity.Batumi] = "ბათუმი", [SellCity.Kutaisi] = "ქუთაისი", [SellCity.Rustavi] = "რუსთავი", [SellCity.Zugdidi] = "ზუგდიდი",
        [SellCity.Gori] = "გორი",
    };

    /// <summary>Every chip of "Included", in English and Georgian.</summary>
    private static readonly Dictionary<string, (string En, string Ka)> Included = new()
    {
        ["charger"] = ("charger", "დამტენი"), ["cable"] = ("cable", "კაბელი"), ["case"] = ("case", "ქეისი"), ["papers"] = ("papers", "დოკუმენტები"),
        ["earphones"] = ("earphones", "ყურსასმენები"), ["remote"] = ("remote", "პულტი"), ["bag"] = ("bag", "ჩანთა"), ["mouse"] = ("mouse", "მაუსი"),
        ["stand"] = ("stand", "სადგამი"), ["other"] = ("other things", "სხვა აქსესუარები"),
    };

    public static IReadOnlyCollection<string> AllIncluded => Included.Keys;

    private static readonly string[] General = ["charger", "cable", "case", "papers", "earphones", "remote", "other"];

    private static readonly string[] Loose = ["papers", "other"];

    private static readonly Dictionary<string, string[]> IncludedByKind = new()
    {
        ["phones"] = ["charger", "cable", "case", "earphones", "papers", "other"],
        ["tablets"] = ["charger", "cable", "case", "earphones", "papers", "other"],
        ["smart-watches"] = ["charger", "cable", "papers", "other"],
        ["laptops"] = ["charger", "bag", "mouse", "papers", "other"],
        ["tvs"] = ["remote", "stand", "cable", "papers", "other"],
    };

    /// <summary>The chips for a kind, or for anything when the kind has none of its own.</summary>
    public static IReadOnlyList<string> IncludedFor(string? kindCode)
    {
        for (var kind = ShopKinds.Find(kindCode); kind is not null; kind = ShopKinds.Find(kind.Parent))
            if (IncludedByKind.TryGetValue(kind.Code, out var own))
                return own;
        return General;
    }

    /// <summary>The chips for a kind, or only papers and other things when the category is not packed goods.</summary>
    public static IReadOnlyList<string> IncludedFor(string? kindCode, string category) => Boxed(category) ? IncludedFor(kindCode) : Loose;

    private static readonly Dictionary<string, CategoryNodeSeen> Tree = CategorySeed.Flatten().ToDictionary(n => n.Node.Code, n => new CategoryNodeSeen(n.Node.ParentCode, n.Node.LabelEn, n.Node.LabelKa));

    private sealed record CategoryNodeSeen(string? Parent, string En, string Ka);

    /// <summary>
    /// A Georgian name of the kind, for the first line: the first Georgian word of the kind (one thing, "ტელეფონი"), else the name of its node of the
    /// category tree, else that of the kind above it. Null: none.
    /// </summary>
    public static string? KindKa(string? kindCode)
    {
        for (var kind = ShopKinds.Find(kindCode); kind is not null; kind = ShopKinds.Find(kind.Parent))
        {
            if ((kind.Words ?? []).FirstOrDefault(w => GeorgianLetter().IsMatch(w)) is { } word)
                return word;
            if (Tree.TryGetValue(kind.Code, out var node))
                return node.Ka;
        }
        return null;
    }

    /// <summary>The top of the branch of the category tree that the kind is in: where its ads are counted. Null: the kind is in no branch.</summary>
    public static (string Code, string En)? PlaceOf(string? kindCode)
    {
        for (var kind = ShopKinds.Find(kindCode); kind is not null; kind = ShopKinds.Find(kind.Parent))
            if (Tree.ContainsKey(kind.Code))
            {
                var code = kind.Code;
                while (Tree[code].Parent is { } parent)
                    code = parent;
                return (code, Tree[code].En);
            }
        return null;
    }

    /// <summary>His note without phone numbers and without empty space. Null: nothing left.</summary>
    public static string? CleanNote(string? note, out bool removedPhone)
    {
        removedPhone = note is not null && PhoneNumbers.IsIn(note);
        if (note is null)
            return null;
        var clean = BeforeMark().Replace(Space().Replace(Redacted().Replace(PhoneNumbers.RedactAll(note), " "), " "), "$1").Trim();
        return clean.Length == 0 ? null : clean;
    }

    /// <param name="name">Brand, model and memory, or his title.</param>
    /// <param name="price">The price for the text. Null: no price line.</param>
    /// <param name="boxed">False: no sentence of the box (<see cref="Boxed"/>).</param>
    /// <param name="piecesLeft">More than one: the price is for each.</param>
    public static SellTextDto Text(SellFactsDto facts, string name, string? kindCode, decimal? price, bool boxed = true, int piecesLeft = 1)
    {
        var note = CleanNote(facts.Note, out var removed);
        var (conditionEn, conditionKa) = Conditions[facts.Condition];
        var month = Month(facts.WarrantyUntil);
        var included = facts.Included.Where(Included.ContainsKey).ToList();
        // Without a model the name starts with the English name of the kind ("Mobile phones, Qari"): the Georgian line names the kind in Georgian only.
        var kindKa = KindKa(kindCode);
        var kindEn = ShopKinds.Find(kindCode)?.Name;
        var nameKa = kindKa is not null && kindEn is not null && name.StartsWith(kindEn + ", ", StringComparison.Ordinal) ? name[(kindEn.Length + 2)..] : name;

        string?[] en =
        [
            $"{name}, {conditionEn}",
            $"Condition: {conditionEn}. {(!boxed ? "" : facts.WithBox ? "With box. " : "Without box. ")}" + (facts.Warranty, month) switch
            {
                (SellWarranty.Shop, { } m) => $"Shop warranty until {m.ToString("MMM yyyy", En)}.",
                (SellWarranty.Maker, { } m) => $"Maker warranty until {m.ToString("MMM yyyy", En)}.",
                _ => "No warranty.",
            },
            included.Count == 0 ? null : $"Included: {string.Join(", ", included.Select(c => Included[c].En))}.",
            price is null ? null : $"Price: {Lari(price.Value)}{(piecesLeft > 1 ? " each" : "")} ({(facts.CanTalk ? "can be talked over" : "fixed price")}).{(facts.City == SellCity.Other ? "" : $" {facts.City}.")}",
            note,
        ];
        string?[]? ka = !facts.Georgian ? null :
        [
            $"{(kindKa is null ? "" : kindKa + " ")}{nameKa}, {conditionKa}",
            $"მდგომარეობა: {conditionKa}. {(!boxed ? "" : facts.WithBox ? "ყუთით. " : "ყუთის გარეშე. ")}" + (facts.Warranty, month) switch
            {
                (SellWarranty.Shop, { } m) => $"მაღაზიის გარანტია {m.ToString("MM.yyyy", En)}-მდე.",
                (SellWarranty.Maker, { } m) => $"მწარმოებლის გარანტია {m.ToString("MM.yyyy", En)}-მდე.",
                _ => "გარანტიის გარეშე.",
            },
            included.Count == 0 ? null : $"კომპლექტში: {string.Join(", ", included.Select(c => Included[c].Ka))}.",
            price is null ? null : $"{(piecesLeft > 1 ? "ერთი ცალის ფასი" : "ფასი")}: {Lari(price.Value)} ({(facts.CanTalk ? "შესაძლებელია შეთანხმება" : "ფასი საბოლოოა")}).{(CitiesKa.TryGetValue(facts.City, out var city) ? $" {city}." : "")}",
            note,
        ];
        return new(Join(en), ka is null ? null : Join(ka), price, removed);
    }

    /// <summary>"2027-05". Null: not a month.</summary>
    public static DateOnly? Month(string? text) =>
        text is not null && DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", En, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>Most ads first; sites we cannot read now last, because their numbers stand still.</summary>
    public static List<SellSiteDto> Order(IEnumerable<SellSiteDto> sites) =>
        [.. sites.OrderByDescending(s => s.CanRead).ThenByDescending(s => s.Ads).ThenBy(s => s.Name, StringComparer.Ordinal)];

    private static string Join(IEnumerable<string?> lines) => string.Join('\n', lines.OfType<string>());

    private static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", En) + " ₾";

    [GeneratedRegex(@"\p{IsGeorgian}")]
    private static partial Regex GeorgianLetter();

    [GeneratedRegex(@"\+?\[\.\.\.\]")]
    private static partial Regex Redacted();

    /// <summary>Space left before a comma or a full stop where a number was taken out.</summary>
    [GeneratedRegex(@"\s+([,.;:!?])")]
    private static partial Regex BeforeMark();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
