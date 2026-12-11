namespace GeDeals.Core.Dtos;

// "Help me sell" (docs/PLAN_0.13.md, section 9): an asking price between break-even and what others ask, the ad text, and the sites to post on.
// A suggestion, not a forecast. The app never posts and never logs in to a site.

public enum SellCondition { NewSealed, NewOpened, UsedLikeNew, UsedWorn }

public enum SellWarranty { None, Shop, Maker }

/// <summary>Other: no city in the text.</summary>
public enum SellCity { Tbilisi, Batumi, Kutaisi, Rustavi, Zugdidi, Gori, Other }

/// <summary>Where the top of the range comes from. None: no current shop price and no used price, so there is no range.</summary>
public enum SellBasis { Shop, Used, None }

/// <summary>His choices, saved on the purchase (<c>flips.sell_facts</c>) so that the next visit starts where he left.</summary>
/// <param name="WarrantyUntil">"2027-05". Only with a warranty.</param>
/// <param name="Included">Codes of <see cref="SellDto.IncludedChoices"/>.</param>
/// <param name="CanTalk">The price can be talked over.</param>
/// <param name="Georgian">Also the text in Georgian.</param>
/// <param name="Note">His own words, at most 200 characters. Phone numbers are taken out.</param>
public sealed record SellFactsDto(
    SellCondition Condition, bool WithBox, SellWarranty Warranty, string? WarrantyUntil, IReadOnlyList<string> Included, SellCity City, bool CanTalk, bool Georgian,
    string? Note);

/// <summary>The cheapest like-for-like new price at a shop whose prices count.</summary>
/// <param name="Current">Seen at most 7 days ago. False: shown with its age, used for nothing.</param>
public sealed record SellShopDto(decimal Price, string ShopName, DateTimeOffset SeenAt, bool Current);

/// <param name="Top">A current shop price for a new one; the used price for a used one, else the shop price. Null: none.</param>
/// <param name="Bottom">The break-even rounded up to a whole lari.</param>
/// <param name="Start">The price to ask first: the top. Null without a range.</param>
/// <param name="Below">The top is below what he needs: no range.</param>
/// <param name="FirstOfferPct">Buyers often offer about so much less (settings).</param>
/// <param name="Used">The second-hand price of My purchases (the same rule and the same number). Null: no product of shops.</param>
/// <param name="UsedFrom">First day one of the counted ads was seen. Null: no ads.</param>
/// <param name="UsedTo">Last day one of them was seen.</param>
/// <param name="BreakEven">Each piece must bring at least so much: (buy price + costs) / pieces / (1 − fee).</param>
/// <param name="BuyPriceGel">For all pieces, as typed.</param>
/// <param name="CostsGel">Costs of the purchase, all pieces.</param>
/// <param name="Hoped">His own number for one piece.</param>
public sealed record SellPriceDto(
    decimal? Top, decimal Bottom, decimal? Start, SellBasis Basis, bool Below, decimal FirstOfferPct, SellShopDto? Shop, SecondHandDto? Used, DateOnly? UsedFrom,
    DateOnly? UsedTo, decimal BreakEven, decimal BuyPriceGel, decimal CostsGel, decimal SellingFeePct, int Pieces, decimal? Hoped);

/// <param name="Ka">Null: he did not ask for Georgian.</param>
/// <param name="Price">The price in the text: the start, else his hoped price. Null: no price line.</param>
/// <param name="RemovedPhone">A phone number was taken out of his note.</param>
public sealed record SellTextDto(string En, string? Ka, decimal? Price, bool RemovedPhone);

/// <summary>A Georgian second-hand site for the place of the purchase.</summary>
/// <param name="Url">The home page of the site.</param>
/// <param name="Ads">Ads of the place we saw there, at any time.</param>
/// <param name="LastSeen">The newest look at one of them. Null: none seen.</param>
/// <param name="CanRead">False: the site is off or blocks us now, so its numbers stand still.</param>
public sealed record SellSiteDto(string Code, string Name, string Url, int Ads, DateTimeOffset? LastSeen, bool CanRead);

/// <param name="Name">The name in the ad: brand, model and memory or size when the product is known, else his title.</param>
/// <param name="Place">The place of the category tree the sites are for ("Computers").</param>
/// <param name="IncludedChoices">Codes for the chips of "Included", by kind.</param>
/// <param name="Boxed">Packed goods: the choice of the box and its sentence. False for cars, car parts and real estate.</param>
public sealed record SellDto(
    int FlipId, string Title, string Name, string Place, int PiecesLeft, SellFactsDto Facts, IReadOnlyList<string> IncludedChoices, bool Boxed, SellPriceDto Price, SellTextDto Text,
    IReadOnlyList<SellSiteDto> Sites);
