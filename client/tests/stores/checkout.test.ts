/**
 * Tests for `stores/checkout.ts`, through the real billing API composable, auth, currency, catalogue and cart stores and the transport against a stub server.
 *
 * Both checkout templates place their order through this store, so these assertions pin the
 * whole flow once: the request body, the guest sign-in, the three ways of settling an order and
 * where the payer is sent afterwards, plus how a refusal is kept as state. Nothing of our own is
 * replaced: the stub plays the BFF, so "the API was called with X" is an assertion on the request that reached it.
 *
 * @module tests/stores/checkout.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { nextTick } from 'vue'
import { AccountEndpoint } from '../helpers/accountPaths'
import { bankTransferPath, BillingEndpoint, invoicePayerPath, orderPaymentStartPath } from '../helpers/billingPaths'
import { CatalogPath } from '../helpers/catalogPaths'
import { cartLine } from '../helpers/checkoutFlow'
import { makeClientUser } from '../helpers/clientUser'
import { bodyOf } from '../helpers/requestBody'
import { readOf, refusal, requestsTo, routeTable, writeOf } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { localized } from '../helpers/runtimeStubs'
import { startTransport } from '../helpers/stubTransport'
import { CLIENT_INVOICES_PATH, clientInvoicePayPath, clientOrderSuccessPath } from '~/constants/clientRoutes'
import { useOrderPaymentToken } from '~/composables/useOrderPaymentToken'
import { useAuthStore } from '~/stores/auth'
import { useCartStore } from '~/stores/cart'
import { useCheckoutStore } from '~/stores/checkout'
import { useClientStore } from '~/stores/client'
import { PayerChoice } from '~/types/payerchoice'
import { DomainRolesChoice } from '~/types/domainroleschoice'
import { emptyDomainRolesSelection } from '~/utils/orderDomainContacts'
import { emptyPayerSelection } from '~/utils/payer'
import { useCurrencyStore } from '~/stores/currency'
import { BundleDiscountType } from '~/types/bundlediscounttype'
import type { CartItem } from '~/types/cartitem'
import { CartItemType } from '~/types/cartitemtype'
import { CheckoutDestinationKind } from '~/types/checkoutdestinationkind'
import { GatewaySessionKind } from '~/types/gatewaysessionkind'
import { ConsentTextVersion } from '~/types/consenttextversion'
import type { BillingCurrency } from '~/types/currency'
import { DomainOrderAction } from '~/types/domainorderaction'
import type { PlaceOrderInput } from '~/types/placeorderinput'
import { PricingCycle } from '~/types/pricingcycle'
import { ProductType } from '~/types/producttype'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; each test fills the ones it needs. */
let table: StubRouteTable

/** The read of the gateways an order may be paid through. */
const METHODS_ROUTE = readOf(BillingEndpoint.OrderPaymentMethods)

/** The placing of an order. */
const CREATE_ROUTE = writeOf(BillingEndpoint.OrderCreate)

/** The path of the start of a hosted-gateway payment for the placed order. */
const START_PATH = orderPaymentStartPath(42)

/** The start of a hosted-gateway payment for the placed order. */
const START_ROUTE = writeOf(START_PATH)

/** The choice of a bank transfer on the placed order's invoice. */
const TRANSFER_ROUTE = writeOf(bankTransferPath(77))

/** The guest's sign-in after the order. */
const LOGIN_ROUTE = writeOf(AccountEndpoint.Login)

/** The read of the catalogue the price refresh makes. */
const PRODUCTS_ROUTE = readOf(CatalogPath.Products)

/** The currencies the operator bills in: dollars are the base, so they are the payer's. */
const CURRENCIES: BillingCurrency[] = [
  { code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, isBase: true },
  { code: 'AMD', numeric: '051', prefix: '', suffix: ' ֏', decimals: 0, isBase: false }
]

/** A hosting item priced in dollars. */
const hosting: CartItem = cartLine(5, 12)

/** A guest's details. */
const guest = { firstname: 'Ada', lastname: 'L', email: 'ada@example.com', password: 'pw-123456', phonenumber: '+374' }

/** The order the API answers a placed order with. */
const placed = { orderId: 42, orderNumber: 'A 42', invoiceId: 77, paymentToken: 'tok', total: 12, currency: 'USD' }

/** The bank's address the payment start answers with. */
const BANK_URL = 'https://bank.example/pay'

/** The refusal the payment start answers with while the gateway is down. */
const GATEWAY_DOWN = refusal('The gateway is unavailable.')

/**
 * Loads the operator's currencies into the active store, as the app does once it has read them.
 *
 * @returns Nothing.
 */
const loadCurrencies = (): void => {
  useCurrencyStore().currencies = CURRENCIES
}

