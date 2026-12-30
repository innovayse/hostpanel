<template>
  <UiBlock as="section" class="service-hero relative isolate overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-1)]" data-testid="service-header">
    <!-- Decoration only: a fading grid and two slow glows in the brand colours. -->
    <UiBlock class="hero-grid pointer-events-none absolute inset-0 -z-10" aria-hidden="true" />
    <UiBlock class="hero-glow hero-glow-a pointer-events-none absolute -z-10 rounded-full bg-rd-accent/20 blur-3xl" aria-hidden="true" />
    <UiBlock class="hero-glow hero-glow-b pointer-events-none absolute -z-10 rounded-full bg-rd-info/20 blur-3xl" aria-hidden="true" />

    <UiBlock class="p-4 sm:p-7">
      <UiBlock class="flex flex-col gap-4 sm:gap-5 lg:flex-row lg:items-center lg:justify-between">
        <UiBlock class="flex min-w-0 items-center gap-4">
          <UiBlock as="span" class="hero-tile relative grid h-14 w-14 shrink-0 place-items-center rounded-[var(--rd-r-lg)] bg-gradient-brand text-on-brand shadow-glow-primary">
            <component :is="kindIcon" :size="26" :stroke-width="2" />
          </UiBlock>
          <UiBlock class="min-w-0">
            <UiBlock class="flex flex-wrap items-center gap-x-3 gap-y-1.5">
              <UiHeading :level="1" size="bare" class="min-w-0 break-words font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
                {{ service.domain || service.productName }}
              </UiHeading>
              <UiBlock
as="span"
                :class="['inline-flex items-center gap-2 rounded-pill border px-2.5 py-1 text-xs font-semibold', statusPillClasses]"
                data-testid="service-live-status"
              >
                <UiLiveDot :tone="statusTone(service.status)" :live="isActive" />
                <UiBlock as="span" :class="STATUS_TEXT[statusTone(service.status)] ?? 'text-rd-muted'" data-testid="status-badge">{{ statusLabel }}</UiBlock>
              </UiBlock>
              <ClientServicesTrialBadge :service="service" />
            </UiBlock>
            <UiBlock class="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-rd-muted">
              <UiBlock v-if="planLine" as="span" class="break-words" data-testid="service-header-plan">{{ planLine }}</UiBlock>
              <UiBlock v-if="planLine && sinceText" as="span" class="text-rd-muted" aria-hidden="true">·</UiBlock>
              <UiBlock v-if="sinceText" as="span" class="text-rd-muted" data-testid="service-header-since">{{ sinceText }}</UiBlock>
            </UiBlock>
          </UiBlock>
        </UiBlock>

        <UiBlock class="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center lg:shrink-0 lg:flex-nowrap">
          <UiButton
            v-if="service.domain"
            :href="websiteUrl(service.domain)"
            target="_blank"
            rel="noopener noreferrer"
            variant="secondary"
            class="w-full justify-center rounded-control sm:w-auto"
            data-testid="service-hero-website"
          >
            <ExternalLink :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('client.services.visitWebsite') }}
          </UiButton>
          <UiButton
            v-if="canLogin"
            variant="primary"
            :loading="ssoLoading"
            class="hero-cta w-full justify-center rounded-control shadow-glow-primary sm:w-auto transition duration-base ease-out hover:-translate-y-0.5"
            data-testid="service-panel-login"
            @click="emit('panel')"
          >
            <ClientServicesServicePanelIcon v-if="!ssoLoading" :service="service" :fallback="Monitor" class="mr-2" />
            {{ $t('client.services.actionOpenPanel') }}
          </UiButton>
        </UiBlock>
      </UiBlock>

      <dl
        v-if="facts.length"
        class="mt-6 grid grid-cols-1 gap-x-6 gap-y-4 border-t border-rd-line pt-5 sm:grid-cols-2 lg:grid-cols-4"
        data-testid="service-facts"
      >
        <UiBlock
          v-for="(fact, index) in facts"
          :key="fact.key"
          class="fact min-w-0 animate-rise"
          :class="FACT_DELAYS[index] ?? ''"
          :data-testid="`service-fact-${fact.key}`"
        >
          <dt class="mb-1.5 text-xs font-semibold uppercase tracking-normal sm:tracking-wider text-rd-muted">{{ fact.label }}</dt>
          <dd class="min-w-0">
            <UiBlock
