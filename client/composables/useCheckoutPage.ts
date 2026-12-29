/**
 * The script both checkout templates share: the stores they read, the signed-in line, the guest
 * form, the card element reference and the place-order flow.
 *
 * The order flow itself lives in `stores/checkout.ts`; what the two templates had each copied was
 * the glue around it. Only the markup differs between them, so a template calls this once and lays
 * the returned state out in its own design.
 *
 * `mayPlaceOrders` is the permission side of the page: a person who acts for a client account
 * without the "place new orders" flag is shown the payment step disabled with the reason, and the
 * order is not sent. The API refuses the same order with 403 `CLIENT_PERMISSION_DENIED`, which stays
 * the real check. A signed-in first-time buyer has no account and no flags, and may order.
 *
 * @module composables/useCheckoutPage
 */

import { storeToRefs } from 'pinia'
import { Permission } from '~/types/permission'
import { useCartBundle } from '~/composables/useCartBundle'
import { useAuthStore } from '~/stores/auth'
import { useCartStore } from '~/stores/cart'
import { useCheckoutStore } from '~/stores/checkout'
import { useClientStore } from '~/stores/client'
import { useCurrencyStore } from '~/stores/currency'
import type { ContactPerson } from '~/types/contactperson'
import { DomainOrderAction } from '~/types/domainorderaction'
import { PayerChoice } from '~/types/payerchoice'
import { CheckoutDestinationKind } from '~/types/checkoutdestinationkind'
import { personErrors, personFromProfile } from '~/utils/contactPerson'
import { orderDomainContacts } from '~/utils/orderDomainContacts'
import { payerOf } from '~/utils/payer'
import { clientInvoicePath } from '~/constants/clientRoutes'
import { redirectToGateway } from '~/utils/externalRedirect'
import { detailTitle } from '~/utils/seoTitle'

/**
 * Wires a checkout page. Call it once at the top of the page's `<script setup>` and `await` it:
 * it waits for the payment methods so the server renders them.
 *
 * @returns The state and actions a checkout template lays out.
 */
