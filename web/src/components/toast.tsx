import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'

interface Toast {
  text: string
  /** Undo first. */
  actions?: { label: string; run: () => void }[]
}

const Context = createContext<(toast: Toast) => void>(() => {})

/** A short confirmation at the bottom of the window. */
export const useToast = () => useContext(Context)

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<Toast | null>(null)
  const show = useCallback((next: Toast) => setToast(next), [])

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), toast.actions ? 8000 : 4000)
    return () => clearTimeout(timer)
  }, [toast])

  return (
    <Context value={show}>
      {children}
      <div role="status" className="pointer-events-none fixed inset-x-4 bottom-24 z-50 flex justify-center lg:bottom-8">
        {toast && (
          <div className="pointer-events-auto flex flex-wrap items-center gap-x-4 gap-y-1 rounded-3xl bg-ink px-5 py-2.5 text-sm text-canvas shadow-xl">
            {toast.text}
            {toast.actions?.map((x) => (
              <button
                key={x.label}
                type="button"
                className="font-semibold underline underline-offset-2"
                onClick={() => {
                  x.run()
                  setToast(null)
                }}
              >
                {x.label}
              </button>
            ))}
          </div>
        )}
      </div>
    </Context>
  )
}
