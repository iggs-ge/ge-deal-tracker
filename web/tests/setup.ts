import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

// In a full run on a busy machine a page can need more than the 1 s that findBy and waitFor wait by default.
configure({ asyncUtilTimeout: 5000 })

// The test browser has no layout, so there is nothing to scroll.
window.scrollTo = () => {}
Element.prototype.scrollIntoView = () => {}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})
