import { useMsal } from '@azure/msal-react'
import {
  Button,
  Field,
  Input,
  type InputOnChangeData,
  MessageBar,
  MessageBarBody,
  Select,
  Spinner,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import { skipToken, useMutation, useQuery } from '@tanstack/react-query'
import { type ChangeEvent, useEffect, useRef, useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import type { ApiError } from '../../lib/api'
import { useReportAccessProblem } from '../layout/accessProblem'
import { LoadFailed } from '../layout/LoadFailed'
import { type Owner, addSku, getProductLines } from './masterDataApi'
import { type SkuFormValues, emptySkuForm, skuFieldLabels, skuFieldRules, toAddSkuRequest } from './skuFormFields'
import { YesNoField } from './YesNoField'

const useStyles = makeStyles({
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalL },
  fields: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalL,
    minWidth: 0,
    margin: 0,
    padding: 0,
    border: 'none',
  },
  pair: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: tokens.spacingVerticalL },
  secondLine: { display: 'block', marginTop: tokens.spacingVerticalXS, color: tokens.colorNeutralForeground2 },
  actions: { display: 'flex' },
})

/** The banner at the top of the form, which stays until the next press of Add SKU. */
type Banner =
  | { kind: 'refused'; reasons: string[] }
  | { kind: 'added'; code: string; ownerName: string }
  | { kind: 'didNotRespond'; reference: string | undefined }

type FieldName = keyof SkuFormValues

/** Where focus goes once Throughline answers the add, as the form is locked, and focus lost, while it waits. */
type FocusTarget = FieldName | 'addSku'

/** The form's fields, top to bottom. */
const fieldOrder = Object.keys(skuFieldLabels).filter(isField)

function isField(name: string): name is FieldName {
  return Object.hasOwn(skuFieldLabels, name)
}

type SkuFormProps = {
  /** The owners the person may act for; at least one. */
  owners: Owner[]
}

/**
 * Keeps only the digits the person types into a quantity box, so the API always gets a whole number, and keeps the
 * cursor where it was when a character is dropped.
 */
function keepDigits(event: ChangeEvent<HTMLInputElement>, data: InputOnChangeData): string {
  const digits = data.value.replace(/\D/g, '')
  const input = event.target
  const cursor = input.selectionStart
  const dropped = data.value.length - digits.length

  if (dropped > 0 && cursor !== null) {
    // React writes the value back after this handler, so the cursor is put back once it has
    requestAnimationFrame(() => input.setSelectionRange(cursor - dropped, cursor - dropped))
  }

  return digits
}

