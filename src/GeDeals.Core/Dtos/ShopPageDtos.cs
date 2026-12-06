using System.Text.Json.Nodes;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// "Save this page" for a shop (docs/TECHNICAL_SHOPS.md, section 11.2). Only the extension sends this, and nothing in it is trusted.

/// <param name="Url">Of the page, without the part after #.</param>
/// <param name="Store">False: only the answer, nothing is stored.</param>
/// <param name="Items">Standard data of the page (JSON-LD), only its named fields.</param>
/// <param name="Meta">Price tags of OpenGraph by their name: "product:price:amount".</param>
/// <param name="Shown">Amounts in GEL that stand visibly on the page.</param>
/// <param name="KindCode">What the customer chose. Null: not asked yet.</param>
/// <param name="PriceFor">What the customer chose. Null: not asked yet.</param>
/// <param name="RulesSeen">For a new shop: the customer looked at its rules, and they do not forbid it.</param>
/// <param name="Track">Follow it in "My list". Only with <paramref name="Store"/>.</param>
public sealed record ShopPageInputDto(
    string Url, bool Store, IReadOnlyList<JsonObject> Items, IReadOnlyDictionary<string, string> Meta, IReadOnlyList<ShopShownDto> Shown,
    string? KindCode, PriceFor? PriceFor, bool RulesSeen, bool Track = false);

/// <param name="Monthly">A rate of an instalment, never a price.</param>
/// <param name="CrossedOut">A line goes through it: an old price.</param>
/// <param name="LetterSize">Height of its letters in pixels. The price of the product has the largest ones.</param>
public sealed record ShopShownDto(decimal Amount, bool Monthly, bool CrossedOut, decimal LetterSize);

/// <param name="Stored">False: this is what would be stored.</param>
/// <param name="NewShop">Nothing of this shop is known, so its rules must be looked at.</param>
/// <param name="PrivateUse">Its rules allow only the own shopping of the customer.</param>
/// <param name="Name">In English, made of facts.</param>
/// <param name="Title">As on the site.</param>
/// <param name="KindCode">A guess, until the customer has chosen.</param>
/// <param name="PriceFor">Null: it must be asked, because such goods have their price for a piece, a square metre or a package.</param>
/// <param name="ProductId">Its page in the app. Null: there is none yet.</param>
public sealed record ShopPageDto(
    bool Stored, string ShopName, bool NewShop, bool PrivateUse, string Name, string Title, string? Brand, string? Barcode, string? MakerCode,
    decimal? SizeAmount, string? SizeUnit, decimal Price, PriceFor? PriceFor, string KindCode, string KindName, long? ProductId);
