<template>
  <UiCard data-testid="service-reinstall">
    <UiCardHeader :title="$t('client.services.reinstall.title')" :icon="RotateCcw" />

    <UiStack gap="md">
      <UiAlert v-if="reinstallSuccess" variant="success" data-testid="service-reinstall-success">
        {{ $t('client.services.reinstall.success') }}
      </UiAlert>
      <UiAlert v-else-if="reinstallError" variant="error" data-testid="service-reinstall-error">{{ reinstallError }}</UiAlert>

      <UiText size="sm" tone="muted">{{ $t('client.services.reinstall.hint') }}</UiText>

      <UiStack direction="row" gap="none">
        <UiButton variant="danger" :loading="reinstalling" data-testid="service-reinstall-open" @click="confirming = true">
          {{ $t('client.services.reinstall.action') }}
        </UiButton>
      </UiStack>
    </UiStack>

    <UiConfirmDialog
      :open="confirming"
      :title="$t('client.services.reinstall.confirmTitle')"
      :description="$t('client.services.reinstall.confirmDescription')"
      :confirm-label="$t('client.services.reinstall.action')"
      :variant="UiConfirmVariant.Danger"
      :loading="reinstalling"
      @confirm="reinstallNow"
      @cancel="confirming = false"
    />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceReinstallCard: lets a client reinstall the account of a service from its package, which wipes its data, after a
 * confirmation. Shown only for a service whose product allows it; the backend checks that again. The request, its flag and
 * the API's refusal belong to the service management store.
 */
import { ref } from 'vue'
import { RotateCcw } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { UiConfirmVariant } from '~/utils/ui/enums'

/** Props of ServiceReinstallCard. */
interface Props {
  /** The id of the service to reinstall. */
  serviceId: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** The service management store: the request flag, the outcome and the API's refusal sentence. */
const store = useServiceManagementStore()
/** Reactive state of the store this component renders. */
const { reinstalling, reinstallSuccess, reinstallError } = storeToRefs(store)

/** Whether the confirmation is open. */
const confirming = ref(false)

/**
 * Runs the confirmed reinstall and closes the confirmation.
 *
 * @returns Resolves when the attempt has ended; the outcome is rendered from the store.
 */
const reinstallNow = async (): Promise<void> => {
  await store.reinstall(props.serviceId)
  confirming.value = false
}
</script>
