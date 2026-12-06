import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useCatalog, useDealCheck } from '../api/hooks'
import type { CostItem, DealCheckDto, DealCheckInputDto } from '../api/types'
import { WhereToSellIt } from '../components/Channels'
import { CheckForm } from '../components/CheckForm'
import { CostsDialog } from '../components/CostsDialog'
import { Meta, useDomain } from '../components/domain'
import { Checklist, Evidence } from '../components/Evidence'
import { emptyFlip, FlipDialog, useBuyingCosts } from '../components/FlipDialog'
import { OwnPriceList } from '../components/OwnPrices'
import { PlanCard } from '../components/PlanCard'
import { SimilarTable } from '../components/SimilarTable'
import { useToast } from '../components/toast'
import { BackLink, Button, ButtonLink, ConfirmDialog, ExternalLink, Loaded, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { fromCheck, missingDetails } from '../lib/item'
import { detailFacts } from '../lib/listing'

export function DealCheckPage() {
  const { id = '' } = useParams()
  const { t } = useI18n()
  const check = useDealCheck(id)
  return (
    <>
      <BackLink to="/check">{t('nav.check')}</BackLink>
      <Loaded query={check}>{(data) => <Check key={data.id} check={data} />}</Loaded>
    </>
  )
}

function Check({ check }: { check: DealCheckDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const navigate = useNavigate()
  const toast = useToast()
  const category = useCatalog().data?.categories.find((x) => x.code === check.category)
  const [mode, setMode] = useState<'edit' | 'costs' | 'buy' | 'delete' | null>(null)
  const { input, plan, normalPrice } = check
  const node = domain.node(input.categoryCode)
  const unsure = plan.verdict === 'notEnoughData' || plan.valuation?.confidence === 'low'
  const missing = unsure && node && category ? missingDetails(node, category, input) : []
  const paid = useBuyingCosts(check.category, input.costs, { priceGel: plan.askingGel, areaM2: input.areaM2, propertyType: input.attributes.propertyType })
  const remove = useAction(() => api.delete(`/deal-checks/${check.id}`))
  const withCosts = (costs: CostItem[] | null) => api.put<DealCheckDto>(`/deal-checks/${check.id}`, { ...input, costs } satisfies DealCheckInputDto)

  return (
    <Page
      title={input.title}
      lead={
        <Meta
          items={[
            domain.nodeLabel(input.categoryCode),
            input.areaM2 !== null && f.area(input.areaM2),
            ...detailFacts(input.attributes, category, t, f),
            input.city && f.place(input.city),
            input.url && (
              <ExternalLink key="url" href={input.url}>
                {t('check.openLink')}
              </ExternalLink>
            ),
          ]}
        />
      }
      actions={
        <>
          <Button onClick={() => setMode('edit')}>{t('common.edit')}</Button>
          <Button onClick={() => setMode('buy')}>{t('listing.bought')}</Button>
        </>
      }
    >
      {mode === 'edit' && node && category ? (
        <CheckForm
          node={node}
          category={category}
          existing={check}
          initial={{ ...fromCheck(input), price: input.price }}
          onDone={() => setMode(null)}
          onCancel={() => setMode(null)}
        />
      ) : (
        <PlanCard plan={plan} attributes={input.attributes} asked={input} ownCosts={input.costs && 'saved'} ownPrices={normalPrice?.ownComparables} onCosts={() => setMode('costs')}>
          {normalPrice && <p className="text-sm text-muted">{t('normal.for', { name: domain.groupName(normalPrice.groupName) })}</p>}
          {missing.length > 0 && <p className="text-sm">{t('plan.missing', { fields: missing.map((x) => x.label).join(', ') })}</p>}
          {plan.verdict === 'notEnoughData' && (
            <ButtonLink kind="primary" to={`/check?tab=own&c=${input.categoryCode}&check=${check.id}`}>
              {t('own.add')}
            </ButtonLink>
          )}
        </PlanCard>
      )}

      {check.comparables.length > 0 && (
        <Section title={t('similar.title')} hint={t('similar.hint')}>
          <SimilarTable listings={check.comparables} />
        </Section>
      )}
      {check.ownPrices.length > 0 && (
        <Section title={t('own.compared')} hint={t('own.comparedHint')}>
          <OwnPriceList items={check.ownPrices} />
        </Section>
      )}
      <WhereToSellIt plan={plan} />
      <Evidence evidence={check.evidence} />
      <Checklist items={check.checklist} path={`/deal-checks/${check.id}/checklist`} />
      <div>
        <Button kind="danger" className="-ml-2" onClick={() => setMode('delete')}>
          {t('check.delete')}
        </Button>
      </div>

      {mode === 'costs' && (
        <CostsDialog
          category={check.category}
          propertyType={input.attributes.propertyType}
          areaM2={input.areaM2}
          current={input.costs}
          onlyThis={withCosts}
          forAll={() => (input.costs === null ? undefined : withCosts(null))}
          onClose={() => setMode(null)}
        />
      )}
      {mode === 'buy' && paid && (
        <FlipDialog initial={{ ...emptyFlip(check.category), title: input.title, buyPriceGel: plan.askingGel === null ? null : Math.round(plan.askingGel), boughtWhere: input.city, actualCosts: paid }} onClose={() => setMode(null)} />
      )}
      {mode === 'delete' && (
        <ConfirmDialog
          title={t('check.deleteTitle')}
          text={t('check.deleteText')}
          confirm={t('common.delete')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() =>
            remove.mutate(undefined, {
              onSuccess: () => {
                toast({ text: t('check.deleted') })
                void navigate('/check', { replace: true })
              },
            })
          }
          onClose={() => setMode(null)}
        />
      )}
    </Page>
  )
}
