<script setup lang="ts">
/**
 * The licence panel of a licence service: what the licence is bound to, how the vendor reports it (status and expiry), a button
 * that reads the status again and a button that binds the licence to another address.
 *
 * The licence is read live from the vendor when the service is Active or Suspended. Before that (a Pending service) nothing is
 * read: the address stored with the order is shown with a note that the licence is not issued yet. Suspending, unsuspending and
 * terminating the licence are the service's own commands, which call the plugin; they are not repeated here. The licence key is
 * never shown, because the API never returns it. A refusal is shown inline under the buttons in the panel's own wording for the
 * codes it knows, and in the API's sentence for any other.
 */
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { EMPTY_VALUE, formatDate } from '@/lib/format'
import { isPlausibleLicenceBinding, LICENCE_BINDING_MAX_LENGTH, licenceBindingKindLabel, licenceErrorMessage, licenceStatusLabel } from '@/lib/licence'
import { licenceStatusTone } from '@/lib/tones'
import { useServicesStore } from '@/stores/services'
import { ServiceStatus } from '@/types/service'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiInputType } from '@/utils/ui/input'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiLabelVariant, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Translation function. */
const { t } = useI18n()

/** Props for ServiceLicencePanel. */
const props = defineProps<{
  /** The service the licence belongs to. */
  serviceId: number | string
  /** The service's own status; the licence is read live only while it is Active or Suspended. */
  serviceStatus: ServiceStatus
  /** The address stored with the service, shown before the licence is issued; null when none. */
  storedBinding: string | null
}>()

const emit = defineEmits<{
  /** Emitted after the licence was bound to another address, so the page can read the service again. */
  rebound: []
}>()

/** Services store: owns the licence requests. */
const store = useServicesStore()

/** Toasts how a re-read or a rebind ended. */
const feedback = useOutcomeToast()

/** Whether the vendor holds a licence to read: the service is provisioned and not ended. */
const readable = computed<boolean>(() => props.serviceStatus === ServiceStatus.Active || props.serviceStatus === ServiceStatus.Suspended)

/** Whether the licence is not issued yet. */
const pending = computed<boolean>(() => props.serviceStatus === ServiceStatus.Pending)

/** The sentence of the last refused request, in the panel's wording where it has one; null when none. */
const failure = computed<string | null>(() =>
  store.licenceError === null ? null : licenceErrorMessage(store.licenceCode, store.licenceError),
)

/** The address to show: the vendor's, else the stored one. */
const bindingShown = computed<string | null>(() => store.licence?.binding ?? props.storedBinding)

/** Whether the rebind dialog is open. */
const rebindOpen = ref(false)

/** What the operator typed in the rebind dialog. */
const newBinding = ref('')

/** Inline message under the rebind input when the text is not plausible; empty when there is none. */
const bindingMessage = ref('')

/**
 * Reads the licence from the vendor when the service has one; clears what an earlier service left otherwise.
 *
 * @returns Resolves when the read is done.
 */
const load = async (): Promise<void> => {
  store.clearLicence()
  if (readable.value) {
    await store.fetchLicence(props.serviceId)
  }
}

/**
 * Reads the status again and toasts the outcome.
 *
 * @returns Resolves when the read is done.
 */
const refresh = async (): Promise<void> => {
  const ok = await store.fetchLicence(props.serviceId)
  feedback.show(ok ? t('clients.clientServiceDetail.licence.refreshed') : (failure.value ?? t('clients.clientServiceDetail.licence.unavailable')), !ok)
}

/**
 * Opens the rebind dialog with the current address in the input.
 *
 * @returns Nothing.
 */
const openRebind = (): void => {
  newBinding.value = bindingShown.value ?? ''
  bindingMessage.value = ''
  store.clearLicenceError()
  rebindOpen.value = true
}

/**
 * Closes the rebind dialog, unless its request is still running.
 *
 * @returns Nothing.
 */
const closeRebind = (): void => {
  if (!store.licenceLoading) {
    rebindOpen.value = false
  }
}

/**
 * Sends the new address once it passes the loose check; the API decides whether the vendor accepts it.
 *
 * @returns Resolves when the request is done.
 */
const submitRebind = async (): Promise<void> => {
  if (!isPlausibleLicenceBinding(newBinding.value)) {
    bindingMessage.value = t('clients.clientServiceDetail.licence.bindingRequired')
    return
  }
  bindingMessage.value = ''
  const ok = await store.rebindLicence(props.serviceId, newBinding.value.trim())
  if (ok) {
    rebindOpen.value = false
    feedback.show(t('clients.clientServiceDetail.licence.rebound'), false)
    emit('rebound')
  }
}

onMounted(load)
watch(() => [props.serviceId, props.serviceStatus], load)
</script>