v-if="fact.copy"
              as="span"
              class="group/copy inline-flex max-w-full items-center gap-1 rounded-control border border-rd-line bg-rd-surface-2 py-0.5 pl-2.5 pr-0.5 transition-colors duration-fast hover:border-rd-accent/60"
            >
              <UiBlock as="span" :class="['min-w-0 break-all text-sm font-medium text-rd-text', fact.mono ? 'font-mono text-[13px]' : '']">{{ fact.value }}</UiBlock>
              <UiCopyButton
                :value="fact.copy"
                :label="`${$t('common.copy')}: ${fact.label}`"
                :copied-label="$t('common.copied')"
                :testid="`service-copy-${fact.key}`"
              />
            </UiBlock>
            <UiBlock v-else as="span" class="text-sm font-semibold text-rd-text tabular-nums">{{ fact.value }}</UiBlock>
          </dd>
        </UiBlock>
      </dl>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServiceHeader. The hero of the service detail page, drawn on a fading grid with two slow brand glows: a gradient tile
 * that marks the kind of service, the domain (the plan when there is none) with a status pill whose dot breathes while
 * the service is live, a line naming the plan and the server and since when the service exists, the two things people
 * come for (open the website, sign in to the control panel) and a strip of facts that rise in one after another, the
 * access details in chips that copy in one click: the IP address, the login, the nameservers, and the next charge.
 */
import { computed } from 'vue'
import type { Component } from 'vue'
import { Archive, Box, Cpu, ExternalLink, Globe, HardDrive, KeyRound, Mail, Monitor, Package, Puzzle, Server, ShieldCheck } from 'lucide-vue-next'
import type { ClientService } from '~/types/clientservice'
import { Permission } from '~/types/permission'
import { ProductType } from '~/types/producttype'
import { ServiceStatus } from '~/types/servicestatus'
import { useClientStore } from '~/stores/client'
import { canSignInToControlPanel, websiteUrl } from '~/utils/controlPanel'
import { statusTone } from '~/utils/clientStatus'
import type { CurrencyInfo } from '~/utils/formatCurrency'
import { formatCurrency } from '~/utils/formatCurrency'
import { ServiceRenewalKind, serviceRenewal } from '~/utils/serviceRenewal'
import { formatDate } from '~/utils/formatDate'

/** Props of ServiceHeader. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** Whether the control-panel sign-in is in flight. */
  ssoLoading: boolean
  /** The service's nameservers, from its hosting info; none when unknown. */
  nameservers?: string[]
  /** What the account says the amounts are denominated in; the next charge shows no symbol without it. */
  currency?: CurrencyInfo
}

/** One fact of the strip under the hero. */
interface Fact {
  /** Stable key, also the suffix of its `data-testid`. */
  key: string
  /** The translated label. */
  label: string
  /** The value shown. */
  value: string
  /** The text the copy button copies; no button when unset. */
  copy?: string
  /** Whether the value is set in the monospace face (addresses, logins). */
  mono?: boolean
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), {
  nameservers: () => [],
  currency: () => ({}),
})

/** Events the component raises. */
const emit = defineEmits<{
  /** The reader asked to sign in to the control panel. */
  panel: []
}>()

/** Entrance delays of the facts, written out so Tailwind emits them. */
const FACT_DELAYS: readonly string[] = ['[animation-delay:120ms]', '[animation-delay:200ms]', '[animation-delay:280ms]', '[animation-delay:360ms]']

/** Icon of the tile per kind of service. */
const KIND_ICONS: Record<ProductType, Component> = {
  [ProductType.SharedHosting]: Server,
  [ProductType.Vps]: Cpu,
  [ProductType.Dedicated]: HardDrive,
  [ProductType.Domain]: Globe,
  [ProductType.Ssl]: ShieldCheck,
  [ProductType.Email]: Mail,
  [ProductType.Addon]: Puzzle,
  [ProductType.Backup]: Archive,
  [ProductType.Digital]: Package,
  [ProductType.Licence]: KeyRound,
  [ProductType.Other]: Box,
}

/** Frame and tint of the status pill per tone. */
const STATUS_PILL: Record<string, string> = {
  success: 'border-rd-ok/25 bg-rd-ok/12',
  warning: 'border-rd-warn/25 bg-rd-warn/12',
  danger: 'border-rd-bad/25 bg-rd-bad/12',
  info: 'border-rd-info/25 bg-rd-info/12',
}

/** Text colour of the status word per tone. */
const STATUS_TEXT: Record<string, string> = {
  success: 'text-rd-ok',
  warning: 'text-rd-warn',
  danger: 'text-rd-bad',
  info: 'text-rd-info',
}

/** Translates a key into the active locale, and tells whether one exists. */
const { t, te } = useI18n()

/** The status word in the reader's language; a status the catalogue does not name is shown as the API sent it. */
const statusLabel = computed(() => {
  const key = `client.status.${props.service.status}`
  return te(key) ? t(key) : props.service.status
})

