<template>
  <NuxtLink
    :to="target"
    :class="cardClasses"
    :data-testid="testid"
    @pointermove="spotlight"
  >
    <UiBlock class="flex items-center gap-3">
      <UiBlock as="span"
        class="grid h-11 w-11 shrink-0 place-items-center rounded-xl transition-transform duration-300 ease-out group-hover:scale-105"
        :class="look.tone ? ICON_TONE_CLASSES[look.tone] : 'bg-gradient-brand text-on-brand shadow-[var(--rd-glow)]'"
        aria-hidden="true"
      >
        <component :is="look.icon" :size="20" :stroke-width="1.9" />
      </UiBlock>
      <UiBlock class="min-w-0 flex-1">
        <UiText
          :as="UiTextTag.H3"
          size="inherit"
          tone="inherit"
          weight="semibold"
          truncate
          class="text-[15px] tracking-tight text-rd-text transition-colors duration-150 group-hover:text-rd-accent"
        >
          {{ service.productName }}
        </UiText>
        <UiText :as="UiTextTag.P" size="xs" tone="inherit" truncate class="font-mono text-rd-faint">{{ subtitle }}</UiText>
      </UiBlock>
      <UiBlock class="flex shrink-0 items-center gap-1.5">
        <slot name="actions" />
        <ClientServicesTrialBadge :service="service" />
        <UiBadge v-if="awaitsSetup" variant="info" size="sm" data-testid="service-needs-setup">{{ $t('client.dashboard.needsSetup') }}</UiBadge>
        <template v-else>
          <UiBlock as="span" v-if="isLive" class="rd-live-dot text-rd-ok" aria-hidden="true" />
          <ClientStatusBadge :status="service.status" />
        </template>
      </UiBlock>
    </UiBlock>

    <!-- Usage: disk and traffic as bars that fill when seen; a quiet line when the server reported nothing. -->
    <UiBlock v-if="meters.length" class="grid grid-cols-2 gap-3">
      <UiBlock v-for="meter in meters" :key="meter.key">
        <UiBlock class="mb-1.5 flex justify-between gap-2 whitespace-nowrap text-xs text-rd-muted">
          <UiBlock as="span">{{ meter.label }}</UiBlock>
          <UiBlock as="span" class="font-mono text-[11.5px] text-rd-text">{{ meter.text }}</UiBlock>
        </UiBlock>
        <UiMeter :value="meter.percent" tone="auto" :label="meter.label" />
      </UiBlock>
    </UiBlock>
    <UiText v-else-if="!awaitsSetup" :as="UiTextTag.P" size="xs" tone="inherit" class="text-rd-faint">{{ $t('rdShell.dashboard.usage.noUsage') }}</UiText>

    <UiBlock class="mt-auto flex flex-wrap items-center justify-between gap-2 border-t border-dashed border-rd-line pt-3 text-[13px] text-rd-muted">
      <UiBlock as="span">{{ renewal }}</UiBlock>
      <UiBlock as="span">
        <b class="font-mono font-semibold text-rd-text">{{ formatCurrency(service.price, currency) }}</b>
        <UiBlock as="span" class="text-xs text-rd-faint"> / {{ $t('rdShell.dashboard.perCycle') }}</UiBlock>
      </UiBlock>
    </UiBlock>
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * One service on the dashboard, in the redesigned look: a tile marking its kind, the name with the domain and server in
 * a monospace line, a breathing dot and the status badge (or the setup badge), disk and traffic bars that fill as they
 * come into view, and under a dashed rule the renewal date and the price per cycle. The whole card links to the service,
 * or to its setup wizard while it waits for setup; it lifts and a soft spotlight follows the pointer when hovered.
 * The `actions` slot puts the control-panel shortcut beside the status.
 */
import type { Component } from 'vue'
import { Archive, Box, Cpu, Globe, HardDrive, KeyRound, Mail, Package, Puzzle, Server, ShieldCheck } from 'lucide-vue-next'
import { clientServicePath, clientServiceSetupPath } from '~/constants/clientRoutes'
import type { ClientService } from '~/types/clientservice'
import { ProductType } from '~/types/producttype'
import { ServiceStatus } from '~/types/servicestatus'
import type { CurrencyInfo } from '~/utils/formatCurrency'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { hasUsageLimit, usagePercent } from '~/utils/serviceUsage'
import { UiTextTag, UiTone } from '~/utils/ui/enums'
import { FOCUS_RING, ICON_TONE_CLASSES } from '~/utils/ui/tones'

/** Props of ClientDashboardServiceTile. */
interface Props {
  /** The service the card shows. */
  service: ClientService
  /** What the account says the amounts are denominated in. */
  currency: CurrencyInfo
  /** `data-testid` of the card. */
  testid?: string
}

