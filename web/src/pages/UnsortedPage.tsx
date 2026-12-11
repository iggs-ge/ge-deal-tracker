import { Link, Navigate, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useDisagree, useSamePairs, useShops, useUnsorted } from '../api/hooks'
import type { DisagreeLineDto, ProductKindInputDto, SameCandidateDto, SameJoinedDto, SamePairInputDto, SameSideDto, SiteKindInputDto, UnsortedDto } from '../api/types'
import { SameInUsa, SameInUsShops } from '../components/AbroadPairs'
import { Pager } from '../components/domain'
import { Segmented } from '../components/forms'
import { KindPicker } from '../components/ShopKinds'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, EmptyState, linkClass, Loaded, Page } from '../components/ui'
import { useI18n } from '../i18n'

type Tab = 'categories' | 'disagree' | 'same' | 'usa'

const LEADS: Record<Tab, 'unsorted.lead' | 'disagree.lead' | 'pairs.lead' | 'usaPairs.lead'> = { categories: 'unsorted.lead', disagree: 'disagree.lead', same: 'pairs.lead', usa: 'usaPairs.lead' }

const georgian = (text: string) => (/[ა-ჿ]/.test(text) ? 'ka' : undefined)

/**
 * Categories of shops whose goods are in no kind yet: one choice moves all of them, also those that come later. And goods that the title took away from
 * the kind of their category (docs/PLAN_0.10.md, section 6.3): one click says who was right. And pairs of products of different shops that may be one
 * (docs/PLAN_0.10.md, section 9.2): the owner joins them.
 */
export function UnsortedPage() {
  const { t } = useI18n()
  const [params, setParams] = useSearchParams()
  const asked = params.get('tab')
  const tab: Tab = asked === 'disagree' || asked === 'same' || asked === 'usa' ? asked : 'categories'
  return (
    <>
      <BackLink to="/settings/sites">{t('nav.sites')}</BackLink>
      <Page title={t('unsorted.title')} lead={t(LEADS[tab])}>
        <div className="mb-5">
          <Segmented
            label={t('unsorted.tabs')}
            value={tab}
            onChange={(next) => setParams(next === 'categories' ? {} : { tab: next }, { replace: true })}
            options={[
              { value: 'categories', label: t('unsorted.tab.categories') },
              { value: 'disagree', label: t('unsorted.tab.disagree') },
              { value: 'same', label: t('unsorted.tab.same') },
              { value: 'usa', label: t('unsorted.tab.usa') },
            ]}
          />
        </div>
        {tab === 'disagree' ? <Disagree /> : tab === 'same' ? <Same /> : tab === 'usa' ? (
          <>
            <SameInUsShops />
            <SameInUsa />
          </>
        ) : <Categories />}
      </Page>
    </>
  )
}

function Categories() {
  const { t } = useI18n()
  const unsorted = useUnsorted()
  return (
    <Loaded query={unsorted}>
      {(items) =>
        items.length === 0 ? (
          <EmptyState title={t('unsorted.none')}>{t('unsorted.noneText')}</EmptyState>
        ) : (
          <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
            {items.map((x) => (
              <li key={`${x.source}-${x.siteKind}`}>
                <Category category={x} />
              </li>
            ))}
          </ul>
        )
      }
    </Loaded>
  )
}

function Category({ category }: { category: UnsortedDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const sort = useAction((input: SiteKindInputDto) => api.put(`/shops/unsorted/${encodeURIComponent(category.source)}`, input))
  const choose = (kind: string | null) =>
    sort.mutate({ siteKind: category.siteKind, kind }, { onSuccess: () => toast({ text: kind ? t('unsorted.moved', { n: category.goods }) : t('unsorted.back'), actions: [{ label: t('common.undo'), run: () => sort.mutate({ siteKind: category.siteKind, kind: category.chosen }) }] }) })
  return (
    <div className="grid gap-x-8 gap-y-3 px-4 py-4 sm:px-5 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-1">
        <p className="font-medium">
          <span lang={georgian(category.siteKind)}>{category.siteKind}</span>
          <span className="font-normal text-muted"> · {category.sourceName}</span>
        </p>
        <p className="text-sm text-muted">{t('unsorted.now', { n: category.goods, count: f.num(category.goods), kind: category.kindName })}</p>
        <ul className="space-y-0.5 text-sm">
          {category.titles.map((x) => (
            <li key={x} className="truncate" lang={georgian(x)}>
              {x}
            </li>
          ))}
        </ul>
      </div>
      <div className="space-y-2">
        <KindPicker label={t('unsorted.kind')} value={category.chosen} onChange={choose} hint={category.chosen ? t('unsorted.chosen') : undefined} />
        <ActionError error={sort.error} />
      </div>
    </div>
  )
}

function Disagree() {
  const { t, f } = useI18n()
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Number(params.get('page')) || 1)
  const lines = useDisagree(page)
  return (
    <Loaded query={lines}>
      {(data) =>
        data.total === 0 ? (
          <EmptyState title={t('disagree.none')}>{t('disagree.noneText')}</EmptyState>
        ) : (
          <>
            <p className="mb-3 text-sm text-muted">{t('disagree.count', { n: data.total, count: f.num(data.total) })}</p>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {data.lines.map((x) => (
                <li key={x.productId}>
                  <Line line={x} />
                </li>
              ))}
            </ul>
            <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={(next) => setParams({ tab: 'disagree', page: String(next) })} />
          </>
        )
      }
    </Loaded>
  )
}

