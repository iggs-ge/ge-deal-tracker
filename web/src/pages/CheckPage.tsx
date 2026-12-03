import { useState } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { useCatalog, useDealChecks, useSearch } from '../api/hooks'
import type { CategoryDto, CategoryNodeDto } from '../api/types'
import { CheckForm } from '../components/CheckForm'
import { Meta, useDomain, VerdictTag } from '../components/domain'
import { Segmented, TextField } from '../components/forms'
import { PlacePicker } from '../components/ItemForm'
import { OwnPrices } from '../components/OwnPrices'
import { Loaded, Page, RowList, Section, Skeleton } from '../components/ui'
import { useI18n } from '../i18n'
import { fromQuery } from '../lib/item'
import { isWebUrl } from '../lib/listing'
import { readFilters } from '../lib/products'
import { useDraft, useFilterParams } from '../lib/useParams'

/** "I found something. Is it a good price?" Works for everything, also where the app can read no site. */
export function CheckPage() {
  const { t } = useI18n()
  const domain = useDomain()
  const catalog = useCatalog()
  const [params, setParams] = useSearchParams()
  const { set } = useFilterParams()
  const own = params.get('tab') === 'own'
  const code = params.get('c') ?? ''
  const node = domain.node(code)
  const category = catalog.data?.categories.find((x) => x.code === node?.category)
  const choose = (next: string) => setParams({ ...(own && { tab: 'own' }), ...(next && { c: next }) }, { replace: true })

  return (
    <Page title={t('check.title')} lead={t('check.lead')}>
      <Segmented
        label={t('check.view')}
        value={own ? 'own' : 'check'}
        onChange={(tab) => set({ tab: tab === 'own' ? tab : '' })}
        options={[
          { value: 'check', label: t('check.tab') },
          { value: 'own', label: t('check.tabOwn') },
        ]}
      />
      {own ? (
        <>
          <div className="max-w-xl">
            <PlacePicker value={node?.mixed ? '' : code} onChange={choose} />
          </div>
          {node && !node.mixed && (category ? <OwnPrices node={node} category={category} filters={readFilters(params.get('f'))} checkId={params.get('check') ?? ''} /> : <Skeleton />)}
        </>
      ) : (
        <Check node={node?.mixed ? undefined : node} category={category} filterText={params.get('f')} onPlace={choose} />
      )}
    </Page>
  )
}

/** An address or the number of an ad. */
const isLink = (text: string) => isWebUrl(text) || /^\d{5,}$/.test(text)

function Check({ node, category, filterText, onPlace }: { node?: CategoryNodeDto; category?: CategoryDto; filterText: string | null; onPlace: (code: string) => void }) {
  const { t } = useI18n()
  const navigate = useNavigate()
  const [link, setLink] = useState('')
  const [draft, setDraft] = useDraft(link, setLink)
  const asked = isLink(link.trim()) ? link.trim() : ''
  const search = useSearch(asked)

  // It is already here, with its history and everything else.
  if (asked && search.data?.link && !search.isPlaceholderData) return <Navigate to={`/listings/${search.data.link.id}`} />
  return (
    <>
      <div className="max-w-xl space-y-5">
        <TextField label={t('check.link')} hint={asked && search.data && !search.isPlaceholderData ? t('check.linkUnknown') : t('check.linkHint')} value={draft} onChange={setDraft} />
        <PlacePicker value={node?.code ?? ''} onChange={onPlace} />
      </div>
      {node && !category && <Skeleton />}
      {node && category && (
        <CheckForm
          key={node.code}
          node={node}
          category={category}
          initial={fromQuery({ categoryCode: node.code, filters: readFilters(filterText) }, node, category)}
          url={isWebUrl(asked) ? asked : ''}
          onDone={(check) => void navigate(`/check/${check.id}`)}
        />
      )}
      <Earlier />
    </>
  )
}

function Earlier() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const checks = useDealChecks()
  if (checks.data?.length === 0) return null
  return (
    <Section title={t('check.earlier')} hint={t('check.earlierHint')}>
      <Loaded query={checks} rows={1}>
        {(items) => (
          <RowList>
            {items.map((x) => (
              <li key={x.id} className="flex items-start justify-between gap-4 px-4 py-3 sm:px-5">
                <div className="min-w-0">
                  <VerdictTag verdict={x.plan.verdict} valuation={x.plan.valuation} askingGel={x.plan.askingGel} />
                  <h3 className="font-medium break-words">
                    <Link to={`/check/${x.id}`} className="hover:text-link">
                      {x.input.title}
                    </Link>
                  </h3>
                  <Meta items={[domain.nodeLabel(x.input.categoryCode), f.relative(x.createdAt)]} />
                </div>
                <p className="font-semibold whitespace-nowrap">{f.money(x.input.price, x.input.currency)}</p>
              </li>
            ))}
          </RowList>
        )}
      </Loaded>
    </Section>
  )
}
