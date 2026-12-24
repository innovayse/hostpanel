<template>
  <CatalogConfigure
    v-model:selected-cycle="selectedCycle"
    v-model:selected-location="selectedLocation"
    v-model:licence-binding="licenceBinding"
    v-model:ssh-public-key="sshPublicKey"
    :pending="pending || awaitingPayerPrices"
    :found="product !== null"
    :group-name="groupName"
    :product-name="productName"
    :description="productDesc"
    :features="features"
    :icon="config?.icon ?? null"
    :color="config?.color ?? null"
    :cycles="cycleOptions"
    :selected-cycle-label="selectedCycleLabel"
    :selected-price="selectedPrice"
    :setup-fee="setupFee"
    :locations="locations"
    :locations-unavailable="locationsUnavailable"
    :requires-licence-binding="isLicence"
    :requires-ssh-key="requiresSshKey"
    :trial-days="trialDays"
    :starting="trialStart.starting"
    :trial-error="trialStart.error"
    :needs-verified-email="trialStart.needsVerifiedEmail"
    @continue="onContinue"
  />
</template>

<script setup lang="ts">
/**
 * Configure page: the billing-cycle choice and order summary for one product.
 * Route: /configure/[pid]
 *
 * The page reads the product through the catalogue store (in the payer's currency, so the read
 * runs again when it or the language changes), formats the prices, and on Continue puts the
 * product in the cart and moves on to checkout. `CatalogConfigure` only renders.
 *
 * A virtual server product may let the client choose where the server is created: the page reads the locations the product
 * offers (empty for every other product) and puts the chosen one on the cart line; the order checks it again.
 *
 * With `?trial=1`, on a product that offers a free trial, the page starts the trial instead: no cycle, no cart. A guest is
 * sent to sign in and comes back here; nothing starts by itself.
 *
 * A licence product is bound to the customer's server: the page asks for its IP address or host name and puts it on the
 * cart line; the order validates it again.
 *
 * A virtual server whose platform creates servers only with an SSH public key asks for one and puts it on the cart line (the
 * product's order requirements say so); the order checks it again.
 */
import { PRICING_CYCLES, PRICING_CYCLE_I18N_KEY } from '~/constants/pricingCycle'
import { usePayerAsyncData } from '~/composables/usePayerAsyncData'
import { useCartStore } from '~/stores/cart'
import { useCatalogStore } from '~/stores/catalog'
import { useCurrencyStore } from '~/stores/currency'
import { useAuthStore } from '~/stores/auth'
import { useTrialStartStore } from '~/stores/trialstart'
import { AuthMode } from '~/types/authmode'
import { loginPathWithReturn, signInPath } from '~/utils/returnPath'
import { clientServicePath } from '~/constants/clientRoutes'
import { PricingCycle } from '~/types/pricingcycle'
import type { PortalProduct } from '~/types/portalproduct'
import { ProductType } from '~/types/producttype'
import { isEd25519PublicKey, looksLikePrivateKey } from '~/utils/sshKey'
import type { PricingCycleOption } from '~/types/pricingcycleoption'
import type { ProductLocation } from '~/types/productlocation'
import { familyConfig, parseDescription } from '~/utils/catalogGroups'
import { formatMoney } from '~/utils/formatMoney'
import { cycleAmount } from '~/utils/productFamilies'
import { detailTitle } from '~/utils/seoTitle'
import { SITE_CHECKOUT_PATH, TRIAL_QUERY, TRIAL_QUERY_VALUE, siteConfigurePath } from '~/constants/siteRoutes'

/** The current route. */
const route = useRoute()
/** Translation helpers and the active language. */
const { t, locale } = useI18n()
/** Prefixes a path with the active language. */
const localePath = useLocalePath()
/** The cart: its lines, totals and persistence. */
const cart = useCartStore()
/** The signed-in state. */
const auth = useAuthStore()
/** The free-trial start. */
const trialStart = useTrialStartStore()
/** The runtime configuration, read for the sign-in mode. */
const runtime = useRuntimeConfig()
/** The payer's currency and the currencies prices can be shown in. */
const currencyStore = useCurrencyStore()
/** The catalogue: products, plans, slides and TLD prices. */
const catalogStore = useCatalogStore()

