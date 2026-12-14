<template>
  <UiBlock as="section" class="rd-hero p-4 sm:p-6 lg:p-8" data-testid="dashboard-hero">
    <UiBlock class="rd-grid-bg" aria-hidden="true" />
    <UiBlock class="flex flex-col gap-6 lg:flex-row lg:items-center lg:justify-between">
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
          <UiBlock as="span" v-if="!loading" class="rd-grad-text">{{ verdict }}</UiBlock>
        </UiText>
        <UiSkeleton v-if="loading" shape="line" width="three-quarters" class="max-w-md" />
        <UiText v-else :as="UiTextTag.P" size="sm" tone="inherit" class="text-rd-muted" data-testid="dashboard-health-line">{{ summary }}</UiText>
      </UiBlock>

      <UiBlock class="flex flex-wrap items-center gap-3">
        <UiBlock
          class="rd-glass-card flex items-center gap-4 rounded-2xl px-4 py-3"
          data-testid="dashboard-health"
        >
          <UiRing :value="healthPercent" :size="60">
            <UiBlock as="span" class="font-mono text-sm font-bold text-rd-text">
              <UiCountUp :value="healthPercent" />
            </UiBlock>
          </UiRing>
          <UiBlock class="flex flex-col gap-0.5">
            <UiBlock as="span" class="flex items-center gap-2 text-sm font-semibold text-rd-text">
              <UiBlock as="span" v-if="onlineCount > 0" class="rd-live-dot text-rd-ok" aria-hidden="true" />
              {{ $t('rdShell.dashboard.healthTitle') }}
            </UiBlock>
            <UiBlock as="span" class="text-[13px] text-rd-muted">
              {{ totalCount ? $t('rdShell.dashboard.healthHint', { online: onlineCount, total: totalCount }) : $t('rdShell.dashboard.healthNone') }}
            </UiBlock>
          </UiBlock>
        </UiBlock>
        <UiIconButton
          :icon="refreshing ? Loader2 : RefreshCw"
          :label="$t('common.refresh')"
          variant="subtle"
          :disabled="refreshing"
          :class="refreshing ? '[&>svg]:animate-spin' : ''"
          testid="dashboard-refresh"
          @click="$emit('refresh')"
        />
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
import { formatDate } from '~/utils/formatDate'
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

/** Services not removed by staff: what the ring counts. */
const liveServices = computed(() => store.services.filter(service => service.status !== ServiceStatus.Terminated))

/** Services running now. */
const onlineCount = computed(() => liveServices.value.filter(service => service.status === ServiceStatus.Active).length)

/** Services counted by the ring. */
const totalCount = computed(() => liveServices.value.length)

/** Share of services online, 0 to 100; a full ring when there is nothing to watch and nothing needs the person. */
const healthPercent = computed(() => {
  if (!totalCount.value) {
    return props.attentionCount ? 0 : 100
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

/** The soonest renewal date of a running service; null when none has one. */
const nextRenewal = computed(() => {
  const dates = store.services
    .filter(service => service.status === ServiceStatus.Active && service.nextRenewalAt)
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

onMounted(() => {
  const now = new Date()
  today.value = new Intl.DateTimeFormat(locale.value, { weekday: 'long', day: 'numeric', month: 'long' }).format(now)
})
</script>
