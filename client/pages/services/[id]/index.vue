<template>
  <UiStack gap="lg">
    <UiBackLink :to="CLIENT_SERVICES_PATH" :label="$t('client.services.backTo')" testid="service-back" />

    <ClientServicesServicePageSkeleton v-if="pending" />

    <UiCard v-else-if="notFound" padding="none" class="rounded-[var(--rd-r-lg)] border-dashed">
      <UiEmptyState
        :icon="SearchX"
        :title="$t('client.services.notFound')"
        :description="$t('rdService.page.notFoundBody')"
        data-testid="service-not-found"
      >
        <UiButton variant="primary" :to="CLIENT_SERVICES_PATH" data-testid="service-not-found-back">{{ $t('client.services.backTo') }}</UiButton>
      </UiEmptyState>
    </UiCard>

    <!-- Any other failed read: the API's sentence and a way to read again. -->
    <UiCard v-else-if="error || !service" tone="bare" padding="none" class="flex flex-col items-center gap-4 rounded-[var(--rd-r-lg)] border-rd-bad/25 bg-rd-bad/12 px-4 py-8 text-center sm:px-6 sm:py-10">
      <UiBlock as="span" class="grid h-12 w-12 place-items-center rounded-full bg-rd-surface text-rd-bad shadow-[var(--rd-shadow-1)]">
        <AlertCircle :size="22" :stroke-width="2" />
      </UiBlock>
      <UiAlert variant="error" class="w-full max-w-xl text-left" data-testid="service-load-error">
        {{ error }}
        <template #action>
          <UiButton variant="outline" size="sm" class="shrink-0" data-testid="service-retry" @click="refreshService()">
            <RotateCw :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('common.retry') }}
          </UiButton>
        </template>
      </UiAlert>
    </UiCard>

    <template v-else>
      <ClientServicesServicePanelLoginDialog v-if="panelLogin" :details="panelLogin" @close="mgmt.closePanelLogin()" />
      <UiReveal :step="0">
        <ClientServicesServiceHeader
          :service="service"
          :sso-loading="ssoLoading"
          :nameservers="hostingInfo.nameservers"
          :currency="clientCurrency"
          @panel="openPanel"
        />
      </UiReveal>
      <ClientServicesServiceNotices :service="service" :service-id="serviceId" :cancel-status="cancelStatus" />

      <UiReveal :step="1">
        <ClientServicesServiceSidebar
          v-model:active-tab="activeTab"
          :service="service"
          :service-id="serviceId"
          :sso-loading="ssoLoading"
          :sso-error="ssoError"
          :plugin-tabs="pluginTabs"
          @panel="openPanel"
        />
      </UiReveal>

      <!-- Keyed by the open tab, so each panel rises in fresh when it is chosen. -->
      <UiBlock :key="activeTab" class="animate-rise">
          <UiStack v-if="activeTab === ServiceTab.Overview" gap="lg" data-testid="service-overview">
            <UiAlert
              v-if="service.status === ServiceStatus.Suspended && service.suspensionSource"
              variant="error"
              :icon-size="16"
              :live="false"
              :title="$t('client.services.suspendedReason')"
              data-testid="service-suspension-reason"
            >
              {{ $t(SUSPENSION_SOURCE_KEYS[service.suspensionSource]) }}
            </UiAlert>
            <ClientServicesServiceKpis v-if="!service.isPluginOffer" :service="service" :hosting-info="hostingInfo" :currency="clientCurrency" />
            <UiReveal :step="2">
              <ClientServicesServiceQuickActions
                :service="service"
                :sso-loading="ssoLoading"
                @panel="openPanel"
                @invoices="loadInvoices"
                @cancel="activeTab = ServiceTab.Cancel"
                @tab="activeTab = $event"
              />
            </UiReveal>
            <UiBlock v-if="!service.isPluginOffer" class="grid grid-cols-1 gap-4 xl:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)]">
              <UiReveal :step="3" class="min-w-0">
                <ClientServicesServiceUsageChart :usage="service.usage" />
              </UiReveal>
              <UiReveal :step="4" class="min-w-0">
                <ClientServicesServiceServerCard :service="service" :hosting-info="hostingInfo" :show-usage="false" />
              </UiReveal>
            </UiBlock>
            <UiReveal :step="5">
              <ClientServicesServiceDetailsCard :service="service" :currency="clientCurrency" />
            </UiReveal>
            <!-- Asks for the server's capabilities, so only a service that can be active is shown it; the card draws nothing for any other kind. -->
            <ClientServicesServiceServerActionsCard v-if="service.status === ServiceStatus.Active && !service.isPluginOffer" :service-id="serviceId" />
            <!-- A licence service carries the address it is bound to, also while it is pending; every other service has none. -->
            <ClientServicesServiceLicencePanel v-if="service.licenceBinding" :service="service" />
            <!-- Only an SSL service has a certificate, so no other service asks the certificate endpoint. -->
            <ClientServicesServiceCertificatePanel v-if="service.productType === ProductType.Ssl" :service="service" />
            <!-- Only a service whose product lets a client reinstall it; the backend checks it again. -->
            <ClientServicesServiceReinstallCard v-if="service.mayReinstall" :service-id="serviceId" />
            <ClientServicesServiceInvoicesCard v-if="store.mayDo(Permission.ViewPayInvoices)" />
          </UiStack>

          <ClientServicesServicePasswordForm v-else-if="activeTab === ServiceTab.Password" :service-id="serviceId" />
          <ClientServicesServicePlanChange
            v-else-if="activeTab === ServiceTab.PlanChange"
            :service-id="serviceId"
            @changed="mgmt.loadService(serviceId, true)"
          />
          <ClientServicesServiceCancelForm v-else-if="activeTab === ServiceTab.Cancel" :service-id="serviceId" />
          <ClientServicesServiceSshKeys v-else-if="activeTab === ServiceTab.Ssh" :service-id="serviceId" />
          <ClientServicesServicePluginPane v-else-if="activePluginWidget" :title="activePluginWidget.title ?? activePluginWidget.id">
            <!-- Keyed by tab and service: another tab or another service is a fresh, isolated widget, never a reused one. -->
            <PluginSlotWidget
              :key="`${activeTab}:${serviceId}`"
              :slot-id="PluginSlotId.ServiceTabs"
              :widget="activePluginWidget"
              :context="slotContext"
            />
          </ClientServicesServicePluginPane>
      </UiBlock>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Service detail, rebuilt after the redesign mock-up: a hero (domain, a breathing status, the website and control-panel
 * actions, access details that copy in a click) and notices, a row of tabs with action chips, and the panel the tab
 * selects, rising in as it opens (overview with the suspension reason, the metric tiles whose figures count up and bars
 * grow, the tools grid, the usage rings and the server card, details, the virtual server's controls for an active
 * service, the licence panel of a licence service, the certificate panel of a certificate service, and invoices; change
 * password; change plan; request cancellation). A shaped skeleton stands in while it loads, and a missing service or a
 * failed read each get their own state. Every in-flight flag and refusal sentence belongs to the service management store; the panels read
 * them there. A service that has no control-panel account yet is sent to its setup wizard. The
 * tabs plugins add follow the host's own and are marked "new"; each opens an isolated widget in a glowing frame.
 * A service that is a plugin's offer is no hosting: its overview keeps the tools for invoices and tickets, the
 * details and the invoices.
 */
