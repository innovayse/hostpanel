<template>
  <!-- Status badge used across the client area for services, domains, invoices and tickets: a soft pill with a status dot
       that breathes while the thing it marks is in motion (live, open, awaiting payment). -->
  <UiBadge :variant="tone" size="sm" rounded class="gap-1.5 whitespace-nowrap font-semibold" data-testid="status-badge">
    <UiLiveDot :tone="tone" :live="live" />
    {{ label }}
  </UiBadge>
</template>

<script setup lang="ts">
/**
 * The status badge shared by services, domains, invoices and tickets: the status word in the
 * reader's language, in the tone the status table gives it, led by a status dot. The dot breathes
 * for a status that is still in motion (a live service, an open ticket, an invoice awaiting
 * payment) and stays still for a settled one.
 */
import { BadgeStatus } from '~/types/badgestatus'
import { statusTone } from '~/utils/clientStatus'

/** Props of ClientStatusBadge. */
interface Props {
  /** Status string as the API sent it, e.g. `Active`, `Unpaid`, `PendingTransfer`. */
  status: string
}

/** Props of the component with their defaults applied. */
const props = defineProps<Props>()

/** Translator for the strings this file builds itself. */
const { t, te } = useI18n()

/** The statuses whose dot breathes: something is running or waiting for someone. */
const LIVE_STATUSES: ReadonlySet<string> = new Set<string>([
  BadgeStatus.Active,
  BadgeStatus.Open,
  BadgeStatus.AwaitingReply,
  BadgeStatus.Pending,
  BadgeStatus.PendingRegistration,
  BadgeStatus.PendingTransfer,
  BadgeStatus.PendingDns,
  BadgeStatus.Unpaid,
  BadgeStatus.Overdue,
  BadgeStatus.PaymentPending,
])

/** Tone of the badge, from the status table. */
const tone = computed(() => statusTone(props.status))

/** Whether the dot breathes. */
const live = computed(() => LIVE_STATUSES.has(props.status))

/** Localised status words; a status the catalogue does not name is shown as the API sent it. */
const label = computed(() => {
  const key = `client.status.${props.status}`
  return te(key) ? t(key) : props.status
})
</script>
