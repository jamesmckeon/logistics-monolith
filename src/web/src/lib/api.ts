import { InteractionRequiredAuthError, type IPublicClientApplication } from '@azure/msal-browser'
import { env } from '../config/env'

/** How long a call waits for Throughline before it counts as not having responded. */
const timeoutMs = 30_000

/**
 * Why a call to Throughline failed. A screen hands sign-in expired and no access to the app-wide pages, shows the
 * API's reasons for a refusal, and shows its own "didn't respond" message.
 */
export type ApiErrorKind = 'signInExpired' | 'noAccess' | 'refused' | 'didNotRespond'

/** What a failed call carries beyond its kind; each part applies only to some kinds. */
export type ApiErrorDetails = {
  /** For didn't respond: the trace ID support searches the logs by, when the server gave one. */
  reference?: string | undefined
  /** For refused: the API's reasons, by the JSON property name of the field each is about. */
  fieldReasons?: Readonly<Record<string, readonly string[]>>
  /** For refused: the API's reason when it names no field. */
  reason?: string | undefined
}

/** A failed call to Throughline: what went wrong, and what the API said about it. */
export class ApiError extends Error {
  readonly kind: ApiErrorKind
  readonly reference: string | undefined
  readonly fieldReasons: Readonly<Record<string, readonly string[]>>
  readonly reason: string | undefined

  constructor(kind: ApiErrorKind, details: ApiErrorDetails = {}) {
    super(`Throughline call failed: ${kind}`)
    this.name = 'ApiError'
    this.kind = kind
    this.reference = details.reference
    this.fieldReasons = details.fieldReasons ?? {}
    this.reason = details.reason
  }
}

// Every query's and mutation's error is an ApiError, since every call goes through this module
declare module '@tanstack/react-query' {
  interface Register {
    defaultError: ApiError
  }
}

/**
 * Reads `path` from this environment's API as the signed-in person, for `ownerId` when the route is owner-scoped.
 * Throws `ApiError` if it fails.
 */
export async function apiGet<T>(authClient: IPublicClientApplication, path: string, ownerId?: number): Promise<T> {
  const response = await send(authClient, path, ownerId, { method: 'GET' })

  return readBody<T>(response)
}

/**
 * Sends `body` to `path` as the signed-in person, for `ownerId`. Throws `ApiError`: refused, with the API's reasons,
 * when the API answers 400 or 409.
 */
export async function apiPost<T>(
  authClient: IPublicClientApplication,
  path: string,
  ownerId: number,
  body: unknown,
): Promise<T> {
  const response = await send(authClient, path, ownerId, { method: 'POST', body })

  if (response.status === 400 || response.status === 409) {
    throw await readRefusal(response)
  }

  return readBody<T>(response)
}

type Request = { method: 'GET' } | { method: 'POST'; body: unknown }

/** Makes the call with a token; throws `ApiError` when there's no answer or the API answers 401 or 403. */
async function send(
  authClient: IPublicClientApplication,
  path: string,
  ownerId: number | undefined,
  request: Request,
): Promise<Response> {
  const token = await getToken(authClient)
  let response: Response

  try {
    response = await fetch(`${env.apiUrl}${path}`, {
      method: request.method,
      // The owner is never in the path: owner-scoped routes read it from this header (ADR-0003)
      headers: {
        Authorization: `Bearer ${token}`,
        ...(ownerId === undefined ? {} : { owner_id: String(ownerId) }),
        ...(request.method === 'POST' ? { 'Content-Type': 'application/json' } : {}),
      },
      ...(request.method === 'POST' ? { body: JSON.stringify(request.body) } : {}),
      signal: AbortSignal.timeout(timeoutMs),
    })
  } catch {
    // No connection or the timeout: the request may never have reached the server, so there's no reference
    throw new ApiError('didNotRespond')
  }

  if (response.status === 401) {
    throw new ApiError('signInExpired')
  }

  if (response.status === 403) {
    throw new ApiError('noAccess')
  }

  return response
}

/** The body of a successful answer; any other answer is didn't respond, with the server's reference. */
async function readBody<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const { traceId } = await readProblem(response)

    throw new ApiError('didNotRespond', { reference: traceIdFrom(traceId) })
  }

  try {
    return (await response.json()) as T
  } catch {
    throw new ApiError('didNotRespond')
  }
}

async function getToken(authClient: IPublicClientApplication): Promise<string> {
  const account = authClient.getActiveAccount()

  if (account === null) {
    throw new ApiError('signInExpired')
  }

  try {
    const result = await authClient.acquireTokenSilent({ scopes: [env.apiScope], account })
    return result.accessToken
  } catch (error) {
    // MSAL can't renew the token without the person, so their sign-in has in effect expired
    if (error instanceof InteractionRequiredAuthError) {
      throw new ApiError('signInExpired')
    }

    throw new ApiError('didNotRespond')
  }
}

/**
 * A refusal's reasons from its problem details: field reasons under `errors`, keyed by JSON property name, or one
 * reason in `detail` when a reason names no field (`ResultProblemMapper`, `GlobalExceptionHandler`).
 */
async function readRefusal(response: Response): Promise<ApiError> {
  const { errors, detail } = await readProblem(response)
  const fieldReasons: Record<string, string[]> = {}

  if (typeof errors === 'object' && errors !== null) {
    for (const [field, reasons] of Object.entries(errors)) {
      if (Array.isArray(reasons)) {
        fieldReasons[field] = reasons.filter((reason): reason is string => typeof reason === 'string')
      }
    }
  }

  return new ApiError('refused', { fieldReasons, reason: typeof detail === 'string' ? detail : undefined })
}

/**
 * The trace ID from a problem-details `traceId`. ASP.NET Core sends the whole trace header
 * (`00-<trace ID>-<span ID>-<flags>`); support searches the logs by the trace ID alone. A value in any other form is
 * kept as sent.
 */
function traceIdFrom(traceId: unknown): string | undefined {
  if (typeof traceId !== 'string') {
    return undefined
  }

  return /^[0-9a-f]{2}-([0-9a-f]{32})-[0-9a-f]{16}-[0-9a-f]{2}$/.exec(traceId)?.[1] ?? traceId
}

/** A problem-details body's members, or none when the body isn't a JSON object. */
async function readProblem(response: Response): Promise<Partial<Record<string, unknown>>> {
  try {
    const body: unknown = await response.json()

    return typeof body === 'object' && body !== null ? { ...body } : {}
  } catch {
    return {}
  }
}
