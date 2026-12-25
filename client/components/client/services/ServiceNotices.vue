<template>
  <UiStack
    v-if="hasNotices"
    :as="UiStackTag.Section"
    gap="md"
    :aria-labelledby="headingId"
    data-testid="service-notices"
  >
    <UiHeading :id="headingId" :level="2" class="sr-only">{{ $t('client.services.noticesHeading') }}</UiHeading>
    <UiAlert v-if="upgraded" variant="success" data-testid="service-trial-upgraded">
      {{ $t('client.services.trial.success') }}
    </UiAlert>

    <UiAlert
      v-if="trialShown"
      :variant="awaitingPayment ? 'warning' : 'info'"
      :live="false"
      :title="$t('client.services.trial.title')"
      data-testid="service-trial-notice"
    >
      <UiStack gap="sm">
        <UiText size="sm">{{ $t(awaitingPayment ? 'client.services.trial.awaitingNotice' : 'client.services.trial.notice') }}</UiText>
        <ClientServicesTrialUpgrade :service="service" />
      </UiStack>
    </UiAlert>

    <UiAlert
      v-if="cancelPending"
      variant="warning"
      :live="false"
      :title="$t('client.services.cancellationPending')"
      data-testid="service-cancel-pending"
    >
      <template v-if="cancelTypeKey">{{ $t(cancelTypeKey) }}</template>
      <template v-if="service.endsAt"> · {{ $t('client.services.endsNotice', { date: formatDate(service.endsAt) }) }}</template>
      <UiText v-if="withdrawError" size="sm" tone="danger" role="alert" data-testid="service-withdraw-error">{{ withdrawError }}</UiText>
      <template v-if="canWithdraw" #action>
        <UiButton variant="secondary" size="sm" class="shrink-0" :loading="withdrawing" data-testid="service-withdraw" @click="showWithdraw = true">
          {{ $t('client.services.withdrawBtn') }}
        </UiButton>
      </template>
    </UiAlert>

    <UiAlert
      v-if="endsOnly"
      variant="info"
      :live="false"
      data-testid="service-ends-notice"
    >
      {{ $t('client.services.endsNotice', { date: formatDate(service.endsAt) }) }}
    </UiAlert>

    <UiAlert
      v-if="setupRequired"
      variant="warning"
      :live="false"
      :title="$t('client.services.setupRequired')"
      data-testid="service-setup-required"
    >
      {{ $t('client.services.setupRequiredNotice') }}
      <template #action>
        <UiButton variant="primary" :to="clientServiceSetupPath(serviceId)" size="sm" class="shrink-0" data-testid="service-complete-setup">
          <Zap :size="14" class="mr-1.5" />
          {{ $t('client.services.completeSetup') }}
        </UiButton>
      </template>
    </UiAlert>
  </UiStack>

  <UiConfirmDialog
    :open="showWithdraw"
    :title="$t('client.services.withdrawConfirmTitle')"
    :description="$t('client.services.withdrawConfirmDesc')"
    :loading="withdrawing"
    @confirm="withdraw"
    @cancel="showWithdraw = false"
  />
</template>

<script setup lang="ts">
/**
 * ServiceNotices. The banners above the service detail: the free trial (with the early upgrade), a pending cancellation (with its type
 * when the API named a known one) and a "setup required" call to action for a pending service.
 *
 * The banners are grouped in one section labelled by a visually hidden heading, so a screen reader
 * hears them as one region. They are on the page from its first render, so they are static
 * content, not live announcements.
 */
import { clientServiceSetupPath } from '~/constants/clientRoutes'
import { computed, ref, useId } from 'vue'
import { storeToRefs } from 'pinia'
import { formatDate } from '~/utils/formatDate'
import { Zap } from 'lucide-vue-next'
import { CancellationType } from '~/types/cancellationtype'
import type { CancellationStatus } from '~/types/cancellationstatus'
import type { ClientService } from '~/types/clientservice'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { isTrialShown } from '~/utils/serviceTrial'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { TrialStatus } from '~/types/trialstatus'
import { UiStackTag } from '~/utils/ui/enums'

/** Props of ServiceNotices. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** The id of the service, for the setup link. */
  serviceId: string
  /** Whether a cancellation is pending on the service. */
  cancelStatus: CancellationStatus
}

/** The props of the component. */
const props = defineProps<Props>()

/** Id of the hidden heading that labels the notices region. */
const headingId = useId()

/** Whether a cancellation is pending on the service. */
const cancelPending = computed<boolean>(() => Boolean(props.cancelStatus?.pending))

/** Whether the service still needs its setup finished; a digital service has nothing to set up. */
const setupRequired = computed<boolean>(() => serviceAwaitsSetup(props.service))

/** Whether the service has a running or unpaid trial to speak of. */
const trialShown = computed<boolean>(() => isTrialShown(props.service))

/** Whether the trial has ended and waits for its first payment. */
const awaitingPayment = computed<boolean>(() => props.service.trialStatus === TrialStatus.AwaitingPayment)

/** The service management store, which remembers an upgrade just made. */
const management = useServiceManagementStore()

/** Whether this service's trial was just ended in favour of paid billing. */
const upgraded = computed<boolean>(() => management.upgradedTrialId === props.service.id)

/** Whether the service ends at its period end with no open request to withdraw (set by staff). */
const endsOnly = computed<boolean>(() => Boolean(props.service.endsAtPeriodEnd && props.service.endsAt) && !cancelPending.value)

/** Whether the open cancellation is an end-of-period one, which the client may withdraw. */
const canWithdraw = computed<boolean>(() => cancelPending.value && props.cancelStatus.type === CancellationType.EndOfBillingPeriod)

/** Whether the withdraw confirmation is open. */
const showWithdraw = ref(false)

/** In-flight flag and refusal sentence of the withdrawal. */
const { withdrawing, withdrawError } = storeToRefs(management)

/**
 * Withdraws the open cancellation the confirmation just approved.
 *
 * @returns Resolves when the attempt has ended; the outcome is rendered from the store.
 */
const withdraw = async (): Promise<void> => {
  showWithdraw.value = false
  await management.withdrawCancellation(props.serviceId)
}

/** Whether any notice shows; the region is left out when it would be empty. */
const hasNotices = computed<boolean>(() => cancelPending.value || endsOnly.value || setupRequired.value || trialShown.value || upgraded.value)

/**
 * i18n key naming the pending cancellation's type, resolved from the enum member the API sends.
 * The API sends the member name and never a sentence, so the wording is chosen here, in the
 * reader's own language.
 *
 * `null` when the API sent a member this build does not know: the banner then shows the pending
 * notice without a type, which is preferable to guessing the wrong one.
 */
const cancelTypeKey = computed<string | null>(() => {
  switch (props.cancelStatus.type) {
    case CancellationType.Immediate:
      return 'client.services.cancelImmediate'
    case CancellationType.EndOfBillingPeriod:
      return 'client.services.cancelEndOfPeriod'
    default:
      return null
  }
})
</script>
