import { useState } from 'react'
import { Link, useLocation } from 'react-router'
import { api } from '../api/client'
import { useAction, useSaveShopSettings, useShops, useShopSettings, useShopTargets } from '../api/hooks'
import type { ShopSettings, ShopTargetInputDto } from '../api/types'
import { useI18n } from '../i18n'
import { parseSize } from '../lib/shops'
import { lineFor, targetOf, type ListTarget } from '../lib/targetOf'
import { NumberField, SelectField, TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, Dialog, linkClass } from './ui'
import { canSendDrops } from './Phone'
import { PhoneLine } from './WatchDialog'

const MOST = 30
const MAX_NAME = 100
const WHEN = ['never', 'goodPrice', 'each', 'anyFall'] as const
type When = (typeof WHEN)[number]

/** Keeps the address of a list with its filters under a name. */
export function SaveSearch({ name }: { name: string }) {
  const { t } = useI18n()
  const { pathname, search } = useLocation()
  const settings = useShopSettings().data
  const [open, setOpen] = useState(false)
  const params = new URLSearchParams(search)
  params.delete('page')
  const path = `${pathname}${params.size ? `?${params}` : ''}`
  if (!settings) return null
  const saved = settings.savedSearches.find((x) => x.path === path)
  // The dialog stays until it is closed: saving the search reads the settings again, and the dialog still has to say how it went.
  return saved && !open ? (
    <span className="inline-flex min-h-9 items-center gap-1 text-sm text-muted">
      <Icon name="check" className="size-4" />
      {t('saved.as', { name: saved.name })}
    </span>
  ) : (
    <>
      <Button onClick={() => setOpen(true)}>{t('saved.save')}</Button>
      {open && <SaveDialog settings={settings} path={path} proposed={name} onClose={() => setOpen(false)} />}
    </>
  )
}

/**
 * One dialog "Save search" (docs/PLAN_0.12.md, section 6, finding 13). Where the search is one a tracked line can hold, "Tell me when" is in it, and
 * saving makes that line too, as Track this kind does; otherwise it says why there is no message and saves the search alone. When that line is already
 * on the list, it says so and makes no second one.
 */
function SaveDialog({ settings, path, proposed, onClose }: { settings: ShopSettings; path: string; proposed: string; onClose: () => void }) {
  const { t } = useI18n()
  const toast = useToast()
  const [name, setName] = useState(() => proposed.replace(/\s/g, ' ').slice(0, MAX_NAME)) // with spaces as a person types them
  // As Tell me when of 0.11: a message at each new lowest price, unless the owner chooses another (task test of 0.12, task 9).
  const [when, setWhen] = useState<When>('anyFall')
  const [amount, setAmount] = useState<number | null>(null)
  const save = useSaveShopSettings()
  const target = targetOf(path)
  const kinds = useShops().data?.kinds
  const track = useAction((input: ShopTargetInputDto) => api.post('/shops/targets', input))
  const sized = kinds?.find((x) => x.code === target?.kindCode)?.sized ?? null
  const targets = useShopTargets().data
  const known = target && kinds ? lineFor(targets, lineOf(target, sized, 'anyFall', null)) : undefined
  const line = target && !known && when !== 'never' && kinds ? lineOf(target, sized, when, amount) : null
  const wanted = name.trim()
  const error = settings.savedSearches.some((x) => x.name.toLowerCase() === wanted.toLowerCase()) ? t('saved.sameName') : wanted.length > MAX_NAME ? t('saved.longName', { max: MAX_NAME }) : undefined
  const tooMany = settings.savedSearches.length >= MOST
  return (
    <Dialog title={t('saved.save')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          if (!wanted || error || tooMany || (when === 'each' && (amount === null || amount <= 0))) return
          // The tracked line first: if it cannot be made, nothing is saved and the dialog says why. Made once, it is not made again on a second try.
          const keep = () =>
            save.mutate((now) => ({ savedSearches: [...now.savedSearches, { name: wanted, path }] }), {
              onSuccess: () => {
                toast({ text: t(line ? 'saved.doneTracked' : 'saved.done') })
                onClose()
              },
            })
          if (line && !track.isSuccess) track.mutate(line, { onSuccess: keep })
          else keep()
        }}
      >
        <TextField label={t('saved.name')} hint={t('saved.hint')} value={name} onChange={setName} error={error} required />
        {tooMany && <p className="text-sm text-bad">{t('saved.tooMany', { n: MOST })}</p>}
        {known ? (
          <p className="text-sm text-muted">
            {t('saved.tracked')}{' '}
            <Link to="/my-list" className={linkClass}>
              {t('tellMe.already')}
            </Link>
          </p>
        ) : target ? (
          <div className="space-y-3">
            <SelectField label={t('tellMe.title')} value={when} onChange={setWhen} options={WHEN.map((x) => ({ value: x, label: t(`saved.when.${x}`) }))} />
            {when === 'each' && (
              <div className="w-44">
                <NumberField label={t('tellMe.amount')} value={amount} onChange={setAmount} min={0.05} max={1_000_000} unit="₾" required />
              </div>
            )}
          </div>
        ) : (
          <p className="text-sm text-muted">{t('saved.noMessages')}</p>
        )}
        {(known || line || canSendDrops(path)) && <PhoneLine />}
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error ?? track.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" kind="primary" busy={save.isPending || track.isPending} disabled={tooMany}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** The tracked line of a list, as Track this kind makes it: a sized kind keeps the name of its size, another one its amount. */
function lineOf(target: ListTarget, sized: string | null, when: Exclude<When, 'never'>, amount: number | null): ShopTargetInputDto {
  const measured = target.size !== null && !sized ? parseSize(target.size) : null
  return {
    productId: null,
    kindCode: target.kindCode,
    brand: target.brand,
    sizeAmount: measured?.sizeAmount ?? null,
    sizeUnit: measured?.sizeUnit ?? null,
    sizeName: sized ? target.size : null,
    forWhom: sized ? target.forWhom : null,
    shopCode: target.shopCode,
    goodPrice: when === 'goodPrice',
    amount: when === 'each' ? amount : null,
    perUnit: false,
    active: true,
    anyFall: when === 'anyFall',
  }
}
