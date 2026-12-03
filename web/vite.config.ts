import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig(async ({ command, mode }) => ({
  plugins: [
    react(),
    tailwindcss(),
    // `npm run dev:mock` only. The module is not even loaded for a build.
    ...(command === 'serve' && mode === 'mock' ? [(await import('./dev/mockPlugin')).mockApi()] : []),
  ],
  server: {
    host: '127.0.0.1',
    port: mode === 'mock' ? 5174 : 5173,
    strictPort: true,
    proxy: mode === 'mock' ? undefined : { '/api': 'http://127.0.0.1:5080' },
  },
  test: {
    environment: 'happy-dom',
    include: ['tests/**/*.test.{ts,tsx}'],
    setupFiles: ['tests/setup.ts'],
  },
}))
