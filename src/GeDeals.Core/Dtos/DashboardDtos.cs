using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// The dashboards of version 0.12 (docs/PLAN_0.12.md, sections 5 and 13). Days are Tbilisi days, amounts are in lari.

/// <summary>The four tiles of Home and the data line of the menu, from one small request (docs/PLAN_0.12.md, section 5.2). Never from /data/health.</summary>
/// <param name="At">When these numbers were counted.</param>
public sealed record DashboardTodayDto(TodayChangesDto Changes, TodayListDto MyList, TodayMoneyDto Money, TodayDataDto Data, DateTimeOffset At);

/// <summary>Changes of shop prices whose new price was first seen since <paramref name="Since"/>, without shop offers starting or ending, which are counted apart.</summary>
/// <param name="Since">Yesterday.</param>
/// <param name="AsOf">When the job that finds the changes last finished. Null: it has not run yet, and the numbers say nothing.</param>
public sealed record TodayChangesDto(int Down, int Up, int Offers, DateOnly Since, DateTimeOffset? AsOf);

/// <param name="Tracked">Lines of My list that are on.</param>
/// <param name="Cheaper">Of those, cheaper now than when they were tracked.</param>
/// <param name="Reached">Of those, at the price the owner asked for.</param>
public sealed record TodayListDto(int Tracked, int Cheaper, int Reached);

/// <summary>As the summary of My purchases: plans are in none of these numbers.</summary>
/// <param name="Open">Purchases with pieces left.</param>
/// <param name="Sold">Purchases sold to the last piece.</param>
/// <param name="TiedUp">In the pieces that are not sold.</param>
/// <param name="Result">Of everything that was sold, also of a part.</param>
public sealed record TodayMoneyDto(int Open, int Sold, decimal TiedUp, decimal Result);

/// <summary>
/// Sites of Georgia only, in the words of docs/PLAN_0.12.md, section 5.1: the Home tile opens Data health, whose market is Georgia at first, and its number
/// is the number of rows it opens. Sources of the USA are on Data health with the market USA and in the market line of Data today.
/// </summary>
/// <param name="NeedFix">Sites with a trouble that is not "read the rules" or "no robots page".</param>
/// <param name="NewSinceYesterday">Of those, the ones whose trouble began yesterday or today.</param>
/// <param name="ToDecide">New sites that wait for the owner to read their rules or their robots page. Nothing is broken.</param>
public sealed record TodayDataDto(int NeedFix, int NewSinceYesterday, int ToDecide, DateOnly Day);

// ---- the market: biggest changes and prices by kind (docs/PLAN_0.12.md, section 9) ----

/// <summary>
/// The biggest changes of asking prices in shops whose new price was first seen in the last <paramref name="Days"/> days (docs/PLAN_0.12.md, section 9.1).
/// One row per item: its net change in the period. Only items whose newest price is current (seen in the last 7 days).
/// </summary>
/// <param name="From">The first day of the period: today minus the days.</param>
/// <param name="HistorySince">The day of the first shop price. Null: no price yet.</param>
/// <param name="FullFrom">The day from which the period is covered by the history. Null: it is covered now.</param>
/// <param name="AsOf">When the job that finds the changes last finished; before its first run after a start, the time of the newest row. Null: never.</param>
/// <param name="Rows">The page of the table, in the chosen direction and order.</param>
/// <param name="Drops">The 10 largest drops in the chosen order, for the chart. Not paged.</param>
/// <param name="Rises">The 10 largest rises in the chosen order, for the chart. Not paged.</param>
public sealed record DashboardChangesDto(
    int Days, DateOnly From, DateOnly? HistorySince, DateOnly? FullFrom, DateTimeOffset? AsOf, ChangeTotalsDto Totals,
    IReadOnlyList<ChangeRowDto> Rows, IReadOnlyList<ChangeRowDto> Drops, IReadOnlyList<ChangeRowDto> Rises, int Page, int Pages);

