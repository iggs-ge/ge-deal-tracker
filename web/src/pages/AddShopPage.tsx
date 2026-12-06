import { useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useLook } from '../api/hooks'
import type { LookDto, LookSaveDto, RulesAnswer, ShopCodeKind, ShopRowCondition } from '../api/types'
import { SelectField, TextField } from '../components/forms'
import { KindsPicker } from '../components/ShopKinds'
import { ActionError, BackLink, Button, Card, ExternalLink, Loaded, Notice, Page, Skeleton } from '../components/ui'
import { useI18n } from '../i18n'

const CODES: ShopCodeKind[] = ['own', 'maker', 'barcode', 'isbn']
const CONDITIONS: Extract<ShopRowCondition, 'new' | 'used' | 'notSaid'>[] = ['new', 'used', 'notSaid']

/**
 * A shop that is not in the list: the app reads its robots.txt, start page and rules, and then waits. Goods are asked only after the customer
 * said what the rules allow. Six requests for everything.
 */
export function AddShopPage() {
  const { t } = useI18n()
  const [params, setParams] = useSearchParams()
  const code = params.get('look')
  const look = useLook(code)
  return (
    <>
      <BackLink to="/settings/sites">{t('nav.sites')}</BackLink>
      <Page title={t('look.add')} lead={t('look.lead')}>
        {code ? <Loaded query={look}>{(data) => <Look look={data} onAgain={() => setParams({}, { replace: true })} />}</Loaded> : <Start onLook={(next) => setParams({ look: next }, { replace: true })} />}
      </Page>
    </>
  )
}

function Start({ onLook }: { onLook: (code: string) => void }) {
  const { t } = useI18n()
  const [address, setAddress] = useState('')
  const start = useAction((value: string) => api.post<LookDto>('/sources/looks', { address: value }))
  return (
    <Card className="max-w-2xl space-y-4">
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (address.trim()) start.mutate(address.trim(), { onSuccess: (look) => onLook(look.code) })
        }}
      >
        <TextField label={t('look.address')} hint={t('look.addressHint')} value={address} onChange={setAddress} placeholder="https://" required />
        <Button type="submit" kind="primary" busy={start.isPending}>
          {t('look.start')}
        </Button>
        <ActionError error={start.error} />
      </form>
      <p className="text-sm text-muted">{t('look.never')}</p>
    </Card>
  )
}

