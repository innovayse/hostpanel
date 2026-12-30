<template>
  <UiCard data-testid="service-details">
    <UiCardHeader :title="$t('client.services.serviceDetails')" :icon="LayoutGrid" />
    <UiGrid :as="UiGridTag.Dl" cols="2" gap="lg">
      <UiDescriptionItem :label="$t('client.services.plan')" :value="service.productName" value-class="font-medium" />
      <UiDescriptionItem v-if="!service.isPluginOffer" :label="$t('client.services.domain')" :value="service.domain || null" />
      <UiDescriptionItem
        v-if="service.locationId"
        :label="$t('client.services.location')"
        :value="locationName"
        data-testid="service-location"
      />
      <UiDescriptionItem :label="$t('client.services.status')">
        <ClientStatusBadge :status="service.status" />
      </UiDescriptionItem>
      <UiDescriptionItem
        v-if="isTrialShown(service) && service.trialEndsAt"
        :label="$t('client.services.trial.endsOn')"
        :value="formatDate(service.trialEndsAt)"
        data-testid="service-trial-ends"
      />
      <UiDescriptionItem :label="$t('client.services.billingCycle')" :value="service.isOneTime ? $t('hosting.cycles.oneTime') : $t(`products.pricing.cycles.${BILLING_CYCLE_I18N_KEY[service.billingCycle]}`)" />
      <UiDescriptionItem :label="$t('client.services.regDate')" :value="formatDate(service.createdAt)" />
      <UiDescriptionItem
        v-if="!service.isPluginOffer"
        :label="$t(RENEWAL_LABEL_KEYS[renewal.kind])"
        :value="formatDate(renewal.date)"
      />
      <UiDescriptionItem :label="$t('client.services.billingAmount')" :value="formatCurrency(service.price, currency)" value-class="font-medium" />
      <UiDescriptionItem :label="$t('client.services.firstPayment')" :value="formatCurrency(service.firstPaymentAmount, currency)" />
      <UiDescriptionItem :label="$t('client.services.paymentMethod')" :value="service.paymentMethod ? paymentMethodNames.label(service.paymentMethod) : null" />
    </UiGrid>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceDetailsCard: the plan, domain, status, billing cycle, dates and amounts of a service as
 * a description list. A virtual server placed in a location shows it by the name the platform gives it (fixed or chosen alike), else by its id.
 */
import { LayoutGrid } from 'lucide-vue-next'
import { BILLING_CYCLE_I18N_KEY } from '~/constants/pricingCycle'
import type { ClientService } from '~/types/clientservice'
import type { CurrencyInfo } from '~/utils/formatCurrency'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { isTrialShown } from '~/utils/serviceTrial'
import { UiGridTag } from '~/utils/ui/enums'
import { usePaymentMethodNamesStore } from '~/stores/paymentmethodnames'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { ServiceRenewalKind, serviceRenewal } from '~/utils/serviceRenewal'
import type { ProductLocation } from '~/types/productlocation'

/** Props of ServiceDetailsCard. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** What the account says the amounts are denominated in. */
  currency: CurrencyInfo
}

/** The props. */
const props = defineProps<Props>()

/** Reads the locations the service's product allows, named, for the location's display name. */
const serviceManagement = useServiceManagementStore()

/** The locations the service's product allows; empty until read, and when the read fails. */
const productLocations = ref<ProductLocation[]>([])

/** The location's display name: the catalogue's name, else the stored id. */
const locationName = computed(() => {
  const id = props.service.locationId
  return id ? productLocations.value.find((location) => location.id === id)?.name ?? id : null
})

/**
 * Reads the product's locations when the service carries one; a failed read leaves the id shown.
 *
 * @returns Promise resolving once the read has finished.
 */
const loadLocations = async (): Promise<void> => {
  productLocations.value = []
  if (!props.service.locationId) {
    return
  }
  productLocations.value = await serviceManagement.fetchLocations(String(props.service.id))
}

watch(() => [props.service.id, props.service.locationId], () => void loadLocations())

/** Names the stored payment method the way the admin panel and the invoice PDF do. */
const paymentMethodNames = usePaymentMethodNamesStore()

// The names are read once the page is up; until then a gateway shows its stored id.
onMounted(() => {
  paymentMethodNames.load()
  void loadLocations()
})

/** The label of the billing date, by what the date means. */
const RENEWAL_LABEL_KEYS: Readonly<Record<ServiceRenewalKind, string>> = {
  [ServiceRenewalKind.Renews]: 'client.services.nextDueDate',
  [ServiceRenewalKind.Ends]: 'client.services.endsOn',
  [ServiceRenewalKind.Ended]: 'client.services.endedOn',
}

/** The billing date of the service and what it means. */
const renewal = computed(() => serviceRenewal(props.service))
</script>
