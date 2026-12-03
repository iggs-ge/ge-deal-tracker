import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from './client'
import type {
  AlertDto,
  AppSettings,
  CatalogDto,
  CategoryTreeDto,
  CollectionRunDto,
  CostProfileDto,
  DealCheckDto,
  DealDto,
  DiscoverDto,
  FlipsDto,
  FocusTargetDto,
  ListingDetailDto,
  ListingSummaryDto,
  LiveCheckDto,
  LiveCheckEstimateDto,
  LiveCheckResultDto,
  MarketGroupDetailDto,
  MarketGroupDto,
  OwnPriceDto,
  PagedDto,
  ProductQuery,
  ProductViewDto,
  RuleDto,
  SearchDto,
  SourceDto,
  StatusDto,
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

/** A change on the server. Everything on screen is read again afterwards, because most answers depend on each other. */
export function useAction<TIn = void, TOut = unknown>(run: (input: TIn) => Promise<TOut>) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: run,
    onSuccess: () => {
      void client.invalidateQueries()
    },
  })
}
