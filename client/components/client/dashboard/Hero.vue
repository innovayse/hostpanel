<template>
  <UiBlock as="section" class="rd-hero p-4 sm:p-6 lg:p-8" data-testid="dashboard-hero">
    <UiBlock class="rd-grid-bg" aria-hidden="true" />
    <UiBlock class="flex flex-col gap-6 xl:flex-row xl:items-center xl:justify-between">
      <UiBlock class="flex min-w-0 flex-col gap-2">
        <UiBlock as="span" class="rd-eyebrow" data-testid="dashboard-hero-date">{{ today }}</UiBlock>
        <UiText
          :as="UiTextTag.H1"
          size="inherit"
          tone="inherit"
          weight="bold"
          class="font-display text-xl leading-tight break-words tracking-tight text-rd-text sm:text-[28px]"
          data-testid="dashboard-title"
        >
          {{ greeting }}
          <UiBlock v-if="!loading" as="span" class="rd-grad-text">{{ verdict }}</UiBlock>
        </UiText>
        <UiSkeleton v-if="loading" shape="line" width="three-quarters" class="max-w-md" />
        <UiText v-else :as="UiTextTag.P" size="sm" tone="inherit" class="text-rd-muted" data-testid="dashboard-health-line">{{ summary }}</UiText>
      </UiBlock>

      <UiBlock
        class="rd-glass-card relative flex w-full flex-col gap-3 rounded-2xl border-l-4 px-4 py-3 xl:w-auto xl:min-w-[22rem] xl:max-w-md xl:shrink-0"
        :class="healthTone.border"
        data-testid="dashboard-health"
      >
        <UiBlock class="flex flex-wrap items-center gap-x-4 gap-y-2 sm:flex-nowrap">
          <UiRing :value="healthPercent" :size="60" class="shrink-0">
            <UiBlock as="span" class="font-mono text-sm font-bold text-rd-text">
              <UiCountUp :value="healthPercent" />
            </UiBlock>
          </UiRing>
          <UiBlock class="flex min-w-0 flex-1 flex-col gap-0.5">
            <NuxtLink
              :to="localePath(totalCount ? CLIENT_SERVICES_PATH : CLIENT_ORDER_PATH)"
              class="flex items-center gap-2 text-sm font-semibold text-rd-text after:absolute after:inset-0 after:rounded-2xl after:content-['']"
              data-testid="dashboard-health-link"
            >
              <UiBlock v-if="onlineCount > 0" as="span" class="rd-live-dot shrink-0" :class="healthTone.text" aria-hidden="true" />
              <UiBlock as="span" class="min-w-0 break-words">{{ $t('rdShell.dashboard.healthTitle') }}</UiBlock>
            </NuxtLink>
            <UiBlock as="span" class="text-sm font-bold tabular-nums" :class="healthTone.text" data-testid="dashboard-health-value">
              {{ totalCount ? $t('rdShell.dashboard.healthValue', { online: onlineCount, total: totalCount }) : $t('rdShell.dashboard.healthNone') }}
            </UiBlock>
            <UiBlock v-if="!totalCount" as="span" class="text-[13px] text-rd-muted">{{ $t('rdShell.dashboard.healthOrder') }}</UiBlock>
          </UiBlock>
          <!-- A row of its own on a phone, so the longest word of the card's title fits beside the ring. -->
          <UiBlock class="relative z-10 flex w-full shrink-0 flex-row-reverse items-center justify-between gap-1 sm:w-auto sm:flex-col sm:items-end sm:self-start">
            <UiIconButton
              :icon="refreshing ? Loader2 : RefreshCw"
              :label="$t('common.refresh')"
              variant="subtle"
              :disabled="refreshing"
              :class="refreshing ? '[&>svg]:animate-spin' : ''"
              testid="dashboard-refresh"
              @click.stop="$emit('refresh')"
            />
            <UiBlock v-if="updatedAt" as="span" class="text-[11px] text-rd-faint" data-testid="dashboard-updated">
              {{ $t('rdShell.dashboard.updatedAt', { time: updatedAt }) }}
            </UiBlock>
          </UiBlock>
        </UiBlock>
        <UiList v-if="troubled.length" list-style="bare" class="relative z-10 flex flex-col gap-1 border-t border-rd-line pt-2" data-testid="dashboard-health-issues">
          <UiListItem v-for="service in troubled" :key="service.id" class="min-w-0 text-[13px]">
            <NuxtLink :to="localePath(clientServicePath(service.id))" class="break-words font-medium text-rd-text underline-offset-2 hover:underline">
              {{ service.domain || service.productName }}
            </NuxtLink>
            <UiBlock as="span" class="text-rd-warn"> · {{ reasonOf(service.status) }}</UiBlock>
          </UiListItem>
        </UiList>
      </UiBlock>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's hero: today's date, a greeting by the time of day and the person's name, the verdict in the brand
 * gradient ("Everything is running." or how many things need them), one line of facts (services online, the next
 * renewal), and a ring with the share of services online that sweeps up as the page opens. A refresh button reloads
 * every section. While the sections load, the verdict and the line wait under a skeleton.
 */
