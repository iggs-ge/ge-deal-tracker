using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <param name="Family">The key without its ordered part.</param>
/// <param name="Ordinal">Year or size band number; null when the group has no neighbours.</param>
/// <param name="AlikeByTitle">
/// Not proven to be alike: only the words of their titles say so, or their ads do not say a detail that decides the price
/// (<see cref="Grouping.DetailNotSaid"/>).
/// </param>
internal sealed record GroupKey(string Family, int? Ordinal, string Name, string? City, ListingAttributes Attributes, bool AlikeByTitle = false)
{
    public string Key => Ordinal is null ? Family : $"{Family}|{Ordinal}";
}

/// <summary>What the place in the common tree says about a listing.</summary>
/// <param name="brands">Place and brand of stored listings. The well-known ones of category-tree.json are always there.</param>
internal sealed class Kinds(CategoryTree tree, IEnumerable<(string Code, string Brand)> brands)
{
    /// <summary>Where a price can be for one piece or for a set, and the ad often does not say for what.</summary>
    private static readonly string[] SoldInSets = ["tires", "rims"];

    private static readonly Dictionary<string, List<(string Spelling, string Brand)>> WellKnown = CategorySeed.Flatten().ToDictionary(
        n => n.Node.Code,
        n => (n.Seed.Names ?? []).SelectMany(x => x.Value.Append(x.Key).Select(s => (Grouping.Words(s), Grouping.Words(x.Key)))).ToList());

    private readonly ILookup<string, string> _stored = brands.Select(b => (b.Code, Brand: Grouping.Words(b.Brand))).Distinct().ToLookup(b => b.Code, b => b.Brand);
    private readonly Dictionary<string, bool> _mixed = [];
    private readonly Dictionary<string, List<(string Spelling, string Brand)>> _brands = [];

    /// <summary>Different kinds of things are below this place, so what the listing is, is not known.</summary>
    public bool IsMixed(string? code)
    {
        if (tree.Find(code) is null)
            return false;
        if (!_mixed.TryGetValue(code!, out var mixed))
            _mixed.Add(code!, mixed = tree.IsMixed(code!));
        return mixed;
    }

    public bool QuantityMustBeSaid(string? code) => Path(code).Any(SoldInSets.Contains);

    /// <summary>Brands of this place and of those above it, in every spelling: "mishleni" is "michelin".</summary>
    public IReadOnlyList<(string Spelling, string Brand)> Brands(string? code)
    {
        if (!_brands.TryGetValue(code ?? "", out var known))
            _brands.Add(code ?? "", known = [.. Path(code)
                .SelectMany(c => WellKnown.GetValueOrDefault(c, []).Concat(_stored[c].Select(b => (Spelling: b, Brand: b)))).DistinctBy(b => b.Spelling)]);
        return known;
    }

    private IEnumerable<string> Path(string? code)
    {
        for (var node = tree.Find(code); node is not null; node = tree.Find(node.ParentCode))
            yield return node.Code;
    }
}

/// <summary>Decides which listings are the same product or segment, and which are the same item (docs/TECHNICAL.md, section 7.1).</summary>
internal static partial class Grouping
{
    private static readonly int[] AreaBands = [0, 40, 60, 80, 100, 130, 170];
    private static readonly int[] LandBands = [0, 300, 600, 1000, 2000];

    /// <summary>Up to 1,000 hectares. Others are typing errors, and amounts calculated with them would not fit the database.</summary>
    private const decimal MinAreaM2 = 1, MaxAreaM2 = 10_000_000;

    /// <summary>Two agents ask slightly different prices for one flat. A larger difference is another flat on the same floor.</summary>
    private const decimal SameItemFactor = 1.10m;