/** How the tile of one kind of service looks. */
interface ServiceLook {
  /** Lucide icon of the kind. */
  icon: Component
  /** Tint of the tile; none paints it with the brand gradient. */
  tone?: UiTone
}

/** One usage bar. */
interface UsageMeter {
  /** Stable key. */
  key: string
  /** Caption. */
  label: string
  /** Used over limit, as text. */
  text: string
  /** Share used, 0 to 100. */
  percent: number
}

/** The props, read for the link, the tile, the bars and the status. */
const props = withDefaults(defineProps<Props>(), { testid: undefined })

/** Translator for the captions built here. */
const { t } = useI18n()

/** Megabytes in a gigabyte, for the usage captions. */
const MB_PER_GB = 1024

/** Tile per kind of service: hosting wears the brand gradient, the rest a quiet tint. */
const LOOKS: Record<ProductType, ServiceLook> = {
  [ProductType.SharedHosting]: { icon: Server },
  [ProductType.Vps]: { icon: Cpu, tone: UiTone.Info },
  [ProductType.Dedicated]: { icon: HardDrive, tone: UiTone.Info },
  [ProductType.Domain]: { icon: Globe, tone: UiTone.Primary },
  [ProductType.Ssl]: { icon: ShieldCheck, tone: UiTone.Success },
  [ProductType.Email]: { icon: Mail, tone: UiTone.Secondary },
  [ProductType.Addon]: { icon: Puzzle, tone: UiTone.Default },
  [ProductType.Backup]: { icon: Archive, tone: UiTone.Default },
  [ProductType.Digital]: { icon: Package, tone: UiTone.Secondary },
  [ProductType.Licence]: { icon: KeyRound, tone: UiTone.Warning },
  [ProductType.Other]: { icon: Box, tone: UiTone.Default },
}

/** Whether the card says "needs setup" and links to the wizard; never for a digital service. */
const awaitsSetup = computed(() => serviceAwaitsSetup(props.service))

/** Where the card leads: the setup wizard while the service waits for it, its page otherwise. */
const target = computed(() => (awaitsSetup.value ? clientServiceSetupPath(props.service.id) : clientServicePath(props.service.id)))

/** The tile of the service's kind; an unknown kind gets the generic box. */
const look = computed<ServiceLook>(() => LOOKS[props.service.productType] ?? LOOKS[ProductType.Other])

/** The monospace line: the domain (or the words for none) and the server's name when one is assigned. */
const subtitle = computed(() => {
  const domain = props.service.domain || t('client.dashboard.noDomain')
  return props.service.server?.name ? `${domain} · ${props.service.server.name}` : domain
})

/** Whether the status dot breathes: only a running service is live. */
const isLive = computed(() => !awaitsSetup.value && props.service.status === ServiceStatus.Active)

/**
 * Writes megabytes the short way: gigabytes from one up, megabytes below.
 *
 * @param mb - The amount in megabytes.
 * @returns The amount with its unit.
 */
const size = (mb: number): string => (mb >= MB_PER_GB ? `${(mb / MB_PER_GB).toFixed(1)} GB` : `${Math.round(mb)} MB`)

/** The bars the server reported figures for; a resource without a limit reads "Unlimited" with an empty bar. */
const meters = computed<UsageMeter[]>(() => {
  const usage = props.service.usage
  if (!usage) {
    return []
  }
  const rows: Array<[string, string, number, number]> = [
    ['disk', t('rdShell.dashboard.usage.disk'), usage.diskUsedMb, usage.diskLimitMb],
    ['bandwidth', t('rdShell.dashboard.usage.bandwidth'), usage.bandwidthUsedMb, usage.bandwidthLimitMb],
  ]
  return rows.map(([key, label, used, limit]) => ({
    key,
    label,
    text: hasUsageLimit(limit) ? `${size(used)} / ${size(limit)}` : t('rdShell.dashboard.usage.unlimited'),
    percent: usagePercent(used, limit),
  }))
})

/** The renewal line, or the em dash of an unknown date. */
const renewal = computed(() => t('rdShell.dashboard.renews', { date: formatDate(props.service.nextRenewalAt) }))

/** Class list of the card: frame, lift, spotlight, and the info frame while setup is due. */
const cardClasses = computed(() => [
  'rd-card rd-lift rd-spot group flex h-full flex-col gap-4 p-4 sm:p-5',
  FOCUS_RING,
  awaitsSetup.value ? '!border-rd-info/40' : '',
].join(' '))

/**
 * Moves the hover spotlight to the pointer.
 *
 * @param event - The pointer move over the card.
 * @returns Nothing.
 */
const spotlight = (event: PointerEvent): void => {
  const card = event.currentTarget as HTMLElement
  const box = card.getBoundingClientRect()
  card.style.setProperty('--rd-mx', `${event.clientX - box.left}px`)
  card.style.setProperty('--rd-my', `${event.clientY - box.top}px`)
}
</script>