import { Loader2, RefreshCw } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { ServiceStatus } from '~/types/servicestatus'
import { format } from 'date-fns'
import { CLIENT_ORDER_PATH, CLIENT_SERVICES_PATH, clientServicePath } from '~/constants/clientRoutes'
import { formatDate, formatLongDate } from '~/utils/formatDate'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ClientDashboardHero. */
interface Props {
  /** How many things need the person (one per attention card). */
  attentionCount: number
  /** Whether the sections are still loading. */
  loading: boolean
  /** Whether a manual refresh is under way. */
  refreshing?: boolean
}

/** Props of the hero. */
const props = withDefaults(defineProps<Props>(), {
  refreshing: false,
})

/** Events of ClientDashboardHero. */
defineEmits<{
  /** The person asked to reload every section. */
  refresh: []
}>()

/** Translator and the reader's language, for the date. */
const { t, locale } = useI18n()

/** Client store: the person and their services. */
const store = useClientStore()

/** Today's date in the reader's language; empty until mounted, so the server never prints another timezone's day. */
const today = ref('')

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** Time of the last finished load, "HH:mm"; empty until the first one ends. */
const updatedAt = ref('')

/** Services that are not running, with the reason the person should know. */
const troubled = computed(() => liveServices.value.filter(service => service.status !== ServiceStatus.Active))

/**
 * The reason a service is not running, in the reader's language.
 *
 * @param status - Billing status of the service.
 * @returns The reason as text.
 */
const reasonOf = (status: string): string => {
  if (status === ServiceStatus.Suspended) {
    return t('rdShell.dashboard.reasonSuspended')
  }
  return status === ServiceStatus.Pending ? t('rdShell.dashboard.reasonPending') : status
}

/** Colour of the health card by state: all fine, some need attention, none running. */
const healthTone = computed(() => {
  if (!totalCount.value || onlineCount.value === totalCount.value) {
    return totalCount.value ? { border: 'border-l-rd-ok', text: 'text-rd-ok' } : { border: 'border-l-rd-line', text: 'text-rd-muted' }
  }
  return onlineCount.value === 0 ? { border: 'border-l-rd-bad', text: 'text-rd-bad' } : { border: 'border-l-rd-warn', text: 'text-rd-warn' }
})

/** Services not removed by staff: what the ring counts. */
const liveServices = computed(() => store.services.filter(service => service.status !== ServiceStatus.Terminated))

/** Services running now. */
const onlineCount = computed(() => liveServices.value.filter(service => service.status === ServiceStatus.Active).length)

/** Services counted by the ring. */
const totalCount = computed(() => liveServices.value.length)

/** Share of services online, 0 to 100; a full ring when there is nothing to watch and nothing needs the person. */
const healthPercent = computed(() => {
  if (!totalCount.value) {
    return 0
  }
  return Math.round((onlineCount.value / totalCount.value) * 100)
})

/** The greeting, with the first name once known. */
const greeting = computed(() => {
  const name = store.user?.firstName?.trim()
  if (!name) {
    return t('rdShell.dashboard.greetingNoName')
  }
  return t('client.dashboard.greeting', { name })
})

/** The verdict after the greeting: all clear, or how many things need the person. */
const verdict = computed(() => {
  if (props.attentionCount === 0) {
    return t('client.dashboard.allClear')
  }
  return props.attentionCount === 1
    ? t('client.dashboard.needsAttentionSingle')
    : t('client.dashboard.needsAttentionMultiple', { count: props.attentionCount })
})

/** The soonest renewal date of a running service that will renew; null when none has one. */
const nextRenewal = computed(() => {
  const dates = store.services
    .filter(service => service.status === ServiceStatus.Active && !service.endsAtPeriodEnd && service.nextRenewalAt)
    .map(service => service.nextRenewalAt as string)
    .sort()
  return dates[0] ?? null
})

/** One line of facts under the greeting. */
const summary = computed(() => {
  if (!store.services.length) {
    return t('rdShell.dashboard.noServicesYet')
  }
  const parts = [t('rdShell.dashboard.servicesOnline', { count: onlineCount.value })]
  if (nextRenewal.value) {
    parts.push(t('rdShell.dashboard.nextCharge', { date: formatDate(nextRenewal.value) }))
  }
  return parts.join(' · ')
})

/**
 * Stamps "now" as the time of the last update.
 *
 * @returns Nothing.
 */
const stamp = (): void => {
  updatedAt.value = format(new Date(), 'HH:mm')
}

onMounted(() => {
  const now = new Date()
  // date-fns, not Intl: Chrome has no `hy` data in Intl and printed the English date on /hy (#1687).
  today.value = formatLongDate(now, locale.value, { weekday: true })
  if (!props.loading) {
    stamp()
  }
})

watch(() => [props.loading, props.refreshing], ([isLoading, isRefreshing]) => {
  if (!isLoading && !isRefreshing) {
    stamp()
  }
})
</script>
