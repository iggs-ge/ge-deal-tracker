import { useState } from 'react'

const MOST = 8
const keyOf = (field: string) => `recent:${field}`

function read(field: string): string[] {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(keyOf(field)) ?? '[]')
    return Array.isArray(saved) ? saved.filter((x) => typeof x === 'string') : []
  } catch {
    return []
  }
}

/** What the customer typed into this field before, the last one first. It stays in this browser. */
export function useRecent(field: string) {
  const [values, setValues] = useState(() => read(field))
  const save = (next: string[]) => {
    setValues(next)
    localStorage.setItem(keyOf(field), JSON.stringify(next))
  }
  return {
    values,
    add(value: string) {
      const text = value.trim()
      if (text) save([text, ...read(field).filter((x) => x.toLowerCase() !== text.toLowerCase())].slice(0, MOST))
    },
    clear: () => save([]),
  }
}
