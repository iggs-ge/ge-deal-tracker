import { useState } from 'react'
import { Link, Navigate, useParams, useSearchParams } from 'react-router'
import { useFinds, useSaveShopSettings, useShops, useShopSettings, useShopTargets } from '../api/hooks'
import type { FindFilterDto, FindsDto, ShopCondition, ShopKindDto } from '../api/types'
import { UsaFindBlock, UsShopsFindBlock } from '../components/AbroadPairs'
import { Chip } from '../components/Chip'
import { Coverage } from '../components/Coverage'
import { Pager } from '../components/domain'
import { MultiPicker, NumberField, SelectField } from '../components/forms'
import { SaveSearch } from '../components/SaveSearch'
import { DidYouMean } from '../components/ShopKinds'
import { ShopSearch } from '../components/SearchForm'
import { ShopLines, TypePriceLink } from '../components/shops'
import { isAddress } from '../components/SecondHandSearch'
import { TellMeButton } from '../components/TellMeDialog'
import { BackLink, Button, ButtonLink, chipClass, EmptyState, linkClass, Loaded, Page } from '../components/ui'
import { UnknownLink } from '../components/UnknownLink'
import { FindUpdateLine } from '../components/UpdateNow'
import { useI18n } from '../i18n'
import { CONDITIONS, conditionsOf, FACT, FIND_ORDERS, findQuery, findText, MAIN_FACTS, NOT_SAID, OFFER_FILTERS, rangeOf, toggleCondition, toRange, withNotSaid, withoutUnderstood } from '../lib/finds'
import { groupOf, MAX_PRICE, OR, several } from '../lib/priceFilters'
import { childrenOf, kindPath, parseSize, pathOf, PRICES, WHOM } from '../lib/shops'
import { lineFor } from '../lib/targetOf'
import { useDraft, useFilterParams } from '../lib/useParams'

/** A kind of the route: its own page with the same filters. Old addresses with filters of offers go to the list of offers. */
export function ShopKindPage() {
  const { code = '' } = useParams()
  const [params] = useSearchParams()
  const shops = useShops()
  const { t } = useI18n()
  if (OFFER_FILTERS.some((x) => params.has(x))) {
    params.set('kind', code)
    return <Navigate replace to={`${PRICES}?${params}`} />
  }
  return (
    <Loaded query={shops}>
      {({ kinds }) => {
        const kind = kinds.find((k) => k.code === code)
        return kind ? (
          <Find key={kind.code} kind={kind} kinds={kinds} />
        ) : (
          <Page title={t('error.noPage')}>
            <EmptyState title={t('kinds.gone')} action={<ButtonLink to="/shops">{t('nav.shops')}</ButtonLink>} />
          </Page>
        )
      }}
    </Loaded>
  )
}

/** Fewer lines than this: "Who sells such things" comes before them. */

/** Words, a kind, or both: one page for finding anything. */
export function FindPage() {
  const shops = useShops()
  return <Loaded query={shops}>{({ kinds }) => <Find kinds={kinds} />}</Loaded>
}

