import { useId, useState, type ReactNode } from 'react'
import { useI18n } from '../i18n'
import { Table } from './domain'
import { linkClass } from './ui'

// Not in charts.tsx: that one carries the chart library and is loaded lazily. A page in the main bundle can use these without pulling it in.

export interface LegendEntry {
  key: string | number
  name: string
  /** A token colour, from seriesColour: never from the index of the visible line. */
  colour: string
}

/** The name of each series, with its colour beside it in a short line. Only from 2 series: one series is named by the title. */
export function ChartLegend({ entries }: { entries: LegendEntry[] }) {
  const { t } = useI18n()
  if (entries.length < 2) return null
  return (
    <ul aria-label={t('chart.legend')} className="mb-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted">
      {entries.map((x) => (
        <li key={x.key} className="flex items-center gap-2">
          <span aria-hidden="true" className="h-0.5 w-5 rounded" style={{ background: x.colour }} />
          {x.name}
        </li>
      ))}
    </ul>
  )
}

export interface ChartTableProps {
  caption: string
  head: string[]
  rows: { key: string; cells: ReactNode[] }[]
  /** On a phone each row is a small card, the column names beside the values: a wide table does not fit 390 px. */
  stack?: boolean
  /** A second table under the first, its caption shown as a heading. */
  also?: ChartTableProps
}

/** A phone when the page opens: there a chart of many lines is hard to read (docs/PLAN_0.12.md, 7.2). */
const isPhone = () => typeof window.matchMedia === 'function' && window.matchMedia('(max-width: 639px)').matches

/** Stacked cards on a phone flow with the page: a small box that scrolls inside a scrolling page is slow and easy to miss. */
const flow = 'max-sm:max-h-none max-sm:overflow-visible'

/** The same numbers as the chart, closed until asked for (with `openOnPhone`, open at first on a phone). Every value of a tooltip is in it too. */
export function ChartTable({ caption, head, rows, stack = false, also, openOnPhone = false }: ChartTableProps & { openOnPhone?: boolean }) {
  const { t } = useI18n()
  // Only the first value counts: after that the owner opens and closes it.
  const [open] = useState(() => openOnPhone && isPhone())
  return (
    <details open={open} className="mt-3 text-sm">
      <summary className={`w-fit ${linkClass}`}>{t('chart.table')}</summary>
      <div className={`mt-2 max-h-72 overflow-y-auto rounded-xl bg-well ${stack ? flow : ''}`}>
        <Table caption={caption} head={head} rows={rows} stack={stack} />
      </div>
      {also && (
        <>
          <h4 className="mt-4 mb-2 font-medium">{also.caption}</h4>
          <div className={`max-h-72 overflow-y-auto rounded-xl bg-well ${also.stack ? flow : ''}`}>
            <Table caption={also.caption} head={also.head} rows={also.rows} stack={also.stack} />
          </div>
        </>
      )}
    </details>
  )
}

/**
 * One chart on its own card (DESIGN.md, Chart card): a title that says what is drawn, a muted line that says what it is not, the plot, a legend
 * from 2 series, and its table under "Show as table", open at first on a phone.
 */
export function ChartCard({
  title,
  note,
  legend = [],
  table,
  after,
  children,
}: {
  title: string
  /** What it is not: "Asking prices we saw, not sales. A gap means nobody looked." */
  note: ReactNode
  legend?: LegendEntry[]
  table: ChartTableProps
  /** Below the plot, above the table: "3 more shops are in the table". */
  after?: ReactNode
  children: ReactNode
}) {
  const id = useId()
  return (
    <figure aria-labelledby={id} className="rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <h3 id={id} className="text-lg font-semibold">
        {title}
      </h3>
      <p className="mt-0.5 mb-4 max-w-[65ch] text-sm text-muted">{note}</p>
      <ChartLegend entries={legend} />
      {children}
      {after && <div className="mt-2 text-sm text-muted">{after}</div>}
      <ChartTable {...table} openOnPhone />
    </figure>
  )
}
