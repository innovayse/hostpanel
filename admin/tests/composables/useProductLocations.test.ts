/**
 * Tests for useProductLocations: a product's allowed locations are read from the staff product endpoint, a name falls back
 * to the id when the catalogue does not list it, a refused read sets the failure flag, and no product reads nothing.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { useProductLocations } from '@/composables/useProductLocations'
import { json, problem, stubFetch } from '../helpers/fetch'

/** A location as the catalogue lists it. */
const FRANKFURT = { id: 'fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null }

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('useProductLocations', () => {
  it('reads the product locations and resolves names, falling back to the id', async () => {
    setActivePinia(createPinia())
    const fetchMock = stubFetch(json([FRANKFURT]))
    const { locations, failed, nameOf } = useProductLocations(ref<number | null>(5))

    await flushPromises()

    expect(String(fetchMock.mock.calls[0]?.[0])).toMatch(/\/products\/5\/locations$/)
    expect(locations.value).toEqual([FRANKFURT])
    expect(failed.value).toBe(false)
    expect(nameOf('fra')).toBe('Frankfurt')
    expect(nameOf('unknown-id')).toBe('unknown-id')
  })

  it('flags a refused read and keeps the list empty', async () => {
    setActivePinia(createPinia())
    stubFetch(problem('No server.', 409))
    const { locations, failed, nameOf } = useProductLocations(ref<number | null>(5))

    await flushPromises()

    expect(locations.value).toEqual([])
    expect(failed.value).toBe(true)
    expect(nameOf('fra')).toBe('fra')
  })

  it('reads nothing while no product is chosen', async () => {
    setActivePinia(createPinia())
    const fetchMock = stubFetch()
    const { locations } = useProductLocations(ref<number | null>(null))

    await flushPromises()

    expect(fetchMock).not.toHaveBeenCalled()
    expect(locations.value).toEqual([])
  })
})
