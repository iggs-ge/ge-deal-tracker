import { useEffect, useState, type ReactNode } from 'react'
import { useParams } from 'react-router'
import { useSaveSell, useSell } from '../api/hooks'
import type { SellCity, SellCondition, SellDto, SellFactsDto, SellPriceDto, SellSiteDto, SellWarranty } from '../api/types'
import { Age } from '../components/domain'
import { Segmented, SelectField, Switch, TextField } from '../components/forms'
import { Icon } from '../components/icons'
import { ResellFrame } from '../components/Resell'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, chipClass, ExternalLink, Loaded, Notice, RowList, Section, StatTile, Tag } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'

const CONDITIONS: SellCondition[] = ['newSealed', 'newOpened', 'usedLikeNew', 'usedWorn']
const WARRANTIES: SellWarranty[] = ['none', 'shop', 'maker']
const CITIES: SellCity[] = ['tbilisi', 'batumi', 'kutaisi', 'rustavi', 'zugdidi', 'gori', 'other']
/** A warranty ends at most 3 years from now, in a month of the list. */
const WARRANTY_MONTHS = 36
/** His note is saved when he stops typing. */
const NOTE_WAIT = 600

const dayOf = (time: string) => today(Date.parse(time))

/** The months of the warranty list: this one and the next 36, "2027-05". */
function months(from = today()) {
  const [year, month] = from.split('-').map(Number)
  return Array.from({ length: WARRANTY_MONTHS + 1 }, (_, i) => {
    const m = month - 1 + i
    return `${year + Math.floor(m / 12)}-${String((m % 12) + 1).padStart(2, '0')}`
  })
}

/**
 * "Help me sell" (docs/PLAN_0.13.md, section 9.1): an asking price between break-even and what others ask, with the age and cases of each reason; the ad
 * text from his choices, in English and Georgian, to copy; and the Georgian sites to post on. The app never posts.
 */
export function SellPage() {
  const id = Number(useParams().id)
  const answer = useSell(id)
  const { t } = useI18n()
  return (
    <ResellFrame docTitle={answer.data ? t('sell.doc', { name: answer.data.title }) : t('sell.title')}>
      <BackLink to={`/resell/purchases#flip-${id}`}>{t('sell.back')}</BackLink>
      <Loaded query={answer} rows={5}>
        {(data) => <Sell key={data.flipId} data={data} />}
      </Loaded>
    </ResellFrame>
  )
}

function Sell({ data }: { data: SellDto }) {
  const { t } = useI18n()
  return (
    <div className="space-y-8">
      <div>
        <h3 className="text-title font-semibold break-words">{t('sell.title')}</h3>
        <p className="mt-1 font-medium break-words">
          {data.name}
          {data.piecesLeft > 1 && <span className="font-normal text-muted"> · {t('sell.left', { n: data.piecesLeft })}</span>}
        </p>
        <p className="mt-1 max-w-[65ch] text-muted">{t('sell.lead')}</p>
      </div>
      <AskingPrice price={data.price} condition={data.facts.condition} />
      <AdText data={data} />
      <Sites sites={data.sites} place={data.place} />
    </div>
  )
}

// ---- 1. asking price ----

function AskingPrice({ price, condition }: { price: SellPriceDto; condition: SellCondition }) {
  const { t, f } = useI18n()
  const range = price.start !== null && price.top !== null
  return (
    <Section title={t('sell.priceTitle')}>
      <div className="space-y-4">
        <ul className="grid grid-cols-2 gap-3 lg:grid-cols-3">
          <li className="col-span-2 grid lg:col-span-1">
            <StatTile
              label={t('sell.suggested')}
              value={range ? t('sell.range', { low: f.num(price.bottom), high: f.price(price.top!) }) : t('sell.noRange')}
              change={
                range ? <span className="text-sm">{t('sell.start', { price: f.price(price.start!), pct: f.pct(price.firstOfferPct, 0) })}</span> : price.below ? undefined : <span className="text-sm text-muted">{t('sell.noPrice')}</span>
              }
            />
          </li>
          <li className="grid">
            <StatTile label={t('sell.need')} value={f.price(price.bottom)} change={<span className="text-sm text-muted">{t('sell.needHint')}</span>} />
          </li>
          {price.hoped !== null && (
            <li className="grid">
              <StatTile label={t('sell.hoped')} value={f.price(price.hoped)} change={<span className="text-sm text-muted">{t('sell.hopedHint')}</span>} />
            </li>
          )}
        </ul>
        {price.below && <Notice tone="warn">{t('sell.below', { price: f.price(price.bottom) })}</Notice>}
        <div>
          <h4 className="mb-2 text-sm font-medium">{t('sell.reasons')}</h4>
          <Reasons price={price} condition={condition} />
        </div>
        <p className="text-sm text-muted">{t('sell.notForecast')}</p>
      </div>
    </Section>
  )
}

