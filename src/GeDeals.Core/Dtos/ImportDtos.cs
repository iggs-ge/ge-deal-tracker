using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

// The landed price in lari of a price abroad, and the rules it is counted by (docs/PLAN_0.11.md, section 5).

public enum LandedPart { Item, UsTax, UsShipping, Freight, Insurance, Handling, Duty, Vat, StateFee, Clearance }

/// <summary>Where a part comes from: the law or a state body, the source of the offer, the owner, the forwarder's own page, or a setting.</summary>
public enum PartFrom { Official, Source, You, Forwarder, Setting }

/// <summary>To resell: every tax and fee is counted. Own: the 300 ₾ limit applies.</summary>
public enum LandedUse { Resell, Own }

/// <param name="Name">In words, with its numbers: "Freight, 1.0 kg × 9.95 $".</param>
/// <param name="Usd">The part in dollars, when it is counted in dollars.</param>
/// <param name="Estimate">A guess, not a published number. <see cref="Why"/> says what was guessed.</param>
/// <param name="Why">Where it comes from, in words: "USA2Georgia, tariff of 7 Dec", "Tax Code Art. 164-1, 166".</param>
public sealed record LandedPartDto(LandedPart Part, string Name, decimal Gel, decimal? Usd, PartFrom From, bool Estimate, string Why);

/// <param name="From">At the soonest; <see cref="To"/> at the latest. Always an estimate.</param>
/// <param name="HolidaysCounted">False: a year on the way has no list of holidays.</param>
public sealed record ArrivalDto(DateOnly From, DateOnly To, bool HolidaysCounted);

/// <summary>The landed price in Tbilisi of one parcel, for one use (docs/PLAN_0.11.md, sections 5.2 and 5.3).</summary>
/// <param name="CustomsValueGel">Item, US tax and shipping, freight and insurance. Null: the weight is not known.</param>
/// <param name="Exempt">Free of duty (and of VAT until 2028) as a parcel for own use.</param>
/// <param name="ExemptWhy">Why it is or is not free, in words.</param>
/// <param name="TotalGel">Null: the weight is not known (<see cref="Missing"/>).</param>
/// <param name="RateDaysOld">Days from the rate's first day to the day counted.</param>
/// <param name="Estimates">How many parts are estimates.</param>
/// <param name="Missing">What stops a total: "Weight not known: choose it".</param>
public sealed record LandedDto(
    LandedUse Use, IReadOnlyList<LandedPartDto> Parts, decimal? CustomsValueGel, bool Exempt, string ExemptWhy, decimal? TotalGel,
    decimal Rate, DateOnly RateDay, int RateDaysOld, ArrivalDto? Arrives, int Estimates, IReadOnlyList<string> Notes, string? Missing,
    decimal? Kg, IReadOnlyList<decimal>? BoxCm, string Forwarder);

/// <summary>"Cost of a US price": what the owner saw in a US shop himself. Nothing is read and nothing is stored.</summary>
/// <param name="ShippingUsd">From the list of US shipping. Null: the setting.</param>
/// <param name="Kind">A kind of the kind list.</param>
/// <param name="WeightKg">From the list of weights. Null: the owner's weight of the kind, else our guess.</param>
/// <param name="BoxCm">From the list of boxes. Null: with the weight given, none; else the kind's.</param>
public sealed record ImportCostInputDto(decimal PriceUsd, decimal? ShippingUsd, string Kind, decimal? WeightKg = null, IReadOnlyList<int>? BoxCm = null);

/// <summary>Both uses of one price. Which of them the page shows is <see cref="ImportSettings.TaxesFor"/>.</summary>
public sealed record ImportCostDto(LandedDto Resell, LandedDto Own, TaxesFor Show);

public sealed record ImportRuleDto(string Code, string Topic, string Says, string Source, string? Url, bool Official, DateOnly Checked);

/// <param name="State">"Delaware (…)", "not known".</param>
/// <param name="UsdPerKg">Null: not published (the forwarder "other": the owner's).</param>
/// <param name="Weighs">How the weight is charged, in words.</param>
/// <param name="Fees">Handling and clearance, in words.</param>
/// <param name="Days">Days to Tbilisi, in words.</param>
public sealed record ForwarderDto(
    string Code, string Name, string State, bool TaxFree, decimal? UsdPerKg, string Weighs, string Fees, string Days, DateOnly? AsOf, string Source, string? Url);

/// <param name="Default">Our guess; <see cref="Yours"/>: the owner's choice when he made one.</param>
public sealed record KindWeightDto(string Kind, string Name, ParcelSize? Default, ParcelSize? Yours, string? Note);

/// <param name="Checked">False: the heading was not checked, so the highest rate is counted.</param>
public sealed record KindDutyDto(string Kind, string Name, string Hs, decimal DutyPct, bool Checked);

