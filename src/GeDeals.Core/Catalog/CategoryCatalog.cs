using GeDeals.Core.Model;
using static GeDeals.Core.Model.Categories;

namespace GeDeals.Core.Catalog;

public enum FieldType { Multi, Range, Bool, Price, Text }

public sealed record OptionDef(string Value, string LabelKa, string LabelEn);

/// <param name="Key">Attribute name in ListingAttributes, or one of: price, city, area, sellerType, title.</param>
/// <param name="Segment">Kept by the sweep. Other filters are dropped there, because a market price needs all comparables.</param>
/// <param name="Options">Fixed values. Null for a multi field: the values come from catalog_options.</param>
/// <param name="ParentKey">Values depend on this field (model depends on make).</param>
/// <param name="IncompleteOn">Sites that do not give all values of this field. Their listings can be missing from a filter on it.</param>
public sealed record FieldDef(
    string Key, FieldType Type, string LabelKa, string LabelEn,
    bool Segment = false, string? Unit = null, OptionDef[]? Options = null, string? ParentKey = null, string[]? IncompleteOn = null);

/// <param name="Valued">False: collected only, without grouping and advice.</param>
public sealed record CategoryDef(
    string Code, string LabelKa, string LabelEn, bool Valued, string[] SourceCodes, FieldDef[] Fields);

/// <summary>
/// The five kinds of product: their filter fields, sources and grouping. A new kind of goods (strollers, drills) needs nothing here:
/// it is a node of the common tree (category-tree.json or a site's own category) of the kind "general".
/// </summary>
public static class CategoryCatalog
{
    private static readonly FieldDef Price = new("price", FieldType.Price, "ფასი", "Price");
    private static readonly FieldDef Title = new("title", FieldType.Text, "სათაური შეიცავს", "Title contains");
    private static readonly FieldDef Seller = new("sellerType", FieldType.Multi, "გამყიდველი", "Seller", Options:
    [
        new("private", "კერძო", "Private"),
        new("dealer", "დილერი / მაღაზია", "Dealer / shop"),
    ]);
    private static readonly FieldDef City = new("city", FieldType.Multi, "ქალაქი", "City");
    private static readonly FieldDef Condition = new("condition", FieldType.Multi, "მდგომარეობა", "Condition", Options:
    [
        new("new", "ახალი", "New"),
        new("used", "მეორადი", "Used"),
        new("for_parts", "ნაწილებად", "For parts"),
    ]);
    private static readonly FieldDef Subcategory = new("subcategory", FieldType.Multi, "ქვეკატეგორია", "Subcategory", Segment: true);

    /// <summary>gancxadebebi.ge has a title, a price and often a region. Nothing else is known about its goods.</summary>
    private static FieldDef NotOnGancxadebebi(FieldDef field) => field with { IncompleteOn = [SourceCodes.Gancxadebebi] };

