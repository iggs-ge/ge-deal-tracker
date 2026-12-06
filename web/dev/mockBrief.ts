// The money brief (docs/PLAN_0.9.md, section 8) of the made-up data, for `npm run dev:mock` and the tests. Full: every part. Others: nothing changed.
import type { BriefDto, BriefPeriod } from '../src/api/types'
import type { Scenario } from './mock'
import { dayIn } from './mockShops'

const shoes = { kindCode: 'boots', kindName: 'Boots', name: "Man's winter shoes", levels: [94, 88, 85, 84, 84, 84, 84, 83, 84, 98, 100, 97], lowest: 8, highest: 11, pct: 19.9, years: 16, clear: true }

export function brief(scenario: Scenario, period: BriefPeriod): BriefDto {
  const day = dayIn(0)
  const since = dayIn(period === 'week' ? -7 : -1)
  const base: BriefDto = {
    day, period, since, madeAt: new Date(Date.now() - 2 * 3_600_000).toISOString(), money: 2000, chances: [], moreChances: 0, holdings: [], niches: [], list: [], judgedToday: [],
    stopped: 0, stoppedNames: [], season: null, empty: true,
  }
  if (scenario !== 'full') return base
  return {
    ...base,
    empty: false,
    chances: [
      { productId: 1, title: 'Samsung 55" Crystal UHD TV', shop: 'Megasmart', price: 1269, sell: 1600, leftOver: 228, costsSet: false, doubt: { code: 'buyerCanToo', days: null } },
      { productId: 4, title: 'Dell monitor S2721', shop: 'Megasmart', price: 500, sell: 640, leftOver: 98, costsSet: true, doubt: null },
    ],
    moreChances: period === 'week' ? 4 : 1,
    holdings: [
      {
        flipId: 6, title: 'Qari X12 128GB', piecesLeft: 2, breakEvenGel: 1107.9, sellBy: dayIn(22), shopNow: { shopName: 'Zoommer', price: 899, seenOn: day },
        hold: { boughtDayPrice: 999, line: 999, belowLine: true, lowestSinceBought: true, direction: 'falling', from: 999, to: 899, judgeOn: null, daysLeft: 22, daysHeld: 14, tiedUpLeft: 2058, order: 1 },
      },
    ],
    niches: [{ key: 'construction-sets|brand=lego|theme=technic', name: 'Construction sets, LEGO, Technic', was: 'watch', now: 'begin', gained: ['otherShops'], lost: [] }],
    list: [{ alertId: 11, code: 'fall', text: 'Coca-Cola 2 l\n3.20 GEL at 2 Nabiji', shopProductId: 16, at: new Date(Date.now() - 5 * 3_600_000).toISOString() }],
    judgedToday: [
      { what: 'ownUsual', day, sign: null, niches: 0 },
      { what: 'nicheSign', day, sign: 'stockFalls', niches: 3 },
    ],
    stopped: 1,
    stoppedNames: ['alta.ge'],
    season: { season: shoes, buyNow: false },
  }
}
