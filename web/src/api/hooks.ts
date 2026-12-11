import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useLater } from '../lib/useParams'
import { api } from './client'
import type {
  AlertDto,
  UsShopSettings,
  UsShopsPageDto,
  UsShopsSummaryDto,
  UsShopBlockDto,
  UsShopFindDto,
  UsShopPairsDto,
  LoginDto,
  MeDto,
  TelegramDto,
  TelegramLinkStateDto,
  ChangeKindDto,
  DashboardChangesDto,
  DashboardHealthDto,
  DashboardKindsDto,
  DashboardMoneyDto,
  DashboardGoneDto,
  BooksDto,
  BooksYearDto,
  LimitsDto,
  ReceiptDto,
  SellDto,
  SellFactsDto,
  IdeaRowsDto,
  IdeasResultsDto,
  DashboardUsaDto,
  DashboardTodayDto,
  IndexKindDto,
  ImportIdeasDto,
  NicheRisk,
  AbroadBlockDto,
  AbroadOffersDto,
  AbroadPairsDto,
  AbroadSearchesDto,
  AppSettings,
  ImportCostDto,
  ImportRulesDto,
  MarketDto,
  BriefDto,
  BriefPeriod,
  BudgetDto,
  CatalogDto,
  CategoryTreeDto,
  CollectionRunDto,
  CostProfileDto,
  DataHealthDto,
  DealCheckDto,
  DealDto,
  DiscoverDto,
  DriveDto,
  FindCoverageDto,
  FindsDto,
  FlipsDto,
  FocusTargetDto,
  ListingDetailDto,
  ListingSummaryDto,
  LiveCheckDto,
  LiveCheckEstimateDto,
  LiveCheckResultDto,
  LookDto,
  MarketGroupDetailDto,
  MarketGroupDto,
  NicheDto,
  NichesDto,
  OwnPriceDto,
  PagedDto,
  ProductQuery,
  ProductGoneDto,
  ProductViewDto,
  RuleDto,
  ResaleSumDto,
  ResaleSumInputDto,
  ResellIdeasDto,
  SearchDto,
  SeasonsDto,
  TimingDto,
  ShopHomeDto,
  ShopKindOfDto,
  ShopNewYearDto,
  ShopPricesDto,
  ShopProductDto,
  ShopReadingDto,
  ShopSearchDto,
  ShopSuggestDto,
  ShopSettings,
  ShopsDto,
  ShopTargetDto,
  ShopTargetInputDto,
  ShopTargetPreviewDto,
  SourceDto,
  StatusDto,
  SameCandidatesDto,
  UnsortedDisagreeDto,
  UnsortedDto,
  UpdateDto,
  UpdateInputDto,
  UpdatePlanDto,
} from './types'

type Query = Parameters<typeof api.get>[1]

/** Keeps showing the previous answer while a filter change loads. */
function useGet<T>(path: string, query: Query = {}) {
  return useQuery({ queryKey: [path, query], queryFn: () => api.get<T>(path, query), placeholderData: keepPreviousData })
}

/** A detail page must never show the previous item while the next one loads. */
function useGetOne<T>(path: string, enabled = true) {
  return useQuery({ queryKey: [path, {}], queryFn: () => api.get<T>(path), enabled })
}

export const useStatus = () =>
  useQuery({ queryKey: ['/status'], queryFn: () => api.get<StatusDto>('/status'), refetchInterval: 15_000 })
export const useCatalog = () => useGet<CatalogDto>('/catalog')
export const useSettings = () => useGet<AppSettings>('/settings')
export const useSources = () => useGet<SourceDto[]>('/sources')
// ---- markets and sources abroad (docs/PLAN_0.11.md, section 4) ----
export const useMarkets = () => useGet<MarketDto[]>('/markets')
/** US shops (docs/PLAN_0.14.md, sections 7.6 and 9): the summary, one page of the table, and the owner's choices. */
export const useUsShopsSummary = () => useGet<UsShopsSummaryDto>('/us-shops/summary')
export const useUsShops = (query: { state?: string; group?: string; q?: string; page?: number }) => useGet<UsShopsPageDto>('/us-shops', query)
export const useUsShopSettings = () => useGet<UsShopSettings>('/settings/us-shops')
/** "enabled" false: a product page asks nothing about the USA while it is off. */
export const useAbroadSearches = (market = 'US', enabled = true) =>
  useQuery({ queryKey: ['/abroad/searches', { market }], queryFn: () => api.get<AbroadSearchesDto>('/abroad/searches', { market }), enabled, placeholderData: keepPreviousData })