/** Each price with its age and its cases; his own numbers say so. */
function Reasons({ price, condition }: { price: SellPriceDto; condition: SellCondition }) {
  const { t, f } = useI18n()
  const { shop, used } = price
  // Only a used one asks less: for a new one there is nothing missing to say.
  const usedOne = (condition === 'usedLikeNew' || condition === 'usedWorn') && price.basis !== 'used' && used !== null && used.state !== 'known'
  const lines = [
    shop === null ? (
      <span key="shop">{t('sell.noShop')}</span>
    ) : (
      <span key="shop" className={shop.current ? undefined : 'text-muted'}>
        {t(shop.current ? 'sell.shopNow' : 'sell.shopOld', { price: f.price(shop.price), shop: shop.shopName })} <Age day={dayOf(shop.seenAt)} at={shop.seenAt} oldNote />
      </span>
    ),
    used !== null && (
      <span key="used">
        {used.state === 'known'
          ? t('sell.usedKnown', { price: f.price(used.middle!), n: used.count })
          : used.state === 'tooFew'
            ? t('sell.usedTooFew', { n: used.count, needed: used.needed })
            : used.state === 'spread'
              ? t('sell.usedSpread', { n: used.count })
              : t('sell.usedNotComparable')}
        {price.usedFrom && price.usedTo && (
          <>
            {' '}
            <span className="inline-flex items-center gap-x-1 text-muted">
              <Icon name="clock" className="size-3.5" />
              {t('sell.usedSeen', { from: f.dayShort(price.usedFrom), to: f.dayShort(price.usedTo) })}
            </span>
          </>
        )}
        {usedOne && <span className="text-muted"> {t('sell.usedNoLess')}</span>}
      </span>
    ),
    <span key="breakEven">
      {t(price.pieces > 1 ? 'sell.breakEvenPieces' : 'sell.breakEven', {
        price: f.price(price.bottom),
        buy: f.price(price.buyPriceGel),
        n: price.pieces,
        costs: f.price(price.costsGel),
        fee: f.pct(price.sellingFeePct, 1),
      })}
    </span>,
    price.hoped !== null && <span key="hoped">{t('sell.hopedLine', { price: f.price(price.hoped) })}</span>,
  ].filter(Boolean)
  return (
    <ul className="divide-y divide-line rounded-2xl bg-surface text-sm shadow-card" data-testid="sell-reasons">
      {lines.map((line, i) => (
        // The lines have a fixed order and no identity of their own.
        // eslint-disable-next-line react/no-array-index-key
        <li key={i} className="px-4 py-3 sm:px-5">
          {line}
        </li>
      ))}
    </ul>
  )
}

// ---- 2. ad text ----

