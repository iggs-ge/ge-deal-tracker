import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'

/** Filters live in the address, so back, reload and bookmarks keep them. Empty values are removed. */
export function useFilterParams() {
  const [params, setParams] = useSearchParams()
  return {
    get: (key: string) => params.get(key) ?? '',
    set(changes: Record<string, string>) {
      setParams(
        (previous) => {
          const next = new URLSearchParams(previous)
          // Any filter change starts again at page 1.
          next.delete('page')
          for (const [key, value] of Object.entries(changes)) {
            if (value) next.set(key, value)
            else next.delete(key)
          }
          return next
        },
        { replace: true },
      )
    },
  }
}

/** A text field bound to an address value: typing stays immediate, the address follows after a short pause. */
export function useDraft<T extends string | number | null>(value: T, commit: (value: T) => void): [T, (value: T) => void] {
  const [draft, setDraft] = useState(value)
  const [seen, setSeen] = useState(value)
  const [sent, setSent] = useState(value)

  if (value !== seen) {
    setSeen(value)
    // Not our own change arriving (back button, cleared filters): show it.
    if (value !== sent) {
      setSent(value)
      setDraft(value)
    }
  }

  useEffect(() => {
    if (draft === sent) return
    const timer = setTimeout(() => {
      setSent(draft)
      commit(draft)
    }, 400)
    return () => clearTimeout(timer)
  })

  return [draft, setDraft]
}
