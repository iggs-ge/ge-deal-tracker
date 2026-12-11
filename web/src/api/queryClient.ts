import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError } from './client'

export const createQueryClient = () => {
  // Server mode (docs/PLAN_0.13.md, section 11): an answer 401, to a read or to a change, means the login ran out, so "who is signed in" is asked again and
  // the sign-in shows. On this PC no answer is ever 401.
  const signedOut = (error: unknown, key?: unknown) => {
    if (error instanceof ApiError && error.status === 401 && key !== '/me' && client.getQueryState(['/me'])?.status === 'success')
      void client.invalidateQueries({ queryKey: ['/me'] })
  }
  const client: QueryClient = new QueryClient({
    queryCache: new QueryCache({ onError: (error, query) => signedOut(error, query.queryKey[0]) }),
    mutationCache: new MutationCache({ onError: (error) => signedOut(error) }),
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
  return client
}
