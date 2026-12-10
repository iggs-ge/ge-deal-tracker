using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Core.Dtos;

// New goods in shops (docs/TECHNICAL_SHOPS.md, section 14). Days are Tbilisi days, all prices are in lari.

/// <param name="NewYear">It is time for it: 1 December to 31 January.</param>
public sealed record ShopsDto(IReadOnlyList<ShopKindDto> Kinds, IReadOnlyList<ShopDto> Shops, ShopReadingDto Reading, bool NewYear);

/// <param name="Unit">In which it is compared: l, kg, piece or m2.</param>
/// <param name="NewYear">tree, table, presents or warm.</param>
/// <param name="NoReader">No shop lets a program read this. Prices can be typed.</param>
/// <param name="PriceCount">Current prices, with everything below it.</param>
public sealed record ShopKindDto(
    string Code, string Name, string? Parent, string? Unit, ShopSizeType? Sized, string? NewYear, bool NoReader, int PriceCount);

/// <param name="SourceCode">Its own site, when that one is read.</param>
/// <param name="SeenOn">The newest look at any of its prices.</param>
public sealed record ShopDto(string Code, string Name, string? Url, bool PrivateUse, string? SourceCode, int PriceCount, DateOnly? SeenOn);

/// <param name="On">False: the app was started without reading any site.</param>
/// <param name="FirstDay">Of the first price that we read. Null: none yet.</param>
/// <param name="JudgeFrom">From this day on a price that falls can be judged.</param>
/// <param name="ShowDates">The sentence about these days is still news.</param>
/// <param name="Running">The site that is read now.</param>
public sealed record ShopReadingDto(bool On, DateOnly? FirstDay, DateOnly? JudgeFrom, bool ShowDates, string? Running);

/// <param name="Blocks">In the order of the settings. Without those that are switched off, and without New Year, "worth a look" and "ends soon" when they have nothing to show.</param>
/// <param name="Filtered">The settings hide something.</param>
public sealed record ShopHomeDto(IReadOnlyList<ShopHomeBlockDto> Blocks, ShopReadingDto Reading, bool Filtered, bool HintClosed);

/// <param name="Code">One of ShopSettings. The web app fills "secondHand" and "search" itself.</param>
/// <param name="Value">Of "search" the name of the saved search, of "kind" its code, of "ideas" the most money in GEL.</param>
/// <param name="Rows">At most so many of the following.</param>
/// <param name="Lines">Of worthALook, endsSoon and kind.</param>
/// <param name="Targets">Of myList and cheaper.</param>
/// <param name="Ideas">Of ideas.</param>
/// <param name="Flips">Of toSell.</param>
public sealed record ShopHomeBlockDto(
    string Code, string? Value, int Rows, int Total, IReadOnlyList<ShopLineDto> Lines, IReadOnlyList<ShopTargetDto> Targets, ShopNewYearDto? NewYear,
    IReadOnlyList<ResellIdeaDto> Ideas, IReadOnlyList<FlipDto> Flips);

/// <param name="ValidOn">31 December of this season.</param>
/// <param name="FirstPart">tree, later table.</param>
public sealed record ShopNewYearDto(bool Shown, DateOnly ValidOn, string FirstPart, IReadOnlyList<ShopPartDto> Parts);

/// <param name="Code">tree, table, presents or warm.</param>
/// <param name="Kinds">With the number of their prices that belong to this part.</param>
public sealed record ShopPartDto(string Code, int PriceCount, IReadOnlyList<ShopKindDto> Kinds);

/// <param name="Kind">Null: prices of all kinds.</param>
/// <param name="Total">Lines of all pages.</param>
/// <param name="PriceCount">Current prices in these lines.</param>
/// <param name="NoSizeCount">Lines without a price per unit. They stand below the others.</param>
/// <param name="OldCount">Lines without a current price.</param>
/// <param name="WithoutKnownSizes">Not shown, because a size was asked for and nobody knows theirs.</param>
/// <param name="HiddenByMine">Not shown, because of "What I want to see".</param>
/// <param name="Valid">Null when no offer here names a last day.</param>
/// <param name="Planned">When the first prices of this kind are expected. Null: they are there, or we cannot say.</param>
/// <param name="Cut">Lists of this kind that we do not read to their end.</param>
public sealed record ShopPricesDto(
    ShopKindDto? Kind, int Total, int PriceCount, int ShopCount, DateOnly? LastSeenOn, IReadOnlyList<ShopLineDto> Lines, int Page, int PageSize,
    int NoSizeCount, int OldCount, int WithoutKnownSizes, int HiddenByMine, ShopValidDto? Valid,
    IReadOnlyList<ShopOptionDto> Shops, IReadOnlyList<ShopOptionDto> Brands, IReadOnlyList<ShopOptionDto> Sizes, ShopPlannedDto? Planned, IReadOnlyList<ShopCutDto> Cut);

