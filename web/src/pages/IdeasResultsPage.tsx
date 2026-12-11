import { useId, useState } from 'react'
import { Link } from 'react-router'
import { useIdeaRows, useIdeasResults } from '../api/hooks'
import type { FlipSummaryDto, IdeaKindResultDto, IdeaLookDto, IdeaRowDto, IdeasResultsDto } from '../api/types'
import { ChartCard } from '../components/ChartCard'
import { Age, Pager, Table } from '../components/domain'
import { ResellFrame } from '../components/Resell'
import { useAsOf } from '../components/Today'
import { EmptyState, FilterRow, linkClass, Loaded, Section, StatTile, TooEarly } from '../components/ui'
import { useI18n, type Key } from '../i18n'
import { today } from '../lib/format'
import { useFilterParams } from '../lib/useParams'

const AFTER = ['7', '30', '90'] as const
const KINDS = ['chance', 'budget', 'niche', 'good', 'usa', 'hold'] as const
/** The parts of a bar, in this order. Held, shrank and gone take the first, second and fourth series hue (validated as a set, light and dark); unknown is
 * the neutral flat and is always named in words beside the bar (DESIGN.md, Chart colours). */
const PARTS = [
  { key: 'held', fill: 'bg-series' },
  { key: 'shrank', fill: 'bg-series2' },
  { key: 'gone', fill: 'bg-series4' },
  { key: 'unknown', fill: 'bg-flat' },
] as const

type Part = (typeof PARTS)[number]['key']

const pick = <T extends string>(value: string, choices: readonly T[], initial: T): T => ((choices as readonly string[]).includes(value) ? (value as T) : initial)
const kindKey = (kind: string, one = false) => `ideasDid.${one ? 'kind1' : 'kinds'}.${kind}` as Key
/** What each kind of idea was compared to. */
const REFERENCE: Partial<Record<string, Key>> = {
  chance: 'ideasDid.ref.otherShop',
  budget: 'ideasDid.ref.otherShop',
  usa: 'ideasDid.ref.georgia',
  good: 'ideasDid.ref.usual',
  hold: 'ideasDid.ref.breakEven',
}

/**
 * Resell, How ideas did (docs/PLAN_0.13.md, section 6.1): each idea written down on the day it was shown, looked at again after 7, 30 or 90 days on
 * asking prices. Every number names its cases; a share needs 10 judged. Only "Real purchases" is money really made.
 */
export function IdeasResultsPage() {
  const { t } = useI18n()
  const { get } = useFilterParams()
  const after = pick(get('after'), AFTER, '7')
  const kind = pick(get('kind'), ['', ...KINDS], '')
  const answer = useIdeasResults({ after, kind })
  return (
    <ResellFrame lead={t('ideasDid.lead')}>
      <FilterRow
        label={t('ideasDid.choices')}
        filters={[
          { key: 'after', label: t('ideasDid.after'), initial: '7', options: AFTER.map((x) => ({ value: x, label: t('ideasDid.days', { n: x }) })) },
          { key: 'kind', label: t('ideasDid.kind'), initial: '', as: 'select', options: [{ value: '', label: t('ideasDid.allKinds') }, ...KINDS.map((x) => ({ value: x, label: t(kindKey(x)) }))] },
        ]}
      />
      <Loaded query={answer} rows={4}>
        {(data) => <Results data={data} kind={kind} />}
      </Loaded>
    </ResellFrame>
  )
}

