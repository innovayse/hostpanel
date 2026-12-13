<template>
  <UiStack gap="lg">
    <UiPageHeader :title="$t('client.services.title')" :description="$t('client.services.subtitle')" :icon="Server" class="!mb-0" />

    <!-- Loading: the stat strip and the cards in the shape they will take. -->
    <UiBlock v-if="store.servicesLoading" class="flex flex-col gap-6" role="status" :aria-label="$t('ui.loading')" data-testid="services-loading">
      <UiBlock class="grid grid-cols-2 gap-4 lg:grid-cols-4">
        <UiSkeleton v-for="i in 4" :key="`stat-${i}`" shape="block" class="h-24" />
      </UiBlock>
      <UiSkeleton shape="block" class="h-11" />
      <UiBlock class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
        <UiSkeleton v-for="i in 6" :key="`card-${i}`" shape="block" class="h-44" />
      </UiBlock>
    </UiBlock>

    <!-- Not a customer account. Checked before the failure branch: this is a state the
         API reported, not a fault, and it carries its own explanation and a way out. -->
    <ClientNoProfileNotice v-else-if="store.clientProfileMissing" />

    <!-- Failed. Checked before the empty state, which is otherwise what a failure renders as:
         the list is empty either way, and only this branch knows which of the two it is. -->
    <UiAlert v-else-if="store.servicesError" variant="error" data-testid="services-error">{{ store.servicesError }}</UiAlert>

    <UiCard v-else-if="!store.services.length" padding="none" class="relative overflow-hidden rounded-panel border-dashed">
      <UiBlock class="pointer-events-none absolute -top-24 left-1/2 h-48 w-96 -translate-x-1/2 rounded-full bg-primary-500/15 blur-3xl" aria-hidden="true" />
      <UiEmptyState :icon="Server" :title="$t('client.services.empty')" :description="$t('rdService.list.emptyBody')">
        <UiButton variant="primary" :to="SITE_HOSTING_PATH" class="shadow-glow-primary" data-testid="services-browse-hosting">
          <Plus :size="16" :stroke-width="2" class="mr-2" />
          {{ $t('client.services.browseHosting') }}
        </UiButton>
      </UiEmptyState>
    </UiCard>

    <template v-else>
      <UiAlert v-if="servicesNeedingSetup.length > 0" variant="info" :title="setupAlertTitle" data-testid="services-setup-alert">
        {{ $t('client.dashboard.setupAlertSubtitle') }}
      </UiAlert>

      <UiAlert v-if="management.upgradedTrialId !== null" variant="success" data-testid="services-trial-upgraded">
        {{ $t('client.services.trial.success') }}
      </UiAlert>

      <!-- The strip of counters; each one filters the list when clicked. -->
      <UiBlock class="grid grid-cols-2 gap-4 lg:grid-cols-4" data-testid="services-stats">
        <UiReveal v-for="(stat, index) in stats" :key="stat.key" :step="index">
          <UiButton
            variant="bare"
            :class="statClasses(stat)"
            :aria-pressed="filter === stat.filter"
            :data-testid="`services-stat-${stat.key}`"
            @click="filter = stat.filter"
          >
            <UiBlock as="span" :class="['grid h-10 w-10 shrink-0 place-items-center rounded-control', stat.tile]">
              <component :is="stat.icon" :size="18" :stroke-width="2" />
            </UiBlock>
            <UiBlock as="span" class="min-w-0 text-left">
              <UiBlock as="span" class="block text-xs font-semibold uppercase tracking-wider text-text-muted">{{ stat.label }}</UiBlock>
              <UiBlock as="span" class="block font-display text-2xl font-bold tracking-tight text-text-primary">
                <UiCountUp :value="stat.value" :decimals="0" />
              </UiBlock>
            </UiBlock>
          </UiButton>
        </UiReveal>
      </UiBlock>

      <!-- Filters: status chips, a search over name, domain and server, and the choice of cards or rows. -->
      <UiBlock class="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between" data-testid="services-filters">
        <UiBlock class="min-w-0 lg:flex-1">
          <UiChipTabs v-model="filter" :tabs="filterTabs" :label="$t('rdService.list.filterLabel')" class="[&>div]:!justify-start" testid="services-filter" />
        </UiBlock>
        <UiBlock class="flex items-center gap-2">
          <UiSearchInput v-model="query" :placeholder="$t('rdService.list.search')" class="w-full sm:w-64" testid="services-search" />
          <UiBlock as="span" class="inline-flex rounded-control border border-border bg-surface-inset p-0.5" role="group" :aria-label="$t('rdService.list.viewLabel')">
            <UiButton
              v-for="option in VIEW_OPTIONS"
              :key="option.value"
              variant="bare"
              :aria-pressed="view === option.value"
              :aria-label="$t(option.label)"
              :title="$t(option.label)"
              :class="viewClasses(option.value)"
              :data-testid="`services-view-${option.value}`"
              @click="view = option.value"
            >
              <component :is="option.icon" :size="16" :stroke-width="2" />
            </UiButton>
          </UiBlock>
        </UiBlock>
      </UiBlock>

      <!-- Nothing matches the filters: say so and offer to clear them. -->
      <UiCard v-if="!visibleServices.length" padding="none" class="rounded-panel border-dashed" data-testid="services-no-match">
        <UiEmptyState :icon="SearchX" :title="$t('rdService.list.noMatch')" :description="$t('rdService.list.noMatchBody')">
          <UiButton variant="secondary" data-testid="services-clear-filters" @click="clearFilters">
            <X :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('rdService.list.clear') }}
          </UiButton>
        </UiEmptyState>
      </UiCard>

      <!-- Cards. The card is a link, so the upgrade button sits beside it, never inside. The cards rise in one after another. -->
      <TransitionGroup
        v-else-if="view === ListView.Cards"
        tag="div"
        name="service-list"
        class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3"
        data-testid="services-list"
      >
        <UiReveal v-for="(service, index) in visibleServices" :key="service.id" :step="Math.min(index, 8)" class="flex flex-col gap-3">
          <ClientServicesServiceCard :service="service" :currency="clientCurrency" class="flex-1" />
          <ClientServicesTrialUpgrade :service="service" />
        </UiReveal>
      </TransitionGroup>

      <!-- Rows: the same services as a compact table that rises in row by row. -->
      <UiCard v-else padding="none" class="overflow-hidden" data-testid="services-list">
        <UiBlock class="hidden grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_auto] gap-4 border-b border-border bg-surface-inset px-5 py-2.5 text-xs font-semibold uppercase tracking-wider text-text-muted md:grid">
          <UiBlock as="span">{{ $t('rdService.list.colService') }}</UiBlock>
          <UiBlock as="span">{{ $t('client.services.status') }}</UiBlock>
          <UiBlock as="span">{{ $t('client.services.nextDue') }}</UiBlock>
          <UiBlock as="span" class="text-right">{{ $t('client.services.amount') }}</UiBlock>
          <UiBlock as="span" class="w-4" aria-hidden="true" />
        </UiBlock>
        <UiBlock class="divide-y divide-border" role="list">
          <UiReveal v-for="(service, index) in visibleServices" :key="service.id" :step="Math.min(index, 8)" role="listitem">
            <NuxtLink
              :to="serviceTarget(service)"
              class="group grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-4 gap-y-1 px-5 py-3.5 transition-colors duration-fast hover:bg-surface-hover md:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_auto]"
              :data-testid="`services-row-${service.id}`"
            >
              <UiBlock as="span" class="flex min-w-0 items-center gap-3">
                <UiLiveDot :tone="rowTone(service)" :live="isLive(service)" />
                <UiBlock as="span" class="min-w-0">
                  <UiBlock as="span" class="block truncate text-sm font-semibold text-text-primary group-hover:text-text-accent">{{ service.productName }}</UiBlock>
                  <UiBlock as="span" class="block truncate font-mono text-xs text-text-muted">{{ service.domain || $t('client.dashboard.noDomain') }}</UiBlock>
                </UiBlock>
              </UiBlock>
              <UiBlock as="span" class="justify-self-end md:justify-self-start">
                <UiBadge v-if="serviceAwaitsSetup(service)" variant="info" size="sm" rounded>{{ $t('client.dashboard.needsSetup') }}</UiBadge>
                <ClientStatusBadge v-else :status="service.status" />
              </UiBlock>
              <UiBlock as="span" class="text-xs tabular-nums text-text-secondary md:text-sm">{{ formatDate(service.nextRenewalAt) }}</UiBlock>
              <UiBlock as="span" class="text-right text-sm font-semibold tabular-nums text-text-primary">{{ formatCurrency(service.price, clientCurrency) }}</UiBlock>
              <ChevronRight :size="16" :stroke-width="2" class="hidden text-text-muted transition-transform duration-fast group-hover:translate-x-0.5 md:block" />
            </NuxtLink>
          </UiReveal>
        </UiBlock>
      </UiCard>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Service list: a strip of counters (all, live, needing attention, ended) that count up and filter the
 * list when clicked, status chips with counts, a search over name, domain and server, and the services as cards (the
 * same card the dashboard draws) or as compact rows, rising in one after another, plus a banner when some services
 * still need setup. Loading, missing-profile, failure, empty and "nothing matches" states each have their own look;
 * the list and its loading and failure state come from the client store.
 */
