import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useCostProfiles, useFlips } from '../api/hooks'
import type { CostItem, CostProfileDto, CostProfileInputDto, FlipAccuracyDto, FlipDto, FlipsDto } from '../api/types'
import { costTypes, costUnit, type CostDraft } from '../components/CostsDialog'
import { Meta, useDomain } from '../components/domain'
import { emptyFlip, FlipDialog } from '../components/FlipDialog'
import { NumberField, RemoveButton, Segmented, SelectField, TextField } from '../components/forms'
import { Icon } from '../components/icons'
import { useToast } from '../components/toast'
import { ActionError, Button, ButtonLink, Card, ConfirmDialog, EmptyState, linkClass, Loaded, Notice, Page, RowList, Section, Stat, Tag } from '../components/ui'
import { useI18n } from '../i18n'
import { useFilterParams } from '../lib/useParams'

export function FlipsPage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const [adding, setAdding] = useState(false)
  const tab = get('tab') === 'costs' ? 'costs' : 'flips'

  return (
    <Page
      title={t('flips.title')}
      lead={t('flips.lead')}
      actions={
        <Button kind="primary" onClick={() => setAdding(true)}>
          {t('flips.add')}
        </Button>
      }
    >
      <Segmented
        label={t('flips.view')}
        value={tab}
        onChange={(value) => set({ tab: value === 'costs' ? value : '' })}
        options={[
          { value: 'flips', label: t('flips.tabFlips') },
          { value: 'costs', label: t('flips.tabCosts') },
        ]}
      />
      {tab === 'costs' ? <CostProfiles /> : <Flips onAdd={() => setAdding(true)} />}
      {adding && <FlipDialog initial={emptyFlip('general')} onClose={() => setAdding(false)} />}
    </Page>
  )
}

// ---- flips ----

function Flips({ onAdd }: { onAdd: () => void }) {
  const { t } = useI18n()
  const flips = useFlips()
  return (
    <Loaded query={flips}>
      {(data) =>
        data.items.length === 0 ? (
          <EmptyState
            title={t('flips.emptyTitle')}
            action={
              <>
                <Button kind="primary" onClick={onAdd}>
                  {t('flips.add')}
                </Button>
                <ButtonLink to="/">{t('nav.deals')}</ButtonLink>
              </>
            }
          >
            {t('flips.emptyText')}
          </EmptyState>
        ) : (
          <FlipList data={data} />
        )
      }
    </Loaded>
  )
}

function FlipList({ data }: { data: FlipsDto }) {
  const { t, f } = useI18n()
  const { items, summary } = data
  const open = items.filter((x) => x.soldAt === null)
  const sold = items.filter((x) => x.soldAt !== null)
  return (
    <div className="space-y-10">
      <Card className="p-5 sm:p-7">
        <dl className="grid grid-cols-2 gap-x-8 gap-y-5 lg:grid-cols-4">
          <Stat
            label={t('flips.realProfit')}
            value={summary.soldCount === 0 ? '–' : f.signedGel(summary.realProfitGel)}
            note={t('flips.soldCount', { n: summary.soldCount })}
          />
          <Stat label={t('flips.invested')} value={f.gel(summary.investedOpenGel)} note={t('flips.openCount', { n: summary.openCount })} />
          <Stat label={t('flips.averageDays')} value={summary.averageDaysHeld === null ? '–' : t('time.day', { n: Math.round(summary.averageDaysHeld) })} />
        </dl>
      </Card>

      {summary.accuracy.length > 0 && (
        <Section title={t('accuracy.title')} hint={t('accuracy.hint')}>
          <RowList>
            {summary.accuracy.map((a) => (
              <Accuracy key={a.category} accuracy={a} />
            ))}
          </RowList>
        </Section>
      )}

      {open.length > 0 && (
        <Section title={t('flips.open')}>
          <RowList>
            {open.map((flip) => (
              <FlipRow key={flip.id} flip={flip} />
            ))}
          </RowList>
        </Section>
      )}
      {sold.length > 0 && (
        <Section title={t('flips.sold')}>
          <RowList>
            {sold.map((flip) => (
              <FlipRow key={flip.id} flip={flip} />
            ))}
          </RowList>
        </Section>
      )}
    </div>
  )
}