function AdText({ data }: { data: SellDto }) {
  const { t, f } = useI18n()
  const save = useSaveSell(data.flipId)
  const [facts, setFacts] = useState<SellFactsDto>(data.facts)
  const [note, setNote] = useState(data.facts.note ?? '')
  const change = (next: Partial<SellFactsDto>) => {
    const all = { ...facts, ...next }
    setFacts(all)
    save.mutate(all, {
      // The server takes phone numbers out of the note: the field shows what was kept. It also trims spaces, which the field keeps while he types.
      onSuccess: (answer) => {
        if (next.note === undefined || !answer.text.removedPhone) return
        setNote(answer.facts.note ?? '')
        setFacts((x) => ({ ...x, note: answer.facts.note }))
      },
    })
  }
  // The note is saved when he stops typing, not on every key.
  useEffect(() => {
    if (note === (facts.note ?? '')) return
    const timer = setTimeout(() => change({ note: note.trim() === '' ? null : note }), NOTE_WAIT)
    return () => clearTimeout(timer)
  })
  const monthList = months()
  return (
    <Section title={t('sell.textTitle')} hint={t('sell.textHint')}>
      <div className="space-y-6">
        <div className="grid gap-x-8 gap-y-5 rounded-2xl bg-surface p-5 shadow-card sm:p-6 lg:grid-cols-2">
          <div className="lg:col-span-2">
            <Labelled label={t('sell.condition')}>
              {(label) => <Segmented label={label} value={facts.condition} onChange={(condition) => change({ condition })} options={CONDITIONS.map((c) => ({ value: c, label: t(`sell.cond.${c}`) }))} />}
            </Labelled>
          </div>
          {data.boxed && (
            <Labelled label={t('sell.box')}>
              {(label) => (
                <Segmented
                  label={label}
                  value={facts.withBox ? 'with' : 'without'}
                  onChange={(box) => change({ withBox: box === 'with' })}
                  options={[
                    { value: 'with', label: t('sell.withBox') },
                    { value: 'without', label: t('sell.withoutBox') },
                  ]}
                />
              )}
            </Labelled>
          )}
          <div className="space-y-3">
            <Labelled label={t('sell.warranty')}>
              {(label) => (
                <Segmented
                  label={label}
                  value={facts.warranty}
                  onChange={(warranty) => change({ warranty, warrantyUntil: warranty === 'none' ? null : (facts.warrantyUntil ?? monthList[12]) })}
                  options={WARRANTIES.map((w) => ({ value: w, label: t(`sell.war.${w}`) }))}
                />
              )}
            </Labelled>
            {facts.warranty !== 'none' && (
              <div className="max-w-56">
                <SelectField
                  label={t('sell.until')}
                  value={facts.warrantyUntil ?? monthList[12]}
                  onChange={(warrantyUntil) => change({ warrantyUntil })}
                  options={(facts.warrantyUntil && !monthList.includes(facts.warrantyUntil) ? [facts.warrantyUntil, ...monthList] : monthList).map((m) => ({ value: m, label: f.monthOf(m) }))}
                />
              </div>
            )}
          </div>
          <Labelled label={t('sell.included')}>
            {(label) => (
              <div role="group" aria-label={label} className="flex flex-wrap gap-2">
                {data.includedChoices.map((code) => {
                  const on = facts.included.includes(code)
                  return (
                    <button
                      key={code}
                      type="button"
                      aria-pressed={on}
                      onClick={() => change({ included: on ? facts.included.filter((x) => x !== code) : [...facts.included, code] })}
                      className={`${chipClass} gap-1.5 transition-colors ${on ? 'bg-accent text-white hover:bg-accent-press' : 'bg-well text-ink hover:bg-press-more'}`}
                    >
                      {on && <Icon name="check" className="size-4" />}
                      {t(`sell.inc.${code}` as Parameters<typeof t>[0])}
                    </button>
                  )
                })}
              </div>
            )}
          </Labelled>
          <div className="max-w-64">
            <SelectField label={t('sell.city')} value={facts.city} onChange={(city) => change({ city })} options={CITIES.map((c) => ({ value: c, label: t(`sell.city.${c}`) }))} />
          </div>
          <div className="flex flex-col gap-3">
            <Switch checked={facts.canTalk} onChange={(canTalk) => change({ canTalk })} label={t('sell.canTalk')} showLabel />
            <Switch checked={facts.georgian} onChange={(georgian) => change({ georgian })} label={t('sell.georgian')} showLabel />
          </div>
          <div className="lg:col-span-2">
            <TextField label={t('sell.note')} hint={t('sell.noteHint')} value={note} onChange={(x) => setNote(x.slice(0, 200))} />
          </div>
        </div>
        <p aria-live="polite" className="sr-only">
          {save.isPending ? t('sell.saving') : ''}
        </p>
        <ActionError error={save.error} />
        {data.text.removedPhone && <Notice tone="warn">{t('sell.removedPhone')}</Notice>}
        {data.text.price === null && <Notice>{t('sell.noPriceLine')}</Notice>}
        <TextPriceWarning data={data} />
        <div className={`grid gap-4 transition-opacity ${data.text.ka === null ? '' : 'lg:grid-cols-2'} ${save.isPending ? 'opacity-60' : ''}`}>
          <TextBox language={t('sell.english')} text={data.text.en} busy={save.isPending} />
          {data.text.ka !== null && (
            <TextBox language={t('sell.georgianText')} text={data.text.ka} busy={save.isPending} note={t(data.facts.note ? 'sell.checkGeorgianNote' : 'sell.checkGeorgian')} lang="ka" />
          )}
        </div>
      </div>
    </Section>
  )
}

