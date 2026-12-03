import { useState } from 'react'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { CategoryDto, CategoryNodeDto, DealCheckDto, DealCheckInputDto } from '../api/types'
import { useI18n } from '../i18n'
import { needsQuantity, toQuery, type ItemDraft } from '../lib/item'
import { isWebUrl } from '../lib/listing'
import { useDomain } from './domain'
import { TextField } from './forms'
import { ItemFields } from './ItemForm'
import { ActionError, Button, Card } from './ui'

/** Something the customer found themselves, on any site or on the street. */
export function CheckForm({
  node,
  category,
  initial,
  url: initialUrl = '',
  existing,
  onDone,
  onCancel,
}: {
  node: CategoryNodeDto
  category: CategoryDto
  initial: ItemDraft
  url?: string
  existing?: DealCheckDto
  onDone: (check: DealCheckDto) => void
  onCancel?: () => void
}) {
  const { t } = useI18n()
  const domain = useDomain()
  const [draft, setDraft] = useState(initial)
  const [url, setUrl] = useState(existing?.input.url ?? initialUrl)
  const [vin, setVin] = useState(existing?.input.vin ?? '')
  const [tried, setTried] = useState(false)
  const save = useAction((input: DealCheckInputDto) => (existing ? api.put<DealCheckDto>(`/deal-checks/${existing.id}`, input) : api.post<DealCheckDto>('/deal-checks', input)))
  const wrongUrl = url.trim() !== '' && !isWebUrl(url.trim())

  return (
    <Card>
      <form
        className="space-y-6"
        onSubmit={(e) => {
          e.preventDefault()
          setTried(true)
          if (wrongUrl || (needsQuantity(node, domain.nodes) && draft.attributes.quantity === null)) return
          // Only goods have a title of their own. Everything else is named by its fields.
          const title = node.category === 'general' ? draft.title.trim() : domain.queryName(toQuery(draft, category), node).name
          save.mutate({ ...draft, title, price: draft.price!, url: url.trim() || null, vin: vin.trim() || null, costs: existing?.input.costs ?? null }, { onSuccess: onDone })
        }}
      >
        <ItemFields node={node} category={category} draft={draft} onChange={setDraft} showMissing={tried} priceLabel={t('plan.asking')} />
        <div className="grid gap-5 border-t border-line pt-5 sm:grid-cols-2">
          <TextField label={t('check.url')} hint={t('check.urlHint')} value={url} onChange={setUrl} error={wrongUrl && tried ? t('check.urlWrong') : undefined} />
          {node.category === 'cars' && <TextField label={t('check.vin')} hint={t('check.vinHint')} value={vin} onChange={setVin} />}
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button kind="primary" type="submit" busy={save.isPending}>
            {t('nav.check')}
          </Button>
          {onCancel && <Button onClick={onCancel}>{t('common.cancel')}</Button>}
          <ActionError error={save.error} />
        </div>
      </form>
    </Card>
  )
}
