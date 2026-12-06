import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { useI18n } from '../i18n'
import { ConfirmDialog } from './ui'

/** Asks before a link or a closed tab takes away what was not saved. The "back" button of the browser cannot be held up here. */
export function LeaveGuard({ changed }: { changed: boolean }) {
  const { t } = useI18n()
  const navigate = useNavigate()
  const [to, setTo] = useState<string | null>(null)
  useEffect(() => {
    if (!changed) return
    const onClick = (e: MouseEvent) => {
      const link = e.target instanceof Element ? e.target.closest('a') : null
      if (!link?.href || link.target || link.origin !== location.origin || link.hash || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey) return
      e.preventDefault()
      e.stopPropagation()
      setTo(link.pathname + link.search)
    }
    const onClose = (e: BeforeUnloadEvent) => e.preventDefault()
    document.addEventListener('click', onClick, true)
    window.addEventListener('beforeunload', onClose)
    return () => {
      document.removeEventListener('click', onClick, true)
      window.removeEventListener('beforeunload', onClose)
    }
  }, [changed])
  return to === null ? null : <ConfirmDialog title={t('leave.title')} text={t('leave.text')} confirm={t('leave.leave')} busy={false} error={null} onConfirm={() => void navigate(to)} onClose={() => setTo(null)} />
}
