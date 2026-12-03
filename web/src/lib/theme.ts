import { useState } from 'react'

export type Theme = 'system' | 'light' | 'dark'

function savedTheme(): Theme {
  const saved = localStorage.getItem('theme')
  return saved === 'light' || saved === 'dark' ? saved : 'system'
}

/** Colors follow `color-scheme` (see index.css), so one attribute switches everything. */
export function applyTheme(theme: Theme = savedTheme()) {
  if (theme === 'system') delete document.documentElement.dataset.theme
  else document.documentElement.dataset.theme = theme
}

export function useTheme() {
  const [theme, setTheme] = useState(savedTheme)
  return {
    theme,
    setTheme(next: Theme) {
      localStorage.setItem('theme', next)
      applyTheme(next)
      setTheme(next)
    },
  }
}
