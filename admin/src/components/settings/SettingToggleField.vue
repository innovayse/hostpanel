<script setup lang="ts">
/**
 * One on/off settings row: a switch with its label and hint; the page's save bar saves it.
 *
 * The row is stored as the string `true` or `false`. A row that was never seeded is replaced by
 * the usual warning, because the panel cannot create settings. Used by the home sections card and
 * by the hosting details card, so a boolean setting behaves the same way everywhere.
 */
import { computed, toRef } from 'vue'
import { useSettingDraft } from '@/composables/useSettingDraft'
import { useSettingSwitch } from '@/composables/useSettingSwitch'
import SettingNotSeeded from '@/components/settings/SettingNotSeeded.vue'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { SettingEnv, SettingToggle } from '@/types/setting'
import type { AuthSettingKey, Setting, SettingKey } from '@/types/setting'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

/** Props for SettingToggleField. */
const props = defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
  /** The settings key the switch edits. */
  settingKey: SettingKey | AuthSettingKey
  /** Caption of the switch (already translated). */
  label: string
  /** Hint under the caption (already translated); omitted when there is none. */
  hint?: string
  /** Whether the switch shows as on while the stored value is empty. */
  defaultOn: boolean
  /** Test id of the switch. */
  testid: string
}>()

/** The settings list as a ref, which is what the draft composable watches. */
const settings = toRef(props, 'settings')

/** Draft of the row; an empty row reads as the section's default. */
const draft = useSettingDraft(settings, props.settingKey, props.defaultOn ? SettingToggle.On : SettingToggle.Off)

/** The environment variable the portal falls back to; undefined for a key that has none. */
const envName = computed<string | undefined>(() => (props.settingKey in SettingEnv ? SettingEnv[props.settingKey as SettingKey] : undefined))

/** The switch's view of the row: only the literal `true` is on. */
const enabled = useSettingSwitch(draft)
</script>

<template>
  <SettingNotSeeded v-if="!draft.setting.value" :setting-key="settingKey" :env-name="envName" />
  <UiStack v-else :direction="UiDirection.Row" :align="UiAlignItems.Center" wrap>
    <UiToggle v-model="enabled" :data-testid="testid" />
    <UiStack :gap="UiGap.Xs" class="min-w-56 flex-1">
      <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">
        {{ label }}
      </UiText>
      <UiText v-if="hint" :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
        {{ hint }}
      </UiText>
    </UiStack>
    <SettingOutcome :outcome="draft.outcome.value" />
  </UiStack>
</template>