/** The client store, which knows what the signed-in person may do. */
const store = useClientStore()

/** Whether the control-panel button is offered: an active service on a known server, to a person allowed single sign-on. */
const canLogin = computed(() => canSignInToControlPanel(props.service, store.mayDo(Permission.AllowSingleSignOn)))

/** Whether the service is live, which makes its status dot breathe. */
const isActive = computed(() => props.service.status === ServiceStatus.Active)

/** Icon of the tile; an unknown kind gets the server. */
const kindIcon = computed<Component>(() => KIND_ICONS[props.service.productType] ?? Server)

/** Frame and tint of the status pill. */
const statusPillClasses = computed(() => STATUS_PILL[statusTone(props.service.status)] ?? 'border-rd-line bg-rd-surface-2')

/** The line under the title: the plan (or "no domain" when the title already is the plan) and the server. */
const planLine = computed(() => {
  // A plugin's offer has no domain to miss: its title already is the plan.
  if (props.service.isPluginOffer) {
    return ''
  }
  const head = props.service.domain ? props.service.productName : t('client.dashboard.noDomain')
  return [head, props.service.server?.name].filter(Boolean).join(' · ')
})

/** "Since <date>", from the order date. */
const sinceText = computed(() => (props.service.createdAt ? t('rdService.hero.since', { date: formatDate(props.service.createdAt) }) : ''))

/** The label of the billing date, by what the date means. */
const RENEWAL_LABEL_KEYS: Readonly<Record<ServiceRenewalKind, string>> = {
  [ServiceRenewalKind.Renews]: 'client.services.nextDueDate',
  [ServiceRenewalKind.Ends]: 'client.services.endsOn',
  [ServiceRenewalKind.Ended]: 'client.services.endedOn',
}

/** The facts the strip shows; a fact the API did not send is left out rather than drawn empty. */
const facts = computed<Fact[]>(() => {
  const list: Fact[] = []
  const ip = props.service.server?.ipAddress
  if (ip) {
    list.push({ key: 'ip', label: t('client.services.ipAddress'), value: ip, copy: ip, mono: true })
  }
  if (props.service.username) {
    list.push({ key: 'username', label: t('client.services.username'), value: props.service.username, copy: props.service.username, mono: true })
  }
  if (props.nameservers.length) {
    list.push({
      key: 'nameservers',
      label: t('client.services.nameservers'),
      value: props.nameservers.join(' · '),
      copy: props.nameservers.join('\n'),
      mono: true,
    })
  }
  const renewal = serviceRenewal(props.service)
  if (renewal.date) {
    list.push({
      key: 'next-due',
      label: t(RENEWAL_LABEL_KEYS[renewal.kind]),
      value: renewal.kind === ServiceRenewalKind.Renews
        ? `${formatDate(renewal.date)} · ${formatCurrency(props.service.price, props.currency)}`
        : formatDate(renewal.date),
    })
  }
  return list
})
</script>

<style scoped>
.hero-grid {
  background-image:
    linear-gradient(to right, var(--border) 1px, transparent 1px),
    linear-gradient(to bottom, var(--border) 1px, transparent 1px);
  background-size: 28px 28px;
  mask-image: radial-gradient(ellipse 70% 90% at 85% 0%, black 10%, transparent 70%);
  opacity: 0.7;
  animation: hero-grid-pan 24s linear infinite;
}

.hero-glow-a {
  width: 22rem;
  height: 22rem;
  top: -9rem;
  right: -4rem;
  animation: hero-drift 14s ease-in-out infinite alternate;
}

.hero-glow-b {
  width: 16rem;
  height: 16rem;
  bottom: -8rem;
  left: 30%;
  animation: hero-drift 18s ease-in-out -6s infinite alternate-reverse;
}

.hero-tile::after {
  content: '';
  position: absolute;
  inset: -4px;
  border-radius: inherit;
  border: 1px solid color-mix(in srgb, var(--rd-primary) 35%, transparent);
  animation: hero-halo 2.8s ease-out infinite;
}

@keyframes hero-grid-pan {
  to {
    background-position: 28px 28px;
  }
}

@keyframes hero-drift {
  from {
    transform: translate(0, 0) scale(1);
  }

  to {
    transform: translate(-2.5rem, 1.5rem) scale(1.15);
  }
}

@keyframes hero-halo {
  0% {
    opacity: 0.9;
    transform: scale(0.96);
  }

  100% {
    opacity: 0;
    transform: scale(1.22);
  }
}

@media (prefers-reduced-motion: reduce) {
  .hero-grid,
  .hero-glow,
  .hero-tile::after {
    animation: none;
  }
}
</style>
