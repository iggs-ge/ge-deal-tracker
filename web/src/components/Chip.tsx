import { useI18n } from '../i18n'
import { Icon } from './icons'

/** A filter in use, with the button that removes it. */
export function Chip({ text, onRemove }: { text: string; onRemove: () => void }) {
  const { t } = useI18n()
  return (
    <span className="inline-flex max-w-full items-center gap-1.5 rounded-full bg-surface py-1 pr-1.5 pl-3.5 text-sm shadow-card">
      <span className="truncate">{text}</span>
      <button
        type="button"
        aria-label={t('form.removeValue', { value: text })}
        onClick={onRemove}
        className="grid size-6 shrink-0 place-items-center rounded-full text-muted hover:bg-well hover:text-ink"
      >
        <Icon name="close" className="size-3.5" />
      </button>
    </span>
  )
}
