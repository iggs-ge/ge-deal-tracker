import { useState } from 'react'

export type Theme = 'system' | 'light' | 'dark'

function savedTheme(): Theme {
  const saved = localStorage.getItem('theme')
  return saved === 'light' || saved === 'dark' ? saved : 'system'
}

declare global {
  interface Window {
    /** public/theme.js. It runs before everything else and is not there in tests. */
    applyTheme?: () => void
  }
}

export function useTheme() {
  const [theme, setTheme] = useState(savedTheme)
  return {
    theme,
    setTheme(next: Theme) {
      localStorage.setItem('theme', next)
      window.applyTheme?.()
      setTheme(next)
    },
  }
}