/** US offers that may be shown now, of one line or all (docs/PLAN_0.11.md, section 6.5). Asked again every 5 minutes: an offer may be shown only for hours. */
export const useAbroadOffers = (filter: { searchId?: number; productId?: number; page?: number }, enabled = true) =>
  useQuery({ queryKey: ['/abroad/offers', filter], queryFn: () => api.get<AbroadOffersDto>('/abroad/offers', filter), enabled, refetchInterval: 300_000, placeholderData: keepPreviousData })
/** The landed price of one US offer, for both uses. */
export const useOfferLanded = (id: number, enabled = true) =>
  useQuery({ queryKey: ['/abroad/offers', id, 'landed'], queryFn: () => api.get<ImportCostDto>(`/abroad/offers/${id}/landed`), enabled, retry: false })
/** "In the USA" of a Georgian product (docs/PLAN_0.11.md, section 7.3). Asked only while the USA is on, and again every 5 minutes: an offer may be shown only for hours. */
export const useAbroadProduct = (id: number, enabled = true) =>
  useQuery({ queryKey: ['/abroad/products', id], queryFn: () => api.get<AbroadBlockDto>(`/abroad/products/${id}`), enabled, refetchInterval: 300_000 })
/** "In the USA" under a search: offers of the owner's searches whose titles have the words. */
export const useAbroadFind = (q: string, enabled = true) =>
  useQuery({ queryKey: ['/abroad/finds', q], queryFn: () => api.get<AbroadBlockDto>('/abroad/finds', { q }), enabled: enabled && q.trim() !== '', refetchInterval: 300_000 })
/** "Same in the USA?": pairs for the owner to answer, 30 at a time. "enabled" false: nothing is asked while the USA is off. */
export const useAbroadPairs = (page: number, enabled = true) =>
  useQuery({ queryKey: ['/abroad/same', { page }], queryFn: () => api.get<AbroadPairsDto>('/abroad/same', { page }), enabled, placeholderData: keepPreviousData })
/** The part "US shops" of a product page (docs/PLAN_0.14.md, section 7.3). */
export const useUsShopProduct = (id: number, enabled = true) =>
  useQuery({ queryKey: ['/products', id, 'us-shops'], queryFn: () => api.get<UsShopBlockDto>(`/products/${id}/us-shops`), enabled })
/** US shop items like the words of a search, never a pair. */
export const useUsShopFind = (q: string, enabled = true) =>
  useQuery({ queryKey: ['/search/us-shops', q], queryFn: () => api.get<UsShopFindDto>('/search/us-shops', { q }), enabled: enabled && q.trim() !== '' })
/** "Same in the USA?" for US shop items, keyed by the item id: after 0 is the first page. */
export const useUsShopPairs = (after: number, enabled = true) =>
  useQuery({ queryKey: ['/abroad/same/us-shops', { after }], queryFn: () => api.get<UsShopPairsDto>('/abroad/same/us-shops', after > 0 ? { after } : {}), enabled, placeholderData: keepPreviousData })
/** The landed price of one US shop item, for both uses. */
export const useUsItemLanded = (id: number, enabled = true) =>
  useQuery({ queryKey: ['/us-items', id, 'landed'], queryFn: () => api.get<ImportCostDto>(`/us-items/${id}/landed`), enabled, retry: false })
/** "How we count" and every list of Import costs (docs/PLAN_0.11.md, section 5.4). */
export const useImportRules = (enabled = true) => useGetOne<ImportRulesDto>('/import/rules', enabled)
/** How complete, fresh and safe the data is. Asked again every 30 seconds while a backup is being checked: it counts whole tables, and the check loads a copy of the database at the same time. */
export const useDataHealth = () =>
  useQuery({ queryKey: ['/data/health'], queryFn: () => api.get<DataHealthDto>('/data/health'), refetchInterval: (query) => (query.state.data?.restoreCheckRunning ? 30_000 : false) })
