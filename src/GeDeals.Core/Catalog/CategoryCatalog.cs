using GeDeals.Core.Model;
using static GeDeals.Core.Model.Categories;

namespace GeDeals.Core.Catalog;

public enum FieldType { Multi, Range, Bool, Price, Text }

/// <param name="Georgian">The Georgian word, so that the search for similar listings finds it. Only for values that are part of their names.</param>
public sealed record OptionDef(string Value, string Label, string? Georgian = null);

/// <param name="Key">Attribute name in ListingAttributes, or one of: price, city, area, sellerType, title.</param>
/// <param name="Segment">Kept by the sweep. Other filters are dropped there, because a market price needs all comparables.</param>
/// <param name="Options">Fixed values. Null for a multi field: the values come from catalog_options.</param>
/// <param name="ParentKey">Values depend on this field (model depends on make).</param>
/// <param name="IncompleteOn">Sites that do not give all values of this field. Their listings can be missing from a filter on it.</param>
public sealed record FieldDef(
    string Key, FieldType Type, string Label,
    bool Segment = false, string? Unit = null, OptionDef[]? Options = null, string? ParentKey = null, string[]? IncompleteOn = null);

/// <param name="Valued">False: collected only, without grouping and advice.</param>
public sealed record CategoryDef(
    string Code, string Label, bool Valued, string[] SourceCodes, FieldDef[] Fields);

/// <summary>
/// The five kinds of product: their filter fields, sources and grouping. A new kind of goods (strollers, drills) needs nothing here:
/// it is a node of the common tree (category-tree.json or a site's own category) of the kind "general".
/// </summary>
public static class CategoryCatalog
{
    private static readonly FieldDef Price = new("price", FieldType.Price, "Price");
    private static readonly FieldDef Title = new("title", FieldType.Text, "Words in the title");
    private static readonly FieldDef Seller = new("sellerType", FieldType.Multi, "Seller", Options:
    [
        new("private", "Private seller"),
        new("dealer", "Dealer or shop"),
    ]);
    private static readonly FieldDef City = new("city", FieldType.Multi, "City");
    private static readonly FieldDef Condition = new("condition", FieldType.Multi, "Condition", Options:
    [
        new("new", "New", "ახალი"),
        new("used", "Used", "მეორადი"),
        new("for_parts", "For parts", "ნაწილებად"),
    ]);
    private static readonly FieldDef Subcategory = new("subcategory", FieldType.Multi, "Subcategory", Segment: true);

    /// <summary>gancxadebebi.ge has a title, a price and often a region. Nothing else is known about its goods.</summary>
    private static FieldDef NotOnGancxadebebi(FieldDef field) => field with { IncompleteOn = [SourceCodes.Gancxadebebi] };