function Results({ data, kind }: { data: IdeasResultsDto; kind: string }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  // Unknown cases measured nothing: a share rests only on those with a price.
  const known = data.judged - data.unknown
  /** What the sign of the middle change means: for good prices the lowest price later against the price, else the price it was compared to. */
  const changeMeaning = (pct: number, good: boolean) => {
    const size = f.pct(Math.abs(Math.round(pct)), 0)
    if (Math.round(pct) === 0) return t(good ? 'ideasDid.goodSame' : 'ideasDid.changeSame')
    return pct < 0 ? t(good ? 'ideasDid.goodDown' : 'ideasDid.changeDown', { pct: size }) : t(good ? 'ideasDid.goodUp' : 'ideasDid.changeUp', { pct: size })
  }
  return (
    <div className="space-y-8">
      {data.written === 0 ? (
        <EmptyState title={t('ideasDid.emptyTitle')}>
          <p>{t(kind ? 'ideasDid.kindEmpty' : 'ideasDid.emptyText')}</p>
        </EmptyState>
      ) : (
        <>
          <div className="space-y-4">
            {data.tooEarlyFrom !== null && <TooEarly day={data.tooEarlyFrom} year>{t('ideasDid.tooEarlyText', { n: data.after })}</TooEarly>}
            <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
              <li className="grid">
                <StatTile
                  label={t('ideasDid.tileJudged')}
                  value={f.num(data.judged)}
                  change={<span className="text-sm text-muted">{t('ideasDid.tileJudgedOf', { written: f.num(data.written), day: f.dayShort(data.writtenSince!) })}</span>}
                  age={asOf(data.asOf)}
                />
              </li>
              <li className="grid">
                <StatTile
                  label={t('ideasDid.tileHeld')}
                  value={known === 0 ? t('ideasDid.noneYet') : t('ideasDid.heldOf', { held: f.num(data.held), known: f.num(known) })}
                  change={
                    data.judged > 0 && (
                      <span className="text-sm text-muted">
                        {[
                          known >= data.needed ? f.pct(Math.round((data.held / known) * 100), 0) : t('ideasDid.heldFew', { needed: data.needed }),
                          data.unknown > 0 && t('ideasDid.unknownLeft', { count: f.num(data.unknown) }),
                        ]
                          .filter(Boolean)
                          .join(' · ')}
                      </span>
                    )
                  }
                />
              </li>
              <li className="grid">
                <StatTile
                  label={t('ideasDid.tileChange')}
                  value={data.medianChangePct === null ? t('ideasDid.noneYet') : f.signedPct(Math.round(data.medianChangePct))}
                  change={
                    data.medianChangePct !== null && (
                      <span className="text-sm text-muted">
                        {t(kind ? 'ideasDid.changeOf' : 'ideasDid.changeOfAll', { count: f.num(data.medianOf) })}
                        <span className="mt-1 block">{changeMeaning(data.medianChangePct, kind === 'good')}</span>
                      </span>
                    )
                  }
                />
              </li>
              <li className="grid">
                <StatTile label={t('ideasDid.tilePurchases')} value={f.num(data.flips.soldCount)} change={<span className="text-sm text-muted">{t('ideasDid.tilePurchasesHint')}</span>} to="/resell/purchases" />
              </li>
            </ul>
          </div>
          <Kinds data={data} />
          <EveryIdea kind={kind} />
        </>
      )}
      <RealPurchases flips={data.flips} />
    </div>
  )
}

const countOf = (x: IdeaKindResultDto, part: Part) => x[part]

