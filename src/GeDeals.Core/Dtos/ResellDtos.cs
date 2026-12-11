using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// "Buy to resell" (docs/PLAN_0.8.md, section 4). These are differences between prices. Nothing here is a forecast or a promise.

/// <param name="Total">Ideas of all pages.</param>
/// <param name="ToCheck">The difference is so large that it may be another thing. The customer can answer.</param>
/// <param name="Next">With no idea at all: for how much money there are some.</param>
/// <param name="HistorySince">The day of the first price that we read. Null: none yet.</param>
/// <param name="LookedAt">Goods whose prices in all shops we have read, of <paramref name="ToLookAt"/>.</param>
/// <param name="LookedAllOn">When the others will be read, roughly. Null: we cannot say.</param>
/// <param name="CostsSet">The customer has set costs for goods of shops. Without them the break-even has none.</param>
public sealed record ResellIdeasDto(
    IReadOnlyList<ResellIdeaDto> Ideas, int Total, int Page, int PageSize, IReadOnlyList<ResellIdeaDto> ToCheck, ResellNextDto? Next,
    DateOnly? HistorySince, int LookedAt, int ToLookAt, DateOnly? LookedAllOn, bool CostsSet);

/// <param name="Line">The price to buy at.</param>
/// <param name="Reference">What it is compared with. Never above what another shop asks.</param>
/// <param name="BreakEven">At least so much for one piece, with the costs and the fee of the customer.</param>
/// <param name="Evidence">The reason first, then everything else that we know.</param>
/// <param name="Against">At most three.</param>
/// <param name="Category">Second-hand category of a purchase of this.</param>
/// <param name="SecondHand">Of phones, tablets and smart watches only. A line, never the reference.</param>
/// <param name="Speed">Goes fast or goes slow, when its kind has that verdict (docs/PLAN_0.13.md, section 5.1). Null: no such verdict.</param>
public sealed record ResellIdeaDto(
    ShopLineDto Line, decimal Reference, decimal Difference, decimal DifferencePct, decimal BreakEven,
    IReadOnlyList<ResellEvidence> Evidence, IReadOnlyList<ResellDoubtDto> Against, string Category, bool Tracked, SecondHandDto? SecondHand = null, GoneSpeedDto? Speed = null);

/// <param name="Days">Of PriceOld: since the last look.</param>
public sealed record ResellDoubtDto(ResellDoubt Code, int? Days = null);

/// <summary>What speaks against an idea, the most important first.</summary>
public enum ResellDoubt
{
    /// <summary>The reason is another shop, and a buyer can buy there too.</summary>
    BuyerCanToo,
    /// <summary>The sale is still on, so a buyer can go there too.</summary>
    SaleIsOn,
    /// <summary>We know no other shop that has it.</summary>
    OneShop,
    PriceOld, BestBefore, SizeNotKnown,
    /// <summary>Phones, laptops, TVs: a newer one comes out soon.</summary>
    NewerComes,
    /// <summary>The buyer has the warranty of the shop only with the receipt.</summary>
    Warranty,
    /// <summary>In place of OneShop: another shop has a product with the same facts (brand, model, memory, colour). It may be the same thing.</summary>
    PerhapsElsewhere,
    /// <summary>More than 40% apart: it may be another thing (docs/PLAN_0.9.md, section 4.2). Only in "Spend my budget".</summary>
    FarApart,
    /// <summary>The reason is the own price history of the shop: a buyer can buy it there for this price now too. Only in "Spend my budget".</summary>
    SameShopNow,
    /// <summary>Used ones are offered for less than the selling price of the line. Only in "Spend my budget".</summary>
    UsedBelow,
}

public sealed record ResellNextDto(decimal Money, int Count);

/// <param name="PriceEachGel">For one piece.</param>
/// <param name="CostsGel">For all pieces. Null: worked out from the saved costs of the category.</param>
/// <param name="SellingFeePct">Null: from the saved costs.</param>
/// <param name="HopedPriceGel">For one piece. A number of the customer.</param>
public sealed record ResaleSumInputDto(
    long? ShopProductId, string Category, int Pieces, decimal PriceEachGel, decimal? CostsGel = null, decimal? SellingFeePct = null, decimal? HopedPriceGel = null,
    DateOnly? BuyOn = null, DateOnly? SellBy = null);

/// <param name="BreakEven">Each must bring at least so much.</param>
/// <param name="LeftOver">When each brings the hoped price. Null without one.</param>
/// <param name="Days">From buying to selling.</param>
/// <param name="Costs">Of the saved costs, worked out for these pieces.</param>
/// <param name="NotCounted">Saved costs that this sum leaves out: per m², or only when selling on one site.</param>
/// <param name="ShopsNow">The cheapest first.</param>
/// <param name="Choices">Known prices for the hoped one. None is above what a shop asks now.</param>
public sealed record ResaleSumDto(
    decimal TiedUp, decimal BreakEven, decimal? LeftOver, int? Days, decimal SellingFeePct, IReadOnlyList<ActualCost> Costs, IReadOnlyList<CostItem> NotCounted, bool CostsSet,
    IReadOnlyList<ShopNowDto> ShopsNow, IReadOnlyList<ResellEvidence> Choices);

public sealed record ShopNowDto(string ShopName, decimal Price, DateOnly SeenOn);

/// <param name="Month">The newest month in the numbers: "2026-11". Null without numbers.</param>
public sealed record SeasonsDto(string? Month, IReadOnlyList<SeasonDto> Seasons);

/// <summary>Average of the whole country over many years (Geostat). It describes the past.</summary>
/// <param name="Name">As Geostat writes it. A kind can have several.</param>
/// <param name="Levels">January to December, 100 is the highest.</param>
/// <param name="Lowest">1 to 12.</param>
/// <param name="Pct">From the lowest to the highest.</param>
/// <param name="Clear">False: hardly any season.</param>
public sealed record SeasonDto(string KindCode, string KindName, string Name, IReadOnlyList<int> Levels, int Lowest, int Highest, decimal Pct, int Years, bool Clear);

/// <summary>What used ones of the same model are asked for (docs/PLAN_0.9.md, section 5). Asked prices, never "sold for".</summary>
/// <param name="Count">Private ads of the same model that count.</param>
/// <param name="Needed">Ads needed for a price.</param>
/// <param name="Sources">Sites of the ads.</param>
/// <param name="Low">Lower quartile of the ads. Only when Known, as the others.</param>
/// <param name="Middle">Median of the ads: the price to ask.</param>
/// <param name="High">Upper quartile of the ads.</param>
/// <param name="Price">The careful selling price: the lower quartile less the negotiation.</param>
/// <param name="ShopUsed">Used ones that shops sell with a warranty. A level of its own: never in the numbers above.</param>
public sealed record SecondHandDto(
    SecondHandState State, int Count, int Needed, IReadOnlyList<string> Sources, decimal? Low, decimal? Middle, decimal? High, decimal? Price, decimal NegotiationPct,
    ShopUsedLineDto? ShopUsed);

/// <summary>Known: a price. TooFew: fewer ads than needed. Spread: the middle half spreads over 40% of the median. NotComparable: not a phone, tablet or watch.</summary>
public enum SecondHandState { Known, TooFew, Spread, NotComparable }

/// <param name="From">The cheapest.</param>
/// <param name="Shops">Names, the cheapest first.</param>
public sealed record ShopUsedLineDto(decimal From, int Count, IReadOnlyList<string> Shops);