function Look({ look, onAgain }: { look: LookDto; onAgain: () => void }) {
  const { t } = useI18n()
  const host = look.baseUrl.replace(/^https?:\/\//, '').replace(/\/$/, '')
  return (
    <div className="max-w-3xl space-y-5">
      <p className="text-sm text-muted">{t('look.requests', { host, asked: look.asked, most: look.most })}</p>
      {(look.step === 'begun' || look.step === 'goods') && (
        <div className="space-y-3">
          <p>{t(look.step === 'begun' ? 'look.readingRules' : 'look.readingGoods', { host })}</p>
          <Skeleton rows={1} />
        </div>
      )}
      {look.step === 'rules' && <Rules look={look} host={host} />}
      {look.step === 'ready' && <Ready look={look} />}
      {(look.step === 'refused' || look.step === 'byHand' || look.step === 'failed') && (
        <Notice tone={look.step === 'failed' ? 'bad' : 'warn'} title={t(`look.step.${look.step}`, { host })}>
          {look.problem && <p>{look.problem}</p>}
          <p className="mt-1">{t(look.step === 'byHand' ? 'look.byHandText' : look.step === 'refused' ? 'look.refusedText' : 'look.failedText')}</p>
          <Button className="mt-3 bg-surface" onClick={onAgain}>
            {t('look.another')}
          </Button>
        </Notice>
      )}
    </div>
  )
}

/** The customer reads the rules, the app does not decide. What it found about programs stands here as it was written. */
function Rules({ look, host }: { look: LookDto; host: string }) {
  const { t } = useI18n()
  const answer = useAction((value: RulesAnswer) => api.post<LookDto>(`/sources/looks/${encodeURIComponent(look.code)}/rules`, { answer: value }))
  return (
    <Card className="space-y-4">
      <h2 className="text-lg font-semibold">{t('look.rulesTitle', { host })}</h2>
      <p>{t('look.rulesText')}</p>
      <p className="flex flex-wrap gap-x-5 gap-y-1">
        {look.rulesUrl ? <ExternalLink href={look.rulesUrl}>{t('sites.rules.open')}</ExternalLink> : <span className="text-muted">{t('look.noRules')}</span>}
        {look.links.filter((x) => x !== look.rulesUrl).map((x) => (
          <ExternalLink key={x} href={x}>
            {x.replace(/^https?:\/\/[^/]+/, '') || '/'}
          </ExternalLink>
        ))}
      </p>
      {look.sentences.length > 0 && (
        <div className="space-y-2">
          <p className="text-sm font-medium">{t('look.sentences')}</p>
          <ul className="space-y-1.5 text-sm">
            {look.sentences.map((x) => (
              <li key={x} className="rounded-xl bg-well px-3 py-2">
                {x}
              </li>
            ))}
          </ul>
        </div>
      )}
      <div className="flex flex-wrap gap-2 border-t border-line pt-4">
        <Button kind="primary" busy={answer.isPending} onClick={() => answer.mutate('read')}>
          {t('sites.rules.read')}
        </Button>
        <Button busy={answer.isPending} onClick={() => answer.mutate('forbidden')}>
          {t('sites.rules.forbidden')}
        </Button>
        <Button kind="plain" busy={answer.isPending} onClick={() => answer.mutate('notSure')}>
          {t('sites.rules.notSure')}
        </Button>
      </div>
      {look.answer === 'notSure' && <p className="text-sm text-muted">{t('look.notSureText')}</p>}
      <ActionError error={answer.error} />
    </Card>
  )
}

function Ready({ look }: { look: LookDto }) {
  const { t, f } = useI18n()
  const navigate = useNavigate()
  const [sells, setSells] = useState<string[]>([])
  const [codes, setCodes] = useState<ShopCodeKind>('own')
  const [condition, setCondition] = useState<LookSaveDto['condition']>('new')
  const save = useAction((input: LookSaveDto) => api.post(`/sources/looks/${encodeURIComponent(look.code)}/save`, input))
  return (
    <div className="space-y-5">
      <Card className="space-y-3">
        <h2 className="text-lg font-semibold">{t('look.found', { system: look.system ?? '?', goods: look.goods === null ? '?' : f.num(look.goods) })}</h2>
        <p className="text-sm text-muted">{t('look.compare')}</p>
        <ul className="divide-y divide-line text-sm">
          {look.preview.map((x, i) => (
            <li key={`${x.title}-${i}`} className="flex justify-between gap-4 py-2">
              <span className="min-w-0 break-words">{x.title}</span>
              <span className="text-right whitespace-nowrap tabular-nums">
                {x.from && <span className="text-muted">{t('shop.from')} </span>}
                {x.currency === 'GEL' ? f.price(x.price) : `${f.num(x.price, 2)} ${x.currency}`}
                {x.oldPrice !== null && <span className="block text-muted">{t('look.old', { price: f.price(x.oldPrice) })}</span>}
              </span>
            </li>
          ))}
        </ul>
      </Card>
      <Card>
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            save.mutate({ sells, codes, condition }, { onSuccess: () => void navigate(`/settings/sites?site=${encodeURIComponent(look.baseUrl.replace(/^https?:\/\//, ''))}`) })
          }}
        >
          <KindsPicker label={t('look.sells')} hint={t('look.sellsHint')} values={sells} onChange={setSells} />
          <div className="grid gap-4 sm:grid-cols-2">
            <SelectField label={t('look.codes')} value={codes} onChange={setCodes} options={CODES.map((x) => ({ value: x, label: t(`look.codes.${x}`) }))} />
            <SelectField label={t('look.condition')} value={condition} onChange={setCondition} options={CONDITIONS.map((x) => ({ value: x, label: t(`look.condition.${x}`) }))} />
          </div>
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t('look.save')}
          </Button>
          <ActionError error={save.error} />
        </form>
      </Card>
    </div>
  )
}
