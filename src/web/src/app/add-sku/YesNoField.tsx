import { Field, Radio, RadioGroup } from '@fluentui/react-components'
import { type Control, Controller } from 'react-hook-form'
import { type SkuFormValues, skuFieldLabels, skuFieldRules } from './skuFormFields'

type YesNoFieldProps = {
  name: 'isLotTracked' | 'isExpirationTracked'
  control: Control<SkuFormValues>
}

/** A required Yes/No choice that starts unanswered, with its reason under it when it's missing. */
export function YesNoField({ name, control }: YesNoFieldProps) {
  return (
    <Controller
      name={name}
      control={control}
      rules={skuFieldRules[name]}
      render={({ field, fieldState }) => (
        <Field label={skuFieldLabels[name]} required validationMessage={fieldState.error?.message ?? null}>
          <RadioGroup
            layout="horizontal"
            name={field.name}
            value={field.value}
            onChange={(_, data) => field.onChange(data.value)}
            onBlur={field.onBlur}
          >
            {/* The first option takes the field's ref, so a refused Add SKU can move focus here */}
            <Radio value="yes" label="Yes" input={{ ref: field.ref }} />
            <Radio value="no" label="No" />
          </RadioGroup>
        </Field>
      )}
    />
  )
}