/**
 * Signs a client in on the real auth store.
 *
 * @returns Nothing.
 */
const signIn = (): void => {
  useAuthStore().user = makeClientUser()
}

/** The person who pays the order. */
const PAYER = { firstName: 'Ada', lastName: 'L', phone: '+374', email: 'ada@example.com' }

/**
 * Builds the input a checkout page hands the store.
 *
 * @param confirmTotalChange - The answer to a changed total; agrees by default.
 * @returns The input.
 */
const input = (
  confirmTotalChange: PlaceOrderInput['confirmTotalChange'] = () => true
): PlaceOrderInput => ({
  guest,
  payer: PAYER,
  confirmTotalChange,
  localizePath: localized
})

/**
 * Creates the store with a cart holding the given items and a chosen payment method.
 *
 * @param method - The gateway module to select.
 * @param items - The cart contents.
 * @returns The checkout store.
 */
const arrange = (method: string, items: CartItem[] = [hosting]) => {
  const cart = useCartStore()
  items.forEach(item => cart.addItem(item))
  const store = useCheckoutStore()
  store.selectedMethod = method
  return store
}

/**
 * The body of the payment start the stub received.
 *
 * @returns The parsed body.
 */
const startBody = (): Record<string, unknown> => bodyOf(requestsTo(stub.requests, START_PATH)[0]) as Record<string, unknown>

/**
 * The keys the browser holds in session storage.
 *
 * @returns The keys, in storage order.
 */
const sessionKeys = (): string[] =>
  Array.from({ length: window.sessionStorage.length }, (_, index) => window.sessionStorage.key(index) ?? '')

beforeEach(async () => {
  setActivePinia(createPinia())
  window.localStorage.clear()
  window.sessionStorage.clear()
  loadCurrencies()
  table = {
    [CREATE_ROUTE]: { body: placed },
    [LOGIN_ROUTE]: { body: { success: true } },
    [TRANSFER_ROUTE]: { body: { invoiceId: 77, reference: 'INV-77' } }
  }
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  vi.restoreAllMocks()
  await stub.close()
})

describe('useCheckoutStore.loadPaymentMethods', () => {
  it('keeps the gateways and preselects the first one', async () => {
    table[METHODS_ROUTE] = { body: [{ module: 'card_gateway', displayName: 'Card', supportsStoredCredentials: false }, { module: 'bank_transfer', displayName: 'Bank', supportsStoredCredentials: false }] }
    const store = useCheckoutStore()

    await store.loadPaymentMethods()

    expect(store.paymentMethods).toHaveLength(2)
    expect(store.selectedMethod).toBe('card_gateway')
    expect(store.methodsLoading).toBe(false)
  })

  it('names the products of the cart, so the product groups can narrow the gateways', async () => {
    table[METHODS_ROUTE] = { body: [{ module: 'card_gateway', displayName: 'Card', supportsStoredCredentials: false }] }
    const cart = useCartStore()
    cart.addItem(hosting)
    cart.addItem({ ...hosting, pid: 6 })

    await useCheckoutStore().loadPaymentMethods()

    expect(requestsTo(stub.requests, BillingEndpoint.OrderPaymentMethods)[0]?.url).toBe(`${BillingEndpoint.OrderPaymentMethods}?productIds=5,6&currency=USD`)
  })

  it('lists for the currency a guest chose, which the API cannot know', async () => {
    table[METHODS_ROUTE] = { body: [] }
    useCurrencyStore().select('AMD')

    await useCheckoutStore().loadPaymentMethods()

    expect(requestsTo(stub.requests, BillingEndpoint.OrderPaymentMethods)[0]?.url).toBe(`${BillingEndpoint.OrderPaymentMethods}?currency=AMD`)
  })

  it('replaces a chosen method the new list no longer offers', async () => {
    table[METHODS_ROUTE] = { body: [{ module: 'card_gateway', displayName: 'Card', supportsStoredCredentials: false }] }
    const store = useCheckoutStore()
    store.selectedMethod = 'dollar_gateway'

    await store.loadPaymentMethods()
    expect(store.selectedMethod).toBe('card_gateway')

    table[METHODS_ROUTE] = { body: [] }
    await store.loadPaymentMethods()
    expect(store.selectedMethod).toBe('')
  })

  it('does not override a method the payer already chose', async () => {
    table[METHODS_ROUTE] = { body: [{ module: 'card_gateway', displayName: 'Card', supportsStoredCredentials: false }, { module: 'bank_transfer', displayName: 'Bank', supportsStoredCredentials: false }] }
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.loadPaymentMethods()

    expect(store.selectedMethod).toBe('bank_transfer')
  })

  it('keeps the API sentence and an empty list when the gateways cannot be read', async () => {
    table[METHODS_ROUTE] = refusal('Gateways unavailable.')
    const store = useCheckoutStore()

    await store.loadPaymentMethods()

    expect(store.paymentMethods).toEqual([])
    expect(store.error).toBe('Gateways unavailable.')
  })
})

