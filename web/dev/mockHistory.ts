import type { Scenario } from './mock'

const dayIn = (days: number) => new Date(Date.now() + 4 * 3_600_000 + days * 86_400_000).toISOString().slice(0, 10)

/**
 * The day of the first shop price, one for the whole mock, so Data today and Dashboards agree: 160 days of history in full, 40 in today, 4 days in
 * early (as on 8 Dec 2026, from 4 Dec), none otherwise.
 */
export function historyOf(scenario: Scenario) {
  return { full: dayIn(-160), today: dayIn(-40), early: dayIn(-4), running: null, empty: null, error: null }[scenario]
}
