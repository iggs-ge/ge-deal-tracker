using GeDeals.Core.Abroad;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// Markets, sources abroad and their keys, and what to look for abroad (docs/PLAN_0.11.md, section 4).

/// <param name="Home">Georgia.</param>
/// <param name="Sources">Sources of the market. Not the bank and the facts, which are of no market.</param>
/// <param name="SourcesOn">Of them switched on and not stopped.</param>
/// <param name="KeysSet">Of them with the owner's key. Georgian sites need none.</param>
public sealed record MarketDto(string Code, string Name, string Currency, bool On, bool Home, int Sources, int SourcesOn, int KeysSet);

/// <summary>Why a key that is saved was not tried, or why nothing is read with it now. Null: nothing stands in the way.</summary>
public enum KeyWait { MarketOff, Rules, Approval, Robots, Stopped }

/// <summary>What the app knows of the owner's key. Never the key itself.</summary>
/// <param name="WorkedAt">The last call that the API answered.</param>
/// <param name="LastError">The API's own word for a refused key: "invalid_client", "HTTP 403".</param>
public sealed record KeyStateDto(bool Set, DateTimeOffset? WorkedAt, string? LastError, KeyWait? Waits);

public sealed record SourceKeyDto(string Source, string Name, KeyStateDto Key);

/// <summary>Works: the API answered. Refused: it refused the key. NotTried: see <see cref="KeyStateDto.Waits"/> or the message. NoAnswer: an error of the network or of the API.</summary>
public enum KeyTestOutcome { Works, Refused, NotTried, NoAnswer }

/// <param name="Message">What happened, in words. Never the key.</param>
public sealed record KeyTestDto(KeyStateDto Key, KeyTestOutcome Outcome, string? Message);

/// <param name="Fields">By the names of <see cref="AbroadSourceDto.KeyFields"/>: "AppId" and "CertId", or "ApiKey".</param>
public sealed record KeyInputDto(IReadOnlyDictionary<string, string> Fields);

public sealed record KeyFieldDto(string Name, string Label);

public sealed record SourceLinkDto(string Label, string Url);

/// <summary>What a source abroad needs, in the order that the owner gives it: approval, rules, key, switch (section 4.1).</summary>
/// <param name="Says">The access type in words.</param>
/// <param name="Approval">What the owner said about the source's approval. Null: it needs none.</param>
/// <param name="Quota">The source's own limit, in words.</param>
/// <param name="Limits">The calls a day the owner can choose from.</param>
/// <param name="HowTo">The steps to get a key, in their order.</param>
/// <param name="CallsToday">Searches of today. The token requests are not counted.</param>
public sealed record AbroadSourceDto(
    AbroadAccess Access, string Says, bool NeedsApproval, SourceApproval? Approval, KeyStateDto Key, IReadOnlyList<KeyFieldDto> KeyFields, string Quota,
    IReadOnlyList<int> Limits, IReadOnlyList<string> HowTo, IReadOnlyList<SourceLinkDto> Links, int ReadEveryHours, int ShownHours, int KeptHours, int CallsToday);

/// <summary>One source of a line of "What to look for in the USA".</summary>
/// <param name="Asks">What is asked there: "barcode 0194253401234", "LEGO 43240", "Apple iPhone 15 128GB". Null: this source cannot be asked for it.</param>
/// <param name="NextAt">Null: never read yet, so at the next reading.</param>
public sealed record SearchReadDto(string Source, string Name, string? Asks, DateTimeOffset? ReadAt, DateTimeOffset? NextAt);

/// <param name="Title">What it looks for, in words: the product, the kind with its brand, or the words.</param>
public sealed record AbroadSearchDto(
    int Id, string Market, SearchMadeBy MadeBy, string Title, string? Source, long? ProductId, string? KindCode, string? Brand, string? Words,
    IReadOnlyList<AbroadCondition> Conditions, decimal? MaxUsd, bool Paused, decimal? WeightKg, IReadOnlyList<int>? BoxCm, IReadOnlyList<SearchReadDto> Reads, DateTimeOffset CreatedAt);

/// <param name="MarketOn">The USA is switched on.</param>
/// <param name="Readable">Sources of the market that can read now: on, rules answered, approved, with a key, not stopped.</param>
public sealed record AbroadSearchesDto(string Market, bool MarketOn, int IdeaProducts, IReadOnlyList<string> Readable, IReadOnlyList<AbroadSearchDto> Searches);

