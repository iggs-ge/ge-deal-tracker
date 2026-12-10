import { useEffect, useRef, useState, type ReactNode } from 'react'
import type { ShopCondition, ShopPriceDto, ShopProductDto } from '../api/types'
import { useI18n } from '../i18n'
import { keepPlaces, SERIES, seriesColour } from '../lib/colours'
import { linesOf } from '../lib/history'
import { byPriceNow, DEFAULT_PERIOD, isBigChange, lastOf, PERIOD_CHOICES, priceStats, type PeriodChoice, type PriceStats, type Seen } from '../lib/priceStats'
import { useFilterParams } from '../lib/useParams'
import { ChartCard } from './ChartCard'
import { Age, Change, useAgeWords } from './domain'
import { Checkbox } from './forms'
import { Icon } from './icons'
import { LazyPriceChart } from './LazyChart'
import { lari } from './Landed'
import { usePeriodTable } from './periodTable'
import { FilterRow, Notice, StatTile, Tag } from './ui'

/** At most 5 lines: there are 5 series colours (DESIGN.md, Charts). */
const MOST_LINES = SERIES.length

const isPeriod = (value: string): value is PeriodChoice => (PERIOD_CHOICES as readonly string[]).includes(value)
const conditionOf = (line: ReturnType<typeof linesOf>[number]): ShopCondition => line.periods.at(-1)!.condition

/**
 * Price over time of one product across its shops (docs/PLAN_0.12.md, section 8.1): the choices, four tiles (cheapest now, its change, lowest,
 * highest), the chart and its table. The choices are in the address (`days`, `condition`, `shops`), so a view can be kept. Used on the product page
 * and on Dashboards, Product prices.
 */
export function PriceOverTime({ product, usLanded }: { product: ShopProductDto; usLanded?: { gel: number; seenAt: string } }) {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const periodTable = usePeriodTable()
  const priceFor = (product.cheapest ?? product.prices[0])?.priceFor ?? 'piece'
  const every = linesOf(product.history, priceFor)
  const conditions = [...new Set(every.map(conditionOf))].toSorted((a, b) => Number(b === 'new') - Number(a === 'new'))
  const condition = conditions.find((x) => x === get('condition')) ?? conditions[0]
  const lines = every.filter((x) => conditionOf(x) === condition)
  const days = get('days')
  const choice = isPeriod(days) ? days : DEFAULT_PERIOD
  const stats = priceStats(lines, choice)
  // The cheapest now may be a price to check first, which the top of the page leaves out: then the tile says so (one rule for "cheapest" on a page).
  const doubtful = product.prices.find((x) => x.current && x.verdict === 'checkFirst' && x.itemId === stats.now?.key) ?? null

  // The cheapest 5 now, or the shops chosen in the address. A shop keeps its colour when another one is hidden (DESIGN.md, The Fixed Order Rule).
  const ordered = byPriceNow(lines)
  const asked = get('shops').split(',').map(Number).filter((id) => lines.some((x) => x.key === id)).slice(0, MOST_LINES)
  const chosen = asked.length > 0 ? asked : ordered.slice(0, MOST_LINES).map((x) => x.key)
  const [places, setPlaces] = useState(() => keepPlaces<number>([], chosen))
  const next = keepPlaces(places, chosen)
  if (next.join() !== places.join()) setPlaces(next)
  const colour = (key: number) => seriesColour(key, next)

  if (lines.length === 0) return <p className="py-2 text-muted">{t('shopHistory.none')}</p>

  const drawn = stats.lines.filter((x) => chosen.includes(x.key))
  const choose = (keys: number[]) => set({ shops: keys.join(',') })
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-end gap-x-4 gap-y-3">
        <FilterRow
          label={t('overTime.choices')}
          filters={[
            { key: 'days', label: t('overTime.period'), initial: DEFAULT_PERIOD, options: PERIOD_CHOICES.map((x) => ({ value: x, label: x === 'all' ? t('overTime.all') : t('overTime.days', { n: x }) })) },
            ...(conditions.length > 1 ? [{ key: 'condition', label: t('overTime.condition'), initial: conditions[0], options: conditions.map((x) => ({ value: x, label: t(`cond.${x}`) })) }] : []),
          ]}
        />
        {lines.length > 1 && <ShopChoice lines={ordered} chosen={chosen} custom={asked.length > 0} onChoose={choose} />}
      </div>

      {stats.lines.length === 0 ? (
        <Notice>{t('overTime.noneInPeriod')}</Notice>
      ) : (
        <>
          <Tiles stats={stats} doubtful={doubtful} trusted={product.cheapest} />
          {drawn.length < stats.lines.length && <p className="-mt-2 text-sm text-muted">{t('overTime.tilesAll', { n: stats.lines.length })}</p>}
          {/* Prices of one day, still current: no day can be promised (sites are read every 3 to 6 days), only the next look. */}
          {stats.oneDay !== null && stats.now !== null && <Notice>{t('overTime.seenOneDay', { day: f.dayShort(stats.oneDay) })}</Notice>}
          <ChartCard
            title={conditions.length > 1 ? `${t('overTime.chart')}, ${t(`cond.${condition}`).toLowerCase()}` : t('overTime.chart')}
            note={
              <>
                {t('overTime.chartNote')}
                {usLanded && <span className="block">{t('overTime.usLandedNote', { gel: lari(usLanded.gel), when: f.relative(usLanded.seenAt) })}</span>}
              </>
            }
            legend={drawn.map((x) => ({ key: x.key, name: x.name, colour: colour(x.key) }))}
            after={stats.lines.length > drawn.length ? t('shopHistory.more', { n: stats.lines.length - drawn.length }) : undefined}
            table={{
              caption: t('overTime.chart'),
              stack: true,
              // The periods that reach into the chosen period, with what the shop says: the price history of 0.11.
              also: { ...periodTable(t('overTime.every'), t('filter.shop'), lines.map((x) => ({ ...x, periods: x.periods.filter((p) => p.lastDay >= stats.from) }))), stack: true },
              head: [t('filter.shop'), t('overTime.now'), t('overTime.first'), t('overTime.changeCol'), t('overTime.lowest'), t('overTime.highest')],
              rows: stats.lines.map((x) => ({
                key: String(x.key),
                cells: [
                  x.name,
                  <Price key="now" seen={x.now} old={!x.current} />,
                  <Price key="first" seen={x.first} on />,
                  <span key="change">
                    <Change gel={x.change.gel} pct={x.change.pct} />
                    <BigChange pct={x.change.pct} />
                  </span>,
                  <Price key="low" seen={x.lowest} on />,
                  <Price key="high" seen={x.highest} on />,
                ],
              })),
            }}
          >
            <LazyPriceChart title={t('overTime.chart')} lines={drawn.map((x) => ({ key: x.key, name: x.name, colour: colour(x.key), periods: lines.find((l) => l.key === x.key)!.periods }))} from={stats.from} to={stats.to} reference={usLanded && { value: usLanded.gel, label: t('overTime.usLanded', { when: f.relative(usLanded.seenAt) }) }} />
          </ChartCard>
          <p className="max-w-[65ch] text-sm text-muted">{t('overTime.changeNote')}</p>
        </>
      )}
    </div>
  )
}

