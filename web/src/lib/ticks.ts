/** Round axis values (1, 2 or 5 times a power of ten) that cover the given range. */
export function niceTicks(low: number, high: number, count = 4): number[] {
  const rough = (high - low || Math.abs(high) * 0.1 || 1) / count
  const power = 10 ** Math.floor(Math.log10(rough))
  const step = [1, 2, 5, 10].map((n) => n * power).find((s) => s >= rough)!
  const first = Math.floor(low / step)
  const last = Math.max(first + 1, Math.ceil(high / step))
  return Array.from({ length: last - first + 1 }, (_, i) => Number(((first + i) * step).toPrecision(12)))
}
