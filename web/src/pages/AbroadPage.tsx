import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAbroadSearches, useAction, useSettings } from '../api/hooks'
import type { AbroadCondition, AbroadSearchDto, AbroadSearchInputDto, AbroadSearchesDto, AppSettings } from '../api/types'
import { Checkbox, NumberField, Segmented, SelectField, TextField } from '../components/forms'
import { KindPicker } from '../components/ShopKinds'
import { BrandField } from '../components/SuggestField'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, Card, EmptyState, linkClass, Loaded, Notice, Page, RowList, Section, Tag } from '../components/ui'
import { AbroadOffers } from '../components/AbroadOffers'
import { useI18n } from '../i18n'

const CONDITIONS: AbroadCondition[] = ['new', 'opened', 'refurbished', 'used']
const IDEA_PRODUCTS = [0, 25, 50, 100]

/** "What to look for in the USA" (docs/PLAN_0.11.md, section 4.1): from my ideas, kinds and products. Every line says what each source is asked. */
export function AbroadPage() {
  const { t } = useI18n()
  const searches = useAbroadSearches()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('abroad.title')} lead={t('abroad.lead')}>
        <Loaded query={searches}>
          {(data) => (
            <div className="space-y-10">
              <State data={data} />
              <IdeaProducts />
              <AddLine />
              <Section title={t('abroad.title')}>
                {data.searches.length === 0 ? (
                  <EmptyState title={t('abroad.empty')}>{t('abroad.emptyText')}</EmptyState>
                ) : (
                  <RowList>
                    {data.searches.map((x) => (
                      <Line key={x.id} line={x} readable={data.marketOn && data.readable.some((s) => x.source === null || x.source === s)} />
                    ))}
                  </RowList>
                )}
              </Section>
            </div>
          )}
        </Loaded>
      </Page>
    </>
  )
}

/** Why nothing is read, or who reads. */
function State({ data }: { data: AbroadSearchesDto }) {
  const { t } = useI18n()
  if (!data.marketOn) return <Notice tone="warn">{t('abroad.marketOff')}</Notice>
  if (data.readable.length === 0)
    return (
      <Notice tone="warn">
        {t('abroad.noSource')}{' '}
        <Link to="/settings/sites?market=US" className={linkClass}>
          {t('markets.sitesLink')}
        </Link>
      </Notice>
    )
  const names: Record<string, string> = { 'ebay-us': 'eBay', bestbuy: 'Best Buy' }
  return <Notice>{t('abroad.reading', { sources: data.readable.map((x) => names[x] ?? x).join(', '), n: data.readable.length })}</Notice>
}

function IdeaProducts() {
  const { t } = useI18n()
  const toast = useToast()
  const settings = useSettings().data
  const save = useAction((input: AppSettings) => api.put<AppSettings>('/settings', input))
  if (!settings) return null
  return (
    <div className="max-w-sm space-y-1">
      <SelectField
        label={t('abroad.ideas')}
        hint={t('abroad.ideas.hint')}
        value={String(settings.abroadIdeaProducts)}
        onChange={(value) => save.mutate({ ...settings, abroadIdeaProducts: Number(value) }, { onSuccess: () => toast({ text: t('common.saved') }) })}
        options={IDEA_PRODUCTS.map((n) => ({ value: String(n), label: n === 0 ? t('abroad.ideas.0') : t('abroad.ideas.n', { n }) }))}
      />
      <ActionError error={save.error} />
    </div>
  )
}

