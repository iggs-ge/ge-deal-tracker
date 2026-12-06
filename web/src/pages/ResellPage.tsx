import { useState } from 'react'
import { Link } from 'react-router'
import { useResellIdeas, useShops } from '../api/hooks'
import type { ResellIdeaDto, ResellIdeasDto } from '../api/types'
import { Pager } from '../components/domain'
import { NumberField, SelectField } from '../components/forms'
import { IdeaRow, ResellTabs } from '../components/Resell'
import { SaveSearch } from '../components/SaveSearch'
import { KindsPicker } from '../components/ShopKinds'
import { Button, Card, EmptyState, linkClass, Loaded, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { EVIDENCE, IDEA_SORTS, ideasQuery } from '../lib/shops'
import { useDraft, useFilterParams } from '../lib/useParams'

const amount = (value: number | null) => (value === null ? '' : String(value))

/** Where one thing costs less than somewhere else or than before. The sums are differences between prices, never a profit. */
export function ResellPage() {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const query = ideasQuery(get)
  const ideas = useResellIdeas(query)
  const kind = useShops().data?.kinds.find((k) => k.code === query.kind)
  const name = [
    t('resell.ideas'),
    kind?.name,
    query.money && t('filter.to', { value: f.price(query.money) }),
    query.evidence && t(`why.${query.evidence}`),
    query.min && `${t('resell.min')} ${f.price(query.min)}`,
    query.sort !== 'best' && t(`resell.sort.${query.sort}`),
  ]
  const [money, setMoney] = useDraft(query.money, (value) => set({ money: amount(value) }))
  const [min, setMin] = useDraft(query.min, (value) => set({ min: amount(value) }))
  return (
    <Page title={t('resell.page')} lead={t('resell.lead')}>
      <ResellTabs />
      <Card className="grid gap-5 p-5 sm:grid-cols-2 lg:grid-cols-4">
        <NumberField label={t('resell.money')} value={money} onChange={setMoney} min={1} max={1_000_000} unit="₾" placeholder={t('common.any')} />
        <KindsPicker label={t('resell.kind')} values={query.kind ? [query.kind] : []} onChange={([next]) => set({ kind: next ?? '' })} single />
        <NumberField label={t('resell.min')} value={min} onChange={setMin} min={1} max={1_000_000} unit="₾" placeholder={t('common.any')} />
        <SelectField label={t('resell.why')} value={query.evidence ?? ''} onChange={(evidence) => set({ evidence })} options={[{ value: '', label: t('common.any') }, ...EVIDENCE.map((value) => ({ value, label: t(`why.${value}`) }))]} />
        <SelectField label={t('prices.order')} value={query.sort} onChange={(sort) => set({ sort: sort === 'best' ? '' : sort })} options={IDEA_SORTS.map((value) => ({ value, label: t(`resell.sort.${value}`) }))} />
        <div className="flex items-end lg:col-span-3 lg:justify-end">
          <SaveSearch name={name.filter(Boolean).join(', ')} />
        </div>
      </Card>
      <Loaded query={ideas}>{(data) => <Found data={data} onMoney={(value) => setMoney(value)} filtered={Boolean(query.kind || query.evidence || query.min)} />}</Loaded>
    </Page>
  )
}

function Found({ data, onMoney, filtered }: { data: ResellIdeasDto; onMoney: (money: number) => void; filtered: boolean }) {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const { ideas, next, toCheck, historySince } = data
  const groups = [
    { key: 'now', items: ideas.filter((x) => x.evidence[0].code === 'otherShop') },
    { key: 'before', items: ideas.filter((x) => x.evidence[0].code !== 'otherShop') },
  ] as const
  // Another order than the normal one goes across both groups.
  const sorted = Boolean(get('sort'))
  return (
    <div className="space-y-8">
      <div className="max-w-[70ch] space-y-1 text-sm text-muted empty:hidden">
        {data.toLookAt > 0 && data.lookedAt < data.toLookAt && (
          <p>
            {t('resell.lookedAt', { n: data.lookedAt, all: data.toLookAt })} {data.lookedAllOn && t('resell.lookedAll', { day: f.dayMonth(data.lookedAllOn) })}
          </p>
        )}
        {!data.costsSet && (
          <p>
            {t('resell.noCosts')}{' '}
            <Link to="/flips?tab=costs" className={linkClass}>
              {t('costs.enter')}
            </Link>
          </p>
        )}
      </div>
      {ideas.length === 0 ? (
        <EmptyState
          title={next ? t('resell.noneFor', { money: f.price(Number(get('money'))) }) : t(filtered ? 'resell.noneFiltered' : 'resell.none')}
          action={next ? <Button kind="primary" onClick={() => onMoney(next.money)}>{t('resell.upTo', { money: f.price(next.money) })}</Button> : filtered && <Button onClick={() => set({ kind: '', evidence: '', min: '', money: '' })}>{t('filter.clear')}</Button>}
        >
          {next ? t('resell.nextText', { n: next.count, money: f.price(next.money) }) : t('resell.noneText')}
        </EmptyState>
      ) : sorted ? (
        <Section title={t('resell.ideasCount', { n: data.total, count: f.num(data.total) })}><Ideas items={ideas} /></Section>
      ) : (
        groups.map(({ key, items }) => items.length > 0 && <Section key={key} title={t(`resell.${key}`)} hint={t(`resell.${key}Hint`)}><Ideas items={items} /></Section>)
      )}
      <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={(page) => set({ page: String(page) })} />
      {historySince && !ideas.some((x) => x.evidence[0].code === 'ownHistory') && <p className="max-w-[70ch] text-sm text-muted">{t('resell.history', { day: f.dayMonth(historySince) })}</p>}
      {toCheck.length > 0 && <ToCheck ideas={toCheck} />}
    </div>
  )
}

const Ideas = ({ items }: { items: ResellIdeaDto[] }) => (
  <RowList>
    {items.map((idea) => (
      <IdeaRow key={idea.line.price.itemId} idea={idea} />
    ))}
  </RowList>
)

const FEW = 10

function ToCheck({ ideas }: { ideas: ResellIdeaDto[] }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  const [all, setAll] = useState(false)
  return (
    <Section
      title={t('resell.toCheck', { n: ideas.length })}
      hint={t('resell.toCheckHint')}
      actions={
        <Button aria-expanded={open} onClick={() => setOpen(!open)}>
          {t(open ? 'common.hide' : 'common.show')}
        </Button>
      }
    >
      {open && (
        <>
          <RowList>
            {(all ? ideas : ideas.slice(0, FEW)).map((idea) => (
              <IdeaRow key={idea.line.price.itemId} idea={idea} toCheck />
            ))}
          </RowList>
          {!all && ideas.length > FEW && (
            <Button className="mt-3" onClick={() => setAll(true)}>
              {t('resell.allToCheck', { n: ideas.length })}
            </Button>
          )}
        </>
      )}
    </Section>
  )
}
