import { Button, Caption1, makeStyles, tokens } from '@fluentui/react-components'

const useStyles = makeStyles({
  failed: { display: 'flex', flexDirection: 'column', alignItems: 'flex-start', gap: tokens.spacingVerticalM },
  message: { margin: 0 },
  reference: { color: tokens.colorNeutralForeground3 },
})

type LoadFailedProps = {
  message: string
  reference: string | undefined
  onTryAgain: () => void
}

/**
 * Takes the place of a form when something it needs didn't load, with Try again and, when the server answered,
 * the reference support can find in the logs.
 */
export function LoadFailed({ message, reference, onTryAgain }: LoadFailedProps) {
  const styles = useStyles()

  return (
    <div className={styles.failed} role="alert">
      <p className={styles.message}>{message}</p>
      {reference !== undefined && <Caption1 className={styles.reference}>Reference: {reference}</Caption1>}
      <Button appearance="primary" onClick={onTryAgain}>Try again</Button>
    </div>
  )
}
