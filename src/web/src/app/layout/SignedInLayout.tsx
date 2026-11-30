import { useMsal } from '@azure/msal-react'
import { Button, Text, makeStyles, tokens } from '@fluentui/react-components'
import { useState } from 'react'
import { AddSkuScreen } from '../add-sku/AddSkuScreen'
import { type AccessProblem, AccessProblemContext } from './accessProblem'
import { NoAccessPage } from './NoAccessPage'
import { SignInExpiredPage } from './SignInExpiredPage'

const useStyles = makeStyles({
  page: { minHeight: '100vh', backgroundColor: tokens.colorNeutralBackground2 },
  header: {
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: tokens.spacingHorizontalM,
    height: '48px',
    padding: `0 ${tokens.spacingHorizontalL}`,
    backgroundColor: tokens.colorBrandBackground,
    color: tokens.colorNeutralForegroundOnBrand,
  },
  account: { display: 'flex', alignItems: 'center', gap: tokens.spacingHorizontalM },
  signOut: { color: tokens.colorNeutralForegroundOnBrand },
  content: {
    display: 'flex',
    justifyContent: 'center',
    padding: `${tokens.spacingVerticalXXL} ${tokens.spacingHorizontalL}`,
  },
})

export function SignedInLayout() {
  const styles = useStyles()
  const { instance } = useMsal()
  const account = instance.getActiveAccount()
  const [accessProblem, setAccessProblem] = useState<AccessProblem | null>(null)

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <Text weight="semibold" size={400}>Throughline</Text>
        {/* Once the sign-in has expired, the person isn't signed in as anyone */}
        {accessProblem !== 'signInExpired' && (
          <div className={styles.account}>
            <Text>Signed in as {account?.name ?? account?.username}</Text>
            <Button
              appearance="transparent"
              className={styles.signOut}
              onClick={() => void instance.logoutRedirect({ account })}
            >
              Sign out
            </Button>
          </div>
        )}
      </header>
      <main className={styles.content}>
        {accessProblem === 'signInExpired' && <SignInExpiredPage />}
        {accessProblem === 'noAccess' && <NoAccessPage />}
        {accessProblem === null && (
          <AccessProblemContext value={setAccessProblem}>
            <AddSkuScreen />
          </AccessProblemContext>
        )}
      </main>
    </div>
  )
}
