import type { ShopPointDto } from '../api/types'
import { daysSince } from '../lib/shops'

const HEIGHT = 40
const EDGE = 5

/** A small picture of a price: it stays until it changes. The numbers stand beside it as text, so nobody has to read it. `mark`: a day to show with a thin line. */
export function StepLine({ points, mark }: { points: ShopPointDto[]; mark?: string }) {
  const days = daysSince(points[0].day, points.at(-1)!.day)
  if (points.length < 2 || days === 0) return null
  const prices = points.map((p) => p.price)
  const [low, high] = [Math.min(...prices), Math.max(...prices)]
  const x = (p: ShopPointDto) => (daysSince(points[0].day, p.day) / days) * 100
  const y = (p: ShopPointDto) => (high === low ? HEIGHT / 2 : EDGE + ((high - p.price) / (high - low)) * (HEIGHT - 2 * EDGE))
  const last = points.at(-1)!
  const marked = mark && mark > points[0].day && mark <= last.day ? x({ day: mark, price: low }) : null
  return (
    <div aria-hidden="true" className="relative mr-1.5">
      <svg viewBox={`0 0 100 ${HEIGHT}`} preserveAspectRatio="none" className="block h-10 w-full overflow-visible">
        {marked !== null && <line x1={marked} x2={marked} y1={0} y2={HEIGHT} stroke="var(--color-muted)" strokeWidth="1" strokeDasharray="2 2" vectorEffect="non-scaling-stroke" />}
        <path
          d={points.map((p, i) => (i === 0 ? `M${x(p)} ${y(p)}` : `H${x(p)}V${y(p)}`)).join('')}
          fill="none"
          stroke="var(--color-series)"
          strokeWidth="2"
          strokeLinejoin="round"
          strokeLinecap="round"
          vectorEffect="non-scaling-stroke"
        />
      </svg>
      <span className="absolute right-0 size-2.5 translate-x-1/2 -translate-y-1/2 rounded-full bg-series ring-2 ring-surface" style={{ top: y(last) }} />
    </div>
  )
}
