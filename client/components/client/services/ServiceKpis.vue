<template>
  <UiBlock class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4" data-testid="service-kpis">
    <UiReveal :step="0" class="h-full">
      <ClientServicesUsageBar
        v-if="usage && hasUsageLimit(usage.diskLimitMb)"
        :label="$t('client.services.disk')"
        :used-mb="usage.diskUsedMb"
        :limit-mb="usage.diskLimitMb"
      />
      <UiBlock v-else :class="TILE_CLASSES" data-testid="service-kpi-disk">
        <UiBlock class="flex items-center justify-between gap-2">
          <UiBlock as="span" :class="EYEBROW_CLASSES">{{ $t('client.services.disk') }}</UiBlock>
          <UiBlock as="span" :class="PILL_CLASSES">{{ usage ? $t('rdService.kpi.unlimited') : $t('rdService.kpi.noData') }}</UiBlock>
        </UiBlock>
        <UiBlock as="span" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
          <template v-if="usage"><UiCountUp :value="usage.diskUsedMb" :decimals="0" /> <UiBlock as="small" :class="UNIT_CLASSES">MB</UiBlock></template>
          <template v-else>—</template>
        </UiBlock>
        <UiBlock as="span" class="mt-auto text-xs text-rd-muted">{{ usage ? $t('rdService.kpi.used') : $t('rdService.kpi.noDataHint') }}</UiBlock>
      </UiBlock>
    </UiReveal>

    <UiReveal :step="1" class="h-full">
      <ClientServicesUsageBar
        v-if="usage && hasUsageLimit(usage.bandwidthLimitMb)"
        :label="$t('client.services.bandwidth')"
        :used-mb="usage.bandwidthUsedMb"
        :limit-mb="usage.bandwidthLimitMb"
        tone="secondary"
      />
      <UiBlock v-else :class="TILE_CLASSES" data-testid="service-kpi-bandwidth">
        <UiBlock class="flex items-center justify-between gap-2">
          <UiBlock as="span" :class="EYEBROW_CLASSES">{{ $t('client.services.bandwidth') }}</UiBlock>
          <UiBlock as="span" :class="PILL_CLASSES">{{ usage ? $t('rdService.kpi.unlimited') : $t('rdService.kpi.noData') }}</UiBlock>
        </UiBlock>
        <UiBlock as="span" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
          <template v-if="usage"><UiCountUp :value="usage.bandwidthUsedMb" :decimals="0" /> <UiBlock as="small" :class="UNIT_CLASSES">MB</UiBlock></template>
          <template v-else>—</template>
        </UiBlock>
        <UiBlock v-if="usage" class="mt-auto h-6 w-full">
          <UiSparkline :points="SPARK_POINTS" color="var(--rd-grad-to)" />
        </UiBlock>
        <UiBlock v-else as="span" class="mt-auto text-xs text-rd-muted">{{ $t('rdService.kpi.noDataHint') }}</UiBlock>
      </UiBlock>
    </UiReveal>

    <UiReveal :step="2" class="h-full">
      <UiBlock :class="TILE_CLASSES" data-testid="service-kpi-ssl">
        <UiBlock class="flex items-center justify-between gap-2">
          <UiBlock as="span" :class="EYEBROW_CLASSES">{{ $t('rdService.kpi.security') }}</UiBlock>
          <UiBlock as="span" :class="['rounded-pill px-2 py-0.5 text-xs font-semibold', sslPill.classes]">{{ sslPill.label }}</UiBlock>
        </UiBlock>
        <UiBlock as="span" class="flex items-center gap-2 font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
          <component :is="ssl?.valid ? ShieldCheck : ShieldAlert" :size="26" :stroke-width="2" :class="ssl?.valid ? 'text-rd-ok' : 'text-rd-warn'" />
          SSL
        </UiBlock>
        <UiBlock as="span" class="mt-auto text-xs text-rd-muted">{{ sslLine }}</UiBlock>
      </UiBlock>
    </UiReveal>

    <UiReveal :step="3" class="h-full">
      <UiBlock :class="TILE_CLASSES" data-testid="service-kpi-renewal">
        <UiBlock class="flex items-center justify-between gap-2">
          <UiBlock as="span" :class="EYEBROW_CLASSES">{{ $t(RENEWAL_TITLE_KEYS[renewal.kind]) }}</UiBlock>
          <UiBlock v-if="renewal.kind === ServiceRenewalKind.Renews" as="span" :class="PILL_CLASSES">{{ amount }}</UiBlock>
        </UiBlock>
        <UiBlock as="span" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
          <template v-if="daysLeft !== null">
            <UiCountUp :value="daysLeft" :decimals="0" /> <UiBlock as="small" :class="UNIT_CLASSES">{{ $t('rdService.kpi.days') }}</UiBlock>
          </template>
          <template v-else>{{ formatDate(renewal.date) }}</template>
        </UiBlock>
        <UiBlock v-if="daysLeft !== null" class="mt-auto h-1.5 w-full overflow-hidden rounded-full bg-rd-surface-3" aria-hidden="true">
          <UiBlock :class="['renew-fill h-full rounded-full', daysLeft <= 7 ? 'bg-rd-warn' : 'bg-gradient-brand', CYCLE_WIDTHS[cycleStep]]" />
        </UiBlock>
        <UiBlock as="span" class="text-xs text-rd-muted">{{ renewalLine }}</UiBlock>
      </UiBlock>
    </UiReveal>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServiceKpis. The metric row at the top of the service overview, four tiles that rise in one after another: disk and
 * bandwidth (a quota tile whose figure counts up and whose bar grows when the server reported a limit, otherwise the
 * amount used with "unlimited", or "no data yet" when the server reported nothing), the certificate (valid, invalid or
 * missing, with its expiry) and the next renewal (the days left counting up, a bar of how much of the period is gone,
 * the date and the amount); a service set to end counts down to its end, one that has ended only says when. Every figure is read from the service and its hosting info; nothing is invented.
 */
