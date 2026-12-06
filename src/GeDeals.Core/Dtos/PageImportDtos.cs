using System.Text.Json.Nodes;

namespace GeDeals.Core.Dtos;

// "Save this page" (docs/TECHNICAL.md, section 4.15). Only the extension sends these, and nothing in them is trusted.

/// <param name="Url">Of the page, without the part after #. Says which site it is and whether the page was sorted by price. Never stored or logged.</param>
/// <param name="Store">False: only the answer, nothing is stored.</param>
/// <param name="PricePage">The customer sorted or filtered the page by price or discount. Null: not asked yet, or the app saw it by itself.</param>
/// <param name="Items">In the order of the page.</param>
public sealed record PageImportInputDto(string Url, bool Store, bool? PricePage, IReadOnlyList<PageImportItemDto> Items);

/// <param name="Shown">The amounts on the visible card.</param>
/// <param name="Data">The object inside the page for this listing. Null: the page has none, or the site has none.</param>
/// <param name="Facts">Only for a site without such data: what the card says.</param>
public sealed record PageImportItemDto(string Id, IReadOnlyList<PageImportAmountDto> Shown, JsonObject? Data, PageImportFactsDto? Facts);

/// <param name="Amount">Null: there is an amount, but it can be read in two ways.</param>
/// <param name="Per">Null: for the whole thing.</param>
public sealed record PageImportAmountDto(decimal? Amount, string Currency, PageImportPer? Per);
public enum PageImportPer { M2, Time }

public sealed record PageImportFactsDto(
    string? Title, int? Year, int? Mileage, decimal? Engine, string? Fuel, string? Gearbox, bool? CustomsCleared, bool? RightHandDrive);

/// <param name="Stored">False: this is what would be stored.</param>
/// <param name="Skipped">How many were left out, by reason: reload, noPrice, severalPrices, unclearPrice, rate, notForSale, unknownModel, otherLanguage, unreadable.</param>
/// <param name="PricePage">As the customer said, or true when the app saw it.</param>
/// <param name="PricePageDetected">The app saw that the page was sorted or filtered by price, so the customer is not asked.</param>
public sealed record PageImportDto(
    string SourceCode, bool Stored, IReadOnlyList<PageImportListingDto> Listings, IReadOnlyDictionary<string, int> Skipped, bool? PricePage, bool PricePageDetected);

/// <param name="Id">Its page in the app. Null: not stored.</param>
/// <param name="Name">In English, see <see cref="Catalog.ListingName"/>.</param>
/// <param name="Title">As on the site.</param>
/// <param name="OldPrice">Only when it changed. Null then: it had no price.</param>
/// <param name="Counts">As it is stored now. See <see cref="PageImportCountDto"/>.</param>
public sealed record PageImportListingDto(
    long? Id, string ExternalId, string Name, string Title, decimal Price, string Currency, PageImportState State, decimal? OldPrice, string? OldCurrency, PageImportCountDto Counts);
public enum PageImportState { New, Changed, Unchanged }

/// <param name="Counts">Its price is one of those that make the normal price.</param>
/// <param name="SavedAt">Because the user saved it then as "not sorted by price". Null: the app read it, or it was never in such a list.</param>
public sealed record PageImportCountDto(string ExternalId, bool Counts, DateTimeOffset? SavedAt);

/// <summary>"I answered wrong": these saves do not count for the normal price any more.</summary>
/// <param name="Url">Says which site it is.</param>
public sealed record PageImportTakeBackDto(string Url, IReadOnlyList<PageImportTakeBackItemDto> Items);

/// <param name="SavedAt">Only this save. When the listing was seen again since then, nothing changes.</param>
public sealed record PageImportTakeBackItemDto(string Id, DateTimeOffset SavedAt);