function Find({ kind, kinds }: { kind?: ShopKindDto; kinds: ShopKindDto[] }) {
  const { t, f } = useI18n()
  const [params] = useSearchParams()
  const { get } = useFilterParams()
  const settings = useShopSettings().data
  const q = get('q').trim()
  const chosen = kind ?? kinds.find((k) => k.code === get('kind'))
  const own = chosen?.sized ? (settings?.sizes ?? []).filter((x) => x.type === chosen.sized && x.names.length > 0).flatMap((x) => x.names) : []
  const group = groupOf(kinds, chosen)
  const liked = settings?.orders.find((x) => x.group === group)
  const query = findQuery(params, kind?.code ?? null, own.length > 0)
  // The order that the customer chose for lists of this group stays, until the address says another one.
  query.order ??= FIND_ORDERS.find((x) => x === liked?.order) ?? null
  const finds = useFinds(query)
  const above = kind && pathOf(kinds, kind.code).at(-2)
  const children = kind ? childrenOf(kinds, kind.code) : []
  const title = kind ? kind.name : q ? t('find.words', { q }) : chosen ? chosen.name : t('find.title')
  const measured = chosen && !chosen.sized ? parseSize(get('size')) : null
  const about = chosen && { kindCode: chosen.code, brand: get('brand') || null, shopCode: get('shop') || null, sizeAmount: measured?.sizeAmount, sizeUnit: measured?.sizeUnit, sizeName: chosen.sized && !['', 'my', 'any'].includes(get('size')) ? get('size') : null, forWhom: WHOM.find((x) => x === get('for')) ?? null }
  // A line that holds the same is on the list already, also when Save search made it: no second one (review of 0.12, round 2).
  const targets = useShopTargets().data
  const tracked = chosen && about ? lineFor(targets, { ...about, forWhom: chosen.sized ? about.forWhom : null }) : undefined
  // The answer comes first, also when it is a few lines or none, then where else to look; who sells such things is folded under them
  // (docs/PLAN_0.12.md, section 6, finding 11; task test of 0.12, task 9). A link is no kind of thing: who sells "such things" says nothing about it.
  const coverage = ((q && !isAddress(q)) || chosen) && <Coverage q={q || null} kind={chosen?.code ?? null} folded />
  return (
    <>
      <BackLink to={above ? kindPath(above.code) : '/shops'}>{above ? above.name : t('nav.shops')}</BackLink>
      <Page
        title={title}
        lead={finds.data && finds.data.total > 0 && t('find.lead', { n: finds.data.total, count: f.num(finds.data.total), sellers: finds.data.sellers })}
        actions={
          <>
            {chosen && about && !chosen.noReader && <TellMeButton about={about} targetId={tracked?.id ?? null} label="tellMe.kind" />}
            <SaveSearch name={[title, ...[get('brand'), get('shop')].filter(Boolean)].join(', ')} />
          </>
        }
      >
        {!kind && <ShopSearch results="/shops/find" />}
        {!kind && q.length > 1 && <DidYouMean q={q} results="/shops/find" />}
        {children.length > 0 && (
          <nav aria-label={t('tree.inside')} className="-mt-3 flex flex-wrap gap-2">
            {children.map((x) => (
              <Link key={x.code} to={kindPath(x.code)} className={`${chipClass} bg-surface shadow-card hover:bg-well ${x.priceCount === 0 ? 'text-muted' : ''}`}>
                {x.name}
              </Link>
            ))}
          </nav>
        )}
        <Loaded query={finds}>
          {(data) => (
            <div className="space-y-6">
              {/* Filters with nothing to filter are noise; a chosen one stays, so that it can be taken away. */}
              {(data.total > 0 || data.oldCount > 0 || data.understood.some((x) => x.filter !== 'kind') || [...params.keys()].some((x) => x !== 'q' && x !== 'kind')) && <Filters data={data} fixedKind={kind} own={own} order={String(query.order ?? '')} group={group} />}
              <Found data={data} kind={chosen} mySizes={query.size === 'my' ? [...new Set(own)].join(', ') : ''} find={findText(query)} name={title} />
            </div>
          )}
        </Loaded>
        {coverage}
      </Page>
    </>
  )
}

