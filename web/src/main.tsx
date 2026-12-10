import { QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { createQueryClient } from './api/queryClient'
import { App } from './App'
import { ToastProvider } from './components/toast'
import { reloadOnce } from './lib/reload'
import './index.css'

// A tab open across an update asks for a page file of the old build: without this the page goes blank.
window.addEventListener('vite:preloadError', () => reloadOnce(sessionStorage, Date.now(), () => location.reload()))

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={createQueryClient()}>
      <ToastProvider>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </ToastProvider>
    </QueryClientProvider>
  </StrictMode>,
)