onMounted(() => {
  trialStart.reset()
  cart.init()
  currencyStore.init()
  currencyStore.load()
})

/** The product id from the address. */
const pid = Number(route.params.pid)

/** Which products the page reads: the one with this id. */
const pidFilter = { pid }

/** Whether the catalogue read is still running. */
const { pending } = await usePayerAsyncData(`configure:${pid}`, async () => {
  await catalogStore.loadProductGroups()
  return catalogStore.loadProducts(pidFilter)
}, {
  watch: [locale],
})

/** The locations the client may choose from (empty when the product does not let them choose); null when the read failed. */
const { data: locationData } = await useAsyncData(
  `configure:${pid}:locations`,
  () => catalogStore.loadProductLocations(pid),
  { default: (): ProductLocation[] | null => [] },
)

/** The locations the client may choose from. */
const locations = computed<ProductLocation[]>(() => locationData.value ?? [])

/** Whether the locations could not be read; the order then cannot go on, as the backend would refuse it. */
const locationsUnavailable = computed(() => locationData.value === null)

/** The location the client has chosen, or null while none is. */
const selectedLocation = ref<string | null>(null)

/** The product, or null when the id matches none. */
const product = computed<PortalProduct | null>(() => catalogStore.productsFor(pidFilter)[0] ?? null)

/**
 * Whether the product was read, but in another currency than the payer's: the read under the payer's
 * currency is still to come, so the page shows its loading state rather than "not found".
 */
const awaitingPayerPrices = computed(() => product.value === null && catalogStore.hasProductsInAnyCurrency(pidFilter))

/** Whether the product is a licence, which must be bound to the address of the customer's server. */
const isLicence = computed(() => product.value?.type === ProductType.Licence)

/** The IP address or host name the client typed for a licence. */
const licenceBinding = ref('')

/**
 * What an order for the product must carry. A read that fails leaves the key field off rather than blocking the order: the backend
 * refuses an order without a key it needs, with its own sentence at checkout.
 */
const { data: requirements } = await useAsyncData(
  `configure:${pid}:requirements`,
  () => catalogStore.loadOrderRequirements(pid),
  { default: () => ({ sshKeyRequired: false }) },
)

/** Whether the product's platform creates a server only with an SSH public key. */
const requiresSshKey = computed(() => requirements.value?.sshKeyRequired === true)

/** The SSH public key the client typed. */
const sshPublicKey = ref('')

/** Visual config of the product's family (name, icon, accent colour), or null when its group is unknown. */
const config = computed(() => {
  const group = catalogStore.productGroups.find((candidate) => candidate.id === product.value?.groupId)
  return group ? familyConfig(group, product.value ? [product.value] : []) : null
})

/** Name of the product's family. */
const groupName = computed(() => config.value?.name ?? '')

/** Name of the product. */
const productName = computed(() => product.value?.name ?? '')

/** Summary paragraph and feature lines parsed out of the product description (the copy is HTML). */
const parsedDesc = computed(() => parseDescription(product.value?.description ?? ''))

/** Leading prose of the description, tags stripped; empty for bullet-only copy. */
const productDesc = computed(() => parsedDesc.value.summary)

/** Feature bullets of the description, the only source the API offers. */
const features = computed(() => parsedDesc.value.features)

/** The payer's currency to format and price with, never chosen by the page's language. */
const payerCurrency = computed(() => currencyStore.moneyCurrencyFor(currencyStore.payerCode))

/** The cycles the product is priced for, labelled and formatted. */
const cycleOptions = computed<PricingCycleOption[]>(() =>
  PRICING_CYCLES
    .filter((cycle) => cycleAmount(product.value?.pricing, cycle) !== null)
    .map((cycle) => ({
      cycle,
      label: t(`hosting.cycles.${PRICING_CYCLE_I18N_KEY[cycle]}`),
      price: formatMoney(cycleAmount(product.value?.pricing, cycle), payerCurrency.value),
    })))

