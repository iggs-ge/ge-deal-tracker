// When prices move, from our own prices (docs/PLAN_0.13.md, section 10). `early`: history began 7 days ago, so no week is full and every statement
// waits for its day; `full`: 26 weeks with two gaps and the holidays of the Labour Code in them, and every statement met. Geostat is never here.
import type { TimingDto, TimingPeriodDto, TimingWeekDto } from '../src/api/types'
import { type MockResponse, problem, type Scenario } from './mock'
import { dayIn } from './mockShops'

const DAY = 86_400_000

/** Labour Code Art. 30 days of 2026 and 2027, as in import-rules.json, joined into periods (holidays less than 14 days apart). */
const PERIODS: TimingPeriodDto[] = [
  { first: '2026-01-01', last: '2026-01-19', names: ['New Year', 'Christmas', 'Epiphany'] },
  { first: '2026-03-03', last: '2026-03-08', names: ["Mother's Day", "Women's Day"] },
  { first: '2026-04-09', last: '2026-04-13', names: ['Independence Act Day', 'Easter'] },
  { first: '2026-05-09', last: '2026-05-26', names: ['Victory Day', "St Andrew's Day", 'Family Day', 'Independence Day'] },
  { first: '2026-08-28', last: '2026-08-28', names: ['Mariamoba'] },
  { first: '2026-10-14', last: '2026-10-14', names: ['Mtskhetoba'] },
  { first: '2026-11-23', last: '2026-11-23', names: ["St George's Day"] },
  { first: '2027-01-01', last: '2027-01-19', names: ['New Year', 'Christmas', 'Epiphany'] },
  { first: '2027-03-03', last: '2027-03-08', names: ["Mother's Day", "Women's Day"] },
  { first: '2027-04-09', last: '2027-04-09', names: ['Independence Act Day'] },
]

const shift = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10)
/** The Monday of the week of a day. */
const monday = (day: string) => shift(day, -((new Date(`${day}T00:00:00Z`).getUTCDay() + 6) % 7))

const nameOf = (code: string) => code.charAt(0).toUpperCase() + code.slice(1).replaceAll('-', ' ')

export function createTiming(scenario: Scenario) {
  const early = scenario === 'early' || scenario === 'empty' || scenario === 'today'

  function weeks(product: boolean): TimingWeekDto[] {
    const last = shift(monday(dayIn(0)), -7)
    return Array.from({ length: 26 }, (_, i) => {
      const week = shift(last, -7 * (25 - i))
      const holiday = PERIODS.find((p) => p.first <= shift(week, 6) && p.last >= week)?.first ?? null
      // The week before a holiday period has more offers; two weeks had few sites read.
      const before = PERIODS.some((p) => p.first > shift(week, 6) && p.first <= shift(week, 13))
      const gap = i === 9 || i === 10
      const starts = (product ? 1 : 30) * (before ? 2 : 1) + (product ? i % 2 : (i * 7) % 11)
      return { week, starts: gap ? 4 : starts, seenShare: gap ? 0.31 : i === 0 ? null : 0.82 + (i % 5) / 100, gap, holiday }
    })
  }

  function timing(kind: string, product: number | null): TimingDto {
    const base = { asOf: new Date(Date.now() - 6 * 60_000).toISOString(), kindCode: kind, kindName: nameOf(kind), weeksNeeded: 8, holidaysNeeded: 3, monthsNeeded: 3 }
    const own = product === null ? null : { id: product, name: `Made-up product ${product}`, starts: early ? 0 : 2, shops: early ? 0 : 3, lastEnded: early ? null : dayIn(-6) }
    if (early)
      return {
        ...base, product: own, historyFrom: dayIn(-7), weeks: 0, holidaysSeen: 0, monthsSeen: 0, recentStarts: product === null ? 38 : 0, offerWeeks: [], periods: [],
        lately: null, holidays: null, months: null,
        tooEarlyFrom: { offers: shift(monday(dayIn(-1)), 28), lately: shift(monday(dayIn(-1)), 63), holidays: '2027-04-17', months: '2027-03-01' },
      }
    const offerWeeks = weeks(product !== null)
    const periods = PERIODS.filter((p) => offerWeeks.some((w) => w.holiday === p.first))
    return {
      ...base, product: own, historyFrom: shift(offerWeeks[0].week, -3), weeks: 25, holidaysSeen: 3, monthsSeen: 5,
      recentStarts: offerWeeks.slice(-4).reduce((sum, w) => sum + w.starts, 0), offerWeeks, periods,
      lately: { weeks: 8, down: 5, up: 2, firstWeek: offerWeeks[18].week, lastWeek: offerWeeks[25].week, from: 100, to: 96.4 },
      holidays: {
        periods: 3, more: 3, usualWeek: 30, times: 1.8, met: true,
        seen: periods.slice(-3).map((period) => ({ period, windowStarts: 120, weekBefore: 54, times: 1.8, more: true })),
      },
      months: [-2.1, 0.4, -4.2, 1.3, -1.8].map((changePct, i) => {
        const at = new Date(Date.parse(`${dayIn(0).slice(0, 7)}-01T00:00:00Z`))
        at.setUTCMonth(at.getUTCMonth() - 5 + i)
        return { year: at.getUTCFullYear(), month: at.getUTCMonth() + 1, changePct, weeks: i === 1 ? 3 : 4 }
      }),
      tooEarlyFrom: { offers: null, lately: null, holidays: null, months: null },
    }
  }

  return {
    handle(method: string, path: string, query: URLSearchParams): MockResponse | null {
      if (method !== 'GET' || path !== '/resell/timing') return null
      const kind = query.get('kind') ?? ''
      const product = query.get('product')
      if (!kind === !product) return problem(400, 'Choose a kind or a product.')
      return { status: 200, body: timing(product ? 'phones' : kind, product ? Number(product) : null) }
    },
  }
}
