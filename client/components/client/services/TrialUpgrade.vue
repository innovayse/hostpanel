<template>
  <UiStack v-if="offered" gap="sm" data-testid="service-trial-upgrade">
    <UiAlert v-if="refusal" variant="error" data-testid="service-trial-upgrade-error">{{ refusal }}</UiAlert>
    <UiStack direction="row" gap="none">
      <UiButton variant="primary" size="sm" :loading="busy" :data-testid="`service-trial-upgrade-open-${service.id}`" @click="confirming = true">
        {{ $t('client.services.trial.upgrade') }}
      </UiButton>
    </UiStack>

    <UiConfirmDialog
      :open="confirming"
      :title="$t('client.services.trial.confirmTitle')"
      :description="$t('client.services.trial.confirmDescription')"
      :confirm-label="$t('client.services.trial.upgrade')"
      :variant="UiConfirmVariant.Warning"
      :loading="busy"
      @confirm="upgradeNow"
      @cancel="confirming = false"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * TrialUpgrade: ends a running free trial early and starts paid billing, after a confirmation. Offered to a person who
 * may place orders, for a set-up service whose trial runs. The request, its flag and the API's refusal belong to the
 * service management store; the page shows the success message, as this button leaves once the trial is over.
 */
import { computed, ref } from 'vue'
import { storeToRefs } from 'pinia'
import { useClientStore } from '~/stores/client'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import type { ClientService } from '~/types/clientservice'
import { Permission } from '~/types/permission'
import { canUpgradeTrial } from '~/utils/serviceTrial'
import { UiConfirmVariant } from '~/utils/ui/enums'

/** Props of TrialUpgrade. */
interface Props {
  /** The service whose trial may be ended. */
  service: ClientService
}

/** The props. */
const props = defineProps<Props>()

/** The client store, which knows what the signed-in person may do. */
const clientStore = useClientStore()
/** The service management store: the request and its outcome. */
const store = useServiceManagementStore()
/** Reactive state of the store this component renders. */
const { upgradingTrialId, upgradeTrialError } = storeToRefs(store)

/** Whether the button is offered. */
const offered = computed(() => canUpgradeTrial(props.service) && clientStore.mayDo(Permission.PlaceNewOrders))

/** Whether this service's upgrade is in flight. */
const busy = computed(() => upgradingTrialId.value === props.service.id)

/** The API's sentence for the last refused upgrade of this service. */
const refusal = computed(() =>
  upgradeTrialError.value?.serviceId === props.service.id ? upgradeTrialError.value.message : '')

/** Whether the confirmation is open. */
const confirming = ref(false)

/**
 * Runs the confirmed upgrade and closes the confirmation.
 *
 * @returns Resolves when the attempt has ended; the outcome is rendered from the store.
 */
const upgradeNow = async (): Promise<void> => {
  await store.upgradeTrial(props.service.id)
  confirming.value = false
}
</script>
