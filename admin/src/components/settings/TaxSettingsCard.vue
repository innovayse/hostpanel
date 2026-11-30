<script setup lang="ts">
/**
 * The "Tax settings" card of the tax rules page: the switches that decide whether tax is added to new invoices and
 * whether the listed prices already include it.
 *
 * Each switch is its own settings row (`billing.tax.*`), saved on its own through the page's settings store.
 */
import { useI18n } from 'vue-i18n'
import TaxSettingSwitch from '@/components/settings/TaxSettingSwitch.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { BillingSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { UiCardPadding } from '@/utils/ui/card'
import { UiGap } from '@/utils/ui/layout'
import { UiHeadingVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'

const { t } = useI18n()

/** Props for TaxSettingsCard. */
defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
  /** Persists one row and answers how it went; each switch shows the outcome next to itself. */
  save: SettingSave
}>()
</script>

<template>
  <UiCard :padding="UiCardPadding.Md" data-testid="tax-settings">
    <UiStack :gap="UiGap.Sm">
      <UiHeading :level="2" :variant="UiHeadingVariant.Section">{{ t('taxRules.settings.title') }}</UiHeading>
      <UiText :tone="UiTextTone.Secondary" :size="UiTextSize.Md">{{ t('taxRules.settings.description') }}</UiText>
      <TaxSettingSwitch
        :settings="settings"
        :save="save"
        :setting-key="BillingSettingKey.TaxEnabled"
        :label="t('taxRules.settings.enabled.label')"
        :hint="t('taxRules.settings.enabled.hint')"
        :default-on="true"
        testid="tax-settings-enabled"
      />
      <TaxSettingSwitch
        :settings="settings"
        :save="save"
        :setting-key="BillingSettingKey.PricesIncludeTax"
        :label="t('taxRules.settings.pricesIncludeTax.label')"
        :hint="t('taxRules.settings.pricesIncludeTax.hint')"
        :default-on="false"
        testid="tax-settings-prices-include-tax"
      />
    </UiStack>
  </UiCard>
</template>
