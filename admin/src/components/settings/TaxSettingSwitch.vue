<script setup lang="ts">
/**
 * One on/off billing tax setting with its own Save button: a switch, its label and hint, and the outcome of the save.
 *
 * The row is stored as the string `true` or `false` and saved through the same draft-then-save path as every other
 * settings row. A row the server never seeded is replaced by a notice, because the panel cannot create settings.
 */
import { toRef } from 'vue'
import { useI18n } from 'vue-i18n'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import SettingSaveButton from '@/components/settings/SettingSaveButton.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { useSettingDraft } from '@/composables/useSettingDraft'
import { useSettingSwitch } from '@/composables/useSettingSwitch'
import { SettingToggle } from '@/types/setting'
import type { BillingSettingKey, Setting, SettingSave } from '@/types/setting'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

const { t } = useI18n()

/** Props for TaxSettingSwitch. */
const props = defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
  /** Persists one row and answers how it went; the row shows the outcome next to the switch. */
  save: SettingSave
  /** The billing setting the switch edits. */
  settingKey: BillingSettingKey
  /** Caption of the switch (already translated). */
  label: string
  /** Hint under the caption (already translated). */
  hint: string
  /** Whether the switch shows as on while the row is empty, the server's default. */
  defaultOn: boolean
  /** Test id of the switch; the save button and the notice derive theirs from it. */
  testid: string
}>()

/** The settings list as a ref, which is what the draft composable watches. */
const settings = toRef(props, 'settings')

/** Draft of the row; an empty row reads as the server's default. */
const draft = useSettingDraft(settings, props.settingKey, props.defaultOn ? SettingToggle.On : SettingToggle.Off)

/** The switch's view of the row: only the literal `true` is on. */
const enabled = useSettingSwitch(draft)
</script>

<template>
  <UiAlert v-if="!draft.setting.value" :variant="UiTone.Warning" :data-testid="`${testid}-not-seeded`">
    {{ t('taxRules.settings.notSeeded', { key: settingKey }) }}
  </UiAlert>
  <UiStack v-else :direction="UiDirection.Row" :align="UiAlignItems.Center" wrap>
    <UiToggle v-model="enabled" :data-testid="testid" />
    <UiStack :gap="UiGap.Xs" class="min-w-56 flex-1">
      <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ label }}</UiText>
      <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ hint }}</UiText>
    </UiStack>
    <SettingSaveButton
      :dirty="draft.dirty.value"
      :saving="draft.saving.value"
      :data-testid="`${testid}-save`"
      @click="draft.submit(save)"
    />
    <SettingOutcome :outcome="draft.outcome.value" />
  </UiStack>
</template>