/** Conditions, what the words meant, and the filters that the goods here have. Each value says how many there are. */
function Filters({ data, fixedKind, own, order, group }: { data: FindsDto; fixedKind?: ShopKindDto; own: string[]; order: string; group: string }) {
  const { t, f } = useI18n()
  const [params] = useSearchParams()
  const { get, set } = useFilterParams()
  const save = useSaveShopSettings()
  /** Remembered quietly for all lists of this group, as the list of offers does. */
  const choose = (next: string) => {
    set({ order: next })
    save.mutate(({ orders }) => {
      const now = orders.find((x) => x.group === group)
      const others = orders.filter((x) => x.group !== group)
      return { orders: next || now?.full ? [...others, { group, order: next || null, full: now?.full ?? false }] : others }
    })
  }
  // Open when one of its filters is in the address, so that nothing chosen is out of sight.
  const [more, setMore] = useState(() => Boolean(params.get('min')) || [...params.keys()].some((x) => x.startsWith(FACT) && !data.filters.slice(0, MAIN_FACTS).some((m) => FACT + m.code === x)))
  const amount = (key: string) => Number(get(key)) || null
  const [max, setMax] = useDraft(amount('max'), (value) => set({ max: value === null ? '' : String(value) }))
  const [min, setMin] = useDraft(amount('min'), (value) => set({ min: value === null ? '' : String(value) }))
  const conditions = conditionsOf(get('condition'))
  const counted = (list: { value: string; name: string; count: number }[]) => list.map((x) => ({ value: x.value, label: x.name, note: f.num(x.count) }))
  const facts = data.filters
  const main = facts.slice(0, MAIN_FACTS)
  const rest = facts.slice(MAIN_FACTS)
  const kindOptions = [{ value: '', label: t('find.anyKind') }, ...data.kinds.map((x) => ({ value: x.value, label: t('filter.option', { name: x.name, n: f.num(x.count) }) }))]
  const sized = data.sizes.length > 0 || own.length > 0
  return (
    <div className="space-y-3">
      {data.understood.some((x) => x.filter !== 'kind') && (
        <div className="flex flex-wrap items-center gap-2" aria-label={t('find.understood')}>
          <span className="text-sm text-muted">{t('find.understood')}</span>
          {data.understood
            .filter((x) => x.filter !== 'kind')
            .map((x) => (
              <Chip key={x.filter} text={x.name} onRemove={() => set(withoutUnderstood(data, x.filter))} />
            ))}
        </div>
      )}
      <fieldset className="flex flex-wrap gap-2">
        <legend className="sr-only">{t('find.condition')}</legend>
        {CONDITIONS.filter((x) => (data.conditions[x] ?? 0) > 0 || conditions.includes(x)).map((x) => (
          <ConditionTick key={x} condition={x} count={data.conditions[x] ?? 0} on={conditions.includes(x)} onChange={() => set({ condition: toggleCondition(get('condition'), x) })} />
        ))}
      </fieldset>
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {!fixedKind && <SelectField label={t('typed.kind')} value={get('kind')} onChange={(kind) => set({ kind, size: '', ...noFacts(params) })} options={kindOptions} />}
        {main.map((x) => (
          <FactFilter key={x.code} filter={x} />
        ))}
        <MultiPicker label={t('filter.brand')} values={several(get('brand'))} onChange={(next) => set({ brand: next.join(OR) })} options={counted(data.brands)} onlyKnown={{ note: t('filter.unknownBrand') }} empty={t('common.any')} />
        <MultiPicker label={t('filter.shop')} values={several(get('shop'))} onChange={(next) => set({ shop: next.join(OR) })} options={counted(data.shops)} onlyKnown={{ note: t('want.unknownShop') }} empty={t('common.any')} all />
        <NumberField label={t('prices.upTo')} value={max} onChange={setMax} min={0.05} max={MAX_PRICE} unit="₾" />
        {sized && (
          <SelectField
            label={t('filter.sizeLabel')}
            value={get('size')}
            onChange={(size) => set({ size })}
            options={[
              ...(own.length > 0 ? [{ value: '', label: t('filter.mySizes', { sizes: [...new Set(own)].join(', ') }) }, { value: 'any', label: t('common.any') }] : [{ value: '', label: t('common.any') }]),
              ...data.sizes.map((x) => ({ value: x.value, label: t('filter.option', { name: x.name, n: f.num(x.count) }) })),
            ]}
          />
        )}
        {/* Milk has amounts as sizes, and is for nobody in particular. */}
        {sized && (data.kind ? Boolean(data.kind.sized) : true) && <SelectField label={t('filter.for')} value={get('for')} onChange={(whom) => set({ for: whom })} options={[{ value: '', label: t('common.any') }, ...WHOM.map((x) => ({ value: x as string, label: t(`whom.${x as 'women'}`) }))]} />}
        <SelectField
          label={t('prices.order')}
          value={order}
          onChange={choose}
          options={[{ value: '', label: t('find.order.normal') }, ...FIND_ORDERS.filter((x) => x !== 'best' && (x !== 'unit' || data.kind?.unit)).map((x) => ({ value: x, label: x === 'unit' ? t('find.order.unit') : t(`order.${x}`) }))]}
        />
      </div>
      <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
        <Button aria-expanded={more} aria-controls="more-filters" onClick={() => setMore(!more)}>
          {t('prices.more')}
        </Button>
        {order && (
          <Button kind="plain" onClick={() => choose('')}>
            {t('prices.normalOrder')}
          </Button>
        )}
        {data.tooMany && <p className="text-sm text-muted">{t('find.tooMany')}</p>}
      </div>
      {more && (
        <div id="more-filters" className="grid grid-cols-2 gap-3 rounded-2xl bg-surface p-4 shadow-card sm:p-5 lg:grid-cols-4">
          {rest.map((x) => (
            <FactFilter key={x.code} filter={x} />
          ))}
          <NumberField label={t('prices.from')} value={min} onChange={setMin} min={0.05} max={MAX_PRICE} unit="₾" />
        </div>
      )}
    </div>
  )
}

