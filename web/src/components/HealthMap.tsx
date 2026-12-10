import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import type { HealthAction, HealthCellDto, HealthSiteDto } from '../api/types'
import { useI18n } from '../i18n'
import { HEAT, heatStep } from '../lib/health'
import { ChartTable } from './ChartCard'
import { jumpToSite, siteRowId } from './DataHealth'
import { Pager } from './domain'
import { Icon } from './icons'
import { linkClass } from './ui'

export const HEALTH_PAGE = 25

/** The actions that have buttons in the health table below. The others need nothing from the owner. */
const ACTS: ReadonlySet<HealthAction> = new Set(['readRules', 'noRobots', 'resume', 'savePage', 'switchOn', 'leaveOut'])

/** Cells of at least 24 px (DESIGN.md, Charts: each cell is its own target); narrower for more days, so 14 days fit a laptop without scrolling. */
const SIZE: Record<number, string> = { 14: 'w-8 h-8', 30: 'w-6 h-7', 90: 'w-6 h-6' }
/** Day numbers under every column for 14 days; every 3rd or 7th for more, and always the last day. */
const EVERY: Record<number, number> = { 14: 1, 30: 3, 90: 7 }

const dayOfMonth = (day: string) => Number(day.slice(8, 10))

const cellOf = (site: HealthSiteDto, day: string): HealthCellDto | undefined => site.cells.find((c) => c.day === day)


/**
 * Sites × days in the heat ramp (DESIGN.md, Charts: freshness by site and day). Each row starts with the site and its one action, which jumps to the
 * site's row in the health table below, where its buttons are. An empty cell with a dashed edge: no row that day; a grey one: no goods. A cell with failed runs carries
 * an icon in the on-cell colour of its step. One tab stop for the whole grid; the arrow keys move between cells, and the line above the grid reads
 * the cell under the pointer or in focus. Its twin is the table under "Show as table".
 */
