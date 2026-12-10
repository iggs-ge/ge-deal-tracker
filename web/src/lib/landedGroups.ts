import type { LandedDto, LandedPart } from '../api/types'

/** The 4 groups of the thin bar of USA vs Georgia (docs/PLAN_0.12.md, section 12), always in this order. Every part stays in the table beside it. */
export const GROUPS = ['price', 'transport', 'taxes', 'fees'] as const
export type LandedGroup = (typeof GROUPS)[number]

/**
 * What is paid to the US seller (the item and its US sales tax), what moves it (US shipping, freight, insurance), the taxes of Georgia (duty, VAT), and the
 * fees (the forwarder's handling, the state fee, clearance).
 */
export const GROUP_OF: Record<LandedPart, LandedGroup> = {
  item: 'price',
  usTax: 'price',
  usShipping: 'transport',
  freight: 'transport',
  insurance: 'transport',
  duty: 'taxes',
  vat: 'taxes',
  handling: 'fees',
  stateFee: 'fees',
  clearance: 'fees',
}

export interface GroupSum {
  group: LandedGroup
  gel: number
  /** One of its parts is an estimate. */
  estimate: boolean
}

/** The parts of a landed price added up per group, in tetri so that the groups add up to the parts. A group without any part is left out; one at 0 ₾ stays (the bar draws nothing for it). */
export function groupsOf(landed: LandedDto): GroupSum[] {
  return GROUPS.map((group) => {
    const parts = landed.parts.filter((x) => GROUP_OF[x.part] === group)
    return {
      group,
      gel: parts.reduce((sum, x) => sum + Math.round(x.gel * 100), 0) / 100,
      estimate: parts.some((x) => x.estimate),
    }
  }).filter((x) => landed.parts.some((p) => GROUP_OF[p.part] === x.group))
}
