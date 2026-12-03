<script setup lang="ts">
/**
 * The "Currency conversion at payment" choice of the currencies page: which payment gateways may charge an
 * invoice in another enabled currency when they cannot charge the invoice's own.
 *
 * The row is the `billing.gateway.currency_conversion_modules` setting, a comma-separated list of payment
 * module ids, saved through the same draft-then-save path as every other settings row. A gateway that is
 * not ticked is never offered for a currency it cannot charge. A second row,
 * `billing.gateway.currency_conversion_max_rate_age_hours`, is the oldest exchange rate (in hours, 1 to 720) a
 * conversion accepts; an older rate refuses the conversion. A row the server never seeded is replaced by a
 * notice, because the panel cannot create settings.
 */
import { computed, toRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useSettingDraft } from '@/composables/useSettingDraft'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import SettingSaveButton from '@/components/settings/SettingSaveButton.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiCheckbox from '@/components/ui/UiCheckbox.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { BillingSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { UiCardPadding } from '@/utils/ui/card'
import { UiInputType } from '@/utils/ui/input'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiHeadingVariant, UiLabelVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** One payment gateway the operator can allow to convert. */
export interface ConvertibleGateway {
  /** The payment module id, the value stored in the setting. */
  module: string
  /** The gateway's display name. */
  name: string
}

/** Translation function. */
const { t } = useI18n()

/** Props for GatewayCurrencyConversionCard. */
const props = defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
  /** Persists one row and answers how it went; the card shows the outcome next to the list. */
  save: SettingSave
  /** The installed payment gateways. */
  gateways: ConvertibleGateway[]
}>()

/** The settings list as a ref, which is what the draft composable watches. */
const settings = toRef(props, 'settings')

/** Draft of the row; an empty row allows no gateway, the server's default. */
const draft = useSettingDraft(settings, BillingSettingKey.GatewayCurrencyConversionModules)

/** Draft of the oldest rate a conversion accepts, in hours. */
const maxAge = useSettingDraft(settings, BillingSettingKey.GatewayCurrencyConversionMaxRateAgeHours)

/** Whether the typed age is a whole number of hours from 1 to 720, the rule the server enforces. */
const maxAgeValid = computed<boolean>(() => {
  const text = maxAge.value.value.trim()
  return /^\d{1,3}$/.test(text) && Number(text) >= 1 && Number(text) <= 720
})

/** The age draft's text as a model the input binds to. */
const maxAgeModel = computed<string>({
  /**
   * The text the input shows.
   *
   * @returns The draft's edit, else the stored value.
   */
  get: () => maxAge.value.value,
  /**
   * Records an edit in the draft.
   *
   * @param next - The text the operator typed.
   */
  set: (next: string) => {
    maxAge.value.value = next
  },
})

/** The module ids the draft allows. */
const allowed = computed<string[]>(() =>
  draft.value.value.split(',').map(id => id.trim()).filter(id => id.length > 0),
)

/**
 * Ticks or unticks one gateway, writing the list back in a stable order.
 *
 * @param module - The gateway's module id.
 * @param on - Whether the gateway may convert.
 */
const toggle = (module: string, on: boolean): void => {
  const next = new Set(allowed.value)
  if (on) {
    next.add(module)
  } else {
    next.delete(module)
  }
  draft.value.value = [...next].sort().join(',')
}
</script>

<template>
  <UiCard :padding="UiCardPadding.Md" class="mb-5" data-testid="gateway-currency-conversion">
    <UiStack :gap="UiGap.Sm">
      <UiHeading :level="2" :variant="UiHeadingVariant.Section">{{ t('currencies.gatewayConversion.title') }}</UiHeading>
      <UiText :tone="UiTextTone.Secondary" :size="UiTextSize.Md">{{ t('currencies.gatewayConversion.description') }}</UiText>

      <UiAlert v-if="!draft.setting.value" :variant="UiTone.Warning" data-testid="gateway-currency-conversion-not-seeded">
        {{ t('currencies.rateProvider.notSeeded', { key: BillingSettingKey.GatewayCurrencyConversionModules }) }}
      </UiAlert>
      <UiText
        v-else-if="gateways.length === 0"
        :tone="UiTextTone.Muted"
        :size="UiTextSize.Sm"
        data-testid="gateway-currency-conversion-empty"
      >
        {{ t('currencies.gatewayConversion.empty') }}
      </UiText>
      <UiStack v-else :gap="UiGap.Sm">
        <UiLabel v-for="gateway in gateways" :key="gateway.module" :variant="UiLabelVariant.Inline">
          <UiCheckbox
            :model-value="allowed.includes(gateway.module)"
            :aria-label="gateway.name"
            :data-testid="`gateway-currency-conversion-${gateway.module}`"
            @update:model-value="toggle(gateway.module, Boolean($event))"
          />
          {{ gateway.name }}
        </UiLabel>
        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" wrap>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm" class="min-w-56 flex-1">{{ t('currencies.gatewayConversion.hint') }}</UiText>
          <SettingSaveButton
            :dirty="draft.dirty.value"
            :saving="draft.saving.value"
            data-testid="gateway-currency-conversion-save"
            @click="draft.submit(save)"
          />
          <SettingOutcome :outcome="draft.outcome.value" />
        </UiStack>
      </UiStack>

      <UiAlert v-if="!maxAge.setting.value" :variant="UiTone.Warning" data-testid="gateway-currency-conversion-max-age-not-seeded">
        {{ t('currencies.rateProvider.notSeeded', { key: BillingSettingKey.GatewayCurrencyConversionMaxRateAgeHours }) }}
      </UiAlert>
      <UiStack v-else :gap="UiGap.Xs">
        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.End" wrap>
          <UiInput
            v-model="maxAgeModel"
            :type="UiInputType.Number"
            :label="t('currencies.gatewayConversion.maxRateAge')"
            :placeholder="t('currencies.gatewayConversion.maxRateAge')"
            min="1"
            max="720"
            step="1"
            inputmode="numeric"
            :invalid="!maxAgeValid"
            class="w-40"
            data-testid="gateway-currency-conversion-max-age"
          />
          <SettingSaveButton
            :dirty="maxAge.dirty.value && maxAgeValid"
            :saving="maxAge.saving.value"
            data-testid="gateway-currency-conversion-max-age-save"
            @click="maxAge.submit(save)"
          />
          <SettingOutcome :outcome="maxAge.outcome.value" />
        </UiStack>
        <UiText
          v-if="!maxAgeValid"
          :tone="UiTextTone.Danger"
          :size="UiTextSize.Sm"
          data-testid="gateway-currency-conversion-max-age-invalid"
        >
          {{ t('currencies.gatewayConversion.maxRateAgeInvalid') }}
        </UiText>
        <UiText v-else :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('currencies.gatewayConversion.maxRateAgeHint') }}</UiText>
      </UiStack>
    </UiStack>
  </UiCard>
</template>