describe('useCheckoutStore.placeOrder', () => {
  it('does nothing without a chosen method', async () => {
    const store = useCheckoutStore()

    expect(await store.placeOrder(input())).toBeNull()
    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(0)
  })

  it('sends the cart in the payer currency with the guest details and signs the guest in', async () => {
    const store = arrange('bank_transfer', [hosting, { ...hosting, pid: 6, currency: 'AMD' }])

    await store.placeOrder(input())

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as Record<string, unknown>
    expect((body.items as unknown[]).length).toBe(1)
    expect(body).toMatchObject({ paymentmethod: 'bank_transfer', currency: 'USD', ...guest })
    expect(bodyOf(requestsTo(stub.requests, AccountEndpoint.Login)[0])).toEqual({ email: 'ada@example.com', password: 'pw-123456' })
  })

  it('sends the bundle id with one line per component and the domain line with the years the bundle fixes', async () => {
    const cart = useCartStore()
    cart.startBundle(
      { id: 7, name: 'Starter pack', discountType: BundleDiscountType.Percentage, discountAmount: 25, discountCurrency: null },
      [
        { ...hosting, bundleId: 7, domain: 'example.com' },
        {
          pid: 9, name: 'example.com', billingcycle: PricingCycle.Annual, cycleLabel: '2 Years', amount: 8, currency: 'USD',
          bundleId: 7, itemType: CartItemType.Domain, domain: 'example.com', domainAction: DomainOrderAction.Transfer, eppCode: 'abc', years: 2,
        },
      ],
    )
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.placeOrder(input(() => true))

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as Record<string, unknown>
    expect(body.bundleId).toBe(7)
    expect(body.items).toEqual([
      { productId: 5, billingcycle: PricingCycle.Monthly, domain: 'example.com', licenceBinding: null },
      { productId: 9, billingcycle: PricingCycle.Annual, domain: 'example.com', domainAction: DomainOrderAction.Transfer, eppCode: 'abc', years: 2, licenceBinding: null },
    ])
  })

  it('sends the address a licence line is bound to, and null for every other line', async () => {
    const cart = useCartStore()
    cart.items = [{ ...cartLine(5, 12), licenceBinding: '203.0.113.7' }, cartLine(6, 20)]
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.placeOrder(input(() => true))

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as { items: Record<string, unknown>[] }
    expect(body.items[0]?.licenceBinding).toBe('203.0.113.7')
    expect(body.items[1]?.licenceBinding).toBeNull()
  })

  it('sends the SSH public key a virtual server line was configured with, and none for a line without one', async () => {
    const key = 'ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b'
    const cart = useCartStore()
    cart.items = [{ ...cartLine(5, 12), sshPublicKey: key }, cartLine(6, 20)]
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.placeOrder(input(() => true))

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as { items: Record<string, unknown>[] }
    expect(body.items[0]?.sshPublicKey).toBe(key)
    expect(body.items[1]).not.toHaveProperty('sshPublicKey')
  })

  it('sends the location a virtual server line was configured with, and none for a line without one', async () => {
    const cart = useCartStore()
    cart.items = [{ ...cartLine(5, 12), locationId: 'loc-fra' }, cartLine(6, 20)]
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.placeOrder(input(() => true))

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as { items: Record<string, unknown>[] }
    expect(body.items[0]?.locationId).toBe('loc-fra')
    expect(body.items[1]).not.toHaveProperty('locationId')
  })

  it('sends the registry values a domain line carries, and none for a line without them', async () => {
    const cart = useCartStore()
    cart.items = [
      cartLine(5, 12),
      {
        pid: 9, name: 'name.alpha', billingcycle: PricingCycle.Annual, cycleLabel: '1 Year', amount: 8, currency: 'USD',
        itemType: CartItemType.Domain, domain: 'name.alpha', domainAction: DomainOrderAction.Register, years: 1,
        extendedAttributes: { 'holder-number': 'N-1' },
      },
    ]
    const store = useCheckoutStore()
    store.selectedMethod = 'bank_transfer'

    await store.placeOrder(input(() => true))

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as { items: Record<string, unknown>[] }
    expect(body.items[0]).not.toHaveProperty('extendedAttributes')
    expect(body.items[1]?.extendedAttributes).toEqual({ 'holder-number': 'N-1' })
  })

  it('keeps the API refusal of an extra field by its key', async () => {
    table[CREATE_ROUTE] = {
      status: 422,
      body: { type: 'DOMAIN_FIELD_REQUIRED', detail: 'A required registry detail is missing.', errors: { 'holder-number': ['A required registry detail is missing.'] } },
    }
    const store = arrange('bank_transfer')

    await store.placeOrder(input(() => true))

    expect(store.fieldErrors['holder-number']).toBe('A required registry detail is missing.')
  })

  it('sends no bundle id for a cart of plain lines', async () => {
    const store = arrange('bank_transfer')

    await store.placeOrder(input())

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as Record<string, unknown>
    expect(body.bundleId).toBeUndefined()
  })

  it('sends no guest details and no sign-in for a signed-in client', async () => {
    signIn()
    const store = arrange('bank_transfer')

    await store.placeOrder(input())

    const body = bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0]) as Record<string, unknown>
    expect(body.email).toBeUndefined()
    expect(requestsTo(stub.requests, AccountEndpoint.Login)).toHaveLength(0)
  })

  it('still reports the order as placed when the guest sign-in is refused', async () => {
    table[LOGIN_ROUTE] = { status: 401, body: { detail: 'no' } }
    const store = arrange('bank_transfer')

    const destination = await store.placeOrder(input())

    expect(requestsTo(stub.requests, AccountEndpoint.Login)).toHaveLength(1)
    expect(destination).toMatchObject({ kind: CheckoutDestinationKind.Route })
    expect(store.error).toBe('')
  })

  it('hands a hosted gateway the localised return address, remembers the token and leaves the site', async () => {
    table[START_ROUTE] = { body: { redirectUrl: BANK_URL } }
    const store = arrange('hosted_gateway')

    const destination = await store.placeOrder(input())

    expect(useOrderPaymentToken().recall(42)).toBe('tok')
    expect(useOrderPaymentToken().recallInvoiceId(42)).toBe(77)
    const returnUrl = startBody().returnUrl as string
    expect(new URL(returnUrl).pathname).toBe(localized('/payment/result'))
    expect(new URL(returnUrl).search).toBe('?order=42')
    expect(destination).toEqual({ kind: CheckoutDestinationKind.Gateway, start: { redirectUrl: BANK_URL } })
    // Kept until the result page sees the payment confirmed.
    expect(useCartStore().items).toHaveLength(1)
    expect(store.submitting).toBe(true)
  })

  it.each([
    {
      name: 'a form post',
      start: {
        redirectUrl: 'https://bank.example/hosted',
        kind: GatewaySessionKind.FormPost,
        formPost: { fields: [{ name: 'token', value: 't1' }] }
      }
    },
    { name: 'a browser step', start: { redirectUrl: BANK_URL, kind: GatewaySessionKind.BrowserStep, formPost: null } }
  ])('hands the browser $name as the backend described it', async ({ start }) => {
    table[START_ROUTE] = { body: start }
    const store = arrange('hosted_gateway')

    const destination = await store.placeOrder(input())

    expect(destination).toEqual({ kind: CheckoutDestinationKind.Gateway, start })
  })

  it('refuses a form post whose address is not secure and lets the payer try again', async () => {
    table[START_ROUTE] = {
      body: {
        redirectUrl: 'javascript:alert(1)',
        kind: GatewaySessionKind.FormPost,
        formPost: { fields: [] }
      }
    }
    const store = arrange('hosted_gateway')

    const destination = await store.placeOrder(input())

    expect(destination).toBeNull()
    expect(store.error).toBe('checkout.errors.generic')
    expect(store.submitting).toBe(false)
  })

  it('refuses a gateway address that is not secure and lets the payer try again', async () => {
    table[START_ROUTE] = { body: { redirectUrl: 'javascript:alert(1)' } }
    const store = arrange('hosted_gateway')

    const destination = await store.placeOrder(input())

    expect(destination).toBeNull()
    expect(store.error).toBe('checkout.errors.generic')
    expect(store.submitting).toBe(false)
    expect(useCartStore().items).toHaveLength(1)
  })

  it('places one order for two concurrent submits and one only', async () => {
    const store = arrange('bank_transfer')

    const [first, second] = await Promise.all([store.placeOrder(input()), store.placeOrder(input())])

    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(1)
    expect([first, second].filter(destination => destination !== null)).toHaveLength(1)
  })

  it('places nothing for an empty cart', async () => {
    const store = arrange('bank_transfer', [])

    expect(await store.placeOrder(input())).toBeNull()
    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(0)
    expect(store.submitting).toBe(false)
  })

  it('keeps the button disabled after a hand-off until the checkout page opens again', async () => {
    const store = arrange('bank_transfer')
    await store.placeOrder(input())
    expect(store.submitting).toBe(true)

    store.resetFlow()

    expect(store.submitting).toBe(false)
  })

  it('sends a bank transfer to the invoice, or to the invoice list when there is none', async () => {
    const withInvoice = await arrange('bank_transfer').placeOrder(input())
    expect(withInvoice).toEqual({ kind: CheckoutDestinationKind.Route, target: localized(clientInvoicePayPath(placed.invoiceId)) })

    setActivePinia(createPinia())
    loadCurrencies()
    table[CREATE_ROUTE] = { body: { ...placed, invoiceId: 0 } }
    const withoutInvoice = await arrange('bank_transfer').placeOrder(input())
    expect(withoutInvoice).toEqual({ kind: CheckoutDestinationKind.Route, target: localized(CLIENT_INVOICES_PATH) })
  })

  it('moves the invoice to waiting for the transfer before sending the payer to it', async () => {
    const store = arrange('bank_transfer')

    const destination = await store.placeOrder(input())

    expect(requestsTo(stub.requests, bankTransferPath(77))).toHaveLength(1)
    expect(bodyOf(requestsTo(stub.requests, bankTransferPath(77))[0])).toEqual({})
    expect(destination).toEqual({ kind: CheckoutDestinationKind.Route, target: localized(clientInvoicePayPath(placed.invoiceId)) })
  })

  it('still sends the payer to the invoice when choosing the transfer fails, where the page offers it again', async () => {
    table[TRANSFER_ROUTE] = refusal('refused')
    const store = arrange('bank_transfer')

    const destination = await store.placeOrder(input())

    expect(destination).toEqual({ kind: CheckoutDestinationKind.Route, target: localized(clientInvoicePayPath(placed.invoiceId)) })
    expect(store.error).toBe('')
  })

  it('does not choose a transfer for an order that has no invoice', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, invoiceId: 0 } }

    await arrange('bank_transfer').placeOrder(input())

    expect(stub.requests.filter(request => request.url.includes('bank-transfer'))).toHaveLength(0)
  })

  it('sends a free order straight to the success page, whatever the method, without paying', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 0 } }
    const store = arrange('hosted_gateway')

    const destination = await store.placeOrder(input())

    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(0)
    expect(destination).toEqual({
      kind: CheckoutDestinationKind.Route,
      target: localized(clientOrderSuccessPath({ order: placed.orderNumber, invoice: placed.invoiceId }))
    })
    expect(useCartStore().items).toEqual([])
  })

  it('marks the success link digital when the order held digital goods only', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 0 } }
    const digital: CartItem = { ...hosting, productType: ProductType.Digital }
    const store = arrange('hosted_gateway', [digital])

    const destination = await store.placeOrder(input())

    expect(destination).toEqual({
      kind: CheckoutDestinationKind.Route,
      target: localized(clientOrderSuccessPath({ order: placed.orderNumber, invoice: placed.invoiceId, digital: true }))
    })
  })

  it('does not mark the success link digital when the order also held a hosting line', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 0 } }
    const digital: CartItem = { ...hosting, pid: 99, productType: ProductType.Digital }
    const store = arrange('hosted_gateway', [digital, hosting])

    const destination = await store.placeOrder(input())

    expect(destination).toEqual({
      kind: CheckoutDestinationKind.Route,
      target: localized(clientOrderSuccessPath({ order: placed.orderNumber, invoice: placed.invoiceId }))
    })
  })

  it('keeps the API sentence and the field messages when the order is refused, and keeps the cart', async () => {
    table[CREATE_ROUTE] = {
      status: 400,
      body: { detail: 'Fix the form.', type: 'VALIDATION_ERROR', errors: { email: ['Email is required.'] } }
    }
    const store = arrange('bank_transfer')

    const destination = await store.placeOrder(input())

    expect(destination).toBeNull()
    expect(store.error).toBe('Email is required.')
    expect(store.fieldErrors).toEqual({ email: 'Email is required.' })
    expect(store.submitting).toBe(false)
    expect(useCartStore().items).toHaveLength(1)
  })

  it('shows the refusal sentence when starting the gateway payment fails, and a generic one when it gave none', async () => {
    const store = arrange('hosted_gateway')

    table[START_ROUTE] = GATEWAY_DOWN
    await store.placeOrder(input())
    expect(store.error).toBe('The gateway is unavailable.')

    // A reply that carries no address to send the payer to says nothing the payer could read.
    table[START_ROUTE] = { body: {} }
    await store.placeOrder(input())
    expect(store.error).toBe('checkout.errors.generic')
  })

  it('pays the same order again on a retry after a failed payment start', async () => {
    table[START_ROUTE] = GATEWAY_DOWN
    const store = arrange('hosted_gateway')

    await store.placeOrder(input())
    table[START_ROUTE] = { body: { redirectUrl: BANK_URL } }
    const destination = await store.placeOrder(input())

    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(1)
    expect(requestsTo(stub.requests, AccountEndpoint.Login)).toHaveLength(1)
    expect(destination).toMatchObject({ kind: CheckoutDestinationKind.Gateway })
  })

  it('places a new order when the cart changed after a failed payment start', async () => {
    table[START_ROUTE] = GATEWAY_DOWN
    const store = arrange('hosted_gateway')

    await store.placeOrder(input())
    useCartStore().addItem({ ...hosting, pid: 6 })
    await nextTick()

    expect(store.pendingOrder).toBeNull()
    await store.placeOrder(input())
    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(2)
  })

  it('skips the payment and the total confirmation for an order the backend settled as free', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 0 } }
    const confirmTotalChange = vi.fn(() => false)
    const store = arrange('card_gateway')

    const destination = await store.placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).not.toHaveBeenCalled()
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(0)
    expect(destination).toEqual({
      kind: CheckoutDestinationKind.Route,
      target: localized(clientOrderSuccessPath({ order: placed.orderNumber, invoice: placed.invoiceId }))
    })
    expect(useCartStore().items).toEqual([])
  })
})

