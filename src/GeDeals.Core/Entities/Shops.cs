using System.Text.Json;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using NpgsqlTypes;

namespace GeDeals.Core.Entities;

// New goods in shops (docs/TECHNICAL_SHOPS.md, section 3). Separate tables, so that nothing of a shop can reach the numbers of second-hand.

/// <summary>Who sells. A chain is one row, whatever site shows its prices.</summary>
public class Shop
{
    /// <summary>Primary key: "2nabiji", or the host of a shop that the customer brought.</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    /// <summary>Start page. Its host says which shop a saved page belongs to.</summary>
    public string? Url { get; set; }
    /// <summary>The site of the shop itself. Its price wins over what other sites say about this shop.</summary>
    public string? OwnSourceCode { get; set; }
    /// <summary>False: its prices are shown, and nothing is ever concluded from them.</summary>
    public bool Evidence { get; set; } = true;
    /// <summary>Its terms allow private use only, so it is never in "To resell".</summary>
    public bool PrivateUse { get; set; }
    /// <summary>The customer ticked "I looked at the rules of this shop".</summary>
    public DateTimeOffset? RulesSeenAt { get; set; }
}

/// <summary>One thing with one identity. Its facts are worked out from its items, see <see cref="Core.Shops.ShopIngestor"/>.</summary>
public class ShopProduct
{
    public long Id { get; set; }
    /// <summary>Only a real one, with 13 digits or 8.</summary>
    public string? Barcode { get; set; }
    /// <summary>"nike:io1058010" or "pricechek:v641645284315".</summary>
    public string? CodeKey { get; set; }
    /// <summary>Brand, kind, size and all other words. Not unique: then nothing joins by it.</summary>
    public string? NameKey { get; set; }
    /// <summary>The same model in other colours has the same.</summary>
    public string? ModelKey { get; set; }
    /// <summary>Code of shop-kinds.json.</summary>
    public required string KindCode { get; set; }
    public string? Brand { get; set; }
    public string? ModelCode { get; set; }
    public string? Colour { get; set; }
    /// <summary>What separates it from its neighbours, in English: "3.2%".</summary>
    public string? Detail { get; set; }
    public decimal? SizeAmount { get; set; }
    /// <summary>l, kg or piece.</summary>
    public string? SizeUnit { get; set; }
    public ShopAudience? ForWhom { get; set; }
    public ShopCondition Condition { get; set; }
    /// <summary>By the names of shop-facts.json (docs/PLAN_MARKET.md, section 5.1).</summary>
    public Dictionary<string, object> Facts { get; set; } = [];
    /// <summary>Brand, kind and facts by which other shops have the same thing. Not unique: what costs more than twice as much is not joined.</summary>
    public string? FactKey { get; set; }
    /// <summary>Products with the same <see cref="FactKey"/> that the customer said are something else.</summary>
    public long[] Apart { get; set; } = [];
    /// <summary>
    /// Brand, kind, model and memory of a new phone, tablet, smart-watch or console, from a title (<see cref="Core.Shops.ShopModels"/>). A guess: it only
    /// proposes a pair in "Same product?" and joins nothing. Not <see cref="ModelKey"/>, which folds lines of finds into one.
    /// </summary>
    public string? DeviceKey { get; set; }
    /// <summary>The customer said what it is, so no reading changes the kind.</summary>
    public bool KindChosen { get; set; }
    /// <summary>Titles, brand, code and the words of its kind, see <see cref="Core.Shops.ShopText"/>.</summary>
    public string SearchText { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public List<ShopItem> Items { get; set; } = [];
}

/// <summary>A product at one shop, read in one place. The history belongs to it, so a better matching rule breaks none.</summary>
public class ShopItem
{
    /// <summary><see cref="ReadOn"/> of a price that the customer saved from a page or typed.</summary>
    public const string Saved = "saved", Typed = "typed";

