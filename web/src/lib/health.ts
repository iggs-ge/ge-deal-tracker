import type { SiteTrouble, SourceDto } from '../api/types'

// The words of the data line, the Home tile and Data health (docs/PLAN_0.12.md, section 5.1). The server counts with the same rule (DashboardEndpoints).

/** New sites that wait for the owner to read their rules or their robots page. Nothing is broken, so they are never problems. */
export const isToDecide = (trouble: SiteTrouble | null) => trouble === 'readRules' || trouble === 'noRobots'

/** A site with any other trouble: stopped, page changed, sold out, no prices, moved, key refused, and so on. */
export const needsFix = (site: Pick<SourceDto, 'needsYou'>) => site.needsYou !== null && !isToDecide(site.needsYou)

/** The step of the heat ramp for a share seen in 7 days: 1 under 20%, … 5 from 80% (DESIGN.md, Heat 1 to 5). */
export const heatStep = (pct: number) => Math.min(5, Math.max(1, Math.floor(pct / 20) + 1)) as 1 | 2 | 3 | 4 | 5

/** Tailwind needs whole class names: the fill and the colour of an icon on it, per step. */
export const HEAT: Record<1 | 2 | 3 | 4 | 5, { fill: string; on: string }> = {
  1: { fill: 'bg-heat1', on: 'text-on-heat1' },
  2: { fill: 'bg-heat2', on: 'text-on-heat2' },
  3: { fill: 'bg-heat3', on: 'text-on-heat3' },
  4: { fill: 'bg-heat4', on: 'text-on-heat4' },
  5: { fill: 'bg-heat5', on: 'text-on-heat5' },
}