/** The cycle the visitor has chosen. */
const selectedCycle = ref<PricingCycle>(PricingCycle.Monthly)

watch(cycleOptions, (options) => {
  const first = options[0]
  if (first && !options.some((option) => option.cycle === selectedCycle.value)) {
    selectedCycle.value = first.cycle
  }
}, { immediate: true })

/** The selected cycle's name in the reader's language. */
const selectedCycleLabel = computed(() => t(`hosting.cycles.${PRICING_CYCLE_I18N_KEY[selectedCycle.value]}`))

/** The selected cycle's price as a number; null when it has none. */
const selectedAmount = computed(() => cycleAmount(product.value?.pricing, selectedCycle.value))

/** The selected cycle's price, formatted; empty when it has none. */
const selectedPrice = computed(() =>
  selectedAmount.value === null ? '' : formatMoney(selectedAmount.value, payerCurrency.value))

/**
 * The setup fee. Always zero: `ProductPricingDto` carries no setup fee and the API has no field
 * for one to come from.
 */
const setupFee = computed(() => formatMoney(0, payerCurrency.value))

/** Length of the free trial being started, or null when this is an ordinary order. */
const trialDays = computed<number | null>(() =>
  route.query[TRIAL_QUERY] === TRIAL_QUERY_VALUE && product.value?.trialEnabled === true && !isLicence.value
    ? product.value.trialDays ?? 0
    : null)

/** Starts the free trial with the chosen location and key, after sending a guest to sign in. */
const startTrial = async (): Promise<void> => {
  if (!auth.isLoggedIn) {
    if (runtime.public.authMode === AuthMode.Sso) {
      await navigateTo(signInPath(route.fullPath), { external: true })
    } else {
      await navigateTo(localePath(loginPathWithReturn(route.fullPath)))
    }
    return
  }
  const locationId = locations.value.find((location) => location.id === selectedLocation.value)?.id
  if (locationsUnavailable.value || (locations.value.length > 0 && locationId === undefined)) {
    return
  }
  const sshKey = sshPublicKey.value.trim()
  if (requiresSshKey.value && (!isEd25519PublicKey(sshKey) || looksLikePrivateKey(sshKey))) {
    return
  }
  const id = await trialStart.start({ productId: pid, locationId, sshPublicKey: requiresSshKey.value ? sshKey : undefined })
  if (id !== null) {
    await navigateTo(localePath(clientServicePath(id)))
  }
}

/** Goes on from the screen: starts the trial in trial mode, else puts the product in the cart. */
const onContinue = async (): Promise<void> => {
  if (trialDays.value === null) {
    addToCart()
    return
  }
  await startTrial()
}

/** Adds the configured product to the cart and moves the visitor to checkout. */
const addToCart = (): void => {
  const amount = selectedAmount.value
  if (amount === null || !currencyStore.payerCode) {
    return
  }
  const chosenLocation = locations.value.find((location) => location.id === selectedLocation.value)
  const locationId = chosenLocation?.id
  if (locationsUnavailable.value || (locations.value.length > 0 && locationId === undefined)) {
    return
  }
  const binding = licenceBinding.value.trim()
  if (isLicence.value && binding === '') {
    return
  }
  const sshKey = sshPublicKey.value.trim()
  if (requiresSshKey.value && (!isEd25519PublicKey(sshKey) || looksLikePrivateKey(sshKey))) {
    return
  }
  cart.addItem({
    pid,
    name: productName.value,
    billingcycle: selectedCycle.value,
    cycleLabel: selectedCycleLabel.value,
    amount,
    currency: currencyStore.payerCode,
    productType: product.value?.type,
    locationId,
    locationName: chosenLocation?.name,
    licenceBinding: isLicence.value ? binding : undefined,
    sshPublicKey: requiresSshKey.value ? sshKey : undefined,
  })
  navigateTo(localePath(SITE_CHECKOUT_PATH))
}

// A getter, so the head follows the product once it is read instead of keeping the empty name of
// the first render (`Configure | `).
useSeo(() => ({
  title: detailTitle(t('configure.title'), productName.value),
  description: productDesc.value,
  path: siteConfigurePath(pid),
}))
</script>