    /// <summary>
    /// Broken, crashed, locked, a copy, for parts, only its box, or wanted. A space at the end: the whole word. The others are beginnings,
    /// because Georgian and Russian words have many endings. "Not broken" is refused too: rather one deal less. Such things are the cheap
    /// ones, so a word that is missing here comes out on top of the good deals.
    /// </summary>
    private static readonly string[] NotTheThing =
    [
        .. new[]
        {
            "არ მუშაობ", "აღარ მუშაობ", "არ ირთვება", "აღარ ირთვება", "გაფუჭებ", "დაზიანებ", "გატეხილ", "დამტვრეულ", "დაბლოკილ", "დალოქილ", "ბლოკირებულ", "ასლი", "რეპლიკ",
            "არამუშა", "არა მუშა", "არ იტენება", "გაუმართავ", "შესაკეთებელ", "გასაკეთებელ", "გაბზარ", "ჩაბზარ", "დაბზარ", "ბზარ", "ჩამტვრეულ", "ჩატეხილ", "მოტეხილ",
            "ჩამსხვრეულ", "დამსხვრეულ", "დეფექტ", "ხარვეზ", "წუნიან", "წუნდებ", "ჩამწვარ", "დამწვარ", "გადამწვარ", "დასველებულ", "დატბორილ", "დარტყმულ", "დაჯახებულ", "ავარიულ", "ავარიის", "ნაავარი",
            "შესაცვლელ", "გატყდ", "გამტყდარ", "გახეთქ", "სალვიჯ", "ფეისი არა", "ფეისის გარეშე",
            "ლოქით", "ლოქიან", "სიმლოქ", "სიმ ლოქ", "აიქლაუდ", "კოპია", "დუბლიკატ", "არაორიგინალ", "არა ორიგინალ", "ყალბ", "მაკეტ", "ნაწილებისთვის", "დასაშლელ", "დაშლილ",
            "ვყიდულობ", "შევიძენ", "ვეძებ", "ვიბარებ",
            "не работа", "не включ", "неисправ", "сломан", "разбит", "заблокир", "реплик",
            "нерабоч", "не рабоч", "не заряжа", "дефект", "поврежд", "трещин", "треснут", "треснул", "утоплен", "аварий", "после авари", "после дтп",
            "муляж", "макет", "поддел", "не оригинал", "неоригинал", "разборк", "под восстановл", "на восстановл", "требует ремонт", "под ремонт", "нужен ремонт", "нужна замена", "не ловит", "без face id", "куплю", "купим", "скупк", "скупа",
            "not work", "doesn't work", "broken", "damag", "crack", "locked", "icloud", "replica",
            "defect", "fault", "smashed", "shattered", "burnt", "burned", "flooded", "crashed", "wrecked", "salvage", "sim lock", "simlock", "network lock", "dummy", "fake", "counterfeit",
            "not original", "needs repair", "need repair", "for repair", "no power", "no face id", "want to buy", "looking for", "wtb",
        }.Select(w => " " + Words(w)),
        .. new[] { "ნაწილებად", "ყუთი", "face id არ", "ფეისი არ", "ფეის აიდი არ", "ვიყიდი", "ბლოკით", "ქოფი", "на запчасти", "разбор", "копия", "копию", "копии", "битый", "битая", "битое", "битые", "брак", "браком", "ищу", "for parts", "parts only", "box only", "only box", "copy", "wanted" }.Select(w => $" {Words(w)} "),
    ];

    /// <summary>
    /// Only for cars and devices: a part is for sale where this is the name of it, and a kettle may turn itself off. With a space at the
    /// end it is the whole word, as above.
    /// </summary>
    private static readonly string[] NotTheCarOrDevice =
    [
        .. new[] { "სათადარიგო ნაწილ", "запчаст", "spare part", "ითიშებ" }.Select(w => " " + Words(w)),
        .. new[] { "ნაწილები" }.Select(w => $" {Words(w)} "),
    ];

    /// <summary>The case is for sale, not the phone.</summary>
    private static readonly string[] OnlyItsCase = [.. new[] { "ქეისი", "чехол", "case" }.Select(w => $" {Words(w)} ")];