/// <summary>Of the rows the switches show, whatever the direction.</summary>
/// <param name="Changes">Drops and rises shown.</param>
/// <param name="MedianPct">The middle change, signed. Null without a change.</param>
/// <param name="CheckFirst">Changes over 40% either way: what the switch "Also changes to check first" adds or holds.</param>
/// <param name="Offers">Shop offers starting or ending: what the switch "Also shop offers starting or ending" adds or holds.</param>
/// <param name="NotCurrent">Changes left out because the newest price of their item is older than 7 days.</param>
public sealed record ChangeTotalsDto(int Changes, int Down, int Up, decimal? MedianPct, int CheckFirst, int Offers, int NotCurrent);

/// <summary>The net change of one item in the period: the old price of its first change and the new price of its last.</summary>
/// <param name="ItemId">The shop item: a product can have several items in one shop.</param>
/// <param name="WasLastDay">The last day the old price was seen. The change happened after it.</param>
/// <param name="NowFirstDay">The first day the new price was seen.</param>
/// <param name="NowSeenAt">The last look at the new price: its age.</param>
/// <param name="Count">Changes of the item in the period.</param>
/// <param name="OfferStarted">Its last change starts a shop offer: the shop says it is reduced.</param>
/// <param name="OfferEnded">Its last change ends a shop offer: back to the shop's old price.</param>
/// <param name="CheckFirst">More than 40% either way.</param>
public sealed record ChangeRowDto(
    long ItemId, long ProductId, string Name, string KindCode, string KindName, string ShopCode, string ShopName, decimal Was, DateOnly WasLastDay, decimal Now,
    DateOnly NowFirstDay, DateTimeOffset NowSeenAt, decimal ChangeGel, decimal ChangePct, int Count, bool OfferStarted, bool OfferEnded, bool CheckFirst);

/// <summary>The changes of one kind, as the view shows them at first: without shop offers and without changes to check first. Shop offers are counted apart.</summary>
public sealed record ChangeKindDto(string Code, string Name, int Changes, int Down, int Up, decimal? MedianPct, int Offers);

/// <summary>The weekly price index of up to 3 kinds (docs/PLAN_0.12.md, section 9.2).</summary>
/// <param name="HistorySince">The day of the first shop price. Null: no price yet.</param>
/// <param name="FirstLinkOn">The day the first link can be written: the Monday after the second full week of the history.</param>
/// <param name="LastFullWeek">The Monday of the last week that has ended, written or not.</param>
/// <param name="LastWrittenWeek">The newest week written for any kind. A kind without prices in a week has no row for it, so this, not the chosen
/// kinds, says whether a week is late. Null: nothing written yet.</param>
public sealed record DashboardKindsDto(DateOnly? HistorySince, DateOnly? FirstLinkOn, DateOnly LastFullWeek, DateOnly? LastWrittenWeek, IReadOnlyList<KindIndexDto> Kinds);

/// <param name="Weeks">Written weeks only, oldest first. A week that is not here is not written yet.</param>
public sealed record KindIndexDto(string Code, string Name, IReadOnlyList<IndexWeekDto> Weeks);

/// <param name="Week">The Monday.</param>
/// <param name="Index">100 at the start of a chain. Null in a gap.</param>
/// <param name="Link">Against the week before. Null in a gap and at the start of the history.</param>
/// <param name="Products">Compared with the week before (in the first week: priced in it).</param>
/// <param name="LeftOut">Items whose price more than doubled or fell by more than half: left out.</param>
/// <param name="MedianChangePct">The middle change of the products, in percent.</param>
/// <param name="WrittenAt">When the week was written. Later reads do not change it.</param>
public sealed record IndexWeekDto(
    DateOnly Week, decimal? Index, decimal? Link, int Products, int Items, int Shops, int LeftOut, decimal? MedianChangePct, IndexGap? Gap, DateTimeOffset WrittenAt);

/// <summary>A kind to choose for the index.</summary>
/// <param name="ProductsLastWeek">Products compared in the last written week.</param>
/// <param name="Enough">That week has an index.</param>
/// <param name="ChangePct">The change of its index in the last written week, in percent. Null in a gap, at the start of a chain, or with no row that week.</param>
/// <param name="Week">The Monday of that week. Null: the kind has no row that week.</param>
public sealed record IndexKindDto(string Code, string Name, int ProductsLastWeek, bool Enough, decimal? ChangePct = null, DateOnly? Week = null);

// ---- my money (docs/PLAN_0.12.md, section 10) ----

