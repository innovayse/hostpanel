/**
 * Unit tests for TrialUpgrade: who is offered the early upgrade, the confirmation, the single request and the refusal.
 *
 * The real service management store, API composable and transport run against a stub server playing the BFF.
 *
 * @module tests/components/client/services/TrialUpgrade.test
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import TrialUpgrade from '~/components/client/services/TrialUpgrade.vue'
import { useServiceManagementStore } from '~/stores/servicemanagement'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { grantPermissions } from '~/tests/helpers/grantPermissions'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { ActionOutcome } from '~/types/actionoutcome'
import { Permission } from '~/types/permission'
import { ServiceStatus } from '~/types/servicestatus'
import { TrialStatus } from '~/types/trialstatus'

/** The BFF path that ends the trial of service 4. */
const UPGRADE_PATH = '/api/portal/client/services/4/upgrade-trial'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** A set-up service with a running trial. */
const running = makeClientService({ id: 4, status: ServiceStatus.Active, trialStatus: TrialStatus.Active })

/** The button of service 4. */
const OPEN = '[data-testid="service-trial-upgrade-open-4"]'

/**
 * Mounts the component for a person holding the given permissions.
 *
 * @param service - The service.
 * @param permissions - The person's permissions.
 * @returns The wrapper.
 */
const mountFor = async (service = running, permissions: number = Permission.All) => {
  const wrapper = mountClient(TrialUpgrade, { props: { service } })
  await grantPermissions(permissions)
  return wrapper
}

describe('TrialUpgrade', () => {
  beforeEach(async () => {
    table = { [`POST ${UPGRADE_PATH}`]: { body: {} } }
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    await stub.close()
  })

  it('is offered to a person who may place orders', async () => {
    expect((await mountFor()).find(OPEN).exists()).toBe(true)
  })

  it.each([
    ['a person who may not place orders', running, Permission.ViewProductsServices],
    ['a service not set up yet', makeClientService({ id: 4, status: ServiceStatus.Pending, trialStatus: TrialStatus.Active }), Permission.All],
    ['a trial waiting for payment', makeClientService({ id: 4, status: ServiceStatus.Active, trialStatus: TrialStatus.AwaitingPayment }), Permission.All]
  ])('is not offered for %s', async (_label, service, permissions) => {
    expect((await mountFor(service, permissions)).find(OPEN).exists()).toBe(false)
  })

  it('sends one request, only once confirmed', async () => {
    const wrapper = await mountFor()

    await wrapper.get(OPEN).trigger('click')
    expect(requestsTo(stub.requests, UPGRADE_PATH)).toHaveLength(0)
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')
    await waitUntil(() => expect(useServiceManagementStore().upgradedTrialId).toBe(4))

    expect(requestsTo(stub.requests, UPGRADE_PATH)).toHaveLength(1)
  })

  it('ignores a second call while one is in flight', async () => {
    await mountFor()
    const store = useServiceManagementStore()

    const outcomes = await Promise.all([store.upgradeTrial(4), store.upgradeTrial(4)])

    expect(outcomes).toEqual([ActionOutcome.Succeeded, ActionOutcome.Failed])
    expect(requestsTo(stub.requests, UPGRADE_PATH)).toHaveLength(1)
  })

  it('shows the refusal of the API', async () => {
    table[`POST ${UPGRADE_PATH}`] = { status: 409, body: { data: { code: 'X', message: 'The trial cannot be ended now.' } } }
    const wrapper = await mountFor()

    await wrapper.get(OPEN).trigger('click')
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="service-trial-upgrade-error"]').exists()).toBe(true))
    expect(useServiceManagementStore().upgradedTrialId).toBeNull()
  })
})
