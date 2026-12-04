/**
 * Unit tests for ServiceLicencePanel: the address, kind, status and end date of an active licence, the pending note
 * and the address stored with the service while nothing is issued, the change form that works only for an active
 * service, the confirmation before a change, the refusals of the API and the absence of any licence key.
 *
 * The real composables and transport run against a stub server playing the BFF; the assertions are on the requests
 * that reached it.
 *
 * @module tests/components/client/services/ServiceLicencePanel.test
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceLicencePanel from '~/components/client/services/ServiceLicencePanel.vue'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { bodyOf } from '~/tests/helpers/requestBody'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import type { ClientService } from '~/types/clientservice'
import { LicenceBindingKind, LicenceStatus } from '~/types/servicelicence'
import type { ServiceLicence } from '~/types/servicelicence'
import { ServiceStatus } from '~/types/servicestatus'

/** The BFF path of the licence of service 6. */
const LICENCE_PATH = '/api/portal/client/services/6/licence'

/** The BFF path of the change of the address of service 6. */
const REBIND_PATH = '/api/portal/client/services/6/licence/rebind'

/** An active licence bound to an address. */
const ACTIVE_LICENCE: ServiceLicence = {
  productId: 'lic-1',
  binding: '203.0.113.7',
  bindingKind: LicenceBindingKind.IpAddress,
  status: LicenceStatus.Active,
  expiresAt: '2030-05-01T00:00:00Z'
}

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

/**
 * A licence service.
 *
 * @param overrides - Fields to set.
 * @returns The service.
 */
const licenceService = (overrides: Partial<ClientService> = {}): ClientService =>
  makeClientService({ id: 6, licenceBinding: '203.0.113.7', ...overrides })

/**
 * Mounts the panel and waits until what it reads has settled.
 *
 * @param service - The service shown.
 * @returns The mounted panel.
 */
const mountPanel = async (service: ClientService = licenceService()): Promise<ReturnType<typeof mountClient>> => {
  const wrapper = mountClient(ServiceLicencePanel, { props: { service } })
  if (service.status === ServiceStatus.Active) {
    await waitUntil(() => expect(requestsTo(stub.requests, LICENCE_PATH).length).toBeGreaterThanOrEqual(1))
  }
  await wrapper.vm.$nextTick()
  await new Promise((resolve) => setTimeout(resolve, 20))
  return wrapper
}

/**
 * Whether the panel shows an element.
 *
 * @param wrapper - The mounted panel.
 * @param testid - The element's test id.
 * @returns True when it is in the panel.
 */
const has = (wrapper: ReturnType<typeof mountClient>, testid: string): boolean => wrapper.find(`[data-testid="${testid}"]`).exists()

/**
 * Types an address into the change form and presses the change button.
 *
 * @param wrapper - The mounted panel.
 * @param binding - The address to type.
 * @returns Resolves once the press has been handled.
 */
const askToChange = async (wrapper: ReturnType<typeof mountClient>, binding: string): Promise<void> => {
  await wrapper.find('[data-testid="service-licence-input"]').setValue(binding)
  await wrapper.find('[data-testid="service-licence-change-button"]').trigger('click')
}

