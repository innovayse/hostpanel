<script setup lang="ts">
/**
 * Full-page form for creating or editing a tax rule.
 *
 * Detects edit mode from the route params and loads the rule when editing; create and edit share the same fields. A rule
 * covers a country, or one region of it, at a rate in percent, for one kind of client; the "Default rule" country choice makes
 * the rule the one used where no other matches, and such a rule has no region. Asks before leaving with unsaved edits; a refused save
 * shows the API's sentence under the form and on the field it names, a saved rule returns to the list.
 */
import { computed, reactive, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import EntityFormShell from '@/components/forms/EntityFormShell.vue'
import UiCountrySelect from '@/components/ui/UiCountrySelect.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiSchemaForm from '@/components/ui/UiSchemaForm.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { NUMERIC_ID_ROUTE_KEY, useEntityForm } from '@/composables/useEntityForm'
import { MAX_PERCENT, TAX_RATE_STEP, TAX_RULE_NAME_MAX_LENGTH, TAX_RULE_REGION_MAX_LENGTH } from '@/lib/limits'
import { AppRoute } from '@/lib/routes'
import { useTaxRulesStore } from '@/stores/taxRules'
import { TaxRuleAudience, TaxType } from '@/types/taxrule'
import type { SaveTaxRulePayload, TaxRuleDto } from '@/types/taxrule'
import schema from '@/views/TaxRuleFormView.schema'

const { t } = useI18n()

/** Tax rules store: loads, creates and updates the rule. */
const store = useTaxRulesStore()

/** The help lines under the fields, by field key. */
const hints = computed<Record<string, string>>(() => ({
  country: t('taxRules.form.country.hint'),
  region: t('taxRules.form.region.hint'),
  appliesTo: t('taxRules.form.appliesTo.hint'),
  isEnabled: t('taxRules.form.enabled.hint'),
}))

/** The tax type choices. */
const typeOptions = computed(() =>
  Object.values(TaxType).map((value) => ({ value, label: t(`taxRules.types.${value}`) })),
)

/** The audience choices. */
const audienceOptions = computed(() =>
  Object.values(TaxRuleAudience).map((value) => ({ value, label: t(`taxRules.audiences.${value}`) })),
)

/**
 * The form state; any change marks the form dirty. Country is null until the operator chooses, an empty string for the default
 * rule; region is an empty string for a country-wide rule.
 */
const form = reactive<{
  name: string
  country: string | null
  region: string
  ratePercent: number
  isEnabled: boolean
  type: TaxType
  appliesTo: TaxRuleAudience
}>({
  name: '',
  country: null,
  region: '',
  ratePercent: 0,
  isEnabled: true,
  type: TaxType.Vat,
  appliesTo: TaxRuleAudience.All,
})

/** Whether the operator chose the default rule, the one used where no other matches. */
const isDefaultRule = computed<boolean>(() => form.country === '')

// A default rule has no region, so choosing it clears whatever region was typed.
watch(isDefaultRule, (isDefault) => {
  if (isDefault) {
    form.region = ''
  }
})

/** Whether the question "which country, or the default rule" is still unanswered; the rule cannot be saved until it is. */
const countryUnchosen = computed<boolean>(() => form.country === null)

/**
 * Copies a stored rule into the form; a missing region becomes an empty string.
 *
 * @param rule - The stored rule.
 */
const populate = (rule: TaxRuleDto): void => {
  form.name = rule.name
  form.country = rule.country ?? ''
  form.region = rule.region ?? ''
  form.ratePercent = rule.ratePercent
  form.isEnabled = rule.isEnabled
  form.type = rule.type
  form.appliesTo = rule.appliesTo
}

/**
 * Builds the payload from the form: trimmed text, and no region for a country-wide rule.
 *
 * @returns The create / update payload.
 */
const build = (): SaveTaxRulePayload => ({
  name: form.name.trim(),
  country: form.country || null,
  region: form.region.trim() || null,
  ratePercent: form.ratePercent,
  isEnabled: form.isEnabled,
  type: form.type,
  appliesTo: form.appliesTo,
})

/** The create / edit flow: loading, saving, the dirty flag. */
const flow = useEntityForm<TaxRuleDto, SaveTaxRulePayload, number>({ store, routeKey: NUMERIC_ID_ROUTE_KEY, form, listPath: AppRoute.SettingsTaxRules, populate, build })
</script>

<template>
  <EntityFormShell
    testid="tax-rule"
    :title="flow.isEditMode.value ? t('taxRules.form.editTitle') : t('taxRules.addRule')"
    :save-label="flow.isEditMode.value ? t('shared.save') : t('shared.create')"
    :loading="flow.loadingEntry.value"
    :saving="flow.saving.value"
    :dirty="flow.isDirty.value"
    :save-disabled="countryUnchosen"
    :error="flow.saveError.value"
    :load-error="flow.loadError.value"
    @retry="flow.reload"
    @save="flow.save"
    @cancel="flow.cancel"
  >
    <UiSchemaForm :columns="schema.columns" :loading="flow.loadingEntry.value" :errors="store.fieldErrors" :hints="hints">
      <template #field-name="{ id }">
        <UiInput
          :id="id"
          v-model="form.name"
          type="text"
          :maxlength="TAX_RULE_NAME_MAX_LENGTH"
          :placeholder="t('taxRules.form.name.placeholder')"
          data-testid="tax-rule-form-name"
        />
      </template>

      <template #field-country>
        <UiCountrySelect
          v-model="form.country"
          :none-label="t('taxRules.defaultRule')"
          :placeholder="t('taxRules.form.country.placeholder')"
          data-testid="tax-rule-form-country"
        />
      </template>

      <template #field-region="{ id }">
        <UiInput
          :id="id"
          v-model="form.region"
          type="text"
          :maxlength="TAX_RULE_REGION_MAX_LENGTH"
          :disabled="isDefaultRule"
          :placeholder="t('taxRules.form.region.placeholder')"
          data-testid="tax-rule-form-region"
        />
      </template>

      <template #field-ratePercent>
        <UiNumberInput
          v-model="form.ratePercent"
          :min="0"
          :max="MAX_PERCENT"
          :step="TAX_RATE_STEP"
          :placeholder="t('taxRules.form.rate.placeholder')"
          data-testid="tax-rule-form-rate"
        />
      </template>

      <template #field-type>
        <UiSelect v-model="form.type" :options="typeOptions" :placeholder="t('taxRules.form.type.placeholder')" data-testid="tax-rule-form-type" />
      </template>

      <template #field-appliesTo>
        <UiSelect
          v-model="form.appliesTo"
          :options="audienceOptions"
          :placeholder="t('taxRules.form.appliesTo.placeholder')"
          data-testid="tax-rule-form-applies-to"
        />
      </template>

      <template #field-isEnabled="{ id }">
        <UiToggle :id="id" v-model="form.isEnabled" data-testid="tax-rule-form-enabled" />
      </template>
    </UiSchemaForm>
  </EntityFormShell>
</template>
