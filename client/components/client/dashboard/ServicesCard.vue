<template>
  <UiBlock as="section" data-testid="dashboard-services">
    <UiBlock class="mb-3.5 flex items-center justify-between gap-3">
      <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" weight="semibold" class="font-display text-xl tracking-tight text-rd-text">{{ $t('rdShell.dashboard.services') }}</UiText>
      <NuxtLink
        :to="localePath(CLIENT_SERVICES_PATH)"
        class="group inline-flex min-h-11 items-center gap-1 text-[13px] font-semibold text-rd-accent sm:min-h-0"
        data-testid="dashboard-services-all"
      >
        {{ $t('rdShell.dashboard.allServices') }}
        <ArrowRight :size="14" :stroke-width="2" class="transition-transform duration-200 group-hover:translate-x-0.5" aria-hidden="true" />
      </NuxtLink>
    </UiBlock>

    <UiBlock v-if="store.servicesLoading" class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,20rem),1fr))] gap-4">
      <UiSkeleton v-for="i in 3" :key="i" shape="block" class="h-44 !rounded-2xl" />
    </UiBlock>

    <!-- No services: an inviting empty state with the first order one click away. -->
    <UiStack
      v-else-if="!store.services.length"
      align="center"
      gap="sm"
      class="rd-card rd-gradient-border px-4 py-8 sm:px-6 sm:py-10 text-center"
      data-testid="dashboard-services-empty"
    >
      <UiBlock as="span" class="rd-float grid h-14 w-14 place-items-center rounded-2xl bg-gradient-brand text-on-brand shadow-[var(--rd-glow)]" aria-hidden="true">
        <Server :size="24" :stroke-width="1.9" />
      </UiBlock>
      <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="max-w-sm text-rd-muted">{{ $t('client.dashboard.noActiveServices') }}</UiText>
      <NuxtLink
        :to="localePath(SITE_HOSTING_PATH)"
        class="rd-btn-brand inline-flex h-10 items-center gap-2 rounded-xl px-4 text-sm font-semibold"
        data-testid="dashboard-place-order"
      >
        <ShoppingCart :size="16" :stroke-width="2" aria-hidden="true" />
        {{ $t('client.dashboard.placeOrder') }}
      </NuxtLink>
    </UiStack>

    <!-- Cards, two abreast where the column is wide enough. -->
    <UiBlock v-else class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,20rem),1fr))] gap-4">
      <UiScrollReveal v-for="(service, index) in store.services.slice(0, 4)" :key="service.id" :step="index">
        <ClientDashboardServiceTile
          :service="service"
          :currency="clientCurrency"
          :testid="`dashboard-service-${service.id}`"
        >
          <template #actions>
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
          </template>
        </ClientDashboardServiceTile>
      </UiScrollReveal>
    </UiBlock>

    <UiText v-if="ssoError" size="xs" tone="danger" class="mt-3" data-testid="dashboard-sso-error">{{ ssoError }}</UiText>

    <ClientServicesServicePanelLoginDialog v-if="panelLogin" :details="panelLogin" @close="management.closePanelLogin()" />
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's services section: the first four services as redesigned cards with their live status, usage bars,
 * renewal and price, a control-panel shortcut for active ones and a setup badge for those not yet provisioned. While
 * loading, shimmering placeholders; with no services, an invitation to the first order.
 */
import { CLIENT_SERVICES_PATH } from '~/constants/clientRoutes'
import { storeToRefs } from 'pinia'
import { ArrowRight, Loader, Monitor, Server, ShoppingCart } from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import type { ClientService } from '~/types/clientservice'
import { canSignInToControlPanel } from '~/utils/controlPanel'
import { SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Service management store: opens the panel and keeps the sentence of a refused sign-in. */
const management = useServiceManagementStore()

/** The API's sentence for the last refused panel sign-in, and the details to sign in by hand when the panel cannot sign anybody in. */
const { ssoError, panelLogin } = storeToRefs(management)

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** What the account says the amounts are denominated in, the ISO code off the profile, as the service list reads it. */
const clientCurrency = computed(() => ({ code: store.user?.currency }))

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
