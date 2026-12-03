import { QueryClient } from '@tanstack/react-query'
import { ApiError } from './client'

export const createQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        // A wrong request stays wrong. Only connection and server problems are worth a second try.
        retry: (failures, error) => failures < 1 && !(error instanceof ApiError && error.status < 500),
        // The app and its API are on the same PC, so being offline does not matter.
        networkMode: 'always',
      },
      mutations: { networkMode: 'always' },
    },
  })
