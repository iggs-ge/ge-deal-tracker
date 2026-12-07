import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useLater } from '../lib/useParams'
import { api } from './client'
import type {
  AlertDto,
  AppSettings,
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
  ProductViewDto,
  RuleDto,
  ResaleSumDto,
  ResaleSumInputDto,
  ResellIdeasDto,
  SearchDto,
  SeasonsDto,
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
/** How complete, fresh and safe the data is. Asked again every 30 seconds while a backup is being checked: it counts whole tables, and the check loads a copy of the database at the same time. */
export const useDataHealth = () =>
  useQuery({ queryKey: ['/data/health'], queryFn: () => api.get<DataHealthDto>('/data/health'), refetchInterval: (query) => (query.state.data?.restoreCheckRunning ? 30_000 : false) })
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