import { computed, ref } from 'vue'
import type { Component } from 'vue'
import { AlertTriangle, Archive, ChevronRight, LayoutGrid, List, Plus, Server, SearchX, X, Zap } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { clientServicePath, clientServiceSetupPath } from '~/constants/clientRoutes'
import type { ChipTab } from '~/types/chiptab'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { statusTone } from '~/utils/clientStatus'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Which services the list shows. */
enum ListFilter {
  /** Every service. */
  All = 'all',
  /** Running services. */
  Active = 'active',
  /** Services that need the reader: waiting for setup or payment, or suspended. */
  Attention = 'attention',
  /** Services that ended. */
  Ended = 'ended',
}

/** How the list is drawn. */
enum ListView {
  /** A grid of cards. */
  Cards = 'cards',
  /** Compact rows. */
  Rows = 'rows',
}

/** One counter of the strip. */
interface Stat {
  /** Stable key, also the suffix of its `data-testid`. */
  key: string
  /** The label. */
  label: string
  /** The number. */
  value: number
  /** Lucide icon. */
  icon: Component
  /** Colours of the icon tile. */
  tile: string
  /** The filter a click sets. */
  filter: ListFilter
}

/** The two ways to draw the list, with their icons and labels. */
const VIEW_OPTIONS: readonly { value: ListView; icon: Component; label: string }[] = [
  { value: ListView.Cards, icon: LayoutGrid, label: 'rdService.list.viewCards' },
  { value: ListView.Rows, icon: List, label: 'rdService.list.viewRows' },
]

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The client store that owns the service list and its loading and failure state. */
const store = useClientStore()