/// <summary>One product, or one model with all its colours, with its cheapest price under the filters.</summary>
/// <param name="Name">Made of facts, in English.</param>
/// <param name="Title">On the site, or with <paramref name="OwnWords"/> what the customer wrote.</param>
/// <param name="ModelKey">To list its colours. Null when there is one.</param>
/// <param name="Colours">How many products this line stands for.</param>
/// <param name="ShopCount">With a current price.</param>
/// <param name="DifferencePct">From the cheapest shop to the next one. Null when nothing can be said about selling it on.</param>
/// <param name="PriceFrom">The price of the cheapest of several variants.</param>
/// <param name="Asked">What the shop asks, when that is in <paramref name="AskedIn"/> and not in GEL.</param>
/// <param name="SizeSure">The shop says that the size that was asked for is there. False: it has the size in its list, and does not say more. Null: no size was asked for.</param>
/// <param name="ListingId">A private ad. Then <paramref name="ProductId"/> is 0, and the shop is the board.</param>
public sealed record ShopLineDto(
    long ProductId, string Name, string Title, bool OwnWords, string Kind, string KindName, string? Brand, decimal? SizeAmount, string? SizeUnit, ShopAudience? ForWhom, string? ModelKey, int Colours,
    ShopSection Section, ShopPriceDto Price, int ShopCount, decimal? DifferencePct, ShopCondition Condition, IReadOnlyList<FindFactDto> Facts,
    bool PriceFrom, decimal? Asked, string? AskedIn, bool? SizeSure, long? ListingId);

/// <param name="Code">Of shop-facts.json.</param>
/// <param name="Value">For the address.</param>
/// <param name="Text">"256 GB".</param>
public sealed record FindFactDto(string Code, string Name, string Value, string Text);

/// <summary>One price, the same on every screen.</summary>
/// <param name="ShopSaysOld">The shop says that it was so much.</param>
/// <param name="EarlierOnPricechek">pricechek.ge saw this price before. Never mixed with the claim of a shop.</param>
/// <param name="CheckSize">So cheap per unit that its size is probably wrong.</param>
/// <param name="SavedOn">The customer saved it from a page on this day. The app does not look again.</param>
/// <param name="Verdict">Null when the price is not current.</param>
/// <param name="GoneOn">Since this day we know that the site does not offer it any more.</param>
/// <param name="Answer">What the customer said to "Check it first" at this price. Null: nothing yet.</param>
/// <param name="OtherSites">Other places that name a price of this shop, on the product page.</param>
/// <param name="PriceFrom">The cheapest of its variants. Others cost more.</param>
/// <param name="Asked">In the money of the shop, when that is not lari.</param>
/// <param name="StockCount">Pieces, when the shop says it.</param>
/// <param name="Condition">Of this price. Different conditions are never compared.</param>
/// <param name="OldNotShown">The shop names an old price that is more than 5 times this one, so it is not shown and is no discount.</param>
/// <param name="SeenAt">When we last saw it on its page: the age of the price ("seen 3 minutes ago"). Null: not known.</param>
/// <param name="Title">The shop's own title of this price (docs/PLAN_0.10.md, section 9.3). Null on lines that are no prices of a shop.</param>
public sealed record ShopPriceDto(
    long ItemId, string ShopCode, string ShopName, bool PrivateUse, decimal Price, PriceFor PriceFor, decimal? UnitPrice, string? Unit, bool CheckSize,
    decimal? ShopSaysOld, decimal? EarlierOnPricechek, DateOnly? OfferFrom, DateOnly? OfferUntil, DateOnly SeenOn, DateOnly? SavedOn,
    bool Current, ShopState State, ShopPlace Place, ShopStock Stock, IReadOnlyList<ShopItemSize> Sizes, ShopVerdict? Verdict, IReadOnlyList<ShopFact> Facts,
    string? Url, ShopLinkTo LinkTo, DateOnly? GoneOn, ShopAnswer? Answer, IReadOnlyList<ShopOtherSiteDto> OtherSites,
    bool PriceFrom = false, decimal? Asked = null, string? AskedIn = null, int? StockCount = null, ShopCondition Condition = ShopCondition.New, bool OldNotShown = false, DateTimeOffset? SeenAt = null,
    string? Title = null);