describe('useCheckoutStore save for renewals', () => {
  /** A gateway that can keep the method it collects, and ones that cannot. */
  const gateways = [
    { module: 'hosted_gateway', displayName: 'Card', supportsStoredCredentials: true },
    { module: 'plain_gateway', displayName: 'Plain', supportsStoredCredentials: false },
    { module: 'bank_transfer', displayName: 'Transfer', supportsStoredCredentials: false }
  ]

  /**
   * Creates the store with the gateway list loaded and a method chosen.
   *
   * @param method - The gateway module to select.
   * @returns The checkout store.
   */
  const arrangeWithGateways = (method: string) => {
    const store = arrange(method)
    store.paymentMethods = gateways
    return store
  }

  beforeEach(() => {
    signIn()
    table[START_ROUTE] = { body: { redirectUrl: BANK_URL } }
  })

  it('is off by default', () => {
    const store = arrangeWithGateways('hosted_gateway')

    expect(store.saveForRenewals).toBe(false)
  })

  it('is offered to a signed-in client paying through a gateway that supports stored credentials only', () => {
    const store = arrangeWithGateways('hosted_gateway')
    expect(store.canSaveForRenewals).toBe(true)

    store.selectedMethod = 'plain_gateway'
    expect(store.canSaveForRenewals).toBe(false)

    store.selectedMethod = 'bank_transfer'
    expect(store.canSaveForRenewals).toBe(false)
  })

  it('is not offered to a guest', () => {
    useAuthStore().user = null
    const store = arrangeWithGateways('hosted_gateway')

    expect(store.canSaveForRenewals).toBe(false)
  })

  it('sends the choice and the consent version with the payment start when the box was ticked', async () => {
    const store = arrangeWithGateways('hosted_gateway')
    store.saveForRenewals = true

    const destination = await store.placeOrder(input())

    expect(destination).toEqual({ kind: CheckoutDestinationKind.Gateway, start: { redirectUrl: BANK_URL } })
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(1)
    expect(startBody()).toEqual({
      module: 'hosted_gateway',
      returnUrl: expect.any(String),
      paymentToken: 'tok',
      savePaymentMethod: true,
      consentTextVersion: ConsentTextVersion.CheckoutAgreement
    })
  })

  it('sends no save choice and no consent version when the box was left off', async () => {
    const store = arrangeWithGateways('hosted_gateway')

    await store.placeOrder(input())

    expect(startBody()).toEqual({ module: 'hosted_gateway', returnUrl: expect.any(String), paymentToken: 'tok', savePaymentMethod: false })
  })

  it('clears the choice when the method changes to one that cannot save, and does not send it', async () => {
    const store = arrangeWithGateways('hosted_gateway')
    store.saveForRenewals = true

    store.selectedMethod = 'plain_gateway'

    expect(store.saveForRenewals).toBe(false)
    await store.placeOrder(input())
    expect(startBody()).toEqual({ module: 'plain_gateway', returnUrl: expect.any(String), paymentToken: 'tok', savePaymentMethod: false })
  })

  it('keeps the choice while the method changes to another one that can save', () => {
    const store = arrangeWithGateways('hosted_gateway')
    store.paymentMethods = [...gateways, { module: 'other_gateway', displayName: 'Other', supportsStoredCredentials: true }]
    store.saveForRenewals = true

    store.selectedMethod = 'other_gateway'

    expect(store.saveForRenewals).toBe(true)
  })

  it('remembers the choice nowhere for the return page', async () => {
    const store = arrangeWithGateways('hosted_gateway')
    store.saveForRenewals = true

    await store.placeOrder(input())

    // The only thing kept for the return page is the order's payment token, never the choice.
    expect(sessionKeys()).toEqual(['order-payment-token:42'])
    expect(window.sessionStorage.getItem('order-payment-token:42')).not.toContain('save')
  })
})