    /// <summary>One model has several storage sizes, with very different prices. They are also the things that have a case.</summary>
    private static readonly string[] WithStorage = ["phones", "tablets", "laptops"];

    /// <summary>Null: not for sale, a required attribute is missing, or nothing says what it is.</summary>
    public static GroupKey? For(Listing x, Kinds kinds)
    {
        if (x.DealType != DealType.Sale || kinds.IsMixed(x.CategoryCode) || IsNotTheThing(x))
            return null;
        return x.Category switch
        {
            Categories.Cars => Car(x.Attributes),
            Categories.RealEstate => Property(x),
            Categories.Electronics => Device(x),
            Categories.Parts => Part(x.Attributes),
            Categories.General => General(x, kinds),
            _ => null,
        };
    }

    /// <summary>
    /// The ads of this kind leave out a detail that decides the price, so cheap and expensive ones are in it: phones of 128 and of 512 GB,
    /// cleared and not cleared cars. Its price is a weak one, whatever the number of ads. For goods without a model the title is all
    /// there is: that is another doubt.
    /// </summary>
    public static bool DetailNotSaid(ProductGroup group) => group.AlikeByTitle && !AlikeOnlyByTitle(group.Category, group.KeyAttributes);

    public static bool AlikeOnlyByTitle(string category, ListingAttributes a) => category == Categories.General && Missing(a.Brand, a.Model);

    public static bool IsNotTheThing(Listing x)
    {
        var words = $" {Words(x.Title)} ";
        return x.Attributes.Condition == "for_parts" || NotTheThing.Any(words.Contains)
            || (x.Category is Categories.Cars or Categories.Electronics && NotTheCarOrDevice.Any(words.Contains))
            || (WithStorage.Contains(x.CategoryCode) && OnlyItsCase.Any(words.Contains));
    }

    /// <summary>Is there a part that its ad does not say?</summary>
    public static bool HasEmptyPart(string family) => family.Split('|').Contains(NotSaid);

    /// <summary>
    /// Are two families the same as far as both say something? An empty part of <paramref name="family"/> agrees with everything, one of
    /// <paramref name="other"/> only when <paramref name="bothWays"/>. The number of pieces is never guessed.
    /// </summary>
    public static bool Agrees(string family, string other, bool bothWays)
    {
        var (a, b) = (family.Split('|'), other.Split('|'));
        return a.Length == b.Length && a.Zip(b).All(p => p.First == p.Second || p.First == NotSaid || (bothWays && p.Second == NotSaid));
    }

    /// <summary>Lower-case Latin words and numbers with single spaces, nothing else between them.</summary>
    public static string Words(string? text) => string.Join(' ', Separators().Split(SearchText.Normalize(text)).Where(w => w != ""));

    private static GroupKey? Car(ListingAttributes a)
    {
        if (Missing(a.Make, a.Model, a.Fuel) || a.Year is null)
            return null;
        decimal? engine = a.Engine is null ? null : MarketMath.Round(a.Engine.Value, 1);
        return new GroupKey(
            Family(a.Make, a.Model, a.Fuel, Number(engine), a.Gearbox, a.CustomsCleared?.ToString(), a.RightHandDrive is true ? "right" : "left"),
            a.Year,
            Name($"{a.Make!.Trim()} {a.Model!.Trim()} {a.Year}", engine is null ? null : Number(engine) + " l", Label("fuel", a.Fuel), Label("gearbox", a.Gearbox),
                a.CustomsCleared switch { true => "customs cleared", false => "customs not cleared", null => null }, a.RightHandDrive is true ? "right-hand drive" : null),
            null,
            new ListingAttributes
            {
                Make = a.Make, Model = a.Model, Year = a.Year, Engine = engine, Fuel = a.Fuel, Gearbox = a.Gearbox,
                CustomsCleared = a.CustomsCleared, RightHandDrive = a.RightHandDrive,
            },
            AlikeByTitle: a.CustomsCleared is null || Missing(a.Gearbox) || (engine is null && a.Fuel != "electric"));
    }