/** The tiles of Home and the data line of the menu: one small request, asked again every 5 minutes (docs/PLAN_0.12.md, section 5). */
export const useDashboardToday = () =>
  useQuery({ queryKey: ['/dashboards/today'], queryFn: () => api.get<DashboardTodayDto>('/dashboards/today'), refetchInterval: 300_000 })
export const useDrives = () => useGet<DriveDto[]>('/data/drives')
export const useRuns = (limit: number, source?: string) => useGet<CollectionRunDto[]>('/runs', { source, limit })
export const useFocusTargets = () => useGet<FocusTargetDto[]>('/focus-targets')
export const useFocusTarget = (id: string) => useGetOne<FocusTargetDto>(`/focus-targets/${id}`)
export const useListings = (query: Query) => useGet<PagedDto<ListingSummaryDto>>('/listings', query)
export const useListing = (id: string) => useGetOne<ListingDetailDto>(`/listings/${id}`)
export const useCategories = () => useGet<CategoryTreeDto>('/categories')
export const useDiscover = (query: Query) => useGet<DiscoverDto>('/discover', query)
export const useSearch = (q: string) =>
  useQuery({ queryKey: ['/search', q], queryFn: () => api.get<SearchDto>('/search', { q }), enabled: q.length > 1, placeholderData: keepPreviousData })
/** A question with a body. Nothing is changed and no other site is asked. */
export const useProductView = (query: ProductQuery) =>
  useQuery({
    queryKey: ['/products/view', query],
    queryFn: () => api.post<ProductViewDto>('/products/view', query),
    // Another filter keeps the page, another product does not.
    placeholderData: (previous) => (previous?.query.categoryCode === query.categoryCode ? previous : undefined),
  })
export const useLiveCheckEstimate = (query: ProductQuery) =>
  useQuery({ queryKey: ['/live-checks/estimate', query], queryFn: () => api.post<LiveCheckEstimateDto>('/live-checks/estimate', query), staleTime: 0 })
export const isRunning = (check: LiveCheckDto) => check.status === 'queued' || check.status === 'running'
/** Checks whose results still exist, newest first. */
export const useLiveChecks = () =>
  useQuery({
    queryKey: ['/live-checks'],
    queryFn: () => api.get<LiveCheckDto[]>('/live-checks'),
    refetchInterval: (query) => (query.state.data?.some(isRunning) ? 5000 : false),
  })
export const useLiveCheck = (id: string) =>
  useQuery({
    queryKey: ['/live-checks', id],
    queryFn: () => api.get<LiveCheckResultDto>(`/live-checks/${id}`),
    refetchInterval: (query) => (query.state.data && isRunning(query.state.data.check) ? 3000 : false),
  })
export const useDealChecks = () => useGet<DealCheckDto[]>('/deal-checks')
export const useDealCheck = (id: string) => useGetOne<DealCheckDto>(`/deal-checks/${id}`, id !== '')
export const useOwnPrices = (categoryCode: string) => useGet<OwnPriceDto[]>('/own-prices', { categoryCode })
export const useDeals = (query: Query) => useGet<DealDto[]>('/deals', query)
export const useMarketGroups = (query: Query) => useGet<PagedDto<MarketGroupDto>>('/market/groups', query)
export const useMarketGroup = (id: string, days: number) =>
  useQuery({
    queryKey: ['/market/groups', id, days],
    queryFn: () => api.get<MarketGroupDetailDto>(`/market/groups/${id}`, { days }),
    // Changing the period keeps the chart, changing the group does not.
    placeholderData: (previous) => (String(previous?.group.id) === id ? previous : undefined),
  })
export const useRules = () => useGet<RuleDto[]>('/rules')
export const useAlerts = () => useGet<AlertDto[]>('/alerts', { limit: 50 })
export const useCostProfiles = () => useGet<CostProfileDto[]>('/cost-profiles')
export const useFlips = () => useGet<FlipsDto>('/flips')


// ---- shops ----

/** Until the first price is there something changes every few seconds. */
const whileWaiting = (reading: ShopReadingDto | undefined) => (reading?.on && reading.firstDay === null ? 5000 : 60_000)

export const useShops = () =>
  useQuery({ queryKey: ['/shops'], queryFn: () => api.get<ShopsDto>('/shops'), refetchInterval: (query) => whileWaiting(query.state.data?.reading) })
