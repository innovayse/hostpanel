<script setup lang="ts">
/**
 * The "Certificates on termination" choice of the General tab.
 *
 * When a certificate service is terminated, an order that is not issued yet is always cancelled at the authority. Whether an
 * issued certificate is also revoked is this choice: revoke, keep, or follow the server's configured default
 * (`Certificates:RevokeOnTermination`, off unless set). A revocation cannot be undone, so choosing it shows a warning, and the
 * server writes every change to the activity log. The row is the `certificates.revoke_on_termination` setting, saved through
 * the page's draft-then-save path like every other settings row; a row the server never seeded is replaced by a notice.
 */
import { computed, toRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useSettingDraft } from '@/composables/useSettingDraft'
import SettingNotSeeded from '@/components/settings/SettingNotSeeded.vue'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import SettingsSection from '@/components/settings/SettingsSection.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import { CertificateSettingKey, SettingToggle } from '@/types/setting'
import type { Setting } from '@/types/setting'
import type { UiSelectOption } from '@/utils/ui/select'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiTone } from '@/utils/ui/tone'

/** Translation function. */
const { t } = useI18n()

/** Props for CertificateTerminationCard. */
const props = defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
}>()

/** The choices of the select; `Default` stands for the empty stored value. */
const RevokeChoice = {
  /** Follow the server's configured default. */
  Default: 'default',
  /** Revoke the issued certificate. */
  Revoke: 'revoke',
  /** Keep the issued certificate. */
  Keep: 'keep',
} as const

/** One of the {@link RevokeChoice} values. */
type RevokeChoice = (typeof RevokeChoice)[keyof typeof RevokeChoice]

/** The settings list as a ref, which is what the draft composable watches. */
const settings = toRef(props, 'settings')

/** Draft of the row; an empty row follows the server's configured default. */
const draft = useSettingDraft(settings, CertificateSettingKey.RevokeOnTermination)

/** Options of the select, with a one-line description each. */
const options = computed<UiSelectOption<RevokeChoice>[]>(() =>
  Object.values(RevokeChoice).map(value => ({
    value,
    label: t(`settings.certificates.revokeOnTermination.options.${value}`),
    description: t(`settings.certificates.revokeOnTermination.optionDescriptions.${value}`),
  })),
)

/** The draft as a choice: `true` revokes, `false` keeps, anything else follows the default; a pick writes the stored string back. */
const choice = computed<RevokeChoice>({
  /**
   * Reads the draft as a choice.
   *
   * @returns The choice the stored or edited value stands for.
   */
  get: () => {
    if (draft.value.value === SettingToggle.On) {
      return RevokeChoice.Revoke
    }
    return draft.value.value === SettingToggle.Off ? RevokeChoice.Keep : RevokeChoice.Default
  },
  /**
   * Writes the picked choice back as the string the API stores.
   *
   * @param picked - The choice the operator picked.
   */
  set: (picked) => {
    if (picked === RevokeChoice.Revoke) {
      draft.value.value = SettingToggle.On
    } else if (picked === RevokeChoice.Keep) {
      draft.value.value = SettingToggle.Off
    } else {
      draft.value.value = ''
    }
  },
})
</script>

<template>
  <SettingsSection
    :title="t('settings.certificates.title')"
    :description="t('settings.certificates.description')"
    data-testid="certificate-termination"
  >
    <SettingNotSeeded
      v-if="!draft.setting.value"
      :setting-key="CertificateSettingKey.RevokeOnTermination"
      env-name="Certificates__RevokeOnTermination"
    />
    <UiStack v-else :gap="UiGap.Sm">
      <UiAlert v-if="choice === RevokeChoice.Revoke" :variant="UiTone.Warning" data-testid="certificate-revoke-warning">
        {{ t('settings.certificates.revokeOnTermination.warning') }}
      </UiAlert>
      <UiStack :direction="UiDirection.Row" :align="UiAlignItems.End" wrap>
        <UiSelect
          v-model="choice"
          :options="options"
          :placeholder="t('settings.certificates.revokeOnTermination.label')"
          class="w-full sm:w-72"
          data-testid="certificate-revoke-on-termination"
        />
        <SettingOutcome :outcome="draft.outcome.value" />
      </UiStack>
    </UiStack>
  </SettingsSection>
</template>
