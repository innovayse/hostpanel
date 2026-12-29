/**
 * Pinia store for the one order flow both checkout templates share.
 *
 * It owns the gateway list, the chosen method, the in-flight flag and the failure sentence, and
 * walks the order through its steps: place the order, sign a guest in, then settle it by hosted
 * gateway or by bank transfer. It reports where the payer goes next as a
 * {@link CheckoutDestination} instead of navigating, so the page keeps the router and a test
 * needs none. Templates differ only in markup; the flow is here once.
 *
 * Required guest fields are refused by the API (field errors land in {@link fieldErrors}); the
 * store does not author a sentence of its own for them.
 *
 * URLs and transport belong to {@link useBillingApi}; this store owns only the state.
 *
 * @module stores/checkout
 */

import { CLIENT_INVOICES_PATH, clientOrderSuccessPath } from '~/constants/clientRoutes'
import { defineStore } from 'pinia'
import { useBillingApi } from '~/composables/apis/useBillingApi'
import { useOrderPaymentToken } from '~/composables/useOrderPaymentToken'
import { apiErrorMessage, apiFieldErrors } from '~/lib/errorHandler'
import { useAuthStore } from '~/stores/auth'
import { useCartStore } from '~/stores/cart'
import { useCatalogStore } from '~/stores/catalog'
import { useClientStore } from '~/stores/client'
import { useCurrencyStore } from '~/stores/currency'
import type { CartItem } from '~/types/cartitem'
import type { ContactPerson } from '~/types/contactperson'
import type { PayerSelection } from '~/types/payerselection'
import type { DomainRolesSelection } from '~/types/domainrolesselection'
import { emptyDomainRolesSelection } from '~/utils/orderDomainContacts'
import { emptyPayerSelection, isSamePerson } from '~/utils/payer'
import type { CheckoutDestination } from '~/types/checkoutdestination'
import { CheckoutDestinationKind } from '~/types/checkoutdestinationkind'
import type { GatewayMethod } from '~/types/gatewaymethod'
import type { PlaceOrderInput } from '~/types/placeorderinput'
import type { PlaceOrderResult } from '~/types/placeorderresult'
import { isSafeGatewayStart } from '~/utils/externalRedirect'
import { formatMoney } from '~/utils/formatMoney'
import { isHostedGatewayModule } from '~/utils/paymentModules'
import { translate } from '~/utils/translate'
import { CartItemType } from '~/types/cartitemtype'
import { ConsentTextVersion } from '~/types/consenttextversion'
import { SITE_PAYMENT_RESULT_PATH } from '~/constants/siteRoutes'

/** Two amounts closer than this are the same price; it absorbs float rounding, not a real change. */
const TOTAL_TOLERANCE = 0.005

/**
 * Central store for placing an order.
 *
 * @returns The checkout state and the actions that change it.
 */
