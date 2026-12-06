import { useState } from 'react'
import { useLocation } from 'react-router'
import { useSaveShopSettings, useShopSettings } from '../api/hooks'
import type { ShopSettings } from '../api/types'
import { useI18n } from '../i18n'
import { TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, Dialog } from './ui'

const MOST = 30
const MAX_NAME = 100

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
  return saved ? (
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

function SaveDialog({ settings, path, proposed, onClose }: { settings: ShopSettings; path: string; proposed: string; onClose: () => void }) {
  const { t } = useI18n()
  const toast = useToast()
  const [name, setName] = useState(() => proposed.replace(/\s/g, ' ').slice(0, MAX_NAME)) // with spaces as a person types them
  const save = useSaveShopSettings()
  const wanted = name.trim()
  const error = settings.savedSearches.some((x) => x.name.toLowerCase() === wanted.toLowerCase()) ? t('saved.sameName') : wanted.length > MAX_NAME ? t('saved.longName', { max: MAX_NAME }) : undefined
  const tooMany = settings.savedSearches.length >= MOST
  return (
    <Dialog title={t('saved.save')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          if (!wanted || error || tooMany) return
          save.mutate(
            (now) => ({ savedSearches: [...now.savedSearches, { name: wanted, path }] }),
            {
              onSuccess: () => {
                toast({ text: t('saved.done') })
                onClose()
              },
            },
          )
        }}
      >
        <TextField label={t('saved.name')} hint={t('saved.hint')} value={name} onChange={setName} error={error} required />
        {tooMany && <p className="text-sm text-bad">{t('saved.tooMany', { n: MOST })}</p>}
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" kind="primary" busy={save.isPending} disabled={tooMany}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
