<script setup lang="ts">
/**
 * The page shell of a full-page create / edit form (storefront content, tax rules): the page header (the one `<h1>`, the create or edit title), loading state, the failed-load state with
 * a retry, the Cancel / Save bar with the refusal of a save next to it, and the question asked when
 * the operator leaves with unsaved edits.
 *
 * The sections of the form go in the default slot. Loading, saving and the dirty flag come from
 * `useEntityForm`; the shell only draws them and reports Save and Cancel.
 */
import { provide, toRef } from 'vue'
import { useI18n } from 'vue-i18n'
import SettingsFormFooter from '@/components/settings/SettingsFormFooter.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiStatusMessage from '@/components/ui/UiStatusMessage.vue'
import { UI_FIELD_LOADING } from '@/utils/ui/injection'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiGap } from '@/utils/ui/layout'
import { UiTone } from '@/utils/ui/tone'
import { useUnsavedChangesGuard } from '@/composables/useUnsavedChangesGuard'

const { t } = useI18n()

/** Props for EntityFormShell. */
const props = withDefaults(defineProps<{
  /** Prefix of the test ids: `<prefix>-form-view`, `<prefix>-form-load-error`, `<prefix>-form-error`. */
  testid: string
  /** Title of the page (already translated): the create or edit wording of the form's mode. */
  title: string
  /** Label of the save button (already translated). */
  saveLabel: string
  /** True while the stored entry is loading. */
  loading: boolean
  /** True while the form is being saved. */
  saving: boolean
  /** True when the form has edits not yet saved. */
  dirty: boolean
  /** True when the edits cannot be saved as they are (a required choice is still open); only Save is disabled. */
  saveDisabled?: boolean
  /** Sentence for a refused save, null when none. */
  error: string | null
  /** Sentence for a failed load of the stored entry, null when none; shown instead of the form. */
  loadError?: string | null
}>(), {
  loadError: null,
  saveDisabled: false,
})

const emit = defineEmits<{
  /** Emitted when the operator presses Save. */
  save: []
  /** Emitted when the operator presses Cancel. */
  cancel: []
  /** Emitted when the operator asks to load the stored entry again. */
  retry: []
}>()

/** While the stored entry loads every field of the form draws a skeleton instead of its control. */
provide(UI_FIELD_LOADING, toRef(props, 'loading'))

/** Parks a route change while the reader is asked about unsaved edits. */
const leaveGuard = useUnsavedChangesGuard(() => props.dirty && !props.saving)
</script>

<template>
  <UiStack :gap="UiGap.None" class="pb-24" :data-testid="`${testid}-form-view`">
    <UiPageHeader :title="title" />

    <UiErrorState v-if="loadError && !loading" :message="loadError" :testid="`${testid}-form-load-error`" @retry="emit('retry')" />

    <template v-else>
      <slot />

      <UiStatusMessage :message="error" :tone="UiTone.Danger" class="mb-5" :data-testid="`${testid}-form-error`" />

      <SettingsFormFooter :save-label="saveLabel" :saving="saving" :dirty="!loading" :save-disabled="saveDisabled" @cancel="emit('cancel')" @save="emit('save')" />
    </template>

    <!-- Unsaved-changes question, asked while the route change waits -->
    <UiDialog
      v-if="leaveGuard.pending.value"
      :variant="UiDialogVariant.Confirm"
      :title="t('shared.unsavedChanges')"
      :message="t('shared.unsavedChangesMessage')"
      :confirm-label="t('shared.leave')"
      :tone="UiTone.Warning"
      @confirm="leaveGuard.confirmLeave"
      @close="leaveGuard.cancelLeave"
    />
  </UiStack>
</template>