/// <summary>Right: I looked, it is right. Other: it is something else.</summary>
public enum ShopAnswer { Right, Other, Undo }

public sealed record ShopAnswerInputDto(ShopAnswer Answer);

public sealed record ShopOtherSiteDto(long ItemId, decimal Price, PriceFor PriceFor, ShopPlace Place, ShopState State, DateOnly SeenOn, DateOnly? OfferUntil, string? Url, ShopLinkTo LinkTo);

/// <param name="Value">For the address.</param>
public sealed record ShopOptionDto(string Value, string Name, int Count);

/// <summary>Offers by their last day. The three numbers together are all offers of the list.</summary>
public sealed record ShopValidDto(DateOnly Day, int Until, int EndsBefore, int NoDay);

public sealed record ShopPlannedDto(string Shop, DateOnly On);

/// <summary>A list of a shop that is longer than we read.</summary>
/// <param name="Total">Null: the shop does not say it.</param>
public sealed record ShopCutDto(string Shop, int PagesRead, int? Total);

/// <param name="OwnWords">No site has this title, the customer wrote it.</param>
/// <param name="Cheapest">Null: no current price.</param>
/// <param name="Prices">One for each shop, current ones first, the cheapest first. What the customer typed stands for itself.</param>
/// <param name="TargetId">The line of "My list" for this product.</param>
/// <param name="Used">The same model, used, with a warranty. The cheapest first.</param>
/// <param name="Averages">Of the whole country, in the unit of this product. Only to compare.</param>
/// <param name="KindChosen">The customer said the kind.</param>
/// <param name="PerhapsSame">Other products with the same brand, model and facts that cost more than twice as much or less than half. The customer says whether they are the same.</param>
/// <param name="SoldOutSince">No shop has a price now, and the first one of <paramref name="Prices"/> that is sold out is so since this day (docs/PLAN_0.10.md, section 5.3).</param>
/// <param name="SoldOutWhenFirstSeen">It was never in stock when we looked: <paramref name="SoldOutSince"/> is the day we first saw it, and says nothing about a sale.</param>
/// <param name="JoinedByTitles">Shops of it were joined by their titles (by the owner in "Same product?", or by facts and names), not by a barcode or maker code. The Careful budget does not count those (docs/PLAN_0.10.md, section 9.3).</param>
public sealed record ShopProductDto(
    long Id, string Name, string Title, bool OwnWords, string Kind, string KindName, string? Brand, string? ModelCode, string? Colour, string? Detail, string? Barcode,
    decimal? SizeAmount, string? SizeUnit, ShopAudience? ForWhom,
    ShopPriceDto? Cheapest, int ShopCount, IReadOnlyList<ShopPriceDto> Prices, IReadOnlyList<ShopHistoryDto> History, ShopUsualDto? Usual,
    ShopResellDto? Resell, ShopResellState ResellState, ShopStoreDto? Store, ShopStoreState StoreState,
    IReadOnlyList<ShopVariantDto> Colours, IReadOnlyList<ShopVariantDto> OtherSizes, int? TargetId, bool PrivateUse,
    IReadOnlyList<ShopUsedDto> Used, IReadOnlyList<ShopAverageDto> Averages,
    ShopCondition Condition, IReadOnlyList<FindFactDto> Facts, bool KindChosen, IReadOnlyList<ShopLineDto> PerhapsSame,
    DateOnly? SoldOutSince, bool SoldOutWhenFirstSeen, bool JoinedByTitles = false);

/// <param name="Title">With the grade of the shop: "Apple iPhone 15 128 GB, used, grade A".</param>
public sealed record ShopUsedDto(long ProductId, string Title, decimal Price, string Shop, DateOnly SeenOn);

/// <summary>By Geostat.</summary>
/// <param name="Name">As Geostat writes it.</param>
/// <param name="Price">For one unit.</param>
/// <param name="Month">"2026-11"</param>
public sealed record ShopAverageDto(string Name, decimal Price, string Unit, string Month);

public sealed record ShopHistoryDto(long ItemId, string ShopCode, string ShopName, ShopPlace Place, IReadOnlyList<ShopPeriodDto> Periods);

