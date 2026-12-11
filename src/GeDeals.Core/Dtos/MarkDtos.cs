namespace GeDeals.Core.Dtos;

// How ideas turned out (docs/PLAN_0.13.md, section 6). About asking prices, not profit, except the purchases of Flips.

/// <summary>Resell, How ideas did: every kind of idea after one window.</summary>
/// <param name="After">7, 30 or 90 days.</param>
/// <param name="Kind">The chosen kind of idea (IdeaKinds), or null for all.</param>
/// <param name="Written">Ideas written down of the chosen kinds.</param>
/// <param name="WrittenSince">The day of the first of them. Null: none yet.</param>
/// <param name="Judged">Of them, looked at again after the window.</param>
/// <param name="Unknown">Of the judged, those with no price or no gap: nothing was measured, so shares leave them out.</param>
/// <param name="MedianChangePct">The middle change of the price each was compared to. Null: no change known. With all kinds, good prices are left out:
/// they compare the lowest price seen later with their own price.</param>
/// <param name="MedianOf">The judged cases with a change that the middle change rests on (unknown ones have none).</param>
/// <param name="TooEarlyFrom">No idea of the window can be judged before this day. Null: some are judged, or nothing is written down.</param>
/// <param name="Needed">A share and a bar need so many judged cases of a kind.</param>
/// <param name="Flips">Real purchases: what the owner really made, by reason (from 5 sold per reason).</param>
public sealed record IdeasResultsDto(
    DateTimeOffset AsOf, int After, string? Kind, int Written, DateOnly? WrittenSince, int Judged, int Held, int Unknown, decimal? MedianChangePct, int MedianOf, DateOnly? TooEarlyFrom, int Needed,
    IReadOnlyList<IdeaKindResultDto> Kinds, FlipSummaryDto Flips);

/// <summary>One kind of idea after one window.</summary>
/// <param name="MedianOf">The judged cases with a change that the middle change rests on.</param>
/// <param name="TooEarlyFrom">The day the first written idea not yet judged can be judged, tomorrow at the earliest. Null: none waits.</param>
/// <param name="Enough">At least <see cref="IdeasResultsDto.Needed"/> judged with a price (not unknown): a share and a bar may be shown.</param>
public sealed record IdeaKindResultDto(
    string Kind, int Written, int Judged, int Held, int Shrank, int Gone, int Unknown, decimal? MedianChangePct, int MedianOf, DateOnly? TooEarlyFrom, bool Enough);

/// <summary>Every idea, newest first, 20 a page.</summary>
public sealed record IdeaRowsDto(IReadOnlyList<IdeaRowDto> Rows, int Total, int Page, int PageSize);

/// <summary>One idea as written down, and what each look found.</summary>
/// <param name="Name">The product, the niche or the purchase. Null: its site or purchase was deleted.</param>
/// <param name="Price">The price then: to buy, landed from the USA, or the cheapest shop for a purchase. Null for a niche.</param>
/// <param name="PriceSeenAt">When that price was seen: its age then.</param>
/// <param name="ReferenceSeenAt">When the compared-to shop price was seen. Null for a usual price (good) or a break-even (hold).</param>
/// <param name="Reason">A reason code, the group of a niche, or hold / sell.</param>
/// <param name="DisappearedOn">The shop offer disappeared on this day: a fact, never a result (docs/PLAN_0.13.md, section 6.2).</param>
public sealed record IdeaRowDto(
    long Id, DateOnly Day, string Kind, long? ProductId, string? Name, decimal? Price, DateTimeOffset? PriceSeenAt, decimal? Reference, DateTimeOffset? ReferenceSeenAt,
    string? Reason, DateOnly? DisappearedOn, IReadOnlyList<IdeaLookDto> Looks);

/// <summary>A look after 7, 30 or 90 days.</summary>
/// <param name="Due">The day of the look.</param>
/// <param name="Result">IdeaResults. Null: the day has not come, or the job has not looked yet.</param>
public sealed record IdeaLookDto(int After, DateOnly Due, string? Result, decimal? ReferenceNow, decimal? LowestNow, decimal? ChangePct);
