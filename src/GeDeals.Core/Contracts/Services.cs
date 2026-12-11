using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Core.Contracts;

// What the host (GeDeals.Api) calls in the other projects. All are registered as scoped services.

/// <param name="RunIds">One collection_runs row per source.</param>
public sealed record CollectionResult(IReadOnlyList<int> RunIds, int NewCount, int ChangedCount, int RemovedCount);

/// <summary>Implemented in GeDeals.Collectors. Site errors are recorded in collection_runs, not thrown.</summary>
public interface ICollectionService
{
    /// <summary>Reads the newest listings of the target on each of its enabled, unblocked sources.</summary>
    /// <param name="atOnce">The customer pressed "Run now": the pages of the day are not spread (DailyPages.Free).</param>
    Task<CollectionResult> RunFocusTargetAsync(int focusTargetId, bool atOnce, CancellationToken ct);

    /// <summary>Continues the rolling sweep. Does nothing when today's page cap is used up.</summary>
    Task<CollectionResult> SweepFocusTargetAsync(int focusTargetId, CancellationToken ct);

    /// <summary>
    /// Reads one small slice of the whole market: the source category that waits longest, on each usable source that has pages left.
    /// No runs in the result: nothing was due.
    /// </summary>
    Task<CollectionResult> RotateAsync(CancellationToken ct);

    /// <summary>Asks the sites directly about listings not seen for a while, within the daily limit.</summary>
    Task<CollectionResult> CheckMissingListingsAsync(CancellationToken ct);

    /// <summary>Loads makes, districts, part types and so on into catalog_options where the site offers them.</summary>
    /// <returns>The run of every site that refused, for the health check.</returns>
    Task<IReadOnlyList<int>> RefreshCatalogAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors. "Check now" (docs/TECHNICAL.md, section 4.13).</summary>
public interface ILiveCheckService
{
    /// <summary>What a check would ask. Calls no site.</summary>
    Task<LiveCheckEstimateDto> EstimateAsync(ProductQuery query, CancellationToken ct);

    /// <summary>Reads the sites, page by page, until enough is read, the user stops it, or a limit is reached.</summary>
    Task<CollectionResult> RunAsync(int liveCheckId, CancellationToken ct);

    /// <summary>Moves the temporary listings of the check into the history and follows the product. Null: the results are gone.</summary>
    /// <returns>The id of the focus target.</returns>
    Task<int?> KeepAsync(int liveCheckId, int refreshMinutes, bool alerts, CancellationToken ct);

    /// <summary>Removes the temporary listings of checks that are older than their time.</summary>
    Task DeleteExpiredAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors. "Save this page" (docs/TECHNICAL.md, section 4.15). Calls no site.</summary>
public interface IPageImportService
{
    /// <summary>The site of an address of a page. Null: not one that can be saved from.</summary>
    string? SourceOf(string url);

    /// <summary>What can be stored of a page that the user has open, and stores it when they want it.</summary>
    Task<PageImportResult> ImportAsync(PageImportInputDto input, CancellationToken ct);

