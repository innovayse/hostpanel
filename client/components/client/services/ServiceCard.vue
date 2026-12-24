<template>
  <NuxtLink :to="target" :class="cardClasses" :data-testid="testid ?? `service-card-${service.id}`">
    <!-- Decoration: a brand glow that wakes on hover and a hairline of the brand gradient along the top edge. -->
    <UiBlock as="span" class="pointer-events-none absolute -right-12 -top-12 h-32 w-32 rounded-full bg-rd-accent/15 opacity-0 blur-2xl transition-opacity duration-slow group-hover:opacity-100" aria-hidden="true" />
    <UiBlock as="span" class="pointer-events-none absolute inset-x-0 top-0 h-px origin-left scale-x-0 bg-gradient-brand transition-transform duration-slow ease-out group-hover:scale-x-100" aria-hidden="true" />
    <UiStack direction="row" align="center" gap="sm">
      <UiTile size="lg" :icon="look.icon" :tone="look.tone" :class="look.tone ? '' : 'bg-gradient-brand text-on-brand shadow-glow-primary'" />
      <UiStack gap="none" class="min-w-0 flex-1">
        <UiText :as="UiTextTag.H3" size="sm" weight="semibold" truncate class="transition-colors duration-fast group-hover:text-rd-accent">
          {{ service.productName }}
        </UiText>
        <UiText :as="UiTextTag.Span" size="xs" tone="subtle" truncate class="font-mono">{{ subtitle }}</UiText>
      </UiStack>
      <UiStack direction="row" align="center" gap="xs" class="flex-shrink-0">
        <slot name="actions" />
        <ClientServicesTrialBadge :service="service" />
        <UiLiveDot :tone="dotTone" :live="isLive" />
        <UiBadge v-if="awaitsSetup" variant="info" size="sm" data-testid="service-needs-setup">{{ $t('client.dashboard.needsSetup') }}</UiBadge>
        <ClientStatusBadge v-else :status="service.status" />
      </UiStack>
    </UiStack>

    <ClientServicesUsageBar
      v-if="service.usage && hasUsageLimit(service.usage.diskLimitMb)"
      :label="$t('client.services.diskUsage')"
      :used-mb="service.usage.diskUsedMb"
      :limit-mb="service.usage.diskLimitMb"
    />

    <UiStack direction="row" justify="between" align="center" gap="xs" wrap class="mt-auto border-t border-dashed border-rd-line pt-3">
      <UiText :as="UiTextTag.Span" size="xs" tone="subtle">
        {{ $t(service.endsAtPeriodEnd ? 'client.services.endsOn' : 'client.services.nextDue') }}
        <UiText :as="UiTextTag.Span" size="inherit" tone="muted" weight="medium" class="tabular-nums">{{ formatDate(service.endsAtPeriodEnd ? (service.endsAt ?? service.nextRenewalAt) : service.nextRenewalAt) }}</UiText>
      </UiText>
      <UiText :as="UiTextTag.Span" size="xs" tone="subtle">
        {{ $t('client.services.amount') }}
        <UiText :as="UiTextTag.Span" size="inherit" weight="semibold" class="tabular-nums">{{ formatCurrency(service.price, currency) }}</UiText>
      </UiText>
    </UiStack>
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * ServiceCard. One service as a card, shared by the service list and the dashboard: a tile that marks the kind of service,
 * the name with the domain (and server) in a monospace line, a live status dot with the status badge (or a "needs setup"
 * badge, never for a digital service), a disk-usage bar when the server reported a limit, and under a dashed rule the next
 * renewal date and the recurring amount. The whole card links to the service, or to its setup wizard while it has no
 * control-panel account yet, and lifts a little when hovered, a soft brand glow waking in its corner and a gradient
 * hairline drawing along its top edge. The `actions` slot puts a small control (the dashboard's
 * control-panel shortcut) beside the status.
 */
import { computed } from 'vue'
import type { Component } from 'vue'
import { Archive, Box, Cpu, Globe, HardDrive, KeyRound, Mail, Package, Puzzle, Server, ShieldCheck } from 'lucide-vue-next'
import { clientServicePath, clientServiceSetupPath } from '~/constants/clientRoutes'
import type { ClientService } from '~/types/clientservice'
import { ProductType } from '~/types/producttype'
import { ServiceStatus } from '~/types/servicestatus'
import { statusTone } from '~/utils/clientStatus'
import type { CurrencyInfo } from '~/utils/formatCurrency'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { hasUsageLimit } from '~/utils/serviceUsage'
import { UiTextTag, UiTone } from '~/utils/ui/enums'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of ServiceCard. */
interface Props {
  /** The service the card shows. */
  service: ClientService
  /** What the account says the amounts are denominated in. */
  currency: CurrencyInfo
  /** `data-testid` of the card; `service-card-{id}` when omitted. */
  testid?: string
}

/** How the tile of one kind of service looks. */
interface ServiceLook {
  /** Lucide icon of the kind. */
  icon: Component
  /** Tint of the tile; none paints it with the brand gradient. */
  tone?: UiTone
}

/** The props, read for the link, the tile and the status. */
const props = withDefaults(defineProps<Props>(), { testid: undefined })

/** Translator for the subtitle built here. */
const { t } = useI18n()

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

/** Colour of the status dot: the badge's tone, or the setup badge's. */
const dotTone = computed(() => (awaitsSetup.value ? UiTone.Info : statusTone(props.service.status)))

/** Class list of the card: frame, the lift on hover, and the accent frame while setup is due. */
const cardClasses = computed(() => [
  'group relative isolate flex h-full flex-col gap-4 overflow-hidden rounded-[var(--rd-r-lg)] border bg-rd-surface p-4 sm:p-5 shadow-[var(--rd-shadow-1)]',
  'transition duration-base ease-out hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)]',
  FOCUS_RING,
  awaitsSetup.value ? 'border-rd-info/30 hover:border-rd-info/50' : 'border-rd-line hover:border-rd-line-strong',
].join(' '))
</script>