/** A price in the table, with its age: "seen today", or with `on` "seen on 8 Dec". An old price is grey. */
function Price({ seen, on = false, old = false }: { seen: Seen; on?: boolean; old?: boolean }) {
  const { f } = useI18n()
  return (
    <>
      <span className={`block font-medium ${old ? 'text-muted' : ''}`}>{f.price(seen.price)}</span>
      <Age day={seen.day} on={on} oldNote={old} />
    </>
  )
}

/** "Check it first" under a change of more than 40%: such a jump is often a wrong match, an accessory or a price for another amount (PLAN_0.12, 7.3). */
export function BigChange({ pct }: { pct: number }) {
  const { t } = useI18n()
  if (!isBigChange(pct)) return null
  return (
    <span className="mt-1 block">
      <Tag tone="warn">{t('shopVerdict.checkFirst')}</Tag>
    </span>
  )
}

/** Cheapest now, the change of the cheapest, lowest and highest (a KPI row of 4). */
function Tiles({ stats, doubtful, trusted }: { stats: PriceStats; doubtful: ShopPriceDto | null; trusted: ShopPriceDto | null }) {
  const { t, f } = useI18n()
  const { age } = useAgeWords()
  const left = doubtful && <span className="mt-1 block text-sm">{t('overTime.leftOut', { shop: doubtful.shopName, price: f.price(doubtful.price) })}</span>
  const on = (seen: Seen) => t('age.on', { day: f.dayShort(seen.day) })
  const base = stats.base ?? stats.from
  const since = !stats.ourFirst
    ? t('overTime.since', { day: f.dayShort(base) })
    : stats.fullFrom === null
      ? t('overTime.sinceAll', { day: f.dayShort(base) })
      : t('overTime.sinceFirst', { day: f.dayShort(base), n: daysOf(stats), full: f.dayShort(stats.fullFrom) })
  let change: ReactNode
  if (stats.change === null) change = <StatTile label={t('overTime.change')} value={<span className="text-muted">–</span>} change={<span className="text-sm">{t(stats.oneDay !== null && stats.now !== null ? 'overTime.oneDay' : 'overTime.noneNowNote')}</span>} />
  else {
    const { gel, pct } = stats.change
    const down = gel < 0
    // As Change writes it: the arrow gives the direction, the amount has no sign ("▼ 12 ₾ (−8%)").
    const amount = f.price(Math.abs(gel))
    change = (
      <StatTile
        label={t('overTime.change')}
        value={
          gel === 0 ? (
            t('change.none')
          ) : (
            <span className="inline-flex items-baseline gap-1.5">
              <span aria-hidden="true" className={`text-base ${down ? 'text-down' : 'text-up'}`}>
                {down ? '▼' : '▲'}
              </span>
              <span aria-hidden="true">{amount}</span>
              <span className="sr-only">{t(down ? 'change.down' : 'change.up', { amount: amount.replace(/\s₾$/u, '') })}</span>
            </span>
          )
        }
        change={
          <>
            <span className="text-sm">{[gel === 0 ? null : f.changePct(pct), since].filter(Boolean).join(' ')}</span>
            <BigChange pct={pct} />
          </>
        }
        age={stats.start && t('overTime.knew', { day: f.dayShort(stats.start.day), n: stats.start.shops })}
      />
    )
  }
  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      {stats.now && doubtful && trusted ? (
        <StatTile
          label={t('overTime.cheapestTrusted')}
          value={f.price(trusted.price)}
          change={
            <>
              <span className="text-sm">{trusted.shopName}</span>
              {left}
            </>
          }
          age={t('shop.seen', { when: age(trusted.seenOn, trusted.seenAt) })}
        />
      ) : stats.now ? (
        <StatTile label={t('overTime.cheapestNow')} value={f.price(stats.now.price)}
          change={
            <>
              <span className="text-sm">{stats.now.name}</span>
              {doubtful && <span className="mt-1 block text-sm">{t('shopVerdict.checkFirst')}</span>}
            </>
          }
          age={t('shop.seen', { when: age(stats.now.day, null) })} />
      ) : (
        <StatTile label={t('overTime.cheapestNow')} value={<span className="text-muted">{t('overTime.noneNow')}</span>} change={<span className="text-sm">{t('overTime.noneNowNote')}</span>} />
      )}
      {change}
      {stats.lowest && <StatTile label={t('overTime.lowest')} value={f.price(stats.lowest.price)} change={<span className="text-sm">{stats.lowest.name}</span>} age={on(stats.lowest)} />}
      {stats.highest && <StatTile label={t('overTime.highest')} value={f.price(stats.highest.price)} change={<span className="text-sm">{stats.highest.name}</span>} age={on(stats.highest)} />}
    </div>
  )
}