describe('useCheckoutStore billed total', () => {
  beforeEach(() => {
    signIn()
  })

  it('pays without asking when the billed total is the one the cart showed', async () => {
    const confirmTotalChange = vi.fn(() => true)

    await arrange('bank_transfer').placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).not.toHaveBeenCalled()
  })

  it('asks with both amounts when the billed total differs, and goes on when the payer agrees', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 15 } }
    const confirmTotalChange = vi.fn(() => true)

    const destination = await arrange('bank_transfer').placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).toHaveBeenCalledWith('$12.00\u00a0USD', '$15.00\u00a0USD')
    expect(destination).toMatchObject({ kind: CheckoutDestinationKind.Route })
  })

  it('asks when the billed currency differs from the payer currency', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, currency: 'EUR' } }
    const confirmTotalChange = vi.fn(() => false)

    await arrange('bank_transfer').placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).toHaveBeenCalled()
  })

  it('takes no payment and keeps the cart when the payer declines the billed total, and asks again on a retry', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 15 } }
    table[START_ROUTE] = { body: { redirectUrl: BANK_URL } }
    const confirmTotalChange = vi.fn().mockReturnValueOnce(false).mockReturnValueOnce(true)
    const store = arrange('hosted_gateway')

    expect(await store.placeOrder(input(confirmTotalChange))).toBeNull()
    expect(store.error).toBe('checkout.errors.totalNotAccepted')
    expect(store.submitting).toBe(false)
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(0)
    expect(useCartStore().items).toHaveLength(1)

    await store.placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).toHaveBeenCalledTimes(2)
    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(1)
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(1)
  })

  it('does not ask again for an order whose changed total the payer already accepted', async () => {
    table[CREATE_ROUTE] = { body: { ...placed, total: 15 } }
    table[START_ROUTE] = refusal('Try again shortly.')
    const confirmTotalChange = vi.fn(() => true)
    const store = arrange('hosted_gateway')

    await store.placeOrder(input(confirmTotalChange))
    await store.placeOrder(input(confirmTotalChange))

    expect(confirmTotalChange).toHaveBeenCalledTimes(1)
  })
})

