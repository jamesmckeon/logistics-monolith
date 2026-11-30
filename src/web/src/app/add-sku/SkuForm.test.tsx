import type { IPublicClientApplication } from '@azure/msal-browser'
import { useMsal } from '@azure/msal-react'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api'
import { render } from '../../testing/render'
import { type AccessProblem, AccessProblemContext } from '../layout/accessProblem'
import { type AddedSku, type Owner, type ProductLine, addSku, getProductLines } from './masterDataApi'
import { SkuForm } from './SkuForm'

vi.mock('@azure/msal-react')
// ApiError's module reads the environment's settings, which tests don't have
vi.mock('../../config/env', () => ({ env: {} }))
// A factory, so the real module (and the environment's settings it reads) isn't loaded to automock it
vi.mock('./masterDataApi', () => ({
  getProductLines: vi.fn<typeof getProductLines>(),
  addSku: vi.fn<typeof addSku>(),
}))

const authClient = {} as IPublicClientApplication
const harrowFinch: Owner = { ownerId: 1, name: 'Harrow & Finch Outfitters' }
const brightwell: Owner = { ownerId: 2, name: 'Brightwell' }
const outerwear: ProductLine = { code: 'OUTERWEAR', name: 'Outerwear' }
const fleece: ProductLine = { code: 'FLEECE', name: 'Fleece' }
const refusedBanner = "The SKU wasn't added. Correct the fields marked below and try again."

function signIn() {
  vi.mocked(useMsal).mockReturnValue({ instance: authClient } as unknown as ReturnType<typeof useMsal>)
}

/** Each call to getProductLines, in order, returns those product lines or throws that error. */
function setupGetProductLines(...answers: (ProductLine[] | ApiError)[]) {
  for (const answer of answers) {
    if (answer instanceof ApiError) {
      vi.mocked(getProductLines).mockRejectedValueOnce(answer)
    } else {
      vi.mocked(getProductLines).mockResolvedValueOnce(answer)
    }
  }
}

/** The add answers with the SKU as stored, or throws that error. */
function setupAddSku(answer: AddedSku | ApiError) {
  if (answer instanceof ApiError) {
    vi.mocked(addSku).mockRejectedValue(answer)
  } else {
    vi.mocked(addSku).mockResolvedValue(answer)
  }
}

function renderForm(owners: Owner[]) {
  const reportAccessProblem = vi.fn<(problem: AccessProblem) => void>()
  render(
    <AccessProblemContext value={reportAccessProblem}>
      <SkuForm owners={owners} />
    </AccessProblemContext>,
  )
  return { reportAccessProblem }
}

const ownerField = () => screen.getByRole('combobox', { name: /Owner/ })
const productLineField = () => screen.getByRole('combobox', { name: /Product line/ })
const codeField = () => screen.getByRole('textbox', { name: /SKU code/ })
const cartonField = () => screen.getByRole('textbox', { name: /Carton quantity/ })
const palletField = () => screen.getByRole('textbox', { name: /Pallet quantity/ })
const answer = (field: RegExp, choice: 'Yes' | 'No') =>
  within(screen.getByRole('radiogroup', { name: field })).getByRole('radio', { name: choice })
const pressAddSku = () => userEvent.click(screen.getByRole('button', { name: 'Add SKU' }))

async function chooseOwner(name: string) {
  // By the option itself: selectOptions matches text against innerHTML, where & is &amp;
  await userEvent.selectOptions(ownerField(), screen.getByRole('option', { name }))
}

/** Waits for the product lines, then fills in every field. */
async function fillInEveryField() {
  await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })
  await userEvent.selectOptions(productLineField(), 'OUTERWEAR')
  await userEvent.type(codeField(), 'hf-20417')
  await userEvent.click(answer(/Lot-tracked/, 'Yes'))
  await userEvent.click(answer(/Expiry-tracked/, 'No'))
  await userEvent.type(cartonField(), '6')
  await userEvent.type(palletField(), '200')
}

