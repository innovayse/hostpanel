<template>
  <UiCard data-testid="service-licence">
    <UiCardHeader :title="$t('client.services.licence.title')" :icon="BadgeCheck">
      <UiBadge v-if="licence" :variant="STATUS_TONES[licence.status]" rounded data-testid="service-licence-status">
        {{ $t(`client.services.licence.status.${licence.status}`) }}
      </UiBadge>
    </UiCardHeader>

    <UiStack gap="lg">
      <!-- The licence is not issued while the service is pending: the address entered when ordering is shown. -->
      <UiAlert v-if="isPending" variant="info" :live="false" data-testid="service-licence-pending">
        {{ $t('client.services.licence.pendingNote', { binding: shownBinding }) }}
      </UiAlert>

      <UiAlert v-if="loadError" variant="error" data-testid="service-licence-load-error">{{ loadError }}</UiAlert>

      <UiGrid :as="UiGridTag.Dl" cols="2" gap="lg">
        <UiDescriptionItem
          :label="$t('client.services.licence.binding')"
          :value="shownBinding"
          value-class="font-mono text-xs break-all"
          data-testid="service-licence-binding"
        />
        <UiDescriptionItem v-if="licence" :label="$t('client.services.licence.kind.label')" data-testid="service-licence-kind">
          {{ $t(`client.services.licence.kind.${licence.bindingKind}`) }}
        </UiDescriptionItem>
        <UiDescriptionItem
          v-if="licence"
          :label="$t('client.services.licence.expires')"
          :value="formatDate(licence.expiresAt, locale)"
          data-testid="service-licence-expires"
        />
      </UiGrid>

      <UiStack gap="sm" data-testid="service-licence-change">
        <UiText weight="semibold">{{ $t('client.services.licence.changeTitle') }}</UiText>
        <UiText size="sm" tone="muted">
          {{ isActive ? $t('client.services.licence.changeHint') : $t('client.services.licence.changeUnavailable') }}
        </UiText>
        <UiAlert v-if="rebindError" variant="error" data-testid="service-licence-rebind-error">{{ rebindError }}</UiAlert>
        <UiAlert v-if="changed" variant="success" :live="false" data-testid="service-licence-changed">
          {{ $t('client.services.licence.changed') }}
        </UiAlert>
        <UiStack direction="row" wrap gap="sm" align="end">
          <UiStack gap="none" class="min-w-0 flex-1 basis-56">
            <UiInput
              v-model="newBinding"
              :label="$t('client.services.licence.newBinding')"
              :placeholder="$t('client.services.licence.newBindingPlaceholder')"
              :disabled="!isActive || rebinding"
              autocomplete="off"
              testid="service-licence-input"
            />
          </UiStack>
          <UiButton
            variant="primary"
            size="sm"
            :loading="rebinding"
            :disabled="!canChange"
            data-testid="service-licence-change-button"
            @click="confirming = true"
          >
            {{ $t('client.services.licence.changeButton') }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiStack>

    <UiConfirmDialog
      :open="confirming"
      :title="$t('client.services.licence.confirm.title')"
      :description="$t('client.services.licence.confirm.description', { binding: trimmedBinding })"
      :confirm-label="$t('client.services.licence.confirm.confirm')"
      :variant="UiConfirmVariant.Warning"
      :loading="rebinding"
      @confirm="confirmChange"
      @cancel="confirming = false"
    />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceLicencePanel. The licence of a licence service on the service page: the IP address or host name it is
 * bound to, the kind of that address, the licence status and its end date, and a form that binds it to another
 * address. The form works only while the service is active, and the change is confirmed first. While the service is
 * still pending the licence is not issued yet: the panel shows the address entered when ordering and a note that the
 * licence is being issued with it. The licence key is never shown: the backend does not return it. The reads and the
 * refusals belong to {@link useMyLicence}.
 */
import { computed, onMounted, ref } from 'vue'
import { BadgeCheck } from 'lucide-vue-next'
import { useMyLicence } from '~/composables/useMyLicence'
import { ActionOutcome } from '~/types/actionoutcome'
import type { ClientService } from '~/types/clientservice'
import { LicenceStatus } from '~/types/servicelicence'
import { ServiceStatus } from '~/types/servicestatus'
import { formatDate } from '~/utils/formatDate'
import { UiConfirmVariant, UiGridTag, UiTone } from '~/utils/ui/enums'

/** Props of ServiceLicencePanel. */
interface Props {
  /** The licence service being shown. */
  service: ClientService
}

/** The props of the component. */
const props = defineProps<Props>()

/** The locale code the dates are written in. */
const { locale } = useI18n()

/** Badge colour of each licence status. */
const STATUS_TONES: Record<LicenceStatus, `${UiTone}`> = {
  [LicenceStatus.Active]: UiTone.Success,
  [LicenceStatus.Pending]: UiTone.Info,
  [LicenceStatus.Suspended]: UiTone.Warning,
  [LicenceStatus.Expired]: UiTone.Danger,
  [LicenceStatus.Cancelled]: UiTone.Default
}

/** The licence of this service. */
const { licence, loadError, rebindError, rebinding, load, rebind } = useMyLicence(String(props.service.id))

/** The address typed in the change form. */
const newBinding = ref('')

/** Whether the change waits for the reader's confirmation. */
const confirming = ref(false)

/** Whether the last change went through; cleared as soon as the reader types another address. */
const changed = ref(false)

/** Whether the service is active, which is when the licence exists and can be changed. */
const isActive = computed(() => props.service.status === ServiceStatus.Active)

/** Whether the service is still waiting for its licence to be issued. */
const isPending = computed(() => props.service.status === ServiceStatus.Pending)

/** The address the licence is bound to: the licence's own once read, else the one stored with the service. */
const shownBinding = computed(() => licence.value?.binding ?? props.service.licenceBinding ?? '')

/** The typed address without surrounding blanks. */
const trimmedBinding = computed(() => newBinding.value.trim())

/** Whether the form may be submitted: active service, a new address, nothing in flight. */
const canChange = computed(() =>
  isActive.value && !rebinding.value && trimmedBinding.value !== '' && trimmedBinding.value !== shownBinding.value)

/**
 * Runs the confirmed change and closes the confirmation. A refusal is shown in the panel, not here.
 *
 * @returns Resolves when the attempt has ended.
 */
const confirmChange = async (): Promise<void> => {
  changed.value = false
  if (await rebind(trimmedBinding.value) === ActionOutcome.Succeeded) {
    newBinding.value = ''
    changed.value = true
  }
  confirming.value = false
}

onMounted(async () => {
  // The licence exists only once the service is active; a pending one shows the address stored with the service.
  if (isActive.value) {
    await load()
  }
})
</script>
