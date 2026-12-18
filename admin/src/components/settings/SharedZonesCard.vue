<script setup lang="ts">
/**
 * The "Shared zones" card of the General tab.
 *
 * The `hosting.shared_zones` setting lists the DNS zones (one per line) under which every service gets a single label
 * (wildcard DNS and certificate). For a service domain exactly one label under such a zone, companion hosts such as a
 * site's stage are named as siblings (`shop-stage.sites.example.net`). The value is stored as the lines joined by newlines
 * and saved through the page's draft-then-save path; a line that is not a plain DNS name is flagged and blocks nothing
 * client-side except showing the refusal.
 */
import { computed, toRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useSettingDraft } from '@/composables/useSettingDraft'
import SettingNotSeeded from '@/components/settings/SettingNotSeeded.vue'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import SettingsSection from '@/components/settings/SettingsSection.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import type { Setting } from '@/types/setting'
import { UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

/** Settings key of the shared zones. */
const SHARED_ZONES_KEY = 'hosting.shared_zones'

/** A DNS name of at least two labels: letters, digits and inner hyphens, no wildcard, scheme or leading dot. */
const ZONE_PATTERN = /^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))+$/

/** Rows of the textarea. */
const TEXTAREA_ROWS = 5

const { t } = useI18n()

/** Props for SharedZonesCard. */
const props = defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
}>()

/** The settings list as a ref, which is what the draft composable watches. */
const settings = toRef(props, 'settings')

/** Draft of the row. */
const draft = useSettingDraft(settings, SHARED_ZONES_KEY)

/** The text, normalised to lower case and newline separators as it is stored. */
const model = computed<string>({
  /**
   * The text the field shows.
   *
   * @returns The draft's edit, else the stored value.
   */
  get: () => draft.value.value,
  /**
   * Records an edit.
   *
   * @param next - The text the operator typed.
   */
  set: (next: string) => {
    draft.value.value = next.replace(/\r\n?/g, '\n').toLowerCase()
  },
})

/** The first line that is not a valid zone, or undefined when all are fine. */
const badLine = computed<string | undefined>(() =>
  model.value.split('\n').map(line => line.trim()).filter(line => line !== '').find(line => !ZONE_PATTERN.test(line)),
)
</script>

<template>
  <SettingsSection
    :title="t('settings.sharedZones.title')"
    :description="t('settings.sharedZones.description')"
    data-testid="shared-zones"
  >
    <SettingNotSeeded v-if="!draft.setting.value" :setting-key="SHARED_ZONES_KEY" />
    <UiStack v-else :gap="UiGap.Xs">
      <UiTextarea
        v-model="model"
        :rows="TEXTAREA_ROWS"
        :placeholder="t('settings.sharedZones.placeholder')"
        :invalid="badLine !== undefined"
        :aria-label="t('settings.sharedZones.label')"
        data-testid="shared-zones-input"
      />
      <UiText v-if="badLine !== undefined" :tone="UiTextTone.Danger" :size="UiTextSize.Sm" data-testid="shared-zones-input-invalid">
        {{ t('settings.sharedZones.invalid', { line: badLine }) }}
      </UiText>
      <UiText v-else :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
        {{ t('settings.sharedZones.hint') }}
      </UiText>
      <SettingOutcome :outcome="draft.outcome.value" />
    </UiStack>
  </SettingsSection>
</template>
