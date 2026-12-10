/** The five series colours of DESIGN.md, always in this order. Checked for colour blindness next to each other, in light and dark. */
export const SERIES = ['var(--color-series)', 'var(--color-series2)', 'var(--color-series3)', 'var(--color-series4)', 'var(--color-series5)'] as const

/**
 * The colour of one thing in a chart (a shop, a product), from its place among all the keys of the chart's data in order of first appearance,
 * never from the index of the visible line: a shop keeps its colour when a filter hides another one (DESIGN.md, The Fixed Order Rule). There is
 * no sixth colour: from the sixth on a thing is grey, and stands in the table.
 */
export function seriesColour<K>(key: K, keys: readonly K[]): string {
  const at = keys.indexOf(key)
  return at >= 0 && at < SERIES.length ? SERIES[at] : 'var(--color-edge)'
}

/**
 * The colour places of things chosen for a chart, for seriesColour: those still chosen keep their place, a newly chosen one takes the first
 * free place. Null: a free place.
 */
export function keepPlaces<K>(places: readonly (K | null)[], chosen: readonly K[]): (K | null)[] {
  const next: (K | null)[] = places.map((x) => (x !== null && chosen.includes(x) ? x : null))
  for (const key of chosen.filter((x) => !next.includes(x))) {
    const free = next.indexOf(null)
    if (free >= 0) next[free] = key
    else next.push(key)
  }
  return next
}
