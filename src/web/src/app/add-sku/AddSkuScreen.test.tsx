import type { IPublicClientApplication } from '@azure/msal-browser'
import { useMsal } from '@azure/msal-react'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api'
import { render } from '../../testing/render'
import { type AccessProblem, AccessProblemContext } from '../layout/accessProblem'
import { AddSkuScreen } from './AddSkuScreen'
import { type Owner, getOwners } from './masterDataApi'

vi.mock('@azure/msal-react')
// ApiError's module reads the environment's settings, which tests don't have
vi.mock('../../config/env', () => ({ env: {} }))
// A factory, so the real module (and the environment's settings it reads) isn't loaded to automock it
vi.mock('./masterDataApi', () => ({ getOwners: vi.fn<typeof getOwners>() }))
// Stands in for the form, which has its own tests, so these show only which owners it was given
vi.mock('./SkuForm', () => ({
  SkuForm: ({ owners }: { owners: Owner[] }) => <p>Form for {owners.map((owner) => owner.name).join(', ')}</p>,
}))

const authClient = {} as IPublicClientApplication
const harrowFinch: Owner = { ownerId: 1, name: 'Harrow & Finch Outfitters' }
const brightwell: Owner = { ownerId: 2, name: 'Brightwell' }

function signIn() {
  vi.mocked(useMsal).mockReturnValue({ instance: authClient } as unknown as ReturnType<typeof useMsal>)
}

/** Each call to getOwners, in order, returns those owners or throws that error. */
function setupGetOwners(...answers: (Owner[] | ApiError)[]) {
  for (const answer of answers) {
    if (answer instanceof ApiError) {
      vi.mocked(getOwners).mockRejectedValueOnce(answer)
    } else {
      vi.mocked(getOwners).mockResolvedValueOnce(answer)
    }
  }
}

function renderScreen() {
  const reportAccessProblem = vi.fn<(problem: AccessProblem) => void>()
  render(
    <AccessProblemContext value={reportAccessProblem}>
      <AddSkuScreen />
    </AccessProblemContext>,
  )
  return { reportAccessProblem }
}

describe('AddSkuScreen', () => {
  it('says the owners are loading while they load', () => {
    signIn()
    vi.mocked(getOwners).mockReturnValue(new Promise(() => {}))

    renderScreen()

    expect(screen.getByText('Loading owners…')).toBeInTheDocument()
  })

  it('loads the owners as the signed-in person', async () => {
    signIn()
    setupGetOwners([harrowFinch])

    renderScreen()

    await screen.findByText('Form for Harrow & Finch Outfitters')
    expect(getOwners).toHaveBeenCalledExactlyOnceWith(authClient)
  })

  it('shows the form for the owners once they load', async () => {
    signIn()
    setupGetOwners([brightwell, harrowFinch])

    renderScreen()

    expect(await screen.findByText('Form for Brightwell, Harrow & Finch Outfitters')).toBeInTheDocument()
  })

  it("says so when the person can't act for any owner", async () => {
    signIn()
    setupGetOwners([])

    renderScreen()

    expect(await screen.findByText("You can't add SKUs for any owner")).toBeInTheDocument()
    expect(
      screen.getByText("Your account isn't set up for any owner. Ask your administrator for access."),
    ).toBeInTheDocument()
    expect(screen.queryByText(/Form for/)).not.toBeInTheDocument()
  })

  it("says the owners couldn't be loaded, with the reference, when Throughline didn't respond", async () => {
    signIn()
    setupGetOwners(new ApiError('didNotRespond', { reference: '00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01' }))

    renderScreen()

    expect(await screen.findByText("Throughline didn't respond, so the owners couldn't be loaded.")).toBeInTheDocument()
    expect(screen.getByText('Reference: 00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01')).toBeInTheDocument()
    expect(screen.queryByText(/Form for/)).not.toBeInTheDocument()
  })

  it("shows no reference when the request didn't reach the server", async () => {
    signIn()
    setupGetOwners(new ApiError('didNotRespond'))

    renderScreen()

    await screen.findByText("Throughline didn't respond, so the owners couldn't be loaded.")
    expect(screen.queryByText(/Reference:/)).not.toBeInTheDocument()
  })

  it('loads the owners again when the person clicks Try again', async () => {
    signIn()
    setupGetOwners(new ApiError('didNotRespond'), [harrowFinch])
    renderScreen()

    await userEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('Form for Harrow & Finch Outfitters')).toBeInTheDocument()
  })

  it.each<AccessProblem>(['signInExpired', 'noAccess'])(
    'hands %s to the layout when the owners are refused',
    async (problem) => {
      signIn()
      setupGetOwners(new ApiError(problem))

      const { reportAccessProblem } = renderScreen()

      await vi.waitFor(() => expect(reportAccessProblem).toHaveBeenCalledExactlyOnceWith(problem))
    },
  )
})
