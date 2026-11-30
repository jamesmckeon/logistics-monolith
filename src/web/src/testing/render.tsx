import { FluentProvider } from '@fluentui/react-components'
import { QueryClientProvider } from '@tanstack/react-query'
import { render as testingLibraryRender } from '@testing-library/react'
import type { ReactNode } from 'react'
import { theme } from '../app/theme'
import { createQueryClient } from '../lib/queryClient'

/**
 * Renders inside FluentProvider with Throughline's theme and a QueryClient, as the app does. Each call gets a
 * fresh QueryClient, so nothing one test loaded is cached for the next.
 */
export function render(ui: ReactNode) {
  const queryClient = createQueryClient()

  return testingLibraryRender(ui, {
    wrapper: ({ children }: { children: ReactNode }) => (
      <FluentProvider theme={theme}>
        <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
      </FluentProvider>
    ),
  })
}