/// <summary>
/// My money: what is tied up in goods, what plans would take, what was sold and what is waiting, against the money given to Spend my budget. That money
/// is a choice of the budget page, not cash in hand. Plans are in no sum but <paramref name="InPlans"/>. Facts, never advice.
/// </summary>
/// <param name="Days">30 or 90; null: all.</param>
/// <param name="From">The first day of the period (today minus the days); null with all.</param>
/// <param name="Given">The money given to Spend my budget.</param>
/// <param name="TiedUp">In the pieces not sold yet, with their costs. Not limited by the period: it is now.</param>
/// <param name="Open">Purchases with pieces left.</param>
/// <param name="PiecesHeld">Pieces left in them.</param>
/// <param name="InPlans">What the plans would take, not bought.</param>
/// <param name="RestOfChoice"><paramref name="Given"/> minus <paramref name="TiedUp"/>. Below 0: more is tied up than the budget choice.</param>
/// <param name="Result">Of the sales in the period, after their costs and the selling fee.</param>
/// <param name="PiecesSold">Pieces sold in the period.</param>
/// <param name="CostsSet">Every purchase with a sale in the period has its costs: its own, a selling fee, or the saved costs of its category.</param>
/// <param name="Waiting">What is left over if every held piece that has a hoped price sells at it, after its fee. The owner's number, not a forecast.
/// Null: no held piece has a hoped price.</param>
/// <param name="NoHopedPrice">Held pieces without a hoped price: not in <paramref name="Waiting"/>.</param>
/// <param name="Points">One per day with a sale in the period, oldest first.</param>
/// <param name="SoldFor">What the sales of the period brought, before costs and fee.</param>
/// <param name="PiecesBought">Pieces of the purchases bought in the period (plans are not bought).</param>
/// <param name="BoughtFor">Their buying price, without costs.</param>
/// <param name="Holdings">Purchases with pieces left, in the order of Hold or sell.</param>
public sealed record DashboardMoneyDto(
    int? Days, DateOnly? From, decimal Given, decimal TiedUp, int Open, int PiecesHeld, decimal InPlans, int Plans, decimal RestOfChoice,
    decimal Result, int PiecesSold, bool CostsSet, decimal? Waiting, int NoHopedPrice, IReadOnlyList<MoneyPointDto> Points, IReadOnlyList<MoneyHoldingDto> Holdings,
    DateTimeOffset At, decimal SoldFor = 0, int PiecesBought = 0, decimal BoughtFor = 0);

/// <param name="Result">Of the sales of that day.</param>
/// <param name="Total">Of the sales from the start of the period to that day. The last one is <see cref="DashboardMoneyDto.Result"/>.</param>
public sealed record MoneyPointDto(DateOnly Day, decimal Result, decimal Total);

/// <summary>One purchase with pieces left, with the facts of Hold or sell.</summary>
/// <param name="TiedUpLeft">What the pieces left cost, with their costs.</param>
/// <param name="DaysLeft">Until the sell-by day he gave. Below 0: past it. Null: no day.</param>
/// <param name="BelowBreakEven">The cheapest shop now asks less than the break-even.</param>
/// <param name="Direction">Of the cheapest shop price, today against 14 days ago.</param>
/// <param name="JudgeOn">With TooEarly: the day it can be said. Null: it can be said, or nobody knows when.</param>
/// <param name="From">The cheapest shop price 14 days ago. Null: none known.</param>
/// <param name="To">The cheapest shop price now. Null: no shop price to follow (no shop product, as a second-hand car, or none known), so no direction.</param>
public sealed record MoneyHoldingDto(
    int FlipId, string Name, decimal TiedUpLeft, int PiecesLeft, DateOnly BoughtAt, DateOnly? SellBy, int? DaysLeft, int DaysHeld, bool BelowBreakEven,
    HoldDirection Direction, DateOnly? JudgeOn, decimal? From, decimal? To);

// ---- data health (docs/PLAN_0.12.md, section 11) ----