beforeEach(async () => {
  table = { [`GET ${LICENCE_PATH}`]: { body: ACTIVE_LICENCE } }
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('ServiceLicencePanel', () => {
  it('shows the address, its kind, the status and the end date of an active licence', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-licence-binding"]').text()).toContain('203.0.113.7')
    expect(wrapper.find('[data-testid="service-licence-kind"]').text()).toContain('client.services.licence.kind.IpAddress')
    expect(wrapper.find('[data-testid="service-licence-status"]').text()).toContain('client.services.licence.status.Active')
    expect(has(wrapper, 'service-licence-expires')).toBe(true)
    expect(has(wrapper, 'service-licence-pending')).toBe(false)
  })

  it('never shows or asks for a licence key', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.html().toLowerCase()).not.toContain('licence key')
    expect(wrapper.html().toLowerCase()).not.toContain('licensekey')
    expect(requestsTo(stub.requests, LICENCE_PATH)).toHaveLength(1)
  })

  it('shows the stored address and a note for a pending service, and does not read the licence', async () => {
    const wrapper = await mountPanel(licenceService({ status: ServiceStatus.Pending }))

    expect(has(wrapper, 'service-licence-pending')).toBe(true)
    expect(wrapper.find('[data-testid="service-licence-binding"]').text()).toContain('203.0.113.7')
    expect(requestsTo(stub.requests, LICENCE_PATH)).toHaveLength(0)
    expect(has(wrapper, 'service-licence-status')).toBe(false)
  })

  it('keeps the change form off unless the service is active', async () => {
    const wrapper = await mountPanel(licenceService({ status: ServiceStatus.Pending }))

    expect(wrapper.find('[data-testid="service-licence-input"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="service-licence-change-button"]').attributes('disabled')).toBeDefined()
  })

  it('shows the API sentence when the licence cannot be read, and keeps the stored address', async () => {
    table[`GET ${LICENCE_PATH}`] = { status: 502, body: { type: 'SERVICE_LICENCE_UPSTREAM_FAILED', detail: 'The licence provider is down.' } }
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-licence-load-error"]').text()).toContain('The licence provider is down.')
    expect(wrapper.find('[data-testid="service-licence-binding"]').text()).toContain('203.0.113.7')
  })

  it('keeps the change button off for an empty address or the one it is already bound to', async () => {
    const wrapper = await mountPanel()
    const button = (): string | undefined => wrapper.find('[data-testid="service-licence-change-button"]').attributes('disabled')

    expect(button()).toBeDefined()
    await wrapper.find('[data-testid="service-licence-input"]').setValue('203.0.113.7')
    expect(button()).toBeDefined()
    await wrapper.find('[data-testid="service-licence-input"]').setValue('198.51.100.4')
    expect(button()).toBeUndefined()
  })

  it('asks for confirmation and changes nothing until it is given', async () => {
    const wrapper = await mountPanel()

    await askToChange(wrapper, '198.51.100.4')

    expect(requestsTo(stub.requests, REBIND_PATH)).toHaveLength(0)
  })

  it('posts the new address once confirmed and shows the licence the backend answers with', async () => {
    table[`POST ${REBIND_PATH}`] = { body: { ...ACTIVE_LICENCE, binding: 'srv.example.com', bindingKind: LicenceBindingKind.Hostname } }
    const wrapper = await mountPanel()

    await askToChange(wrapper, '  srv.example.com ')
    await wrapper.find('[data-testid="ui-confirm-confirm"]').trigger('click')

    await waitUntil(() => expect(requestsTo(stub.requests, REBIND_PATH)).toHaveLength(1))
    expect(bodyOf(requestsTo(stub.requests, REBIND_PATH)[0])).toEqual({ binding: 'srv.example.com' })
    await waitUntil(() => expect(has(wrapper, 'service-licence-changed')).toBe(true))
    expect(wrapper.find('[data-testid="service-licence-binding"]').text()).toContain('srv.example.com')
    expect(wrapper.find('[data-testid="service-licence-kind"]').text()).toContain('client.services.licence.kind.Hostname')
  })

  it('shows the API sentence when the address is refused and keeps the old one', async () => {
    table[`POST ${REBIND_PATH}`] = { status: 409, body: { type: 'PANEL_ADDRESS_TAKEN', detail: 'That address is already licensed.' } }
    const wrapper = await mountPanel()

    await askToChange(wrapper, '198.51.100.4')
    await wrapper.find('[data-testid="ui-confirm-confirm"]').trigger('click')

    await waitUntil(() => expect(has(wrapper, 'service-licence-rebind-error')).toBe(true))
    expect(wrapper.find('[data-testid="service-licence-rebind-error"]').text()).toContain('That address is already licensed.')
    expect(wrapper.find('[data-testid="service-licence-binding"]').text()).toContain('203.0.113.7')
    expect(has(wrapper, 'service-licence-changed')).toBe(false)
  })
})
