using GeDeals.Core.Model;

namespace GeDeals.Core.Catalog;

/// <param name="Url">An official page a person opens and reads. The app never calls it.</param>
public sealed record ChecklistDef(string Code, string LabelKa, string LabelEn, string? Url = null);

/// <summary>What to look at before paying. General advice, no claim about one item. Add a point here; ticks are stored by code.</summary>
public static class Checklists
{
    // Pages named by the user. Check that a link opens before adding another one.
    private const string Registry = "https://napr.gov.ge", Maps = "https://maps.gov.ge", Customs = "https://www.rs.ge";

    private static readonly ChecklistDef Seen = new("seen", "ნივთი თვითონ ვნახე", "I have seen the item myself");
    private static readonly ChecklistDef Works = new("works", "ჩავრთე და მუშაობს", "I switched it on and it works");
    private static readonly ChecklistDef Reason = new("whyCheap", "ვიცი, რატომ არის იაფი", "I know why it is cheap");
    private static readonly ChecklistDef NoPrepay = new("noPrepay", "ნახვამდე ფულს არ ვრიცხავ", "I send no money before I see it");

    private static readonly ChecklistDef[] Property =
    [
        new("owner", "ამონაწერში მესაკუთრე ის არის, ვინც ყიდის", "The owner in the registry extract is the person who sells", Registry),
        new("mortgage", "იპოთეკა და ყადაღა არ არის", "No mortgage and no seizure", Registry),
        new("shared", "სხვა თანამესაკუთრე არ არის, ან ყველა თანახმაა", "No other owners, or all of them agree", Registry),
        new("area", "ფართი ემთხვევა ამონაწერს", "The area is the same as in the extract", Registry),
    ];

    private static readonly ChecklistDef[] Car =
    [
        new("vin", "VIN კოდი მანქანაზე და საბუთებში ერთნაირია", "The VIN on the car and in the papers is the same"),
        new("customs", "განბაჟება შემოწმებულია", "Customs clearance is checked", Customs),
        new("fines", "ჯარიმა და ყადაღა არ არის", "No fines and no seizure"),
        new("inspection", "ხელოსანმა ნახა, ტექდათვალიერება აქვს", "A mechanic has seen it and it has a valid inspection"),
        new("mileage", "გარბენი ჰგავს მანქანის მდგომარეობას", "The mileage fits the condition of the car"),
        Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Flat =
    [
        .. Property,
        new("condition", "რემონტის მდგომარეობა და ღირებულება ვიცი", "I know the condition and what the repair will cost"),
        new("building", "შენობის ასაკი და გადასახადები ვიცი", "I know the age of the building and the monthly charges"),
        Seen, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Land =
    [
        .. Property,
        new("borders", "საზღვრები რუკაზე სწორია", "The borders on the map are right", Maps),
        new("use", "ვიცი, რისი აშენება შეიძლება", "I know what may be built there", Maps),
        new("access", "გზა, წყალი და დენი აქვს", "It has a road, water and electricity"),
        Seen, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Device =
    [
        new("lock", "წინა მფლობელის ანგარიშიდან გამოსულია", "It is signed out of the previous owner's account"),
        new("imei", "IMEI ემთხვევა და დაბლოკილი არ არის", "The IMEI is the same and not blocked"),
        new("battery", "ელემენტის მდგომარეობა ვნახე", "I have looked at the battery health"),
        Works, Reason, NoPrepay,
    ];

    private static readonly ChecklistDef[] Wheels =
    [
        new("size", "ზომა ჩემს მანქანას ერგება", "The size fits the car"),
        new("age", "წარმოების წელი ვნახე", "I have looked at the year of production"),
        new("damage", "ბზარი, ნაკერი და გაღუნვა არ აქვს", "No cracks, repairs or bends"),
        new("count", "ვიცი, ფასი ერთის არის თუ კომპლექტის", "I know if the price is for one or for the set"),
        NoPrepay,
    ];

    private static readonly ChecklistDef[] Goods =
    [
        Seen,
        new("defects", "ნაკლი შევამოწმე", "I have checked it for defects"),
        new("move", "ვიცი, როგორ წავიღო და რა დაჯდება", "I know how to move it and what that costs"),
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