/**
 * What the client profile says these amounts are denominated in.
 *
 * The ISO 4217 code off the account (`ClientDto.Currency`). An account with no currency set
 * still passes nothing through rather than inventing one from the locale; `formatCurrency`
 * groups the digits either way.
 */
const clientCurrency = computed(() => ({ code: store.user?.currency }))

/** The service management store; reset so an earlier upgrade message does not linger. */
const management = useServiceManagementStore()
management.reset()

await useAsyncData('client-services', () => store.fetchServices(true))

/** The status filter chosen. */
const filter = ref<ListFilter>(ListFilter.All)

/** The search text. */
const query = ref('')

/** How the list is drawn. */
const view = ref<ListView>(ListView.Cards)

/** The hosting services that have no control-panel account yet; a digital service has nothing to set up. */
const servicesNeedingSetup = computed(() => store.services.filter(serviceAwaitsSetup))

/** Headline of the setup banner, singular or plural by how many services wait. */
const setupAlertTitle = computed(() =>
  servicesNeedingSetup.value.length === 1
    ? t('client.dashboard.setupAlertSingle')
    : t('client.dashboard.setupAlertMultiple', { count: servicesNeedingSetup.value.length })
)

/**
 * Which filter group a service falls into.
 *
 * @param service - The service.
 * @returns The group.
 */
const groupOf = (service: ClientService): ListFilter => {
  if (service.status === ServiceStatus.Terminated) {
    return ListFilter.Ended
  }
  if (service.status === ServiceStatus.Active && !serviceAwaitsSetup(service)) {
    return ListFilter.Active
  }
  return ListFilter.Attention
}

/** How many services each group holds. */
const counts = computed<Record<ListFilter, number>>(() => {
  const result: Record<ListFilter, number> = { [ListFilter.All]: store.services.length, [ListFilter.Active]: 0, [ListFilter.Attention]: 0, [ListFilter.Ended]: 0 }
  for (const service of store.services) {
    result[groupOf(service)] += 1
  }
  return result
})