/** A kind with its brand, chosen from lists, or words as the last way. Products are added on their page. */
function AddLine() {
  const { t } = useI18n()
  const toast = useToast()
  const [way, setWay] = useState<'kind' | 'words'>('kind')
  const [kind, setKind] = useState<string | null>(null)
  const [brand, setBrand] = useState('')
  const [words, setWords] = useState('')
  const [conditions, setConditions] = useState<AbroadCondition[]>(['new'])
  const [maxUsd, setMaxUsd] = useState<number | null>(null)
  const [source, setSource] = useState('')
  const add = useAction((input: AbroadSearchInputDto) => api.post<AbroadSearchDto>('/abroad/searches', input))
  const ready = conditions.length > 0 && (way === 'kind' ? kind !== null : words.trim().length > 1)
  return (
    <Section title={t('abroad.add')}>
      <Card>
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            add.mutate(
              {
                productId: null,
                kind: way === 'kind' ? kind : null,
                brand: way === 'kind' && brand.trim() ? brand.trim() : null,
                words: way === 'words' ? words.trim() : null,
                conditions,
                maxUsd,
                source: source || null,
              },
              {
                onSuccess: () => {
                  toast({ text: t('abroad.added') })
                  setKind(null)
                  setBrand('')
                  setWords('')
                },
              },
            )
          }}
        >
          <Segmented label={t('abroad.way')} value={way} onChange={setWay} options={(['kind', 'words'] as const).map((x) => ({ value: x, label: t(`abroad.way.${x}`) }))} />
          {way === 'kind' ? (
            <div className="grid gap-4 sm:grid-cols-2">
              <KindPicker label={t('abroad.kind')} value={kind} onChange={setKind} required />
              <BrandField label={t('abroad.brand')} value={brand} onChange={setBrand} kind={kind} />
            </div>
          ) : (
            <TextField label={t('abroad.words')} value={words} onChange={setWords} required />
          )}
          <fieldset>
            <legend className="mb-1 text-sm font-medium">{t('abroad.conditions')}</legend>
            <div className="flex flex-wrap gap-x-5">
              {CONDITIONS.map((x) => (
                <Checkbox key={x} checked={conditions.includes(x)} onChange={(on) => setConditions((c) => (on ? [...c, x] : c.filter((y) => y !== x)))}>
                  {t(`abroad.condition.${x}`)}
                </Checkbox>
              ))}
            </div>
          </fieldset>
          <div className="grid gap-4 sm:grid-cols-2">
            <NumberField label={t('abroad.maxUsd')} value={maxUsd} onChange={setMaxUsd} min={5} max={1000000} unit="USD" />
            <SelectField
              label={t('abroad.source')}
              value={source}
              onChange={setSource}
              options={[
                { value: '', label: t('abroad.source.all') },
                { value: 'ebay-us', label: 'eBay' },
                { value: 'bestbuy', label: 'Best Buy' },
              ]}
            />
          </div>
          <div className="flex items-center gap-3">
            <Button type="submit" kind="primary" disabled={!ready} busy={add.isPending}>
              {t('abroad.add')}
            </Button>
            <ActionError error={add.error} />
          </div>
        </form>
      </Card>
    </Section>
  )
}

/** One line: what each source is asked, when it was read, and the offers it found that may still be shown. */
function Line({ line, readable }: { line: AbroadSearchDto; readable: boolean }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const [shown, setShown] = useState(false)
  const pause = useAction((paused: boolean) => api.put(`/abroad/searches/${line.id}`, { paused }))
  const remove = useAction(() => api.delete(`/abroad/searches/${line.id}`))
  const now = useAction(() => api.post<AbroadSearchDto>(`/abroad/searches/${line.id}/now`, undefined))
  const read = line.reads.some((r) => r.readAt !== null)
  return (
    <li className="space-y-3 px-4 py-3.5 sm:px-5">
      <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2">
        <div className="min-w-0 space-y-1">
          <p className="font-medium">
            {line.productId !== null ? (
              <Link to={`/shops/products/${line.productId}`} className={linkClass}>
                {line.title}
              </Link>
            ) : (
              line.title
            )}
          </p>
          <div className="flex flex-wrap gap-2">
            <Tag tone="neutral">{t(`abroad.madeBy.${line.madeBy}`)}</Tag>
            {line.paused && <Tag tone="warn">{t('abroad.paused')}</Tag>}
            <span className="text-sm text-muted">
              {line.conditions.map((x) => t(`abroad.condition.${x}`)).join(', ')}
              {line.maxUsd !== null && ` · ≤ ${f.num(line.maxUsd)} USD`}
            </span>
          </div>
          <ul className="text-sm text-muted">
            {line.reads.map((r) => (
              <li key={r.source}>
                {r.asks === null ? t('abroad.cannot', { source: r.name }) : t('abroad.asks', { source: r.name, what: r.asks })}
                {r.asks !== null && ` · ${r.readAt ? t('abroad.readAt', { when: f.relative(r.readAt) }) : t('abroad.neverRead')}`}
                {r.asks !== null && r.nextAt && ` · ${t('abroad.next', { when: f.dateTime(r.nextAt) })}`}
              </li>
            ))}
          </ul>
          <ActionError error={pause.error ?? remove.error ?? now.error} />
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {read && (
            <Button kind="plain" onClick={() => setShown((x) => !x)}>
              {t(shown ? 'abroad.hideOffers' : 'abroad.offers')}
            </Button>
          )}
          {readable && !line.paused && (
            <Button kind="plain" busy={now.isPending} onClick={() => now.mutate(undefined, { onSuccess: () => toast({ text: t('abroad.readNowDone') }) })}>
              {t('abroad.readNow')}
            </Button>
          )}
          <Button kind="plain" busy={pause.isPending} onClick={() => pause.mutate(!line.paused)}>
            {t(line.paused ? 'abroad.resume' : 'abroad.pause')}
          </Button>
          {line.madeBy !== 'ideas' && (
            <Button kind="plain" busy={remove.isPending} onClick={() => remove.mutate()}>
              {t('abroad.remove')}
            </Button>
          )}
        </div>
      </div>
      {shown && <AbroadOffers searchId={line.id} />}
    </li>
  )
}
