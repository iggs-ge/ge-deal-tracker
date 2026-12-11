using System.Globalization;
using System.Text;
using GeDeals.Core.Entities;

namespace GeDeals.Valuation.Books;

/// <summary>
/// The lines of one year as CSV (docs/PLAN_0.13.md, section 8.2): UTF-8 with a BOM so Excel reads Georgian, commas, one row per line. Only his own numbers: there
/// are no buyer or seller names to export, and a receipt is only counted, never put in.
/// </summary>
public static class BookCsv
{
    public const string Header = "date,type,thing,kind,pieces,amount_gel,where,receipts";

    /// <summary>The names of the kinds of other costs, as the web shows them.</summary>
    public static readonly IReadOnlyDictionary<string, string> KindNames = new Dictionary<string, string>
    {
        [MoneyKinds.Transport] = "Transport", [MoneyKinds.Fees] = "Fees and commissions", [MoneyKinds.Ads] = "Ads", [MoneyKinds.Packaging] = "Packaging",
        [MoneyKinds.Phone] = "Phone and internet", [MoneyKinds.Other] = "Other",
    };

    private static readonly string[] Order = ["purchase", "item cost", "other cost", "sale", "fee"];

    public static byte[] Write(IReadOnlyCollection<Flip> flips, IReadOnlyCollection<MoneyEntry> entries, IReadOnlyCollection<Receipt> receipts, int year, Func<string, string> categoryName)
    {
        var rows = new List<(DateOnly Day, string Type, string[] Cells)>();
        void Add(DateOnly day, string type, string thing, string kind, int? pieces, decimal amount, string? where, int? count) =>
            rows.Add((day, type, [day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), type, thing, kind, pieces?.ToString(CultureInfo.InvariantCulture) ?? "",
                MarketMath.Round(amount).ToString("0.00", CultureInfo.InvariantCulture), where ?? "", count?.ToString(CultureInfo.InvariantCulture) ?? ""]));

        foreach (var flip in flips.Where(f => !f.Planned))
        {
            var kind = categoryName(flip.Category);
            if (flip.BoughtAt.Year == year)
            {
                Add(flip.BoughtAt, "purchase", flip.Title, kind, flip.Pieces, flip.BuyPriceGel, flip.BoughtWhere, receipts.Count(r => r.FlipId == flip.Id));
                foreach (var cost in flip.ActualCosts)
                    Add(flip.BoughtAt, "item cost", $"{flip.Title}: {cost.Name}", kind, null, cost.AmountGel, null, null);
            }
            foreach (var sale in FlipResults.SalesOf(flip).Where(s => s.Day.Year == year))
            {
                Add(sale.Day, "sale", flip.Title, kind, sale.Pieces, sale.AmountGel, sale.Where, null);
                if (flip.SellingFeePct > 0)
                    Add(sale.Day, "fee", flip.Title, kind, null, sale.AmountGel * flip.SellingFeePct / 100, sale.Where, null);
            }
        }
        foreach (var entry in entries.Where(e => e.Day.Year == year))
        {
            var kind = KindNames.GetValueOrDefault(entry.Kind, entry.Kind);
            Add(entry.Day, "other cost", string.IsNullOrWhiteSpace(entry.Note) ? kind : entry.Note, kind, null, entry.AmountGel, null, receipts.Count(r => r.EntryId == entry.Id));
        }

        var text = new StringBuilder(Header).Append("\r\n");
        // Stable: lines of one day keep the order in which they were made, purchase before its costs, sale before its fee.
        foreach (var row in rows.OrderBy(r => r.Day).ThenBy(r => Array.IndexOf(Order, r.Type)))
            text.AppendJoin(',', row.Cells.Select(Cell)).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>A text that a spreadsheet would run as a formula starts with an apostrophe; commas, quotes and line breaks are quoted.</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}
