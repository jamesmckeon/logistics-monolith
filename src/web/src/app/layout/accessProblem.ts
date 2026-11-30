import { createContext, useContext } from 'react'

/** A refusal no screen handles itself: each has an app-wide page (docs/conventions.md, Web app screens). */
export type AccessProblem = 'signInExpired' | 'noAccess'

/** Provided by the signed-in layout, which shows the app-wide page in place of the screen. */
export const AccessProblemContext = createContext<((problem: AccessProblem) => void) | null>(null)

/** Lets a screen hand a 401 or 403 to the layout. */
export function useReportAccessProblem(): (problem: AccessProblem) => void {
  const report = useContext(AccessProblemContext)

  if (report === null) {
    throw new Error('useReportAccessProblem is only available inside SignedInLayout.')
  }

  return report
}