export const useCheckoutPage = async () => {
  const { t } = useI18n()

  /** Prefixes a path with the active locale. */
  const localePath = useLocalePath()

  /** The cart store. */
  const cart = useCartStore()

  /** Currency store: the payer's currency and the currencies on offer. */
  const currencyStore = useCurrencyStore()

  /** Checkout store: the one order flow. */
  const checkout = useCheckoutStore()

  /** Auth store: who is signed in. */
  const authStore = useAuthStore()

  /** Whether a client is signed in, and who. */
  const { isLoggedIn, user } = storeToRefs(authStore)

  /** Client store: the signed-in person and what they may do on their account. */
  const clientStore = useClientStore()

  /** Whether the signed-in person may place an order; true for a guest and for a first-time buyer. */
  const mayPlaceOrders = computed(() => clientStore.mayDo(Permission.PlaceNewOrders))

  /** Auth actions: reload the signed-in client, sign out. */
  const { fetchUser, logout } = authStore

  onMounted(async () => {
    // The store outlives a visit to the page: a hand-off that was started on an earlier visit
    // must not leave the button disabled.
    checkout.resetFlow()
    cart.init()
    currencyStore.init()
    currencyStore.load()
    // Prices in storage may be older than the catalogue's; the payer sees the current ones.
    await checkout.refreshCartPrices()
    if (isLoggedIn.value) {
      await fetchUser()
      // The payer starts from the client store's record, which a sign-out resets.
      await clientStore.fetchUser()
    }
  })

  /** Site name the operator set; the browser tab title ends with it. */
  const { name: siteName } = useSiteIdentity()

  useHead({ title: computed(() => detailTitle(t('checkout.title'), siteName.value)) })

  /** Checkout state the summary and the submit button read. */
  const {
    staleItems,
    totalLabel,
    submittingHint,
    paymentMethods,
    selectedMethod,
    saveForRenewals,
    canSaveForRenewals,
    submitting,
    error: orderError,
    fieldErrors,
    payerSelection,
    domainContactsSelection,
    payerLocked,
    pendingOrder
  } = storeToRefs(checkout)

  /** The cart's bundle as display text: its name, its discount in words and the estimated amount taken off. */
  const { bundleName, bundleOffer, bundleDiscount } = useCartBundle()

  /** Formats a cart line price in the currency it was added in. */
  const { itemPrice } = checkout

  /** Currencies the guest may pick from, as select options. */
  const currencyOptions = computed(() => currencyStore.currencies.map(c => ({ value: c.code, label: c.code })))

  /**
   * Changes the guest's chosen checkout currency; the store clears the cart once the visitor confirms.
   *
   * @param code - The newly chosen currency code.
   */
  const changeGuestCurrency = (code: string): void => {
    checkout.changeGuestCurrency(code, () => confirm(t('cart.currency.changeConfirm')))
  }

  /** E-mail of the signed-in client, empty for a guest. */
  const userEmail = computed(() => user.value?.email ?? '')

  /** Signs the client out so the guest form shows. */
  const handleLogout = async (): Promise<void> => {
    await logout()
    // Another account is not offered the people typed for this one.
    checkout.forgetPeople()
  }

  /** The guest's details; sent with the order when nobody is signed in. */
  const form = reactive({
    firstname: '',
    lastname: '',
    email: '',
    password: '',
    phonenumber: ''
  })

  // A guest's later edit of their own details replaces what was typed for the same field in the payer block.
  watch(() => [form.firstname, form.lastname, form.phonenumber, form.email], (now, before) => {
    const own = payerSelection.value.own
    if (!own || clientStore.user) {
      return
    }
    const fields = ['firstName', 'lastName', 'phone', 'email'] as const
    const kept = Object.entries(own).filter(([key]) => {
      const index = fields.indexOf(key as typeof fields[number])
      return now[index] === before[index]
    })
    payerSelection.value = { ...payerSelection.value, own: kept.length ? Object.fromEntries(kept) : null }
  })

  /** The account owner's details: the signed-in profile, else what the guest form holds. */
  const payerAccount = computed<ContactPerson>(() => clientStore.user
    ? personFromProfile(clientStore.user)
    : { firstName: form.firstname, lastName: form.lastname, phone: form.phonenumber, email: form.email })

  /** Whether the owner's missing details are asked in the payer block; a guest's own form asks them. */
  const payerCompletable = computed(() => clientStore.user !== null)

  /** The API's refusal of each payer field. */
  const payerErrors = computed(() => personErrors(fieldErrors.value, 'payer'))

  /** Whether the order registers or transfers in a domain, whose contacts are then asked. */
  const asksDomainContacts = computed(() => cart.itemsInCurrency(currencyStore.payerCode).some(item =>
    item.domainAction === DomainOrderAction.Register || item.domainAction === DomainOrderAction.Transfer))

  /** The account owner with the details they completed in the payer block, who holds every role nobody is named for. */
  const domainContactsOwner = computed<ContactPerson>(() =>
    payerOf({ ...payerSelection.value, choice: PayerChoice.Self }, payerAccount.value))

  /** Whether the order is already placed, so its domain contacts are changed on the domain instead. */
  const domainContactsLocked = computed(() => pendingOrder.value !== null)

  /** The invoice page of a placed order whose payer can only be changed there; null otherwise. */
  const payerLockedLink = computed(() => payerLocked.value && pendingOrder.value?.invoiceId
    ? localePath(clientInvoicePath(pendingOrder.value.invoiceId))
    : null)

  /**
   * Places the order through the checkout store and goes where it says.
   *
   * @returns Nothing; a refusal stays in the store's `error` and `fieldErrors`. Nothing is sent
   * while {@link mayPlaceOrders} is false.
   */
  const submitOrder = async (): Promise<void> => {
    // The buttons are disabled in this state; this keeps a stray call from sending an order the API would refuse.
    if (!mayPlaceOrders.value) {
      return
    }
    if (isLoggedIn.value) {
      // Joins a read still on its way and repeats a failed one, so the payer is not taken from an empty profile.
      await clientStore.fetchUser()
    }
    const destination = await checkout.placeOrder({
      guest: { ...form },
      payer: { ...payerOf(payerSelection.value, payerAccount.value) },
      domainContacts: asksDomainContacts.value
        ? orderDomainContacts(domainContactsSelection.value, domainContactsOwner.value)
        : undefined,
      confirmTotalChange: (shown, charged) => confirm(t('checkout.totalChangedConfirm', { shown, charged })),
      localizePath: localePath
    })
    if (!destination) {
      return
    }
    if (destination.kind === CheckoutDestinationKind.Gateway) {
      // The store already refused an unsafe answer; this is the last guard before the browser leaves.
      redirectToGateway(destination.start)
    } else {
      await navigateTo(destination.target)
    }
  }

  /**
   * Whether the payment-method list is still loading. The list follows the payer's currency: a guest's choice is
   * restored only in the browser, after the server listed the methods of the base currency, and may change here.
   */
  const { pending: methodsPending } = await useAsyncData(
    'checkout:payment-methods', () => checkout.loadPaymentMethods(), { watch: [() => currencyStore.payerCode] })

  /** The chosen payment method's row; null before one is chosen. */
  const chosenMethod = computed(() => paymentMethods.value.find(method => method.module === selectedMethod.value) ?? null)

  /** The order total in the payer's currency, what the charge notice states before the pay button. */
  const orderTotal = computed(() => (cart.items.length ? cart.total(currencyStore.payerCode) : 0))

  return {
    localePath,
    cart,
    currencyStore,
    isLoggedIn,
    mayPlaceOrders,
    staleItems,
    totalLabel,
    bundleName,
    bundleOffer,
    bundleDiscount,
    submittingHint,
    paymentMethods,
    selectedMethod,
    chosenMethod,
    orderTotal,
    saveForRenewals,
    canSaveForRenewals,
    submitting,
    orderError,
    itemPrice,
    currencyOptions,
    changeGuestCurrency,
    methodsPending,
    userEmail,
    handleLogout,
    form,
    payerSelection,
    payerAccount,
    payerCompletable,
    payerErrors,
    payerLockedLink,
    fieldErrors,
    asksDomainContacts,
    domainContactsSelection,
    domainContactsOwner,
    domainContactsLocked,
    submitOrder
  }
}