/** The Add SKU form for one of `owners`: the owner, that owner's product lines and the SKU's details (#89). */
export function SkuForm({ owners }: SkuFormProps) {
  const styles = useStyles()
  const { instance } = useMsal()
  const reportAccessProblem = useReportAccessProblem()
  const [chosenOwnerId, setChosenOwnerId] = useState<number | null>(null)
  const [banner, setBanner] = useState<Banner | null>(null)
  const focusTarget = useRef<FocusTarget | null>(null)
  const addSkuButton = useRef<HTMLButtonElement | null>(null)
  const { control, handleSubmit, reset, setError, setFocus, setValue } = useForm<SkuFormValues>({
    defaultValues: emptySkuForm,
  })

  // One owner is chosen already; with several, the person chooses
  const ownerId = owners.length === 1 ? (owners[0]?.ownerId ?? null) : chosenOwnerId
  const owner = owners.find((o) => o.ownerId === ownerId)

  const productLines = useQuery({
    queryKey: ['productLines', ownerId],
    queryFn: ownerId === null ? skipToken : () => getProductLines(instance, ownerId),
  })

  useEffect(() => {
    const kind = productLines.error?.kind

    if (kind === 'signInExpired' || kind === 'noAccess') {
      reportAccessProblem(kind)
    }
  }, [productLines.error, reportAccessProblem])

  const adding = useMutation({
    mutationFn: ({ owner, values }: { owner: Owner; values: SkuFormValues }) =>
      addSku(instance, owner.ownerId, toAddSkuRequest(values)),
  })

  // Focus moves once the form is unlocked, since a disabled field can't take it. Each answer sets a new banner, and
  // the lock may lift before or after it does, so whichever render comes last moves focus.
  useEffect(() => {
    const target = focusTarget.current

    if (target === null || adding.isPending) {
      return
    }

    if (target === 'addSku') {
      addSkuButton.current?.focus()
    } else {
      setFocus(target)
    }

    focusTarget.current = null
  }, [banner, adding.isPending, setFocus])

  // Try again shows the product lines loading again while they reload
  const loadFailure =
    productLines.error?.kind === 'didNotRespond' && !productLines.isFetching ? productLines.error : null

  if (loadFailure !== null) {
    // Only what's drawn changes: everything entered stays in the form for when the product lines come back
    return (
      <LoadFailed
        message={`Throughline didn't respond, so the product lines for ${owner?.name} couldn't be loaded.`}
        reference={loadFailure.reference}
        onTryAgain={() => void productLines.refetch()}
      />
    )
  }

  const chooseOwner = (value: string) => {
    setChosenOwnerId(Number(value))
    // Only the product line depends on the owner (A4)
    setValue('productLine', '')
  }

  const showRefusal = (error: ApiError) => {
    const unplaced: string[] = []

    for (const [field, reasons] of Object.entries(error.fieldReasons)) {
      if (isField(field)) {
        setError(field, { type: 'api', message: reasons.join(' ') })
      } else {
        // A field the form doesn't have can't hold its reason, so the banner does
        unplaced.push(...reasons)
      }
    }

    setBanner({ kind: 'refused', reasons: error.reason === undefined ? unplaced : [...unplaced, error.reason] })
    focusTarget.current = fieldOrder.find((field) => field in error.fieldReasons) ?? 'addSku'
  }

  const send = async (values: SkuFormValues) => {
    // Add SKU is disabled until an owner is chosen
    if (owner === undefined) {
      return
    }

    setBanner(null)

    try {
      const added = await adding.mutateAsync({ owner, values })

      // The owner stays chosen for the next SKU (A3)
      reset(emptySkuForm)
      setBanner({ kind: 'added', code: added.code, ownerName: owner.name })
      focusTarget.current = 'productLine'
    } catch (error) {
      // Every call to Throughline throws ApiError (api.ts)
      const failure = error as ApiError

      if (failure.kind === 'signInExpired' || failure.kind === 'noAccess') {
        reportAccessProblem(failure.kind)
      } else if (failure.kind === 'refused') {
        showRefusal(failure)
      } else {
        setBanner({ kind: 'didNotRespond', reference: failure.reference })
        focusTarget.current = 'addSku'
      }
    }
  }

  return (
    <form
      className={styles.form}
      noValidate
      onSubmit={(event) => void handleSubmit(send, () => setBanner({ kind: 'refused', reasons: [] }))(event)}
    >
      {/* Multiline: a banner can carry a second line, such as the reference */}
      {banner?.kind === 'refused' && (
        <MessageBar intent="error" layout="multiline">
          <MessageBarBody>
            The SKU wasn't added. Correct the fields marked below and try again.
            {banner.reasons.map((reason) => (
              <span key={reason} className={styles.secondLine}>{reason}</span>
            ))}
          </MessageBarBody>
        </MessageBar>
      )}
      {/* Polite: Fluent reads every intent but info out assertively unless told otherwise */}
      {banner?.kind === 'added' && (
        <MessageBar intent="success" layout="multiline" politeness="polite">
          <MessageBarBody>
            SKU <strong>{banner.code}</strong> added for {banner.ownerName}.
          </MessageBarBody>
        </MessageBar>
      )}
      {banner?.kind === 'didNotRespond' && (
        <MessageBar intent="error" layout="multiline">
          <MessageBarBody>
            Throughline didn't respond, so the SKU may not have been added. Your entries are kept; try again.
            {banner.reference !== undefined && (
              <span className={styles.secondLine}>Reference: {banner.reference}</span>
            )}
          </MessageBarBody>
        </MessageBar>
      )}
      <Field label="Owner" required>
        <Select
          value={ownerId === null ? '' : String(ownerId)}
          disabled={adding.isPending}
          onChange={(_, data) => chooseOwner(data.value)}
        >
          {owners.length > 1 && <option value="" disabled>Choose an owner</option>}
          {owners.map((o) => (
            <option key={o.ownerId} value={o.ownerId}>{o.name}</option>
          ))}
        </Select>
      </Field>
      {/* Locked while the add waits for an answer, so it can't be sent twice by accident (A2) */}
      <fieldset className={styles.fields} disabled={ownerId === null || adding.isPending}>
        <Controller
          name="productLine"
          control={control}
          rules={skuFieldRules.productLine}
          render={({ field, fieldState }) => (
            <Field label={skuFieldLabels.productLine} required validationMessage={fieldState.error?.message ?? null}>
              {/* Lines already loaded for this owner show at once, even while they refresh */}
              {productLines.data === undefined && productLines.isFetching ? (
                <Select disabled value="">
                  <option value="">Loading product lines…</option>
                </Select>
              ) : (
                <Select
                  ref={field.ref}
                  name={field.name}
                  value={field.value}
                  onChange={(_, data) => field.onChange(data.value)}
                  onBlur={field.onBlur}
                >
                  <option value="" disabled>Choose a product line</option>
                  {productLines.data?.map((line) => (
                    <option key={line.code} value={line.code}>{`${line.name} (${line.code})`}</option>
                  ))}
                </Select>
              )}
            </Field>
          )}
        />
        <Controller
          name="code"
          control={control}
          rules={skuFieldRules.code}
          render={({ field, fieldState }) => (
            <Field
              label={skuFieldLabels.code}
              required
              validationMessage={fieldState.error?.message ?? null}
              hint={fieldState.error === undefined ? 'Up to 50 characters. Saved in capitals.' : null}
            >
              <Input
                ref={field.ref}
                name={field.name}
                value={field.value}
                onChange={(_, data) => field.onChange(data.value)}
                onBlur={field.onBlur}
              />
            </Field>
          )}
        />
        <div className={styles.pair}>
          <YesNoField name="isLotTracked" control={control} />
          <YesNoField name="isExpirationTracked" control={control} />
        </div>
        <div className={styles.pair}>
          <Controller
            name="cartonQuantity"
            control={control}
            rules={skuFieldRules.cartonQuantity}
            render={({ field, fieldState }) => (
              <Field
                label={skuFieldLabels.cartonQuantity}
                required
                validationMessage={fieldState.error?.message ?? null}
                hint={fieldState.error === undefined ? 'Units in one carton.' : null}
              >
                <Input
                  ref={field.ref}
                  name={field.name}
                  inputMode="numeric"
                  contentAfter="units"
                  value={field.value}
                  onChange={(event, data) => field.onChange(keepDigits(event, data))}
                  onBlur={field.onBlur}
                />
              </Field>
            )}
          />
          <Controller
            name="palletQuantity"
            control={control}
            rules={skuFieldRules.palletQuantity}
            render={({ field, fieldState }) => (
              <Field
                label={skuFieldLabels.palletQuantity}
                required
                validationMessage={fieldState.error?.message ?? null}
                hint={fieldState.error === undefined ? 'A whole number of cartons, more than one carton.' : null}
              >
                <Input
                  ref={field.ref}
                  name={field.name}
                  inputMode="numeric"
                  contentAfter="units"
                  value={field.value}
                  onChange={(event, data) => field.onChange(keepDigits(event, data))}
                  onBlur={field.onBlur}
                />
              </Field>
            )}
          />
        </div>
      </fieldset>
      <div className={styles.actions}>
        <Button
          // A callback, as Fluent's Button can draw a button or a link and so types an object ref for neither
          ref={(element: HTMLButtonElement | null) => {
            addSkuButton.current = element
          }}
          appearance="primary"
          type="submit"
          disabled={ownerId === null || adding.isPending}
          icon={adding.isPending ? <Spinner size="tiny" /> : null}
        >
          {adding.isPending ? 'Adding…' : 'Add SKU'}
        </Button>
      </div>
    </form>
  )
}
