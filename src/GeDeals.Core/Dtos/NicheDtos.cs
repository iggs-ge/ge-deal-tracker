using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// Niches of "Buy to resell" (docs/PLAN_MARKET.md, section 8). Signs from prices and stock. We do not see sales, so nothing here is a forecast or a promise.

/// <summary>
/// G, F, O, N, A, U, W and R of docs/PLAN_MARKET.md, section 8.2, and I of docs/PLAN_0.11.md, section 8.3 (FromUsa: cheaper to bring from the USA).
/// OtherShops, StockFalls, AdsGo, UsedKeeps and FromUsa are the strong ones; FromUsa is never met with "Careful".
/// </summary>
public enum NicheSignCode { OtherShops, FewSellers, SoldOut, StockFalls, AdsGo, UsedKeeps, Season, LowestRises, FromUsa }

/// <summary>One sign of a niche, with the numbers behind it. Only signs that are met, or that can be judged later, are kept.</summary>
/// <param name="Met">False: its days are not over (<paramref name="From"/>), or only <paramref name="MetCareful"/> is true.</param>
/// <param name="MetCareful">With the risk "Careful": OtherShops counts only goods with a barcode or a code of the maker. The others: as <paramref name="Met"/>.</param>
/// <param name="Count">FromUsa: goods that are ideas from the USA. OtherShops: goods whose next shop asks clearly more. FewSellers: sellers with it in stock. SoldOut: goods sold out in at least 2 shops. StockFalls: goods with fewer pieces. UsedKeeps: used prices. Season: 0.</param>
/// <param name="Of">FromUsa: goods with a US offer paired with them. OtherShops: goods that at least 2 shops sell now. FewSellers: sellers of the kind that we read. SoldOut: goods in at least 3 shops. StockFalls: goods with a number of pieces. UsedKeeps: sellers of them.</param>
/// <param name="Amount">FromUsa: null, nothing worked out from US prices is stored (docs/PLAN_0.11.md, section 6.3). OtherShops: the middle difference in GEL. StockFalls: pieces fewer. UsedKeeps: the middle used price.</param>
/// <param name="Percent">SoldOut, StockFalls: of the pieces at the first look. UsedKeeps: the middle used price of the cheapest new one. Season: how much higher it was.</param>
/// <param name="Days">StockFalls, SoldOut: the days that are looked at. Season: until the month in which it was higher.</param>
/// <param name="From">From this day on the sign can be judged. Null: it can now.</param>
/// <param name="Sources">Names of shops, or of the numbers of Geostat. FromUsa: none; the page asks the US offers live, with their age.</param>
/// <param name="Goods">Products behind it, at most 20.</param>
public sealed record NicheSign(
    NicheSignCode Code, bool Met, bool MetCareful, int Count, int Of, decimal? Amount, decimal? Percent, int? Days, DateOnly? From,
    IReadOnlyList<string> Sources, IReadOnlyList<long> Goods);

/// <summary>What speaks against a niche, the heaviest first.</summary>
public enum NicheDoubt
{
    /// <summary>The difference is between shops, and a buyer can go to the cheap shop too.</summary>
    BuyerCanToo,
    /// <summary>Most of its goods cost the same within 3% in at least 4 shops.</summary>
    SameEverywhere,
    /// <summary>The best difference is under 30 GEL.</summary>
    SmallDifference,
    BestBefore,
    /// <summary>Needs a car or a van.</summary>
    Large,
    NewerComes,
    /// <summary>Perfume, sneakers, headphones and watches of known brands.</summary>
    OftenCopied,
    Warranty,
    /// <summary>Wine, spirits and medical devices need a permit or papers.</summary>
    Permit,
    /// <summary>Its signs stand on fewer than 5 goods.</summary>
    FewGoods,
    /// <summary>All of it is cheap at one shop.</summary>
    OneSeller,
}