    /// <summary>
    /// The building status is not part of the key: ss.ge does not give it, so the two sites would never share a group.
    /// <see cref="FamilyMarket.Stats"/> uses it where it is known.
    /// </summary>
    private static GroupKey? Property(Listing x)
    {
        var a = x.Attributes;
        if (Missing(a.PropertyType, x.City, a.District) || x.AreaM2 is not (>= MinAreaM2 and <= MaxAreaM2))
            return null;
        // A flat without a floor is the project ad of a developer, with the lowest price of the whole building.
        if (a.PropertyType == "flat" && (a.Rooms is null || a.Floor is null))
            return null;
        var floor = a.PropertyType != "flat" ? null : a.TotalFloors <= 3 ? "low" : a.Floor <= 1 ? "first" : "normal";
        var bands = a.PropertyType == "land" ? LandBands : AreaBands;
        var band = Array.FindLastIndex(bands, from => x.AreaM2 >= from);
        var size = band == bands.Length - 1 ? $"{bands[band]}+ m²" : $"{bands[band]}-{bands[band + 1] - 1} m²";
        return new GroupKey(
            floor is null ? Family(a.PropertyType, x.City, a.District, Number(a.Rooms)) : Family(a.PropertyType, x.City, a.District, Number(a.Rooms), floor),
            band,
            Name(x.City, a.District, a.Rooms is null ? a.PropertyType : $"{a.Rooms}-room {a.PropertyType}", size,
                floor switch { "low" => "low building", "first" => "first floor", _ => null }),
            x.City!.Trim(),
            new ListingAttributes { PropertyType = a.PropertyType, District = a.District, Rooms = a.Rooms });
    }

    /// <summary>"170+ m²": flats of 170 and of 400 m² are in it.</summary>
    public static bool HasNoUpperEnd(string? propertyType, int band) => band == (propertyType == "land" ? LandBands : AreaBands).Length - 1;

    private static GroupKey? Device(Listing x)
    {
        var a = x.Attributes;
        return Missing(a.Brand, a.Model, a.Condition) ? null : new GroupKey(
            Family(x.CategoryCode, a.Brand, a.Model, Number(a.StorageGb), a.Condition, Number(a.Quantity ?? 1)), null,
            Name($"{a.Brand!.Trim()} {a.Model!.Trim()}", a.StorageGb is null ? null : $"{a.StorageGb} GB", a.Condition, Pieces(a.Quantity ?? 1)),
            null,
            new ListingAttributes { Subcategory = a.Subcategory, Brand = a.Brand, Model = a.Model, StorageGb = a.StorageGb, Condition = a.Condition, Quantity = a.Quantity },
            AlikeByTitle: a.StorageGb is null && WithStorage.Contains(x.CategoryCode));
    }

    private static GroupKey? Part(ListingAttributes a) =>
        Missing(a.PartType, a.Make, a.Model) ? null : new GroupKey(
            Family(a.PartType, a.Make, a.Model, a.Condition, Number(a.Quantity ?? 1)), null,
            Name(a.PartType, $"{a.Make!.Trim()} {a.Model!.Trim()}", a.Condition, Pieces(a.Quantity ?? 1)),
            null,
            new ListingAttributes { PartType = a.PartType, Make = a.Make, Model = a.Model, Condition = a.Condition, Quantity = a.Quantity },
            AlikeByTitle: Missing(a.Condition));

