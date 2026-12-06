import { useEffect, useRef, useState } from 'react'
import { api } from '../api/client'
import { useAction, useDealCheck, useOwnPrices } from '../api/hooks'
import type { CategoryDto, CategoryNodeDto, OwnPriceDto, OwnPriceInputDto } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import type { Filters } from '../lib/filters'
import { fromCheck, fromQuery, needsQuantity, nextOfKind, toQuery, type ItemDraft } from '../lib/item'
import { detailFacts } from '../lib/listing'
import { Meta, useDomain } from './domain'
import { Segmented, TextField } from './forms'
import { ItemFields } from './ItemForm'
import { useToast } from './toast'
import { ActionError, Button, ButtonLink, Card, EmptyState, Loaded, RowList, Section, Skeleton } from './ui'

/** From this many on the app can say what is normal. */
const ENOUGH = 5

/** Prices the customer saw or paid. They answer the question where the app can read nothing. */
export function OwnPrices({
  node,
  category,
  filters,
  checkId,
}: {
  node: CategoryNodeDto
  category: CategoryDto
  /** What is already known about the product. */
  filters: Filters
  /** The check that has too little to compare. Only prices with its details help it, so the form starts with its kind. */
  checkId: string
}) {
  const { t } = useI18n()
  const prices = useOwnPrices(node.code)
  const asked = useDealCheck(checkId)
  const check = asked.data?.input.categoryCode === node.code ? asked.data : undefined
  return (
    <div className="space-y-8">
      <Section title={t('own.add')} hint={t('own.hint', { n: ENOUGH })}>
        {checkId && asked.isPending ? (
          <Skeleton />
        ) : (
          <AddPrice
            key={node.code}
            node={node}
            category={category}
            initial={nextOfKind(check ? fromCheck(check.input) : fromQuery({ categoryCode: node.code, filters }, node, category))}
            back={check && `/check/${check.id}`}
          />
        )}
      </Section>
      <Section title={t('own.list', { name: node.label })}>
        <Loaded query={prices} rows={1}>
          {(items) => (items.length === 0 ? <EmptyState title={t('own.empty')}>{t('own.emptyText', { n: ENOUGH })}</EmptyState> : <OwnPriceList items={items} removable />)}
        </Loaded>
      </Section>
    </div>
  )
}

export function OwnPriceList({ items, removable = false }: { items: OwnPriceDto[]; removable?: boolean }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const remove = useAction((id: number) => api.delete(`/own-prices/${id}`))
  const restore = useAction(({ id: _id, priceGel: _priceGel, ...input }: OwnPriceDto) => api.post<OwnPriceDto[]>('/own-prices', [input satisfies OwnPriceInputDto]))
  return (
    <>
      <RowList>
        {items.map((x) => (
          <li key={x.id} className="flex items-start justify-between gap-4 px-4 py-3 sm:px-5">
            <div className="min-w-0">
              <p className="font-medium break-words">{x.title}</p>
              <p className="text-sm text-muted">
                {[t('own.mark'), t(x.sold ? 'own.paid' : 'own.asked'), f.day(x.seenOn), x.place, x.city && f.place(x.city)].filter(Boolean).join(', ')}
              </p>
              <Meta items={[...detailFacts(x.attributes, domain.category(domain.node(x.categoryCode)?.category ?? ''), t, f), x.areaM2 !== null && f.area(x.areaM2)]} />
              {removable && (
                <Button kind="danger" className="-ml-2" busy={remove.isPending} onClick={() => remove.mutate(x.id, { onSuccess: () => toast({ text: t('own.removed'), actions: [{ label: t('common.undo'), run: () => restore.mutate(x) }] }) })}>
                  {t('common.delete')}
                  <span className="sr-only">: {x.title}</span>
                </Button>
              )}
            </div>
            <div className="text-right whitespace-nowrap">
              <p className="font-semibold">{f.gel(x.priceGel)}</p>
              {x.currency !== 'GEL' && <p className="text-sm text-muted">{f.money(x.price, x.currency)}</p>}
            </div>
          </li>
        ))}
      </RowList>
      <ActionError error={remove.error ?? restore.error} />
    </>
  )
}

function AddPrice({ node, category, initial, back }: { node: CategoryNodeDto; category: CategoryDto; initial: ItemDraft; back?: string }) {
  const { t } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const [draft, setDraft] = useState(initial)
  const [sold, setSold] = useState(false)
  const [seenOn, setSeenOn] = useState(today())
  const [place, setPlace] = useState('')
  const [tried, setTried] = useState(false)
  const [saved, setSaved] = useState(0)
  const form = useRef<HTMLFormElement>(null)
  const save = useAction((input: OwnPriceInputDto) => api.post<OwnPriceDto[]>('/own-prices', [input]))
  // On to the first field that the next one needs.
  useEffect(() => {
    if (saved > 0) [...form.current!.querySelectorAll('input')].find((x) => !x.validity.valid)?.focus()
  }, [saved])

  return (
    <Card>
      <form
        ref={form}
        className="space-y-6"
        onSubmit={(e) => {
          e.preventDefault()
          setTried(true)
          if (needsQuantity(node, domain.nodes) && draft.attributes.quantity === null) return
          save.mutate(
            { ...draft, title: node.category === 'general' ? draft.title.trim() : domain.queryName(toQuery(draft, category), node).name, price: draft.price!, sold, seenOn, place: place.trim() || null },
            {
              onSuccess: () => {
                toast({ text: t('own.added') })
                setTried(false)
                setDraft(nextOfKind(draft))
                setSaved(saved + 1)
              },
            },
          )
        }}
      >
        {/* New fields after every save: an empty one is not a mistake before the next try. */}
        <ItemFields
          key={saved}
          node={node}
          category={category}
          draft={draft}
          onChange={setDraft}
          showMissing={tried}
          priceLabel={t('own.price')}
          hint={t(node.category === 'cars' ? 'own.alike.cars' : node.category === 'real_estate' ? 'own.alike.real_estate' : 'own.alike.goods')}
        />
        <div className="grid gap-5 sm:grid-cols-3">
          <div>
            <p className="mb-1 text-sm font-medium">{t('own.what')}</p>
            <Segmented
              label={t('own.what')}
              value={sold ? 'paid' : 'asked'}
              onChange={(value) => setSold(value === 'paid')}
              options={[
                { value: 'asked', label: t('own.asked') },
                { value: 'paid', label: t('own.paid') },
              ]}
            />
          </div>
          <TextField label={t('own.seenOn')} type="date" value={seenOn} onChange={setSeenOn} max={today()} required />
          <TextField label={t('own.place')} placeholder={t('own.placeExample')} value={place} onChange={setPlace} />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button kind="primary" type="submit" busy={save.isPending}>
            {t('own.save')}
          </Button>
          {back && <ButtonLink to={back}>{t('own.back')}</ButtonLink>}
          <ActionError error={save.error} />
        </div>
      </form>
    </Card>
  )
}
