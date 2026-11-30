import { MessageCard } from './MessageCard'

/** Shown in place of a screen when Throughline answers 403. */
export function NoAccessPage() {
  return (
    <MessageCard title="You don't have access to this" message="Ask your administrator if you need it." />
  )
}