    private static GroupKey? General(Listing x, Kinds kinds)
    {
        var a = x.Attributes;
        var quantity = Quantity(x, kinds);
        var pieceKey = Number(quantity) ?? "pieces not said"; // a value of its own, which agrees with no number
        var pieces = quantity is null ? "number of pieces not said" : quantity == 1 && kinds.QuantityMustBeSaid(x.CategoryCode) ? "1 piece" : Pieces(quantity.Value);
        var attributes = new ListingAttributes { Subcategory = a.Subcategory, Brand = a.Brand, Model = a.Model, Size = a.Size, Condition = a.Condition, Quantity = a.Quantity };
        if (!Missing(a.Brand, a.Model))
            return new GroupKey(
                Family(x.CategoryCode, a.Brand, a.Model, a.Condition, pieceKey, a.Size), null,
                Name($"{a.Brand!.Trim()} {a.Model!.Trim()}", a.Size, a.Condition, pieces), null, attributes,
                AlikeByTitle: Missing(a.Condition) || quantity is null || (Missing(a.Size) && kinds.QuantityMustBeSaid(x.CategoryCode)));

        return Signature($"{x.Title} {a.Brand}", a.Size, a.Quantity, x.CategoryCode, kinds) is not var (signature, name) ? null : new GroupKey(
            Family(x.CategoryCode, a.Condition, pieceKey, signature), null, Name(name, a.Condition, pieces), null, attributes, AlikeByTitle: true);
    }

    /// <summary>
    /// What makes goods without a model alike: a known brand and a measure, in any order. "Michelin 205/55 R16" is one kind, "good chair"
    /// is none (null). A known size is the only measure: titles write it in many ways, and add the year or the speed index.
    /// </summary>
    public static (string Signature, string Name)? Signature(string? text, string? size, int? quantity, string? code, Kinds kinds)
    {
        var complete = Numbers().Count(size ?? "") > 1; // "205/55 R16" and "160x200", but not "42" or "XL"
        if (!complete && !Words(text).Replace(" ", "").Contains(Words(size).Replace(" ", "")))
            text += " " + size;
        var plain = $" {Words(text)} ";
        var brands = kinds.Brands(code).Where(b => plain.Contains($" {b.Spelling} ")).Select(b => b.Brand).Distinct().ToList();
        var words = Split(text);
        var measures = complete ? Split(size) : [.. words.Where(w => w.Plain.Any(char.IsDigit) && !IsPieces(w.Plain, quantity))];
        if (brands.Count == 0 || measures.Count == 0)
            return null;
        var named = words.Where(w => (!complete && measures.Contains(w)) || kinds.Brands(code).Any(b => b.Spelling == w.Plain)).Concat(complete ? measures : []);
        return (string.Join(' ', brands.Concat(measures.Select(m => m.Plain)).Order(StringComparer.Ordinal)), string.Join(' ', named.Select(w => w.Shown)));
    }

    private static List<(string Shown, string Plain)> Split(string? text) =>
        [.. (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => (Shown: w.Trim(',', '.', '(', ')', '!'), Plain: Words(w).Replace(" ", "")))
            .DistinctBy(w => w.Plain)];

    /// <summary>"4" or "4ცალი" for four pieces: the quantity is a part of the key already.</summary>
    private static bool IsPieces(string word, int? quantity) =>
        quantity is not null && word.StartsWith(Number(quantity)!, StringComparison.Ordinal) && word[Number(quantity)!.Length..] is "" or "tsali" or "shtuka" or "шт" or "pcs";

    /// <summary>An ad for a chair does not say "1 chair". For tires "not said" is a value of its own: one and four cost four times as much.</summary>
    public static int? Quantity(Listing x, Kinds kinds) => x.Attributes.Quantity ?? (kinds.QuantityMustBeSaid(x.CategoryCode) ? null : 1);

    public static string? Pieces(int quantity) => quantity == 1 ? null : $"{quantity} pieces";