import { AlertCircle, RotateCw, SearchX } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import { CLIENT_SERVICES_PATH, clientServiceSetupPath } from '~/constants/clientRoutes'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { usePluginSlot } from '~/composables/usePluginSlot'
import type { PluginSlotWidget as PluginSlotEntry } from '~/types/pluginslotwidget'
import { PluginSlotId } from '~/types/pluginslotid'
import { ProductType } from '~/types/producttype'
import { ServiceStatus } from '~/types/servicestatus'
import { ServiceTab } from '~/types/servicetab'
import { SuspensionSource } from '~/types/suspensionsource'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Builds a path in the active language. */
const localePath = useLocalePath()

/** The current route; its params name the record shown. */
const route = useRoute()
/** The client store: the signed-in client and the currency of the account. */
const store = useClientStore()

/** The id of the service in the route. */
const serviceId = route.params.id as string

/** The service management store; reset so a previous visit's success or error does not linger. */
const mgmt = useServiceManagementStore()

usePortalTitle('client.nav.services', () => mgmt.service?.domain || mgmt.service?.productName)
mgmt.reset()
/** Reactive state of the store this component renders. */
const { ssoLoading, ssoError, panelLogin } = storeToRefs(mgmt)

// The service, its hosting info and its cancellation status are read through the service store.
/** Loading flag of the service read, and the action that reads it again. */
const { pending, refresh: refreshService } = await useAsyncData(`client-service-${serviceId}`, () => mgmt.loadService(serviceId))

/** The service being shown; null until loaded or after a failed read. */
const service = computed(() => mgmt.service)

/** The sentence for a failed read. */
const error = computed(() => mgmt.serviceError)

