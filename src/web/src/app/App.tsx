import type { IPublicClientApplication } from '@azure/msal-browser'
import { AuthenticatedTemplate, MsalProvider, UnauthenticatedTemplate } from '@azure/msal-react'
import { AriaLiveAnnouncer, FluentProvider } from '@fluentui/react-components'
import { QueryClientProvider } from '@tanstack/react-query'
import { useState } from 'react'
import { ErrorBoundary } from 'react-error-boundary'
import { createQueryClient } from '../lib/queryClient'
import { CrashPage } from './layout/CrashPage'
import { SignedInLayout } from './layout/SignedInLayout'
import { SignInPage } from './layout/SignInPage'
import { theme } from './theme'

type AppProps = {
  authClient: IPublicClientApplication
}

export function App({ authClient }: AppProps) {
  const [queryClient] = useState(createQueryClient)

  return (
    <FluentProvider theme={theme}>
      {/* Reads out each message bar as it appears, such as "SKU … added" */}
      <AriaLiveAnnouncer>
        <ErrorBoundary fallback={<CrashPage />}>
          <MsalProvider instance={authClient}>
            <AuthenticatedTemplate>
              <QueryClientProvider client={queryClient}>
                <SignedInLayout />
              </QueryClientProvider>
            </AuthenticatedTemplate>
            <UnauthenticatedTemplate>
              <SignInPage />
            </UnauthenticatedTemplate>
          </MsalProvider>
        </ErrorBoundary>
      </AriaLiveAnnouncer>
    </FluentProvider>
  )
}
