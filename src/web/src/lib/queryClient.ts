import { QueryClient } from '@tanstack/react-query'

/**
 * The cache every call goes through. Reads aren't retried quietly and nothing reloads by itself, so the screen
 * changes only when the person acts; mutations already default to no retry. Calls run whether or not the browser
 * thinks it's online, so an offline call fails as "didn't respond" instead of waiting silently.
 */
export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
        refetchOnWindowFocus: false,
        refetchOnReconnect: false,
        networkMode: 'always',
      },
      mutations: { networkMode: 'always' },
    },
  })
}
