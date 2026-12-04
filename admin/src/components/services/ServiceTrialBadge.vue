<script setup lang="ts">
/**
 * The free trial pill beside a service's status: how many days a running trial has left, or that an ended one is
 * waiting for payment. Draws nothing for an ordinary service, including one whose trial was converted or terminated.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import { TrialStatus } from '@/types/trialstatus'
import { UiTone } from '@/utils/ui/tone'

/** Props for ServiceTrialBadge. */
const props = defineProps<{
  /** Where the service's trial stands, or null for a service that never had one. */
  status: TrialStatus | null
  /** Whole days left of a running trial, or null when the API sent none. */
  daysLeft: number | null
  /** Test id of the pill. */
  testid: string
}>()

const { t } = useI18n()

/** What the pill says and its colour; null when the service has no trial to show. */
const pill = computed<{ label: string, tone: UiTone } | null>(() => {
  if (props.status === TrialStatus.Active) {
    const label = props.daysLeft === null
      ? t('services.trial.badge')
      : t('services.trial.badgeDays', { days: props.daysLeft })
    return { label, tone: UiTone.Primary }
  }
  if (props.status === TrialStatus.AwaitingPayment) {
    return { label: t('services.trial.badgeAwaiting'), tone: UiTone.Warning }
  }
  return null
})
</script>

<template>
  <UiBadge v-if="pill" :tone="pill.tone" small :data-testid="testid">{{ pill.label }}</UiBadge>
</template>