/**
 * Next to the text he copies, not only in the asking price above: its price is above a new one in a shop (for a used one), or, with no range, it is his own
 * hoped price and today's asking prices are lower.
 */
function TextPriceWarning({ data }: { data: SellDto }) {
  const { t, f } = useI18n()
  const price = data.text.price
  if (price === null) return null
  const shop = data.price.shop
  const used = data.facts.condition === 'usedLikeNew' || data.facts.condition === 'usedWorn'
  if (shop !== null && used && price > shop.price)
    return (
      <Notice tone="warn">
        {t('sell.aboveNew', { price: f.price(price), shop: f.price(shop.price), name: shop.shopName })} <Age day={dayOf(shop.seenAt)} at={shop.seenAt} oldNote />
      </Notice>
    )
  return data.price.below ? <Notice tone="warn">{t('sell.textHoped', { price: f.price(price) })}</Notice> : null
}

/** A visible name over a group of choices: the group itself carries the same name for a screen reader. */
function Labelled({ label, children }: { label: string; children: (label: string) => ReactNode }) {
  return (
    <div className="min-w-0">
      <p aria-hidden="true" className="mb-1.5 text-sm font-medium">
        {label}
      </p>
      {children(label)}
    </div>
  )
}

/** The text as it will be pasted, and Copy, which puts exactly this text on the clipboard. */
function TextBox({ language, text, busy, note, lang }: { language: string; text: string; busy: boolean; note?: string; lang?: string }) {
  const { t } = useI18n()
  const toast = useToast()
  return (
    <div className="flex min-w-0 flex-col gap-3 rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h4 className="font-semibold">{language}</h4>
        <Button
          disabled={busy}
          aria-label={t('sell.copyLabel', { language })}
          onClick={() =>
            void navigator.clipboard.writeText(text).then(
              () => toast({ text: t('sell.copied') }),
              () => toast({ text: t('save.copyFailed') }),
            )
          }
        >
          <Icon name="copy" className="size-4" />
          {t('sell.copy')}
        </Button>
      </div>
      <p lang={lang} className="rounded-xl bg-well px-4 py-3 text-body break-words whitespace-pre-wrap" data-testid={`sell-text-${lang ?? 'en'}`}>
        {text}
      </p>
      {note && <p className="text-sm text-muted">{note}</p>}
    </div>
  )
}

// ---- 3. where to post ----

function Sites({ sites, place }: { sites: SellSiteDto[]; place: string }) {
  const { t, f } = useI18n()
  return (
    <Section title={t('sell.sitesTitle')} hint={t('sell.sitesHint', { place })}>
      {sites.length === 0 ? (
        <p className="text-sm text-muted">{t('sell.noSites', { place })}</p>
      ) : (
        <RowList>
          {sites.map((s) => (
            <li key={s.code} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 px-4 py-3.5 sm:px-5">
              <div className="min-w-0">
                <ExternalLink href={s.url}>{s.name}</ExternalLink>
                <p className="text-sm text-muted">
                  {s.lastSeen === null ? t('sell.siteNoAds', { place }) : t('sell.siteAds', { n: s.ads, place, day: f.dayNear(dayOf(s.lastSeen)) })}
                </p>
              </div>
              {!s.canRead && <Tag tone="warn">{t('sell.cannotRead')}</Tag>}
            </li>
          ))}
        </RowList>
      )}
    </Section>
  )
}
