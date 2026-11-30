import type { AddSkuRequest } from './masterDataApi'

/** A Yes/No answer, or none yet: lot- and expiry-tracked start unanswered. */
export type YesNo = 'yes' | 'no' | ''

/**
 * What the person has entered on the Add SKU form, keyed by the add request's JSON property names so the API's
 * field reasons land on the right field. Nothing chosen or typed yet is an empty string.
 */
export type SkuFormValues = {
  productLine: string
  code: string
  isLotTracked: YesNo
  isExpirationTracked: YesNo
  cartonQuantity: string
  palletQuantity: string
}

/** The form with nothing entered. */
export const emptySkuForm: SkuFormValues = {
  productLine: '',
  code: '',
  isLotTracked: '',
  isExpirationTracked: '',
  cartonQuantity: '',
  palletQuantity: '',
}

/** Each field's label, declared once for the label on screen and its "is required." message. */
export const skuFieldLabels = {
  productLine: 'Product line',
  code: 'SKU code',
  isLotTracked: 'Lot-tracked',
  isExpirationTracked: 'Expiry-tracked',
  cartonQuantity: 'Carton quantity',
  palletQuantity: 'Pallet quantity',
} as const satisfies Record<keyof SkuFormValues, string>

type RequiredRule = { validate: (value: string) => true | string }

// The screen checks only that each field is filled in; every other rule is the API's (docs/conventions.md).
// Surrounding spaces don't count, since the API removes them from the code.
function required(field: keyof SkuFormValues): RequiredRule {
  return { validate: (value) => value.trim() !== '' || `${skuFieldLabels[field]} is required.` }
}

/** Each field's required rule, for React Hook Form. */
export const skuFieldRules = {
  productLine: required('productLine'),
  code: required('code'),
  isLotTracked: required('isLotTracked'),
  isExpirationTracked: required('isExpirationTracked'),
  cartonQuantity: required('cartonQuantity'),
  palletQuantity: required('palletQuantity'),
} as const satisfies Record<keyof SkuFormValues, RequiredRule>

/**
 * The add request for what the person entered, once every field is filled in. The API trims the code and judges every
 * value; quantity boxes hold only digits.
 */
export function toAddSkuRequest(values: SkuFormValues): AddSkuRequest {
  return {
    code: values.code,
    productLine: values.productLine,
    isLotTracked: values.isLotTracked === 'yes',
    isExpirationTracked: values.isExpirationTracked === 'yes',
    cartonQuantity: Number(values.cartonQuantity),
    palletQuantity: Number(values.palletQuantity),
  }
}
