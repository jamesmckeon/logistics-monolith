import { makeStyles, tokens } from '@fluentui/react-components'
import type { ReactNode } from 'react'
import { MessageCard } from './MessageCard'

const useStyles = makeStyles({
  page: {
    minHeight: '100vh',
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    padding: tokens.spacingHorizontalL,
    backgroundColor: tokens.colorNeutralBackground2,
  },
})

type CenteredMessageProps = {
  title: string
  message: string
  action: ReactNode
}

/** A full-page card with a title, a line of text and one action, for pages with nothing else on them. */
export function CenteredMessage({ title, message, action }: CenteredMessageProps) {
  const styles = useStyles()

  return (
    <main className={styles.page}>
      <MessageCard title={title} message={message} action={action} />
    </main>
  )
}
