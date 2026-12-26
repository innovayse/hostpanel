/**
 * Tests for `pages/services/[id]/setup.vue` against the real service management store, API
 * composable and transport, with a stub BFF answering on a real socket (nothing of ours is mocked):
 * the wizard, the already-set-up state and the unavailable state.
 *
 * @module tests/pages/services/[id]/setup.test
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { unref } from 'vue'
import { mountPage, stubClientRuntime } from '~/tests/helpers/mountClient'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import SetupPage from '~/pages/services/[id]/setup.vue'
import { usePortalSettings } from '~/composables/usePortalSettings'
import { useSiteIdentity } from '~/composables/useSiteIdentity'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { CLIENT_SERVICES_PATH, clientServicePath } from '~/constants/clientRoutes'
import { useServiceManagementStore } from '~/stores/servicemanagement'

/** The BFF path the page reads for service 4. */
const SERVICE_PATH = '/api/portal/client/services/4'

/** The selector of the setup wizard. */
const WIZARD = '[data-testid="setup-wizard"]'

/** Stands in for Nuxt's `navigateTo`, a framework function, not ours. */
const navigate = vi.fn()

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

/**
 * Builds a service waiting for setup: no control-panel account and no domain yet.
 *
 * @param overrides - Fields to set.
 * @returns The service.
 */
const pendingService = (overrides: Partial<ClientService> = {}): ClientService =>
  makeClientService({ status: ServiceStatus.Pending, username: '', domain: '', ...overrides })

beforeEach(async () => {
  navigate.mockReset()
  vi.stubGlobal('navigateTo', navigate)
  vi.stubGlobal('usePortalSettings', usePortalSettings)
  vi.stubGlobal('useSiteIdentity', useSiteIdentity)
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('hosting setup page', () => {
  it('shows the wizard for a service waiting for setup and sets the page title', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: pendingService() }
    const { useHead } = stubClientRuntime({ params: { id: '4' } })

    const wrapper = await mountPage(SetupPage)
    await waitUntil(() => expect(wrapper.find(WIZARD).exists()).toBe(true))

    expect(requestsTo(stub.requests, SERVICE_PATH).map(request => request.method)).toEqual(['GET'])
    // The page hands `useHead` a computed title, which Nuxt unwraps; unwrap it the same way.
    expect(unref(useHead.mock.calls[0]?.[0].title)).toContain('client.setup.pageTitle')
  })

  it('says a configured service is already set up and links to its page', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: makeClientService({ status: ServiceStatus.Active, username: 'webmstr', domain: 'example.com' }) }
    stubClientRuntime({ params: { id: '4' } })

    const wrapper = await mountPage(SetupPage)
    await waitUntil(() => expect(wrapper.find('[data-testid="setup-go-manage"]').exists()).toBe(true))

    expect(wrapper.find(WIZARD).exists()).toBe(false)
    expect(wrapper.find('[data-testid="setup-go-manage"]').attributes('href')).toBe(clientServicePath(4))
  })

  it('says setup is not available when the service cannot be read', async () => {
    table[`GET ${SERVICE_PATH}`] = { status: 404, body: { detail: 'No such service.' } }
    stubClientRuntime({ params: { id: '4' } })

    const wrapper = await mountPage(SetupPage)
    await waitUntil(() => expect(wrapper.find('[data-testid="setup-back-to-services"]').exists()).toBe(true))

    expect(wrapper.find(WIZARD).exists()).toBe(false)
    expect(wrapper.find('[data-testid="setup-back-to-services"]').attributes('href')).toBe(CLIENT_SERVICES_PATH)
  })

  it('keeps the loading panel, never "Setup Not Available", while a finished setup opens the service page', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: pendingService() }
    table[`POST ${SERVICE_PATH}/setup`] = { body: {} }
    stubClientRuntime({ params: { id: '4' } })
    // The service page resets the shared store before this page is gone (#1722).
    navigate.mockImplementation(() => useServiceManagementStore().reset())

    const wrapper = await mountPage(SetupPage)
    await waitUntil(() => expect(wrapper.find(WIZARD).exists()).toBe(true))
    await wrapper.find('[data-testid="setup-domain"]').setValue('example.com')
    await wrapper.find('[data-testid="setup-domain-next"]').trigger('click')
    await wrapper.find('[data-testid="setup-username"]').setValue('webmstr')
    await wrapper.find('[data-testid="setup-password"]').setValue('longenough')
    await wrapper.find('[data-testid="setup-credentials-next"]').trigger('click')
    await wrapper.find('[data-testid="setup-build"]').trigger('click')

    await waitUntil(() => expect(navigate).toHaveBeenCalledWith(clientServicePath(4)))
    await wrapper.vm.$nextTick()
    expect(wrapper.find('[data-testid="setup-loading"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="setup-back-to-services"]').exists()).toBe(false)
  })

  it('sends a digital service to its own page instead of offering a wizard', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: pendingService({ isDigital: true, username: null }) }
    stubClientRuntime({ params: { id: '4' } })

    await mountPage(SetupPage)

    await waitUntil(() => expect(navigate).toHaveBeenCalledWith(clientServicePath(4), { replace: true }))
  })

  it('keeps the loading panel and never the wizard for a digital service while it is redirected', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: pendingService({ isDigital: true, username: null }) }
    stubClientRuntime({ params: { id: '4' } })

    const wrapper = await mountPage(SetupPage)
    await waitUntil(() => expect(wrapper.find('[data-testid="setup-loading"]').exists()).toBe(true))

    expect(wrapper.find(WIZARD).exists()).toBe(false)
  })

  it('sends a licence service to its own page and never offers the hosting wizard', async () => {
    table[`GET ${SERVICE_PATH}`] = { body: pendingService({ username: null, licenceBinding: '203.0.113.7' }) }
    stubClientRuntime({ params: { id: '4' } })

    const wrapper = await mountPage(SetupPage)

    await waitUntil(() => expect(navigate).toHaveBeenCalledWith(clientServicePath(4), { replace: true }))
    expect(wrapper.find(WIZARD).exists()).toBe(false)
  })
})
