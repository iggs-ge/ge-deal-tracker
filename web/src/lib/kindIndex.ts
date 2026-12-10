import type { IndexWeekDto } from '../api/types'

/**
 * A week where a chain of the index starts at 100: the first week of the kind (no link), or the first good week after a week with too few prices.
 * Its link to the week before is still given, but the index does not use it (docs/PLAN_0.12.md, section 9.2, rule 6). `weeks`: oldest first.
 */
export const isNewBase = (weeks: IndexWeekDto[], at: number) => weeks[at].index !== null && (weeks[at].link === null || (at > 0 && weeks[at - 1].index === null))