    public long Id { get; set; }
    public long ProductId { get; set; }
    public ShopProduct? Product { get; set; }
    public required string ShopCode { get; set; }
    public Shop? Shop { get; set; }
    /// <summary>Code of the source, or <see cref="Saved"/>, or <see cref="Typed"/>.</summary>
    public required string ReadOn { get; set; }
    public required string ExternalId { get; set; }
    /// <summary>The list of pages it was found in.</summary>
    public string? ListKey { get; set; }
    /// <summary>The page of <see cref="ListKey"/> where it was seen last. "Update now" asks that page (docs/PLAN_0.10.md, section 7.2). Null: not known yet.</summary>
    public short? ListPage { get; set; }
    /// <summary>As on the site, without phone numbers.</summary>
    public required string Title { get; set; }
    public string? Url { get; set; }

    // As read from this item. Raw pages are not kept, so these could not be found again.
    public string? Barcode { get; set; }
    public string? MakerCode { get; set; }
    public string? Brand { get; set; }
    public decimal? SizeAmount { get; set; }
    public string? SizeUnit { get; set; }
    public required string KindCode { get; set; }
    /// <summary>The category of the site, which decided the kind. Null also for what was read before version 0.8.</summary>
    public string? SiteKind { get; set; }
    /// <summary>
    /// The kind that <see cref="SiteKind"/> gave, when the title took the thing away from it: a hub is no laptop, a cake no bouquet. "Title and site disagree"
    /// lists these (docs/PLAN_0.10.md, section 6.3).
    /// </summary>
    public string? OverruledKind { get; set; }
    /// <summary>On pricechek.ge: the same thing in the shop itself, "alta:49161".</summary>
    public string? ShopRef { get; set; }

    public ShopCondition Condition { get; set; }
    /// <summary>The price of the cheapest of its variants.</summary>
    public bool PriceFrom { get; set; }
    /// <summary>The number of its parent in the shop. Its own number: it is a parent whose variants are stored one by one, so it is not shown beside them.</summary>
    public string? VariantOf { get; set; }
    /// <summary>So many are there, when the shop says it.</summary>
    public int? StockCount { get; set; }
    /// <summary>The short fields of the shop as they were read, so that better rules can be used for old goods too.</summary>
    public Dictionary<string, string> Attributes { get; set; } = [];
    /// <summary>Ads: the day that the site names.</summary>
    public DateOnly? PublishedOn { get; set; }
    /// <summary>What the shop asks, when that is not GEL. <see cref="Price"/> is worked out with the rate of the day of the look.</summary>
    public decimal? Asked { get; set; }
    public string? AskedIn { get; set; }

    /// <summary>Only such a price is compared with others, or is the reason for anything.</summary>
    public bool Compares => !PriceFrom && AskedIn is null && PriceFor != PriceFor.NotSaid && Condition is not (ShopCondition.Copy or ShopCondition.NotSaid);

    public ShopPlace Place { get; set; }
    public ShopStock Stock { get; set; }
    /// <summary>Empty: not known.</summary>
    public List<ShopItemSize> Sizes { get; set; } = [];
    public DateTimeOffset FirstSeenAt { get; set; }
    /// <summary>When it was last on a page, also without a price that is valid now.</summary>
    public DateTimeOffset SeenAt { get; set; }
    /// <summary>
    /// When the round of its list last stored it. What the round proves (a repeated page, a whole round) is judged by this and never by <see cref="SeenAt"/>,
    /// which "Update now" sets too (docs/PLAN_0.10.md, section 7.2).
    /// </summary>
    public DateTimeOffset? RoundSeenAt { get; set; }
    /// <summary>The Tbilisi day of the last look at its price.</summary>
    public DateOnly SeenOn { get; set; }
    /// <summary>Since this day we know that the site does not offer it any more. Every new look takes it away.</summary>
    public DateOnly? GoneOn { get; set; }

    // The newest price. The truth about the past is in ShopPrice.
    public decimal Price { get; set; }
    public PriceFor PriceFor { get; set; }
    /// <summary>What the shop says it was, only when it is higher. On pricechek.ge the earlier price that this site saw.</summary>
    public decimal? OldPrice { get; set; }
    public DateOnly? OfferFrom { get; set; }
    /// <summary>The last day, inclusive.</summary>
    public DateOnly? OfferUntil { get; set; }

    // The answer of the customer to "Check it first". It is about one price: another price asks again.
    public decimal? CheckedPrice { get; set; }
    /// <summary>With <see cref="CheckedPrice"/>: it is something else. Otherwise: it is right. Without it: <see cref="IsTwin"/>.</summary>
    public bool LeftOut { get; set; }

