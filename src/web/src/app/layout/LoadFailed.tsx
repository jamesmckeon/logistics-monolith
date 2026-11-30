import { Button, makeStyles, tokens } from '@fluentui/react-components'

const useStyles = makeStyles({
  failed: { display: 'flex', flexDirection: 'column', alignItems: 'flex-start', gap: tokens.spacingVerticalM },
  message: { margin: 0 },
})

type LoadFailedProps = {
  reference: string | undefined
  onTryAgain: () => void
}

/**
 * Takes the place of a form when something it needs didn't load, with Try again and, when the server answered,
 * the reference support can find in the logs.
 */
export function LoadFailed({ reference, onTryAgain }: LoadFailedProps) {
  const styles = useStyles()

  return (
    <div className={styles.failed} role="alert">
      <p className={styles.message}>
        {reference === undefined ? 'Unexpected error: try again' : `Unexpected error (reference ${reference}): try again`}
      </p>
      <Button appearance="primary" onClick={onTryAgain}>Try again</Button>
    </div>
  )
}
