using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// "Spend my budget" (docs/PLAN_0.9.md, section 4). Differences between asked prices. We see no sales: nothing here is a forecast or a profit.

/// <param name="Lines">The most left over for each lari first.</param>
/// <param name="TiedUp">Of all lines, with their costs.</param>
/// <param name="LeftOver">If each piece sells at the price shown, after costs and the fee.</param>
/// <param name="NotPlaced">Money that no line takes.</param>
/// <param name="NotPlacedWhy">Ideas that a rule held back. Empty: no more ideas pass the risk.</param>
/// <param name="More">What other choices would add.</param>
/// <param name="Next">With no line: the next amount that would place something.</param>
/// <param name="Compared">Current goods that two or more shops sell, of <paramref name="OfGoods"/>.</param>
/// <param name="HistorySince">The day of the first price that we read. Null: none yet.</param>
/// <param name="EarlyFrom">From this day our own history can judge a price. Null: no price yet, or the day is not ahead any more.</param>
/// <param name="Choices">As used for this answer.</param>
/// <param name="Boards">Sites that have a cost of their own in Costs, for "I sell on".</param>
/// <param name="Without">Products left out of this mix.</param>
/// <param name="NegotiationPct">"Careful" sells for so much less than the other shop asks (the electronics or general costs).</param>
/// <param name="AnyIdea">Some idea passes any risk at any money. False: nothing to buy today at all.</param>
/// <param name="Usa">"Include the USA" (docs/PLAN_0.11.md, section 8.2). Null: the USA is switched off. <paramref name="Lines"/>, the sums and the reasons count its lines too.</param>
public sealed record BudgetDto(
    IReadOnlyList<BudgetLineDto> Lines, decimal TiedUp, decimal LeftOver, decimal NotPlaced, IReadOnlyList<BudgetWhyDto> NotPlacedWhy, IReadOnlyList<BudgetMoreDto> More,
    ResellNextDto? Next, int Compared, int OfGoods, bool CostsSet, DateOnly? HistorySince, DateOnly? EarlyFrom, NicheChoices Choices, IReadOnlyList<BudgetBoardDto> Boards,
    IReadOnlyList<long> Without, decimal NegotiationPct, bool AnyIdea, BudgetUsaDto? Usa = null);

/// <summary>The USA in the budget. Each line is one parcel, taxed as goods to resell.</summary>
/// <param name="Included">The switch "Include the USA" is on. Off: nothing below is worked out.</param>
/// <param name="Lines">Goods bought in the USA, in the same mix as the Georgian lines: the most left over for each lari first.</param>
/// <param name="Late">Ideas that would arrive less than 7 days before the day to sell by: not placed.</param>
/// <param name="TooDear">Ideas whose one piece, landed, costs more than the money: not placed.</param>
/// <param name="Compared">US offers that may be used for ideas now.</param>
/// <param name="Paired">Of them paired with a Georgian product.</param>
/// <param name="RateDay">The first day of the dollar rate. Null: no rate, so no US line.</param>
public sealed record BudgetUsaDto(
    bool Included, IReadOnlyList<BudgetUsaLineDto> Lines, IReadOnlyList<BudgetLateDto> Late, IReadOnlyList<BudgetDearDto> TooDear, int Compared, int Paired, DateOnly? RateDay);

/// <summary>One good from the USA in the mix: so many pieces in one parcel.</summary>
/// <param name="Idea">As on the tab "From the USA", for one piece and with the risk of the budget.</param>
/// <param name="Parcel">The landed cost to resell of all pieces as one parcel: one state fee and one clearance.</param>
/// <param name="TiedUp">The parcel with the saved costs.</param>
/// <param name="Sell">What each piece must bring for <paramref name="LeftOver"/>.</param>
/// <param name="LeftOver">If all pieces sell at <paramref name="Sell"/>. Never a profit.</param>
/// <param name="SellBy">The day that the customer chose. We cannot say how fast it sells.</param>
public sealed record BudgetUsaLineDto(
    ImportIdeaDto Idea, int Pieces, LandedDto Parcel, decimal TiedUp, decimal Sell, decimal SellLessPct, decimal BreakEven, decimal LeftOver, decimal Ratio,
    DateOnly SellBy, decimal CostsGel, decimal SellingFeePct);