describe('SkuForm', () => {
  it('chooses the owner already and loads its product lines when there is only one', async () => {
    signIn()
    setupGetProductLines([outerwear])

    renderForm([harrowFinch])

    expect(await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })).toBeInTheDocument()
    expect(ownerField()).toHaveDisplayValue('Harrow & Finch Outfitters')
    expect(getProductLines).toHaveBeenCalledExactlyOnceWith(authClient, harrowFinch.ownerId)
  })

  it('greys out the rest of the form until an owner is chosen when there are several', () => {
    signIn()

    renderForm([brightwell, harrowFinch])

    expect(ownerField()).toHaveDisplayValue('Choose an owner')
    expect(productLineField()).toBeDisabled()
    expect(codeField()).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Add SKU' })).toBeDisabled()
    expect(getProductLines).not.toHaveBeenCalled()
  })

  it('loads the product lines for the owner the person chooses', async () => {
    signIn()
    setupGetProductLines([fleece])
    renderForm([brightwell, harrowFinch])

    await chooseOwner('Brightwell')

    expect(await screen.findByRole('option', { name: 'Fleece (FLEECE)' })).toBeInTheDocument()
    expect(getProductLines).toHaveBeenCalledExactlyOnceWith(authClient, brightwell.ownerId)
  })

  it('says the product lines are loading while they load', () => {
    signIn()
    vi.mocked(getProductLines).mockReturnValue(new Promise(() => {}))

    renderForm([harrowFinch])

    expect(productLineField()).toHaveDisplayValue('Loading product lines…')
    expect(productLineField()).toBeDisabled()
  })

  it("shows an unexpected error, with the reference, in place of the form when the product lines don't load", async () => {
    signIn()
    setupGetProductLines(new ApiError('didNotRespond', { reference: '8a3c60f7d188f8fa79d48a391a778fa6' }))

    renderForm([harrowFinch])

    expect(
      await screen.findByText('Unexpected error (reference 8a3c60f7d188f8fa79d48a391a778fa6): try again'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add SKU' })).not.toBeInTheDocument()
  })

  it('keeps what was entered when the product lines load after Try again', async () => {
    signIn()
    setupGetProductLines([fleece], new ApiError('didNotRespond'), [outerwear])
    renderForm([brightwell, harrowFinch])
    await chooseOwner('Brightwell')
    await userEvent.type(codeField(), 'bw-1')
    await chooseOwner('Harrow & Finch Outfitters')

    await userEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })).toBeInTheDocument()
    expect(codeField()).toHaveValue('bw-1')
  })

  it('clears only the product line when the person changes the owner', async () => {
    signIn()
    setupGetProductLines([fleece], [outerwear])
    renderForm([brightwell, harrowFinch])
    await chooseOwner('Brightwell')
    await userEvent.selectOptions(await screen.findByRole('combobox', { name: /Product line/ }), 'FLEECE')
    await userEvent.type(codeField(), 'bw-1')

    await chooseOwner('Harrow & Finch Outfitters')

    await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })
    expect(productLineField()).toHaveDisplayValue('Choose a product line')
    expect(codeField()).toHaveValue('bw-1')
  })

  it('says each empty field is required, all at once, when Add SKU is pressed', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })

    await pressAddSku()

    expect(screen.getByText(refusedBanner)).toBeInTheDocument()
    expect(screen.getByText('Product line is required.')).toBeInTheDocument()
    expect(screen.getByText('SKU code is required.')).toBeInTheDocument()
    expect(screen.getByText('Lot-tracked is required.')).toBeInTheDocument()
    expect(screen.getByText('Expiry-tracked is required.')).toBeInTheDocument()
    expect(screen.getByText('Carton quantity is required.')).toBeInTheDocument()
    expect(screen.getByText('Pallet quantity is required.')).toBeInTheDocument()
  })

  it('moves focus to the first field in error when Add SKU is refused', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })

    await pressAddSku()

    expect(productLineField()).toHaveFocus()
  })

  it('ties each reason to its field, so it is read with the field', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await screen.findByRole('option', { name: 'Outerwear (OUTERWEAR)' })

    await pressAddSku()

    expect(codeField()).toBeInvalid()
    expect(codeField()).toHaveAccessibleDescription('SKU code is required.')
  })

  it('counts a SKU code of only spaces as empty', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await userEvent.type(codeField(), '   ')

    await pressAddSku()

    expect(screen.getByText('SKU code is required.')).toBeInTheDocument()
  })

  it("clears a field's message once it's filled in", async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await pressAddSku()

    await userEvent.type(codeField(), 'hf-20417')

    expect(screen.queryByText('SKU code is required.')).not.toBeInTheDocument()
  })

  it('keeps the banner until Add SKU is pressed again', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await pressAddSku()
    await fillInEveryField()
    expect(screen.getByText(refusedBanner)).toBeInTheDocument()

    await pressAddSku()

    expect(screen.queryByText(refusedBanner)).not.toBeInTheDocument()
  })

  it('keeps only the digits typed into a quantity box', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])

    await userEvent.type(cartonField(), '1a2.5')

    expect(cartonField()).toHaveValue('125')
  })

  it('keeps the cursor where it was when a character is dropped', async () => {
    signIn()
    setupGetProductLines([outerwear])
    renderForm([harrowFinch])
    await userEvent.type(cartonField(), '12')

    await userEvent.type(cartonField(), 'x', { initialSelectionStart: 1, initialSelectionEnd: 1 })

    expect(cartonField()).toHaveValue('12')
    await vi.waitFor(() => expect((cartonField() as HTMLInputElement).selectionStart).toBe(1))
  })

  it.each<AccessProblem>(['signInExpired', 'noAccess'])(
    'hands %s to the layout when the product lines are refused',
    async (problem) => {
      signIn()
      setupGetProductLines(new ApiError(problem))

      const { reportAccessProblem } = renderForm([harrowFinch])

      await vi.waitFor(() => expect(reportAccessProblem).toHaveBeenCalledExactlyOnceWith(problem))
    },
  )

  it('sends the add for the owner, with what was entered', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku({ code: 'HF-20417' })
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect(addSku).toHaveBeenCalledExactlyOnceWith(authClient, harrowFinch.ownerId, {
      code: 'hf-20417',
      productLine: 'OUTERWEAR',
      isLotTracked: true,
      isExpirationTracked: false,
      cartonQuantity: 6,
      palletQuantity: 200,
    })
  })

  it('locks the form, owner included, and says it is adding while it waits', async () => {
    signIn()
    setupGetProductLines([outerwear])
    vi.mocked(addSku).mockReturnValue(new Promise(() => {}))
    renderForm([brightwell, harrowFinch])
    await chooseOwner('Harrow & Finch Outfitters')
    await fillInEveryField()

    await pressAddSku()

    expect(screen.getByRole('button', { name: 'Adding…' })).toBeDisabled()
    expect(ownerField()).toBeDisabled()
    expect(codeField()).toBeDisabled()
  })

  it('confirms the add with the code as stored and the owner', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku({ code: 'HF-20417' })
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect((await screen.findByText('HF-20417')).closest('div')).toHaveTextContent(
      'SKU HF-20417 added for Harrow & Finch Outfitters.',
    )
  })

  it('clears everything but the owner once the SKU is added', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku({ code: 'HF-20417' })
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await screen.findByText('HF-20417')
    expect(ownerField()).toHaveDisplayValue('Harrow & Finch Outfitters')
    expect(productLineField()).toHaveDisplayValue('Choose a product line')
    expect(codeField()).toHaveValue('')
    expect(answer(/Lot-tracked/, 'Yes')).not.toBeChecked()
    expect(answer(/Expiry-tracked/, 'No')).not.toBeChecked()
    expect(cartonField()).toHaveValue('')
    expect(palletField()).toHaveValue('')
  })

  it('moves focus to Product line, ready for the next SKU, once one is added', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku({ code: 'HF-20417' })
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await vi.waitFor(() => expect(productLineField()).toHaveFocus())
  })

  it("puts each of the API's reasons under its field and keeps the entries when the add is refused", async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(
      new ApiError('refused', {
        fieldReasons: {
          code: ['SKU code must be 50 characters or fewer.'],
          palletQuantity: ['Pallet quantity must be a whole number of cartons, more than one carton.'],
        },
      }),
    )
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect(await screen.findByText(refusedBanner)).toBeInTheDocument()
    expect(codeField()).toHaveAccessibleDescription('SKU code must be 50 characters or fewer.')
    expect(palletField()).toHaveAccessibleDescription(
      'Pallet quantity must be a whole number of cartons, more than one carton.',
    )
    expect(codeField()).toHaveValue('hf-20417')
    expect(palletField()).toHaveValue('200')
  })

  it('moves focus to the first field with a reason when the add is refused', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(
      new ApiError('refused', {
        fieldReasons: {
          palletQuantity: ['Pallet quantity must be a whole number of cartons, more than one carton.'],
          code: ['SKU code must be 50 characters or fewer.'],
        },
      }),
    )
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await vi.waitFor(() => expect(codeField()).toHaveFocus())
  })

  it('says under SKU code that it already exists when the owner has that code', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError('refused', { fieldReasons: { code: ['SKU HF-20417 already exists.'] } }))
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await screen.findByText(refusedBanner)
    expect(codeField()).toHaveAccessibleDescription('SKU HF-20417 already exists.')
  })

  it.each([
    ['names no field', new ApiError('refused', { reason: 'Failed to read parameter "AddSkuCommand command".' })],
    [
      'names a field the form lacks',
      new ApiError('refused', { fieldReasons: { description: ['Failed to read parameter "AddSkuCommand command".'] } }),
    ],
  ])('shows a reason that %s in the banner and moves focus to Add SKU', async (_, refusal) => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(refusal)
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect(await screen.findByText('Failed to read parameter "AddSkuCommand command".')).toBeInTheDocument()
    expect(screen.getByText(refusedBanner)).toBeInTheDocument()
    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Add SKU' })).toHaveFocus())
  })

  it("clears the API's reason once its field is changed", async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError('refused', { fieldReasons: { code: ['SKU HF-20417 already exists.'] } }))
    renderForm([harrowFinch])
    await fillInEveryField()
    await pressAddSku()
    await screen.findByText('SKU HF-20417 already exists.')

    await userEvent.type(codeField(), 'b')

    expect(screen.queryByText('SKU HF-20417 already exists.')).not.toBeInTheDocument()
  })

  it('shows an unexpected error, with the reference, and keeps the entries when Throughline does not answer', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError('didNotRespond', { reference: '4bf92f3577b34da6a3ce929d0e0e4736' }))
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect(
      await screen.findByText('Unexpected error (reference 4bf92f3577b34da6a3ce929d0e0e4736): try again in a moment'),
    ).toBeInTheDocument()
    expect(codeField()).toHaveValue('hf-20417')
  })

  it("shows an unexpected error without a reference when the add didn't reach the server", async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError('didNotRespond'))
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    expect(await screen.findByText('Unexpected error: try again in a moment')).toBeInTheDocument()
  })

  it('moves focus to Add SKU, and sends nothing more, when Throughline does not answer', async () => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError('didNotRespond'))
    renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Add SKU' })).toHaveFocus())
    expect(addSku).toHaveBeenCalledOnce()
  })

  it.each<AccessProblem>(['signInExpired', 'noAccess'])('hands %s to the layout when the add is refused', async (problem) => {
    signIn()
    setupGetProductLines([outerwear])
    setupAddSku(new ApiError(problem))
    const { reportAccessProblem } = renderForm([harrowFinch])
    await fillInEveryField()

    await pressAddSku()

    await vi.waitFor(() => expect(reportAccessProblem).toHaveBeenCalledExactlyOnceWith(problem))
  })
})