    public static readonly IReadOnlyList<CategoryDef> All =
    [
        new(Cars, "Cars", true, [SourceCodes.MyAuto, SourceCodes.AutoPapa],
        [
            new("make", FieldType.Multi, "Make", Segment: true),
            new("model", FieldType.Multi, "Model", Segment: true, ParentKey: "make"),
            new("year", FieldType.Range, "Year"),
            Price,
            new("fuel", FieldType.Multi, "Fuel", Options:
            [
                new("petrol", "Petrol", "ბენზინი"),
                new("diesel", "Diesel", "დიზელი"),
                new("hybrid", "Hybrid", "ჰიბრიდი"),
                new("plugin_hybrid", "Plug-in hybrid", "დატენვადი ჰიბრიდი"),
                new("electric", "Electric", "ელექტრო"),
                new("lpg", "LPG", "თხევადი გაზი"),
                new("cng", "Natural gas", "ბუნებრივი გაზი"),
                new("hydrogen", "Hydrogen", "წყალბადი"),
                new("other", "Other", "სხვა"),
            ]),
            new("engine", FieldType.Range, "Engine", Unit: "l"),
            new("gearbox", FieldType.Multi, "Gearbox", Options:
            [
                new("manual", "Manual", "მექანიკა"),
                new("automatic", "Automatic", "ავტომატიკა"),
                new("tiptronic", "Tiptronic", "ტიპტრონიკი"),
                new("variator", "CVT", "ვარიატორი"),
            ], IncompleteOn: [SourceCodes.AutoPapa]), // manual and automatic only
            new("mileage", FieldType.Range, "Mileage", Unit: "km"),
            new("customsCleared", FieldType.Bool, "Customs cleared"),
            new("rightHandDrive", FieldType.Bool, "Right-hand drive"),
            City, Seller with { IncompleteOn = [SourceCodes.AutoPapa] }, Title,
        ]),
        new(RealEstate, "Real estate", true, [SourceCodes.MyHome, SourceCodes.SsGe],
        [
            new("propertyType", FieldType.Multi, "Property type", Segment: true, Options:
            [
                new("flat", "Flat", "ბინა"),
                new("house", "House", "კერძო სახლი"),
                new("cottage", "Cottage", "აგარაკი"),
                new("land", "Land", "მიწის ნაკვეთი"),
                new("commercial", "Commercial", "კომერციული ფართი"),
                new("hotel", "Hotel", "სასტუმრო"),
            ]),
            City with { Segment = true },
            new("district", FieldType.Multi, "District", Segment: true, ParentKey: "city"),
            Price,
            new("rooms", FieldType.Range, "Rooms"),
            new("area", FieldType.Range, "Area", Unit: "m²"),
            new("floor", FieldType.Range, "Floor"),
            new("buildingStatus", FieldType.Multi, "Building", Options:
            [
                new("new", "New"),
                new("under_construction", "Under construction"),
                new("old", "Old"),
            ], IncompleteOn: [SourceCodes.SsGe]),
            Seller with { IncompleteOn = [SourceCodes.SsGe] }, // dealers only, the others are unknown
            Title,
        ]),
        new(Electronics, "Phones and electronics", true, [SourceCodes.MyMarket, SourceCodes.Gancxadebebi],
        [
            NotOnGancxadebebi(Subcategory),
            NotOnGancxadebebi(new("brand", FieldType.Multi, "Brand", Segment: true, ParentKey: "subcategory")),
            NotOnGancxadebebi(new("model", FieldType.Multi, "Model", Segment: true, ParentKey: "brand")),
            Price,
            NotOnGancxadebebi(new("storageGb", FieldType.Range, "Storage", Unit: "GB")),
            NotOnGancxadebebi(Condition), NotOnGancxadebebi(City), NotOnGancxadebebi(Seller), Title,
        ]),
        new(Parts, "Car parts", true, [SourceCodes.MyParts],
        [
            new("partType", FieldType.Multi, "Part type", Segment: true),
            new("make", FieldType.Multi, "Car make", Segment: true),
            new("model", FieldType.Multi, "Car model", Segment: true, ParentKey: "make"),
            Price, Condition, City, Title, // no seller: myparts.ge does not say who sells
        ]),
        new(General, "Other goods", true, [SourceCodes.MyMarket, SourceCodes.Gancxadebebi],
        [
            NotOnGancxadebebi(Subcategory),
            NotOnGancxadebebi(new("brand", FieldType.Multi, "Brand", Segment: true, ParentKey: "subcategory")),
            NotOnGancxadebebi(new("model", FieldType.Multi, "Model", Segment: true, ParentKey: "brand")),
            Price,
            new("size", FieldType.Multi, "Size"),
            NotOnGancxadebebi(Condition), NotOnGancxadebebi(City), NotOnGancxadebebi(Seller), Title,
        ]),
    ];

    public static CategoryDef? Find(string code) => All.FirstOrDefault(c => c.Code == code);

    public static CategoryDef Get(string code) =>
        Find(code) ?? throw new ArgumentException($"Unknown category '{code}'.", nameof(code));
}