    /// <summary>
    /// Equal for listings of the same item, null when the data does not show that another one is the same. Homes of one size and
    /// floor are one item only at about one price, so all listings that can be the same must be given together.
    /// </summary>
    public static Dictionary<Listing, string?> DuplicateKeys(IReadOnlyCollection<Listing> listings)
    {
        var keys = listings.ToDictionary(x => x, DuplicateKey);
        foreach (var same in listings.Where(x => x.Category == Categories.RealEstate && keys[x] is not null).GroupBy(x => keys[x]!))
        {
            var (number, cheapest) = (1, 0m);
            foreach (var x in same.OrderBy(x => x.PriceUsd).ThenBy(x => x.Id))
            {
                if (cheapest == 0)
                    cheapest = x.PriceUsd!.Value;
                else if (x.PriceUsd > cheapest * SameItemFactor)
                    (number, cheapest) = (number + 1, x.PriceUsd!.Value);
                if (number > 1)
                    keys[x] = $"{same.Key}|{number}";
            }
        }
        return keys;
    }

    /// <summary>As <see cref="DuplicateKeys"/>, but never null.</summary>
    public static Dictionary<Listing, string> ItemKeys(IReadOnlyCollection<Listing> listings) =>
        DuplicateKeys(listings).ToDictionary(x => x.Key, x => x.Value ?? OwnKey(x.Key));

    private static string OwnKey(Listing x) => x.Id != 0 ? "id:" + Number(x.Id) : $"new:{x.SourceCode}:{x.ExternalId}";

    private static string? DuplicateKey(Listing x)
    {
        var a = x.Attributes;
        switch (x.Category)
        {
            case var _ when x.SourceCode == OwnPrices.Source: // the customer saw two things at one price
                return null;

            case Categories.Cars:
                var vin = x.Vin?.Trim().ToUpperInvariant();
                return vin is not null && Vin().IsMatch(vin) && vin.Distinct().Count() > 5 ? "vin:" + vin : null;

            case Categories.RealEstate:
                if (x.DealType != DealType.Sale || Missing(a.PropertyType, x.City, a.District)
                    || a.Rooms is null || x.AreaM2 is null || a.Floor is null || a.TotalFloors is null || x.PriceUsd is not > 0)
                    return null;
                return "home:" + Family(a.PropertyType, x.City, a.District, Number(a.Rooms), Number(x.AreaM2), Number(a.Floor), Number(a.TotalFloors));

            // Shops post one article many times. Private sellers with the same title and price are different people.
            case Categories.Electronics when x.SellerType == SellerType.Dealer && x.Price is not null:
                return "shop:" + Family(x.SourceCode, x.City, x.Title, Number(x.Price), x.Currency);

            // myparts.ge does not say who sells. Ten posts of one shop as ten prices would make its price the market price,
            // so equal parts and goods at one price in one city count once, although some of them can be from different people.
            case Categories.Parts or Categories.General when x.Price is not null:
                return "part:" + Family(x.SourceCode, x.City, x.Title, a.Condition, Number(x.Price), x.Currency);

            default:
                return null;
        }
    }

    private const string NotSaid = "?";

    public static bool Missing(params string?[] values) => values.Any(string.IsNullOrWhiteSpace);

    private static string Family(params string?[] parts) =>
        string.Join('|', parts.Select(p => string.IsNullOrWhiteSpace(p) ? NotSaid : p.Trim().ToLowerInvariant().Replace('|', '/')));

    private static string Name(params string?[] parts) =>
        string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim().Replace('_', ' ')));

    /// <summary>The word that the details of a car show: "CVT" for "variator".</summary>
    private static string? Label(string field, string? value) =>
        CategoryCatalog.Get(Categories.Cars).Fields.Single(f => f.Key == field).Options!.FirstOrDefault(o => o.Value == value)?.Label is not { } label ? value
        : label.All(char.IsUpper) ? label : label.ToLowerInvariant();

    private static string? Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>A complete VIN. Masked ones and placeholders would merge different cars.</summary>
    [GeneratedRegex("^[A-HJ-NPR-Z0-9]{17}$")]
    private static partial Regex Vin();

    [GeneratedRegex("[0-9]+")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"[^\p{L}\p{Nd}]+")]
    private static partial Regex Separators();
}
