using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// The books (docs/PLAN_0.13.md, section 8): the owner's own numbers, as he typed them. "Result", never "profit". We are not tax advisers.

/// <summary>The sums of a month or a year. Planned purchases are in none of them.</summary>
/// <param name="BoughtGel">Buy prices of the purchases bought in the period.</param>
/// <param name="ItemCostsGel">Their costs: they have no day of their own, so they count in the month of the purchase.</param>
/// <param name="OtherCostsGel">Costs not tied to a thing (money entries) of the period.</param>
/// <param name="SoldGel">Money in: sales of the period.</param>
/// <param name="FeesGel">The selling fee of each sale: its percent of the sale.</param>
/// <param name="CostOfSoldGel">For each sale, pieces sold × (buy price + item costs) / pieces bought.</param>
/// <param name="ResultGel">Money in − fees − cost of what sold − other costs.</param>
/// <param name="MoneyOutGel">Bought + item costs + other costs.</param>
/// <param name="MedianDaysHeld">Sale day − day bought, per piece sold, the middle one. Null: nothing sold.</param>
public sealed record BookSumsDto(
    decimal BoughtGel, decimal ItemCostsGel, decimal OtherCostsGel, decimal SoldGel, decimal FeesGel, decimal CostOfSoldGel, decimal ResultGel, decimal MoneyOutGel,
    int PiecesBought, int PiecesSold, decimal? MedianDaysHeld);

/// <param name="Month">1 to 12. Only months with something in them are listed.</param>
public sealed record BookMonthDto(int Month, BookSumsDto Sums);

/// <summary>A cost not tied to a thing, with its receipts.</summary>
/// <param name="Kind">One of transport, fees, ads, packaging, phone, other.</param>
public sealed record MoneyEntryDto(int Id, DateOnly Day, string Kind, decimal AmountGel, string? Note, IReadOnlyList<ReceiptDto> Receipts);

/// <param name="Kind">One of transport, fees, ads, packaging, phone, other.</param>
/// <param name="Note">At most 80 characters, no phone number.</param>
public sealed record MoneyEntryInputDto(DateOnly Day, string Kind, decimal AmountGel, string? Note);

/// <summary>A file of his own papers. Only its label, size and day: the app never reads inside it.</summary>
/// <param name="FileName">The cleaned name he gave it, only a label.</param>
public sealed record ReceiptDto(int Id, int? FlipId, int? EntryId, string FileName, string ContentType, int SizeBytes, DateTimeOffset AddedAt);

/// <summary>Resell, Books: one year by month.</summary>
/// <param name="Years">Years with something in them, and this year; this year first.</param>
/// <param name="Empty">Nothing bought and no cost ever: the view shows how to start.</param>
/// <param name="Totals">The sums of the months of the year.</param>
/// <param name="PiecesHeld">Pieces bought and not sold on <paramref name="HeldOn"/>.</param>
/// <param name="HeldCostGel">What they cost: their part of buy price and item costs.</param>
/// <param name="HeldOn">Today for this year, else the last day of the year.</param>
/// <param name="Entries">Costs not tied to a thing, of the year, newest first.</param>
public sealed record BooksDto(
    int Year, IReadOnlyList<int> Years, bool Empty, BookSumsDto Totals, IReadOnlyList<BookMonthDto> Months, int PiecesHeld, decimal HeldCostGel, DateOnly HeldOn,
    IReadOnlyList<MoneyEntryDto> Entries, SellerStatus Status);

/// <summary>Sales of one kind of thing or one place, in a year.</summary>
/// <param name="Name">The name of the category, or the place he typed. "Not said" when he typed none.</param>
/// <param name="ResultGel">Money in − fees − cost of what sold. Other costs are not split by kind.</param>
public sealed record BookGroupDto(string Name, decimal SoldGel, decimal ResultGel, int PiecesSold);

/// <summary>The year summary.</summary>
/// <param name="Purchases">Purchases bought in the year.</param>
/// <param name="PurchasesWithoutReceipt">Of them, those with no receipt.</param>
/// <param name="Receipts">Receipts of the year's purchases and costs.</param>
/// <param name="KeepUntilYear">Keep the papers of the year until the end of this year (Tax Code Art. 4, 43, 72: 3 years from the end of the year).</param>
/// <param name="KeepRule">The rule behind it, with where and when it was read.</param>
public sealed record BooksYearDto(
    int Year, bool Empty, BookSumsDto Totals, IReadOnlyList<BookMonthDto> Months, IReadOnlyList<BookGroupDto> ByKind, IReadOnlyList<BookGroupDto> ByWhere,
    int PiecesHeld, decimal HeldCostGel, DateOnly HeldOn, int Purchases, int PurchasesWithoutReceipt, int Receipts, int KeepUntilYear, SellerRuleDto KeepRule);

/// <summary>One official rule, as read on matsne.gov.ge (docs/research/georgia-seller-rules.md).</summary>
/// <param name="Id">G1 to G16 of the research.</param>
/// <param name="Articles">"Tax Code Art. 165(1)".</param>
/// <param name="Link">Where it was read: the web page or the PDF of the code.</param>
/// <param name="ReadIn">"the Georgian PDF of the Tax Code" or "the matsne web page".</param>
/// <param name="Checked">The day it was read.</param>
/// <param name="Stale">Read over a year ago: check it again.</param>
public sealed record SellerRuleDto(string Id, string Topic, string Rule, string Articles, string Link, string ReadIn, DateOnly Checked, bool Stale);

/// <summary>One note of the limits.</summary>
/// <param name="Code">vat, micro, small (shown when near), business and filing (always, folded).</param>
/// <param name="Warn">Near the limit: from 90% of it.</param>
/// <param name="SalesGel">His sales that the note counts (12 months in a row for VAT, this calendar year for the others). Null for the folded notes.</param>
/// <param name="LimitGel">The official limit. Null for the folded notes.</param>
/// <param name="Rules">Ids of the rules it rests on, each in <see cref="LimitsDto.Rules"/>.</param>
public sealed record LimitNoteDto(string Code, bool Warn, bool Folded, decimal? SalesGel, decimal? LimitGel, IReadOnlyList<string> Rules);

/// <summary>Limits that matter to one person selling goods in Georgia. Only rules read on official pages, with their day. We are not tax advisers.</summary>
/// <param name="SalesLast12Gel">His sales, as typed, from <paramref name="Last12From"/> to today.</param>
/// <param name="SalesThisYearGel">His sales of this calendar year.</param>
/// <param name="Notes">The notes that apply now, and the two folded ones.</param>
/// <param name="Rules">Every rule of the research, also those no note uses.</param>
public sealed record LimitsDto(
    SellerStatus Status, DateOnly Today, decimal SalesLast12Gel, DateOnly Last12From, decimal SalesThisYearGel, IReadOnlyList<LimitNoteDto> Notes, IReadOnlyList<SellerRuleDto> Rules);

public sealed record BooksStatusInputDto(SellerStatus Status);
