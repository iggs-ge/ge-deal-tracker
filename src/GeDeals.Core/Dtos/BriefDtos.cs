using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// The money brief (docs/PLAN_0.9.md, section 8). It only puts together what other pages say, with their words, and adds no judgement of its own.

public enum BriefPeriod { Day, Week }

/// <summary>What changed that can make or lose money since <paramref name="Since"/>. Stored once a day and period, and shown the same all day.</summary>
/// <param name="Day">The day of this brief, in Tbilisi.</param>
/// <param name="Since">Day: the day of the last brief, or yesterday. Week: 7 days ago.</param>
/// <param name="Money">The money of the saved budget choices, for "New chances within …".</param>
/// <param name="Chances">New since the last brief, also when the messages of new chances are off. The largest left-over first, at most 5.</param>
/// <param name="MoreChances">So many more that are not shown.</param>
/// <param name="Holdings">Purchases with pieces left that are below the line, past the day he gave, or falling. In the order of "Hold or sell", at most 10.</param>
/// <param name="Niches">Niches that met or lost a sign, or moved between Begin, Watch and Early, against the last brief. At most 5.</param>
/// <param name="List">Messages of "My list" since the last brief, the newest first. At most 5.</param>
/// <param name="JudgedToday">Days that fall in the period, on which something can be judged that could not before.</param>
/// <param name="Stopped">Sites with a trouble that began in the period.</param>
/// <param name="StoppedNames">The first 3 of them.</param>
/// <param name="Season">One line of Geostat: a clear season whose lowest month is this or the next, else one at its highest now. Null: none.</param>
/// <param name="Empty">Nothing changed that touches his money: no message, and the page says so with <paramref name="Since"/>. The season does not count.</param>
public sealed record BriefDto(
    DateOnly Day, BriefPeriod Period, DateOnly Since, DateTimeOffset MadeAt, decimal Money, IReadOnlyList<BriefChanceDto> Chances, int MoreChances,
    IReadOnlyList<BriefHoldingDto> Holdings, IReadOnlyList<BriefNicheDto> Niches, IReadOnlyList<BriefListDto> List, IReadOnlyList<BriefJudgedDto> JudgedToday,
    int Stopped, IReadOnlyList<string> StoppedNames, BriefSeasonDto? Season, bool Empty);

/// <summary>A good that the budget would take alone (docs/PLAN_0.9.md, section 7.2), new in the period.</summary>
/// <param name="Sell">The price that <paramref name="LeftOver"/> is worked out with.</param>
/// <param name="LeftOver">If it sells for <paramref name="Sell"/>, after costs and the fee. Before costs when <paramref name="CostsSet"/> is false.</param>
/// <param name="Doubt">The first doubt, as the page of the budget says it. Null: none, or a brief from before 0.9 had it.</param>
public sealed record BriefChanceDto(long ProductId, string Title, string Shop, decimal Price, decimal Sell, decimal LeftOver, bool CostsSet, ResellDoubtDto? Doubt = null);

/// <summary>A purchase with the facts of "Hold or sell".</summary>
public sealed record BriefHoldingDto(int FlipId, string Title, int PiecesLeft, decimal BreakEvenGel, DateOnly? SellBy, ShopNowDto? ShopNow, FlipHoldDto Hold);

/// <param name="Was">Where it stood at the last brief. Null: in none of the three.</param>
/// <param name="Now">Null: in none of the three now.</param>
/// <param name="Gained">Signs met now that were not met at the last brief.</param>
/// <param name="Lost">Signs met at the last brief that are not met now.</param>
public sealed record BriefNicheDto(string Key, string Name, NicheState? Was, NicheState? Now, IReadOnlyList<NicheSignCode> Gained, IReadOnlyList<NicheSignCode> Lost);

/// <summary>A message of "My list", as it was sent.</summary>
/// <param name="Code">fall, look, month, or null for "it costs what you wanted".</param>
/// <param name="Text">The name on the first line.</param>
public sealed record BriefListDto(long AlertId, string? Code, string Text, long? ShopProductId, DateTimeOffset At);

/// <summary>OwnUsual: our own usual price, 14 days after the first price that we read. PricechekAll: the first full look at the pages of pricechek.ge. NicheSign: a sign of niches that waited for its days.</summary>
public enum BriefJudged { OwnUsual, PricechekAll, NicheSign }

/// <param name="Sign">Of <see cref="BriefJudged.NicheSign"/>.</param>
/// <param name="Niches">Of <see cref="BriefJudged.NicheSign"/>: so many niches waited for it.</param>
public sealed record BriefJudgedDto(BriefJudged What, DateOnly Day, NicheSignCode? Sign, int Niches);

/// <param name="BuyNow">Its lowest month is this or the next one. False: it is at its highest now.</param>
public sealed record BriefSeasonDto(SeasonDto Season, bool BuyNow);