describe('useCheckoutStore.refreshCartPrices', () => {
  it('re-prices the cart from the catalogue', async () => {
    table[PRODUCTS_ROUTE] = { body: [{ id: 5, groupId: 1, name: 'Pro', pricing: { monthly: 14, annual: 140 } }] }
    const store = arrange('card_gateway')

    await store.refreshCartPrices()

    expect(useCartStore().items[0]?.amount).toBe(14)
    expect(requestsTo(stub.requests, CatalogPath.Products)).toHaveLength(1)
  })

  it('reads nothing for an empty cart or an unknown payer currency', async () => {
    await useCheckoutStore().refreshCartPrices()
    useCurrencyStore().currencies = []
    await arrange('card_gateway').refreshCartPrices()

    expect(requestsTo(stub.requests, CatalogPath.Products)).toHaveLength(0)
  })
})

describe('useCheckoutStore cart helpers', () => {
  it('totals only items in the payer currency and flags the others', () => {
    const store = arrange('card_gateway', [hosting, { ...hosting, pid: 6, currency: 'AMD', amount: 5000 }])

    expect(store.totalLabel).toBe('$12.00\u00a0USD')
    expect(store.staleItems).toHaveLength(1)
    expect(store.itemPrice(hosting)).toBe('$12.00\u00a0USD')
  })

  it('formats an empty cart as zero', () => {
    expect(useCheckoutStore().totalLabel).toBe('$0.00\u00a0USD')
  })

  it('explains the bank hand-off in a separate hint, only while a hosted gateway order is in flight', () => {
    const store = useCheckoutStore()

    store.selectedMethod = 'hosted_gateway'
    expect(store.submittingHint).toBe('')
    store.submitting = true
    expect(store.submittingHint).toBe('checkout.redirectingToBank')
    store.selectedMethod = 'bank_transfer'
    expect(store.submittingHint).toBe('')
    store.selectedMethod = ''
    expect(store.submittingHint).toBe('')
  })

  it('changes the guest currency only once the visitor accepts an emptied cart', () => {
    const store = arrange('card_gateway')
    const currency = useCurrencyStore()

    expect(store.changeGuestCurrency('USD', () => true)).toBe(false)
    expect(store.changeGuestCurrency('AMD', () => false)).toBe(false)
    expect(currency.selectedCode).toBeNull()
    expect(useCartStore().items).toHaveLength(1)

    expect(store.changeGuestCurrency('AMD', () => true)).toBe(true)
    expect(currency.selectedCode).toBe('AMD')
    expect(useCartStore().items).toEqual([])
  })

  it('changes the currency without asking when the cart is empty', () => {
    const store = useCheckoutStore()
    const ask = vi.fn(() => false)

    expect(store.changeGuestCurrency('AMD', ask)).toBe(true)
    expect(ask).not.toHaveBeenCalled()
  })
})

