/**
 * Unit tests for ServiceDetailsCard: the description list and its fallbacks.
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { FAILED_READ_REQUESTS } from '~/tests/helpers/failedRead'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceDetailsCard from '~/components/client/services/ServiceDetailsCard.vue'
import { makeClientService as service } from '~/tests/helpers/clientServiceFixture'
import { BillingCycle } from '~/types/billingcycle'

/** The BFF path of the locations of service 4, the one the fixture describes. */
const LOCATIONS_PATH = '/api/portal/client/services/4/locations'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; each test fills the ones it needs. */
let table: StubRouteTable

describe('ServiceDetailsCard', () => {
  beforeEach(async () => {
    table = {}
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    await stub.close()
  })

  it('lists the plan, the domain and the billing cycle', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service(), currency: { code: 'USD' } } })

    expect(wrapper.text()).toContain('Starter')
    expect(wrapper.text()).toContain('example.com')
    expect(wrapper.text()).toContain('products.pricing.cycles.monthly')
  })

  it('names the yearly cycle with its locale key', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ billingCycle: BillingCycle.Annual }), currency: {} } })

    expect(wrapper.text()).toContain('products.pricing.cycles.annually')
  })

  it('says a service bought once is a one-off purchase instead of naming a cycle', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ isOneTime: true }), currency: {} } })

    expect(wrapper.text()).toContain('hosting.cycles.oneTime')
    expect(wrapper.text()).not.toContain('products.pricing.cycles.monthly')
  })

  it("leaves out the domain and the due date for a plugin's offer", () => {
    const offer = service({ isPluginOffer: true, isOneTime: true })
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: offer, currency: {} } })

    expect(wrapper.text()).not.toContain('client.services.domain')
    expect(wrapper.text()).not.toContain('client.services.nextDueDate')
  })

  it('formats both amounts in the account currency', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service(), currency: { code: 'USD' } } })

    expect(wrapper.text()).toContain('$10.00')
    expect(wrapper.text()).toContain('$12.00')
  })

  it('shows the payment method the backend sent', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service(), currency: {} } })

    expect(wrapper.text()).toContain('card_gateway')
  })

  it('shows a dash for a missing domain', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ domain: null }), currency: {} } })

    expect(wrapper.text()).toContain('—')
  })

  it('names the location by the service, a fixed one included', async () => {
    table[`GET ${LOCATIONS_PATH}`] = {
      body: [{ id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null }],
    }
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ locationId: 'loc-fra' }), currency: {} } })

    await waitUntil(() => expect(wrapper.get('[data-testid="service-location"]').text()).toContain('Frankfurt'))
    expect(requestsTo(stub.requests, LOCATIONS_PATH)).toHaveLength(1)
  })

  it('shows the location id when the catalogue does not list it', async () => {
    table[`GET ${LOCATIONS_PATH}`] = { status: 500 }
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ locationId: 'loc-old' }), currency: {} } })

    await waitUntil(() => expect(requestsTo(stub.requests, LOCATIONS_PATH)).toHaveLength(FAILED_READ_REQUESTS))
    await waitUntil(() => expect(wrapper.get('[data-testid="service-location"]').text()).toContain('loc-old'))
  })

  it('shows no location for a service placed in none', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service(), currency: {} } })

    expect(wrapper.find('[data-testid="service-location"]').exists()).toBe(false)
  })
})
