<template>
  <UiBadge v-if="isTrialShown(service)" :variant="awaiting ? 'warning' : 'info'" size="sm" data-testid="service-trial-badge">
    {{ label }}
  </UiBadge>
</template>

<script setup lang="ts">
/**
 * TrialBadge: where a service's free trial stands, with the days left of a running one. Draws nothing for a service
 * without a trial to show. The days are written after a colon, so the sentence needs no plural form in any language.
 */
import { computed } from 'vue'
import type { ClientService } from '~/types/clientservice'
import { TrialStatus } from '~/types/trialstatus'
import { isTrialShown } from '~/utils/serviceTrial'

/** Props of TrialBadge. */
interface Props {
  /** The service whose trial is shown. */
  service: ClientService
}

/** The props. */
const props = defineProps<Props>()

/** Translates a key into the active language. */
const { t } = useI18n()

/** Whether the trial has ended and waits for its first payment. */
const awaiting = computed(() => props.service.trialStatus === TrialStatus.AwaitingPayment)

/** The badge's words; a trial with no end date yet shows no day count. */
const label = computed(() => {
  if (awaiting.value) {
    return t('client.services.trial.awaiting')
  }
  const days = props.service.trialDaysLeft
  return days === null || days === undefined
    ? t('client.services.trial.badge')
    : t('client.services.trial.badgeDays', { days })
})
</script>