/// <summary>
/// Data health of one market, day by day, from the rows of <c>source_days</c> (one per site and day, written at 06:00) and the state of the sites, with
/// the rule of the page Sites. What the app read, not what the sites have.
/// </summary>
/// <param name="Market">GE or US.</param>
/// <param name="Period">14, 30 or 90 days, today included.</param>
/// <param name="From">The first day of the period.</param>
/// <param name="FirstDay">The day of the first row of any site. Null: no row yet.</param>
/// <param name="HistorySince">The day of the first shop price. Null: none yet.</param>
/// <param name="UsualFrom">From this day a usual price can be known: 14 days of history.</param>
/// <param name="Days">Every day of the period, oldest first. A day without rows has 0 sites and no share.</param>
/// <param name="Counts">Sites of the market for each choice of Show, so a choice's number is the number of rows it opens.</param>
/// <param name="Show">The choice the sites were picked by.</param>
/// <param name="Total">Sites that fit <paramref name="Show"/>.</param>
/// <param name="Sites">One page of them, the worst first.</param>
public sealed record DashboardHealthDto(
    string Market, int Period, DateOnly From, DateOnly? FirstDay, DateOnly? HistorySince, DateOnly? UsualFrom, IReadOnlyList<HealthDayDto> Days, HealthNowDto Now,
    HealthCountsDto Counts, string Show, int Total, IReadOnlyList<HealthSiteDto> Sites, int Page, int Pages, DateTimeOffset At);

/// <summary>All sites of the market on one day. For a market abroad goods are the offers held and seen the offers that may be shown.</summary>
/// <param name="Sites">Sites with a row that day.</param>
/// <param name="Seen2d">Seen in the 2 days before the rows, as in 0.10.</param>
/// <param name="Seen7d">Seen in the 7 days before the rows. Null: no row of that day can tell it (before 0.13).</param>
/// <param name="SharePct">Of all their goods, the share seen in the 7 days before the row: weighted by goods, so a large site counts as it weighs.
/// Null: no row, no goods, or no row that can tell it.</param>
/// <param name="FailedRuns">Runs that failed or were refused in the 24 hours before the rows.</param>
/// <param name="Pages">Pages read (calls, abroad) the day before.</param>
/// <param name="At">When the rows were written. Null: no row.</param>
public sealed record HealthDayDto(DateOnly Day, int Sites, int Goods, int Seen2d, int? Seen7d, decimal? SharePct, int FailedRuns, int Pages, DateTimeOffset? At);

/// <param name="NeedFix">Sites with a trouble that is not "read the rules" or "no robots page" (section 5.1).</param>
/// <param name="NewSinceYesterday">Of those, the ones whose trouble began yesterday or today.</param>
/// <param name="ToDecide">New sites that wait for the owner to read their rules or their robots page. Nothing is broken.</param>
/// <param name="Errors">Sites whose last run failed.</param>
/// <param name="SharePct">Of the newest day with rows.</param>
/// <param name="Day">That day. Null: no row yet.</param>
public sealed record HealthNowDto(int NeedFix, int NewSinceYesterday, int ToDecide, int Errors, decimal? SharePct, DateOnly? Day, DateTimeOffset? At);

/// <param name="NeedsYou">Needs a fix or to decide, as in 0.11: old links keep it.</param>
/// <param name="Slow">A full round takes more than 6 days.</param>
public sealed record HealthCountsDto(int All, int NeedsFix, int ToDecide, int NeedsYou, int Errors, int Stopped, int Slow);

/// <param name="Action">The one thing the owner can do, with the rule of Settings, Sites.</param>
/// <param name="Trouble">What the site needs. Null: nothing.</param>
/// <param name="Cells">Only the days of the period with a row: a day that is not here was not counted, and stays empty.</param>
public sealed record HealthSiteDto(string Code, string Name, HealthAction Action, SiteTrouble? Trouble, IReadOnlyList<HealthCellDto> Cells);

/// <param name="Goods">Goods offered there that day (offers held, abroad).</param>
/// <param name="SharePct">Seen in 2 days. Null: no goods.</param>
/// <param name="FailedRuns">In the 24 hours before the row.</param>
public sealed record HealthCellDto(DateOnly Day, int Goods, decimal? SharePct, int FailedRuns);

/// <summary>
/// The one thing the owner can do about a site, in the order of the health table of Settings, Sites: read its rules, answer about its missing robots page,
/// continue reading after it was stopped for too many requests, save its pages by hand when it refuses us, switch it on, leave out a list that moved to
/// another site; "pageChanged" when its pages changed and the reader needs a fix; "soldOut" when almost nothing is in stock, so its prices are not compared;
/// "wait" when it has other trouble or a failed run that the app tries again by itself; nothing.
/// </summary>
public enum HealthAction { ReadRules, NoRobots, Resume, SavePage, SwitchOn, LeaveOut, PageChanged, SoldOut, Wait, Nothing }

