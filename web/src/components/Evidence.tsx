import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { ChecklistItemDto, ChecklistResult, EvidenceDto, EvidenceEffect } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { isWebUrl } from '../lib/listing'
import { Icon, type IconName } from './icons'
import { ActionError, ExternalLink, RowList, Section } from './ui'

const effectLook: Record<EvidenceEffect, { icon: IconName; tone: string }> = {
  for: { icon: 'check', tone: 'text-good' },
  against: { icon: 'warning', tone: 'text-bad' },
  info: { icon: 'info', tone: 'text-muted' },
}

const CODES = ['usdRate', 'siteEstimate', 'tbilisiPriceIndex', 'vinDecoded', 'recalls', 'registry', 'landUse', 'carRecords'] as const
type Code = (typeof CODES)[number]
const isKnown = (code: string): code is Code => CODES.some((x) => x === code)

/** The sentence for a fact, written here from its code and values (docs/TECHNICAL.md, section 7.9). */
function useSentence() {
  const { t, f } = useI18n()
  return (code: Code, { values, effect }: EvidenceDto) => {
    const show = (key: string, format: (n: number) => string) => {
      const n = Number(values[key] ?? Number.NaN)
      return Number.isNaN(n) ? '?' : format(n)
    }
    const car = [values.make, values.model, values.year].filter(Boolean).join(' ')
    switch (code) {
      case 'usdRate':
        return t(values.changePct30 ? 'evidence.usdRate.change' : 'evidence.usdRate', { rate: show('rate', (n) => f.num(n, 4)), change: show('changePct30', f.signedPct) })
      case 'siteEstimate':
        return t(`evidence.siteEstimate.${effect}`, { min: show('min', f.gel), max: show('max', f.gel) })
      case 'tbilisiPriceIndex':
        return t('evidence.tbilisiPriceIndex', { period: t('evidence.quarter', { q: values.period?.slice(6) ?? '?', year: values.period?.slice(0, 4) ?? '?' }), year: show('changeYearPct', f.signedPct), quarter: show('changeQuarterPct', f.signedPct) })
      case 'vinDecoded':
        return t(`evidence.vinDecoded.${effect}`, { car })
      case 'recalls':
        return t('evidence.recalls', { n: values.count ?? '?', car })
      default:
        return t(effect === 'against' ? 'evidence.ticks.against' : 'evidence.ticks.for')
    }
  }
}

/** Facts from official sources, each with its source and date. No answer is "not checked", never "fine". */
export function Evidence({ evidence }: { evidence: EvidenceDto[] }) {
  const { t, f } = useI18n()
  const sentence = useSentence()
  if (evidence.length === 0) return null
  return (
    <Section title={t('evidence.title')} hint={t('evidence.hint')}>
      <RowList>
        {evidence.map((x) => {
          const known = isKnown(x.code) ? x.code : null
          const missing = x.state === 'notChecked'
          const look = missing ? { icon: 'minus' as const, tone: 'text-muted' } : effectLook[x.effect]
          return (
            <li key={x.code} className="flex gap-3 px-4 py-3 text-sm sm:px-5">
              <Icon name={look.icon} className={`mt-0.5 size-4.5 ${look.tone}`} />
              <div className="min-w-0">
                <p className="font-medium">
                  {known ? t(`evidence.name.${known}`) : x.sourceName}
                  {!missing && <span className={`font-normal ${look.tone}`}> ({t(`evidence.effect.${x.effect}`)})</span>}
                </p>
                <p className={missing ? 'text-muted' : ''}>{missing || !known ? t('evidence.notChecked') : sentence(known, x)}</p>
                <p className="text-muted">
                  {x.sourceUrl && isWebUrl(x.sourceUrl) ? <ExternalLink href={x.sourceUrl}>{x.sourceName}</ExternalLink> : x.sourceName}
                  {x.date && `, ${f.day(x.date)}`}
                </p>
              </div>
            </li>
          )
        })}
      </RowList>
    </Section>
  )
}

const RESULTS: { value: ChecklistResult; key: Key; icon: IconName; on: string }[] = [
  { value: 'ok', key: 'checklist.ok', icon: 'check', on: 'bg-good/15 text-good' },
  { value: 'problem', key: 'checklist.problem', icon: 'warning', on: 'bg-bad/15 text-bad' },
]

/** What to look at before paying. One tick per point, without notes, names or numbers of documents. */
export function Checklist({ items, path }: { items: ChecklistItemDto[]; path: string }) {
  const { t } = useI18n()
  const tick = useAction((input: { code: string; result: ChecklistResult | null }) => api.put(path, input))
  if (items.length === 0) return null
  const done = items.filter((x) => x.result === 'ok').length
  const problems = items.filter((x) => x.result === 'problem').length
  return (
    <Section title={t('checklist.title')} hint={t(problems > 0 ? 'checklist.withProblems' : 'checklist.done', { done, total: items.length, n: problems })}>
      <RowList>
        {items.map((item) => (
          <li key={item.code} className="flex flex-wrap items-center justify-between gap-x-5 gap-y-2 px-4 py-3 sm:px-5">
            <div className="min-w-0 flex-[1_1_16rem]">
              <p>{item.label}</p>
              {item.url && isWebUrl(item.url) && (
                <p className="text-sm">
                  <ExternalLink href={item.url}>{t('checklist.open', { site: new URL(item.url).host.replace('www.', '') })}</ExternalLink>
                </p>
              )}
            </div>
            <div role="group" aria-label={item.label} className="flex gap-1.5">
              {RESULTS.map((r) => (
                <button
                  key={r.value}
                  type="button"
                  aria-pressed={item.result === r.value}
                  disabled={tick.isPending}
                  onClick={() => tick.mutate({ code: item.code, result: item.result === r.value ? null : r.value })}
                  className={`inline-flex min-h-9 items-center gap-1 rounded-full px-3 text-sm font-medium ${item.result === r.value ? r.on : 'bg-ink/8 text-muted hover:text-ink'}`}
                >
                  <Icon name={r.icon} className="size-4" />
                  {t(r.key)}
                </button>
              ))}
            </div>
          </li>
        ))}
      </RowList>
      <ActionError error={tick.error} />
    </Section>
  )
}
