import type { Reason, RuleCondition, RuleDto, RuleSignal } from '../api/types'
import type { Translate } from '../i18n'
import type { Format } from './format'

interface SignalInputs {
  /** Starting value and limits of the number the user enters. */
  value?: { start: number; min: number; max?: number; unit: 'pct' | 'count' | 'days' | 'hours' | 'gel' }
  /** Starting look-back window in days. */
  days?: number
  seller?: true
}

/** What each signal needs. A rule without these members is refused by the API. */
export const SIGNALS: Record<RuleSignal, SignalInputs> = {
  belowMarketPct: { value: { start: 12, min: 1, max: 99, unit: 'pct' } },
  belowM2MedianPct: { value: { start: 10, min: 1, max: 99, unit: 'pct' } },
  belowSiteEstimate: {},
  priceDropCount: { value: { start: 2, min: 1, unit: 'count' }, days: 14 },
  priceDropPct: { value: { start: 10, min: 1, max: 99, unit: 'pct' }, days: 14 },
  maxDaysOnMarket: { value: { start: 30, min: 1, unit: 'days' } },
  firstSeenWithinHours: { value: { start: 2, min: 1, unit: 'hours' } },
  sellerType: { seller: true },
  minNetProfitGel: { value: { start: 1000, min: 1, unit: 'gel' } },
  goodDeal: {},
}

export function newCondition(signal: RuleSignal): RuleCondition {
  const inputs = SIGNALS[signal]
  return {
    signal,
    ...(inputs.value && { value: inputs.value.start }),
    ...(inputs.days && { days: inputs.days }),
    ...(inputs.seller && { seller: 'private' as const }),
  }
}

function showValue(signal: RuleSignal, value: number, f: Format) {
  const unit = SIGNALS[signal].value?.unit
  return unit === 'pct' ? f.pct(value) : unit === 'gel' ? f.gel(value) : f.num(value, 1)
}

export function describeCondition(c: RuleCondition, t: Translate, f: Format) {
  if (c.signal === 'sellerType') return t(c.seller === 'dealer' ? 'condition.seller.dealer' : 'condition.seller.private')
  return t(`condition.${c.signal}`, { value: c.value == null ? '' : showValue(c.signal, c.value, f), days: c.days ?? '' })
}

export function describeRule(rule: Pick<RuleDto, 'match' | 'conditions'>, t: Translate, f: Format) {
  const text = rule.conditions.map((c) => describeCondition(c, t, f)).join(t(rule.match === 'all' ? 'rules.and' : 'rules.or'))
  // Latin letters only: Georgian has no capitals in normal text.
  return text.replace(/^[a-z]/, (letter) => letter.toUpperCase())
}

/** The measured fact behind a deal. Falls back to the server's English text when a number is missing. */
export function describeReason(r: Reason, t: Translate, f: Format) {
  if (r.signal === 'belowSiteEstimate') return t('reason.belowSiteEstimate')
  if (r.signal === 'sellerType') return r.seller === 'private' || r.seller === 'dealer' ? t(`condition.seller.${r.seller}`) : r.text
  if (r.signal === 'goodDeal') return r.comparables === null ? r.text : t('reason.goodDeal', { n: r.comparables })
  if (r.value === null) return r.text
  const params = { value: showValue(r.signal, r.value, f), n: r.comparables ?? '', days: r.days ?? '' }
  if (r.signal === 'belowMarketPct' || r.signal === 'belowM2MedianPct')
    return t(r.comparables === null ? `reason.${r.signal}.plain` : `reason.${r.signal}`, params)
  if ((r.signal === 'priceDropCount' || r.signal === 'priceDropPct') && r.days === null) return r.text
  return t(`reason.${r.signal}`, params)
}
