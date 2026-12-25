<template>
  <UiCard padding="none" class="flex h-full flex-col overflow-hidden" data-testid="service-usage-chart">
    <UiBlock class="flex flex-wrap items-center justify-between gap-3 border-b border-rd-line px-5 py-4">
      <UiHeading :level="3" size="bare" class="text-base font-semibold text-rd-text">{{ $t('rdService.chart.title') }}</UiHeading>
      <UiBlock v-if="usage" as="span" class="text-xs text-rd-muted" data-testid="service-usage-updated">{{ $t('rdService.chart.updated', { date: formatDateTime(usage.updatedAt) }) }}</UiBlock>
    </UiBlock>

    <UiBlock v-if="!usage" class="flex flex-1 flex-col items-center justify-center gap-3 px-4 py-8 sm:px-6 sm:py-10 text-center" data-testid="service-usage-empty">
      <UiBlock as="span" class="grid h-12 w-12 place-items-center rounded-full bg-rd-surface-2 text-rd-muted">
        <Activity :size="22" :stroke-width="1.75" />
      </UiBlock>
      <UiText size="sm" weight="semibold">{{ $t('rdService.chart.emptyTitle') }}</UiText>
      <UiText size="sm" tone="subtle" class="max-w-xs">{{ $t('rdService.chart.emptyBody') }}</UiText>
    </UiBlock>

    <UiBlock v-else class="grid flex-1 grid-cols-1 items-center gap-4 p-4 sm:grid-cols-2 sm:gap-6 sm:p-5">
      <UiBlock v-for="ring in rings" :key="ring.key" class="flex items-center gap-4" :data-testid="`service-usage-ring-${ring.key}`">
        <UiRing :value="ring.share" :size="112" :stroke="3.6">
          <UiBlock as="span" class="font-display text-xl font-bold text-rd-text">
            <template v-if="ring.limited"><UiCountUp :value="Math.round(ring.share)" :decimals="0" suffix="%" /></template>
            <InfinityIcon v-else :size="24" :stroke-width="2" class="text-rd-muted" />
          </UiBlock>
        </UiRing>
        <UiBlock class="min-w-0">
          <UiText :as="UiTextTag.Span" size="xs" weight="semibold" tone="subtle" class="block uppercase tracking-normal sm:tracking-wider">{{ ring.label }}</UiText>
          <UiText :as="UiTextTag.Span" size="lg" weight="bold" class="block tabular-nums">{{ ring.used }}</UiText>
          <UiText :as="UiTextTag.Span" size="xs" tone="subtle" class="block">{{ ring.limit }}</UiText>
        </UiBlock>
      </UiBlock>
    </UiBlock>

  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceUsageChart. The service's resource use as two rings, disk and bandwidth, that sweep from nothing to their
 * share when the card appears, the share counting up in the middle (an infinity sign for an unlimited quota), with the
 * amounts beside each ring and when the server last reported them. With no report yet it says so instead of drawing
 * empty rings. Only the figures the server reported are drawn: the platform keeps no history to chart over time.
 */
import { computed } from 'vue'
import { Activity, Infinity as InfinityIcon } from 'lucide-vue-next'
import type { ServiceUsage } from '~/types/serviceusage'
import { formatDateTime } from '~/utils/formatDate'
import { hasUsageLimit, usagePercent } from '~/utils/serviceUsage'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ServiceUsageChart. */
interface Props {
  /** The figures the server last reported; null when it reported none. */
  usage: ServiceUsage | null
}

/** One ring. */
interface Ring {
  /** Stable key. */
  key: string
  /** What the ring measures. */
  label: string
  /** Share used, 0 to 100; a small arc for an unlimited quota. */
  share: number
  /** Whether the quota has a limit. */
  limited: boolean
  /** The amount used, as text. */
  used: string
  /** The allowance, as text. */
  limit: string
}

/** The props. */
const props = defineProps<Props>()

/** The arc an unlimited quota shows, in percent of the ring: a hint of use, not a share. */
const UNLIMITED_ARC = 12

/** Translates a key into the active locale. */
const { t, locale } = useI18n()

/**
 * Writes megabytes the way a person reads them: MB below a gigabyte, GB above.
 *
 * @param mb - The amount in megabytes.
 * @returns The amount with its unit.
 */
const size = (mb: number): string => {
  const format = (value: number, digits: number): string => new Intl.NumberFormat(locale.value, { maximumFractionDigits: digits }).format(value)
  return mb >= 1024 ? `${format(mb / 1024, 1)} GB` : `${format(mb, 0)} MB`
}

/**
 * Builds one ring from a used amount and its allowance.
 *
 * @param key - Stable key.
 * @param label - What is measured.
 * @param used - Use so far, in megabytes.
 * @param limit - The allowance, in megabytes; 0 is unlimited.
 * @returns The ring.
 */
const buildRing = (key: string, label: string, used: number, limit: number): Ring => {
  const limited = hasUsageLimit(limit)
  return {
    key,
    label,
    share: limited ? usagePercent(used, limit) : UNLIMITED_ARC,
    limited,
    used: size(used),
    limit: limited ? t('rdService.chart.of', { limit: size(limit) }) : t('rdService.kpi.unlimited'),
  }
}

/** The two rings; none without a report. */
const rings = computed<Ring[]>(() => {
  const usage = props.usage
  if (!usage) {
    return []
  }
  return [
    buildRing('disk', t('client.services.disk'), usage.diskUsedMb, usage.diskLimitMb),
    buildRing('bandwidth', t('client.services.bandwidth'), usage.bandwidthUsedMb, usage.bandwidthLimitMb),
  ]
})
</script>