/// <summary>It had this price on all looks between the two days. Between two periods we know nothing.</summary>
/// <param name="PriceFrom">A "from" price of that time.</param>
/// <param name="Condition">Of that time. Only periods like the present one are its history.</param>
/// <param name="GapDays">The longest time between two looks at this price. Over 7 days nobody knows the days between: only its first and last day are known (docs/PLAN_0.12.md, section 8.3).</param>
public sealed record ShopPeriodDto(decimal Price, PriceFor PriceFor, DateOnly FirstDay, DateOnly LastDay, bool Reduced, decimal? ShopSaysOld, int LookDays,
    bool PriceFrom = false, ShopCondition Condition = ShopCondition.New, int GapDays = 0);

/// <summary>At the shop that is the cheapest now.</summary>
public sealed record ShopUsualDto(decimal Price, int Days);

/// <param name="Next">What the next cheapest shop asks.</param>
public sealed record ShopResellDto(decimal Next, string NextShop, decimal DifferenceGel, decimal DifferencePct);

/// <param name="Saved">For one piece, against its usual price.</param>
public sealed record ShopStoreDto(decimal Saved, DateOnly? Until);

/// <summary>The same thing in another colour or size.</summary>
public sealed record ShopVariantDto(long ProductId, string Name, string? Colour, decimal? Price, decimal? UnitPrice, string? Unit);

/// <param name="FirstAnswer">The address of the web app that Enter opens: exactly what was typed. Null: Enter shows the list of results.</param>
public sealed record ShopSearchDto(IReadOnlyList<ShopKindHitDto> Kinds, IReadOnlyList<ShopLineDto> Products, string? FirstAnswer);

/// <param name="Brand">The question named this brand, and the kind has prices of it.</param>
public sealed record ShopKindHitDto(string Code, string Name, int PriceCount, string? Brand, bool NoReader);

/// <summary>Help with typing.</summary>
/// <param name="DidYouMean">The question with another word. Everything else belongs to it. Null: what was typed finds something.</param>
/// <param name="Shops">With the number of their current prices, as all other numbers here.</param>
/// <param name="Sizes">Of clothes and shoes, as shops write them.</param>
/// <param name="IsLink">The question is an address. Nothing is ever asked there.</param>
/// <param name="Link">The product with this address. Null: we do not have it.</param>
/// <param name="Understood">The question as filters of a list.</param>
public sealed record ShopSuggestDto(
    string? DidYouMean, IReadOnlyList<ShopKindHitDto> Kinds, IReadOnlyList<ShopOptionDto> Brands, IReadOnlyList<ShopSuggestedDto> Products,
    IReadOnlyList<ShopOptionDto> Shops, IReadOnlyList<ShopOptionDto> Sizes, bool IsLink, long? Link, ShopUnderstoodDto? Understood);

/// <param name="Price">The cheapest current one. Null: none.</param>
public sealed record ShopSuggestedDto(
    long ProductId, string Name, string Title, string KindCode, string KindName, string? Brand, decimal? SizeAmount, string? SizeUnit, decimal? Price, PriceFor? PriceFor, string? ShopName);

/// <param name="Size">"42", "2 l".</param>
/// <param name="Path">In the web app.</param>
public sealed record ShopUnderstoodDto(string KindCode, string KindName, string? Brand, string? Size, int PriceCount, string Path);

/// <summary>A price that the customer saw.</summary>
/// <param name="ProductId">"I saw another price". Then what it is, is known: name, kind, size, brand and barcode are not used.</param>
/// <param name="ShopCode">Or <paramref name="ShopName"/>.</param>
/// <param name="Url">Only stored and shown. The app never opens it.</param>
public sealed record ShopTypedInputDto(
    long? ProductId, string? Name, string? KindCode, decimal? SizeAmount, string? SizeUnit, string? Brand, string? Barcode,
    decimal Price, PriceFor PriceFor, string? ShopCode, string? ShopName, DateOnly Day, DateOnly? OfferUntil, string? Url);

/// <param name="Code">The kind that the words of a name say. Null: they say none.</param>
public sealed record ShopKindOfDto(string? Code);

/// <param name="PerhapsSame">Other products with a current price and all words of the name. Empty when the product was given.</param>
public sealed record ShopTypedDto(ShopProductDto Product, long TypedItemId, IReadOnlyList<ShopLineDto> PerhapsSame);

