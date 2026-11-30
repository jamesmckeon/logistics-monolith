import { useMsal } from '@azure/msal-react'
import { Button } from '@fluentui/react-components'
import { MessageCard } from './MessageCard'

/** Shown in place of a screen when Throughline answers 401 or the token can't be renewed. */
export function SignInExpiredPage() {
  const { instance } = useMsal()

  return (
    <MessageCard
      title="Your sign-in has expired"
      message="Sign in again to continue."
      action={<Button appearance="primary" onClick={() => void instance.loginRedirect()}>Sign in</Button>}
    />
  )
}
