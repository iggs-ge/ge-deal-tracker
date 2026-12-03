import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

// The test browser has no layout, so there is nothing to scroll.
window.scrollTo = () => {}
Element.prototype.scrollIntoView = () => {}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})
