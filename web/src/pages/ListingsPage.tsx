import { useState } from 'react'
import { useCatalog, useFocusTargets, useListings, useSources } from '../api/hooks'
import { Chip } from '../components/Chip'
import { Offers, Pager, useDomain } from '../components/domain'
import { NumberField, SelectField, TextField } from '../components/forms'
import { BackLink, Button, ButtonLink, EmptyState, Loaded, Page } from '../components/ui'
import { useI18n } from '../i18n'
import { parseNumber } from '../lib/format'
import { useDraft, useFilterParams } from '../lib/useParams'

const FILTERS = ['categoryCode', 'source', 'city', 'sellerType', 'priceMin', 'priceMax', 'status', 'dealType'] as const
/** "score" is the server's order for how good a deal is. */
const SORTS = ['newest', 'score', 'priceAsc', 'priceDesc'] as const

const positive = (text: string) => {
  const n = parseNumber(text)
  return n !== null && n >= 0 ? n : null
}

/** Everything that was read, for those who want to look themselves. */
export function ListingsPage() {
  const { t, f } = useI18n()
  const params = useFilterParams()
  const { get, set } = params
  const [filtersOpen, setFiltersOpen] = useState(false)
  const page = Math.max(1, positive(get('page')) ?? 1)
  const focusTargetId = get('focusTargetId')
  const groupId = get('groupId')

  const [q, setQ] = useDraft(get('q'), (value) => set({ q: value }))
  const [priceMin, setPriceMin] = useDraft(positive(get('priceMin')), (value) => set({ priceMin: value === null ? '' : String(value) }))
  const [priceMax, setPriceMax] = useDraft(positive(get('priceMax')), (value) => set({ priceMax: value === null ? '' : String(value) }))

  const listings = useListings({
    q: get('q').trim(),
    focusTargetId,
    groupId,
    sort: get('sort') || 'newest',
    page,
    pageSize: 50,
    ...Object.fromEntries(FILTERS.map((key) => [key, get(key).trim()])),
  })
  const domain = useDomain()
  const inGroup = listings.data?.items.find((x) => String(x.groupId) === groupId)
  const node = domain.node(get('categoryCode'))
  const siteCodes = node?.sites.map((s) => s.sourceCode)
  const sources = (useSources().data ?? []).filter((s) => s.categories.length > 0 && (!siteCodes || siteCodes.includes(s.code)))
  const targets = useFocusTargets().data
  const cities = [...new Set([...(useCatalog().data?.cities ?? []), ...(get('city') ? [get('city')] : [])])]
  const activeFilters = FILTERS.filter((key) => get(key)).length
  const filtered = activeFilters > 0 || Boolean(get('q') || focusTargetId || groupId)
  const clear = () => set(Object.fromEntries([...FILTERS, 'q', 'focusTargetId', 'groupId'].map((key) => [key, ''])))
  const any = { value: '', label: t('common.any') }

  return (
    <>
      <BackLink to="/second-hand">{t('nav.secondHand')}</BackLink>
      <Page title={t('listings.title')} lead={t('listings.lead')}>
        <div className="space-y-4">
          <div className="flex flex-wrap items-end gap-3">
            <div className="min-w-56 flex-1">
              <TextField type="search" label={t('listings.search')} value={q} onChange={setQ} placeholder={t('listings.searchPlaceholder')} />
            </div>
            <div className="w-52">
              <SelectField
                label={t('listings.sort')}
                value={get('sort') || 'newest'}
                onChange={(value) => set({ sort: value === 'newest' ? '' : value })}
                options={SORTS.map((value) => ({ value, label: t(`listings.sort.${value}`) }))}
              />
            </div>
            <div className="lg:hidden">
              <Button aria-expanded={filtersOpen} aria-controls="listing-filters" className="min-h-10" onClick={() => setFiltersOpen(!filtersOpen)}>
                {activeFilters > 0 ? t('listings.filtersCount', { n: activeFilters }) : t('listings.filters')}
              </Button>
            </div>
          </div>
          <div id="listing-filters" className={`grid-cols-2 gap-3 sm:grid-cols-4 ${filtersOpen ? 'grid' : 'hidden lg:grid'}`}>
            <SelectField
              label={t('common.category')}
              value={get('categoryCode')}
              onChange={(value) => {
                const next = domain.node(value)
                set({ categoryCode: value, source: next && !next.sites.some((s) => s.sourceCode === get('source')) ? '' : get('source') })
              }}
              options={[any, ...domain.nodes.map((x) => ({ value: x.code, label: `${x.parentCode ? ' ' : ''}${x.label}` }))]}
            />
            <SelectField
              label={t('listings.site')}
              value={get('source')}
              onChange={(source) => set({ source })}
              options={[any, ...sources.map((s) => ({ value: s.code, label: s.name }))]}
            />
            <SelectField
              label={t('listings.city')}
              value={get('city')}
              onChange={(city) => set({ city })}
              options={[any, ...cities.map((value) => ({ value, label: f.place(value) }))]}
            />
            <SelectField
              label={t('listings.seller')}
              value={get('sellerType')}
              onChange={(sellerType) => set({ sellerType })}
              options={[any, { value: 'private', label: t('seller.private') }, { value: 'dealer', label: t('seller.dealer') }]}
            />
            <NumberField label={t('listings.priceMin')} value={priceMin} onChange={setPriceMin} min={0} unit="₾" />
            <NumberField label={t('listings.priceMax')} value={priceMax} onChange={setPriceMax} min={0} unit="₾" />
            <SelectField
              label={t('listings.status')}
              value={get('status')}
              onChange={(value) => set({ status: value })}
              options={[
                { value: '', label: t('listings.status.active') },
                { value: 'removed', label: t('listings.status.removed') },
                { value: 'all', label: t('common.all') },
              ]}
            />
            <SelectField
              label={t('listings.dealType')}
              value={get('dealType')}
              onChange={(dealType) => set({ dealType })}
              options={[
                { value: '', label: t('listings.dealType.sale') },
                { value: 'rent', label: t('listings.dealType.rent') },
              ]}
            />
          </div>
          {(focusTargetId || groupId) && (
            <div className="flex flex-wrap gap-2">
              {focusTargetId && (
                <Chip
                  text={t('listings.target', { name: targets?.find((x) => String(x.id) === focusTargetId)?.name ?? `#${focusTargetId}` })}
                  onRemove={() => set({ focusTargetId: '' })}
                />
              )}
              {groupId && (
                <Chip
                  text={t('listings.kind', { name: inGroup?.groupName ? domain.groupName(inGroup.groupName) : `#${groupId}` })}
                  onRemove={() => set({ groupId: '' })}
                />
              )}
            </div>
          )}
        </div>

        <Loaded query={listings} rows={5}>
          {(data) =>
            data.items.length === 0 ? (
              <EmptyState
                title={t('listings.emptyTitle')}
                action={filtered ? <Button onClick={clear}>{t('common.clearFilters')}</Button> : <ButtonLink to="/second-hand">{t('nav.deals')}</ButtonLink>}
              >
                {t(filtered ? 'listings.emptyFiltered' : 'listings.emptyText')}
              </EmptyState>
            ) : (
              <>
                <div className="mb-3 flex items-center justify-between gap-4 text-sm text-muted">
                  <p role="status">{t('listings.count', { n: data.total, count: f.num(data.total) })}</p>
                  {filtered && (
                    <Button kind="plain" onClick={clear}>
                      {t('common.clearFilters')}
                    </Button>
                  )}
                </div>
                <Offers listings={data.items} />
                <Pager
                  page={data.page}
                  pageSize={data.pageSize}
                  total={data.total}
                  onPage={(next) => {
                    set({ page: String(next) })
                    window.scrollTo(0, 0)
                  }}
                />
              </>
            )
          }
        </Loaded>
      </Page>
    </>
  )
}