describe('useCheckoutStore payer', () => {
  /** Someone else paying. */
  const OTHER = { firstName: 'Bo', lastName: 'K', phone: '+1', email: 'bo@example.com' }

  /**
   * Places an order whose gateway start fails, so it stays pending for a retry.
   *
   * @param signedIn - Whether a client is signed in.
   * @returns The store.
   */
  const placeThenFail = async (signedIn: boolean) => {
    if (signedIn) {
      signIn()
    }
    table[START_ROUTE] = GATEWAY_DOWN
    const store = arrange('card_gateway')
    await store.placeOrder(input())
    return store
  }

  it('sends the payer with the order', async () => {
    await placeThenFail(true)

    expect(bodyOf(requestsTo(stub.requests, BillingEndpoint.OrderCreate)[0])).toMatchObject({ payer: PAYER })
  })

  it('records a changed payer on the invoice before a signed-in retry', async () => {
    table[`PUT ${invoicePayerPath(77)}`] = { status: 204 }
    const store = await placeThenFail(true)

    await store.placeOrder({ ...input(), payer: OTHER })

    expect(requestsTo(stub.requests, BillingEndpoint.OrderCreate)).toHaveLength(1)
    expect(bodyOf(requestsTo(stub.requests, invoicePayerPath(77))[0])).toEqual({ payer: OTHER })
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(2)
  })

  it('does not pay when the changed payer is refused', async () => {
    table[`PUT ${invoicePayerPath(77)}`] = { status: 400, body: { type: 'VALIDATION_ERROR', errors: { 'Payer.Phone': ['Enter a phone.'] } } }
    const store = await placeThenFail(true)

    await store.placeOrder({ ...input(), payer: OTHER })

    expect(store.fieldErrors).toEqual({ 'payer.phone': 'Enter a phone.' })
    expect(requestsTo(stub.requests, START_PATH)).toHaveLength(1)
  })

  it('leaves an unchanged payer alone', async () => {
    const store = await placeThenFail(true)

    await store.placeOrder(input())

    expect(requestsTo(stub.requests, invoicePayerPath(77))).toHaveLength(0)
  })

  it('locks the payer of an order placed without a session and records nothing on a retry', async () => {
    const store = await placeThenFail(false)

    await store.placeOrder({ ...input(), payer: OTHER })

    expect(store.payerLocked).toBe(true)
    expect(requestsTo(stub.requests, invoicePayerPath(77))).toHaveLength(0)
  })
})

