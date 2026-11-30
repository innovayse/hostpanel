<script setup lang="ts">
/**
 * Full-page form for creating or editing a configured currency.
 *
 * Edit mode comes from the route's `code` param, through the shared create / edit flow (`useEntityForm` and
 * `EntityFormShell`), which loads the currency from the currencies store and asks before leaving with unsaved edits. The
 * code is editable only on creation; the rate and the enabled switch are fixed for the base currency, since a base is always
 * worth exactly one unit of itself and cannot be switched off. Changing the rate of a currency pins it (the daily update
 * skips it), which the rate hint says. A refused save shows the API's sentence under the form, a saved currency returns to the
 * list.
 */
import { computed, reactive, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import EntityFormShell from '@/components/forms/EntityFormShell.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiSchemaForm from '@/components/ui/UiSchemaForm.vue'
import UiText from '@/components/ui/UiText.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { useEntityForm } from '@/composables/useEntityForm'
import type { EntityRouteKey } from '@/composables/useEntityForm'
import { CURRENCY_CODE_LENGTH, CURRENCY_MAX_DECIMALS, EXCHANGE_RATE_STEP } from '@/lib/limits'
import { formatAffixed } from '@/lib/money'
import { AppRoute } from '@/lib/routes'
import { useCurrenciesStore } from '@/stores/currencies'
import type { CurrencyDto, SaveCurrencyPayload } from '@/types/currency'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import schema from '@/views/CurrencyFormView.schema'

const { t } = useI18n()

/** Amount the live format sample is drawn with. */
const SAMPLE_AMOUNT = 2.99

/** Rate every base currency is worth against itself. */
const BASE_RATE = 1

/** A currency is addressed by its ISO code in the route, not by a numeric id. */
const CURRENCY_ROUTE_KEY: EntityRouteKey<string> = { param: 'code', parse: String, notFound: 'currencies.form.notFound' }

/** Currencies store: reads the stored currency and creates or updates it. */
const store = useCurrenciesStore()

/** Whether the edited currency is the base one. */
const isBase = ref(false)

/** The form state; any change marks the form dirty. The code is editable only on creation. */
const form = reactive({
  code: '',
  numeric: '',
  prefix: '',
  suffix: '',
  decimals: 2,
  rateToBase: BASE_RATE,
  isEnabled: true,
})

/** Help lines of the form's fields, by field key of the schema. */
const hints = computed<Record<string, string>>(() => ({
  rateToBase: isBase.value ? t('currencies.form.rateToBaseBaseHint') : t('currencies.form.rateToBasePinHint'),
  isEnabled: isBase.value ? t('currencies.form.enabled.baseHint') : t('currencies.form.enabled.hint'),
}))

/** Live sample of how an amount renders with the current prefix, suffix and decimals. */
const formatSample = computed<string>(() =>
  formatAffixed(SAMPLE_AMOUNT, { prefix: form.prefix, suffix: form.suffix, decimals: form.decimals }))

/**
 * Copies a stored currency into the form.
 *
 * @param currency - The stored currency.
 */
const populate = (currency: CurrencyDto): void => {
  isBase.value = currency.isBase
  form.code = currency.code
  form.numeric = currency.numeric
  form.prefix = currency.prefix
  form.suffix = currency.suffix
  form.decimals = currency.decimals
  form.rateToBase = currency.rateToBase
  form.isEnabled = currency.isEnabled
}

/**
 * Builds the payload from the form: the code and the numeric code trimmed.
 *
 * @returns The create / update payload.
 */
const build = (): SaveCurrencyPayload => ({
  code: form.code.trim(),
  numeric: form.numeric.trim(),
  prefix: form.prefix,
  suffix: form.suffix,
  decimals: form.decimals,
  rateToBase: form.rateToBase,
  isEnabled: form.isEnabled,
})

/** The create / edit flow: loading, saving, the dirty flag. */
const flow = useEntityForm<CurrencyDto, SaveCurrencyPayload, string>({
  store, routeKey: CURRENCY_ROUTE_KEY, form, listPath: AppRoute.SettingsCurrencies, populate, build,
})
</script>

<template>
  <EntityFormShell
    testid="currency"
    :title="flow.isEditMode.value ? t('currencies.form.editTitle') : t('currencies.addCurrency')"
    :save-label="flow.isEditMode.value ? t('shared.save') : t('shared.create')"
    :loading="flow.loadingEntry.value"
    :saving="flow.saving.value"
    :dirty="flow.isDirty.value"
    :error="flow.saveError.value"
    :load-error="flow.loadError.value"
    @retry="flow.reload"
    @save="flow.save"
    @cancel="flow.cancel"
  >
    <UiSchemaForm :columns="schema.columns" :loading="flow.loadingEntry.value" :hints="hints" data-testid="currency-form" @submit="flow.save">
      <template #field-code="{ id, describedby }">
        <UiInput
          :id="id"
          v-model="form.code"
          required
          :disabled="flow.isEditMode.value"
          :aria-describedby="describedby"
          :maxlength="CURRENCY_CODE_LENGTH"
          :placeholder="t('currencies.form.code.placeholder')"
          data-testid="currency-form-code"
          class="uppercase"
        />
      </template>

      <template #field-numeric="{ id, describedby }">
        <UiInput
          :id="id"
          v-model="form.numeric"
          required
          :aria-describedby="describedby"
          :maxlength="CURRENCY_CODE_LENGTH"
          :placeholder="t('currencies.form.numeric.placeholder')"
          data-testid="currency-form-numeric"
        />
      </template>

      <template #field-prefix="{ id, describedby }">
        <UiInput
          :id="id"
          v-model="form.prefix"
          :aria-describedby="describedby"
          :placeholder="t('currencies.form.prefix.placeholder')"
          data-testid="currency-form-prefix"
        />
      </template>

      <template #field-suffix="{ id, describedby }">
        <UiInput
          :id="id"
          v-model="form.suffix"
          :aria-describedby="describedby"
          :placeholder="t('currencies.form.suffix.placeholder')"
          data-testid="currency-form-suffix"
        />
      </template>

      <template #field-sample>
        <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm" data-testid="currency-form-sample">
          {{ t('currencies.form.formatSample', { sample: formatSample }) }}
        </UiText>
      </template>

      <template #field-decimals>
        <UiNumberInput
          v-model="form.decimals"
          :min="0"
          :max="CURRENCY_MAX_DECIMALS"
          :step="1"
          :placeholder="t('currencies.form.decimalsPlaceholder')"
          data-testid="currency-form-decimals"
        />
      </template>

      <template #field-rateToBase>
        <UiNumberInput
          v-model="form.rateToBase"
          :min="0"
          :step="EXCHANGE_RATE_STEP"
          :disabled="isBase"
          :placeholder="t('currencies.form.rateToBasePlaceholder')"
          data-testid="currency-form-rate"
        />
      </template>

      <template #field-isEnabled>
        <!-- Shown disabled (not hidden) for the base row, so its always-on state stays visible. -->
        <UiToggle v-model="form.isEnabled" :disabled="isBase" data-testid="currency-form-enabled" />
      </template>
    </UiSchemaForm>
  </EntityFormShell>
</template>
