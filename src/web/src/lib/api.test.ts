import {
  type AccountInfo,
  type AuthenticationResult,
  InteractionRequiredAuthError,
  type IPublicClientApplication,
} from '@azure/msal-browser'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiGet, apiPost } from './api'

vi.mock('../config/env', () => ({
  env: { apiUrl: 'https://api.throughline.example', apiScope: 'api://throughline-api/.default' },
}))

const account = { username: 'dana.reyes@throughline.example' } as AccountInfo

type AcquireTokenSilent = IPublicClientApplication['acquireTokenSilent']

function signIn(
  acquireTokenSilent = vi.fn<AcquireTokenSilent>().mockResolvedValue({ accessToken: 'token-1' } as AuthenticationResult),
) {
  const authClient = {
    getActiveAccount: () => account,
    acquireTokenSilent,
  } as unknown as IPublicClientApplication
  return { authClient, acquireTokenSilent }
}

function setupFetchResponse(response: Response) {
  const fetchStub = vi.fn<typeof fetch>().mockResolvedValue(response)
  vi.stubGlobal('fetch', fetchStub)
  return fetchStub
}

function setupFetchFailure(error: Error) {
  vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockRejectedValue(error))
}

function json(status: number, body: unknown) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('apiGet', () => {
  it('reads the path from the API with a token for its scope', async () => {
    const { authClient, acquireTokenSilent } = signIn()
    const fetchStub = setupFetchResponse(json(200, { owners: [] }))

    await apiGet(authClient, '/master-data/owners')

    expect(acquireTokenSilent).toHaveBeenCalledExactlyOnceWith({ scopes: ['api://throughline-api/.default'], account })
    expect(fetchStub).toHaveBeenCalledExactlyOnceWith(
      'https://api.throughline.example/master-data/owners',
      expect.objectContaining({ headers: { Authorization: 'Bearer token-1' } }),
    )
  })

  it('sends the owner in the owner_id header for an owner-scoped path', async () => {
    const { authClient } = signIn()
    const fetchStub = setupFetchResponse(json(200, { ownerId: 1, productLines: [] }))

    await apiGet(authClient, '/master-data/product-lines', 1)

    expect(fetchStub).toHaveBeenCalledExactlyOnceWith(
      'https://api.throughline.example/master-data/product-lines',
      expect.objectContaining({ headers: { Authorization: 'Bearer token-1', owner_id: '1' } }),
    )
  })

  it('returns the body when the API answers 200', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(200, { owners: [{ ownerId: 1, name: 'Harrow & Finch Outfitters' }] }))

    const body = await apiGet(authClient, '/master-data/owners')

    expect(body).toEqual({ owners: [{ ownerId: 1, name: 'Harrow & Finch Outfitters' }] })
  })

  it('throws sign-in expired when the API answers 401', async () => {
    const { authClient } = signIn()
    setupFetchResponse(new Response(null, { status: 401 }))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('signInExpired'))
  })

  it('throws no access when the API answers 403', async () => {
    const { authClient } = signIn()
    setupFetchResponse(new Response(null, { status: 403 }))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('noAccess'))
  })

  it('throws no response with the trace ID when the API answers 500 with one', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(500, { status: 500, traceId: '00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01' }))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(
      new ApiError('didNotRespond', { reference: '4bf92f3577b34da6a3ce929d0e0e4736' }),
    )
  })

  it('throws no response with the trace ID as sent when it is not a trace header', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(500, { status: 500, traceId: '0HN7KQ2B4V1RT:00000001' }))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('didNotRespond', { reference: '0HN7KQ2B4V1RT:00000001' }))
  })

  it('throws no response without a reference when a 5xx has no trace ID', async () => {
    const { authClient } = signIn()
    setupFetchResponse(new Response('Bad gateway', { status: 502 }))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('didNotRespond'))
  })

  it('throws no response without a reference when the call times out', async () => {
    const { authClient } = signIn()
    setupFetchFailure(new DOMException('The operation timed out.', 'TimeoutError'))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('didNotRespond'))
  })

  it('throws no response without a reference when there is no connection', async () => {
    const { authClient } = signIn()
    setupFetchFailure(new TypeError('Failed to fetch'))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('didNotRespond'))
  })

  it('throws sign-in expired, without calling the API, when the token needs the person', async () => {
    const { authClient } = signIn(
      vi.fn<AcquireTokenSilent>().mockRejectedValue(
        new InteractionRequiredAuthError('login_required', 'The sign-in has expired.'),
      ),
    )
    const fetchStub = setupFetchResponse(json(200, {}))

    const call = apiGet(authClient, '/master-data/owners')

    await expect(call).rejects.toEqual(new ApiError('signInExpired'))
    expect(fetchStub).not.toHaveBeenCalled()
  })
})

describe('apiPost', () => {
  const sku = { code: 'hf-20417', productLine: 'OUTERWEAR', cartonQuantity: 6, palletQuantity: 200 }

  it('sends the body as JSON to the path for the owner, with a token', async () => {
    const { authClient } = signIn()
    const fetchStub = setupFetchResponse(json(201, { ownerId: 1, code: 'HF-20417' }))

    await apiPost(authClient, '/master-data/skus', 1, sku)

    expect(fetchStub).toHaveBeenCalledExactlyOnceWith(
      'https://api.throughline.example/master-data/skus',
      expect.objectContaining({
        method: 'POST',
        headers: { Authorization: 'Bearer token-1', owner_id: '1', 'Content-Type': 'application/json' },
        body: JSON.stringify(sku),
      }),
    )
  })

  it('returns the body when the API answers 201', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(201, { ownerId: 1, code: 'HF-20417' }))

    const body = await apiPost(authClient, '/master-data/skus', 1, sku)

    expect(body).toEqual({ ownerId: 1, code: 'HF-20417' })
  })

  it.each([400, 409])('throws refused with each field\'s reasons when the API answers %i', async (status) => {
    const { authClient } = signIn()
    setupFetchResponse(
      json(status, {
        title: 'One or more validation errors occurred',
        status,
        errors: {
          code: ['SKU code must be 50 characters or fewer.'],
          palletQuantity: ['Pallet quantity must be a whole number of cartons, more than one carton.'],
        },
      }),
    )

    const call = apiPost(authClient, '/master-data/skus', 1, sku)

    await expect(call).rejects.toEqual(
      new ApiError('refused', {
        fieldReasons: {
          code: ['SKU code must be 50 characters or fewer.'],
          palletQuantity: ['Pallet quantity must be a whole number of cartons, more than one carton.'],
        },
      }),
    )
  })

  it('throws refused with the reason when the API names no field', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(400, { status: 400, detail: 'Failed to read parameter "AddSkuCommand command".' }))

    const call = apiPost(authClient, '/master-data/skus', 1, sku)

    await expect(call).rejects.toEqual(
      new ApiError('refused', { reason: 'Failed to read parameter "AddSkuCommand command".' }),
    )
  })

  it('throws no response with the trace ID when the API answers 500 with one', async () => {
    const { authClient } = signIn()
    setupFetchResponse(json(500, { status: 500, traceId: '00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01' }))

    const call = apiPost(authClient, '/master-data/skus', 1, sku)

    await expect(call).rejects.toEqual(
      new ApiError('didNotRespond', { reference: '4bf92f3577b34da6a3ce929d0e0e4736' }),
    )
  })
})