function Accuracy({ accuracy: a }: { accuracy: FlipAccuracyDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const profile = useCostProfiles().data?.find((p) => p.category === a.category)
  const apply = useAction((negotiationPct: number) =>
    api.put(`/cost-profiles/${a.category}`, { costs: profile!.costs, minProfitGel: profile!.minProfitGel, negotiationPct } satisfies CostProfileInputDto),
  )
  const measured = a.measuredNegotiationPct === null ? null : Math.round(a.measuredNegotiationPct * 10) / 10

  return (
    <li className="space-y-1 px-5 py-4 text-sm">
      <p className="text-base font-semibold">{domain.categoryLabel(a.category)}</p>
      <p>{t('accuracy.compare', { n: a.count, expected: f.signedGel(a.expectedProfitGel), real: f.signedGel(a.realProfitGel) })}</p>
      {measured === null ? (
        <p className="text-muted">{t('accuracy.more')}</p>
      ) : (
        <p className="text-muted">
          {t('accuracy.measured', { pct: f.pct(measured), current: profile ? f.pct(profile.negotiationPct) : '?' })}{' '}
          {/* Saving a profile marks its costs as set, so an untouched profile is opened instead of changed here. */}
          {profile?.costsSet && measured >= 0 && measured !== profile.negotiationPct && (
            <button type="button" className={linkClass} disabled={apply.isPending} onClick={() => apply.mutate(measured, { onSuccess: () => toast({ text: t('common.saved') }) })}>
              {t('accuracy.use', { pct: f.pct(measured) })}
            </button>
          )}
          {profile && !profile.costsSet && (
            <Link to={`/flips?tab=costs&category=${a.category}`} className={linkClass}>
              {t('costs.enter')}
            </Link>
          )}
        </p>
      )}
      <ActionError error={apply.error} />
    </li>
  )
}

function FlipRow({ flip }: { flip: FlipDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const [editing, setEditing] = useState(false)
  const [confirming, setConfirming] = useState(false)
  const remove = useAction(() => api.delete(`/flips/${flip.id}`))

  return (
    <li className="grid gap-x-8 gap-y-3 px-5 py-4 sm:grid-cols-[minmax(0,1fr)_14rem]">
      <div className="min-w-0 space-y-1">
        <h3 className="font-semibold break-words">{flip.listingId === null ? flip.title : <Link to={`/listings/${flip.listingId}`} className="hover:text-link">{flip.title}</Link>}</h3>
        <Meta items={[domain.categoryLabel(flip.category), t('flips.held', { n: flip.daysHeld })]} />
        <p className="text-sm">
          {t('flips.boughtLine', { price: f.gel(flip.buyPriceGel), date: f.day(flip.boughtAt) })}
          {flip.boughtWhere && `, ${f.place(flip.boughtWhere)}`}
        </p>
        {flip.sellPriceGel !== null && flip.soldAt !== null && (
          <p className="text-sm">
            {t('flips.soldLine', { price: f.gel(flip.sellPriceGel), date: f.day(flip.soldAt) })}
            {flip.soldWhere && `, ${f.place(flip.soldWhere)}`}
          </p>
        )}
        <p className="text-sm text-muted">
          {flip.actualCosts.length === 0
            ? t('flips.noCosts')
            : t('flips.costsLine', { total: f.gel(flip.totalCostsGel), items: flip.actualCosts.map((c) => `${c.name} ${f.gel(c.amountGel)}`).join(', ') })}
        </p>
        {flip.notes && <p className="text-sm break-words text-muted">{flip.notes}</p>}
        <div className="-ml-2 flex flex-wrap">
          <Button kind="plain" onClick={() => setEditing(true)}>
            {t(flip.soldAt === null ? 'flips.editOrSell' : 'common.edit')}
          </Button>
          <Button kind="danger" onClick={() => setConfirming(true)}>
            {t('common.delete')}
          </Button>
        </div>
      </div>
      <div className="space-y-1 text-sm">
        {flip.realProfitGel === null ? (
          <Tag icon="clock">{t('flips.notSold')}</Tag>
        ) : (
          <div>
            <p className={`text-xl font-semibold ${flip.realProfitGel >= 0 ? 'text-good' : 'text-bad'}`}>{f.signedGel(flip.realProfitGel)}</p>
            <p className="text-muted">
              {t('flips.realProfit')}
              {flip.roiPct !== null && ` (${f.signedPct(flip.roiPct)})`}
            </p>
          </div>
        )}
        <p className="text-muted">{flip.expectedProfitGel === null ? t('flips.noEstimate') : t('flips.estimate', { profit: f.signedGel(flip.expectedProfitGel) })}</p>
      </div>
      {editing && <FlipDialog id={flip.id} initial={flip} onClose={() => setEditing(false)} />}
      {confirming && (
        <ConfirmDialog
          title={t('flips.deleteTitle')}
          text={t('flips.deleteText', { name: flip.title })}
          confirm={t('common.delete')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t('flips.deleted') }) })}
          onClose={() => setConfirming(false)}
        />
      )}
    </li>
  )
}

// ---- cost profiles ----