/// <summary>One of three ways: a product, a kind with a brand, or words as the last way.</summary>
/// <param name="Source">One source of the market. Null: all.</param>
/// <param name="Conditions">Null: new only.</param>
public sealed record AbroadSearchInputDto(
    long? ProductId = null, string? Kind = null, string? Brand = null, string? Words = null, IReadOnlyList<AbroadCondition>? Conditions = null, decimal? MaxUsd = null, string? Source = null);

public sealed record AbroadSearchUpdateDto(bool Paused);


/// <summary>One offer of a source abroad that may be shown now (docs/PLAN_0.11.md, sections 6.3 and 6.5). Nothing of a seller.</summary>
/// <param name="SeenAt">When the source was asked. <see cref="ShownUntil"/>: after it the licence does not allow it to be shown.</param>
/// <param name="Url">The source's own page of it, never changed.</param>
/// <param name="Rank">Its place in the source's answer: eBay's own order.</param>
/// <param name="LandedResellGel">In Tbilisi, to resell. Null: no dollar rate, or the weight is not known (<see cref="Missing"/>).</param>
/// <param name="Estimates">Parts of the landed price to resell that are estimates.</param>
/// <param name="Attribution">The words the source asks for: "Data from Best Buy". Null: none asked.</param>
/// <param name="Shop">An item of a US shop (docs/PLAN_0.14.md, section 7): <see cref="Id"/> is its <c>us_items</c> id. Null: an offer of eBay or Best Buy.</param>
public sealed record AbroadOfferDto(
    long Id, string Source, string SourceName, string Title, AbroadCondition Condition, decimal PriceUsd, decimal? ShippingUsd,
    DateTimeOffset SeenAt, DateTimeOffset ShownUntil, string Url, string? Kind, string? KindName, int? SearchId, int? Rank,
    decimal? LandedResellGel, decimal? LandedOwnGel, int Estimates, string? Missing, string? Attribution, UsShopFactsDto? Shop = null);

/// <summary>What a US shop says of its item beyond the price (docs/PLAN_0.14.md, sections 5.2 and 7.2). Asking prices; no US tax or shipping.</summary>
/// <param name="PriceFrom">Other versions cost more: the price is "from".</param>
/// <param name="OldUsd">The shop's crossed-out price, only when above the price.</param>
/// <param name="Grams">Of the cheapest version, as the shop says. Null: the shop gave none, so the weight of its kind is used, an estimate.</param>
/// <param name="Shops">US shops with this product paired, of which this is the cheapest landed (From the USA, USA vs Georgia). 1 elsewhere.</param>
/// <param name="OldestSeenAt">With <see cref="Shops"/> above 1: the oldest price of them.</param>
public sealed record UsShopFactsDto(bool PriceFrom, decimal? OldUsd, int? Grams, bool InStock, int Shops, DateTimeOffset? OldestSeenAt);

/// <summary>
/// The offers that may be shown: Best Buy's cheapest landed first, then eBay's in eBay's own order, never sorted by us (sections 7.3). Only from the owner's
/// searches, not the whole US market.
/// </summary>
/// <param name="Held">Rows held for these filters, also those that may not be shown any more and wait for their deletion.</param>
/// <param name="NotShown">Of them older than their source allows.</param>
/// <param name="RateDay">The first day of the National Bank rate counted. Null: no rate yet, so no landed price.</param>
public sealed record AbroadOffersDto(bool MarketOn, IReadOnlyList<AbroadOfferDto> Offers, int Total, int Page, int PageSize, int Held, int NotShown, DateOnly? RateDay);


// US offers next to Georgian products (docs/PLAN_0.11.md, section 7).

/// <summary>
/// How a US offer points to a Georgian product. Barcode and MakerCode: codes that a shop prints (Best Buy's UPC, its maker and model number), Careful. Said:
/// the owner answered "Same", Normal. Proposed: not paired, the owner is asked.
/// </summary>
public enum PairWay { Barcode, MakerCode, Said, Proposed }

/// <summary>
/// Why a pair is proposed: eBay found it by the barcode it was asked for, the LEGO set number in its title, a US shop's maker code of its own brand
/// (docs/PLAN_0.14.md, section 7.1), the same device model, or nearly the same words.
/// </summary>
public enum PairReason { Gtin, LegoSet, MakerCode, Model, Words }

/// <summary>Offers: there are some to show. NotLookedFor: no line of "What to look for in the USA" has this product. NothingNow: looked for, nothing may be shown now.</summary>
public enum AbroadBlockState { Offers, NotLookedFor, NothingNow }