/** Each answer chooses a kind for this product, so the line goes and the rules never move it again. */
function Line({ line }: { line: DisagreeLineDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const kinds = useShops().data?.kinds ?? []
  const choose = useAction((input: ProductKindInputDto) => api.put(`/shops/products/${line.productId}/kind`, input))
  const answer = (kind: string | null, text: string) =>
    kind && choose.mutate({ kind }, { onSuccess: () => toast({ text, actions: [{ label: t('common.undo'), run: () => choose.mutate({ kind: null }) }] }) })
  return (
    <div className="grid gap-x-8 gap-y-3 px-4 py-4 sm:px-5 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-1">
        <p className="font-medium">
          <span lang={georgian(line.title)}>{line.title}</span>
          <span className="font-normal text-muted"> · {f.gel(line.price)}</span>
        </p>
        <p className="text-sm text-muted">
          {t('disagree.site', { site: line.sourceName, category: line.siteCategory, kind: line.siteKindName })}
        </p>
        <p className="text-sm">{t('disagree.now', { kind: line.kindName })}</p>
      </div>
      <div className="space-y-2">
        <div className="flex flex-wrap gap-2">
          <Button busy={choose.isPending} onClick={() => answer(line.kind, t('disagree.kept', { kind: line.kindName }))}>
            {t('disagree.right')}
          </Button>
          <Button busy={choose.isPending} onClick={() => answer(line.siteKind, t('disagree.moved', { kind: line.siteKindName }))}>
            {t('disagree.siteRight')}
          </Button>
        </div>
        <KindPicker label={t('disagree.other')} value={null} onChange={(kind) => answer(kind, t('disagree.moved', { kind: kinds.find((k) => k.code === kind)?.name ?? '' }))} />
        <ActionError error={choose.error} />
      </div>
    </div>
  )
}

function Same() {
  const { t, f } = useI18n()
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Number(params.get('page')) || 1)
  const pairs = useSamePairs(page)
  return (
    <Loaded query={pairs}>
      {(data) =>
        data.total === 0 ? (
          <EmptyState title={t('pairs.none')}>{t('pairs.noneText')}</EmptyState>
        ) : data.lines.length === 0 && data.page > 1 ? (
          // An answer takes its pair out at once: a later page can run empty while pairs wait before it.
          <Navigate replace to={`?tab=same&page=${Math.ceil(data.total / data.pageSize)}`} />
        ) : (
          <>
            <p className="mb-3 text-sm text-muted">{t('pairs.count', { n: data.total, count: f.num(data.total) })}</p>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {data.lines.map((x) => (
                <li key={`${x.a.productId}-${x.b.productId}`}>
                  <Pair pair={x} />
                </li>
              ))}
            </ul>
            <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={(next) => setParams({ tab: 'same', page: String(next) })} />
          </>
        )
      }
    </Loaded>
  )
}

/** Both titles, shops, prices and sizes side by side, so that the owner sees what a guess is built from (docs/PLAN_0.10.md, section 9.3). */
function Pair({ pair }: { pair: SameCandidateDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const input: SamePairInputDto = { a: pair.a.productId, b: pair.b.productId }
  const join = useAction(() => api.post<SameJoinedDto>('/shops/same/join', input))
  const not = useAction(() => api.post('/shops/same/not', input))
  const skip = useAction(() => api.post('/shops/same/skip', input))
  const busy = join.isPending || not.isPending || skip.isPending
  const question =
    pair.reason === 'model' ? t('pairs.model', { model: pair.model ?? '' }) : pair.reason === 'barcode' ? t('pairs.barcode') : t('pairs.words', { score: pair.score })
  return (
    <div className="space-y-3 px-4 py-4 sm:px-5">
      <p className="font-medium">
        {question}
        <span className="font-normal text-muted"> · {pair.kindName}</span>
      </p>
      <div className="grid gap-3 sm:grid-cols-2">
        <Side side={pair.a} />
        <Side side={pair.b} />
      </div>
      <div className="flex flex-wrap gap-2">
        <Button kind="primary" busy={join.isPending} disabled={busy} onClick={() => join.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.joined') }) })}>
          {t('pairs.same')}
        </Button>
        <Button busy={not.isPending} disabled={busy} onClick={() => not.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.notSaid') }) })}>
          {t('pairs.not')}
        </Button>
        <Button kind="plain" busy={skip.isPending} disabled={busy} onClick={() => skip.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.skipped') }) })}>
          {t('pairs.skip')}
        </Button>
      </div>
      <ActionError error={join.error ?? not.error ?? skip.error} />
    </div>
  )
}

function Side({ side }: { side: SameSideDto }) {
  const { t, f } = useI18n()
  return (
    <div className="min-w-0 space-y-0.5 rounded-xl border border-line px-3 py-2.5">
      <Link to={`/shops/products/${side.productId}`} className={`${linkClass} block break-words`} lang={georgian(side.title)}>
        {side.title}
      </Link>
      <p className="text-sm">
        <span className="font-semibold tabular-nums">{f.price(side.price)}</span> {t('pairs.shop', { shop: side.shopName })}
        {side.shopCount > 1 && <span className="text-muted"> {t('pairs.more', { n: side.shopCount - 1 })}</span>}
      </p>
      {side.size && <p className="text-sm text-muted">{t('pairs.size', { size: side.size })}</p>}
    </div>
  )
}
