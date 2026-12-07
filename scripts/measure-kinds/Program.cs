// Sorts an export of stored goods (export.sql) again as ShopSorter.KindOf does, and compares with the kind they have now (docs/TECHNICAL_SHOPS.md, section 28.3).
// dotnet run -c Release -- items.jsonl [changes.tsv]
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Core.Shops;

Console.OutputEncoding = System.Text.Encoding.UTF8;
// Internal to GeDeals.Core, and the sorter uses them.
var isNot = typeof(ShopKinds).GetMethod("IsNot", BindingFlags.NonPublic | BindingFlags.Static)!;
var originals = typeof(ShopKinds).Assembly.GetType("GeDeals.Core.Shops.ShopText")!.GetMethod("Originals", BindingFlags.NonPublic | BindingFlags.Static)!;
string Top(string code) { var k = ShopKinds.Get(code); while (k.Parent is not null) k = ShopKinds.Get(k.Parent); return k.Code; }

var rows = new List<Row>();
foreach (var line in File.ReadLines(args[0]))
{
    var r = JsonDocument.Parse(line).RootElement;
    string? S(string n) => r.GetProperty(n).ValueKind == JsonValueKind.Null ? null : r.GetProperty(n).GetString();
    decimal? price = r.GetProperty("p").ValueKind == JsonValueKind.Null ? null : r.GetProperty("p").GetDecimal();
    var (read, site, title, list, chosen, kind) = (S("r")!, S("s"), S("t")!, S("l"), S("c"), S("k")!);
    var sells = ShopSites.Find(read)?.Sells; // a shop that the owner added has its own row: not read here
    ShopKindAnswer answer;
    if (site is not null)
        answer = ShopKinds.Judge(read, site, title, list, sells, chosen, price);
    else
    {
        var now = ShopKinds.Get(kind);
        if ((bool)isNot.Invoke(null, [now, originals.Invoke(null, [title]), price])!)
            now = ShopKinds.Get(ShopKinds.Other);
        var finer = ShopKinds.Of(read, null, title, now.Code == ShopKinds.Other ? list : now.Code, sells, price: price);
        answer = new(now.Code == ShopKinds.Other || ShopKinds.WithDescendants(now.Code).Contains(finer.Code) ? finer : now, null);
    }
    rows.Add(new(read, title, price, kind, answer.Kind.Code, answer.SiteKind?.Code));
}

var moved = rows.Where(x => x.New != x.Old).ToList();
Console.WriteLine($"Items {rows.Count}, another kind {moved.Count}, with an overruled kind of the site {rows.Count(x => x.Over is not null)}");
var perSite = rows.GroupBy(x => x.Read).ToDictionary(g => g.Key, g => g.Count());
Console.WriteLine("Sites with at least 100 goods where more than 2% move:");
foreach (var g in moved.GroupBy(x => x.Read).Where(g => perSite[g.Key] >= 100 && g.Count() * 50 > perSite[g.Key]).OrderByDescending(g => (double)g.Count() / perSite[g.Key]))
    Console.WriteLine($"  {g.Key}: {g.Count()} of {perSite[g.Key]} ({100.0 * g.Count() / perSite[g.Key]:0.0}%)");
var perTop = rows.GroupBy(x => Top(x.Old)).ToDictionary(g => g.Key, g => g.Count());
Console.WriteLine("Moves per top group of the kind they have now:");
foreach (var g in moved.GroupBy(x => Top(x.Old)).OrderByDescending(g => g.Count()))
    Console.WriteLine($"  {g.Key}: {g.Count()} of {perTop[g.Key]} ({100.0 * g.Count() / perTop[g.Key]:0.0}%)");
Console.WriteLine("Moves, kind now -> new kind, the largest 20:");
foreach (var g in moved.GroupBy(x => $"{x.Old} -> {x.New}").OrderByDescending(g => g.Count()).Take(20))
    Console.WriteLine($"  {g.Key}: {g.Count()}, e.g. {g.First().Read} \"{g.First().Title}\"");
Console.WriteLine($"Moves into another top group: {moved.Count(x => Top(x.Old) != Top(x.New))}");

// The measured goals of docs/PLAN_0.10.md, section 6.5.
var accessory = new Regex(@"\b(case|cover|hub|adapter)\b|ქეისი", RegexOptions.IgnoreCase);
Console.WriteLine($"Phones with case, cover, hub, adapter or ქეისი: now {rows.Count(x => x.Old == "phones" && accessory.IsMatch(x.Title))}, then {rows.Count(x => x.New == "phones" && accessory.IsMatch(x.Title))}");
Console.WriteLine($"Laptops under 30 ₾: now {rows.Count(x => x.Old == "laptops" && x.Price < 30)}, then {rows.Count(x => x.New == "laptops" && x.Price < 30)}");
var apple = rows.Where(x => x.Price > 300 && Regex.IsMatch(x.Title, "apple watch|airpods", RegexOptions.IgnoreCase) && Regex.IsMatch(x.Title, @"\b(case|band|strap)\b", RegexOptions.IgnoreCase)).ToList();
Console.WriteLine($"Apple Watch or AirPods over 300 ₾ with case, band or strap: {apple.Count}, then " + string.Join(", ", apple.GroupBy(x => x.New).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
var monitors = rows.Where(x => x.Old == "monitors" && x.New != "monitors" && x.Price >= ShopKinds.Get("monitors").DeviceFrom).ToList();
Console.WriteLine($"Monitors at the price of one that leave Monitors: {monitors.Count}, " + string.Join(", ", monitors.GroupBy(x => x.New).Select(g => $"{g.Key} {g.Count()}")));

if (args.Length > 1)
    File.WriteAllLines(args[1], moved.Select(x => $"{x.Old}\t{x.New}\t{x.Over}\t{x.Read}\t{x.Price}\t{x.Title}"));

internal sealed record Row(string Read, string Title, decimal? Price, string Old, string New, string? Over);