    public static readonly IReadOnlyList<CategoryDef> All =
    [
        new(Cars, "ავტომობილები", "Cars", true, [SourceCodes.MyAuto, SourceCodes.AutoPapa],
        [
            new("make", FieldType.Multi, "მწარმოებელი", "Make", Segment: true),
            new("model", FieldType.Multi, "მოდელი", "Model", Segment: true, ParentKey: "make"),
            new("year", FieldType.Range, "წელი", "Year"),
            Price,
            new("fuel", FieldType.Multi, "საწვავი", "Fuel", Options:
            [
                new("petrol", "ბენზინი", "Petrol"),
                new("diesel", "დიზელი", "Diesel"),
                new("hybrid", "ჰიბრიდი", "Hybrid"),
                new("plugin_hybrid", "დატენვადი ჰიბრიდი", "Plug-in hybrid"),
                new("electric", "ელექტრო", "Electric"),
                new("lpg", "თხევადი გაზი", "LPG"),
                new("cng", "ბუნებრივი გაზი", "Natural gas"),
                new("hydrogen", "წყალბადი", "Hydrogen"),
                new("other", "სხვა", "Other"),
            ]),
            new("engine", FieldType.Range, "ძრავის მოცულობა", "Engine", Unit: "l"),
            new("gearbox", FieldType.Multi, "გადაცემათა კოლოფი", "Gearbox", Options:
            [
                new("manual", "მექანიკა", "Manual"),
                new("automatic", "ავტომატიკა", "Automatic"),
                new("tiptronic", "ტიპტრონიკი", "Tiptronic"),
                new("variator", "ვარიატორი", "CVT"),
            ], IncompleteOn: [SourceCodes.AutoPapa]), // manual and automatic only
            new("mileage", FieldType.Range, "გარბენი", "Mileage", Unit: "km"),
            new("customsCleared", FieldType.Bool, "განბაჟებული", "Customs cleared"),
            new("rightHandDrive", FieldType.Bool, "მარჯვენა საჭე", "Right-hand drive"),
            City, Seller with { IncompleteOn = [SourceCodes.AutoPapa] }, Title,
        ]),
        new(RealEstate, "უძრავი ქონება", "Real estate", true, [SourceCodes.MyHome, SourceCodes.SsGe],
        [
            new("propertyType", FieldType.Multi, "ტიპი", "Property type", Segment: true, Options:
            [
                new("flat", "ბინა", "Flat"),
                new("house", "კერძო სახლი", "House"),
                new("cottage", "აგარაკი", "Cottage"),
                new("land", "მიწის ნაკვეთი", "Land"),
                new("commercial", "კომერციული ფართი", "Commercial"),
                new("hotel", "სასტუმრო", "Hotel"),
            ]),
            City with { Segment = true },
            new("district", FieldType.Multi, "უბანი", "District", Segment: true, ParentKey: "city"),
            Price,
            new("rooms", FieldType.Range, "ოთახები", "Rooms"),
            new("area", FieldType.Range, "ფართი", "Area", Unit: "m²"),
            new("floor", FieldType.Range, "სართული", "Floor"),
            new("buildingStatus", FieldType.Multi, "შენობის სტატუსი", "Building", Options:
            [
                new("new", "ახალი აშენებული", "New"),
                new("under_construction", "მშენებარე", "Under construction"),
                new("old", "ძველი აშენებული", "Old"),
            ], IncompleteOn: [SourceCodes.SsGe]),
            Seller with { IncompleteOn = [SourceCodes.SsGe] }, // dealers only, the others are unknown
            Title,
        ]),
        new(Electronics, "ტელეფონები და ელექტრონიკა", "Phones & electronics", true, [SourceCodes.MyMarket, SourceCodes.Gancxadebebi],
        [
            NotOnGancxadebebi(Subcategory),
            NotOnGancxadebebi(new("brand", FieldType.Multi, "ბრენდი", "Brand", Segment: true, ParentKey: "subcategory")),
            NotOnGancxadebebi(new("model", FieldType.Multi, "მოდელი", "Model", Segment: true, ParentKey: "brand")),
            Price,
            NotOnGancxadebebi(new("storageGb", FieldType.Range, "მეხსიერება", "Storage", Unit: "GB")),
            NotOnGancxadebebi(Condition), NotOnGancxadebebi(City), NotOnGancxadebebi(Seller), Title,
        ]),
        new(Parts, "ავტონაწილები", "Auto parts", true, [SourceCodes.MyParts],
        [
            new("partType", FieldType.Multi, "ნაწილის ტიპი", "Part type", Segment: true),
            new("make", FieldType.Multi, "მანქანის მწარმოებელი", "Car make", Segment: true),
            new("model", FieldType.Multi, "მანქანის მოდელი", "Car model", Segment: true, ParentKey: "make"),
            Price, Condition, City, Title, // no seller: myparts.ge does not say who sells
        ]),
        new(General, "სხვა ნივთები", "General goods", true, [SourceCodes.MyMarket, SourceCodes.Gancxadebebi],
        [
            NotOnGancxadebebi(Subcategory),
            NotOnGancxadebebi(new("brand", FieldType.Multi, "ბრენდი", "Brand", Segment: true, ParentKey: "subcategory")),
            NotOnGancxadebebi(new("model", FieldType.Multi, "მოდელი", "Model", Segment: true, ParentKey: "brand")),
            Price,
            new("size", FieldType.Multi, "ზომა", "Size"),
            NotOnGancxadebebi(Condition), NotOnGancxadebebi(City), NotOnGancxadebebi(Seller), Title,
        ]),
    ];

    public static CategoryDef? Find(string code) => All.FirstOrDefault(c => c.Code == code);

    public static CategoryDef Get(string code) =>
        Find(code) ?? throw new ArgumentException($"Unknown category '{code}'.", nameof(code));
}
