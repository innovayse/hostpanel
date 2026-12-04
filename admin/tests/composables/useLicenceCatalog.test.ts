/**
 * Tests for `useLicenceCatalog`: the products of the licence reseller account behind a group's servers are read for the first
 * plugin server, a group with none asks nobody, a server no licence plugin serves (or a failing read) leaves the catalog
 * unavailable, and an answer for a group the operator already left is dropped.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { useLicenceCatalog } from '@/composables/useLicenceCatalog'
import { useServersStore } from '@/stores/servers'
import type { ServerDto } from '@/types/server'
import { json } from '../helpers/fetch'
import { stubRouteTable } from '../helpers/routes'
import { serverDto, serverModuleOptionDtos } from '../helpers/serverFixtures'

/** The vendor's products. */
const products = [
  { id: 'cp-1', name: 'Control panel, one server', bindings: ['IpAddress'] },
  { id: 'cp-2', name: 'Control panel, hostname', bindings: ['Hostname', 'IpAddress'] },
]

describe('useLicenceCatalog', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    useServersStore().moduleOptions = serverModuleOptionDtos()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('reads the products of the first plugin server and becomes available', async () => {
    stubRouteTable({ 'GET /admin/servers/2/licence/products': () => json(products) })
    const catalog = useLicenceCatalog(ref([serverDto({ id: 1, module: 'Linux' }), serverDto({ id: 2, module: 'hestiacp' })]))

    expect(catalog.loading.value).toBe(true)
    await flushPromises()

    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(true)
    expect(catalog.products.value).toEqual(products)
  })

  it('asks nobody for a group with no plugin server', async () => {
    const mock = stubRouteTable({})
    const catalog = useLicenceCatalog(ref([serverDto({ id: 1, module: 'Linux' })]))
    await flushPromises()

    expect(mock).not.toHaveBeenCalled()
    expect(catalog.available.value).toBe(false)
    expect(catalog.products.value).toEqual([])
  })

  it('stays unavailable when the server is no licence plugin', async () => {
    stubRouteTable({
      'GET /admin/servers/2/licence/products': () =>
        json({ type: 'SERVER_NOT_LICENCE', title: 'Refused', status: 409, detail: 'Not a licence plugin.' }, 409),
    })
    const catalog = useLicenceCatalog(ref([serverDto({ id: 2, module: 'hestiacp' })]))
    await flushPromises()

    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(false)
    expect(useServersStore().licenceProductsCode).toBe('SERVER_NOT_LICENCE')
  })

  it('reads again when the group changes, and drops the answer for a group the operator left', async () => {
    let release: (response: Response) => void = () => undefined
    stubRouteTable({
      'GET /admin/servers/2/licence/products': () => new Promise<Response>((resolve) => { release = resolve }),
      'GET /admin/servers/3/licence/products': () => json([products[1]]),
    })
    const servers = ref<ServerDto[]>([serverDto({ id: 2, module: 'hestiacp' })])
    const catalog = useLicenceCatalog(servers)
    await flushPromises()

    servers.value = [serverDto({ id: 3, module: 'hestiacp' })]
    await flushPromises()
    release(json(products))
    await flushPromises()

    expect(catalog.products.value).toEqual([products[1]])
  })
})