/// <summary>"How we count", and every list of Import costs.</summary>
/// <param name="Weights">The kinds with our guess or the owner's weight.</param>
/// <param name="HolidayYears">Years whose public holidays are known.</param>
public sealed record ImportRulesDto(
    DateOnly Read, decimal LimitGel, decimal LimitKg, decimal VatPct, DateOnly VatExemptUntil, decimal UncheckedDutyPct,
    IReadOnlyList<ImportRuleDto> Rules, IReadOnlyList<ForwarderDto> Forwarders, IReadOnlyList<KindWeightDto> Weights, IReadOnlyList<KindDutyDto> Duties,
    IReadOnlyList<decimal> KgList, IReadOnlyList<IReadOnlyList<int>> Boxes, IReadOnlyList<decimal> ShippingUsd, IReadOnlyList<decimal> InsurancePct,
    IReadOnlyList<decimal> PerKg, IReadOnlyList<decimal> SalesTaxPct, IReadOnlyList<int> HolidayYears, IReadOnlyList<string> NotCounted);


// Buy in the USA, sell in Georgia (docs/PLAN_0.11.md, section 8). Differences between a US asking price with estimated costs and Georgian asking prices: never a profit.

/// <summary>
/// Why a product paired with a US offer is no idea from the USA. Kind: never an idea in Georgia either. Large: needs a car or a van, not allowed. NoWeight: the
/// weight of its kind is not known. NoLimit: no current Georgian shop price. CannotSay: a US offer that is not new, and no Georgian second-hand price.
/// NotCareful: "Careful" takes only pairs by a shop's code with a checked duty. FarApart: "Careful", more than 40% apart. LimitBelow: the Georgian price is not
/// above the landed cost. TooLittle: less left over than the smallest difference or the share of the risk. Question: a cheaper Georgian price waits for "Check
/// it first", so the cheapest sure one is no selling price yet (as a question of Georgian ideas).
/// </summary>
public enum ImportFell { Kind, Large, NoWeight, NoLimit, CannotSay, NotCareful, FarApart, LimitBelow, TooLittle, Question }

/// <summary>Where the selling price comes from: the cheapest Georgian shop, or what used ones are asked for in Georgian ads.</summary>
public enum ImportSellFrom { Shop, SecondHand }

/// <summary>One idea from the USA: a Georgian product, its US offer and the landed cost to resell as the buying price (docs/PLAN_0.11.md, section 8.1).</summary>
/// <param name="Offer">The first offer in the source's own order that passes the rules, never the cheapest picked by us.</param>
/// <param name="Way">How the offer belongs to the product: the owner's "Same", or a shop's code.</param>
/// <param name="Why">How it belongs, in words.</param>
/// <param name="Landed">To resell, one piece: every part, and which are estimates.</param>
/// <param name="Limit">The cheapest current new Georgian shop price of the product: nobody pays a reseller more. Its age is its <c>Price.SeenAt</c>.</param>
/// <param name="SellFor">For one piece.</param>
/// <param name="SellLessPct">So much less than the Georgian shop asks ("Careful"). 0: just that.</param>
/// <param name="LeftOver">If one piece sells at <paramref name="SellFor"/>, with the saved costs and fee. Never a profit.</param>
/// <param name="Ratio">Left over for each 100 lari tied up, in percent.</param>
/// <param name="Arrives">If bought today. Always an estimate.</param>
/// <param name="Against">Always some: the estimates, no Georgian warranty, how US versions differ, the price moves while the parcel travels, parcels added up.</param>
/// <param name="JudgeOn">From this day our own history can say whether the Georgian price is its usual one. Null: it can, or we cannot say.</param>
/// <param name="Category">Second-hand category of a purchase of this: its costs count.</param>
public sealed record ImportIdeaDto(
    AbroadOfferDto Offer, PairWay Way, string? Why, LandedDto Landed, ShopLineDto Limit, decimal SellFor, ImportSellFrom SellFrom, decimal SellLessPct,
    decimal CostsGel, decimal SellingFeePct, decimal BreakEven, decimal LeftOver, decimal Ratio, ArrivalDto Arrives, IReadOnlyList<string> Against,
    DateOnly? JudgeOn, string Category, SecondHandDto? SecondHand);

/// <summary>So many paired products fell out for this reason: the first offer of each, in the source's order.</summary>
public sealed record ImportFellDto(ImportFell Code, int Count);

/// <summary>"From the USA" of Buy to resell: the most left over first.</summary>
/// <param name="MarketOn">The USA is switched on. Off: nothing else is said.</param>
/// <param name="RateDay">The first day of the dollar rate. Null: no rate, so no landed cost and no idea.</param>
/// <param name="Compared">US offers that may be shown now and may be used for ideas (eBay; Best Buy's copy is for display only).</param>
/// <param name="Paired">Georgian products with such an offer paired with them.</param>
/// <param name="FellOut">Why the others are no ideas, the most first.</param>
/// <param name="CostsSet">The owner set costs for goods of shops. Without them every number is before costs.</param>
public sealed record ImportIdeasDto(
    bool MarketOn, DateOnly? RateDay, NicheRisk Risk, IReadOnlyList<ImportIdeaDto> Ideas, int Total, int Page, int PageSize, int Compared, int Paired,
    IReadOnlyList<ImportFellDto> FellOut, bool CostsSet);