    /// <summary>The user answered wrong about the sorting. The listings and their prices stay.</summary>
    Task<PageImportTakenBack> TakeBackAsync(PageImportTakeBackDto input, CancellationToken ct);
}

/// <param name="Counts">What is true now for the listings that were asked about.</param>
/// <param name="Categories">The kinds of product that must be calculated again, completely: no listing was seen.</param>
public sealed record PageImportTakenBack(IReadOnlyList<PageImportCountDto> Counts, IReadOnlyList<string> Categories);

/// <param name="Page">Null: see <paramref name="Problem"/>.</param>
/// <param name="Categories">The kinds of product that need new advice.</param>
public sealed record PageImportResult(PageImportDto? Page, PageImportProblem? Problem, IReadOnlyList<string> Categories);
/// <summary>NotAnswered: the customer has to say whether the page was sorted by price. Busy: something else stored the same listings at this moment.</summary>
public enum PageImportProblem { NoRate, NotAnswered, Busy }

/// <summary>Implemented in GeDeals.Collectors. Official sources behind the suggestions (section 7.9).</summary>
public interface IEvidenceCollector
{
    /// <summary>Asks the official sources for what is due and stores new answers in external_facts.</summary>
    /// <returns>One run per source that was asked.</returns>
    Task<CollectionResult> RefreshAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors.</summary>
public interface IRateService
{
    /// <summary>Stores the NBG rates that apply today (Tbilisi). Records a Rates run.</summary>
    Task RefreshAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IValuationService
{
    /// <summary>Groups listings, writes today's market prices and listing valuations. Category null = every valued one.</summary>
    /// <param name="everything">
    /// True when the rules of the calculation changed (costs, settings) and once a day. False after a reading: only families with a
    /// listing that was seen, changed or removed since their last calculation.
    /// </param>
    Task RecomputeAsync(string? category, bool everything, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. Read-only answers for the screens.</summary>
public interface IAdvisorService
{
    /// <summary>Null when the listing does not exist.</summary>
    Task<BuyPlanDto?> GetBuyPlanAsync(long listingId, CancellationToken ct);
    /// <summary>Listings the market price of this listing is based on, closest price first.</summary>
    Task<IReadOnlyList<ListingSummaryDto>> GetComparablesAsync(long listingId, int take, CancellationToken ct);
    /// <summary>Groups with the most comparables first.</summary>
    Task<PagedDto<MarketGroupDto>> GetMarketGroupsAsync(string? category, string? search, int page, int pageSize, CancellationToken ct);
    Task<MarketGroupDetailDto?> GetMarketGroupAsync(int groupId, int days, CancellationToken ct);
}

/// <param name="MaxSize">The hardest to move that is still fine: Small, Medium or Large. Null: everything, also vehicles and property.</param>
/// <param name="CategoryCode">Only below this node.</param>
public sealed record DiscoverQuery(decimal? BudgetGel, string? City, ItemSize? MaxSize, string? CategoryCode);

/// <summary>Implemented in GeDeals.Valuation. Read-only answers about products (sections 7.5 to 7.7).</summary>
public interface IProductService
{
    Task<SearchDto> SearchAsync(string text, CancellationToken ct);
    /// <summary>Null when the category does not exist.</summary>
    Task<ProductViewDto?> GetProductAsync(ProductQuery query, CancellationToken ct);
    Task<DiscoverDto> DiscoverAsync(DiscoverQuery query, CancellationToken ct);
    /// <summary>Null when the check does not exist.</summary>
    Task<LiveCheckResultDto?> GetLiveCheckResultAsync(int liveCheckId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. "Check a deal" (section 7.8).</summary>
public interface IDealCheckService
{
    /// <summary>Calculated now from collected listings and the customer's own prices. Null when it does not exist.</summary>
    Task<DealCheckDto?> GetAsync(int dealCheckId, CancellationToken ct);
    /// <summary>The buy plan of a collected listing with costs for this item only. Saves nothing.</summary>
    Task<BuyPlanDto?> PlanWithCostsAsync(long listingId, IReadOnlyList<CostItem>? costs, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. Reads external_facts and the customer's ticks (section 7.9).</summary>
public interface IEvidenceService
{
    Task<IReadOnlyList<EvidenceDto>> ForProductAsync(ProductQuery query, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ForListingAsync(long listingId, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ForDealCheckAsync(int dealCheckId, CancellationToken ct);
    /// <summary>Exactly one of the two ids.</summary>
    Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(long? listingId, int? dealCheckId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IRuleService
{
    /// <summary>Refreshes focus_matches, records new deals and their alerts. Returns the number of new deals.</summary>
    Task<int> EvaluateAsync(int focusTargetId, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation.</summary>
public interface IAlertService
{
    /// <summary>True when a bot token and chat id are configured. Does not call Telegram.</summary>
    bool TelegramConnected { get; }

    /// <summary>Records a health alert when the given runs failed, were blocked or suddenly returned nothing.</summary>
    Task CheckHealthAsync(IReadOnlyList<int> runIds, CancellationToken ct);

    /// <summary>
    /// The daily line of sites that stopped (docs/PLAN_0.13.md, section 7.2): one silent alert "healthDay" naming the sites whose trouble is new since
    /// yesterday, only when there is one. Health alerts are never sent one by one.
    /// </summary>
    Task TellSitesAsync(IReadOnlyList<string> newProblemSites, CancellationToken ct);
}

// Shops with new goods (docs/TECHNICAL_SHOPS.md). Implemented in GeDeals.Valuation.

public interface IShopPriceService
{
    /// <summary>Verdicts, facts and order of everything that these products cost, and their rows in the lists. Null: all products, after a change of the settings.</summary>
    Task RecalculateAsync(IReadOnlyCollection<long>? productIds, CancellationToken ct);

    /// <summary>The second-hand listings in the lists. After each valuation.</summary>
    /// <param name="everything">Also those that did not change.</param>
    Task WriteListingsAsync(bool everything, CancellationToken ct);

    /// <summary>The table behind all lists was made by another version, so all products are judged again.</summary>
    Task<bool> FindsAreOldAsync(CancellationToken ct);

    /// <summary>Once a day: only what changes by time alone, because offers end and prices get old. Everything else was judged at its last look.</summary>
    Task RecalculateDueAsync(CancellationToken ct);
}

public interface IShopTargetService
{
    /// <summary>Looks at all lines of "My list" and tells what is new. After each reading, and after <see cref="IShopPriceService.RecalculateAsync"/>.</summary>
    Task EvaluateAsync(CancellationToken ct);

    /// <summary>A line that was made, changed or switched on again: what is true already is no news.</summary>
    Task StartAsync(ShopTarget target, CancellationToken ct);
}

/// <summary>What <c>GET /shops/prices</c> can ask for. Null: any.</summary>
/// <param name="Shop">One code, or several.</param>
/// <param name="Brand">One brand, or several.</param>
/// <param name="Size">"2 l", a size as the shop writes it, or "my" for the sizes of the settings.</param>
/// <param name="Mine">Only what the customer wants to see. Null: in lists without a kind and words.</param>
/// <param name="Order">best, unit, price, ends, difference or discount. Null: unit when the kind has one, else best.</param>
public sealed record ShopPriceQuery(
    string? Kind = null, string? Part = null, string? Q = null, string? Shop = null, string? Brand = null, string? Size = null, ShopAudience? For = null,
    PriceFor? PriceFor = null, decimal? Min = null, decimal? Max = null, bool Offers = false, DateOnly? ValidOn = null, bool? Mine = null, string? Model = null,
    string? Order = null, int Page = 1)
{
    /// <summary>Stands between several values.</summary>
    public const char Or = '|';

    /// <summary>Only these products. Internal: the price drops of saved searches (docs/PLAN_0.13.md, section 7.2); the API has no such filter.</summary>
    public IReadOnlyCollection<long>? ProductIds { get; init; }
}

/// <param name="Money">For one piece.</param>
/// <param name="Evidence">OtherShop, OwnHistory or SeenBefore.</param>
/// <param name="Min">The smallest difference.</param>
/// <param name="Sort">best, difference, pct, price or seen.</param>
/// <param name="Niche">Key of a niche: only its goods.</param>
/// <param name="Risk">Null: the saved one of the niches.</param>
public sealed record ImportQuery(decimal? Money = null, NicheRisk? Risk = null, string? Kind = null, string? Niche = null, int Page = 1);

/// <param name="Kind">A kind code that exists. Null: all kinds.</param>
/// <param name="Source">us-shops (the default), ebay-us, or bestbuy (display only): docs/PLAN_0.14.md, section 7.5.</param>
public sealed record UsaQuery(LandedUse Use = LandedUse.Resell, string? Kind = null, int Page = 1, string Source = UsaQuery.UsShops)
{
    public const string UsShops = "us-shops";
}

/// <summary>Implemented in GeDeals.Valuation. Ideas from the USA (docs/PLAN_0.11.md, section 8.1). Calls no site and changes nothing.</summary>
public interface IImportService
{
    Task<ImportIdeasDto> GetIdeasAsync(ImportQuery query, CancellationToken ct);

    /// <summary>USA vs Georgia (docs/PLAN_0.12.md, section 12). <paramref name="ebay"/> is passed back as it is.</summary>
    Task<DashboardUsaDto> GetBoardAsync(UsaQuery query, UsaEbayDto ebay, CancellationToken ct);
}

/// <param name="PageSize">Lines of a page. The app asks 20; the lines of "What to look for in the USA" ask all ideas at once.</param>
public sealed record ResellQuery(decimal? Money = null, string? Kind = null, ResellReason? Evidence = null, decimal? Min = null, string? Sort = null, int Page = 1, string? Niche = null, int PageSize = 20);

public enum NicheAction { Follow, Unfollow, Hide, Show }

/// <summary>Implemented in GeDeals.Valuation. Niches of "Buy to resell" (docs/PLAN_MARKET.md, section 8). Calls no site.</summary>
public interface INicheService
{
    /// <summary>Works out all niches again and tells about followed ones. Returns how many there are.</summary>
    Task<int> CalculateAsync(CancellationToken ct);
    /// <param name="choices">Null: the saved ones.</param>
    Task<NichesDto> GetAsync(NicheChoices? choices, CancellationToken ct) => GetAsync(choices, false, ct);
    /// <param name="choices">Null: the saved ones.</param>
    /// <param name="hidden">Only those that the customer hid, so that they can be brought back.</param>
    Task<NichesDto> GetAsync(NicheChoices? choices, bool hidden, CancellationToken ct);
    /// <summary>With all its ideas. Null: no such niche now.</summary>
    Task<NicheDto?> GetOneAsync(string key, CancellationToken ct);
    Task<NicheChoices> SaveChoicesAsync(NicheChoices choices, CancellationToken ct);
    /// <summary>False: the niche is not known.</summary>
    Task<bool> MarkAsync(string key, NicheAction action, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. "Buy to resell" (docs/PLAN_0.8.md, section 4). Calls no site and changes nothing.</summary>
public interface IResellService
{
    Task<ResellIdeasDto> GetIdeasAsync(ResellQuery query, CancellationToken ct);
    /// <summary>Empty without numbers of Geostat.</summary>
    Task<SeasonsDto> GetSeasonsAsync(CancellationToken ct);
    Task<ResaleSumDto> CalculateAsync(ResaleSumInputDto input, CancellationToken ct);
    /// <summary>The cheapest sure price of each of these products. Without those that have none.</summary>
    Task<IReadOnlyDictionary<long, ShopNowDto>> ShopsNowAsync(IReadOnlyCollection<long> productIds, CancellationToken ct);
    /// <summary>What used ones of the same model are asked for (docs/PLAN_0.9.md, section 5). Null: the product does not exist.</summary>
    Task<SecondHandDto?> SecondHandAsync(long productId, CancellationToken ct);
    /// <summary>Of each of these products that exists.</summary>
    Task<IReadOnlyDictionary<long, SecondHandDto>> SecondHandsAsync(IReadOnlyCollection<long> productIds, CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. My plans and purchases with the facts of "Hold or sell" (docs/PLAN_0.9.md, section 6). Calls no site.</summary>
public interface IFlipService
{
    /// <summary>All flips with shop prices, second-hand prices and the facts of each purchase with pieces left.</summary>
    Task<FlipsDto> ListAsync(CancellationToken ct);
    /// <summary>One of <see cref="ListAsync"/>. Null: it does not exist.</summary>
    Task<FlipDto?> OneAsync(int id, CancellationToken ct);
    /// <summary>The messages breakEven and sellBy of open purchases. After shop prices were judged, and on a new day.</summary>
    Task TellAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. "Help me sell" (docs/PLAN_0.13.md, section 9). Calls no site and never posts.</summary>
public interface ISellService
{
    /// <summary>The price range, the ad text of his saved choices and the sites, for a purchase with pieces left. Writes nothing.</summary>
    Task<SellDto> AnswerAsync(Flip flip, CancellationToken ct);
    /// <summary>Saves his choices on the tracked purchase, his note without phone numbers, and answers with them.</summary>
    Task<SellDto> SaveAsync(Flip flip, SellFactsDto facts, CancellationToken ct);
}

/// <param name="Saved">Null: the mix of now differs from the one that was shown, and nothing was saved.</param>
/// <param name="ProductIds">Of the saved plans, to track them.</param>
public sealed record BudgetSaved(BudgetPlansDto? Saved, BudgetDto Now, IReadOnlyList<long> ProductIds);

/// <summary>Implemented in GeDeals.Valuation. "New chances" (docs/PLAN_0.9.md, section 7). Calls no site.</summary>
public interface IChanceService
{
    /// <summary>Messages of new ideas that fit the saved choices of the budget, when switched on. After shop prices were judged; at most once an hour.</summary>
    Task TellAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. The money brief (docs/PLAN_0.9.md, section 8). Calls no site.</summary>
public interface IBriefService
{
    /// <summary>The message comes with the first run of the worker from this hour in Tbilisi.</summary>
    public const int MorningHour = 8;

    /// <summary>The stored brief of today, or a new one that is stored.</summary>
    Task<BriefDto> GetAsync(BriefPeriod period, CancellationToken ct);
    /// <summary>From 08:00 in Tbilisi: the message of today, as chosen in Settings, once a day; Week only on a Monday. Nothing when the brief is empty. Drops briefs older than 60 days.</summary>
    Task SendAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. "Spend my budget" (docs/PLAN_0.9.md, section 4). Calls no site.</summary>
public interface IBudgetService
{
    /// <param name="without">Products that the customer left out of this mix.</param>
    Task<BudgetDto> GetAsync(NicheChoices choices, IReadOnlyCollection<long> without, CancellationToken ct);
    /// <summary>Works the mix out again and saves one plan for each line, only when it is the one that was shown.</summary>
    Task<BudgetSaved> SavePlansAsync(BudgetPlansInputDto input, CancellationToken ct);
    /// <summary>Undo: the plans of this mix that are still plans. Bought ones stay. Returns how many.</summary>
    Task<int> DeletePlansAsync(string mix, CancellationToken ct);
    /// <summary>Sites that have a cost of their own in Costs.</summary>
    Task<IReadOnlyList<BudgetBoardDto>> BoardsAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Collectors. "Save this page" for a shop. Calls no site.</summary>
public interface IShopPageImportService
{
    /// <param name="input">With a public address.</param>
    Task<ShopPageResult> ImportAsync(ShopPageInputDto input, CancellationToken ct);
}

/// <param name="Problem">
/// Why nothing can be stored: forbidden, refused, secondHand, noProduct, severalProducts, noPrice, severalPrices, otherCurrency, used, notVisible,
/// notKept, notAnswered, rulesNotSeen.
/// </param>
/// <param name="ProductIds">Their prices must be judged again.</param>
public sealed record ShopPageResult(ShopPageDto? Page, string? Problem, IReadOnlyCollection<long> ProductIds)
{
    public static ShopPageResult Not(string problem) => new(null, problem, []);
}

/// <param name="Days">Until everything of the site was read once, at its limit. Null: never.</param>
/// <param name="DoneOn">The day when every list had been read to its end. Null: some never.</param>
/// <param name="CutLists">Lists that show only their first part.</param>
public sealed record ShopRound(int? Days, DateOnly? DoneOn, int CutLists)
{
    /// <summary>Tracked goods whose own page is read, by the number of the item.</summary>
    public IReadOnlyDictionary<long, ShopNextLook> Looks { get; init; } = new Dictionary<long, ShopNextLook>();

    /// <summary>The next day with a request. Null: never.</summary>
    public DateOnly? NextOn { get; init; }

    /// <summary>When the pages of all goods that fell far were read once. Null: they were, or this site has none.</summary>
    public DateOnly? IdeasDoneOn { get; init; }
}

/// <param name="On">Roughly: its place in the row by the pages of a day. Null: never.</param>
/// <param name="NotAllowed">By the rules of the site.</param>
/// <param name="GoneSince">The page was not there on this day, and not later either, and no list had the product since then.</param>
public sealed record ShopNextLook(DateOnly? On, bool NotAllowed = false, DateOnly? GoneSince = null);

/// <summary>Implemented in GeDeals.Collectors. Reads the sites of shops in small slices (docs/TECHNICAL_SHOPS.md, section 8).</summary>
public interface IShopReader
{
    /// <summary>The site whose turn it is. Null: nothing is due, or as many are read as the customer allows. Calls no site.</summary>
    /// <param name="busy">Codes of the sites that are read at this moment.</param>
    Task<string?> NextAsync(IReadOnlyCollection<string> busy, CancellationToken ct);

    /// <summary>
    /// The US shop whose turn it is in the one US lane (docs/PLAN_0.14.md, section 5.3). Null: US shops are off, the lane waits, the hour or the day is used
    /// up, or none is due. Calls no site. Its pages are read by <see cref="ReadAsync"/> like any other.
    /// </summary>
    Task<string?> NextUsAsync(CancellationToken ct);

    /// <summary>The next pages of one site. Problems of the site are recorded in collection_runs, not thrown.</summary>
    /// <param name="products">Gets the products whose prices must be judged again, also when the reading is cut off.</param>
    /// <returns>The number of the run. Null: nothing was due.</returns>
    Task<int?> ReadAsync(string code, ICollection<long> products, CancellationToken ct);

    /// <summary>By the code of the source. Calls no site.</summary>
    Task<IReadOnlyDictionary<string, ShopRound>> RoundsAsync(CancellationToken ct);

    /// <summary>When goods of this kind are read first, roughly. Null: no list is for them, or they were read already. Calls no site.</summary>
    Task<ShopPlannedDto?> PlannedAsync(string kindCode, CancellationToken ct);

    /// <summary>Lists with goods of this kind that are longer than we read. Calls no site.</summary>
    Task<IReadOnlyList<ShopCutDto>> CutAsync(string kindCode, CancellationToken ct);
}

/// <summary>
/// Implemented in GeDeals.Collectors. Keeps the list of US shops (docs/PLAN_0.14.md, sections 6.3 to 6.6): the monthly refresh of kept shops, the check of
/// candidates, and the places of the groups. A step of the one US lane, after the reading of the day.
/// </summary>
public interface IUsListService
{
    /// <summary>One step: a refresh that is due, else the check of the next candidate. False: nothing to do now, or no request may be sent.</summary>
    Task<bool> NextAsync(CancellationToken ct);
}

/// <summary>The addresses of a host name. Only for the DNS check of the list of US shops; no request goes to the shop.</summary>
public interface IDnsLookup
{
    /// <summary>Empty: the name has no address.</summary>
    Task<System.Net.IPAddress[]> AddressesAsync(string host, CancellationToken ct);
}

/// <summary>What to update now.</summary>
/// <param name="ProductIds">A product: that one. A search: the products of the page of results, in their order. A site: none.</param>
/// <param name="Name">What the screens call it: the product, the words of the search, the site.</param>
public sealed record UpdateAsk(UpdateScope Scope, IReadOnlyList<long> ProductIds, string? Find, string? Source, string? Kind, string Name);

/// <summary>
/// Implemented in GeDeals.Collectors. "Update now" of one product, one search or one site (docs/PLAN_0.10.md, section 7). Calls no site: the lanes of the shops read
/// the pages, before everything else.
/// </summary>
public interface IShopUpdateService
{
    /// <summary>What it would read now, how many pages of each site that uses, and what cannot be read now, with the reason.</summary>
    Task<UpdatePlanDto> EstimateAsync(UpdateAsk ask, CancellationToken ct);

    /// <param name="tomorrow">Wait until 00:00 Tbilisi, and read it then before the round.</param>
    /// <returns>The update, or why it was not asked.</returns>
    Task<(UpdateDto? Update, UpdateRefusedDto? Refused)> AskAsync(UpdateAsk ask, bool tomorrow, CancellationToken ct);

    Task<UpdateDto?> GetAsync(int id, CancellationToken ct);

    /// <summary>Those that wait or are read now, the oldest first.</summary>
    Task<IReadOnlyList<UpdateDto>> ActiveAsync(CancellationToken ct);

    /// <summary>What was read stays. Null: there is no such update.</summary>
    Task<UpdateDto?> StopAsync(int id, CancellationToken ct);
}

/// <summary>Why a shop cannot be added. Known: it is read already.</summary>
public enum LookProblem { Address, Forbidden, Refused, OnlyByHand, SecondHand, Known }

/// <summary>Kept: nobody may forget that it was forbidden or refused, or what a look has used.</summary>
public enum DeleteProblem { NotFound, Kept, InUse }

/// <summary>Implemented in GeDeals.Collectors. A shop that the customer adds by its address (docs/PLAN_MARKET.md, section 3.5).</summary>
public interface IShopLookService
{
    /// <summary>Calls no site. A second look at the same site goes on with the first one.</summary>
    /// <returns>The code of the source, or why not.</returns>
    Task<(string? Code, LookProblem? Problem)> BeginAsync(string address, CancellationToken ct);

    /// <summary>A look that waits for the app and not for the customer. Calls no site.</summary>
    Task<string?> NextAsync(CancellationToken ct);

    /// <summary>Asks the site until the customer is needed again. Problems are kept in the look, not thrown.</summary>
    Task ReadAsync(string code, CancellationToken ct);

    /// <summary>What the customer says after reading the rules, of a look or of a site that waits for it. Calls no site.</summary>
    /// <returns>False: there is nothing to answer, or it was forbidden or refused before.</returns>
    Task<bool> AnswerAsync(string code, RulesAnswer answer, CancellationToken ct);

    /// <summary>The shop is read from now on. Calls no site.</summary>
    /// <returns>False: the look is not at its end.</returns>
    Task<bool> SaveAsync(string code, LookSaveDto input, CancellationToken ct);

    /// <summary>With everything that was read there. Calls no site.</summary>
    Task<DeleteProblem?> DeleteAsync(string code, CancellationToken ct);
}

/// <summary>Everything that the web app shows of shops. Calls no site and changes nothing.</summary>
/// <param name="Conditions">Null: new, opened and used.</param>
/// <param name="Brand">Several with |, as all texts here.</param>
/// <param name="Size">"42", "2 l", or "my".</param>
/// <param name="Old">Those without a current price in place of the others.</param>
/// <param name="Facts">By the code of shop-facts.json: "256", "128|256", "50-55", or "?" for those that do not say it.</param>
public sealed record FindQuery(
    string? Q, string? Kind, IReadOnlyList<ShopCondition>? Conditions, string? Brand, string? Shop, decimal? Min, decimal? Max, string? Size, ShopAudience? For, string? Order, int Page, bool Old,
    IReadOnlyDictionary<string, string> Facts)
{
    public const string NotSaid = "?";
    public static readonly string[] Orders = ["best", "price", "unit", "ends", "difference", "discount"];
}

/// <summary>Any product of any kind and condition (docs/PLAN_MARKET.md, section 6).</summary>
public interface IFindService
{
    Task<FindsDto> GetAsync(FindQuery query, CancellationToken ct);

    /// <summary>This fact exists, and it can be asked like this.</summary>
    bool IsFact(string code, string value);

    /// <param name="rounds">By the code of the source.</param>
    Task<FindCoverageDto> CoverageAsync(string? question, string? kind, IReadOnlyDictionary<string, ShopRound> rounds, CancellationToken ct);
}

public interface IShopViewService
{
    /// <param name="reads">The app may read sites.</param>
    Task<ShopsDto> GetShopsAsync(bool reads, CancellationToken ct);
    Task<ShopHomeDto> GetHomeAsync(bool reads, CancellationToken ct);
    /// <param name="mine">Only what the customer wants to see.</param>
    Task<ShopNewYearDto> GetNewYearAsync(bool mine, CancellationToken ct);
    Task<ShopPricesDto> GetPricesAsync(ShopPriceQuery query, CancellationToken ct);
    /// <summary>Null: there is none with this number.</summary>
    Task<ShopProductDto?> GetProductAsync(long id, CancellationToken ct);
    Task<ShopSearchDto> SearchAsync(string question, CancellationToken ct);
    /// <summary>What has all words of a name that the customer typed, and no other size. The cheapest first.</summary>
    Task<IReadOnlyList<ShopLineDto>> PerhapsSameAsync(string name, ShopProductDto typed, CancellationToken ct);
    /// <summary>Help with typing, from what is stored.</summary>
    /// <param name="whom">For sizes: only of things for them.</param>
    Task<ShopSuggestDto> SuggestAsync(string? question, ShopSuggestFor wanted, string? kind, ShopAudience? whom, CancellationToken ct);
    /// <param name="rounds">How long the sites need, for the next reading. Null: nobody asks for it.</param>
    Task<IReadOnlyList<ShopTargetDto>> GetTargetsAsync(IReadOnlyDictionary<string, ShopRound>? rounds, CancellationToken ct);
    Task<ShopTargetPreviewDto> PreviewAsync(ShopTarget target, CancellationToken ct);
}

/// <summary>
/// Implemented in GeDeals.Collectors. Sources of other markets through their official APIs, only with the owner's key, only for the lines of "What to look for"
/// (docs/PLAN_0.11.md, sections 4 and 6). Never on a copy of the app.
/// </summary>
public interface IAbroadReader
{
    /// <summary>Reads the line that waits longest on one source that can be read now.</summary>
    /// <returns>False: nothing is due.</returns>
    Task<bool> NextAsync(CancellationToken ct);

    /// <summary>
    /// Deletes the offers that their licence does not allow to keep any more (docs/PLAN_0.11.md, section 6.3): eBay after 24 hours or when the listing ended,
    /// Best Buy after 48 hours. Whatever the switches say.
    /// </summary>
    /// <returns>How many were deleted.</returns>
    Task<int> CleanAsync(CancellationToken ct);

    /// <summary>The one call that tries the owner's key, also while the source is off (section 6.4). It switches nothing on.</summary>
    Task<KeyTestDto> TestKeyAsync(string source, CancellationToken ct);

    /// <summary>What the app knows of the key of this source. Never the key.</summary>
    Task<KeyStateDto> KeyStateAsync(string source, CancellationToken ct);

    /// <summary>What it asks each source of the market for one line, in words. Null for a source that cannot be asked for it.</summary>
    Task<IReadOnlyDictionary<int, IReadOnlyDictionary<string, string?>>> AsksAsync(IReadOnlyList<AbroadSearch> searches, CancellationToken ct);
}

/// <summary>
/// Implemented in GeDeals.Valuation. Messages on the phone through the owner's own Telegram bot (docs/PLAN_0.13.md, section 7). The token and the chat are
/// kept only in the part "Keys" of the secrets file; the token is never given back, logged or stored anywhere else. On a copy nothing is changed.
/// </summary>
public interface ITelegramService
{
    Task<Dtos.TelegramDto> GetAsync(CancellationToken ct);

    /// <summary>Checks the form, then calls getMe once. Saved only when it works.</summary>
    Task<(Dtos.TelegramTokenOutcome Outcome, string? BotName)> SaveTokenAsync(string token, CancellationToken ct);

    /// <summary>A new one-time code; waits at most 5 minutes for "/start code" in a private chat. Null: no token saved.</summary>
    Dtos.TelegramLinkDto? StartLink();

    Dtos.TelegramLinkStateDto LinkState();

    /// <summary>Only from the button: Telegram stops sending the updates of the bot to another program.</summary>
    Task<bool> WebhookOffAsync(CancellationToken ct);

    /// <summary>False: no token and chat yet.</summary>
    Task<bool> SetKindsAsync(Dtos.TelegramKindsDto kinds, CancellationToken ct);

    /// <summary>Null when the test message was sent, else a short error.</summary>
    Task<string?> TestAsync(CancellationToken ct);

    /// <summary>Removes Keys:telegram and switches every kind off.</summary>
    Task RemoveAsync(CancellationToken ct);
}

/// <summary>Implemented in GeDeals.Valuation. Price drops of saved searches of shop goods (docs/PLAN_0.13.md, section 7.2).</summary>
public interface ISavedSearchDrops
{
    /// <summary>After the job Changes: the new drops (price_changes above <paramref name="afterId"/>), one alert per matching saved search. Returns the alerts made.</summary>
    Task<int> TellAsync(long afterId, CancellationToken ct);
}