const noFacts = (params: URLSearchParams) => Object.fromEntries([...params.keys()].filter((x) => x.startsWith(FACT)).map((x) => [x, '']))

/** A tick that is a button: the condition with its count. */
function ConditionTick({ condition, count, on, onChange }: { condition: ShopCondition; count: number; on: boolean; onChange: () => void }) {
  const { t, f } = useI18n()
  return (
    <button
      type="button"
      aria-pressed={on}
      onClick={onChange}
      className={`${chipClass} gap-2 transition-colors ${on ? 'bg-accent text-white hover:bg-accent-press' : 'bg-surface text-ink shadow-card hover:bg-well'}`}
    >
      {t(`cond.${condition}`)}
      <span className={`tabular-nums ${on ? 'text-white/85' : 'text-muted'}`}>{f.num(count)}</span>
    </button>
  )
}

/** Words are chosen from a list. Numbers from one value to another, both of the values that exist. */
function FactFilter({ filter }: { filter: FindFilterDto }) {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const key = FACT + filter.code
  const value = several(get(key)).filter((x) => x !== NOT_SAID).join(OR)
  const change = (next: string) => set({ [key]: next && withNotSaid(next, several(get(key)).includes(NOT_SAID)) })
  const options = filter.values.map((x) => ({ value: x.value, label: t('filter.option', { name: x.name, n: f.num(x.count) }) }))
  const known = (chosen: string) => (chosen && !filter.values.some((x) => x.value === chosen) ? [{ value: chosen, label: chosen }] : [])
  if (!filter.isNumber)
    return <SelectField label={filter.name} value={value} onChange={change} options={[{ value: '', label: t('common.any') }, ...known(value), ...options]} />
  const { from, to } = rangeOf(value)
  return (
    <fieldset className="col-span-2 grid grid-cols-2 gap-3">
      <legend className="sr-only">{filter.name}</legend>
      <SelectField label={t('find.factFrom', { name: filter.name })} value={from} onChange={(next) => change(toRange(next, to, filter.values))} options={[{ value: '', label: t('common.any') }, ...known(from), ...options]} />
      <SelectField label={t('find.factTo', { name: filter.name })} value={to} onChange={(next) => change(toRange(from, next, filter.values))} options={[{ value: '', label: t('common.any') }, ...known(to), ...options]} />
    </fieldset>
  )
}