/** The counters of the strip. */
const stats = computed<Stat[]>(() => [
  { key: 'all', label: t('rdService.list.statAll'), value: counts.value[ListFilter.All], icon: Server, tile: 'bg-gradient-brand text-on-brand shadow-glow-primary', filter: ListFilter.All },
  { key: 'active', label: t('rdService.list.statActive'), value: counts.value[ListFilter.Active], icon: Zap, tile: 'bg-tint-green text-status-green', filter: ListFilter.Active },
  { key: 'attention', label: t('rdService.list.statAttention'), value: counts.value[ListFilter.Attention], icon: AlertTriangle, tile: 'bg-tint-yellow text-status-yellow', filter: ListFilter.Attention },
  { key: 'ended', label: t('rdService.list.statEnded'), value: counts.value[ListFilter.Ended], icon: Archive, tile: 'bg-surface-inset text-text-secondary', filter: ListFilter.Ended },
])

/** The status chips, each with how many services it would show. */
const filterTabs = computed<ChipTab<ListFilter>[]>(() => [
  { value: ListFilter.All, label: t('rdService.list.filterAll'), count: counts.value[ListFilter.All], testid: 'services-filter-all' },
  { value: ListFilter.Active, label: t('rdService.list.filterActive'), count: counts.value[ListFilter.Active], testid: 'services-filter-active' },
  { value: ListFilter.Attention, label: t('rdService.list.filterAttention'), count: counts.value[ListFilter.Attention], testid: 'services-filter-attention' },
  { value: ListFilter.Ended, label: t('rdService.list.filterEnded'), count: counts.value[ListFilter.Ended], testid: 'services-filter-ended' },
])

/** The services that pass the filter and the search. */
const visibleServices = computed(() => {
  const needle = query.value.trim().toLowerCase()
  return store.services.filter((service) => {
    if (filter.value !== ListFilter.All && groupOf(service) !== filter.value) {
      return false
    }
    if (!needle) {
      return true
    }
    return [service.productName, service.domain, service.server?.name].some(value => value?.toLowerCase().includes(needle))
  })
})

/**
 * Class list of a counter: a card that lifts on hover and is framed in the brand colour while its filter is on.
 *
 * @param stat - The counter.
 * @returns The classes.
 */
const statClasses = (stat: Stat): string => [
  'group flex w-full !justify-start gap-3 !rounded-card border bg-ui-surface p-4 shadow-elevation-card transition duration-base ease-out hover:-translate-y-0.5 hover:shadow-elevation-hover',
  filter.value === stat.filter ? 'border-primary-500/50 ring-1 ring-primary-500/30' : 'border-border hover:border-border-strong',
].join(' ')

/**
 * Class list of a view toggle.
 *
 * @param value - The view it chooses.
 * @returns The classes.
 */
const viewClasses = (value: ListView): string => [
  'h-8 w-8 !rounded-[calc(var(--radius-control)-2px)] transition-colors duration-fast',
  view.value === value ? 'bg-ui-surface text-text-primary shadow-elevation-card' : 'text-text-muted hover:text-text-primary',
].join(' ')

/**
 * Where a row leads: the setup wizard while the service waits for it, its page otherwise.
 *
 * @param service - The service.
 * @returns The path.
 */
const serviceTarget = (service: ClientService): string => (serviceAwaitsSetup(service) ? clientServiceSetupPath(service.id) : clientServicePath(service.id))

/**
 * Whether a row's dot breathes: only a running, set-up service is live.
 *
 * @param service - The service.
 * @returns True when live.
 */
const isLive = (service: ClientService): boolean => !serviceAwaitsSetup(service) && service.status === ServiceStatus.Active

/**
 * Colour of a row's dot.
 *
 * @param service - The service.
 * @returns The tone.
 */
const rowTone = (service: ClientService): UiTone => (serviceAwaitsSetup(service) ? UiTone.Info : statusTone(service.status))

/**
 * Clears the filter and the search.
 */
const clearFilters = (): void => {
  filter.value = ListFilter.All
  query.value = ''
}
</script>

<style scoped>
.service-list-move {
  transition: transform var(--duration-base) var(--ease-out);
}

.service-list-leave-active {
  display: none;
}
</style>