export const useShopHome = () =>
  useQuery({ queryKey: ['/shops/home'], queryFn: () => api.get<ShopHomeDto>('/shops/home'), refetchInterval: (query) => whileWaiting(query.state.data?.reading) })
/** With `all` also what the customer does not want to see. */
export const useShopNewYear = (all: boolean, enabled = true) => useQuery({ queryKey: ['/shops/new-year', all], queryFn: () => api.get<ShopNewYearDto>('/shops/new-year', { mine: all ? false : null }), enabled })
export const useShopPrices = (query: Query, enabled = true) =>
  useQuery({ queryKey: ['/shops/prices', query], queryFn: () => api.get<ShopPricesDto>('/shops/prices', query), enabled, placeholderData: keepPreviousData })
export const useShopProduct = (id: string) => useGetOne<ShopProductDto>(`/shops/products/${id}`, id !== '')
export const useShopSearch = (q: string) =>
  useQuery({ queryKey: ['/shops/search', q], queryFn: () => api.get<ShopSearchDto>('/shops/search', { q }), enabled: q.length > 1, placeholderData: keepPreviousData })
/** Help with typing. It waits for a short pause, the last answer stays until the next one is there, and one that comes late is for another question. */
export function useShopSuggest(q: string, what: 'search' | 'kind' | 'brand' | 'shop' | 'name' | 'size', { kind, whom, enabled = true }: { kind?: string | null; whom?: string; enabled?: boolean } = {}) {
  const query = { q: useLater(q.trim(), 150), for: what, kind, whom }
  return useQuery({ queryKey: ['/shops/suggest', query], queryFn: () => api.get<ShopSuggestDto>('/shops/suggest', query), enabled, placeholderData: keepPreviousData })
}
/** The kind that a name says. */
export const useShopKindOf = (name: string) => useQuery({ queryKey: ['/shops/kind-of', name], queryFn: () => api.get<ShopKindOfDto>('/shops/kind-of', { name }), enabled: name.length > 1, placeholderData: keepPreviousData })
export const useShopTargets = () => useGet<ShopTargetDto[]>('/shops/targets')
export const useShopSettings = () => useGet<ShopSettings>('/shops/settings')
export const useResellIdeas = (query: Query) => useGet<ResellIdeasDto>('/resell/ideas', query)
/** "From the USA" (docs/PLAN_0.11.md, section 8.1): ideas with the landed cost as the buying price. Only asked while the USA is on. */
export const useImportIdeas = (query: { risk: NicheRisk; money: number | null; kind: string | null; page: number; niche?: string }, enabled = true) =>
  useQuery({ queryKey: ['/resell/import', query], queryFn: () => api.get<ImportIdeasDto>('/resell/import', query), enabled })
/** With the saved choices. without: products left out of this mix. */
export const useBudget = (without: number[]) => useGet<BudgetDto>('/resell/budget', { without: without.join(',') || null })
/** Any product of any kind and condition. */
export const useFinds = (query: Query) => useGet<FindsDto>('/finds', query)
/** Who sells such things, as far as we know. */
export const useFindCoverage = (q: string | null, kind: string | null) =>
  useQuery({ queryKey: ['/finds/coverage', q, kind], queryFn: () => api.get<FindCoverageDto>('/finds/coverage', { q, kind }), enabled: Boolean(q || kind) })
/** With the saved choices. hidden: only those that the customer hid. */
export const useNiches = (hidden: boolean) => useGet<NichesDto>('/resell/niches', { hidden: hidden || null })
export const useNiche = (key: string) => useGetOne<NicheDto>('/resell/niches/' + encodeURIComponent(key), key !== '')
export const useUnsorted = () => useGet<UnsortedDto[]>('/shops/unsorted')
/** What the title took away from the kind of its site category (docs/PLAN_0.10.md, section 6.3). */
export const useDisagree = (page: number) => useGet<UnsortedDisagreeDto>('/shops/unsorted', { tab: 'disagree', page })
/** Pairs that may be one product in several shops (docs/PLAN_0.10.md, section 9.2). */
export const useSamePairs = (page: number) => useGet<SameCandidatesDto>('/shops/same', { page })
/** A look runs in the background: asked again while it is busy. */
export const useLook = (code: string | null) =>
  useQuery({
    queryKey: ['/sources/looks', code],
    queryFn: () => api.get<LookDto>('/sources/looks/' + encodeURIComponent(code!)),
    enabled: code !== null,
    refetchInterval: (query) => (query.state.data?.step === 'begun' || query.state.data?.step === 'goods' ? 3000 : false),
  })
