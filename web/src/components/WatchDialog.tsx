import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useSources, useStatus, useTelegram } from '../api/hooks'
import type { CategoryNodeDto, CategorySiteDto, FocusTargetDto, FollowInputDto, ProductQuery } from '../api/types'
import { useI18n } from '../i18n'
import { canRead, isStopped, SaveLink, useDomain } from './domain'
import { SelectField, Switch, TextField } from './forms'
import { useToast } from './toast'
import { ActionError, Button, Dialog, linkClass, Notice } from './ui'
import { useWider } from './Wider'

export const REFRESH_CHOICES = [15, 30, 60, 120, 240, 480, 720, 1440]

/** Flats and goods are never proven by their data alone, so for them the cheap ones to check are reported too. */
export const reportsCheckFirst = (category: string) => category === 'real_estate' || category === 'general'

/** Without a connection nothing can be sent. The choice is kept for the day when there is one. */
export function TelegramSwitch({ checked, onChange }: { checked: boolean; onChange: (checked: boolean) => void }) {
  const { t } = useI18n()
  return useStatus().data?.telegramConnected === false ? <NoTelegram /> : <Switch showLabel checked={checked} onChange={onChange} label={t('watch.telegram')} />
}

export function NoTelegram() {
  const { t } = useI18n()
  return (
    <p className="text-sm text-muted">
      <span>{t('watch.noTelegram')}</span>{' '}
      <Link to="/settings#phone" className={linkClass}>
        {t('watch.connect')}
      </Link>
    </p>
  )
}

/** Whether a price drop of My list or a saved search reaches the phone: said before saving, so nobody waits for a message that never comes. */
export function PhoneLine() {
  const { t } = useI18n()
  const telegram = useTelegram().data
  if (!telegram) return null
  if (!telegram.tokenSet || !telegram.chatLinked) return <NoTelegram />
  if (telegram.kinds.includes('drops')) return <p className="text-sm text-muted">{t('phone.line.sent')}</p>
  return (
    <p className="text-sm text-muted">
      <span>{t('phone.line.off')}</span>{' '}
      <Link to="/settings#phone" className={linkClass}>
        {t('phone.line.switch')}
      </Link>
    </p>
  )
}

/** "Watch this": says before the click how often the app looks and what it reports. */
export function WatchDialog({ query, node, sites, onClose }: { query: ProductQuery; node: CategoryNodeDto; sites: CategorySiteDto[]; onClose: () => void }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const sources = useSources().data
  const toast = useToast()
  const [name, setName] = useState(() => domain.fullName(query, node))
  const [refreshMinutes, setRefreshMinutes] = useState(60)
  const [alerts, setAlerts] = useState(true)
  const follow = useAction((input: FollowInputDto) => api.post<FocusTargetDto>('/follows', input))
  const read = sites.filter((s) => canRead([s]))
  const notRead = sites.filter((s) => !canRead([s]))
  const wider = useWider(query, sites)

  return (
    <Dialog title={t('watch.title')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          follow.mutate(
            { query, name: name.trim(), refreshMinutes, alerts },
            {
              onSuccess: () => {
                toast({ text: t('watch.done') })
                onClose()
              },
            },
          )
        }}
      >
        <p>{t(reportsCheckFirst(node.category) ? 'watch.reportsBoth' : 'watch.reportsGood')}</p>
        <TextField label={t('watch.name')} value={name} onChange={setName} required />
        <SelectField
          label={t('watch.often')}
          value={String(refreshMinutes)}
          onChange={(value) => setRefreshMinutes(Number(value))}
          options={REFRESH_CHOICES.map((n) => ({ value: String(n), label: f.interval(n) }))}
          hint={read
            .map((s) => ({ name: domain.sourceName(s.sourceCode), pages: sources?.find((x) => x.code === s.sourceCode)?.watchedPagesPerDay }))
            .filter((x) => x.pages !== undefined)
            .map((x) => t('watch.pages', { site: x.name, n: x.pages! }))
            .join(' ')}
        />
        <TelegramSwitch checked={alerts} onChange={setAlerts} />
        {wider && (
          <Notice tone="warn">
            <p>{wider.text}</p>
            <p>{t('wider.watch')}</p>
            <div className="mt-2 flex flex-wrap gap-2">{wider.links}</div>
          </Notice>
        )}
        {!wider && notRead.length > 0 && (
          <Notice tone="warn">
            {t(read.length > 0 ? 'watch.someStopped' : sites.some(isStopped) ? 'watch.allStopped' : 'watch.noCategory', { sites: domain.siteNames(notRead.map((s) => s.sourceCode)) })}{' '}
            <SaveLink sources={notRead.filter(isStopped).map((s) => s.sourceCode)} />
          </Notice>
        )}
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={follow.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button kind="primary" type="submit" busy={follow.isPending}>
            {t('watch.button')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