function CostProfiles() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const domain = useDomain()
  const profiles = useCostProfiles()
  return (
    <Section title={t('costs.title')} hint={t('costs.hint')}>
      <Loaded query={profiles}>
        {(items) => {
          const profile = items.find((p) => p.category === get('category')) ?? items[0]
          if (!profile) return <EmptyState title={t('costs.none')} />
          return (
            <div className="space-y-5">
              <div className="max-w-80">
                <SelectField
                  label={t('common.category')}
                  value={profile.category}
                  onChange={(category) => set({ category })}
                  options={items.map((p) => ({ value: p.category, label: domain.categoryLabel(p.category) }))}
                />
              </div>
              <CostProfileForm key={profile.category} profile={profile} />
            </div>
          )
        }}
      </Loaded>
    </Section>
  )
}

const SUGGESTIONS = ['transport', 'delivery', 'repair', 'cleaning', 'registration', 'customs', 'notary', 'agent', 'fee', 'tax'] as const

function CostProfileForm({ profile }: { profile: CostProfileDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const domain = useDomain()
  const [costs, setCosts] = useState<CostDraft[]>(profile.costs)
  const [negotiationPct, setNegotiationPct] = useState<number | null>(profile.negotiationPct)
  const [minProfitGel, setMinProfitGel] = useState(profile.minProfitGel)
  const save = useAction((input: CostProfileInputDto) => api.put(`/cost-profiles/${profile.category}`, input))
  const sites = domain.category(profile.category)?.sourceCodes ?? []
  const change = (index: number, part: Partial<CostDraft>) => setCosts(costs.map((c, i) => (i === index ? { ...c, ...part } : c)))

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        // Required fields are filled in when the form is valid.
        save.mutate(
          { costs: (costs as CostItem[]).map((c) => ({ ...c, name: c.name.trim() })), negotiationPct: negotiationPct!, minProfitGel },
          { onSuccess: () => toast({ text: t('costs.saved') }) },
        )
      }}
    >
      <Card className="space-y-7 p-5 sm:p-7">
        {!profile.costsSet && (
          <Notice tone="warn" title={t('costs.notSet')}>
            {t('costs.notSetText')}
          </Notice>
        )}
        <fieldset className="space-y-3">
          <legend className="font-semibold">{t('costs.list')}</legend>
          <p className="text-sm text-muted">{t('costs.listHint')}</p>
          {costs.map((cost, i) => (
            // Rows have no identity of their own and are only edited in place.
            // eslint-disable-next-line react/no-array-index-key
            <div key={i} className="flex items-start gap-2 rounded-xl bg-well p-3">
              <div className="grid min-w-0 flex-1 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <TextField label={t('costs.name')} value={cost.name} onChange={(name) => change(i, { name })} required list={SUGGESTIONS.map((s) => t(`costs.suggest.${s}`))} />
                <SelectField
                  label={t('costs.type')}
                  value={cost.type}
                  onChange={(type) => change(i, { type })}
                  options={costTypes(profile.category).map((value) => ({ value, label: t(`costs.type.${value}`) }))}
                />
                <NumberField
                  label={t('costs.amount')}
                  value={cost.value}
                  onChange={(value) => change(i, { value })}
                  min={0}
                  max={cost.type === 'fixed' || cost.type === 'perM2' ? undefined : 100}
                  unit={costUnit(cost.type)}
                  required
                />
                <SelectField
                  label={t('costs.site')}
                  value={cost.sellSourceCode ?? ''}
                  onChange={(code) => change(i, { sellSourceCode: code || null })}
                  options={[{ value: '', label: t('costs.anySite') }, ...sites.map((code) => ({ value: code, label: t('costs.onSite', { site: domain.sourceName(code) }) }))]}
                />
              </div>
              <RemoveButton label={t('costs.remove', { name: cost.name })} onClick={() => setCosts(costs.filter((_, n) => n !== i))} />
            </div>
          ))}
          <Button onClick={() => setCosts([...costs, { name: '', type: 'fixed', value: null, sellSourceCode: null }])}>
            <Icon name="plus" className="size-4" />
            {t('costs.add')}
          </Button>
        </fieldset>
        <div className="grid gap-x-8 gap-y-5 sm:grid-cols-2">
          <NumberField label={t('costs.minProfit')} hint={t('costs.minProfitHint')} value={minProfitGel} onChange={setMinProfitGel} min={0} unit="₾" placeholder={t('costs.minProfitNone')} />
          <NumberField label={t('costs.negotiation')} hint={t('costs.negotiationHint')} value={negotiationPct} onChange={setNegotiationPct} min={0} max={90} unit="%" required />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t(costs.length === 0 && !profile.costsSet ? 'costs.saveNone' : 'common.save')}
          </Button>
          <ActionError error={save.error} />
        </div>
      </Card>
    </form>
  )
}