/// <summary>A thing of the niche that can be bought today for a price that leaves something (the rules of docs/PLAN_0.8.md, section 4.2).</summary>
/// <param name="Reference">What it is compared with: another shop, our own history, or pricechek.ge.</param>
/// <param name="LeftOver">Sold for the reference, with the costs and the fee of the customer.</param>
/// <param name="LeavesNothing">Sold for less than this, it loses money.</param>
/// <param name="Day">For our own history: the first day of the higher price. For another shop: the day it was seen.</param>
/// <param name="Until">For our own history: the last day of the higher price.</param>
public sealed record NicheIdea(long ProductId, string Title, string Shop, decimal Price, decimal Reference, ResellReason Reason, string? ReferenceShop, decimal LeftOver, decimal LeavesNothing,
    DateOnly? Day = null, DateOnly? Until = null);

/// <param name="Link">The search of the site with the words, or its start page. The app never opens it.</param>
/// <param name="Reason">Why we do not read it: forbidden, refused, consent, personal, programs, others, noList or rulesNotRead.</param>
public sealed record NicheLinkDto(string Host, string? Reason, string Link);

/// <param name="Key">"construction-sets|brand=lego|theme=technic", "phones|brand=apple|model=iphone 15|used".</param>
/// <param name="Brand">As most of its goods write it. Null: all brands.</param>
/// <param name="Facts">Code of a fact to its value, as /finds takes it: f.theme=Technic.</param>
/// <param name="Goods">Current goods.</param>
/// <param name="Begin">To begin with: the cheapest three that leave something, or one when three cost more than the money. Null: none, or none within the money.</param>
/// <param name="BeginCount">How many goods <paramref name="Begin"/> buys.</param>
/// <param name="LeftOver">Of the first idea, sold for its reference.</param>
/// <param name="LeavesNothing">Of the first idea.</param>
/// <param name="MostToPay">For the thing of <paramref name="LowestProductId"/>: what is left after the fee and the costs when it is sold for <paramref name="Lowest"/>. Null: we cannot say.</param>
/// <param name="Lowest">The cheapest current price of that thing at another seller. Never a "from" price or a converted one.</param>
/// <param name="Ideas">All that leave something, the cheapest first. In the list only the first three.</param>
/// <param name="Links">Sellers that we do not read, to search there by hand.</param>
/// <param name="EarlyUntil">From this day on a sign that waits can be judged.</param>
/// <param name="Speed">Goes fast or goes slow, when its kind has that verdict (docs/PLAN_0.13.md, section 5.1).</param>
public sealed record NicheDto(
    string Key, string Name, string KindCode, ShopCondition Condition, string? Brand, IReadOnlyDictionary<string, string> Facts, int Goods, int Sellers,
    IReadOnlyList<NicheSign> Signs, IReadOnlyList<NicheDoubt> Against, decimal? Begin, int BeginCount, decimal? LeftOver, decimal? LeavesNothing,
    decimal? MostToPay, decimal? Lowest, long? LowestProductId, IReadOnlyList<NicheIdea> Ideas, IReadOnlyList<NicheLinkDto> Links,
    bool Followed, bool Hidden, DateOnly? EarlyUntil, DateOnly FirstShownOn, DateOnly CalculatedOn, GoneSpeedDto? Speed = null);

/// <param name="WithNormal">Would be shown with the risk "Normal" too.</param>
/// <param name="WithOpen">Would be shown with the risk "Open" too.</param>
/// <param name="Money">The least money with which more could begin. Null: none.</param>
/// <param name="WithMoney">So many more could begin with <paramref name="Money"/>.</param>
public sealed record NicheMoreDto(int WithNormal, int WithOpen, decimal? Money, int WithMoney);

/// <param name="Begin">"You can begin": something can be bought today for a price that leaves something.</param>
/// <param name="Watch">"Worth watching": enough signs, and nothing to buy today.</param>
/// <param name="Early">"Too early to say": a sign waits for its days.</param>
/// <param name="EarlyFrom">The first day on which one of them can be judged.</param>
/// <param name="Hidden">Hidden by the customer.</param>
/// <param name="CalculatedOn">Null: never calculated yet.</param>
public sealed record NichesDto(
    IReadOnlyList<NicheDto> Begin, IReadOnlyList<NicheDto> Watch, IReadOnlyList<NicheDto> Early, DateOnly? EarlyFrom, NicheMoreDto More, int Hidden, DateOnly? CalculatedOn,
    NicheChoices Choices);
