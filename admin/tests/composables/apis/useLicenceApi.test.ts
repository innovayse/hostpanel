/**
 * Tests for the licence endpoints of the servers and services API composables: paths, verbs and bodies through the real
 * `useApi` transport with `fetch` stubbed.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { useServersApi } from '@/composables/apis/useServersApi'
import { useServicesApi } from '@/composables/apis/useServicesApi'
import { json, problem, stubFetch, callOf } from '../../helpers/fetch'

afterEach(() => {
  vi.unstubAllGlobals()
})

/** A licence as the API reports it. */
const licence = { productId: 'cp-1', binding: '203.0.113.9', bindingKind: 'IpAddress', status: 'Active', expiresAt: null }

describe('useServersApi licence', () => {
  it('lists the products of the licence reseller account behind a server', async () => {
    const products = [{ id: 'cp-1', name: 'Control panel', bindings: ['IpAddress'] }]
    const mock = stubFetch(json(products))

    expect(await useServersApi().listLicenceProducts(7)).toEqual(products)
    expect(callOf(mock)).toMatchObject({ url: '/api/admin/servers/7/licence/products', method: 'GET' })
  })

  it('rejects when the server is no licence plugin', async () => {
    stubFetch(problem('Not a licence plugin.', 409))

    await expect(useServersApi().listLicenceProducts(7)).rejects.toBeTruthy()
  })
})

describe('useServicesApi licence', () => {
  it('reads the licence of a service', async () => {
    const mock = stubFetch(json(licence))

    expect(await useServicesApi().getLicence(5)).toEqual(licence)
    expect(callOf(mock)).toMatchObject({ url: '/api/provisioning/5/licence', method: 'GET' })
  })

  it('binds the licence to another address with the address in the body', async () => {
    const mock = stubFetch(json({ ...licence, binding: 'host.example' }))

    expect(await useServicesApi().rebindLicence(5, { binding: 'host.example' })).toMatchObject({ binding: 'host.example' })
    expect(callOf(mock)).toMatchObject({ url: '/api/provisioning/5/licence/rebind', method: 'POST', body: { binding: 'host.example' } })
  })

  it('rejects a refused rebind', async () => {
    stubFetch(problem('Bad address.', 400))

    await expect(useServicesApi().rebindLicence(5, { binding: 'x' })).rejects.toBeTruthy()
  })
})
