import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useCatalog, useDealCheck, useFinds } from '../api/hooks'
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
import { ShopLines, useShopWords } from '../components/shops'
import { useToast } from '../components/toast'
import { BackLink, Button, ButtonLink, ConfirmDialog, ExternalLink, linkClass, Loaded, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { fromCheck, hasModel, missingDetails } from '../lib/item'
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
  // A model typed by hand that no listing has: compared by less (docs/PLAN_0.12.md, section 6, finding 2).
  const modelField = category?.fields.find((x) => x.key === 'model')
  const ownModel = input.attributes.model && modelField && !modelField.options.some((o) => o.value === input.attributes.model) ? input.attributes.model : null
  const usedWords = [input.attributes.brand, input.attributes.model].filter(Boolean).join(' ')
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
          {ownModel && <p className="text-sm">{t('check.modelWeaker', { model: ownModel })}</p>}
          {input.attributes.model && plan.askingGel !== null && <CheapestUsed model={input.attributes.model} words={usedWords} asked={plan.askingGel} />}
          {plan.verdict === 'notEnoughData' && (
            <ButtonLink kind="primary" to={`/check?tab=own&c=${input.categoryCode}&check=${check.id}`}>
              {t('own.add')}
            </ButtonLink>
          )}
        </PlanCard>
      )}

      {input.attributes.model && <UsedInShops model={input.attributes.model} words={usedWords} />}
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

const USED_SHOWN = 5

/**
 * Under the answer: the same model sold used by shops, from the search of all products (docs/PLAN_0.12.md, section 6, finding 2). The words find
 * other models too ("iPhone 13 mini" for "iPhone 13"), so only lines that name this model stay.
 */
function useUsedLines(model: string, words: string) {
  const finds = useFinds({ q: words, condition: 'used' })
  return { finds, lines: finds.data?.lines.filter((x) => x.condition === 'used' && (hasModel(x.name, model) || hasModel(x.title, model))) ?? [] }
}

/**
 * Under the verdict: the cheapest used one of this model in a shop, with its age, against the asked price. Prices to check first and prices for more
 * than one piece are left out. It is an asking price, not a sale, so it is no verdict of its own.
 */
function CheapestUsed({ model, words, asked }: { model: string; words: string; asked: number }) {
  const { t, f } = useI18n()
  const shopWords = useShopWords()
  const cheapest = useUsedLines(model, words)
    .lines.map((x) => x.price)
    .filter((x) => x.current && x.priceFor === 'piece' && x.verdict !== 'checkFirst')
    .toSorted((a, b) => a.price - b.price)[0]
  if (!cheapest) return null
  const diff = Math.round(asked - cheapest.price)
  const values = { shop: cheapest.shopName, price: f.price(cheapest.price), age: shopWords.age(cheapest), diff: f.price(Math.abs(diff)) }
  return <p className="text-sm">{t(diff > 0 ? 'check.usedMore' : diff < 0 ? 'check.usedLess' : 'check.usedSame', values)}</p>
}

function UsedInShops({ model, words }: { model: string; words: string }) {
  const { t } = useI18n()
  const { finds, lines } = useUsedLines(model, words)
  if (lines.length === 0) return null
  const all = `/shops/find?${new URLSearchParams({ q: words, condition: 'used' })}`
  return (
    <Section
      title={t('check.usedInShops')}
      hint={t('check.usedInShopsHint')}
      actions={
        <Link to={all} className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
          {t('check.usedAll', { n: finds.data!.total })}
        </Link>
      }
    >
      <ShopLines lines={lines.slice(0, USED_SHOWN)} />
    </Section>
  )
}