/// <summary>One US offer of a block "In the USA".</summary>
/// <param name="Way">How it belongs to the product. Null in search: there it only has the words.</param>
/// <param name="Why">In words: "By Best Buy's barcode 0194253401234", "Same LEGO set number 43240".</param>
/// <param name="UsKey">What an answer is kept for: "gtin:…", "device:…", "ebay-epid:…".</param>
/// <param name="SaidAt">When the owner said "Same".</param>
public sealed record AbroadLineDto(AbroadOfferDto Offer, PairWay? Way, PairReason? Reason, string? Why, string? UsKey, DateTimeOffset? SaidAt);

/// <summary>The offers of one source. Best Buy's cheapest landed first; eBay's in eBay's own order, never sorted by us (section 7.3).</summary>
/// <param name="InSourceOrder">In the order that the source answered.</param>
public sealed record AbroadPartDto(string Source, string SourceName, bool InSourceOrder, IReadOnlyList<AbroadLineDto> Lines);

/// <summary>
/// "In the USA" on a Georgian product page or under a search (docs/PLAN_0.11.md, section 7.3): at most 5 offers of each source that may be shown now, only
/// from the owner's searches. Nothing here changes a Georgian line, verdict or count.
/// </summary>
/// <param name="MarketOn">The USA is switched on. Off: nothing else is said.</param>
/// <param name="Total">Offers that fit, also those beyond the 5 of a source.</param>
/// <param name="NextLookAt">With <see cref="AbroadBlockState.NothingNow"/>: the next reading of the product's line. Null: at the next reading, or no source can read.</param>
/// <param name="Readable">A source of the market can read now.</param>
/// <param name="Notes">How US versions of this kind can differ: general notes, not about this item.</param>
/// <param name="RateDay">The first day of the dollar rate. Null: no rate, so no landed price.</param>
/// <param name="Unpaired">Offers that the product's own searches found and that may be shown, but that are not paired with it. Always 0 under a search.</param>
public sealed record AbroadBlockDto(
    bool MarketOn, AbroadBlockState State, IReadOnlyList<AbroadPartDto> Parts, int Total, DateTimeOffset? NextLookAt, bool Readable, IReadOnlyList<string> Notes, DateOnly? RateDay,
    int Unpaired);

/// <summary>One shop of a Georgian product of a pair: its own title, price and when it was seen.</summary>
public sealed record PairShopDto(string ShopName, string Title, decimal Price, DateTimeOffset SeenAt);

/// <param name="Shops">The cheapest first, at most 3.</param>
/// <param name="ShopCount">Shops with a current new price.</param>
public sealed record PairProductDto(long ProductId, string Kind, string KindName, IReadOnlyList<PairShopDto> Shops, int ShopCount);

/// <summary>A Georgian product and an eBay offer that may be the same, for the owner to answer (docs/PLAN_0.11.md, section 7.2).</summary>
/// <param name="UsKey">What the answer is kept for: the offer is deleted within hours, the answer stays.</param>
/// <param name="Model">With <see cref="PairReason.Model"/>: "Apple iPhone 15, 128 GB".</param>
/// <param name="WholeModel">"Same" holds for every new US offer of this model.</param>
/// <param name="Notes">How US versions of this kind can differ.</param>
public sealed record AbroadPairDto(PairProductDto Product, AbroadOfferDto Offer, PairReason Reason, string Why, string UsKey, string? Model, bool WholeModel, IReadOnlyList<string> Notes);

/// <summary>"Same in the USA?": barcodes first, then LEGO set numbers, models and words, the dearer Georgian products first; 30 at a time.</summary>
public sealed record AbroadPairsDto(bool MarketOn, IReadOnlyList<AbroadPairDto> Lines, int Total, int Page, int PageSize);

/// <summary>An answer of "Same in the USA?".</summary>
public sealed record AbroadPairInputDto(long ProductId, string UsKey);


// Data health of the markets abroad (docs/PLAN_0.11.md, section 9).

/// <summary>
/// The one thing the owner can do about a source abroad, in the order that it needs them (section 4.1): the market, its rules, the approval, the robots.txt
/// question, a stop, the key, the switch, the calls of the day. RulesForbid: he said its rules forbid it, so nothing is to be done. CallsUsed: all calls of
/// today are used, it reads again after 00:00 Tbilisi time. Nothing: it is read.
/// </summary>
public enum AbroadAction { MarketOff, ReadRules, RulesForbid, Approval, Robots, Resume, AddKey, SwitchOn, CallsUsed, Nothing }