import { computed } from 'vue'
import { ShieldAlert, ShieldCheck } from 'lucide-vue-next'
import type { ClientService } from '~/types/clientservice'
import type { HostingInfo } from '~/types/hostinginfo'
import type { CurrencyInfo } from '~/utils/formatCurrency'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { ServiceRenewalKind, serviceRenewal } from '~/utils/serviceRenewal'
import { hasUsageLimit } from '~/utils/serviceUsage'

/** Props of ServiceKpis. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** The service's nameservers and certificate. */
  hostingInfo: HostingInfo
  /** What the account says the amounts are denominated in. */
  currency?: CurrencyInfo
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  currency: () => ({}),
})

/** Frame of a tile, the same as the quota tile's. */
const TILE_CLASSES = 'group flex h-full flex-col gap-3 rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-4 sm:p-5 shadow-[var(--rd-shadow-1)] transition duration-base ease-out hover:-translate-y-0.5 hover:border-rd-line-strong hover:shadow-[var(--rd-shadow-2)]'

/** The small uppercase label of a tile. */
const EYEBROW_CLASSES = 'text-xs font-semibold uppercase tracking-normal sm:tracking-wider text-rd-muted'

/** A quiet pill beside the label. */
const PILL_CLASSES = 'rounded-pill bg-rd-surface-2 px-2 py-0.5 text-xs font-medium text-rd-muted'

/** The unit after a large figure. */
const UNIT_CLASSES = 'font-sans text-sm font-medium tracking-normal text-rd-muted'

/** The rising line drawn under an unlimited bandwidth figure: an ornament, not a history (none is kept). */
const SPARK_POINTS: number[] = [4, 6, 12, 10, 15, 16, 17]

/** Width of the renewal bar in tenths, written out so Tailwind emits them. */
const CYCLE_WIDTHS: readonly string[] = ['w-0', 'w-[10%]', 'w-[20%]', 'w-[30%]', 'w-[40%]', 'w-1/2', 'w-[60%]', 'w-[70%]', 'w-[80%]', 'w-[90%]', 'w-full']

/** Milliseconds in a day. */
const DAY_MS = 86_400_000

/** Days in a renewal period the bar measures against when the cycle is not known in days. */
const PERIOD_DAYS = 30

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The usage the server last reported; null when none. */
const usage = computed(() => props.service.usage)

/** The certificate; null when none was found. */
const ssl = computed(() => props.hostingInfo.ssl)

/** The pill of the certificate tile. */
const sslPill = computed(() => {
  if (!ssl.value) {
    return { label: t('rdService.kpi.sslMissing'), classes: 'bg-rd-warn/12 text-rd-warn' }
  }
  return ssl.value.valid
    ? { label: t('rdService.kpi.sslValid'), classes: 'bg-rd-ok/12 text-rd-ok' }
    : { label: t('rdService.kpi.sslInvalid'), classes: 'bg-rd-bad/12 text-rd-bad' }
})

/** The line under the certificate: until when it runs, or that none was found. */
const sslLine = computed(() => (ssl.value ? t('rdService.kpi.sslUntil', { date: formatDate(ssl.value.expiryDate) }) : t('rdService.kpi.sslNone')))

/** The title of the renewal tile, by what the date means. */
const RENEWAL_TITLE_KEYS: Readonly<Record<ServiceRenewalKind, string>> = {
  [ServiceRenewalKind.Renews]: 'rdService.kpi.renewal',
  [ServiceRenewalKind.Ends]: 'client.services.endsOn',
  [ServiceRenewalKind.Ended]: 'client.services.endedOn',
}

/** The billing date of the service and what it means. */
const renewal = computed(() => serviceRenewal(props.service))

/** Whole days until the service renews or ends, never below zero; null once it has ended or while it has no date. */
const daysLeft = computed<number | null>(() => {
  if (renewal.value.kind === ServiceRenewalKind.Ended || !renewal.value.date) {
    return null
  }
  const due = new Date(renewal.value.date).getTime()
  return Number.isFinite(due) ? Math.max(0, Math.ceil((due - Date.now()) / DAY_MS)) : null
})

/** How much of a month-long period is gone, in tenths, for the renewal bar. */
const cycleStep = computed(() => {
  const left = Math.min(PERIOD_DAYS, daysLeft.value ?? PERIOD_DAYS)
  return Math.round(((PERIOD_DAYS - left) / PERIOD_DAYS) * 10)
})

/** The recurring amount. */
const amount = computed(() => formatCurrency(props.service.price, props.currency))

/** The renewal date line. */
const renewalLine = computed(() => {
  const { kind, date } = renewal.value
  if (kind === ServiceRenewalKind.Ended) {
    return t('rdService.kpi.endedHint')
  }
  if (!date) {
    return t('rdService.kpi.noRenewal')
  }
  return t(kind === ServiceRenewalKind.Ends ? 'client.services.endsNotice' : 'rdService.kpi.renewsOn', { date: formatDate(date) })
})
</script>

<style scoped>
.renew-fill {
  transform-origin: left center;
  animation: rd-grow-x 1.2s cubic-bezier(0.2, 0.8, 0.2, 1) 0.3s both;
}

@media (prefers-reduced-motion: reduce) {
  .renew-fill {
    animation: none;
  }
}
</style>