function Kinds({ data }: { data: IdeasResultsDto }) {
  const { t, f } = useI18n()
  const drawn = data.kinds.filter((x) => x.enough)
  const few = data.kinds.filter((x) => !x.enough && x.judged > 0)
  const resultName = (part: Part) => t(`ideasDid.result.${part}` as Key)
  const counts = (x: IdeaKindResultDto) => t('ideasDid.counts', { held: f.num(x.held), shrank: f.num(x.shrank), gone: f.num(x.gone), unknown: f.num(x.unknown) })
  const title = t('ideasDid.chart', { n: data.after })
  return (
    <>
      <ChartCard
        title={title}
        note={t('ideasDid.chartNote', { needed: data.needed })}
        legend={PARTS.map((x) => ({ key: x.key, name: resultName(x.key), colour: `var(--color-${x.fill.slice(3)})` }))}
        table={{
          caption: title,
          head: [t('ideasDid.col.kind'), t('ideasDid.col.judged'), ...PARTS.map((x) => resultName(x.key))],
          rows: drawn.map((x) => ({ key: x.kind, cells: [t(kindKey(x.kind)), f.num(x.judged), ...PARTS.map((p) => f.num(countOf(x, p.key)))] })),
          stack: true,
        }}
        after={few.length > 0 && few.map((x) => `${t(kindKey(x.kind))}: ${t('ideasDid.notEnough', { count: f.num(x.judged - x.unknown), needed: data.needed })}.`).join(' ')}
      >
        {drawn.length === 0 ? (
          <p className="text-sm text-muted">{t('ideasDid.noBars')}</p>
        ) : (
          <ol className="space-y-4">
            {drawn.map((x) => (
              <li key={x.kind}>
                <p className="text-sm font-medium">{t(kindKey(x.kind))}</p>
                <Bar kind={x} after={data.after} name={resultName} />
                <p className="mt-1 text-sm text-muted tabular-nums">{counts(x)}</p>
              </li>
            ))}
          </ol>
        )}
      </ChartCard>
      <Section title={t('ideasDid.table')}>
        <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
          <Table
            caption={t('ideasDid.table')}
            stack
            head={[t('ideasDid.col.kind'), t('ideasDid.col.written'), t('ideasDid.col.judged'), ...PARTS.map((x) => resultName(x.key)), t('ideasDid.col.change'), t('ideasDid.col.wait')]}
            rows={(data.kind ? data.kinds : KINDS.map((k) => data.kinds.find((x) => x.kind === k) ?? k)).map((x) =>
              typeof x === 'string'
                ? // A kind with none written down still has its row, so a missing kind is never a silent gap.
                  {
                    key: x,
                    cells: [
                      <span key="kind" className="font-medium">
                        {t(kindKey(x))}
                      </span>,
                      t('ideasDid.noneWritten'),
                      ...Array<string>(PARTS.length + 3).fill(''),
                    ],
                  }
                : {
                    key: x.kind,
                    cells: [
                      <span key="kind" className="font-medium">
                        {t(kindKey(x.kind))}
                      </span>,
                      f.num(x.written),
                      f.num(x.judged),
                      ...PARTS.map((p) => f.num(countOf(x, p.key))),
                      x.medianChangePct === null ? '' : f.signedPct(Math.round(x.medianChangePct)),
                      // New ideas are written down every day, so a kind with judged ones always waits for some: only a kind with none is too early.
                      x.tooEarlyFrom === null || x.judged > 0 ? '' : t('ideasDid.waitFrom', { day: f.dayNear(x.tooEarlyFrom) }),
                    ],
                  },
            )}
          />
        </div>
      </Section>
    </>
  )
}

/**
 * A tall segmented bar of one kind: its judged ideas split into held up, shrank, gone and unknown, widths by count on one scale from zero (dataviz,
 * Segmented bar). The counts are in words under it, so no colour carries meaning alone. Focus or hover tells the whole bar.
 */
function Bar({ kind, after, name }: { kind: IdeaKindResultDto; after: number; name: (part: Part) => string }) {
  const { t, f } = useI18n()
  const tip = useId()
  const said = t('ideasDid.barName', {
    kind: t(kindKey(kind.kind)),
    n: after,
    parts: PARTS.map((p) => t('ideasDid.part', { name: name(p.key), count: f.num(countOf(kind, p.key)), judged: f.num(kind.judged) })).join('; '),
  })
  return (
    <div className="group relative mt-1.5">
      {/* eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- the keyboard reaches what a pointer sees */}
      <div role="img" tabIndex={0} aria-label={said} aria-describedby={tip} className="flex h-5 gap-0.5 rounded">
        {PARTS.filter((p) => countOf(kind, p.key) > 0).map((p) => (
          <span key={p.key} aria-hidden="true" className={`block min-w-1 rounded ${p.fill}`} style={{ flexGrow: countOf(kind, p.key), flexBasis: 0 }} />
        ))}
      </div>
      <span
        id={tip}
        role="tooltip"
        className="pointer-events-none absolute top-full left-0 z-10 mt-1 hidden w-max max-w-80 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[:focus-visible]:block"
      >
        {said}
      </span>
    </div>
  )
}

function EveryIdea({ kind }: { kind: string }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  return (
    <Section title={t('ideasDid.every')} hint={t('ideasDid.everyHint')} folded onOpen={() => setOpen(true)}>
      {open && <Rows kind={kind} />}
    </Section>
  )
}

function Rows({ kind }: { kind: string }) {
  const i18n = useI18n()
  const { t } = i18n
  const [page, setPage] = useState(1)
  const rows = useIdeaRows({ kind, page: String(page) })
  return (
    <Loaded query={rows} rows={5}>
      {(data) => (
        <>
          <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
            <Table
              caption={t('ideasDid.every')}
              stack
              head={[t('ideasDid.col.day'), t('ideasDid.col.thing'), t('ideasDid.col.priceThen'), t('ideasDid.col.comparedTo'), ...[7, 30, 90].map((n) => t('ideasDid.col.look', { n }))]}
              rows={data.rows.map((x) => ({ key: String(x.id), cells: rowCells(x, i18n) }))}
            />
          </div>
          <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={setPage} />
        </>
      )}
    </Loaded>
  )
}

