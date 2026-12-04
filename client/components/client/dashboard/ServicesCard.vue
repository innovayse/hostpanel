<template>
  <UiCard data-testid="dashboard-services">
    <UiCardHeader :title="$t('client.dashboard.activeServices')">
      <UiButton size="sm" variant="subtle" :to="CLIENT_SERVICES_PATH" data-testid="dashboard-services-all">
        {{ $t('client.dashboard.viewAll') }}
        <ArrowRight :size="12" :stroke-width="2" class="ml-1.5" />
      </UiButton>
    </UiCardHeader>

    <UiStack v-if="store.servicesLoading" gap="sm">
      <UiSkeleton v-for="i in 3" :key="i" shape="block" class="h-12" />
    </UiStack>

    <UiEmptyState v-else-if="!store.services.length" :icon="Server" :title="$t('client.dashboard.noActiveServices')" class="!py-6" data-testid="dashboard-services-empty">
      <UiButton size="sm" variant="subtle" :to="SITE_HOSTING_PATH" data-testid="dashboard-place-order">{{ $t('client.dashboard.placeOrder') }}</UiButton>
    </UiEmptyState>

    <UiStack v-else gap="sm">
      <ClientDashboardListRow
        v-for="service in store.services.slice(0, 4)"
        :key="service.id"
        :to="serviceAwaitsSetup(service) ? clientServiceSetupPath(service.id) : clientServicePath(service.id)"
        :testid="`dashboard-service-${service.id}`"
      >
        <UiStack direction="row" align="center" gap="sm" class="min-w-0">
          <Server :size="16" :stroke-width="2" class="flex-shrink-0 text-primary-600 dark:text-primary-400" />
          <UiStack gap="none" class="min-w-0">
            <UiText size="sm" weight="medium" truncate>{{ service.productName }}</UiText>
            <UiText size="xs" tone="subtle" truncate>{{ service.domain || $t('client.dashboard.noDomain') }}</UiText>
          </UiStack>
        </UiStack>
        <UiStack direction="row" align="center" gap="sm">
          <UiIconButton
            v-if="canSignIn(service)"
            :icon="ssoLoading === service.id ? Loader : undefined"
            :label="$t('client.services.actionOpenPanel')"
            :title="$t('client.services.actionOpenPanel')"
            variant="ghost"
            size="sm"
            :disabled="ssoLoading === service.id"
            :testid="`dashboard-service-panel-${service.id}`"
            @click.stop.prevent="openPanel(service)"
          >
            <ClientServicesServicePanelIcon v-if="ssoLoading !== service.id" :service="service" :fallback="Monitor" :size="14" />
          </UiIconButton>
          <ClientServicesTrialBadge :service="service" />
          <UiBadge v-if="serviceAwaitsSetup(service)" variant="info" size="sm">{{ $t('client.dashboard.needsSetup') }}</UiBadge>
          <ClientStatusBadge v-else :status="service.status" />
        </UiStack>
      </ClientDashboardListRow>
    </UiStack>

    <UiText v-if="ssoError" size="xs" tone="danger" class="mt-3" data-testid="dashboard-sso-error">{{ ssoError }}</UiText>

    <ClientServicesServicePanelLoginDialog v-if="panelLogin" :details="panelLogin" @close="management.closePanelLogin()" />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * The dashboard's "Active Services" card: the first four services with their status, a
 * control-panel shortcut for active ones and a setup badge for those not yet provisioned.
 */
import { CLIENT_SERVICES_PATH, clientServicePath, clientServiceSetupPath } from '~/constants/clientRoutes'
import { storeToRefs } from 'pinia'
import { ArrowRight, Loader, Monitor, Server } from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import type { ClientService } from '~/types/clientservice'
import { canSignInToControlPanel } from '~/utils/controlPanel'
import { SITE_HOSTING_PATH } from '~/constants/siteRoutes'

/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Service management store: opens the panel and keeps the sentence of a refused sign-in. */
const management = useServiceManagementStore()

/** The API's sentence for the last refused panel sign-in, and the details to sign in by hand when the panel cannot sign anybody in. */
const { ssoError, panelLogin } = storeToRefs(management)

/**
 * Whether the control-panel shortcut is offered for a service.
 *
 * @param service - The listed service.
 * @returns True for an active service on a known host when the person may sign in with single sign-on.
 */
const canSignIn = (service: ClientService): boolean =>
  canSignInToControlPanel(service, store.mayDo(Permission.AllowSingleSignOn))

/** Id of the service whose control-panel sign-in is under way, or null. */
const ssoLoading = ref<number | null>(null)

/**
 * Opens the service's control panel through single sign-on; a refusal leaves the API's own sentence under the list.
 *
 * @param service - The service whose control panel to open.
 * @returns Nothing.
 */
const openPanel = async (service: ClientService): Promise<void> => {
  if (ssoLoading.value) {
    return
  }
  ssoLoading.value = service.id
  try {
    await management.openPanel(String(service.id))
  } finally {
    ssoLoading.value = null
  }
}
</script>