/// <summary>A line of "My list". Exactly one of product and kind.</summary>
/// <param name="SizeName">Clothes and shoes, as the shop writes it: "M".</param>
/// <param name="ForWhom">Clothes and shoes: women, men or children. Null: for all.</param>
/// <param name="Amount">At most one of amount, <paramref name="GoodPrice"/> and <paramref name="AnyFall"/>. None: it is only followed.</param>
/// <param name="PerUnit">The amount is for one litre, kilo, piece or m² of the kind.</param>
/// <param name="AnyFall">At each new lowest price since it began.</param>
/// <param name="LookAgainDays">3, 7 or 14: ask me for a look at what I typed or saved.</param>
/// <param name="RemindMonth">1 to 12: say it once in this month.</param>
/// <param name="CreatedAt">Only to bring back a deleted line: when it began. A line that is there keeps its own.</param>
/// <param name="StartPrice">And at which price.</param>
public sealed record ShopTargetInputDto(
    long? ProductId, string? KindCode, string? Brand, decimal? SizeAmount, string? SizeUnit, string? SizeName, ShopAudience? ForWhom, string? ShopCode,
    bool GoodPrice, decimal? Amount, bool PerUnit, bool Active, bool AnyFall = false, int? LookAgainDays = null, int? RemindMonth = null, DateTimeOffset? CreatedAt = null, decimal? StartPrice = null);

/// <param name="Name">Of the product or kind.</param>
/// <param name="Title">Of the product. Null for a kind.</param>
/// <param name="Now">The cheapest that fits. Null: nothing has a current price.</param>
/// <param name="Reached">It is so now. With a good price: one of those that fit is one.</param>
/// <param name="LastSeenOn">The newest look at something that fits, also when it is not current.</param>
/// <param name="StartPrice">The cheapest when it began, in the measure of the line.</param>
/// <param name="Lowest">Since it began. This and the following are only known for one product.</param>
/// <param name="DaysSeen">On so many days somebody looked.</param>
/// <param name="Points">The cheapest price, a new point where it changes, and the last day.</param>
/// <param name="State">Null for a kind.</param>
/// <param name="NextOn">When it is read again, roughly. With YouMustLook: since when a look is missing.</param>
public sealed record ShopTargetDto(
    int Id, long? ProductId, string? KindCode, string Name, string? Title, bool OwnWords, string? Brand, decimal? SizeAmount, string? SizeUnit, string? SizeName, ShopAudience? ForWhom, string? ShopCode, string? ShopName,
    bool GoodPrice, decimal? Amount, bool PerUnit, string? Unit, bool Active, DateTimeOffset CreatedAt, ShopLineDto? Now, bool Reached, DateOnly? LastSeenOn,
    bool AnyFall, int? LookAgainDays, int? RemindMonth, decimal? StartPrice, decimal? Lowest, DateOnly? LowestOn, decimal? Highest, DateOnly? HighestOn,
    int DaysSeen, IReadOnlyList<ShopPointDto> Points, TrackState? State, DateOnly? NextOn);

/// <param name="AfterGap">Nobody looked on the day before it: a line must not join it to the point before (docs/PLAN_0.12.md, section 4.2).</param>
public sealed record ShopPointDto(DateOnly Day, decimal Price, bool AfterGap = false);

/// <summary>How the price of a followed product stays current.</summary>
public enum TrackState
{
    ReadToday,
    /// <summary>Its turn comes.</summary>
    Waiting,
    /// <summary>Its own page cannot be read again, only lists in which it can stand.</summary>
    OnlyInLists,
    /// <summary>It was typed or saved, and the customer wanted to look again by now.</summary>
    YouMustLook,
    NotInOffers,
    PageGone,
    /// <summary>The rules of the site forbid its page.</summary>
    NotAllowed,
    SiteStopped,
}

/// <param name="Price">Null with <paramref name="Same"/>.</param>
public sealed record ShopLookInputDto(decimal? Price = null, bool Same = false);

/// <summary>What a line would say now. Nothing is stored.</summary>
/// <param name="Brands">Of everything that fits, so that "cola" does not mean another cola by accident.</param>
/// <param name="Lowest">In the measure of the line, as the next two.</param>
public sealed record ShopTargetPreviewDto(int PriceCount, ShopLineDto? Now, bool Reached, IReadOnlyList<string> Brands, decimal? Lowest, decimal? Middle, decimal? Highest);

/// <summary>Where a line stands in a list. Only the first two have a price that can be compared.</summary>
public enum ShopSection { Current, OtherUnit, NoSize, Old, SoldOut }

public enum ShopLinkTo { Shop, Ekalata, Pricechek, None }

/// <summary>OneShop: we know only one price. Question: is it the same thing?</summary>
public enum ShopResellState { Ok, OneShop, Question, PrivateUse }

public enum ShopStoreState { Ok, DoesNotKeep, NoUsualPrice, NotCheaper, NoPrice }