/// <summary>One source abroad in Data health. Counts of rows held: an item that two lines of "What to look for" find is held twice.</summary>
/// <param name="Reads">It is read now: nothing stands in the way.</param>
/// <param name="KeyRefusedOn">The day on which it refused the owner's key. Null: it did not.</param>
/// <param name="Rules">What the owner said about its rules. Null: not read yet. <see cref="RulesOn"/>: the day he said it, when known.</param>
/// <param name="CallsToday">Searches and key tests of the Tbilisi day; tokens and robots.txt are not counted.</param>
/// <param name="Limit">The owner's calls a day. <see cref="QuotaPerDay"/>: the source's own, <see cref="Quota"/> in words.</param>
/// <param name="LastFailureAt">The last call that failed or was refused, with <see cref="LastError"/>. Never an address or a key.</param>
/// <param name="Due">Lines of "What to look for" whose time to be read here has come. <see cref="Overdue"/>: of them waiting for one more round.</param>
/// <param name="Shown">Of <see cref="Held"/>, those that may be shown now. The others wait for their deletion.</param>
/// <param name="DeletedToday">Deleted today: past the hours their licence allows, or their listing ended (the earlier of the two).</param>
/// <param name="Paired">Offers that may be shown and that the owner said are the same as a Georgian product. Null: its copy is for display only (Best Buy).</param>
public sealed record AbroadSourceHealthDto(
    string Code, string Name, bool Enabled, bool Reads, AbroadAction Action, KeyStateDto Key, DateOnly? KeyRefusedOn, RulesAnswer? Rules, DateOnly? RulesOn,
    int CallsToday, int Limit, int QuotaPerDay, string Quota, DateTimeOffset? LastSuccessAt, DateTimeOffset? LastFailureAt, string? LastError,
    int Due, int Overdue, int Held, int Shown, int DeletedToday, int? Paired);

/// <summary>A market abroad in one line of Data today, and its sources.</summary>
/// <param name="Paired">Of all its sources.</param>
/// <param name="RateDay">The first day of the National Bank's dollar rate counted in landed prices. Null: none yet. <see cref="RateDaysOld"/>: days before today.</param>
/// <param name="Forwarder">The forwarder of the setting Import. <see cref="TariffAsOf"/>: the day of its tariff; null for "Other", the owner's own price.</param>
/// <param name="TariffOld">Its tariff is older than 90 days: it may have changed (section 15.2).</param>
public sealed record MarketHealthDto(
    string Code, string Name, bool On, IReadOnlyList<AbroadSourceHealthDto> Sources, int Held, int Shown, int DeletedToday, int Paired,
    DateOnly? RateDay, int? RateDaysOld, string Forwarder, DateOnly? TariffAsOf, int? TariffDaysOld, bool TariffOld);

// ---- US shops next to Georgian products (docs/PLAN_0.14.md, section 7) ----

/// <summary>
/// The part "US shops" of a product page (docs/PLAN_0.14.md, section 7.3): items the owner said are the same, and proposals by LEGO set number, maker code and
/// model; the 5 cheapest landed first. Asking prices, with their age; no US tax or shipping.
/// </summary>
/// <param name="ReadingOn">"Read US shops" is on. Off: the items kept grow old, no new ones come.</param>
/// <param name="ShopsKept">US shops that are read: kept, not stopped, not in a group switched off, read at least once.</param>
/// <param name="Total">Lines that fit, also beyond the 5.</param>
/// <param name="Shops">US shops of those lines.</param>
/// <param name="Notes">How US versions of this kind can differ.</param>
/// <param name="GeorgiaGel">The cheapest current new price of a Georgian shop, as USA vs Georgia sets a US line against it. Null: none, or no line.</param>
public sealed record UsShopBlockDto(
    bool MarketOn, bool ReadingOn, int ShopsKept, IReadOnlyList<AbroadLineDto> Lines, int Total, int Shops, DateOnly? RateDay, IReadOnlyList<string> Notes,
    decimal? GeorgiaGel = null);

/// <summary>Under a search: US shop items whose titles are like the words (pg_trgm), never a pair.</summary>
public sealed record UsShopFindDto(bool MarketOn, IReadOnlyList<AbroadOfferDto> Lines, DateOnly? RateDay);

/// <summary>"Same in the USA?" for US shop items, 20 at a time, keyed by the item id.</summary>
/// <param name="Next">Ask with after=Next for more. Null: no more.</param>
public sealed record UsShopPairsDto(bool MarketOn, IReadOnlyList<AbroadPairDto> Lines, long? Next);