/** The cells of one idea. Its own disappearance is a fact under its name, never a result. */
function rowCells(row: IdeaRowDto, { t, f }: ReturnType<typeof useI18n>) {
  const name = row.name ?? t('ideasDid.deleted')
  const reason =
    row.kind === 'hold' && row.reason ? t(`ideasDid.advice.${row.reason}` as Key) : row.kind === 'niche' && row.reason ? t(`ideasDid.group.${row.reason}` as Key) : null
  const thing = (
    <span key="thing" className="block w-36 whitespace-normal">
      {row.productId !== null && row.name !== null ? (
        <Link to={`/shops/products/${row.productId}`} className={`font-medium ${linkClass}`}>
          {name}
        </Link>
      ) : (
        <span className="font-medium">{name}</span>
      )}
      <span className="block text-xs text-muted">{[t(kindKey(row.kind, true)), reason].filter(Boolean).join(' · ')}</span>
      {row.disappearedOn && <span className="block text-xs text-muted">{t('ideasDid.disappeared', { day: f.dayShort(row.disappearedOn) })}</span>}
    </span>
  )
  const price =
    row.price === null ? (
      ''
    ) : (
      <span key="price" className="block w-24 whitespace-normal max-sm:w-auto">
        <span className="block">{f.price(row.price)}</span>
        {row.kind === 'usa' && <span className="block text-xs text-muted">{t('ideasDid.landed')}</span>}
        {row.priceSeenAt && (
          <span className="block text-xs">
            <Age day={today(Date.parse(row.priceSeenAt))} on icon={false} />
          </span>
        )}
      </span>
    )
  // What the compared-to number is, and the age of a shop price: a usual price or a break-even is worked out, not seen.
  const what = REFERENCE[row.kind]
  const reference =
    row.reference === null ? (
      ''
    ) : (
      <span key="reference" className="block w-28 whitespace-normal max-sm:w-auto">
        <span className="block">{f.price(row.reference)}</span>
        {what && <span className="block text-xs text-muted">{t(what)}</span>}
        {row.referenceSeenAt && (
          <span className="block text-xs">
            <Age day={today(Date.parse(row.referenceSeenAt))} on icon={false} />
          </span>
        )}
      </span>
    )
  return [f.dayShort(row.day), thing, price, reference, ...row.looks.map((x) => <Look key={x.after} look={x} />)]
}

function Look({ look }: { look: IdeaLookDto }) {
  const { t, f } = useI18n()
  if (look.result === null) return <span className="block w-20 whitespace-normal text-muted max-sm:w-auto">{t('ideasDid.lookFrom', { day: f.dayNear(look.due) })}</span>
  return (
    <span className="block w-20 whitespace-normal max-sm:w-auto">
      <span className="block">{t('ideasDid.lookOn', { result: t(`ideasDid.result.${look.result}` as Key), day: f.dayShort(look.due) })}</span>
      {look.changePct !== null && <span className="block text-xs text-muted">{f.signedPct(Math.round(look.changePct))}</span>}
    </span>
  )
}

function RealPurchases({ flips }: { flips: FlipSummaryDto }) {
  const { t, f } = useI18n()
  return (
    <Section title={t('ideasDid.real')} hint={t('ideasDid.realLead')}>
      <div className="max-w-[70ch] space-y-1 rounded-2xl bg-surface p-5 shadow-card sm:p-6">
        {flips.soldCount === 0 ? (
          <p>{t('ideasDid.realNone')}</p>
        ) : (
          <>
            <p>{t('ideasDid.realTotal', { amount: f.signedPrice(flips.realProfitGel), count: f.num(flips.soldCount), n: flips.soldCount })}</p>
            {flips.reasons.length === 0 ? (
              <p className="text-sm text-muted">{t('ideasDid.realFew')}</p>
            ) : (
              flips.reasons.map((x) => <p key={x.code}>{t(`flips.reason.${x.code as 'otherShop' | 'ownHistory' | 'seenBefore'}`, { n: x.count, better: x.better })}</p>)
            )}
          </>
        )}
        <p className="pt-2">
          <Link to="/resell/purchases" className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
            {t('ideasDid.realOpen')}
          </Link>
        </p>
      </div>
    </Section>
  )
}