/// <param name="Arrives">At the latest, if bought today.</param>
/// <param name="Latest">It would have to arrive by this day: 7 days before the day to sell by.</param>
public sealed record BudgetLateDto(long ProductId, string Name, DateOnly Arrives, DateOnly Latest);

/// <param name="OnePiece">One piece landed to resell, with the saved costs.</param>
/// <param name="Money">The money of the budget.</param>
public sealed record BudgetDearDto(long ProductId, string Name, decimal OnePiece, decimal Money);

/// <summary>One good of the mix.</summary>
/// <param name="Idea">As on the page of ideas, with the doubt "more than 40% apart" where it counts.</param>
/// <param name="TiedUp">All pieces with their costs.</param>
/// <param name="Sell">What each piece must bring for <paramref name="LeftOver"/>.</param>
/// <param name="SellFrom">Where the selling price comes from.</param>
/// <param name="SellLessPct">So much less than <paramref name="SellFrom"/> asks. 0: just that.</param>
/// <param name="BreakEven">Each piece must bring at least so much.</param>
/// <param name="LeftOver">If all pieces sell at <paramref name="Sell"/>. Never a profit.</param>
/// <param name="Ratio">Left over for each 100 lari tied up, in percent.</param>
/// <param name="SellBy">The day that the customer chose. We cannot say how fast it sells.</param>
/// <param name="CostsGel">Of all pieces, from the saved costs.</param>
/// <param name="JudgeOn">The price is too early to judge: the first day that we read this shop's price of it, plus 14 days. Null: it can be judged, or that day is not ahead any more.</param>
public sealed record BudgetLineDto(
    ResellIdeaDto Idea, int Pieces, decimal TiedUp, decimal Sell, ResellEvidence SellFrom, decimal SellLessPct, decimal BreakEven, decimal LeftOver, decimal Ratio,
    DateOnly SellBy, decimal CostsGel, decimal SellingFeePct, DateOnly? JudgeOn);

/// <summary>Why money stays: the rule that held these ideas back.</summary>
/// <param name="From">The least that one more piece of them would tie up.</param>
public sealed record BudgetWhyDto(BudgetLimit Code, int Count, decimal From);

/// <summary>
/// MorePieces: one more piece of a good that is a line already costs more than the money left. ArrivesLate: bought abroad, it would arrive less than 7
/// days before the day to sell by (docs/PLAN_0.11.md, section 8.2).
/// </summary>
public enum BudgetLimit { Money, Kind, Shop, MorePieces, ArrivesLate }

/// <param name="Code">Normal or Open: the next risk. NoLimits: 100% in one kind and one shop.</param>
/// <param name="Count">So many goods that are not in the mix now.</param>
/// <param name="Examples">At most three of them.</param>
public sealed record BudgetMoreDto(BudgetMore Code, int Count, IReadOnlyList<BudgetExampleDto> Examples);

public enum BudgetMore { Normal, Open, NoLimits }

public sealed record BudgetExampleDto(long ProductId, string Name, decimal Price, string Shop);

public sealed record BudgetBoardDto(string Code, string Name);

/// <param name="Lines">As the page showed them. The server works the mix out again and saves nothing when it differs.</param>
/// <param name="Without">Products left out of the mix.</param>
public sealed record BudgetPlansInputDto(NicheChoices Choices, IReadOnlyList<BudgetPickDto> Lines, IReadOnlyList<long>? Without = null);

/// <param name="ItemId">The Georgian price. 0 for a line from the USA.</param>
/// <param name="Price">For one piece: the landed cost of one for a line from the USA.</param>
/// <param name="Sell">For one piece, as the page showed it.</param>
/// <param name="OfferId">The US offer of a line from the USA. Null: a Georgian line.</param>
public sealed record BudgetPickDto(long ItemId, int Pieces, decimal Price, decimal Sell, long? OfferId = null);

/// <param name="Mix">For Undo. When nothing was new: the mix that has these lines already.</param>
/// <param name="Already">Lines that were already plans of a mix of today, with the same pieces and price. They are not saved again.</param>
public sealed record BudgetPlansDto(string Mix, IReadOnlyList<int> FlipIds, int Already = 0);
