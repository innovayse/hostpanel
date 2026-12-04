/**
 * Tests for ServiceLocationName: the stored location id is shown as the name the platform gives it among the product's
 * allowed locations, and as the id itself when the names could not be read.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import ServiceLocationName from '@/components/services/ServiceLocationName.vue'
import { json, problem, stubFetch } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'

/** A location as the catalogue lists it. */
const FRANKFURT = { id: 'fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null }

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('ServiceLocationName', () => {
  it('shows the name the catalogue gives the stored location', async () => {
    setActivePinia(createPinia())
    stubFetch(json([FRANKFURT]))
    const wrapper = mountWithApp(ServiceLocationName, { props: { productId: 5, locationId: 'fra' } })
    await flushPromises()

    expect(wrapper.get('[data-testid="service-location-name"]').text()).toBe('Frankfurt')
  })

  it('shows the stored id when the catalogue does not list it or could not be read', async () => {
    setActivePinia(createPinia())
    stubFetch(problem('No server.', 409))
    const wrapper = mountWithApp(ServiceLocationName, { props: { productId: 5, locationId: 'fra' } })
    await flushPromises()

    expect(wrapper.get('[data-testid="service-location-name"]').text()).toBe('fra')
  })
})
