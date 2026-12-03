import type { ReactNode } from 'react'
import { useI18n } from '../i18n'
import { rulerPositions } from '../lib/listing'

/**
 * The price scale: the blue band is what similar ones ask, the dark dot is this one. The blue line is the most to pay.
 * It is the same picture everywhere, and the same numbers always stand next to it in words.
 */
export interface ScaleValues {
  low?: number | null
  high?: number | null
  asking?: number | null
  max?: number | null
}

export function PriceScale({ values, large = false }: { values: ScaleValues; large?: boolean }) {
  const at = rulerPositions<keyof ScaleValues>(values)
  if (at.low === undefined || at.high === undefined) return null
  return (
    <span aria-hidden="true" className={`relative block ${large ? 'h-8' : 'h-4 w-full max-w-56'}`}>
      <span className="absolute inset-x-0 top-1/2 h-1 -translate-y-1/2 rounded-full bg-line" />
      <span
        className={`absolute top-1/2 -translate-y-1/2 rounded-full bg-series/45 ${large ? 'h-4' : 'h-2.5'}`}
        style={{ left: `${at.low}%`, width: `${Math.max(1, at.high - at.low)}%` }}
      />
      {at.max !== undefined && (
        <span className={`absolute top-1/2 w-[3px] -translate-1/2 rounded-full bg-series ring-2 ring-surface ${large ? 'h-7' : 'h-4'}`} style={{ left: `${at.max}%` }} />
      )}
      {at.asking !== undefined && (
        <span className={`absolute top-1/2 -translate-1/2 rounded-full bg-ink ring-2 ring-surface ${large ? 'size-4' : 'size-2.5'}`} style={{ left: `${at.asking}%` }} />
      )}
    </span>
  )
}

type Mark = 'band' | 'asking' | 'max'

const shape: Record<Mark, string> = { band: 'h-2.5 w-4 rounded-full bg-series/45', asking: 'size-2.5 rounded-full bg-ink', max: 'h-4 w-[3px] rounded-full bg-series' }

export const MarkSwatch = ({ mark }: { mark: Mark }) => (
  <span aria-hidden="true" className="inline-grid h-4 w-4 shrink-0 place-items-center align-[-2px]">
    <span className={shape[mark]} />
  </span>
)

/** Said once above a list, not in every row. */
export function ScaleLegend() {
  const { t } = useI18n()
  return (
    <p className="flex flex-wrap gap-x-4 gap-y-0.5 pb-2 text-sm text-muted">
      {(['band', 'asking', 'max'] as const).map((mark) => (
        <span key={mark} className="inline-flex items-center gap-1.5">
          <MarkSwatch mark={mark} />
          {t(`scale.${mark}`)}
        </span>
      ))}
    </p>
  )
}

/** Amounts with their name, and with the mark that stands for them on the scale. */
export function PriceFacts({ items }: { items: { label: string; value: ReactNode; mark?: Mark; note?: ReactNode }[] }) {
  return (
    <dl className="grid grid-cols-2 gap-x-6 gap-y-4 sm:grid-cols-4">
      {items.map((item) => (
        <div key={item.label} className="min-w-0">
          <dt className="flex items-center gap-1.5 text-sm text-muted">
            {item.mark && <MarkSwatch mark={item.mark} />}
            {item.label}
          </dt>
          <dd className="mt-0.5 text-xl font-semibold">{item.value}</dd>
          {item.note && <dd className="text-sm text-muted">{item.note}</dd>}
        </div>
      ))}
    </dl>
  )
}
