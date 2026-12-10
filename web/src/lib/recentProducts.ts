/** The products opened lately in this browser, the last one first: ids only, so a renamed product shows its new name (docs/PLAN_0.12.md, section 8.1). */
const KEY = 'recent:products'
const MOST = 10

export function recentProducts(): number[] {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(KEY) ?? '[]')
    return Array.isArray(saved) ? saved.filter((x): x is number => Number.isInteger(x) && x > 0).slice(0, MOST) : []
  } catch {
    return []
  }
}

export function rememberProduct(id: number) {
  localStorage.setItem(KEY, JSON.stringify([id, ...recentProducts().filter((x) => x !== id)].slice(0, MOST)))
}
