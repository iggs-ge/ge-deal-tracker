using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// Finding any product (docs/PLAN_MARKET.md, sections 6 and 10). Days are Tbilisi days, all prices are in lari.

/// <param name="Kind">The one kind that was chosen or understood.</param>
/// <param name="Understood">Words of the question that became filters.</param>
/// <param name="Words">What is left of the question and is looked for in the titles.</param>
/// <param name="Total">Lines of all pages.</param>
/// <param name="Sellers">Shops and boards with one of them.</param>
/// <param name="OldCount">Without a current price. They are not in the lines.</param>
/// <param name="NotSaid">By fact: so many do not say it, and are not shown when it is a filter.</param>
/// <param name="Filters">Facts of the kind, the most important first. Each value has the number that is there with all other filters.</param>
/// <param name="Conditions">How many each condition has, also those that are not shown.</param>
/// <param name="TooMany">Only the kinds are counted: choose one to see more filters.</param>
public sealed record FindsDto(
    ShopKindDto? Kind, IReadOnlyList<FindUnderstoodDto> Understood, string Words, IReadOnlyList<ShopLineDto> Lines, int Total, int Page, int PageSize, int Sellers, int OldCount,
    IReadOnlyDictionary<string, int> NotSaid, IReadOnlyList<FindFilterDto> Filters, IReadOnlyDictionary<ShopCondition, int> Conditions,
    IReadOnlyList<ShopOptionDto> Kinds, IReadOnlyList<ShopOptionDto> Brands, IReadOnlyList<ShopOptionDto> Shops, IReadOnlyList<ShopOptionDto> Sizes, bool TooMany);

/// <param name="Filter">As in the address: "kind", "brand", "size", "f.memory".</param>
public sealed record FindUnderstoodDto(string Filter, string Value, string Name);

/// <param name="IsNumber">It can be asked from one value to another.</param>
public sealed record FindFilterDto(string Code, string Name, bool IsNumber, IReadOnlyList<ShopOptionDto> Values);

/// <summary>Who sells such things, as far as we know, and what of it is in the app. There are more sellers than we know.</summary>
/// <param name="Kinds">What the answer is about. Empty: the words name no kind, so only shops of nearly everything are counted as sellers of it.</param>
/// <param name="Known">All three lists together.</param>
/// <param name="CanBeRead">In it and later.</param>
/// <param name="Read">In it.</param>
/// <param name="Georgian">The kind in Georgian, because most shops find only that.</param>
public sealed record FindCoverageDto(
    IReadOnlyList<ShopKindDto> Kinds, int Known, int CanBeRead, int Read, IReadOnlyList<CoverageSiteDto> In, IReadOnlyList<CoverageSiteDto> Later, IReadOnlyList<CoverageSiteDto> Outside, string? Georgian);

/// <param name="Source">Its code on the page of sources. Null: it is not there, or other sites name its prices.</param>
/// <param name="Reason">
/// Later: next (its first reading is planned), off, rules (a person must read its rules first), stopped (it refused a program since then), notBuilt.
/// Outside: forbidden, refused, consent, personal, rulesNotRead, programs, others, noList. Null: it is in the app.
/// </param>
/// <param name="Goods">Of the kind, with a current price.</param>
/// <param name="AllGoods">Of everything, here.</param>
/// <param name="OfAll">So many the shop has, as it says itself or as they were counted in December 2026.</param>
/// <param name="SeenOn">The newest look at one of them.</param>
/// <param name="NextOn">The next reading.</param>
/// <param name="Home">Its start page.</param>
/// <param name="Link">Its search with the words of the customer, or with the kind in Georgian when there are none. Null: it has no known search.</param>
/// <param name="GeorgianLink">Its search with the kind in Georgian.</param>
public sealed record CoverageSiteDto(
    string Name, string? Source, string? Reason, int Goods, int? AllGoods, int? OfAll, DateOnly? SeenOn, DateOnly? NextOn, string? Home, string? Link, string? GeorgianLink);

/// <summary>A category of a shop whose goods are in no kind, or only in a group.</summary>
/// <param name="Titles">Some of them.</param>
/// <param name="Kind">Where they are now.</param>
/// <param name="Chosen">What the customer said. It counts for all of them, also later ones.</param>
public sealed record UnsortedDto(string Source, string SourceName, string SiteKind, int Goods, IReadOnlyList<string> Titles, string Kind, string KindName, string? Chosen);

/// <summary>A product that the title took away from the kind of its site category: a hub is no laptop (docs/PLAN_0.10.md, section 6.3).</summary>
/// <param name="Source">The site that read it.</param>
/// <param name="SiteCategory">As the site names it.</param>
/// <param name="SiteKind">What the category of the site would have said.</param>
/// <param name="Kind">Where it is now.</param>
public sealed record DisagreeLineDto(long ProductId, string Title, string Source, string SourceName, string SiteCategory, string SiteKind, string SiteKindName, string Kind, string KindName, decimal Price);

/// <summary>"Title and site disagree": the largest site first, 50 at a time.</summary>
public sealed record UnsortedDisagreeDto(IReadOnlyList<DisagreeLineDto> Lines, int Total, int Page, int PageSize);

public sealed record SiteKindInputDto(string SiteKind, string? Kind);

public sealed record ProductKindInputDto(string? Kind);

/// <param name="Same">True: they are one product. False: never ask again.</param>
public sealed record SameInputDto(bool Same);

/// <summary>Why two products may be one (docs/PLAN_0.10.md, section 9.2): the same model by their titles, a barcode that is split today, or nearly the same words.</summary>
public enum SameReason { Model, Barcode, Words }

/// <summary>What speaks against a pair. OtherSize: the same barcode, but the titles name other sizes.</summary>
public enum SameDoubt { OtherSize }

/// <summary>One product of a pair of "Same product?".</summary>
/// <param name="Title">The shop's own title of its cheapest current price.</param>
/// <param name="ShopName">The shop of that price.</param>
/// <param name="ShopCount">Shops with a current new price.</param>
/// <param name="Size">"6.2 l". Null: none is known.</param>
public sealed record SameSideDto(long ProductId, string Title, string ShopName, int ShopCount, decimal Price, string? Size);

/// <summary>Two products that may be one, for the owner to join with one click. Nothing is joined before.</summary>
/// <param name="Score">Of the words of both titles without brand, colour, kind and size, the share that both have, in percent.</param>
/// <param name="Model">With <see cref="SameReason.Model"/>: what the model key is built from, "Apple iPhone 15, 128 GB".</param>
public sealed record SameCandidateDto(SameSideDto A, SameSideDto B, SameReason Reason, int Score, string? Model, SameDoubt? Doubt, string Kind, string KindName);

/// <summary>"Same product?": models first, then split barcodes, then the kinds of "What I want to see", then the dearer pairs; 30 at a time.</summary>
public sealed record SameCandidatesDto(IReadOnlyList<SameCandidateDto> Lines, int Total, int Page, int PageSize);

/// <summary>A pair of "Same product?". The order does not matter.</summary>
public sealed record SamePairInputDto(long A, long B);

/// <param name="Id">The product that has both now.</param>
public sealed record SameJoinedDto(long Id);
