/**
 * Unit tests for ServiceReinstallCard: the confirmation before a reinstall, the request through the store and the
 * success and refusal states.
 *
 * The real service management store, API composable and transport run against a stub server
 * playing the BFF; the assertions are on the requests that reached it.
 *
 * @module tests/components/client/services/ServiceReinstallCard.test
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceReinstallCard from '~/components/client/services/ServiceReinstallCard.vue'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { ServiceAction, servicePath } from '~/tests/helpers/accountPaths'

/** The BFF path that reinstalls service 4. */
const REINSTALL_PATH = servicePath(4, ServiceAction.Reinstall)

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

describe('ServiceReinstallCard', () => {
  beforeEach(async () => {
    table = { [`POST ${REINSTALL_PATH}`]: { body: {} } }
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    await stub.close()
  })

  it('asks for confirmation and sends nothing until it is given', async () => {
    const wrapper = mountClient(ServiceReinstallCard, { props: { serviceId: '4' } })

    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').exists()).toBe(false)

    await wrapper.get('[data-testid="service-reinstall-open"]').trigger('click')

    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').exists()).toBe(true)
    expect(stub.requests).toHaveLength(0)
  })

  it('sends nothing when the confirmation is cancelled', async () => {
    const wrapper = mountClient(ServiceReinstallCard, { props: { serviceId: '4' } })

    await wrapper.get('[data-testid="service-reinstall-open"]').trigger('click')
    await wrapper.get('[data-testid="ui-confirm-cancel"]').trigger('click')

    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').exists()).toBe(false)
    expect(stub.requests).toHaveLength(0)
  })

  it('reinstalls this service once confirmed and shows the success state', async () => {
    const wrapper = mountClient(ServiceReinstallCard, { props: { serviceId: '4' } })

    await wrapper.get('[data-testid="service-reinstall-open"]').trigger('click')
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')
    await waitUntil(() => expect(wrapper.find('[data-testid="service-reinstall-success"]').exists()).toBe(true))

    expect(requestsTo(stub.requests, REINSTALL_PATH)).toHaveLength(1)
    expect(wrapper.find('[data-testid="service-reinstall-error"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').exists()).toBe(false)
  })

  it('shows the API refusal and closes the confirmation', async () => {
    table[`POST ${REINSTALL_PATH}`] = { status: 400, body: { detail: 'Reinstall is not allowed for this product.' } }
    const wrapper = mountClient(ServiceReinstallCard, { props: { serviceId: '4' } })

    await wrapper.get('[data-testid="service-reinstall-open"]').trigger('click')
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')
    await waitUntil(() => expect(useServiceManagementStore().reinstallError).toBe('Reinstall is not allowed for this product.'))
    await wrapper.vm.$nextTick()

    expect(wrapper.get('[data-testid="service-reinstall-error"]').text()).toContain('Reinstall is not allowed for this product.')
    expect(wrapper.find('[data-testid="service-reinstall-success"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').exists()).toBe(false)
  })
})
