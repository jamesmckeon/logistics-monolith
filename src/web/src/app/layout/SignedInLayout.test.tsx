import type { AccountInfo, IPublicClientApplication } from '@azure/msal-browser'
import { useMsal } from '@azure/msal-react'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { render } from '../../testing/render'
import { SignedInLayout } from './SignedInLayout'

vi.mock('@azure/msal-react')

// Stands in for the screen, so a test can make it hand the layout a 401 or 403 the way a real call would
vi.mock('../add-sku/AddSkuScreen', async () => {
  const { useReportAccessProblem } = await import('./accessProblem')

  return {
    AddSkuScreen: () => {
      const reportAccessProblem = useReportAccessProblem()

      return (
        <>
          <p>Add SKU screen</p>
          <button type="button" onClick={() => reportAccessProblem('signInExpired')}>Answer 401</button>
          <button type="button" onClick={() => reportAccessProblem('noAccess')}>Answer 403</button>
        </>
      )
    },
  }
})

const account = {
  name: 'Dana Reyes',
  username: 'dana.reyes@throughline.example',
} as AccountInfo

function signIn(signedInAccount: AccountInfo) {
  const logoutRedirect = vi.fn<IPublicClientApplication['logoutRedirect']>().mockResolvedValue(undefined)
  const loginRedirect = vi.fn<IPublicClientApplication['loginRedirect']>().mockResolvedValue(undefined)
  vi.mocked(useMsal).mockReturnValue({
    instance: { getActiveAccount: () => signedInAccount, logoutRedirect, loginRedirect },
  } as unknown as ReturnType<typeof useMsal>)
  return { logoutRedirect, loginRedirect }
}

describe('SignedInLayout', () => {
  it('shows who the person is signed in as', () => {
    signIn(account)

    render(<SignedInLayout />)

    expect(screen.getByText('Signed in as Dana Reyes')).toBeInTheDocument()
  })

  it('signs the person out of their own account when they click Sign out', async () => {
    const { logoutRedirect } = signIn(account)
    render(<SignedInLayout />)

    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    expect(logoutRedirect).toHaveBeenCalledExactlyOnceWith({ account })
  })

  it('shows the Add SKU screen below the header', () => {
    signIn(account)

    render(<SignedInLayout />)

    expect(screen.getByText('Add SKU screen')).toBeInTheDocument()
  })

  it('shows the sign-in-expired page, without the account, in place of the screen on a 401', async () => {
    signIn(account)
    render(<SignedInLayout />)

    await userEvent.click(screen.getByRole('button', { name: 'Answer 401' }))

    expect(screen.getByText('Your sign-in has expired')).toBeInTheDocument()
    expect(screen.getByText('Sign in again to continue.')).toBeInTheDocument()
    expect(screen.queryByText('Add SKU screen')).not.toBeInTheDocument()
    expect(screen.queryByText('Signed in as Dana Reyes')).not.toBeInTheDocument()
  })

  it('sends the person to Entra sign-in when they click Sign in on the sign-in-expired page', async () => {
    const { loginRedirect } = signIn(account)
    render(<SignedInLayout />)
    await userEvent.click(screen.getByRole('button', { name: 'Answer 401' }))

    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(loginRedirect).toHaveBeenCalledOnce()
  })

  it('shows the no-access page, keeping the account, in place of the screen on a 403', async () => {
    signIn(account)
    render(<SignedInLayout />)

    await userEvent.click(screen.getByRole('button', { name: 'Answer 403' }))

    expect(screen.getByText("You don't have access to this")).toBeInTheDocument()
    expect(screen.getByText('Ask your administrator if you need it.')).toBeInTheDocument()
    expect(screen.queryByText('Add SKU screen')).not.toBeInTheDocument()
    expect(screen.getByText('Signed in as Dana Reyes')).toBeInTheDocument()
  })
})
