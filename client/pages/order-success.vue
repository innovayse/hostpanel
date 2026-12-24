<template>
  <UiStack align="center" justify="center" class="min-h-[60dvh] px-4 py-10" data-testid="order-success">
    <!-- Confirmation card: an intrinsically small card, not page layout. -->
    <UiStack gap="lg" class="w-full max-w-md">
      <ClientOutcomePanel
        :icon="CheckCircle"
        tone="success"
        :heading-level="UiHeadingLevel.H1"
        :title="$t('checkout.success.title')"
        :message="$t('checkout.success.description')"
      />

      <!-- Order details -->
      <UiCard tone="bare" padding="lg" class="rd-card rd-gradient-border rd-rise shadow-[var(--rd-shadow-3)] [animation-delay:80ms]" data-testid="order-success-details">
        <UiStack gap="sm">
          <ClientSummaryRow :label="$t('checkout.success.orderNumber')" :value="orderNumber" testid="order-success-number" />
          <ClientSummaryRow :label="$t('checkout.success.status')">
            <UiBadge variant="success" rounded>{{ $t('checkout.success.paid') }}</UiBadge>
          </ClientSummaryRow>
          <ClientSummaryRow :label="$t('checkout.success.amount')" :value="amount" testid="order-success-amount" />
          <ClientSummaryRow v-if="domainName" :label="$t('checkout.success.domain')" :value="domainName" testid="order-success-domain" />
          <ClientSummaryRow v-if="domainAction" :label="$t('checkout.success.action')" testid="order-success-action">
            <UiBadge :variant="domainAction === DomainOrderAction.Register ? 'success' : 'info'" rounded>
              {{ domainAction === DomainOrderAction.Register ? $t('checkout.success.registration') : $t('checkout.success.transfer') }}
            </UiBadge>
          </ClientSummaryRow>
        </UiStack>
      </UiCard>

      <!-- Where to go next -->
      <UiStack gap="sm" class="rd-rise [animation-delay:160ms]">
        <UiButton
          v-if="domainName"
          :variant="digitalOnly ? 'primary' : 'secondary'"
          :to="localePath(CLIENT_DOMAINS_PATH)"
          size="lg"
          full-width
          data-testid="order-success-manage-domain"
        >
          {{ $t('common.manage') }}
        </UiButton>
        <UiButton v-if="!digitalOnly" variant="primary" size="lg" full-width data-testid="order-success-setup-service" @click="openServices">
          {{ $t('client.services.completeSetup') }}
        </UiButton>
        <UiButton
          :to="localePath(CLIENT_INVOICES_PATH)"
          variant="subtle"
          size="lg"
          full-width
          data-testid="order-success-invoices"
        >
          {{ $t('checkout.success.viewInvoices') }}
        </UiButton>
      </UiStack>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Payment success page shown after a successful checkout: the order confirmation and links on to
 * the service setup (left out for an order of digital goods only), the domain and the invoices.
 */
import { CLIENT_DOMAINS_PATH, CLIENT_INVOICES_PATH, CLIENT_SERVICES_PATH } from '~/constants/clientRoutes'
import { CheckCircle } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { useInvoicePaymentStore } from '~/stores/invoicepayment'
import { DomainOrderAction } from '~/types/domainorderaction'
import { UiHeadingLevel } from '~/utils/ui/enums'
import { formatCurrency } from '~/utils/formatCurrency'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** What the page shows where a value is missing. */
const DASH = '—'

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()
/** The current route, read for its query and path. */
const route = useRoute()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()
/** Invoice store: reads the order's invoice, the authority for what was charged. */
const invoiceStore = useInvoicePaymentStore()

/** Order number from query params. */
const orderNumber = computed(() => (route.query.order as string) || DASH)

/** The order's invoice id from query params; absent when the link carries none. */
const invoiceId = computed(() => (route.query.invoice as string) || null)

/** The invoice total in the invoice's own currency; a dash until the invoice is read or when there is none. */
const amount = computed(() => {
  const invoice = invoiceStore.invoice
  return invoice ? formatCurrency(invoice.total, { code: invoice.currency }) : DASH
})

/** Domain name from query params (set when a domain was purchased). */
const domainName = computed(() => (route.query.domain as string) || null)

/** Domain action from query params, when a domain was registered or transferred. */
const domainAction = computed(() => (route.query.action as DomainOrderAction) || null)

/** True when the order held only digital goods: they are delivered, so there is no service to set up. */
const digitalOnly = computed(() => route.query.digital === '1')

onMounted(async () => {
  // The order may have just created this person's client profile: read the identity again so
  // every section stops treating the account as one that has never ordered (#1678).
  await Promise.all([
    store.fetchUser(true),
    invoiceId.value ? invoiceStore.loadInvoice(invoiceId.value) : Promise.resolve(),
  ])
})

/**
 * Loads the services afresh, then opens the services page.
 *
 * The order just created one, so the list the store cached before checkout is stale and the
 * services page would otherwise show it without the new service. The identity is read again
 * first: a first order creates the client profile, and the cached identity still says there is
 * none, which made the services read return before it asked (#1678).
 *
 * @returns Nothing.
 */
const openServices = async (): Promise<void> => {
  await store.fetchUser(true)
  await store.fetchServices(true)
  await navigateTo(localePath(CLIENT_SERVICES_PATH))
}
</script>
