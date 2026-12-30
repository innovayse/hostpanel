/**
 * Unit tests for DomainRenewPanel: the standing badge, the order summary, the payment method
 * choice, the order and the success state. The domains store, its API composables and the transport
 * run for real against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import DomainRenewPanel from '~/components/client/domains/DomainRenewPanel.vue'
import type { DomainDetail } from '~/types/domaindetail'
import { DomainStatus } from '~/types/domainstatus'
import { HttpMethod } from '~/types/httpmethod'
import { BillingEndpoint } from '~/tests/helpers/billingPaths'
import { DOMAIN_ID, DomainAction, domainPath } from '~/tests/helpers/domainPanelPaths'
import { bodyOf } from '~/tests/helpers/requestBody'
import { readOf, refusal, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { AccountEndpoint } from '~/tests/helpers/accountPaths'
import { useClientStore } from '~/stores/client'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { stubLocalePath, TEST_LOCALE_PREFIX } from '~/tests/helpers/runtimeStubs'
import { settle } from '~/tests/helpers/settle'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { clientInvoicePath } from '~/constants/clientRoutes'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; a test changes the renewal order's before it submits. */
let table: StubRouteTable

/**
 * Builds a domain with the fields the panel reads.
 *
 * @param overrides - Fields to set.
 * @returns A domain.
 */
const domain = (overrides: Partial<DomainDetail> = {}): DomainDetail => ({
  id: 7, name: 'example.com', status: DomainStatus.Active, expiresAt: '2099-01-01T00:00:00Z', recurringAmount: 12, priceCurrency: 'USD',
  ...overrides
} as DomainDetail)

/** A gateway the panel offers. */
const card = { module: 'card_gateway', displayName: 'Card gateway', supportsStoredCredentials: false }

/**
 * Mounts the panel and waits for the payment methods to arrive.
 *
 * @param overrides - Domain fields to set.
 * @returns The wrapper.
 */
const mountPanel = async (overrides: Partial<DomainDetail> = {}) => {
  const wrapper = mountClient(DomainRenewPanel, { props: { domain: domain(overrides), domainId: DOMAIN_ID, fullName: 'example.com' } })
  await waitUntil(() => expect(wrapper.find('[data-testid="domain-renew-payment"]').exists()).toBe(true))
  return wrapper
}

describe('DomainRenewPanel', () => {
  beforeEach(async () => {
    table = {
      [readOf(BillingEndpoint.OrderPaymentMethods)]: { body: [card] },
      [readOf(AccountEndpoint.Me)]: { body: makeClientUser({ phone: '+37411223344' }) },
    }
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    stubLocalePath()
    await stub.close()
  })

  it.each([
    [{}, 'client.domains.renewActive'],
    [{ status: DomainStatus.Expired }, 'client.domains.renewPastPeriod'],
    [{ expiresAt: new Date(Date.now() + 5 * 86_400_000).toISOString() }, 'client.domains.renewExpiringSoon'],
  ])('reads the standing of %j as %s', async (overrides, label) => {
    const wrapper = await mountPanel(overrides)

    expect(wrapper.text()).toContain(label)
  })

  it('totals the order by the years chosen, in the domain currency', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="domain-renew-summary"]').text()).toContain('$12.00')
  })

  it('preselects the first saved payment method', async () => {
    const wrapper = await mountPanel()

    await waitUntil(() => expect(wrapper.find('[data-testid="domain-renew-submit"]').attributes('disabled')).toBeUndefined())
  })

  it('places the order for this domain and links the invoice in the page language', async () => {
    stubLocalePath(TEST_LOCALE_PREFIX)
    table[`${HttpMethod.Post} ${domainPath(DomainAction.RenewOrder)}`] = { body: { orderId: 3, invoiceId: 90 } }
    const wrapper = await mountPanel()
    await waitUntil(() => expect(requestsTo(stub.requests, AccountEndpoint.Me)).toHaveLength(1))
    await settle(5)

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="domain-renew-pay"]').exists()).toBe(true))
    const orders = requestsTo(stub.requests, domainPath(DomainAction.RenewOrder))
    expect(orders.map(order => order.method)).toEqual([HttpMethod.Post])
    expect(bodyOf(orders[0])).toEqual({
      years: 1,
      paymentmethod: 'card_gateway',
      payer: { firstName: 'Ada', lastName: 'Lovelace', phone: '+37411223344', email: 'ada@example.test' },
    })
    expect(wrapper.find('[data-testid="domain-renew-pay"]').attributes('href')).toBe(`${TEST_LOCALE_PREFIX}${clientInvoicePath(90)}`)
  })

  it('asks for the payer\'s fields when the profile cannot be read', async () => {
    table[readOf(AccountEndpoint.Me)] = refusal('No profile.')

    const wrapper = await mountPanel()

    await waitUntil(() => expect(wrapper.find('[data-testid="domain-renew-payer-fields"]').exists()).toBe(true))
  })

  it('orders nothing while the profile is being read', async () => {
    const wrapper = await mountPanel()
    useClientStore().reset()
    const early = mountClient(DomainRenewPanel, { props: { domain: domain(), domainId: DOMAIN_ID, fullName: 'example.com' } })

    await early.find('form').trigger('submit')
    await settle(5)

    expect(early.find('[data-testid="domain-renew-submit"]').attributes('disabled')).toBeDefined()
    expect(requestsTo(stub.requests, domainPath(DomainAction.RenewOrder))).toHaveLength(0)
    wrapper.unmount()
  })

  it('keeps the form and shows the refusal when the order fails', async () => {
    table[`${HttpMethod.Post} ${domainPath(DomainAction.RenewOrder)}`] = refusal('Cannot renew yet.')
    const wrapper = await mountPanel()

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('Cannot renew yet.'))
    expect(wrapper.find('[data-testid="domain-renew-pay"]').exists()).toBe(false)
  })
})
