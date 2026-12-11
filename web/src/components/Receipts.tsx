import { useId, useState } from 'react'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { ReceiptDto } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, buttonClass, ConfirmDialog, linkClass } from './ui'

const MAX_BYTES = 10 * 1024 * 1024
export const RECEIPT_TYPES = '.pdf,.jpg,.jpeg,.png'

/**
 * The receipts of one purchase or one cost (docs/PLAN_0.13.md, section 8.1): his own papers, kept on this PC and in its backups, never read, never sent.
 * Open downloads the file (the server sends it only as an attachment); Remove asks first.
 */
export function Receipts({ owner, name, receipts }: { owner: { flipId: number } | { entryId: number }; name: string; receipts: ReceiptDto[] }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const hint = useId()
  const [tooBig, setTooBig] = useState(false)
  const [removing, setRemoving] = useState<ReceiptDto | null>(null)
  const add = useAction((file: File) => api.upload<ReceiptDto>('/receipts', Object.fromEntries(Object.entries(owner).map(([k, v]) => [k, String(v)])), file))
  const remove = useAction((id: number) => api.delete(`/receipts/${id}`))
  const size = (bytes: number) => (bytes < 1024 * 1024 ? t('receipts.kb', { n: f.num(Math.max(1, Math.round(bytes / 1024))) }) : t('receipts.mb', { n: f.num(bytes / 1024 / 1024, 1) }))

  return (
    <div className="space-y-2 text-sm">
      {receipts.length > 0 && (
        <ul aria-label={t('receipts.title')} className="space-y-1.5">
          {receipts.map((x) => (
            <li key={x.id} className="flex flex-wrap items-center gap-x-3 gap-y-1">
              <Icon name="receipt" className="size-4 shrink-0 text-muted" />
              <span className="min-w-0 font-medium break-all">{x.fileName}</span>
              <span className="text-muted tabular-nums">{t('receipts.line', { size: size(x.sizeBytes), day: f.dayNear(today(Date.parse(x.addedAt))) })}</span>
              <a href={`/api/receipts/${x.id}`} download={x.fileName} className={`inline-flex min-h-6 items-center ${linkClass}`} aria-label={t('receipts.openLabel', { name: x.fileName })}>
                {t('receipts.open')}
              </a>
              <button type="button" className={`inline-flex min-h-6 items-center ${linkClass}`} aria-label={t('receipts.removeLabel', { name: x.fileName })} onClick={() => setRemoving(x)}>
                {t('receipts.remove')}
              </button>
            </li>
          ))}
        </ul>
      )}
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
        {/* A real file input under a button look, so the keyboard and screen readers reach the browser's own chooser. */}
        <label className={`${buttonClass('plain')} relative cursor-pointer has-focus-visible:outline-3 has-focus-visible:outline-offset-2 has-focus-visible:outline-series ${add.isPending ? 'opacity-50' : ''}`}>
          <Icon name="plus" className="size-4" />
          {t('receipts.add')}
          <input
            type="file"
            accept={RECEIPT_TYPES}
            aria-label={t('receipts.addFor', { name })}
            aria-describedby={hint}
            disabled={add.isPending}
            className="sr-only"
            onChange={(e) => {
              const file = e.target.files?.[0]
              e.target.value = ''
              if (!file) return
              setTooBig(file.size > MAX_BYTES)
              if (file.size > MAX_BYTES) return
              add.mutate(file, { onSuccess: () => toast({ text: t('receipts.added') }) })
            }}
          />
        </label>
        {/* Beside the button, so a row of a list stays short. */}
        <span id={hint} className="text-muted">
          {t('receipts.hint')}
        </span>
        {tooBig ? <p className="w-full text-bad">{t('receipts.tooBig')}</p> : <ActionError error={add.error} />}
      </div>
      {removing && (
        <ConfirmDialog
          title={t('receipts.removeTitle')}
          text={t('receipts.removeText', { name: removing.fileName })}
          confirm={t('receipts.remove')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() =>
            remove.mutate(removing.id, {
              onSuccess: () => {
                setRemoving(null)
                toast({ text: t('receipts.removed') })
              },
            })
          }
          onClose={() => setRemoving(null)}
        />
      )}
    </div>
  )
}
