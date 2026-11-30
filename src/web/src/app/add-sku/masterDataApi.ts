import type { IPublicClientApplication } from '@azure/msal-browser'
import { apiGet, apiPost } from '../../lib/api'

/** An owner the signed-in person may add SKUs for. */
export type Owner = {
  ownerId: number
  name: string
}

/** The owners the signed-in person may add SKUs for, sorted by name. Throws `ApiError` if the call fails. */
export async function getOwners(authClient: IPublicClientApplication): Promise<Owner[]> {
  const { owners } = await apiGet<{ owners: Owner[] }>(authClient, '/master-data/owners')

  return owners
}

/** One of an owner's product lines, which every SKU belongs to. */
export type ProductLine = {
  code: string
  name: string
}

/** An owner's product lines, sorted by name. Throws `ApiError` if the call fails. */
export async function getProductLines(authClient: IPublicClientApplication, ownerId: number): Promise<ProductLine[]> {
  const { productLines } = await apiGet<{ productLines: ProductLine[] }>(
    authClient,
    '/master-data/product-lines',
    ownerId,
  )

  return productLines
}

/** A SKU to add to the item master, as `POST /master-data/skus` takes it. */
export type AddSkuRequest = {
  code: string
  productLine: string
  isLotTracked: boolean
  isExpirationTracked: boolean
  cartonQuantity: number
  palletQuantity: number
}

/** A SKU the item master added. */
export type AddedSku = {
  /** The code as stored: in capitals, without surrounding spaces. */
  code: string
}

/**
 * Adds a SKU to the item master for one owner. Throws `ApiError`: refused, with the API's reasons, when it's
 * invalid or the owner already has its code.
 */
export async function addSku(
  authClient: IPublicClientApplication,
  ownerId: number,
  request: AddSkuRequest,
): Promise<AddedSku> {
  return apiPost<AddedSku>(authClient, '/master-data/skus', ownerId, request)
}
