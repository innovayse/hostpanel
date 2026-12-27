<template>
  <UiStack gap="lg">
    <UiPageHeroBand
      :title="$t('client.services.title')"
      :description="$t('client.services.subtitle')"
      :eyebrow="$t('rdPages.services.eyebrow')"
      :icon="Server"
      :actions="headerActions"
    >
      <UiHeroMetric
        v-for="stat in stats"
        :key="stat.key"
        :label="stat.label"
        :value="stat.value"
        :icon="stat.icon"
        :tone="stat.tone"
        :pulse="stat.pulse"
        :loading="store.servicesLoading"
        :testid="`services-metric-${stat.key}`"
      />
    </UiPageHeroBand>

    <!-- Loading: the filters and the cards in the shape they will take (the hero counters shimmer on their own). -->
    <UiBlock v-if="store.servicesLoading" class="flex flex-col gap-4 sm:gap-6" role="status" :aria-label="$t('ui.loading')" data-testid="services-loading">
      <UiSkeleton shape="block" class="h-11" />
      <UiBlock class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,20rem),1fr))] gap-4">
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

      <!-- Filters: status chips, a search over name, domain and server, and the choice of cards or rows. -->
      <UiBlock class="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between" data-testid="services-filters">
        <UiBlock class="min-w-0 lg:flex-1">
          <UiChipTabs v-model="filter" :tabs="filterTabs" :label="$t('rdService.list.filterLabel')" class="[&>div]:!justify-start" testid="services-filter" />
        </UiBlock>
        <UiBlock class="flex w-full items-center gap-2 lg:w-auto">
          <UiSearchInput v-model="query" :placeholder="$t('rdService.list.search')" class="min-w-0 flex-1 lg:w-96 lg:flex-none" testid="services-search" />
          <UiBlock as="span" class="inline-flex rounded-[var(--rd-r)] border border-rd-line bg-rd-surface-2 p-0.5" role="group" :aria-label="$t('rdService.list.viewLabel')">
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
        class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,20rem),1fr))] gap-4"
        data-testid="services-list"
      >
        <UiReveal v-for="(service, index) in visibleServices" :key="service.id" :step="Math.min(index, 8)" class="flex flex-col gap-3">
          <ClientServicesServiceCard :service="service" :currency="clientCurrency" class="flex-1" />
          <ClientServicesTrialUpgrade :service="service" />
        </UiReveal>
      </TransitionGroup>

      <!-- Rows: the same services as a compact table; on a phone UiTable draws each row as a card. -->
      <UiTable v-else :columns="5" data-testid="services-list">
        <template #head>
          <UiTableHead>
            <UiTableRow :hoverable="false">
              <UiTableTh>{{ $t('rdService.list.colService') }}</UiTableTh>
              <UiTableTh>{{ $t('client.services.status') }}</UiTableTh>
              <UiTableTh>{{ $t('client.services.nextDue') }}</UiTableTh>
              <UiTableTh align="right">{{ $t('client.services.amount') }}</UiTableTh>
              <UiTableTh class="w-10" />
            </UiTableRow>
          </UiTableHead>
        </template>
        <UiTableBody>
          <UiTableRow
            v-for="service in visibleServices"
            :key="service.id"
            :to="serviceTarget(service)"
            group
            :data-testid="`services-row-${service.id}`"
          >
            <UiTableTd>
              <UiBlock as="span" class="flex min-w-0 items-center gap-3">
                <UiLiveDot :tone="rowTone(service)" :live="isLive(service)" />
                <UiBlock as="span" class="min-w-0">
                  <UiBlock as="span" class="block truncate text-sm font-semibold text-rd-text group-hover:text-rd-accent">{{ service.productName }}</UiBlock>
                  <UiBlock as="span" class="block truncate font-mono text-xs font-normal text-rd-muted">{{ service.domain || $t('client.dashboard.noDomain') }}</UiBlock>
                </UiBlock>
              </UiBlock>
            </UiTableTd>
            <UiTableTd phone="badge">
              <UiBadge v-if="serviceAwaitsSetup(service)" variant="info" size="sm" rounded>{{ $t('client.dashboard.needsSetup') }}</UiBadge>
              <ClientStatusBadge v-else :status="service.status" />
            </UiTableTd>
            <UiTableTd class="tabular-nums text-rd-muted">{{ formatDate(serviceRenewal(service).date) }}<UiBlock v-if="serviceRenewal(service).kind !== ServiceRenewalKind.Renews" as="span" class="block text-xs">{{ $t(serviceRenewal(service).kind === ServiceRenewalKind.Ended ? 'client.services.endedOn' : 'client.services.endsOn') }}</UiBlock></UiTableTd>
            <UiTableTd align="right" class="font-semibold tabular-nums text-rd-text">{{ formatCurrency(service.price, clientCurrency) }}</UiTableTd>
            <UiTableTd phone="hidden" align="right">
              <ChevronRight :size="16" :stroke-width="2" class="inline-block text-rd-muted transition-transform duration-fast group-hover:translate-x-0.5" aria-hidden="true" />
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>
      </UiTable>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Service list: the page hero band with its counters (all, live, needing attention, ended) and the order action,
 * status chips with counts that filter the list, a search over name, domain and server, and the services as cards (the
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
import type { UiHeaderAction } from '~/types/uiheaderaction'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { statusTone } from '~/utils/clientStatus'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { ServiceRenewalKind, serviceRenewal } from '~/utils/serviceRenewal'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.nav.services')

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

/** One counter of the hero band. */
interface Stat {
  /** Stable key, also the suffix of its `data-testid`. */
  key: string
  /** The label. */
  label: string
  /** The number. */
  value: number
  /** Lucide icon. */
  icon: Component
  /** Colour of the counter. */
  tone: `${UiTone}`
  /** Whether the counter pulses: something there wants the reader. */
  pulse: boolean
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

/** The counters of the hero band. */
const stats = computed<Stat[]>(() => [
  { key: 'all', label: t('rdService.list.statAll'), value: counts.value[ListFilter.All], icon: Server, tone: UiTone.Primary, pulse: false },
  { key: 'active', label: t('rdService.list.statActive'), value: counts.value[ListFilter.Active], icon: Zap, tone: UiTone.Success, pulse: counts.value[ListFilter.Active] > 0 },
  { key: 'attention', label: t('rdService.list.statAttention'), value: counts.value[ListFilter.Attention], icon: AlertTriangle, tone: counts.value[ListFilter.Attention] ? UiTone.Warning : UiTone.Default, pulse: counts.value[ListFilter.Attention] > 0 },
  { key: 'ended', label: t('rdService.list.statEnded'), value: counts.value[ListFilter.Ended], icon: Archive, tone: UiTone.Default, pulse: false },
])

/** The action of the hero band: order a new service. */
const headerActions = computed<UiHeaderAction[]>(() => [
  { key: 'order', label: t('client.services.browseHosting'), icon: Plus, to: SITE_HOSTING_PATH, primary: true, testid: 'services-order' },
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
 * Class list of a view toggle.
 *
 * @param value - The view it chooses.
 * @returns The classes.
 */
const viewClasses = (value: ListView): string => [
  'h-11 w-11 sm:h-8 sm:w-8 rounded-[var(--rd-r-sm)] transition-colors duration-fast',
  view.value === value ? 'bg-rd-surface text-rd-text shadow-[var(--rd-shadow-1)]' : 'text-rd-muted hover:text-rd-text',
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
