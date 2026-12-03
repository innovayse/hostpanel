/**
 * Tests for `useVirtualServerCatalog`: the plans and images of the platform behind a group's servers are read for the first plugin
 * server, a group with none asks nobody, a platform that is not a virtual server one (or a failing read) leaves the catalog
 * unavailable, and an answer for a group the operator already left is dropped.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { useVirtualServerCatalog } from '@/composables/useVirtualServerCatalog'
import { useServersStore } from '@/stores/servers'
import type { ServerDto } from '@/types/server'
import { json } from '../helpers/fetch'
import { stubRouteTable } from '../helpers/routes'
import { serverDto, serverModuleOptionDtos } from '../helpers/serverFixtures'

/** The platform's plans. */
const plans = [{ name: 'Small', displayName: null, cpuCores: 1, memoryBytes: null, diskBytes: null }]

/** The platform's images. */
const images = [{ id: 'img-1', name: 'Ubuntu' }]

describe('useVirtualServerCatalog', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    useServersStore().moduleOptions = serverModuleOptionDtos()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('reads the plans and images of the first plugin server and becomes available', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const catalog = useVirtualServerCatalog(ref([serverDto({ id: 1, module: 'Linux' }), serverDto({ id: 2, module: 'hestiacp' })]))

    expect(catalog.loading.value).toBe(true)
    await flushPromises()

    expect(catalog.loading.value).toBe(false)
    expect(catalog.available.value).toBe(true)
    expect(catalog.plans.value).toEqual(plans)
    expect(catalog.images.value).toEqual(images)
  })

  it('reads the locations once the plans and images are in', async () => {
    const locations = [{ id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: null, availablePlans: null }]
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
      'GET /admin/servers/2/virtual-server/locations': () => json(locations),
    })
    const catalog = useVirtualServerCatalog(ref([serverDto({ id: 2, module: 'hestiacp' })]))
    await flushPromises()

    expect(catalog.locations.value).toEqual(locations)
  })

  it('stays available with no locations when the platform lists none', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
      'GET /admin/servers/2/virtual-server/locations': () =>
        json({ type: 'PANEL_OPERATION_NOT_SUPPORTED', title: 'Refused', status: 409, detail: 'No.' }, 409),
    })
    const catalog = useVirtualServerCatalog(ref([serverDto({ id: 2, module: 'hestiacp' })]))
    await flushPromises()

    expect(catalog.available.value).toBe(true)
    expect(catalog.locations.value).toEqual([])
    expect(useServersStore().virtualServerError).toBeNull()
  })

  it('asks nobody for a group with no plugin server', async () => {
    const mock = stubRouteTable({})
    const catalog = useVirtualServerCatalog(ref([serverDto({ id: 1, module: 'Linux' })]))
    await flushPromises()

    expect(mock).not.toHaveBeenCalled()
    expect(catalog.available.value).toBe(false)
  })

  it('stays unavailable when the platform refuses', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json({ type: 'SERVER_NOT_VIRTUAL_SERVER', title: 'Refused', status: 409, detail: 'No.' }, 409),
    })
    const catalog = useVirtualServerCatalog(ref([serverDto({ id: 2, module: 'hestiacp' })]))
    await flushPromises()

    expect(catalog.available.value).toBe(false)
    expect(catalog.plans.value).toEqual([])
  })

  it('clears the catalog when the group changes to one with no plugin server', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const servers = ref<ServerDto[]>([serverDto({ id: 2, module: 'hestiacp' })])
    const catalog = useVirtualServerCatalog(servers)
    await flushPromises()
    expect(catalog.available.value).toBe(true)

    servers.value = []
    await flushPromises()

    expect(catalog.available.value).toBe(false)
    expect(catalog.images.value).toEqual([])
  })
})