describe('useCheckoutStore payer identity', () => {
  /** A choice typed by one person. */
  const TYPED = { choice: PayerChoice.Other, own: null, other: { firstName: 'Bo', lastName: 'K', phone: '+1', email: 'bo@example.com' } }

  it('drops the typed payer when a guest becomes an account or the account changes', async () => {
    const store = useCheckoutStore()
    store.payerSelection = TYPED

    useClientStore().user = makeClientUser({ email: 'a@example.com' })
    await nextTick()
    expect(store.payerSelection).toEqual(emptyPayerSelection())

    store.payerSelection = TYPED
    useClientStore().user = makeClientUser({ email: 'b@example.com' })
    await nextTick()
    expect(store.payerSelection).toEqual(emptyPayerSelection())
  })

  it('keeps it when a guest\'s own open order signs them in', async () => {
    table[START_ROUTE] = GATEWAY_DOWN
    const store = arrange('card_gateway')
    store.payerSelection = TYPED
    await store.placeOrder(input())

    useClientStore().user = makeClientUser({ email: guest.email })
    await nextTick()

    expect(store.payerSelection).toEqual(TYPED)
  })
})

describe('useCheckoutStore domain contacts', () => {
  it('forgets the people named for the domains with the payer', () => {
    const store = useCheckoutStore()
    store.domainContactsSelection = { choice: DomainRolesChoice.Named, named: {} }
    store.payerSelection = { choice: PayerChoice.Other, own: null, other: null }

    store.forgetPeople()

    expect(store.domainContactsSelection).toEqual(emptyDomainRolesSelection())
    expect(store.payerSelection).toEqual(emptyPayerSelection())
  })
})