function Found({ data, kind, mySizes, find, name }: { data: FindsDto; kind?: ShopKindDto; mySizes: string; find: string; name: string }) {
  const { t, f } = useI18n()
  const [params] = useSearchParams()
  const { get, set } = useFilterParams()
  const asked = [...params.entries()].filter(([key, value]) => key.startsWith(FACT) && value)
  const unsaid = asked.filter(([key, value]) => (data.notSaid[key.slice(FACT.length)] ?? 0) > 0 && !several(value).includes(NOT_SAID))
  const nameOf = (key: string) => data.filters.find((x) => FACT + x.code === key)?.name ?? key.slice(FACT.length)
  const removable: { key: string; text: string; without?: string; change?: Record<string, string> }[] = [
    // What the words said comes first: "winter jacket women M" can be made wider again.
    ...data.understood.filter((x) => x.filter !== 'kind').map((x) => ({ key: `understood-${x.filter}`, text: x.name, change: withoutUnderstood(data, x.filter) })),
    ...(mySizes ? [{ key: 'size', text: t('mine.sizes', { sizes: mySizes }), without: 'any' }] : []),
    ...asked.map(([key, value]) => ({ key, text: `${nameOf(key)}: ${value.replace(`${OR}${NOT_SAID}`, '').replace(NOT_SAID, t('find.notSaid'))}` })),
    ...(['brand', 'shop', 'min', 'max', 'size', 'for', 'condition'] as const).filter((x) => get(x) && !(x === 'size' && get(x) === 'any')).map((x) => ({ key: x as string, text: x === 'condition' ? t('find.conditions') : x === 'min' ? t('filter.from', { value: f.price(Number(get(x))) }) : x === 'max' ? t('filter.to', { value: f.price(Number(get(x))) }) : get(x) })),
  ]
  return (
    <div className="space-y-4">
      <div className="space-y-1 text-sm text-muted empty:hidden">
        {unsaid.map(([key, value]) => (
          <p key={key}>
            {t('find.unsaid', { n: data.notSaid[key.slice(FACT.length)], name: nameOf(key).toLowerCase() })}{' '}
            <button type="button" className={linkClass} onClick={() => set({ [key]: withNotSaid(value, true) })}>
              {t('find.showThem')}
            </button>
          </p>
        ))}
        {data.oldCount > 0 && get('old') !== '1' && (
          <p>
            {t('find.old', { n: data.oldCount, count: f.num(data.oldCount) })}{' '}
            <button type="button" className={linkClass} onClick={() => set({ old: '1' })}>
              {t('find.showThem')}
            </button>
          </p>
        )}
        {get('old') === '1' && (
          <p>
            {t('find.onlyOld')}{' '}
            <button type="button" className={linkClass} onClick={() => set({ old: '' })}>
              {t('find.current')}
            </button>
          </p>
        )}
      </div>
      {data.lines.length > 0 ? (
        <>
          <FindUpdateLine find={find} name={name} />
          <ShopLines lines={data.lines} byUnit={get('order') === 'unit' || (!get('order') && Boolean(data.kind?.unit))} />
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
      ) : removable.length > 0 ? (
        <EmptyState
          title={t('prices.nothing', { filters: removable.map((x) => x.text).join(', ') })}
          action={removable.map((x) => (
            <Button key={x.key} onClick={() => set(x.change ?? { [x.key]: x.without ?? '' })}>
              {t('product.without', { filter: x.text })}
            </Button>
          ))}
        />
      ) : isAddress(get('q').trim()) ? (
        <UnknownLink url={get('q').trim()} />
      ) : (
        <EmptyState
          title={t(kind?.noReader ? 'prices.noReader' : 'find.nothing')}
          action={
            <>
              {/* Where else to look comes right after the answer: the same words among second-hand offers. */}
              {(get('q').trim() || kind) && (
                <ButtonLink kind="primary" to={`/second-hand?q=${encodeURIComponent(get('q').trim() || kind!.name)}`}>
                  {t('find.secondHand')}
                </ButtonLink>
              )}
              <TypePriceLink q={get('q')} />
            </>
          }
        >
          {t(kind?.noReader ? 'prices.noReaderText' : 'find.nothingText')}
        </EmptyState>
      )}
      <UsaFindBlock q={get('q')} />
      <UsShopsFindBlock q={get('q')} />
    </div>
  )
}
