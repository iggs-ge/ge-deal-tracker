import { en } from './en'

export type Key = keyof typeof en
export type Params = Record<string, string | number>

/** Fills {name} and picks the plural in {name|day|days}. */
export function translate(key: Key, params: Params = {}) {
  return en[key].replace(/\{(\w+)(?:\|([^|}]*)\|([^}]*))?\}/g, (whole, name: string, one?: string, many?: string) => {
    const value = params[name]
    if (value === undefined) return whole
    if (one !== undefined && many !== undefined) return String(value) === '1' ? one : many
    return String(value)
  })
}