/** The days of the chosen period: 30 for "30 days". */
const daysOf = (stats: PriceStats) => Math.round((Date.parse(stats.to) - Date.parse(stats.from)) / 86_400_000)

/** The shops on the chart: the cheapest 5 now, or up to 5 chosen from a list of the product's shops with their price and age. */
function ShopChoice({ lines, chosen, custom, onChoose }: { lines: ReturnType<typeof linesOf>; chosen: number[]; custom: boolean; onChoose: (keys: number[]) => void }) {
  const { t, f } = useI18n()
  const full = chosen.length >= MOST_LINES
  const box = useRef<HTMLDetailsElement>(null)
  const [open, setOpen] = useState(false)
  // It is drawn over the page: a click outside closes it, and Escape too, with the focus back on its button (DESIGN.md, the More menu).
  useEffect(() => {
    if (!open) return
    const away = (e: PointerEvent) => {
      if (box.current && !box.current.contains(e.target as Node)) box.current.open = false
    }
    const escape = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || !box.current?.contains(document.activeElement)) return
      box.current.open = false
      box.current.querySelector('summary')?.focus()
    }
    document.addEventListener('pointerdown', away)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('pointerdown', away)
      document.removeEventListener('keydown', escape)
    }
  }, [open])
  return (
    <details ref={box} className="group relative min-w-0" onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary className="inline-flex min-h-9 cursor-pointer list-none items-center gap-1.5 rounded-full bg-press px-4 text-sm font-medium hover:bg-press-more max-lg:min-h-11 [&::-webkit-details-marker]:hidden">
        <span className="text-muted">{t('overTime.shops')}</span>
        {custom ? t('overTime.shopsChosen', { n: chosen.length }) : t('overTime.shopsCheapest', { n: Math.min(MOST_LINES, lines.length) })}
        <Icon name="down" className="size-4 transition-transform group-open:rotate-180" />
      </summary>
      <div className="absolute top-full left-0 z-20 mt-1 w-80 max-w-[calc(100vw-2rem)] rounded-xl bg-float p-3 shadow-card ring-1 ring-press">
        <ul className="max-h-72 space-y-0.5 overflow-y-auto">
          {lines.map((x) => {
            const last = lastOf(x)!
            const on = chosen.includes(x.key)
            return (
              <li key={x.key}>
                <Checkbox checked={on} disabled={!on && full} onChange={(yes) => onChoose(yes ? [...chosen, x.key] : chosen.filter((k) => k !== x.key))}>
                  <span className="font-medium">{x.name}</span> <span className={last.current ? '' : 'text-muted'}>{f.price(last.seen.price)}</span>
                  <span className="block text-caption">
                    <Age day={last.seen.day} oldNote />
                  </span>
                </Checkbox>
              </li>
            )
          })}
        </ul>
        {full && lines.length > MOST_LINES && <p className="mt-2 text-sm text-muted">{t('overTime.shopsMost', { n: MOST_LINES })}</p>}
        {custom && (
          <button type="button" onClick={() => onChoose([])} className="mt-2 min-h-9 text-sm text-link hover:underline">
            {t('overTime.shopsReset', { n: Math.min(MOST_LINES, lines.length) })}
          </button>
        )}
      </div>
    </details>
  )
}