export const useSeasons = () => useGet<SeasonsDto>('/resell/seasons')
/** When prices move, from our own prices (docs/PLAN_0.13.md, section 10): of a kind, or of a product. */
export const useTiming = (query: { kind?: string; product?: string }) => useGet<TimingDto>('/resell/timing', query)
/** The money brief of today. The server builds it once a day and period. */
export const useBrief = (period: BriefPeriod) => useQuery({ queryKey: ['/brief', period], queryFn: () => api.get<BriefDto>('/brief', { period }) })
/** All sums about buying to resell come from the server. Null: the form is not complete yet. */
export const useResaleSum = (input: ResaleSumInputDto | null) =>
  useQuery({ queryKey: ['/resell/calculate', input], queryFn: () => api.post<ResaleSumDto>('/resell/calculate', input), enabled: input !== null, placeholderData: keepPreviousData })
/** What a line of "My list" would say now. Null: it is not complete yet. */
export const useShopTargetPreview = (input: ShopTargetInputDto | null) =>
  useQuery({
    queryKey: ['/shops/targets/preview', input],
    queryFn: () => api.post<ShopTargetPreviewDto>('/shops/targets/preview', input),
    enabled: input !== null,
    placeholderData: keepPreviousData,
  })

/**
 * Saves a part of "What I want to see". The server takes only the whole, so the newest one is read first: a page or an "Undo" that is older
 * changes nothing but its own part. One after the other, because each builds on the one before.
 */
export const useSaveShopSettings = () =>
  useAction(
    async (change: (now: ShopSettings) => Partial<ShopSettings>) => {
      const now = await api.get<ShopSettings>('/shops/settings')
      return api.put<ShopSettings>('/shops/settings', { ...now, ...change(now) })
    },
    'shop-settings',
  )

/** A change on the server. Everything on screen is read again afterwards, because most answers depend on each other. */
export function useAction<TIn = void, TOut = unknown>(run: (input: TIn) => Promise<TOut>, oneByOne?: string) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: run,
    scope: oneByOne ? { id: oneByOne } : undefined,
    onSuccess: () => {
      void client.invalidateQueries()
    },
  })
}

// ---- update now (docs/PLAN_0.10.md, section 7) ----

/** Asks no site: it says what an update would read. Some work for the server, and only a hint: not again on every look at the page. */
export const useUpdateEstimate = (input: UpdateInputDto | null) =>
  useQuery({ queryKey: ['/shops/updates/estimate', input], queryFn: () => api.post<UpdatePlanDto>('/shops/updates/estimate', input), enabled: input !== null, staleTime: 60_000, refetchOnWindowFocus: false })
export const isOpenUpdate = (update: UpdateDto) => update.state === 'waiting' || update.state === 'reading'
/** The updates that wait or are read now. */
export const useUpdates = () =>
  useQuery({ queryKey: ['/shops/updates'], queryFn: () => api.get<UpdateDto[]>('/shops/updates'), refetchInterval: (query) => (query.state.data?.length ? 3000 : 30_000) })
export const useUpdate = (id: number | null) =>
  useQuery({
    queryKey: ['/shops/updates', id],
    queryFn: () => api.get<UpdateDto>(`/shops/updates/${id}`),
    enabled: id !== null,
    refetchInterval: (query) => (query.state.data && isOpenUpdate(query.state.data) ? 3000 : false),
  })

