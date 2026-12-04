/**
 * Tests for `useCertificateCatalog`: the products of the chosen certificate authority account are read, no account
 * chosen asks nobody, a server no certificate plugin serves leaves the catalog unavailable, and an answer for an account
 * the operator already left is dropped.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { useCertificateCatalog } from '@/composables/useCertificateCatalog'
import { json } from '../helpers/fetch'
import { stubRouteTable } from '../helpers/routes'

/** The authority's products. */
const products = [
  { id: 'dv-1', name: 'Domain validated' },
  { id: 'ov-1', name: 'Organisation validated' },
]

describe('useCertificateCatalog', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('reads the products of the chosen account and becomes available', async () => {
    stubRouteTable({ 'GET /admin/servers/4/certificate/products': () => json(products) })
    const catalog = useCertificateCatalog(ref<number | null>(4))

    expect(catalog.loading.value).toBe(true)
    await flushPromises()

    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(true)
    expect(catalog.products.value).toEqual(products)
  })

  it('asks nobody while no account is chosen', async () => {
    const mock = stubRouteTable({})
    const catalog = useCertificateCatalog(ref<number | null>(null))
    await flushPromises()

    expect(mock).not.toHaveBeenCalled()
    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(false)
    expect(catalog.products.value).toEqual([])
  })

  it('stays unavailable when the server is no certificate plugin', async () => {
    stubRouteTable({
      'GET /admin/servers/4/certificate/products': () =>
        json({ type: 'SERVER_NOT_CERTIFICATE', title: 'Refused', status: 409, detail: 'Not a certificate plugin.' }, 409),
    })
    const catalog = useCertificateCatalog(ref<number | null>(4))
    await flushPromises()

    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(false)
    expect(catalog.products.value).toEqual([])
  })

  it('clears the catalog when the choice is cleared, and drops the answer for an account the operator left', async () => {
    let release: (response: Response) => void = () => undefined
    stubRouteTable({
      'GET /admin/servers/4/certificate/products': () => new Promise<Response>((resolve) => { release = resolve }),
      'GET /admin/servers/5/certificate/products': () => json([products[1]]),
    })
    const serverId = ref<number | null>(4)
    const catalog = useCertificateCatalog(serverId)
    await flushPromises()

    serverId.value = 5
    await flushPromises()
    release(json(products))
    await flushPromises()
    expect(catalog.products.value).toEqual([products[1]])

    serverId.value = null
    await flushPromises()
    expect(catalog.available.value).toBe(false)
    expect(catalog.products.value).toEqual([])
  })
})