    /// <summary>
    /// The repair of version 0.10 left it out: a made-up number of a second way of reading, beside an item of the same shop and title with a real one
    /// (docs/PLAN_0.10.md, section 5.1). Its history stays; it is no line of its own. <see cref="Core.Shops.ShopQueries.NoTwin"/> is the same for the database.
    /// </summary>
    public bool IsTwin => LeftOut && CheckedPrice is null;

    /// <summary>So far from the middle price of its kind that it may be another thing or a wrong price.</summary>
    public bool IsFarFromKind => Facts.Exists(f => f.Code == ShopFactCode.FarFromKind);

    // Calculated.
    /// <summary>For one <see cref="Unit"/>, from the size.</summary>
    public decimal? UnitPrice { get; set; }
    /// <summary>l, kg, piece or m2.</summary>
    public string? Unit { get; set; }
    /// <summary>So cheap per unit that its size is probably wrong.</summary>
    public bool CheckSize { get; set; }
    public ShopVerdict Verdict { get; set; } = ShopVerdict.TooEarly;
    public List<ShopFact> Facts { get; set; } = [];
    /// <summary>The order "Best first": 1 is a good price, 6 is "Check it first".</summary>
    public short Rank { get; set; } = 5;
    public decimal RankPct { get; set; }

    public List<ShopPrice> Prices { get; set; } = [];
}

/// <summary>A time with the same price. A look with the same price only moves its end. Never deleted, except what the customer typed.</summary>
public class ShopPrice
{
    public long Id { get; set; }
    public long ItemId { get; set; }
    public ShopItem? Item { get; set; }
    public decimal Price { get; set; }
    public PriceFor PriceFor { get; set; }
    public decimal? OldPrice { get; set; }
    /// <summary>The shop named a higher old price.</summary>
    public bool Reduced { get; set; }
    public DateOnly? OfferFrom { get; set; }
    public DateOnly? OfferUntil { get; set; }
    /// <summary>The last day that the shop named when we first saw this price. A longer offer changes nothing here.</summary>
    public DateOnly? FirstOfferUntil { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    /// <summary>On how many Tbilisi days we looked.</summary>
    public int LookDays { get; set; }
    /// <summary>The longest time between two looks with this price. With more than <see cref="Core.Shops.ShopQueries.CurrentDays"/> nobody knows the days between.</summary>
    public short GapDays { get; set; }
    /// <summary>Of the price. What is not in GEL is never compared.</summary>
    public string Currency { get; set; } = Core.Shops.ShopMoney.Gel;
    /// <summary>It was the price of the cheapest variant.</summary>
    public bool PriceFrom { get; set; }
    /// <summary>Of the thing at that time.</summary>
    public ShopCondition Condition { get; set; }

    /// <summary>Only such prices of one item are compared with each other: the cheapest of several sizes says nothing about the price of one of them.</summary>
    public bool IsLike(ShopPrice other) => (PriceFor, Currency, PriceFrom, Condition) == (other.PriceFor, other.Currency, other.PriceFrom, other.Condition);
}

/// <summary>The stock of a thing on a day on which it changed.</summary>
public class ShopStockDay
{
    public long ItemId { get; set; }
    public DateOnly Day { get; set; }
    public ShopStock Stock { get; set; }
    public int? StockCount { get; set; }
}

/// <summary>
/// The owner's answer to a pair of "Same product?" (docs/PLAN_0.10.md, section 9.2): not the same, never asked again; or skipped, asked again after
/// <see cref="SkipUntil"/>. The smaller number is always <see cref="ProductA"/>.
/// </summary>
public class ShopNotSame
{
    public long ProductA { get; set; }
    public long ProductB { get; set; }
    public DateTimeOffset SaidAt { get; set; }
    /// <summary>Null: not the same. Else skipped: the pair comes again on this day.</summary>
    public DateOnly? SkipUntil { get; set; }
}

/// <summary>The customer said where this category of a shop belongs (docs/PLAN_MARKET.md, section 5.2).</summary>
public class SiteKindChoice
{
    public required string SourceCode { get; set; }
    public required string SiteKind { get; set; }
    public required string KindCode { get; set; }
    public DateTimeOffset ChosenAt { get; set; }
}

/// <summary>One row for each product or listing that is worth showing, with everything that lists ask (docs/PLAN_MARKET.md, section 6.2).</summary>
public class Find
{
    public long Id { get; set; }
    /// <summary>Exactly one of product and listing.</summary>
    public long? ProductId { get; set; }
    public long? ListingId { get; set; }
    public required string KindCode { get; set; }
    public ShopCondition Condition { get; set; }
    public string? Brand { get; set; }
    public string[] Shops { get; set; } = [];
    /// <summary>In stock or not said.</summary>
    public string[] Sizes { get; set; } = [];
    public bool SizesSure { get; set; }
    public ShopAudience? ForWhom { get; set; }
    public decimal Price { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Unit { get; set; }
    public bool PriceFrom { get; set; }
    public decimal? Asked { get; set; }
    public string? AskedIn { get; set; }
    /// <summary>Sold out, or not offered any more. With the two days below it says whether the price is one of today.</summary>
    public bool Gone { get; set; }
    /// <summary>The shop says that it is so much lower. 0 when only pricechek.ge says it. Null: it is no offer.</summary>
    public decimal? OfferPct { get; set; }
    /// <summary>How many are known now, at all shops together.</summary>
    public short Prices { get; set; }
    /// <summary>A jacket in 12 colours is one line of a list.</summary>
    public string? ModelKey { get; set; }
    public short Rank { get; set; }
    public decimal RankPct { get; set; }
    /// <summary>Below a tenth of the middle price of its kind: probably something for it, so it comes last in "Best first" (docs/PLAN_0.10.md, section 6.2).</summary>
    public bool CheapForKind { get; set; }
    public DateOnly SeenOn { get; set; }
    public DateOnly? OfferUntil { get; set; }
    public Dictionary<string, object> Facts { get; set; } = [];
    public required NpgsqlTsVector Words { get; set; }
    public decimal? GapGel { get; set; }
    public decimal? GapPct { get; set; }
    public ResellReason? GapReason { get; set; }
}

public enum NicheState { Begin, Watch, Early }

/// <summary>A narrow group of goods with signs that it is worth buying and selling (docs/PLAN_MARKET.md, section 8). Filled in part C, each time from the beginning.</summary>
public class Niche
{
    /// <summary>"construction-sets|brand=lego|theme=technic".</summary>
    public required string Key { get; set; }
    public required string KindCode { get; set; }
    public Dictionary<string, object> Facts { get; set; } = [];
    /// <summary>NicheSign[].</summary>
    public JsonElement Signs { get; set; }
    /// <summary>NicheDoubt[].</summary>
    public JsonElement Against { get; set; }
    /// <summary>NicheIdea[]: what can be bought today and leaves something, the cheapest first.</summary>
    public JsonElement Ideas { get; set; }
    public int Goods { get; set; }
    public int Sellers { get; set; }
    public decimal? BeginGel { get; set; }
    public decimal? LeftOverGel { get; set; }
    public decimal? MostToPayGel { get; set; }
    public decimal? LowestGel { get; set; }
    /// <summary>The thing of <see cref="LowestGel"/> and <see cref="MostToPayGel"/>.</summary>
    public long? LowestProductId { get; set; }
    public NicheState State { get; set; }
    public DateOnly? EarlyUntil { get; set; }
    public DateOnly CalculatedOn { get; set; }
    public DateOnly FirstShownOn { get; set; }
}

/// <summary>What the customer said about a niche. It stays when the niches are calculated again.</summary>
public class NicheMark
{
    public required string Key { get; set; }
    public bool Followed { get; set; }
    public bool Hidden { get; set; }
    /// <summary>NicheTold: what the last message said.</summary>
    public JsonElement Told { get; set; }
}

/// <summary>
/// The money brief of one day and period (docs/PLAN_0.9.md, section 8.3), as it was shown. Kept 60 days. It is also the memory of what niches looked like,
/// which nothing else keeps.
/// </summary>
public class Brief
{
    public DateOnly Day { get; set; }
    public Dtos.BriefPeriod Period { get; set; }
    public DateTimeOffset MadeAt { get; set; }
    /// <summary>The brief and what the next one compares with.</summary>
    public JsonElement Content { get; set; }
}

/// <summary>Where the reading of one list of pages of a shop is.</summary>
public class ShopListState
{
    public required string SourceCode { get; set; }
    public required string Key { get; set; }
    /// <summary>What it mostly brings.</summary>
    public string? KindCode { get; set; }
    public int NextPage { get; set; } = 1;
    public int? TotalPages { get; set; }
    public DateOnly? RoundDoneOn { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    /// <summary>So many pages one after the other did not work and were left out.</summary>
    public int LeftOut { get; set; }
    /// <summary>There is more than we read.</summary>
    public bool Cut { get; set; }

    // What a round proves (docs/TECHNICAL_SHOPS.md, section 8). A round is whole when every page of the list was read.
    /// <summary>When its first page was asked. Null: this round has a gap.</summary>
    public DateTimeOffset? RoundBeganAt { get; set; }
    /// <summary>Of the last round, when it was whole.</summary>
    public DateTimeOffset? WholeBeganAt { get; set; }
    /// <summary>What was not seen since then is not in this list any more. For the page of one product: since then it is not there.</summary>
    public DateTimeOffset? ProofBeganAt { get; set; }

    /// <summary>Cards of this round so far, also without a price.</summary>
    public int RoundCards { get; set; }
    /// <summary>Of the last whole round. With fewer than half of them the next one proves nothing.</summary>
    public int? WholeCards { get; set; }

    // Where the site sends the list (docs/PLAN_0.10.md, section 4.1).
    /// <summary>The address that its first page moved to for good. On the same site it is asked there; on another one the list is out of the round.</summary>
    public string? MovedTo { get; set; }
    /// <summary>Without <see cref="MovedTo"/>: its first page was sent home or to another list for good on that day, once. A second day closes it.</summary>
    public DateTimeOffset? MovedAt { get; set; }
    /// <summary>It moved to the home page or to another list, or the customer left it out. Never asked again; its goods keep their history.</summary>
    public DateOnly? ClosedOn { get; set; }

    /// <summary>Not read in the rounds: closed, or sent to another site.</summary>
    public bool IsOut(string baseUrl) => ClosedOn is not null || (MovedTo is not null && ShopMoves.OnOtherSite(baseUrl, MovedTo));
}

/// <summary>A line of "My list": follow it, and tell me when it costs this, when it is a good price, or at any fall.</summary>
public class ShopTarget
{
    public int Id { get; set; }
    /// <summary>Exactly one of product and kind.</summary>
    public long? ProductId { get; set; }
    public ShopProduct? Product { get; set; }
    public string? KindCode { get; set; }
    public string? Brand { get; set; }
    public decimal? SizeAmount { get; set; }
    public string? SizeUnit { get; set; }
    /// <summary>Clothes and shoes: in stock in this size, as the shop writes it.</summary>
    public string? SizeName { get; set; }
    /// <summary>Clothes and shoes: women, men or children. Goods for women and men are for both.</summary>
    public ShopAudience? ForWhom { get; set; }
    public string? ShopCode { get; set; }
    public Shop? Shop { get; set; }
    public bool GoodPrice { get; set; }
    /// <summary>At each new lowest price since it began.</summary>
    public bool AnyFall { get; set; }
    /// <summary>Null with <see cref="GoodPrice"/>, and when it is only followed.</summary>
    public decimal? Amount { get; set; }
    /// <summary>The amount is for one litre, kilo or piece of the kind.</summary>
    public bool PerUnit { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>What was told, or was there when the line was made. One for each item.</summary>
    public List<ShopTold> Told { get; set; } = [];
    /// <summary>At the last look.</summary>
    public bool Reached { get; set; }
    /// <summary>The cheapest that fitted when it began, in the measure of the line. Null: there was none.</summary>
    public decimal? StartPrice { get; set; }
    /// <summary>What the customer typed or saved nobody reads again. After so many days the app asks for a look: 3, 7 or 14.</summary>
    public short? LookAgainDays { get; set; }
    /// <summary>1 to 12: say it once in this month of each year.</summary>
    public short? RemindMonth { get; set; }
}

/// <param name="Price">In the measure of the line: for the piece, or for the unit.</param>
public sealed record ShopTold(long ItemId, decimal Price, DateTimeOffset At);