// ---- dashboards, the market (docs/PLAN_0.12.md, section 9) ----
export interface ChangesQuery {
  days: string
  kind: string
  direction: string
  order: string
  checkFirst: boolean
  offers: boolean
  page: number
}
export const useDashboardChanges = (query: ChangesQuery) => useGet<DashboardChangesDto>('/dashboards/changes', { ...query })
export const useChangeKinds = (days: string) => useGet<ChangeKindDto[]>('/dashboards/changes/kinds', { days })
export const useKindIndex = (kinds: string[], weeks: string) => useGet<DashboardKindsDto>('/dashboards/kinds', { kinds: kinds.join(','), weeks })
export const useIndexKinds = () => useGet<IndexKindDto[]>('/dashboards/kinds/list')
export const useMoneyBoard = (days: string) => useGet<DashboardMoneyDto>('/dashboards/money', days === 'all' ? {} : { days })
export const useHealthBoard = (query: { days?: string; market?: string; show?: string; page?: number }) => useGet<DashboardHealthDto>('/dashboards/health', query)
/** USA vs Georgia (docs/PLAN_0.12.md, section 12): a live snapshot of eBay offers paired with Georgian products, in eBay's order. */
export const useUsaBoard = (query: { use?: string; kind?: string; page?: number; source?: string }) => useGet<DashboardUsaDto>('/dashboards/usa', query)
/** Disappeared (docs/PLAN_0.13.md, section 5.1): shop offers we saw appear and then disappear, only the cases we can trust. */
export const useGoneBoard = (query: { kind?: string; window?: string; shop?: string }) => useGet<DashboardGoneDto>('/dashboards/gone', query)
/** How ideas did (docs/PLAN_0.13.md, section 6). */
export const useIdeasResults = (query: { after?: string; kind?: string }) => useGet<IdeasResultsDto>('/resell/ideas-results', query)
export const useIdeaRows = (query: { kind?: string; page?: string }) => useGet<IdeaRowsDto>('/resell/ideas-results/rows', query)
/** How fast it disappears, on a product page: asked only when its block is opened. */
export const useProductGone = (id: number, enabled: boolean) => useGetOne<ProductGoneDto>(`/shops/products/${id}/gone`, enabled)

// ---- messages on the phone (docs/PLAN_0.13.md, section 7) ----

export const useTelegram = () => useGet<TelegramDto>('/telegram')
/** While the app waits for "/start code": asked every second until it is linked, expired or refused. */
export const useTelegramLink = (waiting: boolean) =>
  useQuery({
    queryKey: ['/telegram/link'],
    queryFn: () => api.get<TelegramLinkStateDto>('/telegram/link'),
    enabled: waiting,
    refetchInterval: (query) => (query.state.data?.state === 'waiting' ? 1000 : false),
  })

// ---- the books (docs/PLAN_0.13.md, section 8) ----

export const useBooks = (year: string) => useGet<BooksDto>('/books', { year })
export const useBooksYear = (year: number) => useGetOne<BooksYearDto>(`/books/${year}`)
export const useLimits = () => useGet<LimitsDto>('/books/limits')
/** Every receipt: few, so My purchases asks once and shows each purchase its own. */
export const useReceipts = () => useGet<ReceiptDto[]>('/receipts')

// ---- help me sell (docs/PLAN_0.13.md, section 9) ----
const sellPath = (id: number) => `/flips/${id}/sell`
export const useSell = (id: number) => useGetOne<SellDto>(sellPath(id), Number.isInteger(id) && id > 0)
/** Saves his choices one after the other; the answer, with the new text, takes the place of the page's. */
export function useSaveSell(id: number) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (facts: SellFactsDto) => api.put<SellDto>(`/flips/${id}/sell-facts`, facts),
    scope: { id: sellPath(id) },
    onSuccess: (answer) => client.setQueryData([sellPath(id), {}], answer),
  })
}

// ---- server mode (docs/PLAN_0.13.md, section 11.3) ----

/**
 * Who is signed in. Asked only when the status says the app has a sign-in (server mode); on this PC the route does not exist and is never asked. Asked once;
 * any other answer 401 asks it again (api/queryClient.ts).
 */
export function useMe() {
  const signIn = useStatus().data?.signIn === true
  return useQuery({ queryKey: ['/me'], queryFn: () => api.get<MeDto>('/me'), enabled: signIn, staleTime: Infinity, retry: false, refetchOnWindowFocus: false })
}
/** Everything is read again after a sign-in or a sign-out: the answers belong to who is signed in. */
export function useSignIn() {
  const client = useQueryClient()
  return useMutation({ mutationFn: (input: LoginDto) => api.post<void>('/login', input), onSuccess: () => client.resetQueries() })
}
export function useSignOut() {
  const client = useQueryClient()
  return useMutation({ mutationFn: () => api.post<void>('/logout', {}), onSuccess: () => client.resetQueries() })
}