/** `days`: the days to draw, from the first row on; `period`: the days chosen, which set the size of a cell. */
export function HealthMap({ sites, days, period, page, total, onPage }: { sites: HealthSiteDto[]; days: string[]; period: number; page: number; total: number; onPage: (page: number) => void }) {
  const { t, f } = useI18n()
  const titleId = useId()
  const scroller = useRef<HTMLDivElement>(null)
  const [active, setActive] = useState<[number, number]>(() => [0, days.length - 1])
  const [said, setSaid] = useState<string | null>(null)
  // Another filter or page keeps the map, so the cell in focus may be past the new rows: the tab stop is the nearest cell.
  const [r0, c0] = [Math.min(active[0], sites.length - 1), Math.min(active[1], days.length - 1)]
  const size = SIZE[period] ?? SIZE[90]
  const every = EVERY[period] ?? 7

  // The newest days are on the right: start there, so that a phone shows today first. The parent gives a new key for another number of days.
  useEffect(() => {
    const box = scroller.current
    if (box) box.scrollLeft = box.scrollWidth
  }, [])

  const words = (site: HealthSiteDto, day: string) => {
    const cell = cellOf(site, day)
    const where = { site: site.name, day: f.dayShort(day) }
    const base = !cell
      ? t('health.cellNoRow', where)
      : cell.sharePct === null
        ? t('health.cellNoGoods', where)
        : t('health.cell', { ...where, pct: f.pct(cell.sharePct, 0), goods: f.num(cell.goods) })
    return cell && cell.failedRuns > 0 ? `${base}, ${t('health.failed', { n: cell.failedRuns })}` : base
  }
  const cellText = (cell: HealthCellDto | undefined) => {
    if (!cell) return t('health.noRow')
    const share = cell.sharePct === null ? t('health.noGoods') : f.pct(cell.sharePct, 0)
    return cell.failedRuns > 0 ? `${share} · ${t('health.failed', { n: cell.failedRuns })}` : share
  }

  const onKey = (event: KeyboardEvent, r: number, c: number) => {
    const moves: Record<string, [number, number]> = {
      ArrowRight: [r, c + 1], ArrowLeft: [r, c - 1], ArrowDown: [r + 1, c], ArrowUp: [r - 1, c], Home: [r, 0], End: [r, days.length - 1],
    }
    const to = moves[event.key]
    if (!to) return
    event.preventDefault()
    const row = Math.max(0, Math.min(sites.length - 1, to[0]))
    const column = Math.max(0, Math.min(days.length - 1, to[1]))
    setActive([row, column])
    const next = scroller.current?.querySelector<HTMLElement>(`[data-cell="${row}-${column}"]`)
    // Chrome's own scroll on focus can stop a few pixels under the sticky site column; scrollIntoView keeps the scroll padding.
    next?.focus({ preventScroll: true })
    next?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' })
  }

  return (
    <figure aria-labelledby={titleId} className="rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <h3 id={titleId} className="text-lg font-semibold">
        {t('health.mapTitle')}
      </h3>
      <p className="mt-0.5 max-w-[65ch] text-sm text-muted">
        {t('health.mapNote')} {t('health.mapDays', { from: f.dayShort(days[0]), to: f.dayShort(days.at(-1)!) })}.
      </p>
      {/* Hidden from screen readers: each cell is named by the same words. */}
      <p aria-hidden="true" className="mt-3 min-h-10 text-sm sm:min-h-5">
        {said ?? (
          <span className="text-muted">
            <span className="max-sm:hidden">{t('health.mapHint')}</span>
            <span className="sm:hidden">{t('health.mapHintTouch')}</span>
          </span>
        )}
      </p>
      {/* The scroll padding is the sticky site column, so a cell in focus is never under it. */}
      <div ref={scroller} className="relative mt-2 scroll-pl-30 overflow-x-auto pb-1 sm:scroll-pl-54" onMouseLeave={() => setSaid(null)}>
        <table aria-label={t('health.mapLabel')} className="border-separate border-spacing-0.5">
          <thead>
            <tr>
              <th scope="col" className="sticky left-0 z-10 bg-surface pr-2 text-left text-caption font-medium text-muted">
                {t('health.site')}
              </th>
              {days.map((day, i) => (
                <th key={day} scope="col" className="px-0 pb-1 text-center text-caption font-medium text-muted tabular-nums">
                  <span aria-hidden="true">{i % every === (days.length - 1) % every ? dayOfMonth(day) : ''}</span>
                  <span className="sr-only">{f.dayShort(day)}</span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {sites.map((site, r) => (
              <tr key={site.code}>
                <th scope="row" className="sticky left-0 z-10 w-28 max-w-28 bg-surface py-0.5 pr-2 text-left align-middle font-normal sm:w-52 sm:max-w-52">
                  <span className="block truncate text-sm font-medium" title={site.name}>
                    {site.name}
                  </span>
                  {ACTS.has(site.action) ? (
                    <a
                      href={`#${siteRowId(site.code)}`}
                      onClick={(event) => {
                        event.preventDefault()
                        jumpToSite(site.code)
                      }}
                      className={`inline-flex min-h-6 items-center text-caption ${linkClass}`}
                    >
                      {t(`health.act.${site.action}`)}
                    </a>
                  ) : (
                    <span className="block text-caption text-muted">{t(`health.act.${site.action}`)}</span>
                  )}
                </th>
                {days.map((day, c) => {
                  const cell = cellOf(site, day)
                  const step = cell?.sharePct != null ? HEAT[heatStep(cell.sharePct)] : null
                  const look = !cell ? 'border border-dashed border-edge' : step ? step.fill : 'bg-well'
                  const name = words(site, day)
                  return (
                    <td key={day} className="p-0">
                      {/* A button, so a tap on a phone reads the cell too. One tab stop for the whole map: the arrow keys move. */}
                      <button
                        type="button"
                        data-cell={`${r}-${c}`}
                        tabIndex={r0 === r && c0 === c ? 0 : -1}
                        aria-label={name}
                        onKeyDown={(event) => onKey(event, r, c)}
                        onFocus={() => {
                          setActive([r, c])
                          setSaid(name)
                        }}
                        onClick={() => setSaid(name)}
                        onMouseEnter={() => setSaid(name)}
                        className={`grid ${size} place-items-center rounded ${look}`}
                      >
                        {cell && cell.failedRuns > 0 && <Icon name="warning" className={`size-3.5 ${step ? step.on : 'text-ink'}`} />}
                      </button>
                    </td>
                  )
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <HeatKey />
      <Pager page={page} pageSize={HEALTH_PAGE} total={total} onPage={onPage} />
      <ChartTable
        caption={t('health.mapLabel')}
        stack
        head={[t('health.site'), t('siteHealth.action'), ...days.map((d) => f.dayShort(d))]}
        rows={sites.map((site) => ({ key: site.code, cells: [site.name, t(`health.act.${site.action}`), ...days.map((d) => cellText(cellOf(site, d)))] }))}
      />
    </figure>
  )
}

/** The scale under the heatmap: the five steps with their shares, no goods, not counted, and the mark of failed runs. */
function HeatKey() {
  const { t } = useI18n()
  const steps = [1, 2, 3, 4, 5] as const
  return (
    <ul aria-label={t('health.legend')} className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 text-sm text-muted">
      <li className="flex items-center gap-2">
        {t('health.lineValue')}: 0%
        <span aria-hidden="true" className="flex gap-0.5">
          {steps.map((s) => (
            <span key={s} className={`size-4 rounded-sm ${HEAT[s].fill}`} />
          ))}
        </span>
        <span>100%</span>
      </li>
      <li className="flex items-center gap-2">
        <span aria-hidden="true" className="size-4 rounded-sm bg-well" />
        {t('health.legend.noGoods')}
      </li>
      <li className="flex items-center gap-2">
        <span aria-hidden="true" className="size-4 rounded-sm border border-dashed border-edge" />
        {t('health.legend.noRow')}
      </li>
      <li className="flex items-center gap-2">
        <Icon name="warning" className="size-4 text-ink" />
        {t('health.legend.failed')}
      </li>
    </ul>
  )
}
