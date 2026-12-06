using GeDeals.Core.Model;

namespace GeDeals.Core.Catalog;

/// <param name="Url">An official page a person opens and reads. The app never calls it.</param>
public sealed record ChecklistDef(string Code, string Label, string? Url = null);

/// <summary>What to look at before paying. General advice, no claim about one item. Add a point here; ticks are stored by code.</summary>
public static class Checklists
{
    // Pages named by the user. Check that a link opens before adding another one.
    private const string Registry = "https://napr.gov.ge", Maps = "https://maps.gov.ge", Customs = "https://www.rs.ge";

    private static readonly ChecklistDef Seen = new("seen", "I have seen the item myself");
    private static readonly ChecklistDef Works = new("works", "I switched it on and it works");
    private static readonly ChecklistDef Reason = new("whyCheap", "I know why it is cheap");
    private static readonly ChecklistDef NoPrepay = new("noPrepay", "I send no money before I see it");

    private static readonly ChecklistDef[] Property =
    [
        new("owner", "The owner in the registry extract is the person who sells", Registry),
        new("mortgage", "No mortgage and no seizure", Registry),
        new("shared", "No other owners, or all of them agree", Registry),
        new("area", "The area is the same as in the extract", Registry),
    ];

    private static readonly ChecklistDef[] Car =
    [
        new("vin", "The VIN on the car and in the papers is the same"),
        new("customs", "Customs is cleared", Customs),
        new("fines", "No fines and no seizure"),
        new("inspection", "A mechanic has seen it and it has a valid inspection"),
        new("mileage", "The mileage fits the condition of the car"),
        Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Flat =
    [
        .. Property,
        new("condition", "I know the condition and what the repair will cost"),
        new("building", "I know the age of the building and the monthly charges"),
        Seen, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Land =
    [
        .. Property,
        new("borders", "The borders on the map are right", Maps),
        new("use", "I know what may be built there", Maps),
        new("access", "It has a road, water and electricity"),
        Seen, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Device =
    [
        new("lock", "It is signed out of the previous owner's account"),
        new("imei", "The IMEI in the phone and on the box is the same, and it is not blocked"),
        new("battery", "I have looked at the battery health"),
        Works, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Wheels =
    [
        new("size", "The size fits the car"),
        new("age", "I have looked at the year of production"),
        new("damage", "No cracks, repairs or bends"),
        new("count", "I know if the price is for one or for the set"),
        NoPrepay,
    ];

    private static readonly ChecklistDef[] Goods =
    [
        Seen,
        new("defects", "I have checked it for defects"),
        new("move", "I know how to move it and what that costs"),
        Reason, NoPrepay,
    ];

    /// <param name="category">The kind, see <see cref="Categories"/>.</param>
    /// <param name="categoryCode">The place in the common tree.</param>
    public static IReadOnlyList<ChecklistDef> For(string category, string? categoryCode) => (category, categoryCode) switch
    {
        (Categories.RealEstate, "land") => Land,
        (Categories.RealEstate, _) => Flat,
        (Categories.Cars, _) => Car,
        (_, "tires" or "rims") => Wheels,
        (Categories.Electronics, "phones" or "tablets" or "smart-watches") => Device,
        (Categories.Electronics, _) => [Works, .. Goods],
        _ => Goods,
    };
}