<template>
  <UiStack :gap="UiGap.Md" data-testid="service-licence-panel">
    <UiText :tone="UiTextTone.Muted">{{ t('clients.clientServiceDetail.licence.lifecycleHint') }}</UiText>

    <UiAlert v-if="pending" :variant="UiTone.Info" data-testid="service-licence-pending">
      {{ t('clients.clientServiceDetail.licence.pendingNote') }}
    </UiAlert>

    <UiGrid :columns="2" :gap="UiGap.Sm" container>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">
          {{ pending ? t('clients.clientServiceDetail.licence.storedBinding') : t('clients.clientServiceDetail.licence.binding') }}
        </UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-licence-binding">{{ bindingShown ?? EMPTY_VALUE }}</UiText>
      </UiStack>

      <template v-if="store.licence !== null">
        <UiStack :gap="UiGap.Xs">
          <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.licence.bindingKindLabel') }}</UiLabel>
          <UiText :tone="UiTextTone.Secondary" data-testid="service-licence-binding-kind">
            {{ licenceBindingKindLabel(store.licence.bindingKind) }}
          </UiText>
        </UiStack>
        <UiStack :gap="UiGap.Xs">
          <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.licence.status') }}</UiLabel>
          <UiStack :direction="UiDirection.Row">
            <UiBadge :tone="licenceStatusTone(store.licence.status)" data-testid="service-licence-status">
              {{ licenceStatusLabel(store.licence.status) }}
            </UiBadge>
          </UiStack>
        </UiStack>
        <UiStack :gap="UiGap.Xs">
          <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.licence.expires') }}</UiLabel>
          <UiText :tone="UiTextTone.Secondary" data-testid="service-licence-expires">
            {{ store.licence.expiresAt === null ? t('clients.clientServiceDetail.licence.noExpiry') : formatDate(store.licence.expiresAt) }}
          </UiText>
        </UiStack>
        <UiStack :gap="UiGap.Xs">
          <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.licence.productId') }}</UiLabel>
          <UiText :tone="UiTextTone.Secondary" data-testid="service-licence-product">{{ store.licence.productId }}</UiText>
        </UiStack>
      </template>
    </UiGrid>

    <UiAlert v-if="failure !== null && !rebindOpen" :variant="UiTone.Danger" data-testid="service-licence-error">
      {{ failure }}
    </UiAlert>

    <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" :align="UiAlignItems.Center" wrap>
      <UiButton
        :action="UiActionKind.Refresh"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Secondary"
        :loading="store.licenceLoading"
        :disabled="!readable"
        data-testid="service-licence-refresh"
        @click="refresh"
      >
        {{ t('clients.clientServiceDetail.licence.refresh') }}
      </UiButton>
      <UiButton
        :action="UiActionKind.Edit"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Secondary"
        :disabled="!readable"
        data-testid="service-licence-change"
        @click="openRebind"
      >
        {{ t('clients.clientServiceDetail.licence.change') }}
      </UiButton>
    </UiStack>

    <UiDialog
      v-if="rebindOpen"
      :title="t('clients.clientServiceDetail.licence.changeTitle')"
      data-testid="service-licence-rebind-dialog"
      @close="closeRebind"
    >
      <UiForm stacked data-testid="service-licence-rebind-form" @submit="submitRebind">
        <UiText :tone="UiTextTone.Secondary">{{ t('clients.clientServiceDetail.licence.changeIntro') }}</UiText>
        <UiField :label="t('clients.clientServiceDetail.licence.newBinding')" :error="bindingMessage || undefined">
          <template #default="{ id, describedby }">
            <UiInput
              :id="id"
              v-model="newBinding"
              :type="UiInputType.Text"
              :aria-describedby="describedby"
              :maxlength="LICENCE_BINDING_MAX_LENGTH"
              :placeholder="t('clients.clientServiceDetail.licence.newBindingPlaceholder')"
              data-testid="service-licence-rebind-input"
            />
          </template>
        </UiField>
        <UiAlert v-if="failure !== null" :variant="UiTone.Danger" data-testid="service-licence-rebind-error">
          {{ failure }}
        </UiAlert>
      </UiForm>

      <template #footer>
        <UiButton
          :action="UiActionKind.Cancel"
          :variant="UiButtonVariant.Secondary"
          data-testid="service-licence-rebind-cancel"
          @click="closeRebind"
        >
          {{ t('shared.cancel') }}
        </UiButton>
        <UiButton
          :action="UiActionKind.Save"
          :variant="UiButtonVariant.Primary"
          :loading="store.licenceLoading"
          data-testid="service-licence-rebind-confirm"
          @click="submitRebind"
        >
          {{ t('shared.save') }}
        </UiButton>
      </template>
    </UiDialog>
  </UiStack>
</template>
