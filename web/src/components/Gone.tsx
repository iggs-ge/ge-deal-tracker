import { useId, useState } from 'react'
import { useProductGone } from '../api/hooks'
import type { GoneShareDto, GoneSpeedDto, GoneVerdict, ProductGoneDto } from '../api/types'
import { useI18n } from '../i18n'
import type { Format } from '../lib/format'
import { Table } from './domain'
import { Loaded, Notice, Section, Tag, TooEarly } from './ui'

// Goods that disappear (docs/PLAN_0.13.md, section 5): the words shared by the Disappeared view, the product block and the tags of idea rows.
// Always "disappeared", never "sold".

type T = ReturnType<typeof useI18n>['t']

/** "9 of 24 (38%)": the share always names its cases. Whole percents. */
export const shareText = (t: T, f: Format, x: GoneShareDto) =>
  t('gone.share', { gone: f.num(x.gone), cases: f.num(x.cases), pct: f.pct(x.cases === 0 ? 0 : Math.round((x.gone / x.cases) * 100), 0) })

/**
 * The verdict in words; "Too early to say" always names its day, "Not enough cases" how many of how many. With enough cases it was too few shops,
 * and it says so.
 */
export function GoneVerdictText({ verdict, count, needed, shops, day }: { verdict: GoneVerdict; count: number; needed: number; shops: number; day: string | null }) {
  const { t, f } = useI18n()
  if (verdict === 'notEnough')
    return (
      <span className="text-muted">
        {count >= needed ? t('gone.verdict.fewShops', { count: f.num(count), shops: f.num(shops) }) : t('gone.verdict.notEnough', { count: f.num(count), needed: f.num(needed) })}
      </span>
    )
  if (verdict === 'tooEarly') return <span className="text-muted">{day ? t('gone.verdict.tooEarly', { day: f.dayShort(day) }) : t('gone.notYet')}</span>
  return <span className="font-medium">{t(`gone.verdict.${verdict}`)}</span>
}

/**
 * The tag of an idea row: "Goes fast" or "Goes slow", only when its kind has that verdict. Its numbers are in its tooltip and in its accessible name
 * (docs/PLAN_0.13.md, section 5.3).
 */
export function SpeedTag({ speed }: { speed: GoneSpeedDto | null | undefined }) {
  const { t, f } = useI18n()
  const tip = useId()
  if (!speed || (speed.verdict !== 'fast' && speed.verdict !== 'slow')) return null
  const words = t('gone.tagTip', { window: speed.window, gone: f.num(speed.gone), cases: f.num(speed.cases) })
  return (
    <span className="group relative inline-flex">
      {/* eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- the numbers behind the tag are read on focus too */}
      <span tabIndex={0} aria-describedby={tip} className="inline-flex min-h-6 items-center rounded-full bg-well px-2.5 outline-offset-2">
        <Tag icon="clock">{t(`gone.verdict.${speed.verdict}`)}</Tag>
      </span>
      <span
        id={tip}
        role="tooltip"
        className="pointer-events-none absolute top-full left-0 z-10 mt-1 hidden w-max max-w-80 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[span:focus-visible]:block"
      >
        {words}
      </span>
    </span>
  )
}

/** A product page, How fast it disappears (docs/PLAN_0.13.md, section 5.1): folded under Price over time, asked only once it is opened. */
export function ProductGone({ productId }: { productId: number }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  const answer = useProductGone(productId, open)
  return (
    <Section title={t('gone.product.title')} hint={t('gone.product.hint')} folded onOpen={() => setOpen(true)}>
      {open && <Loaded query={answer}>{(data) => <ProductGoneBody data={data} />}</Loaded>}
    </Section>
  )
}

function ProductGoneBody({ data }: { data: ProductGoneDto }) {
  const { t, f } = useI18n()
  const summary =
    data.verdict === 'tooEarly' && data.tooEarlyFrom !== null ? (
      <TooEarly day={data.tooEarlyFrom} />
    ) : data.within14 !== null && data.verdict !== 'notEnough' ? (
      <p className="text-sm">
        <GoneVerdictText verdict={data.verdict} count={data.cohort} needed={data.needed} shops={data.neededShops} day={data.tooEarlyFrom} />. {t('gone.product.share', { gone: f.num(data.within14.gone), cases: f.num(data.within14.cases) })}
      </p>
    ) : (
      <Notice>{t('gone.product.notEnough', { count: f.num(data.cohort), needed: f.num(data.needed), shops: f.num(data.neededShops) })}</Notice>
    )
  return (
    <div className="space-y-3">
      {summary}
      {data.cases.length === 0 ? (
        <p className="text-sm text-muted">{t('gone.product.noCases')}</p>
      ) : (
        <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
          <Table
            caption={t('gone.product.title')}
            stack
            head={[t('gone.col.shop'), t('gone.col.firstSeen'), t('gone.col.lastSeen'), t('gone.col.goneOn'), t('gone.col.backOn'), t('gone.col.counted')]}
            rows={data.cases.map((x, at) => ({
              key: `${x.shop}-${x.goneOn}-${at}`,
              cells: [
                x.shop,
                f.dayShort(x.firstSeen),
                f.dayShort(x.lastSeen),
                f.dayShort(x.goneOn),
                x.backOn === null ? '' : f.dayShort(x.backOn),
                x.leftOut === null ? (x.countsFrom === null ? t('gone.counts') : <span key="from" className="text-muted">{t('gone.countsFrom', { day: f.dayShort(x.countsFrom) })}</span>) : <span key="why" className="text-muted">{t(`gone.why.${x.leftOut}`)}</span>,
              ],
            }))}
          />
        </div>
      )}
    </div>
  )
}