export const useCheckoutStore = defineStore('checkout', () => {
  const billing = useBillingApi()
  const cart = useCartStore()
  const currencyStore = useCurrencyStore()
  const catalog = useCatalogStore()
  const authStore = useAuthStore()
  const clientStore = useClientStore()
  const { remember: rememberPaymentToken } = useOrderPaymentToken()

  /** The gateways the order can be paid through; empty until {@link loadPaymentMethods}. */
  const paymentMethods = ref<GatewayMethod[]>([])

  /** Whether the gateway list is being read. */
  const methodsLoading = ref(false)

  /** Number of the latest gateway read; an earlier one that answers later is for a currency no longer chosen and is dropped. */
  let methodsRead = 0

  /** The gateway module the payer picked; defaults to the first one offered. */
  const selectedMethod = ref('')

  /**
   * Whether an order is being placed and settled. It stays true once the order was handed on (the
   * payer is sent to the bank or to the next page) and is released only by a refusal or
   * {@link resetFlow}, so a second click during the hand-off cannot place or pay a second order.
   */
  const submitting = ref(false)

  /** The sentence for the last refused order; empty when there is none to show. */
  const error = ref('')

  /** Field-level messages of the last refused order, keyed by camelCase field name. */
  const fieldErrors = ref<Record<string, string>>({})

  /**
   * The order already placed for the current cart whose payment has not gone through yet. A retry
   * after a failed payment pays this order instead of placing a second one; any change to the
   * cart forgets it, because the order no longer matches what the payer is buying.
   */
  const pendingOrder = ref<PlaceOrderResult | null>(null)

  /** The order whose changed total the payer has agreed to pay; a retry of it is not asked again. */
  const acceptedTotalOrderId = ref<number | null>(null)

  /**
   * Whether the payer ticked "save this payment method for automatic renewals". Off by default. It
   * rides the start-payment request, so the gateway saves the method within the same payment; it
   * can be true only while {@link canSaveForRenewals} holds.
   */
  const saveForRenewals = ref(false)

  /** Who pays: the reader's choice in the payer block, kept while the order is open. */
  const payerSelection = ref<PayerSelection>(emptyPayerSelection())

  /** Who holds the roles of the domains the order creates: the choice in the domain contacts block, kept while the order is open. */
  const domainContactsSelection = ref<DomainRolesSelection>(emptyDomainRolesSelection())

  /** Forgets who was chosen and typed for the order: the payer and the domain contacts. */
  const forgetPeople = (): void => {
    payerSelection.value = emptyPayerSelection()
    domainContactsSelection.value = emptyDomainRolesSelection()
  }

  /** The payer the {@link pendingOrder} carries; a retry with another one records it first. */
  const pendingPayer = ref<ContactPerson | null>(null)

  /** The e-mail a guest placed the {@link pendingOrder} with; null when a signed-in buyer placed it. */
  const pendingGuestEmail = ref<string | null>(null)

  // What was chosen for one identity is not offered to the next. The exception is a guest whose own
  // order signs them in: that is the same person, and their order is still open.
  watch(() => clientStore.user?.email ?? null, (email, previous) => {
    const isOwnOrder = previous === null && pendingOrder.value !== null
      && email !== null && email.toLowerCase() === pendingGuestEmail.value?.toLowerCase()
    if (!isOwnOrder) {
      forgetPeople()
    }
  })

  /**
   * Whether the placed order's payer can no longer be changed from the checkout: a buyer who is not
   * signed in (a guest whose automatic sign-in did not take) has no way to record it, so they are
   * sent to the invoice instead.
   */
  const payerLocked = computed(() => pendingOrder.value !== null && !authStore.isLoggedIn)

  watch(() => cart.items, () => {
    pendingOrder.value = null
    if (cart.items.length === 0) {
      forgetPeople()
    }
  }, { deep: true })

  /** Items priced in a currency other than the payer's current one: excluded from the order. */
  const staleItems = computed(() => cart.staleItems(currencyStore.payerCode))

  /** The order total in the payer's currency, formatted. */
  const totalLabel = computed(() => {
    const currency = currencyStore.moneyCurrencyFor(currencyStore.payerCode)
    return formatMoney(cart.items.length ? cart.total(currencyStore.payerCode) : 0, currency)
  })

  /** Whether the chosen method is a hosted gateway, which hands the browser off to the bank. */
  const isHostedGateway = computed(() => isHostedGatewayModule(selectedMethod.value))

  /**
   * Whether the "save for automatic renewals" box is shown at checkout: a signed-in client (the
   * stored methods belong to an account) paying through a gateway that can keep the method it
   * collects (`supportsStoredCredentials`), never a guest and never a bank transfer.
   */
  const canSaveForRenewals = computed(() =>
    authStore.isLoggedIn
    && paymentMethods.value.some(m => m.module === selectedMethod.value && m.supportsStoredCredentials))

  // A choice made for one method must not linger once the box is gone (another method, signed out).
  // Synchronous so the value is already cleared when the next read or submit happens.
  watch(canSaveForRenewals, (offered) => {
    if (!offered) {
      saveForRenewals.value = false
    }
  }, { flush: 'sync' })

  /**
   * Longer explanation shown under the submit button while a hosted gateway hands off to the bank.
   * Empty when nothing is in flight or the method does not leave the site, so the line only exists
   * when there is something to say.
   */
  const submittingHint = computed(() =>
    submitting.value && isHostedGateway.value ? translate('checkout.redirectingToBank') : '')

  /**
   * Formats one cart item's price, in the currency it was actually added in.
   *
   * @param item - The cart item.
   * @returns The formatted price.
   */
  const itemPrice = (item: CartItem): string =>
    formatMoney(item.amount, currencyStore.moneyCurrencyFor(item.currency))

  /**
   * Changes the guest's chosen checkout currency.
   *
   * Prices already in the cart were fetched in the previous currency and cannot be converted,
   * nothing on the frontend converts a stored price, so the cart is cleared once the visitor
   * confirms.
   *
   * @param code - The newly chosen currency code.
   * @param confirmClear - Asks the visitor to accept an emptied cart; only called when the cart has items.
   * @returns True when the currency changed.
   */
  const changeGuestCurrency = (code: string, confirmClear: () => boolean): boolean => {
    if (code === currencyStore.payerCode) {
      return false
    }
    if (cart.items.length && !confirmClear()) {
      return false
    }
    currencyStore.select(code)
    cart.clear()
    return true
  }

  /**
   * Re-prices the cart's lines from the catalogue, so a price that changed since the item was added
   * is what the payer sees before paying. A catalogue that cannot be read leaves the stored prices.
   *
   * @returns Nothing.
   */
  const refreshCartPrices = async (): Promise<void> => {
    const code = currencyStore.payerCode
    if (!code || cart.isEmpty) {
      return
    }
    cart.refreshPrices(await catalog.loadProducts(), code)
  }

  /**
   * Releases the submit button and drops the last refusal when the checkout page opens. The order
   * already placed for the cart is kept, so a payer who comes back pays it rather than a second one.
   *
   * @returns Nothing.
   */
  const resetFlow = (): void => {
    submitting.value = false
    error.value = ''
    fieldErrors.value = {}
  }

  /**
   * Reads the gateways the cart may be paid through and keeps the payer's choice while it is still offered, else
   * preselects the first one. The cart's products go with the request, because their product groups may allow only
   * some gateways, and so does the payer's currency, because a gateway may charge only some currencies and the API
   * does not know which one a guest chose. A cart whose groups share none leaves the list empty with the sentence in
   * {@link error}.
   *
   * @returns Nothing; a failure leaves the list empty and {@link error} holding the sentence.
   */
  const loadPaymentMethods = async (): Promise<void> => {
    const read = ++methodsRead
    methodsLoading.value = true
    try {
      const methods = await billing.fetchGatewayMethods({
        productIds: cart.itemsInCurrency(currencyStore.payerCode).map(i => i.pid),
        currency: currencyStore.payerCode ?? undefined,
      })
      if (read !== methodsRead) {
        return
      }
      paymentMethods.value = methods
      if (!methods.some(method => method.module === selectedMethod.value)) {
        selectedMethod.value = methods[0]?.module ?? ''
      }
    } catch (e: unknown) {
      if (read !== methodsRead) {
        return
      }
      paymentMethods.value = []
      error.value = apiErrorMessage(e)
    } finally {
      if (read === methodsRead) {
        methodsLoading.value = false
      }
    }
  }

  /**
   * Chooses the sentence for a failed step: the API's own, else the payment provider's, else a generic one.
   *
   * @param e - Whatever the step threw.
   * @returns The sentence to show.
   */
  const sentenceFor = (e: unknown): string => {
    const isApiRefusal = typeof e === 'object' && e !== null && 'data' in e
    if (isApiRefusal) {
      return apiErrorMessage(e)
    }
    // The card element throws `Error` carrying the payment provider's own sentence.
    return e instanceof Error && e.message ? e.message : translate('checkout.errors.generic')
  }

  /**
   * Builds the order-success path for a settled order.
   *
   * @param result - The placed order.
   * @param input - The page input, for the path localiser.
   * @returns Where the payer goes next.
   */
  const successDestination = (result: PlaceOrderResult, input: PlaceOrderInput): CheckoutDestination => {
    const domainItem = cart.items.find(i => i.itemType === CartItemType.Domain)
    return {
      kind: CheckoutDestinationKind.Route,
      target: input.localizePath(
        clientOrderSuccessPath({
          order: result.orderNumber,
          invoice: result.invoiceId,
          domain: domainItem?.domain,
          action: domainItem?.domainAction,
          digital: cart.onlyDigital(currencyStore.payerCode),
        })
      )
    }
  }

  /**
   * Places the order, or reuses the one already placed for this cart, and signs a new guest in. A
   * signed-in buyer who changed the payer since the order was placed has it recorded on the order's
   * invoice before anything is paid.
   *
   * @param method - The chosen gateway module.
   * @param input - The guest's details.
   * @returns The order to settle.
   */
  const ensureOrder = async (method: string, input: PlaceOrderInput): Promise<PlaceOrderResult> => {
    if (pendingOrder.value) {
      const placedOrder = pendingOrder.value
      const changed = pendingPayer.value !== null && !isSamePerson(pendingPayer.value, input.payer)
      if (changed && !payerLocked.value && placedOrder.invoiceId) {
        await billing.updateInvoicePayer(String(placedOrder.invoiceId), input.payer)
        pendingPayer.value = input.payer
      }
      return placedOrder
    }
    const isGuest = !authStore.isLoggedIn
    const body: Record<string, unknown> = {
      // Stale-currency items are never sent: they are excluded from the total and flagged in
      // the summary for removal, and must not silently ride along into the order.
      items: cart.itemsInCurrency(currencyStore.payerCode).map(i => ({
        productId: i.pid,
        billingcycle: i.billingcycle,
        domain: i.domain || undefined,
        hostname: i.hostname || undefined,
        locationId: i.locationId || undefined,
        // Required by the backend for a licence product, null for every other line.
        licenceBinding: i.licenceBinding ?? null,
        // Required by the backend for a virtual server whose platform creates servers only with a key; the key is public, not a secret.
        sshPublicKey: i.sshPublicKey || undefined,
        domainAction: i.domainAction || undefined,
        eppCode: i.eppCode || undefined,
        years: i.years || undefined,
        extendedAttributes: i.extendedAttributes && Object.keys(i.extendedAttributes).length > 0 ? i.extendedAttributes : undefined,
      })),
      // The bundle the lines were chosen from; the backend checks the lines against it and applies
      // its discount. Absent for a cart of plain lines.
      bundleId: cart.bundle?.id,
      paymentmethod: method,
      // The guest's chosen currency; ignored by the backend for an existing signed-in client,
      // whose currency is already fixed on their client record.
      currency: currencyStore.payerCode,
      payer: input.payer,
      domainContacts: input.domainContacts,
    }
    if (isGuest) {
      Object.assign(body, { ...input.guest })
    }

    // The order and its invoice are created on the backend.
    const result = await billing.createOrder(body)
    pendingOrder.value = result
    pendingPayer.value = input.payer
    pendingGuestEmail.value = isGuest ? input.guest.email : null

    // Auto-sign-in the guest after the account was created. A refusal here must not fail an
    // order that already exists; the client-area middleware asks them to sign in later.
    if (isGuest && input.guest.email && input.guest.password) {
      try {
        await authStore.login(input.guest.email, input.guest.password)
      } catch {
        // The order is placed either way.
      }
    }
    return result
  }

  /**
   * Whether the payer accepts what the backend billed. The backend prices the order itself, so its
   * total can differ from the one the cart showed (a price changed in between); a difference is put
   * to the payer, never charged silently.
   *
   * @param result - The placed order, with the total and currency the backend billed.
   * @param input - The page input, for the confirmation.
   * @returns True when the totals match or the payer agreed to the billed one.
   */
  const totalAccepted = (result: PlaceOrderResult, input: PlaceOrderInput): boolean => {
    const shownCode = currencyStore.payerCode
    const shown = cart.total(shownCode)
    const matches = result.currency === shownCode && Math.abs(result.total - shown) < TOTAL_TOLERANCE
    if (matches || acceptedTotalOrderId.value === result.orderId) {
      return true
    }
    const accepted = input.confirmTotalChange(
      formatMoney(shown, currencyStore.moneyCurrencyFor(shownCode)),
      formatMoney(result.total, currencyStore.moneyCurrencyFor(result.currency))
    )
    if (accepted) {
      acceptedTotalOrderId.value = result.orderId
    }
    return accepted
  }

  /**
   * Places the order and settles it by the chosen method.
   *
   * Refuses an empty cart, and a call while another is in flight. When it returns a destination,
   * {@link submitting} stays true: the page is leaving, and releasing the button for that moment
   * would invite a second order.
   *
   * @param input - The guest's details, the card confirmation, the total confirmation and the path localiser.
   * @returns Where the payer goes next, or null when nothing was placed or the order was refused
   * ({@link error} and {@link fieldErrors} then hold the reason).
   */
  const placeOrder = async (input: PlaceOrderInput): Promise<CheckoutDestination | null> => {
    // Claimed before the first await: a second call in the same tick (a double click, a second
    // submit handler) sees the flag and does nothing, so one cart is never placed twice. An
    // empty cart has nothing to order.
    if (!selectedMethod.value || submitting.value || cart.itemsInCurrency(currencyStore.payerCode).length === 0) {
      return null
    }
    error.value = ''
    fieldErrors.value = {}

    const method = selectedMethod.value

    submitting.value = true
    try {
      const result = await ensureOrder(method, input)

      if (result.total === 0) {
        // Nothing was due: the backend settles the invoice and fulfils a zero-total order while
        // placing it, so there is nothing to pay and no total to confirm; the payer goes straight
        // to the confirmation, whatever the method.
        const destination = successDestination(result, input)
        cart.clear()
        return destination
      }

      if (!totalAccepted(result, input)) {
        error.value = translate('checkout.errors.totalNotAccepted')
        submitting.value = false
        return null
      }

      if (isHostedGatewayModule(method)) {
        // Any plugin-backed payment method is a hosted gateway: register the payment and hand
        // the browser to the bank, so a second gateway plugin never falls through to the
        // bank-transfer branch below. The order and invoice already exist, and the payer
        // returns via /payment/result, which verifies with the bank.
        const returnUrl = new URL(
          input.localizePath(`${SITE_PAYMENT_RESULT_PATH}?order=${result.orderId}`),
          window.location.origin,
        ).toString()
        // Stored before we leave for the bank, not after: the payer returns as a fresh
        // navigation that knows only the order id, and that page has to prove the order is
        // theirs before the backend will say whether the payment went through.
        rememberPaymentToken(result.orderId, result.paymentToken, result.invoiceId)
        // The box rides this request: the server records the consent from it and the gateway saves the
        // method within the same payment, so the payer enters the card once and nothing follows the return.
        const start = await billing.startOrderGatewayPayment(
          result.orderId,
          method,
          returnUrl,
          result.paymentToken,
          saveForRenewals.value,
          saveForRenewals.value ? ConsentTextVersion.CheckoutAgreement : undefined
        )
        if (!isSafeGatewayStart(start)) {
          throw new Error(translate('checkout.errors.generic'))
        }
        // The cart is kept: the result page empties it once the bank confirms the payment, so a
        // declined or abandoned payment leaves the payer's choices where they were.
        return { kind: CheckoutDestinationKind.Gateway, start }
      }

      // Bank transfer: the invoice is moved to waiting for the transfer, and the payer is sent to it, where the bank
      // details and the reference are shown. Best effort: if choosing it fails here (no session yet, the switch was
      // turned off a moment ago), the order and invoice exist all the same and the payment page offers the choice again.
      if (result.invoiceId) {
        try {
          await billing.selectBankTransfer(result.invoiceId)
        } catch {
          // The payer lands on the payment page, which shows the reason if they choose it there.
        }
      }
      cart.clear()
      return {
        kind: CheckoutDestinationKind.Route,
        target: input.localizePath(
          result.invoiceId ? `${CLIENT_INVOICES_PATH}/${result.invoiceId}/pay` : CLIENT_INVOICES_PATH
        )
      }
    } catch (e: unknown) {
      error.value = sentenceFor(e)
      fieldErrors.value = apiFieldErrors(e)
      submitting.value = false
      return null
    }
  }

  return {
    paymentMethods,
    methodsLoading,
    selectedMethod,
    saveForRenewals,
    canSaveForRenewals,
    submitting,
    error,
    fieldErrors,
    pendingOrder,
    payerSelection,
    domainContactsSelection,
    forgetPeople,
    payerLocked,
    staleItems,
    totalLabel,
    submittingHint,
    itemPrice,
    changeGuestCurrency,
    refreshCartPrices,
    resetFlow,
    loadPaymentMethods,
    placeOrder
  }
})