// ---- USA vs Georgia (docs/PLAN_0.12.md, section 12) ----

/// <summary>
/// Every Georgian product with a paired eBay offer that may be shown now, in eBay's own order (never sorted by the difference: HANDOFF, Decide 3), with its
/// landed price for the chosen use against the cheapest current new Georgian shop. A live snapshot of short copies: no US number is stored, averaged or ranked.
/// Best Buy's offers are for display only and are never here.
/// </summary>
/// <param name="Ebay">Whether eBay is switched on, and how its key stands: the empty state says what is missing.</param>
/// <param name="RateDay">The day of the dollar rate. Null: no rate, so no landed price.</param>
/// <param name="Kind">The chosen kind. Null: all.</param>
/// <param name="Kinds">Kinds of the paired products, whatever kind is chosen.</param>
/// <param name="Counts">Of all rows of the chosen kind, not only this page.</param>
/// <param name="Compared">eBay offers that may be shown now.</param>
/// <param name="Source">The chosen source (docs/PLAN_0.14.md, section 7.5): us-shops (the cheapest landed of the US shops paired with a product, its other shops
/// counted), ebay-us (eBay's own order), or bestbuy (paired by its codes, display only).</param>
/// <param name="UsShops">"Read US shops" is on, and how many US shops passed the check: the empty state says what is missing.</param>
/// <param name="Shops">Shops that the numbers of all rows rest on.</param>
/// <param name="NewestAt">The newest US price of the rows. Null: no row.</param>
/// <param name="OldestAt">The oldest US price of the rows (of every shop a row rests on).</param>
public sealed record DashboardUsaDto(
    bool MarketOn, UsaEbayDto Ebay, DateOnly? RateDay, LandedUse Use, string? Kind, IReadOnlyList<UsaKindDto> Kinds, UsaCountsDto Counts,
    IReadOnlyList<UsaRowDto> Rows, int Total, int Page, int PageSize, int Compared, DateTimeOffset At, string Source = "us-shops", UsaShopsDto? UsShops = null,
    int Shops = 0, DateTimeOffset? NewestAt = null, DateTimeOffset? OldestAt = null);

/// <param name="On">"Read US shops" is switched on.</param>
/// <param name="Kept">US shops that are read: kept, not stopped, not in a group switched off, read at least once.</param>
public sealed record UsaShopsDto(bool On, int Kept);

/// <param name="On">Switched on and not stopped.</param>
public sealed record UsaEbayDto(bool On, KeyStateDto Key);

public sealed record UsaKindDto(string Code, string Name, int Count);

/// <param name="Paired">Rows.</param>
/// <param name="Cheaper">Landed below the cheapest Georgian shop.</param>
/// <param name="Dearer">Landed above it.</param>
/// <param name="NoTotal">No landed total: the weight is not known.</param>
/// <param name="NoGeorgia">A landed total, but no current Georgian shop price (seen in the last 7 days).</param>
public sealed record UsaCountsDto(int Paired, int Cheaper, int Dearer, int Same, int NoTotal, int NoGeorgia);

/// <param name="Offer">The first paired eBay offer of the product in eBay's own order.</param>
/// <param name="Landed">For the chosen use, every part. Null: no dollar rate.</param>
/// <param name="Georgia">The cheapest current new Georgian shop price. Null: none seen in the last 7 days.</param>
/// <param name="Shops">Georgian shops with a current price of the product.</param>
/// <param name="CheckFirst">A cheaper Georgian price waits for "Check it first".</param>
/// <param name="DifferenceGel">Landed minus the Georgian price: below 0 when landed is cheaper. A difference of asking prices, never a profit.</param>
/// <param name="DifferencePct">Of the Georgian price, one decimal.</param>
public sealed record UsaRowDto(
    long ProductId, string Name, string Kind, string KindName, AbroadOfferDto Offer, PairWay Way, string? Why, LandedDto? Landed, ShopPriceDto? Georgia, int Shops,
    bool CheckFirst, decimal? DifferenceGel, decimal? DifferencePct);