/** Whether the read was refused because the client has no such service. */
const notFound = computed(() => mgmt.serviceNotFound)

await useAsyncData('client-user', () => store.fetchUser())

// Not awaited, and lazy: the endpoint probes the domain's DNS and certificate over the network, which
// takes over ten seconds for a domain that does not resolve yet (a new customer's normal state). The
// page opens with the service; the nameservers and certificate fill in when the probe answers (#1682).
// A plugin's offer is no hosting, so it has nothing to probe.
if (!mgmt.service?.isPluginOffer) {
  useAsyncData(`client-service-hosting-${serviceId}`, () => mgmt.loadHostingInfo(serviceId), { lazy: true })
}

/** The service's nameservers and certificate. */
const hostingInfo = computed(() => mgmt.hostingInfo)

await useAsyncData(`client-service-cancellation-${serviceId}`, () => mgmt.loadCancellationStatus(serviceId))

/** The sentence that names each suspension reason. */
const SUSPENSION_SOURCE_KEYS: Record<SuspensionSource, string> = {
  [SuspensionSource.Manual]: 'client.services.suspensionSources.manual',
  [SuspensionSource.Overdue]: 'client.services.suspensionSources.overdue',
  [SuspensionSource.DomainExpired]: 'client.services.suspensionSources.domainExpired',
  [SuspensionSource.Other]: 'client.services.suspensionSources.other',
}

/** Whether a cancellation is pending on the service, and of which type. */
const cancelStatus = computed(() => mgmt.cancelStatus)

/**
 * What the client profile says the service amounts are denominated in.
 *
 * The ISO 4217 code of the account (`ClientDto.Currency`). An account with no currency set still
 * passes nothing through: `formatCurrency` groups the digits and shows no symbol, which is the
 * honest rendering.
 */
const clientCurrency = computed(() => ({ code: store.user?.currency }))

/** The panel shown beside the side menu, a `ServiceTab` value or a plugin tab's key (a string so the menu can v-model it). */
const activeTab = ref<string>(ServiceTab.Overview)

/** The slot's context: the service this page shows, which the host verifies is the reader's. */
const slotContext = computed(() => ({ serviceId: String(serviceId) }))

/** The tabs plugins add to this service, read after the page mounts. */
const { widgets: pluginWidgets } = usePluginSlot(PluginSlotId.ServiceTabs, () => slotContext.value)

/**
 * The side-menu key of a plugin tab, kept apart from the host's own `ServiceTab` values. The menu renders it into
 * `data-testid="service-tab-<key>"`, so it uses dots: neither a plugin id nor a widget id may hold one, which keeps
 * the key unambiguous (a hyphen could not tell plugin `a-b` widget `c` from plugin `a` widget `b-c`).
 *
 * @param widget - The widget.
 * @returns The key.
 */
const pluginTabKey = (widget: PluginSlotEntry): string => `plugin.${widget.pluginId}.${widget.id}`

/** The plugin tabs as the side menu lists them; a widget with no title is labelled by its id. */
const pluginTabs = computed(() => pluginWidgets.value.map(widget => ({ key: pluginTabKey(widget), label: widget.title ?? widget.id })))

/** The plugin widget of the open tab, when a plugin tab is open. */
const activePluginWidget = computed(() => pluginWidgets.value.find(widget => pluginTabKey(widget) === activeTab.value))

/**
 * Reads the invoices raised against this service. The store keeps the list, the count of
 * unattributable invoices and any failure, so the card never claims "no invoices" without
 * evidence.
 *
 * @returns Resolves when the read has ended; the result is rendered from the store state.
 */
const loadInvoices = (): Promise<void> => mgmt.loadInvoices(serviceId)

/**
 * Signs the customer in to the control panel in a new tab.
 *
 * When the sign-in is refused the store keeps the API's own sentence in `ssoError` (the sidebar shows it) and
 * nothing is opened.
 *
 * @returns Resolves when the attempt has ended.
 */
const openPanel = (): Promise<void> => mgmt.openPanel(serviceId)

// A service that still waits for setup (Pending, as the backend requires; never a digital one) is not manageable yet: send it to the setup wizard.
watch(service, (current) => {
  if (!pending.value && current && serviceAwaitsSetup(current)) {
    navigateTo(localePath(clientServiceSetupPath(serviceId)))
  }
}, { immediate: true })

// The related invoices load when the page opens, for the overview card.
onMounted(() => {
  // The related invoices are for a person who may see invoices; anyone else is not asked to load them.
  if (store.mayDo(Permission.ViewPayInvoices)) {
    return loadInvoices()
  }
})
</script>
