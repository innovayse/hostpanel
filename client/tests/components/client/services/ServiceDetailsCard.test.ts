/**
 * Unit tests for ServiceDetailsCard: the description list and its fallbacks.
 */
import { describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceDetailsCard from '~/components/client/services/ServiceDetailsCard.vue'
import { makeClientService as service } from '~/tests/helpers/clientServiceFixture'
import { BillingCycle } from '~/types/billingcycle'

/** The service's product's allowed locations, named, as the service locations endpoint answers them. */
const fetchServiceLocations = vi.fn()

vi.mock('~/composables/apis/useClientApi', () => ({
  useClientApi: () => ({ fetchServiceLocations }),
}))

describe('ServiceDetailsCard', () => {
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
    fetchServiceLocations.mockResolvedValueOnce([
      { id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null },
    ])
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ locationId: 'loc-fra' }), currency: {} } })
    await flushPromises()

    expect(wrapper.get('[data-testid="service-location"]').text()).toContain('Frankfurt')
    expect(fetchServiceLocations).toHaveBeenCalledWith('4')
  })

  it('shows the location id when the catalogue does not list it', async () => {
    fetchServiceLocations.mockRejectedValueOnce(new Error('unavailable'))
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service({ locationId: 'loc-old' }), currency: {} } })
    await flushPromises()

    expect(wrapper.get('[data-testid="service-location"]').text()).toContain('loc-old')
  })

  it('shows no location for a service placed in none', () => {
    const wrapper = mountClient(ServiceDetailsCard, { props: { service: service(), currency: {} } })

    expect(wrapper.find('[data-testid="service-location"]').exists()).toBe(false)
  })
})
