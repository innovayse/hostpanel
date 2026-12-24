<template>
  <UiStack gap="lg" data-testid="client-dashboard">
    <!-- The greeting answers "is everything all right?" before any detail: all clear, or how many things need the reader. -->
    <UiReveal :step="0">
      <ClientDashboardHero
        :attention-count="attentionCount"
        :loading="statsLoading"
        :refreshing="refreshing"
        @refresh="refresh"
      />
    </UiReveal>

    <!-- Not a customer account: a staff identity signed into the client portal. The API
         said so with a code, so this is one explanation with somewhere to go, not four red
         alerts about a failure that never happened. -->
    <ClientNoProfileNotice v-if="store.clientProfileMissing" />

    <!-- Whatever the API said about the sections that did not load, with a way to try again. Shown above the counts,
         because the counts below are zeros in exactly this case and reading them as "nothing here yet" is the
         misunderstanding this banner exists to prevent. -->
    <UiAlert v-if="loadErrors.length" variant="error" :title="$t('rdShell.dashboard.loadFailed')" data-testid="dashboard-load-errors">
      <UiText v-for="message in loadErrors" :key="message" :as="UiTextTag.P" size="sm">{{ message }}</UiText>
      <UiButton size="sm" variant="subtle" class="mt-2" :loading="refreshing" data-testid="dashboard-load-retry" @click="refresh">
        <RefreshCw :size="13" :stroke-width="2" class="mr-1" />
        {{ $t('rdShell.dashboard.retry') }}
      </UiButton>
    </UiAlert>

    <!-- What needs the reader comes first, each with its own fix; the counters follow. -->
    <ClientDashboardAlerts />

    <UiReveal :step="1">
      <ClientDashboardStatGrid :loading="statsLoading" />
    </UiReveal>

    <!-- Main column (services, quick actions, invoices and tickets) beside the aside (balance, promo, timeline). -->
    <UiBlock class="grid items-start gap-4 sm:gap-6 xl:grid-cols-[minmax(0,1fr)_340px]">
      <UiStack gap="lg" class="min-w-0">
        <UiReveal :step="2">
          <ClientDashboardServicesCard v-if="store.mayDo(Permission.ViewProductsServices)" />
        </UiReveal>

        <UiScrollReveal>
          <ClientDashboardQuickActions />
        </UiScrollReveal>

        <UiScrollReveal>
          <UiGrid cols="2" gap="lg">
            <ClientDashboardInvoicesCard v-if="store.mayDo(Permission.ViewPayInvoices)" />
            <ClientDashboardTicketsCard v-if="store.mayDo(Permission.ViewOpenSupportTickets)" />
          </UiGrid>
        </UiScrollReveal>

        <UiScrollReveal>
          <UiGrid cols="2" gap="lg">
            <ClientDashboardDomainsCard v-if="store.mayDo(Permission.ViewDomains)" />
            <ClientDashboardNewsCard />
          </UiGrid>
        </UiScrollReveal>
      </UiStack>

      <UiStack gap="md" :as="UiStackTag.Aside" class="min-w-0">
        <UiReveal :step="3">
          <ClientDashboardCreditCard v-if="store.mayDo(Permission.ViewPayInvoices)" />
        </UiReveal>
        <UiReveal :step="4">
          <ClientDashboardPromoCard v-if="store.mayDo(Permission.PlaceNewOrders)" />
        </UiReveal>
        <UiReveal :step="5">
          <ClientDashboardActivityCard />
        </UiReveal>
      </UiStack>
    </UiBlock>

    <!-- Cards plugins add; read after the page mounts, nothing at all without plugins. -->
    <PluginSlot :slot-id="PluginSlotId.DashboardCards" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Client dashboard: the account at a glance. A hero with the greeting, the verdict and a ring of services online; what
 * needs the reader; counters that count up; the services as cards with usage bars; quick actions; invoices, tickets,
 * domains and news; and beside them the balance with its trend, a domain promo and a timeline of what happened, then
 * the cards plugins add.
 *
 * The page loads the data through the stores and lays the sections out; each section reads its own slice from the
 * store, and the derived lists live in {@link useDashboardSummary}.
 */
import { RefreshCw } from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { useContentStore } from '~/stores/content'
import { PluginSlotId } from '~/types/pluginslotid'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.nav.dashboard')

/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()
/** Content store: the announcements the dashboard shows. */
const contentStore = useContentStore()

await useAsyncData('client-dashboard', () => store.fetchAll())
await useAsyncData('client-dashboard-news', () => contentStore.loadRecentNews())

/** Counter loading flag, the de-duplicated load errors and the lists behind the attention cards, derived from the store. */
const { statsLoading, loadErrors, servicesNeedingSetup, unpaidInvoices, expiringDomains } = useDashboardSummary()

/** How many things need the reader: one per attention card the page shows. */
const attentionCount = computed(() =>
  [servicesNeedingSetup.value.length, unpaidInvoices.value.length, expiringDomains.value.length].filter(count => count > 0).length)

/** True while a manual refresh is in flight. */
const refreshing = ref(false)

/**
 * Reloads every dashboard section, bypassing the store's cache.
 *
 * @returns Nothing.
 */
const refresh = async (): Promise<void> => {
  refreshing.value = true
  try {
    await store.fetchAll(true)
  } finally {
    refreshing.value = false
  }
}
</script>
