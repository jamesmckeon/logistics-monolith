import { Body1, Title2, makeStyles, tokens } from '@fluentui/react-components'
import type { ReactNode } from 'react'

const useStyles = makeStyles({
  card: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'center',
    gap: tokens.spacingVerticalL,
    maxWidth: '400px',
    padding: tokens.spacingHorizontalXXL,
    textAlign: 'center',
    backgroundColor: tokens.colorNeutralBackground1,
    borderRadius: tokens.borderRadiusLarge,
    boxShadow: tokens.shadow4,
  },
})

type MessageCardProps = {
  title: string
  message: string
  action?: ReactNode
}

/** A card with a title, a line of text and, when there's something to do, one action. */
export function MessageCard({ title, message, action }: MessageCardProps) {
  const styles = useStyles()

  return (
    <div className={styles.card}>
      <Title2 as="h1" block>{title}</Title2>
      <Body1 as="p" block>{message}</Body1>
      {action}
    </div>
  )
}
